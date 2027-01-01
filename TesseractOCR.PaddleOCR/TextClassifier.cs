//
// TextClassifier.cs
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
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
// ReSharper disable UnusedMember.Global

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Classifies the orientation of cropped text lines.
/// </summary>
public sealed class TextClassifier : IDisposable
{
    #region Fields
    /// <summary>
    ///     Fallback width for models with dynamic input dimensions.
    /// </summary>
    private const int DefaultAngleDstWidth = 192;

    /// <summary>
    ///     Fallback height for models with dynamic input dimensions.
    /// </summary>
    private const int DefaultAngleDstHeight = 48;

    /// <summary>
    ///     Number of orientation classes.
    /// </summary>
    private const int AngleCols = 2;

    /// <summary>
    ///     Logger for classifier diagnostics.
    /// </summary>
    private readonly ILogger? _logger;

    /// <summary>
    ///     Pixel-space normalization means.
    /// </summary>
    private static readonly float[] MeanValues = [127.5F, 127.5F, 127.5F];

    /// <summary>
    ///     Inverse pixel-space normalization standard deviations.
    /// </summary>
    private static readonly float[] NormValues = [1.0F / 127.5F, 1.0F / 127.5F, 1.0F / 127.5F];

    // Fixed dimensions come from model metadata; dynamic models use the fallback dimensions.
    /// <summary>
    ///     Input width required by the classifier.
    /// </summary>
    private int _angleDstWidth = DefaultAngleDstWidth;

    /// <summary>
    ///     Input height required by the classifier.
    /// </summary>
    private int _angleDstHeight = DefaultAngleDstHeight;

    /// <summary>
    ///     Loaded classifier inference session.
    /// </summary>
    private InferenceSession _angleNet = null!;

    /// <summary>
    ///     Name of the classifier input tensor.
    /// </summary>
    private string _inputName = null!;
    #endregion

    #region Constructors
    /// <summary>
    ///     Creates a classifier without logging.
    /// </summary>
    public TextClassifier() : this(null)
    {
    }

    /// <summary>
    ///     Creates a classifier with optional logging.
    /// </summary>
    /// <param name="logger">The logger for classifier diagnostics, or null to disable logging.</param>
    public TextClassifier(ILogger? logger)
    {
        _logger = logger;
    }
    #endregion

    #region InitModel
    /// <summary>
    ///     Loads the classifier model with the specified session options.
    /// </summary>
    public void InitModel(string path, SessionOptions op)
    {
        OcrLog.LoadModel(_logger, "classifier", () =>
        {
            if (!File.Exists(path)) throw new FileNotFoundException($"Classifier model file does not exist: '{path}'.");

            _angleNet = new InferenceSession(path, op);
            _inputName = _angleNet.InputMetadata.Keys.First();

            // NCHW input: dims[2] is height, dims[3] is width. A dimension of -1 means
            // dynamic, in which case we keep the legacy 48x192 default.
            var dims = _angleNet.InputMetadata[_inputName].Dimensions;
            if (dims is not { Length: 4 }) return;
            if (dims[2] > 0) _angleDstHeight = dims[2];
            if (dims[3] > 0) _angleDstWidth = dims[3];
        });
    }

    /// <summary>
    ///     Loads the classifier model with default session options.
    /// </summary>
    public void InitModel(string path, int numThread)
    {
        using var sessionOptions = Ocr.GetDefaultSessionOptions(numThread);
        InitModel(path, sessionOptions);
    }
    #endregion

    #region GetAngles
    /// <summary>
    ///     Classifies the orientation of each crop, optionally using the majority orientation.
    /// </summary>
    /// <param name="partImgs">The list of image crops to classify.</param>
    /// <param name="doAngle">Whether to perform angle classification.</param>
    /// <param name="mostAngle">Whether to use the majority orientation.</param>
    /// <param name="preserveAspectRatio">Whether to preserve the aspect ratio during resizing.</param>
    /// <param name="cancellationToken">
    ///     Observed between crops and, via <see cref="RunOptions.Terminate" />, within each crop's own
    ///     inference. Only meaningful when <paramref name="doAngle" /> is set; the no-angle path does
    ///     no work to interrupt.
    /// </param>
    public IReadOnlyList<Angle> GetAngles(IReadOnlyList<SKBitmap> partImgs, bool doAngle, bool mostAngle,
        bool preserveAspectRatio = false, CancellationToken cancellationToken = default)
    {
        var angles = new Angle[partImgs.Count];
        if (doAngle)
        {
            for (var i = 0; i < partImgs.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                angles[i] = GetAngle(partImgs[i], preserveAspectRatio, cancellationToken);
            }

            // Most Possible AngleIndex
            if (!mostAngle) return angles;
            var sum = angles.Sum(a => a.Index);
            double halfPercent = angles.Length / 2.0f;

            var mostAngleIndex = sum < halfPercent ? 0 : 1; // All angles set to 0 or 1
            _logger?.LogDebug("Using majority orientation {OrientationIndex} for {CropCount} crops", mostAngleIndex, angles.Length);
            foreach (var angle in angles) angle.Index = mostAngleIndex;
        }
        else
        {
            for (var i = 0; i < partImgs.Count; i++)
                angles[i] = new Angle
                {
                    Index = -1,
                    Score = 0F
                };
        }

        return angles;
    }
    #endregion

