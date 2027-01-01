//
// RapidOcr.cs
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
//
// Adapted from RapidOcrNet by BobLd and RapidOCR contributors; namespace and
// model path changes. See NOTICE.txt for upstream attribution.
//
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
// ReSharper disable UnusedMember.Global

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Coordinates detection, orientation classification and text recognition.
/// </summary>
public sealed class Ocr : IDisposable
{
    #region Fields and Properties
    /// <summary>
    ///     Name of the models directory.
    /// </summary>
    public const string ModelsFolderName = "models";

    /// <summary>
    ///     Version directory containing the default models.
    /// </summary>
    public const string ModelsVersion = "v5";

    /// <summary>
    ///     Filename of the default detector model.
    /// </summary>
    public const string DefaultDetModelPath = "ch_PP-OCRv5_mobile_det.onnx";

    /// <summary>
    ///     Filename of the default classifier model.
    /// </summary>
    public const string DefaultClsModelPath = "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx";

    /// <summary>
    ///     Filename of the default recognizer model.
    /// </summary>
    public const string DefaultRecModelPath = "latin_PP-OCRv5_rec_mobile_infer.onnx";

    /// <summary>
    ///     Filename of the default character dictionary.
    /// </summary>
    public const string DefaultKeysFilePath = "ppocrv5_latin_dict.txt";


    /// <summary>
    ///     Text detection stage.
    /// </summary>
    private readonly TextDetector _textDetector;

    /// <summary>
    ///     Orientation classification stage.
    /// </summary>
    private readonly TextClassifier _textClassifier;

    /// <summary>
    ///     Text recognition stage.
    /// </summary>
    private readonly TextRecognizer _textRecognizer;
    #endregion

    #region Constructors
    /// <summary>
    ///     Creates an OCR pipeline without logging.
    /// </summary>
    public Ocr() : this(null)
    {
    }

    /// <summary>
    ///     Creates an OCR pipeline that writes diagnostic events to the supplied logger.
    /// </summary>
    /// <param name="logger">The logger shared by the OCR stages, or null to disable logging.</param>
    public Ocr(ILogger? logger)
    {
        _textDetector = new TextDetector(logger);
        _textClassifier = new TextClassifier(logger);
        _textRecognizer = new TextRecognizer(logger);
    }
    #endregion

    #region InitModels
    /// <summary>
    ///     Initialize using default models (latin) and default options.
    /// </summary>
    public void InitModels(int numThread = 0)
    {
        using var sessionOptions = GetDefaultSessionOptions(numThread);
        InitModels(sessionOptions);
    }
    
