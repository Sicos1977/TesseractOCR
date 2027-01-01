//
// EnginePoolProvider.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2021-2027 Kees van Spelde
//
// Licensed under the Apache License, Version 2.0 (the "License");
//
// - You may not use this file except in compliance with the License.
// - You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using TesseractOCR.Enums;

namespace TesseractOCR;

/// <summary>Owns and reuses a warmed engine pool for each language combination.</summary>
public sealed class EnginePoolProvider : IDisposable
{
    #region Fields
    private readonly object _sync = new();
    private readonly Dictionary<string, EnginePool> _pools = new(StringComparer.Ordinal);
    private readonly string _dataPath;
    private readonly EngineMode _engineMode;
    private readonly int? _maximumEngines;
    private readonly ILogger _logger;
    private bool _disposed;
    #endregion

    #region Constructor
    /// <summary>Creates a provider and warms one engine for each specified language combination.</summary>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="warmLanguages">Language expressions to warm immediately, or null for none.</param>
    /// <param name="engineMode">Tesseract engine mode used by all pools.</param>
    /// <param name="maximumEngines">Maximum number of engines per pool, or null to use the processor count.</param>
    /// <param name="logger">Optional logger for pool lifecycle events.</param>
    public EnginePoolProvider(string dataPath, IEnumerable<string> warmLanguages = null,
        EngineMode engineMode = EngineMode.Default, int? maximumEngines = null, ILogger logger = null)
    {
        if (maximumEngines <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumEngines));

        _dataPath = dataPath;
        _engineMode = engineMode;
        _maximumEngines = maximumEngines;
        _logger = logger;
        var initialized = false;
        try
        {
            if (warmLanguages != null)
                foreach (var languages in warmLanguages)
                    GetPool(languages);
            initialized = true;
        }
        finally
        {
            if (!initialized)
                Dispose();
        }
    }
    #endregion

    #region GetPool
    /// <summary>Gets a shared, warmed pool for a recognition language.</summary>
    /// <param name="language">The recognition language.</param>
    /// <returns>A pool owned by this provider.</returns>
    public EnginePool GetPool(Language language) => GetPool(new[] { language });

    /// <summary>Gets a shared, warmed pool for recognition languages.</summary>
    /// <param name="languages">The recognition languages.</param>
    /// <returns>A pool owned by this provider.</returns>
    public EnginePool GetPool(IEnumerable<Language> languages) => GetPool(EnginePool.JoinLanguages(languages));

    /// <summary>Gets a shared, warmed pool for a language expression such as eng+nld.</summary>
    /// <param name="languages">A plus-separated language expression.</param>
    /// <returns>A pool owned by this provider.</returns>
    /// <remarks>Language names are sorted and deduplicated before initializing Tesseract. Do not dispose the returned pool.</remarks>
    public EnginePool GetPool(string languages) =>
        GetPool(new EnginePoolConfiguration(_dataPath, languages, _engineMode));

    /// <summary>Gets a shared, warmed pool for an immutable initialization configuration.</summary>
    /// <param name="configuration">Initialization settings and file snapshots.</param>
    /// <returns>A pool owned by this provider.</returns>
    /// <remarks>Configurations with identical initialization inputs share a pool. Do not dispose the returned pool.</remarks>
    public EnginePool GetPool(EnginePoolConfiguration configuration)
    {
        if (configuration == null)
            throw new ArgumentNullException(nameof(configuration));
        lock (_sync)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(EnginePoolProvider));
            if (_pools.TryGetValue(configuration.Key, out var existing))
                return existing;

            var pool = new EnginePool(configuration, _logger, _maximumEngines);
            var added = false;
            try
            {
                pool.WarmUp();
                _pools.Add(configuration.Key, pool);
                added = true;
                return pool;
            }
            finally
            {
                if (!added)
                    pool.Dispose();
            }
        }
    }
    #endregion

    #region NormalizeLanguages
    /// <summary>Creates a stable key and engine expression for a set of language names.</summary>
    internal static string NormalizeLanguages(string languages)
    {
        if (languages == null)
            throw new ArgumentNullException(nameof(languages));
        var parts = languages.Split('+').Select(part => part.Trim()).ToArray();
        if (parts.Any(string.IsNullOrEmpty))
            throw new ArgumentException("Every language in the expression must have a name.", nameof(languages));
        return string.Join("+", parts.Distinct(StringComparer.Ordinal).OrderBy(part => part, StringComparer.Ordinal));
    }
    #endregion

    #region Dispose
    /// <summary>Closes all owned pools; active scans dispose their engines when they return.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            var errors = new List<Exception>();
            foreach (var pool in _pools.Values)
            {
                try
                {
                    pool.Dispose();
                }
                catch (Exception exception)
                {
                    errors.Add(exception);
                }
            }
            _pools.Clear();
            if (errors.Count != 0)
                throw new AggregateException("One or more engine pools could not be closed.", errors);
        }
    }
    #endregion
}