    #region GetAngle
    /// <summary>
    ///     Classifies a crop using the default preprocessing.
    /// </summary>
    public Angle GetAngle(SKBitmap src) => GetAngle(src, preserveAspectRatio: false);

    /// <summary>
    ///     Classifies a crop using the specified preprocessing.
    /// </summary>
    /// <param name="src">The source image to classify.</param>
    /// <param name="preserveAspectRatio">Whether to preserve the aspect ratio during resizing.</param>
    /// <param name="cancellationToken">
    ///     Observed before the run and, through <see cref="RunOptions.Terminate" />, during it.
    /// </param>
    /// <exception cref="OperationCanceledException">
    ///     <paramref name="cancellationToken" /> was cancelled before or during the inference.
    /// </exception>
    public Angle GetAngle(SKBitmap src, bool preserveAspectRatio, CancellationToken cancellationToken = default)
    {
        var sw = ValueStopwatch.StartNew();
        Tensor<float> inputTensors;

        if (preserveAspectRatio)
        {
            // PP-OCR cls preprocessing (Python ch_ppocr_cls/main.py:83-106):
            //   1. resize preserving aspect to (resized_w, _angleDstHeight) where
            //      resized_w = min(_angleDstWidth, ceil(_angleDstHeight * w/h))
            //   2. zero-pad in normalized space (right side stays 0 in the [-1,1] tensor)
            //
            // In raw pixel space, "normalized 0" corresponds to midgray (127.5). So we
            // clear the canvas to midgray BEFORE drawing the resized strip, then run
            // the standard (pixel - 127.5) / 127.5 normalization on the whole image.
            var ratio = src.Width / (float)src.Height;
            var resizedW = Math.Min(_angleDstWidth, (int)Math.Ceiling(_angleDstHeight * ratio));
            resizedW = Math.Max(resizedW, 1);

            var angleInfo = new SKImageInfo(_angleDstWidth, _angleDstHeight, SKColorType.Bgra8888, SKAlphaType.Opaque);
            using var resized = src.Resize(new SKSizeI(resizedW, _angleDstHeight), OcrUtils.NetworkSampling);
            using var angleImg = new SKBitmap(angleInfo);
            using (var canvas = new SKCanvas(angleImg))
            {
                canvas.Clear(new SKColor(128, 128, 128));
                canvas.DrawBitmap(resized, 0, 0, OcrUtils.NetworkSampling);
            }
            inputTensors = OcrUtils.SubtractMeanNormalize(angleImg, MeanValues, NormValues);
        }
        else
        {
            // Legacy: non-uniform stretch to (_angleDstWidth, _angleDstHeight) with
            // Mitchell cubic.
            using var angleImg = src.Resize(new SKSizeI(_angleDstWidth, _angleDstHeight), new SKSamplingOptions(SKCubicResampler.Mitchell));
            inputTensors = OcrUtils.SubtractMeanNormalize(angleImg, MeanValues, NormValues);
        }

        IReadOnlyCollection<NamedOnnxValue> inputs =
        [
            NamedOnnxValue.CreateFromTensor(_inputName, inputTensors)
        ];

        try
        {
            using var results = OrtRun.Run(_angleNet, inputs, cancellationToken);
            var outputTensor = results[0];

            ReadOnlySpan<float> outputData;
            if (outputTensor.AsTensor<float>() is DenseTensor<float> dt)
                outputData = dt.Buffer.Span;
            else
                outputData = [.. outputTensor.AsEnumerable<float>()];

            var angle = ScoreToAngle(outputData, AngleCols);
            angle.Time = (float)sw.ElapsedMilliseconds;
            return angle;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogError(ex, "Text orientation classification failed");
            throw;
        }
    }
    #endregion

    #region ScoreToAngle
    /// <summary>
    ///     Selects the orientation with the highest classifier score.
    /// </summary>
    private static Angle ScoreToAngle(ReadOnlySpan<float> srcData, int angleColumns)
    {
        var angleIndex = 0;
        var maxValue = srcData[0];

        for (var i = 1; i < angleColumns; ++i)
        {
            var current = srcData[i];
            if (current > maxValue)
            {
                angleIndex = i;
                maxValue = current;
            }
        }

        return new Angle
        {
            Index = angleIndex,
            Score = maxValue
        };
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Releases the classifier inference session.
    /// </summary>
    public void Dispose()
    {
        // See TextRecognizer.Dispose: null until InitModel has run.
        _angleNet?.Dispose();
    }
    #endregion
}