    /// <summary>
    ///     Initialize using default models (latin) and custom options.
    /// </summary>
    public void InitModels(SessionOptions op)
    {
        var detPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultDetModelPath);
        var clsPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultClsModelPath);
        var recPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultRecModelPath);
        var keysPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultKeysFilePath);

        InitModels(detPath, clsPath, recPath, keysPath, op);
    }

    /// <summary>
    ///     Initialize using custom models and default options.
    /// </summary>
    public void InitModels(string detPath, string clsPath, string recPath, string keysPath, int numThread = 0)
    {
        using var sessionOptions = GetDefaultSessionOptions(numThread);
        InitModels(detPath, clsPath, recPath, keysPath, sessionOptions);
    }

    /// <summary>
    ///     Initialize using custom models and custom options.
    /// </summary>
    public void InitModels(string detPath, string clsPath, string recPath, string keysPath, SessionOptions op)
    {
        InitModels(detPath, clsPath, recPath, keysPath, SameForAll(op));
    }

    /// <summary>
    ///     Initialize using default models (latin) and per-model options.
    /// </summary>
    public void InitModels(OcrSessionOptions sessionOptions)
    {
        var detPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultDetModelPath);
        var clsPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultClsModelPath);
        var recPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultRecModelPath);
        var keysPath = Path.Combine(AppContext.BaseDirectory, ModelsFolderName, ModelsVersion, DefaultKeysFilePath);

        InitModels(detPath, clsPath, recPath, keysPath, sessionOptions);
    }

    /// <summary>
    ///     Initialize using custom models and per-model options.
    /// </summary>
    public void InitModels(string detPath, string clsPath, string recPath, string keysPath, OcrSessionOptions sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(sessionOptions);

        using (var det = ResolvedSessionOptions.For(sessionOptions.Det, sessionOptions.NumThread))
        {
            _textDetector.InitModel(detPath, det.Options);
        }

        using (var cls = ResolvedSessionOptions.For(sessionOptions.Cls, sessionOptions.NumThread))
        {
            _textClassifier.InitModel(clsPath, cls.Options);
        }

        using (var rec = ResolvedSessionOptions.For(sessionOptions.Rec, sessionOptions.NumThread))
        {
            _textRecognizer.InitModel(recPath, keysPath, rec.Options);
        }
    }

    /// <summary>
    ///     Initialize using a model set (e.g. <see cref="OcrModelSet.PpocRv5Latin" /> or
    ///     <see cref="OcrModelSet.PpocRv6Small" />) and default options.
    /// </summary>
    public void InitModels(OcrModelSet models, int numThread = 0)
    {
        using var sessionOptions = GetDefaultSessionOptions(numThread);
        InitModels(models, sessionOptions);
    }

    /// <summary>
    ///     Initialize using a model set (e.g. <see cref="OcrModelSet.PpocRv5Latin" /> or
    ///     <see cref="OcrModelSet.PpocRv6Small" />) and custom options. The model set carries
    ///     the detector's per-version normalization, so v6 detectors are wired up correctly.
    /// </summary>
    public void InitModels(OcrModelSet models, SessionOptions op)
    {
        InitModels(models, SameForAll(op));
    }

    /// <summary>
    ///     Initialize using a model set (e.g. <see cref="OcrModelSet.PpocRv5Latin" /> or
    ///     <see cref="OcrModelSet.PpocRv6Small" />) and per-model options, so each model can
    ///     use its own execution provider (see <see cref="OcrSessionOptions" />).
    /// </summary>
    public void InitModels(OcrModelSet models, OcrSessionOptions sessionOptions)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentNullException.ThrowIfNull(sessionOptions);

        using (var det = ResolvedSessionOptions.For(sessionOptions.Det, sessionOptions.NumThread))
        {
            _textDetector.InitModel(models.DetModelPath, models.DetMean, models.DetStd, det.Options);
        }

        using (var cls = ResolvedSessionOptions.For(sessionOptions.Cls, sessionOptions.NumThread))
        {
            _textClassifier.InitModel(models.ClsModelPath, cls.Options);
        }

        using (var rec = ResolvedSessionOptions.For(sessionOptions.Rec, sessionOptions.NumThread))
        {
            _textRecognizer.InitModel(models.RecModelPath, models.KeysPath, rec.Options);
        }
    }
    #endregion

    #region SameForAll
    /// <summary>
    ///     Uses the same session options for all three models.
    /// </summary>
    private static OcrSessionOptions SameForAll(SessionOptions op)
    {
        // Checked here rather than left to the per-model fallback: a null op was never "use the
        // defaults" on these overloads, and silently turning it into that would hide a caller bug.
        ArgumentNullException.ThrowIfNull(op);
        return new OcrSessionOptions { Det = op, Cls = op, Rec = op };
    }
    #endregion

    /// <summary>
    ///     The options one model is loaded with: the caller's own, left for them to dispose, or a
    ///     default built for a null slot, which is ours and is disposed with this wrapper.
    /// </summary>
    private readonly struct ResolvedSessionOptions : IDisposable
    {
        #region Fields and Properties
        /// <summary>
        ///     Whether the wrapper owns the options.
        /// </summary>
        private readonly bool _owned;

        /// <summary>
        ///     Gets the resolved options.
        /// </summary>
        public SessionOptions Options { get; }
        #endregion

        #region Constructor
        /// <summary>
        ///     Wraps session options and records ownership.
        /// </summary>
        private ResolvedSessionOptions(SessionOptions options, bool owned)
        {
            Options = options;
            _owned = owned;
        }
        #endregion

        #region For
        /// <summary>
        ///     Resolves caller-supplied options or creates owned defaults.
        /// </summary>
        public static ResolvedSessionOptions For(SessionOptions? options, int numThread)
        {
            return options is null
                ? new ResolvedSessionOptions(GetDefaultSessionOptions(numThread), true)
                : new ResolvedSessionOptions(options, false);
        }
        #endregion

        #region Dispose
        /// <summary>
        ///     Disposes options owned by this wrapper.
        /// </summary>
        public void Dispose()
        {
            if (_owned) Options.Dispose();
        }
        #endregion
    }

    #region Detect
    /// <inheritdoc cref="Detect(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    public OcrResult Detect(string path, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return Detect(path, options, null, cancellationToken);
    }

    /// <inheritdoc cref="Detect(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    // progress is deliberately not optional: with a default it would make Detect(path, options)
    // ambiguous against the overload above, which is the same call with everything defaulted.
    public OcrResult Detect(string path, OcrOptions options, IProgress<(int Completed, int Total)>? progress, CancellationToken cancellationToken = default)
    {
        // Decoding comes before any stage and is not cheap — a quarter of a second for a large
        // page — so it is worth not starting it for a caller who has already given up.
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(path)) throw new FileNotFoundException($"Could not find image to process: '{path}'.", path);

        using var originSrc = SKBitmap.Decode(path);
        return Detect(originSrc, options, progress, cancellationToken);
    }

    /// <inheritdoc cref="Detect(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    public OcrResult Detect(SKBitmap originSrc, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return Detect(originSrc, options, null, cancellationToken);
    }

    /// <summary>
    ///     Runs the detection.
    /// </summary>
    /// <param name="originSrc"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken">
    ///     Observed at every stage boundary, between crops within the angle-classification and
    ///     recognition stages, and inside each ONNX run itself: every inference carries a
    ///     <see cref="RunOptions" /> whose terminate flag the runtime reads once per kernel.
    /// </param>
    /// <param name="progress">
    ///     Reported during recognition as (lines recognised, lines detected). Nothing is reported
    ///     before detection finishes, because the line count is not known until then.
    /// </param>
    /// <exception cref="OperationCanceledException">
    ///     <paramref name="cancellationToken" /> was cancelled before the next stage or crop.
    /// </exception>
    // progress is deliberately not optional: see the note on the path overload above.
    public OcrResult Detect(SKBitmap originSrc, OcrOptions options, IProgress<(int Completed, int Total)>? progress, CancellationToken cancellationToken = default)
    {
        using var input = PrepareDetectorInput(originSrc, options, cancellationToken);
        return DetectOnce(input,
            options.BoxScoreThresh, options.BoxThresh, options.UnClipRatio,
            options.DoAngle, options.MostAngle,
            options.ReturnWordBox, options.ReturnSingleCharBox, options.MergeSameLineTextBoxes,
            options.TextScore, options.ClsThresh,
            options.ClsPreserveAspectRatio,
            options.RecMaxDegreeOfParallelism,
            progress,
            cancellationToken);
    }
    #endregion

    #region DetectAsync
    /// <inheritdoc cref="DetectAsync(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    public Task<OcrResult> DetectAsync(SKBitmap originSrc, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return DetectAsync(originSrc, options, null, cancellationToken);
    }

    /// <summary>
    ///     Awaits a <see cref="Detect(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    ///     on the thread pool. Use it to keep a UI thread responsive; the token and
    ///     <paramref name="progress" /> behave exactly as they do on the synchronous call.
    /// </summary>
    /// <remarks>
    ///     This offloads the work rather than freeing a thread — OCR here is CPU-bound from end to
    ///     end, through ONNX inference, Skia resampling, contour finding and CTC decoding alike, so
    ///     there is no thread to give back and no throughput to gain on a server.
    ///     <para>
    ///         ONNX Runtime's <c>InferenceSession.RunAsync</c> would not change that. It schedules the
    ///         same blocking <c>Run</c> onto the intra-op thread pool
    ///         (<c>InferenceSession::RunAsync</c> in <c>inference_session.cc</c>) — <c>Task.Run</c> over a
    ///         pool that is meanwhile trying to parallelize the inference, which is why it rejects a
    ///         session whose intra-op degree of parallelism is below 2. Its C# binding also requires
    ///         every output to be preallocated at exactly the right shape, and the recognizer's time
    ///         dimension is not known before the run. So it is deliberately not used here.
    ///     </para>
    /// </remarks>
    // progress is deliberately not optional: with a default it would make
    // DetectAsync(originSrc, options) ambiguous against the token-only overload above.
    public Task<OcrResult> DetectAsync(SKBitmap originSrc, OcrOptions options, IProgress<(int Completed, int Total)>? progress, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Detect(originSrc, options, progress, cancellationToken), cancellationToken);
    }

    /// <inheritdoc cref="DetectAsync(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    public Task<OcrResult> DetectAsync(string path, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return DetectAsync(path, options, null, cancellationToken);
    }

    /// <inheritdoc cref="DetectAsync(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    // progress is deliberately not optional: see the note on the SKBitmap overload above.
    public Task<OcrResult> DetectAsync(string path, OcrOptions options, IProgress<(int Completed, int Total)>? progress, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Detect(path, options, progress, cancellationToken), cancellationToken);
    }
    #endregion

    #region DetectBoxesAsync
    /// <summary>
    ///     Awaits a <see cref="DetectBoxes(SKBitmap, OcrOptions, CancellationToken)" /> on the thread pool. See the remarks on
    ///     <see cref="DetectAsync(SKBitmap, OcrOptions, IProgress{ValueTuple{int, int}}, CancellationToken)" />
    ///     for what awaiting does and does not buy you.
    /// </summary>
    public Task<IReadOnlyList<TextBox>> DetectBoxesAsync(SKBitmap originSrc, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => DetectBoxes(originSrc, options, cancellationToken), cancellationToken);
    }

    /// <inheritdoc cref="DetectBoxesAsync(SKBitmap, OcrOptions, CancellationToken)" />
    public Task<IReadOnlyList<TextBox>> DetectBoxesAsync(string path, OcrOptions options, CancellationToken cancellationToken = default)
    {
        return Task.Run(() => DetectBoxes(path, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region DetectBoxes
    /// <summary>
    ///     Runs the detection stage only and returns the raw text boxes, skipping angle
    ///     classification and recognition. Mirrors Python rapidocr's
    ///     <c>ocr(image, use_det=True, use_cls=False, use_rec=False)</c> call. Useful when
    ///     you need layout boxes before deciding how to crop and OCR the image (e.g. split
    ///     a scan into columns or per-region passes).
    /// </summary>
    /// <param name="path">Path to the source image.</param>
    /// <param name="options">
    ///     Detection options. Recognition-only fields (TextScore,
    ///     ReturnWordBox, ClsThresh, etc.) are ignored on this path.
    /// </param>
    /// <param name="cancellationToken"></param>
    /// <returns>Boxes in source-image coordinates, sorted in reading order.</returns>
    public IReadOnlyList<TextBox> DetectBoxes(string path, OcrOptions options, CancellationToken cancellationToken = default)
    {
        // As in Detect(string, ...): do not decode on behalf of a caller who has already given up.
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(path)) throw new FileNotFoundException($"Could not find image to process: '{path}'.", path);

        using var originSrc = SKBitmap.Decode(path);
        return DetectBoxes(originSrc, options, cancellationToken);
    }

    /// <summary>
    ///     Runs the detection stage only and returns the raw text boxes, skipping angle
    ///     classification and recognition.
    /// </summary>
    public IReadOnlyList<TextBox> DetectBoxes(SKBitmap originSrc, OcrOptions options, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var input = PrepareDetectorInput(originSrc, options, cancellationToken);
        var textBoxes = _textDetector.GetTextBoxes(input.Bitmap, input.Scale,
            options.BoxScoreThresh, options.BoxThresh, options.UnClipRatio, cancellationToken) ?? [];

        // Terminate only reaches the inference, and the stage does not end there: contour
        // finding, per-contour scoring, unclipping and sorting all run afterwards in managed
        // code. Without this the boxes would still be mapped and returned as a complete result
        // to a caller who has already given up. DetectOnce checks at the same point.
        cancellationToken.ThrowIfCancellationRequested();

        // Map from letterboxed-image space back into the original image's space.
        return
        [
            .. textBoxes.Select(box => new TextBox
            {
                BoxPoints = input.MapToOriginal(box.BoxPoints),
                Score = box.Score
            })
        ];
    }
    #endregion

    #region PrepareDetectorInput
    /// <summary>
    ///     Prepares the bitmap and coordinate transforms required by the detector.
    /// </summary>
    /// <param name="originSrc">The original source bitmap.</param>
    /// <param name="options">The OCR options.</param>
    /// <param name="cancellationToken">
    ///     Observed between the steps below. These run before the first stage and can dominate the
    ///     call on a large image — padding a 5184x6708 page allocates and blits some 140MB, around
    ///     900ms — so a caller who has already given up should not be made to wait the whole of it
    ///     out. Each step is a single Skia operation and so is not itself interruptible; a step
    ///     boundary is the finest granularity available here.
    /// </param>
    private static DetectorInput PrepareDetectorInput(SKBitmap originSrc, OcrOptions options, CancellationToken cancellationToken = default)
    {
        // Before anything is allocated, which is the whole point on a large page.
        cancellationToken.ThrowIfCancellationRequested();

        var outerPadding = Math.Max(0, options.Padding);
        var outerPadded = originSrc;
        SKBitmap? ownedOuter = null;
        SKBitmap? ownedBounded = null;
        SKBitmap? ownedLetterbox = null;

        // Everything that can allocate is inside, so an exception from any step — cancellation or
        // otherwise — takes the bitmaps already allocated with it. Previously only the scale
        // computation was guarded, and a throw from either resize leaked whatever came before it.
        try
        {
            if (outerPadding > 0)
            {
                ownedOuter = OcrUtils.MakePadding(originSrc, outerPadding);
                outerPadded = ownedOuter;
            }

            cancellationToken.ThrowIfCancellationRequested();

            // PP-OCR resize_image_within_bounds: bring the input within [MinSideLen, MaxSideLen]
            // before any further processing. Skipped when caller forces legacy behavior with
            // ImgResize > 0 (so existing callers keep their pixel-for-pixel detector input).
            var bounded = outerPadded;
            if (options.ImgResize <= 0)
            {
                bounded = OcrUtils.ResizeImageWithinBounds(outerPadded, options.MinSideLen, options.MaxSideLen, out var boundOwned);
                if (boundOwned) ownedBounded = bounded;
            }

            cancellationToken.ThrowIfCancellationRequested();

            var letterboxed = OcrUtils.ApplyVerticalLetterbox(bounded, options.WidthHeightRatio, options.MinHeight, out var letterboxTop);
            ownedLetterbox = !ReferenceEquals(letterboxed, bounded) ? letterboxed : null;

            cancellationToken.ThrowIfCancellationRequested();

            ScaleParam scale;
            if (options.ImgResize > 0)
            {
                // Legacy path: explicit max-side cap. Caps at source size for tiny
                // images so 23x36 single-char crops aren't upscaled into giant inputs.
                var originMaxSide = Math.Max(originSrc.Width, originSrc.Height);
                var resize = options.ImgResize > originMaxSide ? originMaxSide : options.ImgResize;
                resize += 2 * outerPadding;
                scale = ScaleParam.GetScaleParam(letterboxed, resize);
            }
            else
            {
                // Python-style: scale short side up to LimitSideLen (default 736),
                // matching rapidocr-python's Det.limit_type="min" config.
                scale = ScaleParam.GetAdaptiveScaleParam(letterboxed, options.LimitSideLen);
            }

            // Bound ratio = pre-resize size / bounded size, per axis (the two sides are
            // rounded to /32 independently, so they can differ). This is Python rapidocr's
            // ratio_w / ratio_h from resize_image_within_bounds, used to map detector-space
            // coordinates back up into the original image. When ResizeImageWithinBounds was a
            // no-op (typical inputs, or the legacy ImgResize path), bounded == outerPadded so
            // both ratios are exactly 1.
            var boundRatioW = outerPadded.Width / (float)bounded.Width;
            var boundRatioH = outerPadded.Height / (float)bounded.Height;

            return new DetectorInput(letterboxed, scale, outerPadding, letterboxTop,
                boundRatioW, boundRatioH, originSrc.Width, originSrc.Height,
                ownedOuter, ownedBounded, ownedLetterbox);
        }
        catch
        {
            ownedLetterbox?.Dispose();
            ownedBounded?.Dispose();
            ownedOuter?.Dispose();
            throw;
        }
    }
    #endregion

    /// <summary>
    ///     Holds the prepared detector image, coordinate transforms and owned bitmaps.
    /// </summary>
    private readonly struct DetectorInput : IDisposable
    {
        #region Fields and Properties
        /// <summary>
        ///     Prepared image submitted to the detector.
        /// </summary>
        public readonly SKBitmap Bitmap;
        /// <summary>
        ///     Detector input scaling parameters.
        /// </summary>
        public readonly ScaleParam Scale;
        /// <summary>
        ///     Padding added around the original image.
        /// </summary>
        private readonly int _outerPadding;
        /// <summary>
        ///     Padding added above the bounded image.
        /// </summary>
        private readonly int _letterboxTop;
        /// <summary>
        ///     Horizontal ratio from bounded to original padded coordinates.
        /// </summary>
        private readonly float _boundRatioW;
        /// <summary>
        ///     Vertical ratio from bounded to original padded coordinates.
        /// </summary>
        private readonly float _boundRatioH;
        /// <summary>
        ///     Width of the original image.
        /// </summary>
        private readonly int _originWidth;
        /// <summary>
        ///     Height of the original image.
        /// </summary>
        private readonly int _originHeight;
        /// <summary>
        ///     Owned outer-padded bitmap, when allocated.
        /// </summary>
        private readonly SKBitmap? _ownedOuter;
        /// <summary>
        ///     Owned bounded bitmap, when allocated.
        /// </summary>
        private readonly SKBitmap? _ownedBounded;
        /// <summary>
        ///     Owned letterboxed bitmap, when allocated.
        /// </summary>
        private readonly SKBitmap? _ownedLetterbox;
        #endregion

        #region Constructor
        /// <summary>
        ///     Initializes the prepared image, mapping data and owned resources.
        /// </summary>
        public DetectorInput(SKBitmap bitmap, ScaleParam scale, int outerPadding, int letterboxTop,
            float boundRatioW, float boundRatioH, int originWidth, int originHeight,
            SKBitmap? ownedOuter, SKBitmap? ownedBounded, SKBitmap? ownedLetterbox)
        {
            Bitmap = bitmap;
            Scale = scale;
            _outerPadding = outerPadding;
            _letterboxTop = letterboxTop;
            _boundRatioW = boundRatioW;
            _boundRatioH = boundRatioH;
            _originWidth = originWidth;
            _originHeight = originHeight;
            _ownedOuter = ownedOuter;
            _ownedBounded = ownedBounded;
            _ownedLetterbox = ownedLetterbox;
        }
        #endregion

        #region MapToOriginal
        /// <summary>
        ///     Maps detector coordinates back to a new array in the original image space.
        /// </summary>
        public SKPointI[] MapToOriginal(IReadOnlyList<SKPointI> points)
        {
            var mapped = new SKPointI[points.Count];
            for (var p = 0; p < points.Count; p++)
            {
                mapped[p] = points[p];
                MapPointToOriginal(ref mapped[p], _outerPadding, _letterboxTop,
                    _boundRatioW, _boundRatioH, _originWidth, _originHeight);
            }
            return mapped;
        }
        #endregion

        #region Dispose
        /// <summary>
        ///     Releases the intermediate bitmaps owned by this input.
        /// </summary>
        public void Dispose()
        {
            _ownedLetterbox?.Dispose();
            _ownedBounded?.Dispose();
            _ownedOuter?.Dispose();
        }
        #endregion
    }

    #region DetectOnce
    /// <summary>
    ///     Runs detection, orientation classification and recognition on prepared input.
    /// </summary>
    private OcrResult DetectOnce(in DetectorInput input, float boxScoreThresh,
        float boxThresh, float unClipRatio, bool doAngle, bool mostAngle,
        bool returnWordBox, bool returnSingleCharBox, bool mergeSameLineTextBoxes,
        float textScore, float clsThresh, bool clsPreserveAspectRatio, int recMaxDegreeOfParallelism,
        IProgress<(int Completed, int Total)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var src = input.Bitmap;

        // Start detect
        var sw = ValueStopwatch.StartNew();

        cancellationToken.ThrowIfCancellationRequested();

        // step: dbNet getTextBoxes
        var textBoxes = _textDetector.GetTextBoxes(src, input.Scale, boxScoreThresh, boxThresh, unClipRatio,
            cancellationToken) ?? [];
        if (mergeSameLineTextBoxes)
            textBoxes = MergeSameLineTextBoxes(textBoxes);

        var dbNetTime = sw.ElapsedMilliseconds;

        // Cheapest place to abandon a page: detection is done, but the per-line stages that
        // dominate the cost have not started, and no crops have been allocated yet.
        cancellationToken.ThrowIfCancellationRequested();

        // getPartImages: capture crop bookkeeping when word boxes are requested.
        // Both overloads now dispose partial results internally if a crop throws midway.
        SKBitmap[] partImages;
        CropContext[] cropContexts;
        if (returnWordBox)
        {
            (partImages, cropContexts) = OcrUtils.GetPartImagesWithContext(src, textBoxes);
        }
        else
        {
            partImages = OcrUtils.GetPartImages(src, textBoxes);
            cropContexts = [];
        }

        // step: angleNet getAngles
        IReadOnlyList<Angle> angles;
        IReadOnlyList<TextLine> textLines;

        try
        {
            angles = _textClassifier.GetAngles(partImages, doAngle, mostAngle, clsPreserveAspectRatio,
                cancellationToken);

            // Rotate partImgs only if the classifier is confident enough (Python <c>cls_thresh</c>).
            // Without this gate, low-confidence flips wrongly invert clean upright text and the
            // recognizer produces garbage like "1997" → "L66" or "This" → "s".
            for (var i = 0; i < partImages.Length; ++i)
                switch (angles[i].Index)
                {
                    case 1 when angles[i].Score >= clsThresh:
                    {
                        var original = partImages[i];
                        partImages[i] = OcrUtils.BitmapRotateClockWise180(original);
                        original.Dispose();
                        break;
                    }
                    case 1:
                        // Below threshold, treat as no-flip for downstream consumers / word-box mapping.
                        angles[i].Index = 0;
                        break;
                }

            // step: crnnNet getTextLines
            textLines = _textRecognizer.GetTextLines(partImages, recMaxDegreeOfParallelism, progress, cancellationToken);
        }
        finally
        {
            // Cancellation unwinds through here as well. The crops are native Skia bitmaps, so
            // leaking them on an abandoned page would be the one lasting cost of giving up.
            foreach (var bmp in partImages) bmp.Dispose();
        }

        var textBlocks = new TextBlock[textLines.Count];

        for (var i = 0; i < textLines.Count; ++i)
        {
            var textBox = textBoxes[i];
            var angle = angles[i];
            var textLine = textLines[i];

            WordBox[]? wordResults = null;
            if (returnWordBox)
            {
                wordResults = CalRecBoxes.Build(
                    textLine,
                    cropContexts[i],
                    cls180: angle.Index == 1,
                    returnSingleCharBox: returnSingleCharBox);

                if (wordResults is not null)
                    for (var wordIndex = 0; wordIndex < wordResults.Length; wordIndex++)
                    {
                        var word = wordResults[wordIndex];
                        wordResults[wordIndex] = new WordBox
                        {
                            Text = word.Text,
                            Score = word.Score,
                            BoxPoints = input.MapToOriginal(word.BoxPoints)
                        };
                    }
            }

            textBlocks[i] = new TextBlock
            {
                BoxPoints = input.MapToOriginal(textBox.BoxPoints),
                BoxScore = textBox.Score,
                AngleIndex = angle.Index,
                AngleScore = angle.Score,
                AngleTime = angle.Time,
                Chars = textLine.Chars,
                CharScores = textLine.CharScores,
                WordResults = wordResults,
                CrnnTime = textLine.Time,
                BlockTime = angle.Time + textLine.Time,
                Text = GetText(textLine.Chars)
            };
        }

        // PP-OCR-style filtering: drop blocks with empty recognized text or
        // average char score below `textScore`.
        var filteredBlocks = new List<TextBlock>(textBlocks.Length);
        foreach (var block in textBlocks)
        {
            if (block.Chars is null || block.Chars.Count == 0) continue;

            var text = block.Text;
            if (string.IsNullOrWhiteSpace(text)) continue;

            if (textScore > 0 && block.CharScores is { Count: > 0 })
            {
                float sum = 0;

                foreach (var charScore in block.CharScores)
                    sum += charScore;

                var avg = sum / block.CharScores.Count;
                if (avg < textScore) continue;
            }

            filteredBlocks.Add(block);
        }

        textBlocks = [.. filteredBlocks];

        var fullDetectTime = sw.ElapsedMilliseconds;

        var strRes = new StringBuilder();
        foreach (var x in textBlocks) strRes.AppendLine(x.Text);

        return new OcrResult
        {
            TextBlocks = textBlocks,
            DbNetTime = (float)dbNetTime,
            DetectTime = (float)fullDetectTime,
            StrRes = strRes.ToString()
        };
    }
    #endregion

    #region MergeSameLineTextBoxes
    /// <summary>
    ///     Joins nearby detected boxes whose vertical positions indicate that they belong to the same text line.
    /// </summary>
    private static IReadOnlyList<TextBox> MergeSameLineTextBoxes(IReadOnlyList<TextBox> textBoxes)
    {
        if (textBoxes.Count < 2) return textBoxes;

        var bounds = textBoxes.Select(box =>
        {
            var points = box.BoxPoints;
            return (
                Left: points.Min(point => point.X),
                Top: points.Min(point => point.Y),
                Right: points.Max(point => point.X),
                Bottom: points.Max(point => point.Y));
        }).ToArray();
        var parents = Enumerable.Range(0, textBoxes.Count).ToArray();

        int FindRoot(int index)
        {
            while (parents[index] != index)
            {
                parents[index] = parents[parents[index]];
                index = parents[index];
            }

            return index;
        }

        for (var i = 0; i < bounds.Length; i++)
        for (var j = i + 1; j < bounds.Length; j++)
        {
            var first = bounds[i];
            var second = bounds[j];
            var firstHeight = first.Bottom - first.Top;
            var secondHeight = second.Bottom - second.Top;
            var smallerHeight = Math.Min(firstHeight, secondHeight);
            if (smallerHeight <= 0) continue;

            var verticalOverlap = Math.Max(0, Math.Min(first.Bottom, second.Bottom) - Math.Max(first.Top, second.Top));
            var maxHeight = Math.Max(firstHeight, secondHeight);
            var horizontalGap = Math.Max(0, Math.Max(first.Left, second.Left) - Math.Min(first.Right, second.Right));
            if (verticalOverlap / (float)smallerHeight < 0.5f ||
                Math.Abs(first.Bottom - second.Bottom) > maxHeight * 0.5f ||
                horizontalGap > maxHeight * 2f)
                continue;

            var firstRoot = FindRoot(i);
            var secondRoot = FindRoot(j);
            if (firstRoot != secondRoot)
                parents[secondRoot] = firstRoot;
        }

        return
        [
            .. Enumerable.Range(0, textBoxes.Count)
                .GroupBy(FindRoot)
                .Select(group =>
                {
                    var indices = group.ToArray();
                    var left = indices.Min(index => bounds[index].Left);
                    var top = indices.Min(index => bounds[index].Top);
                    var right = indices.Max(index => bounds[index].Right);
                    var bottom = indices.Max(index => bounds[index].Bottom);

                    return new TextBox
                    {
                        BoxPoints =
                        [
                            new SKPointI(left, top),
                            new SKPointI(right, top),
                            new SKPointI(right, bottom),
                            new SKPointI(left, bottom)
                        ],
                        Score = indices.Min(index => textBoxes[index].Score)
                    };
                })
                .OrderBy(box => box.BoxPoints[0].Y)
                .ThenBy(box => box.BoxPoints[0].X)
        ];
    }
    #endregion

    #region MapPointToOriginal
    /// <summary>
    ///     Map a single detector-space point back into the original image's pixel space,
    ///     undoing the preprocessing transforms in reverse order. Mirrors Python rapidocr's
    ///     <c>map_boxes_to_original</c> (utils/process_img.py): remove the vertical letterbox,
    ///     rescale by the <see cref="OcrUtils.ResizeImageWithinBounds" /> bound ratio, then
    ///     remove the outer padding. The detector returns coordinates in letterboxed (bounded)
    ///     space, so without the rescale step boxes for images outside [MinSideLen, MaxSideLen]
    ///     come back in the wrong scale.
    /// </summary>
    /// <remarks>
    ///     Left-side letterbox padding is always 0 (only vertical letterboxing is applied), so
    ///     only Y is offset by <paramref name="letterboxTop" />. The mapped point is finally clamped
    ///     to <c>[0, originWidth] x [0, originHeight]</c>, matching the Python reference.
    /// </remarks>
    private static void MapPointToOriginal(ref SKPointI point, int outerPadding, int letterboxTop,
        float boundRatioW, float boundRatioH, int originWidth, int originHeight)
    {
        // letterboxed space -> bounded space: remove the vertical letterbox (left pad is 0).
        float x = point.X;
        float y = point.Y - letterboxTop;

        // bounded space -> outer-padded space: scale back up by the bound ratio.
        x *= boundRatioW;
        y *= boundRatioH;

        // outer-padded space -> original space: remove the outer padding.
        x -= outerPadding;
        y -= outerPadding;

        // Clamp to the original image bounds (Python map_boxes_to_original).
        point.X = Math.Clamp((int)MathF.Round(x), 0, originWidth);
        point.Y = Math.Clamp((int)MathF.Round(y), 0, originHeight);
    }
    #endregion

    #region GetText
    /// <summary>
    ///     Concatenates the recognized characters into text.
    /// </summary>
    private static string GetText(IReadOnlyList<string>? chars)
    {
        if (chars is null || chars.Count == 0) return string.Empty;

        return string.Concat(chars);
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Releases the detector, classifier and recognizer resources.
    /// </summary>
    public void Dispose()
    {
        _textClassifier.Dispose();
        _textRecognizer.Dispose();
        _textDetector.Dispose();
    }
    #endregion

    #region GetDefaultSessionOptions
    /// <summary>
    ///     Creates a new instance of SessionOptions configured with extended graph optimization and the specified
    ///     number of threads.
    /// </summary>
    /// <remarks>
    ///     The returned SessionOptions object has GraphOptimizationLevel set to
    ///     ORT_ENABLE_EXTENDED. Both InterOpNumThreads and IntraOpNumThreads are set to the value of
    ///     numThread.
    ///     <para>
    ///         No value of <paramref name="numThread" /> weakens cancellation: it is built on
    ///         <see cref="RunOptions.Terminate" />, which the executor reads on whichever thread walks the
    ///         graph, so even <c>numThread: 1</c> stays interruptible mid-inference.
    ///     </para>
    /// </remarks>
    /// <param name="numThread">
    ///     The number of threads to use for both inter- and intra-operation parallelism. If set to 0, the default
    ///     thread count is used.
    /// </param>
    /// <returns>
    ///     A SessionOptions instance with extended graph optimization enabled and thread counts set according to the
    ///     specified value.
    /// </returns>
    public static SessionOptions GetDefaultSessionOptions(int numThread = 0)
    {
        var op = new SessionOptions();
        op.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_EXTENDED;
        op.InterOpNumThreads = numThread;
        op.IntraOpNumThreads = numThread;
        return op;
    }
    #endregion
}