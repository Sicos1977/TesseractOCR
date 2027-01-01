using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.ObjectPool;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

namespace TesseractOCR;

/// <summary>
///     A bounded pool of independent OCR engines for recognizing images concurrently.
/// </summary>
/// <remarks>
///     The pool owns its engines, but not the images passed to it. Do not dispose or use an image
///     concurrently while it is being processed. Disposing the pool rejects waiting and new requests;
///     scans already in progress finish and dispose their engines when they return.
/// </remarks>
public sealed class EnginePool : IDisposable
{
    #region Fields
    /// <summary>
    ///     The object used to synchronize access to shared state.
    /// </summary>
    private readonly object _sync = new();

    /// <summary>
    ///     Controls access to available engine slots.
    /// </summary>
    private readonly SemaphoreSlim _slots;

    /// <summary>
    ///     Cancellation token source used to signal shutdown.
    /// </summary>
    private readonly CancellationTokenSource _shutdown = new();

    /// <summary>
    ///     Pool used to reuse <see cref="Engine"/> instances.
    /// </summary>
    private readonly ObjectPool<Engine> _pool;

    /// <summary>
    ///     The logger used to record engine pool operations.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    ///     The directory containing OCR resources.
    /// </summary>
    private readonly string _resourceDirectory;

    /// <summary>
    ///     Resource file names used by the engine.
    /// </summary>
    private readonly string[] _resourceFiles;

    /// <summary>
    ///     The number of currently active engines.
    /// </summary>
    private int _activeEngines;

    /// <summary>
    ///     Indicates whether the idle engine pool has been disposed.
    /// </summary>
    private bool _idleDisposed;

    /// <summary>
    ///     Indicates whether resource cleanup is unsafe.
    /// </summary>
    private bool _resourceCleanupUnsafe;

    /// <summary>
    ///     Indicates whether the object has been disposed.
    /// </summary>
    private bool _disposed;
    #endregion

    #region Constructors
    /// <summary>
    ///     Creates a pool whose engines share the specified initialization settings.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="language">Recognition language.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, Language language, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, language, null, engineMode, maximumEngines)
    {
    }

    /// <summary>
    ///     Creates a pool with optional lifecycle logging.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="language">Recognition language.</param>
    /// <param name="logger">Logger for pool events, or null to disable logging.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, Language language, ILogger logger, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, LanguageHelper.EnumToString(language), logger, engineMode, maximumEngines)
    {
    }

    /// <summary>
    ///     Creates a pool for the specified recognition languages.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="languages">Recognition languages in priority order.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, IEnumerable<Language> languages, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, languages, null, engineMode, maximumEngines)
    {
    }

    /// <summary>
    ///     Creates a pool for the specified recognition languages with lifecycle logging.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="languages">Recognition languages in priority order.</param>
    /// <param name="logger">Logger for pool events, or null to disable logging.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, IEnumerable<Language> languages, ILogger logger, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, JoinLanguages(languages), logger, engineMode, maximumEngines)
    {
    }

    /// <summary>
    ///     Creates a pool for a Tesseract language expression, such as eng+nld.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="languages">A Tesseract language expression in priority order.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, string languages, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, languages, null, engineMode, maximumEngines)
    {
    }

    /// <summary>
    ///     Creates a pool for a Tesseract language expression with lifecycle logging.
    /// </summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="languages">A Tesseract language expression in priority order.</param>
    /// <param name="logger">Logger for pool events, or null to disable logging.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="maximumEngines">Maximum number of engines, or null to use the processor count.</param>
    public EnginePool(string dataPath, string languages, ILogger logger, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
        : this(dataPath, languages, logger, engineMode, maximumEngines, null)
    {
    }

    /// <summary>
    ///     Creates a provider-owned pool from immutable settings.
    /// </summary>
    internal EnginePool(EnginePoolConfiguration configuration, ILogger logger, int? maximumEngines)
        : this(configuration.DataPath, configuration.Languages, logger, configuration.EngineMode, maximumEngines, configuration)
    {
    }

    /// <summary>
    ///     Creates the pool and its optional initialization resources.
    /// </summary>
    private EnginePool(string dataPath, string languages, ILogger logger, EngineMode engineMode, int? maximumEngines,
        EnginePoolConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(languages))
            throw new ArgumentException("At least one language is required.", nameof(languages));

        var maximum = maximumEngines ?? Environment.ProcessorCount;
        if (maximum <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumEngines));

