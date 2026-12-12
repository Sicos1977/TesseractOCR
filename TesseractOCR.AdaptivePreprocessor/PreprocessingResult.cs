//
// PreprocessingResult.cs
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

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Contains the preprocessed PNG and the operations applied to it.
/// </summary>
public sealed class PreprocessingResult
{
    #region Properties
    /// <summary>
    ///     Gets the processed image encoded as lossless PNG.
    /// </summary>
    public byte[] ProcessedImageBytes { get; }

    /// <summary>
    ///     Gets whether the adaptive low-quality branch was selected.
    /// </summary>
    public bool DetectedAsLowContrastOrPhoto { get; }

    /// <summary>
    ///     Gets the resize factor after deskew and optional trimming, excluding canvas and border padding.
    /// </summary>
    public double AppliedScaleFactor { get; }

    /// <summary>
    ///     Gets whether deskew applied a nonzero rotation.
    /// </summary>
    public bool SkewAngleCorrected { get; }

    /// <summary>
    ///     Gets the final PNG width in pixels, including canvas and border padding.
    /// </summary>
    public int OutputWidth { get; }

    /// <summary>
    ///     Gets the final PNG height in pixels, including canvas and border padding.
    /// </summary>
    public int OutputHeight { get; }

    /// <summary>
    ///     Gets the output resolution in dots per inch, or zero when unspecified.
    /// </summary>
    public int OutputDpi { get; }

    /// <summary>
    ///     Gets the heuristic output quality score from 0.0 (very poor) to 1.0 (no detected quality penalties).
    /// </summary>
    /// <remarks>
    ///     This is not an OCR accuracy probability or a comparison with the original image.
    /// </remarks>
    public double QualityConfidence { get; }

    /// <summary>
    ///     Gets diagnostic warnings explaining detected contrast, brightness, sharpness or resolution problems.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>
    ///     Gets whether the heuristic quality score is at least 0.60 and the output is recommended for OCR.
    /// </summary>
    public bool IsRecommendedForOcr => QualityConfidence >= 0.60;
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a preprocessing result.
    /// </summary>
    public PreprocessingResult(byte[] processedImageBytes, bool detectedAsLowContrastOrPhoto, double appliedScaleFactor, bool skewAngleCorrected, int outputWidth, int outputHeight, int outputDpi, double qualityConfidence, IReadOnlyList<string> warnings)
    {
        if (double.IsNaN(qualityConfidence) || qualityConfidence < 0 || qualityConfidence > 1)
            throw new ArgumentOutOfRangeException(nameof(qualityConfidence));
        if (warnings == null)
            throw new ArgumentNullException(nameof(warnings));

        ProcessedImageBytes = processedImageBytes ?? throw new ArgumentNullException(nameof(processedImageBytes));
        DetectedAsLowContrastOrPhoto = detectedAsLowContrastOrPhoto;
        AppliedScaleFactor = appliedScaleFactor;
        SkewAngleCorrected = skewAngleCorrected;
        OutputWidth = outputWidth;
        OutputHeight = outputHeight;
        OutputDpi = outputDpi;
        QualityConfidence = qualityConfidence;
        Warnings = new List<string>(warnings).AsReadOnly();
    }
    #endregion
}