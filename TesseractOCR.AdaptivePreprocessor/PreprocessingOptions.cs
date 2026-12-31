//
// PreprocessingOptions.cs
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

using ImageMagick;

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Controls adaptive document image preprocessing.
/// </summary>
public sealed class PreprocessingOptions
{
    #region Properties
    /// <summary>
    ///     Gets or sets the zone to crop in original source-image pixels before any preprocessing; null uses the entire image.
    /// </summary>
    /// <remarks>
    ///     X/Y start at the top-left of the decoded source. Width and height must be positive and the zone must
    ///     lie entirely inside that image. Coordinates depend on the source pixel resolution, not TargetResolution.
    ///     For the same physical zone on a resampled scan, scale X, Y, width and height by new DPI / original DPI.
    ///     Output and OCR coordinates are relative to the processed crop, not the original page.
    /// </remarks>
    public IMagickGeometry? RegionOfInterest { get; set; }

    /// <summary>
    ///     Gets or sets whether to run preprocessing even when the input passes the conservative ready-for-OCR check.
    /// </summary>
    public bool ForceProcessing { get; set; }

    /// <summary>
    ///     Gets or sets whether to use problem-based cleanup instead of the default cleanup route.
    /// </summary>
    /// <remarks>Defaults to false. Validate OCR results on representative documents before enabling.</remarks>
    public bool UseProblemBasedCleanup { get; set; }

    /// <summary>
    ///     Gets or sets the output resolution; null preserves legacy width-based scaling.
    /// </summary>
    public OcrResolution? TargetResolution { get; set; } = OcrResolution.Dpi300;

    /// <summary>
    ///     Gets or sets the exact output paper size; requires a target resolution.
    /// </summary>
    public PaperFormat? TargetPaperFormat { get; set; }

    /// <summary>
    ///     Gets or sets the output paper orientation.
    /// </summary>
    public PageOrientation Orientation { get; set; } = PageOrientation.Portrait;

    /// <summary>
    ///     Gets or sets the image anchor on the output paper canvas.
    /// </summary>
    public CanvasAlignment Alignment { get; set; } = CanvasAlignment.Center;

    /// <summary>
    ///     Gets or sets whether to trim empty margins before fitting the paper canvas.
    /// </summary>
    public bool TrimExcessMargins { get; set; }

    /// <summary>
    ///     Gets or sets the minimum target width in pixels.
    /// </summary>
    public int TargetMinWidth { get; set; } = 2500;

    /// <summary>
    ///     Gets or sets the resolution threshold for scaling.
    /// </summary>
    public int MinDpi { get; set; } = 250;

    /// <summary>
    ///     Gets or sets the normalized brightness threshold.
    /// </summary>
    public double BrightnessThreshold { get; set; } = 0.75;

    /// <summary>
    ///     Gets or sets the normalized contrast standard deviation threshold.
    /// </summary>
    public double ContrastStdDevThreshold { get; set; } = 0.18;

    /// <summary>
    ///     Gets or sets whether to automatically deskew the image.
    /// </summary>
    public bool EnableDeskew { get; set; } = true;

    /// <summary>
    ///     Gets or sets the deskew threshold as a percentage.
    /// </summary>
    public double DeskewThresholdPercentage { get; set; } = 40.0;

    /// <summary>
    ///     Gets or sets the width of the white border in pixels.
    /// </summary>
    public int BorderPaddingPixels { get; set; } = 20;

    /// <summary>
    ///     Gets or sets whether to remove shadows from low-quality images.
    /// </summary>
    public bool EnableShadowRemoval { get; set; } = true;

    /// <summary>
    ///     Gets or sets whether to produce 1-bit output, avoiding Tesseract's image thresholding.
    /// </summary>
    /// <remarks>Uses a fixed 50% threshold after resizing, which can remove faint details. The default is false.</remarks>
    public bool OutputBinary { get; set; }
    #endregion
}