        _logger = logger ?? NullLogger.Instance;
        _slots = new SemaphoreSlim(maximum, maximum);
        var resources = configuration?.Materialize();
        _resourceDirectory = resources?.Directory;
        _resourceFiles = resources?.ConfigFiles.Concat(resources.Value.Options.TryGetValue("user_words_file", out var words)
            ? new[] { (string)words } : System.Array.Empty<string>()).ToArray() ?? System.Array.Empty<string>();
        var provider = new DefaultObjectPoolProvider { MaximumRetained = maximum };
        ObjectPool<Engine> createdPool = null;
        var initialized = false;
        try
        {
            createdPool = provider.Create(new EnginePolicy(dataPath, languages, engineMode, _logger,
                resources?.ConfigFiles, resources?.Options, configuration?.SetOnlyNonDebugVariables ?? false));
            _pool = createdPool;
            _logger.LogDebug("Engine pool created with a maximum of '{MaximumEngines}' engines", maximum);
            initialized = true;
        }
        finally
        {
            if (!initialized)
            {
                (createdPool as IDisposable)?.Dispose();
                DeleteResources();
                _slots.Dispose();
                _shutdown.Dispose();
            }
        }
    }
    #endregion

    #region JoinLanguages
    /// <summary>
    ///     Converts a sequence of language values to a Tesseract language expression.
    /// </summary>
    internal static string JoinLanguages(IEnumerable<Language> languages)
    {
        if (languages == null)
            throw new ArgumentNullException(nameof(languages));

        var values = languages.ToArray();
        if (values.Length == 0 || values.Any(value => value == Language.Unknown || !Enum.IsDefined(typeof(Language), value)))
            throw new ArgumentException("At least one valid language is required.", nameof(languages));
        return string.Join("+", values.Select(LanguageHelper.EnumToString));
    }
    #endregion

    #region WarmUp
    /// <summary>
    ///     Creates and retains one engine before the pool is published.
    /// </summary>
    internal void WarmUp()
    {
        var engine = _pool.Get();
        _pool.Return(engine);
    }
    #endregion

    #region ProcessAsync
    /// <summary>
    ///     Recognizes an image and returns its text. The caller retains ownership of the image.
    /// </summary>
    /// <remarks>
    ///     Cancellation applies while waiting for an engine and before recognition starts; native OCR
    ///     cannot be interrupted after it begins. The page is disposed before the engine is reused.
    /// </remarks>
    public async Task<string> ProcessAsync(Image image, PageSegMode? pageSegMode = null, CancellationToken cancellationToken = default)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        return await ExecuteCoreAsync(engine =>
        {
            using var page = engine.Process(image, pageSegMode);
            return Task.FromResult(page.Text);
        }, true, cancellationToken).ConfigureAwait(false);
    }
    #endregion

    #region ExecuteAsync
    /// <summary>Executes a callback with exclusive access to an engine.</summary>
    /// <remarks>
    /// The callback must not retain or dispose the engine and must dispose pages, iterators and renderers
    /// before returning independent results. Only tessedit_char_whitelist, tessedit_char_blacklist and
    /// hocr_char_boxes may be changed. Other variables and the global cache cannot be changed.
    /// Text, confidence and hOCR operations allow reuse after checked reset; other native operations cause
    /// the engine to be discarded. Cancellation cannot interrupt native OCR already in progress.
    /// </remarks>
    public Task<T> ExecuteAsync<T>(Func<Engine, Task<T>> callback, CancellationToken cancellationToken = default) => callback == null ? throw new ArgumentNullException(nameof(callback)) : ExecuteCoreAsync(callback, false, cancellationToken);
    #endregion

    #region ExecuteCoreAsync
    /// <summary>
    ///     Acquires a bounded engine slot and executes the requested operation.
    /// </summary>
    private async Task<T> ExecuteCoreAsync<T>(Func<Engine, Task<T>> callback, bool mayReuse, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(EnginePool));
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _shutdown.Token);

        try
        {
            await _slots.WaitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new ObjectDisposedException(nameof(EnginePool));
        }

        Engine engine = null;
        var reusable = false;

        try
        {
            lock (_sync)
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(EnginePool));
                cancellationToken.ThrowIfCancellationRequested();
                engine = _pool.Get();
                _activeEngines++;
            }

            _logger.LogDebug("Engine {EngineId} acquired from pool", engine.GetHashCode());

            cancellationToken.ThrowIfCancellationRequested();

            string whitelist = null;
            string blacklist = null;
            var hocrCharBoxes = false;
            var pageSegMode = engine.DefaultPageSegMode;

            if (!mayReuse)
            {
                engine.PoolStateUncertain = false;
                engine.PoolCallbackActive = true;
                if (!engine.TryGetStringVariable("tessedit_char_whitelist", out whitelist) ||
                    !engine.TryGetStringVariable("tessedit_char_blacklist", out blacklist) ||
                    !engine.TryGetBoolVariable("hocr_char_boxes", out hocrCharBoxes))
                    throw new InvalidOperationException("Failed to capture engine variables before the callback.");
            }

            var result = await callback(engine).ConfigureAwait(false);

            if (engine.IsDisposed)
                throw new InvalidOperationException("The callback must not dispose its engine.");

            if (engine.HasActivePage)
                throw new InvalidOperationException("The callback must dispose all pages before returning.");

            if (!mayReuse && !engine.PoolStateUncertain)
            {
                engine.DefaultPageSegMode = pageSegMode;
                if (!engine.SetVariable("tessedit_char_whitelist", whitelist) ||
                    !engine.SetVariable("tessedit_char_blacklist", blacklist) ||
                    !engine.SetVariable("hocr_char_boxes", hocrCharBoxes) ||
                    !engine.TryGetStringVariable("tessedit_char_whitelist", out var restoredWhitelist) || restoredWhitelist != whitelist ||
                    !engine.TryGetStringVariable("tessedit_char_blacklist", out var restoredBlacklist) || restoredBlacklist != blacklist ||
                    !engine.TryGetBoolVariable("hocr_char_boxes", out var restoredHocr) || restoredHocr != hocrCharBoxes)
                    throw new InvalidOperationException("Failed to restore engine variables after the callback.");
            }

            engine.ClearAdaptiveClassifier();
            reusable = mayReuse || !engine.PoolStateUncertain;
            engine.PoolCallbackActive = false;

            return result;
        }
        finally
        {
            try
            {
                if (engine != null)
                {
                    lock (_sync)
                    {
                        var released = false;
                        try
                        {
                            if (reusable && !_disposed)
                            {
                                _pool.Return(engine);
                                _logger.LogDebug("Engine {EngineId} returned to pool", engine.GetHashCode());
                            }
                            else if (!engine.IsDisposed)
                                engine.Dispose();
                            released = true;
                        }
                        finally
                        {
                            _activeEngines--;
                            if (!released)
                                _resourceCleanupUnsafe = true;
                            if (!_resourceCleanupUnsafe && _idleDisposed && _activeEngines == 0)
                                DeleteResources();
                        }
                    }
                }
            }
            finally
            {
                _slots.Release();
            }
        }
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Closes the pool and disposes idle engines; active scans clean up on return.
    /// </summary>
    public void Dispose()
    {
        try
        {
            lock (_sync)
            {
                if (_disposed)
                    return;
                _disposed = true;
                ((IDisposable)_pool).Dispose();
                _idleDisposed = true;
                if (!_resourceCleanupUnsafe && _activeEngines == 0)
                    DeleteResources();
            }
        }
        finally
        {
            _shutdown.Cancel();
        }
        _logger.LogDebug("Engine pool closed; active engines will be disposed on return");
    }
    #endregion

    #region DeleteResources
    /// <summary>
    ///     Deletes pool-owned files only after all engines have been disposed.
    /// </summary>
    private void DeleteResources()
    {
        if (_resourceDirectory == null)
            return;

        foreach (var file in _resourceFiles)
            File.Delete(file);

        Directory.Delete(_resourceDirectory);
    }
    #endregion

    /// <summary>
    ///     Defines the pooling policy for <see cref="Engine"/> instances.
    /// </summary>
    /// <remarks>Creates engines with the configured data path, language, and engine mode. Disposed engines
    /// are not returned to the pool.</remarks>
    private sealed class EnginePolicy : PooledObjectPolicy<Engine>
    {
        #region Fields
        /// <summary>
        ///     The path to the data files.
        /// </summary>
        private readonly string _dataPath;

        /// <summary>
        ///     The language expression associated with this instance.
        /// </summary>
        private readonly string _languages;

        /// <summary>
        ///     The engine mode associated with this instance.
        /// </summary>
        private readonly EngineMode _engineMode;

        /// <summary>
        ///     Logger used by the class for diagnostic messages.
        /// </summary>
        private readonly ILogger _logger;
        private readonly string[] _configFiles;
        private readonly IDictionary<string, object> _initialOptions;
        private readonly bool _setOnlyNonDebugVariables;
        #endregion

        #region Constructor
        /// <summary>
        ///     Initializes a new instance of the <see cref="EnginePolicy"/> class.
        /// </summary>
        /// <param name="dataPath">The path to the data files.</param>
        /// <param name="languages">The languages to use.</param>
        /// <param name="engineMode">The engine mode to use.</param>
        /// <param name="logger">The logger for engine lifecycle events.</param>
        /// <param name="configFiles">Snapshot paths for configuration files.</param>
        /// <param name="initialOptions">Initial variable values.</param>
        /// <param name="setOnlyNonDebugVariables">Whether to set only non-debug variables.</param>
        public EnginePolicy(string dataPath, string languages, EngineMode engineMode, ILogger logger,
            string[] configFiles, IDictionary<string, object> initialOptions, bool setOnlyNonDebugVariables)
        {
            _dataPath = dataPath;
            _languages = languages;
            _engineMode = engineMode;
            _logger = logger;
            _configFiles = configFiles;
            _initialOptions = initialOptions;
            _setOnlyNonDebugVariables = setOnlyNonDebugVariables;
        }
        #endregion

        #region Create
        /// <summary>
        ///     Creates a new engine.
        /// </summary>
        /// <returns>A new <see cref="Engine"/> instance.</returns>
        public override Engine Create()
        {
            var engine = new Engine(_dataPath, _languages, _engineMode, _configFiles, _initialOptions, _setOnlyNonDebugVariables);
            var created = false;
            try
            {
                var engineId = engine.GetHashCode();
                _logger.LogDebug("Engine {EngineId} created", engineId);
                engine.Disposed += (_, _) => _logger.LogDebug("Engine {EngineId} disposed", engineId);
                created = true;
                return engine;
            }
            finally
            {
                if (!created)
                    engine.Dispose();
            }
        }
        #endregion

        #region Return
        /// <summary>
        ///     Indicates whether the engine can be returned.
        /// </summary>
        /// <param name="engine">The engine to evaluate.</param>
        /// <returns>true if the engine is not disposed; otherwise, false.</returns>
        public override bool Return(Engine engine) => !engine.IsDisposed;
        #endregion
    }
}