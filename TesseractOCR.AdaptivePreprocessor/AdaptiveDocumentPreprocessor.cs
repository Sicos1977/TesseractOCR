//
// AdaptiveDocumentPreprocessor.cs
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
using Microsoft.Extensions.Logging;
using TesseractOCR.ImageMagick;

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Applies an adaptive ImageMagick preprocessing pipeline to document images.
/// </summary>
public sealed class AdaptiveDocumentPreprocessor : IDocumentPreprocessor
{
    #region Process
    /// <summary>
    ///     Preprocesses an encoded image and returns a PNG.
    /// </summary>
    /// <param name="imageBytes">The encoded source image.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    public PreprocessingResult Process(byte[] imageBytes, PreprocessingOptions? options = null, ILogger? logger = null)
    {
        return ProcessCore(imageBytes, options, logger, (image, lowContrast, scale, angle, dpi, score, warnings, _) =>
            new PreprocessingResult(image.ToByteArray(MagickFormat.Png), lowContrast, scale, angle,
                checked((int)image.Width), checked((int)image.Height), dpi, score, warnings));
    }
    #endregion

    #region ProcessToPix
    /// <summary>
    ///     Preprocesses an encoded image and returns a caller-owned Pix without encoding a PNG.
    /// </summary>
    /// <remarks>Quality warnings are reported through the optional logger; use <see cref="Process"/> for structured diagnostics.</remarks>
    public Pix.Image ProcessToPix(byte[] imageBytes, PreprocessingOptions? options = null, ILogger? logger = null)
    {
        return ProcessCore(imageBytes, options, logger, (image, _, _, _, _, _, _, binary) =>
        {
            var pix = image.ToPix();

            if (!binary)
                return pix;

            using (pix)
                return pix.Binarize(128);
        });
    }
    #endregion

    #region ProcessCore
    /// <summary>
    ///     Runs the shared preprocessing pipeline and converts the resulting image.
    /// </summary>
    private static T ProcessCore<T>(byte[] imageBytes, PreprocessingOptions? options, ILogger? logger,
        Func<MagickImage, bool, double, bool, int, double, IReadOnlyList<string>, bool, T> createResult)
    {
        if (imageBytes == null)
            throw new ArgumentNullException(nameof(imageBytes));

        options ??= new PreprocessingOptions();
        ValidateOptions(options);
        logger?.LogDebug("Starting image preprocessing for '{ImageSize}' bytes.", imageBytes.Length);

        try
        {
            using var image = new MagickImage(imageBytes);
            var sourceDpi = GetDpi(image);
            if (options.RegionOfInterest is { } region)
            {
                CropRegion(image, region);
                logger?.LogDebug("Cropped source image to zone X={X}, Y={Y}, Width={Width}, Height={Height}.",
                    region.X1, region.Y1, region.Width, region.Height);
            }
            image.ColorSpace = ColorSpace.Gray;

            var stats = image.Statistics().Composite();
            var meanBrightness = stats.Mean / Quantum.Max;
            var contrastStdDev = stats.StandardDeviation / Quantum.Max;
            var lowContrastOrPhoto = meanBrightness < options.BrightnessThreshold ||
                                     contrastStdDev < options.ContrastStdDevThreshold;

            // Thresholding a uniform source can invent contrast instead of recovering document content.
            if (lowContrastOrPhoto && contrastStdDev > 0)
            {
                if (options.EnableShadowRemoval)
                {
                    using var background = image.Clone();
                    background.Blur(0, 30);
                    image.Composite(background, CompositeOperator.DivideSrc);
                }

                image.Despeckle();
                image.Normalize();
                image.AdaptiveThreshold(31, 31, new Percentage(12));
            }
            else
            {
                image.Normalize();
            }

            image.BackgroundColor = MagickColors.White;
            var angle = contrastStdDev > 0 ? image.Deskew(new Percentage(options.DeskewThresholdPercentage)) : 0;
            image.ResetPage();
            var scaleFactor = NormalizeResolution(image, options, sourceDpi);

            image.BorderColor = MagickColors.White;
            if ((!options.TargetPaperFormat.HasValue || options.TargetPaperFormat == PaperFormat.Default) && options.BorderPaddingPixels > 0)
                image.Border((uint)options.BorderPaddingPixels);

            var binary = options.OutputBinary;
            if (binary)
            {
                image.Alpha(AlphaAction.Remove);
                image.Threshold(new Percentage(50));
                image.ColorType = ColorType.Bilevel;
                image.Depth = 1;
            }

            var outputDpi = options.TargetResolution.HasValue ? (int)options.TargetResolution.Value : (int)Math.Round(sourceDpi);
            var quality = EvaluateOutputQuality(image, outputDpi);

            logger?.LogInformation("Preprocessed image to '{Width}'x'{Height}' at '{Dpi}' DPI with quality confidence '{QualityConfidence}'.",
                checked((int)image.Width), checked((int)image.Height), outputDpi, quality.Score);

            foreach (var warning in quality.Warnings)
                logger?.LogWarning("Preprocessing quality warning: '{Warning}'", warning);

            return createResult(image, lowContrastOrPhoto, scaleFactor, angle != 0, outputDpi, quality.Score, quality.Warnings, binary);
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Image preprocessing failed.");
            throw;
        }
    }
    #endregion

    #region CropRegion
    /// <summary>
    ///     Validates and crops a zone in decoded source-image coordinates without clipping invalid bounds.
    /// </summary>
    private static void CropRegion(MagickImage image, Rect region)
    {
        if (region.X1 < 0 || region.Y1 < 0 || region.Width <= 0 || region.Height <= 0 ||
            (long)region.X1 + region.Width > image.Width || (long)region.Y1 + region.Height > image.Height)
            throw new ArgumentOutOfRangeException(nameof(PreprocessingOptions.RegionOfInterest),
                "The region must have nonnegative X/Y, positive width/height, and lie entirely inside the source image.");

        image.ResetPage();
        image.Crop(new MagickGeometry(region.X1, region.Y1, (uint)region.Width, (uint)region.Height));
        image.ResetPage();
    }
    #endregion

    #region ProcessAsync
    /// <summary>
    ///     Asynchronously reads an image stream before preprocessing it.
    /// </summary>
    /// <remarks>
    ///     Cancellation applies to reading and before processing; native image operations cannot be interrupted.
    /// </remarks>
    /// <param name="imageStream">The source image stream.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="cancellationToken">A token used to cancel stream reading.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    public async Task<PreprocessingResult> ProcessAsync(Stream imageStream, PreprocessingOptions? options = null, CancellationToken cancellationToken = default, ILogger? logger = null)
    {
        if (imageStream == null)
            throw new ArgumentNullException(nameof(imageStream));

        logger?.LogDebug("Reading image stream for preprocessing.");
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        try
        {
            await imageStream.CopyToAsync(buffer, 81920, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger?.LogError(exception, "Failed to read the image stream for preprocessing.");
            throw;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return Process(buffer.ToArray(), options, logger);
    }
    #endregion

    #region EvaluateOutputQuality
    /// <summary>
    ///     Scores the final image using contrast, brightness, edge sharpness and output resolution.
    /// </summary>
    private static (double Score, IReadOnlyList<string> Warnings) EvaluateOutputQuality(IMagickImage<byte> processedImage, int outputDpi)
    {
        var score = 1.0;
        var warnings = new List<string>();
        var stats = processedImage.Statistics().Composite();
        var mean = stats.Mean / Quantum.Max;
        var stdDev = stats.StandardDeviation / Quantum.Max;

        if (mean > 0.995 || stdDev < 0.03)
        {
            score -= 0.65;
            warnings.Add("The image has very little contrast or appears almost entirely white or blank after processing.");
        }
        else if (mean < 0.35)
        {
            score -= 0.50;
            warnings.Add("The background is very dark; shadows or background color may not have been sufficiently removed.");
        }

        using var edgeCheck = processedImage.Clone();
        var edgeWidth = Math.Max(1u, (uint)Math.Round(processedImage.Width * 0.25, MidpointRounding.AwayFromZero));
        var edgeHeight = Math.Max(1u, (uint)Math.Round(processedImage.Height * 0.25, MidpointRounding.AwayFromZero));
        edgeCheck.Resize(new MagickGeometry(edgeWidth, edgeHeight) { IgnoreAspectRatio = true });
        edgeCheck.Edge(1);
        var edgeStrength = edgeCheck.Statistics().Composite().StandardDeviation / Quantum.Max;
        if (edgeStrength < 0.08)
        {
            score -= 0.25;
            warnings.Add("Low edge sharpness detected; the image may be out of focus or affected by motion blur.");
        }

        if (outputDpi < 200)
        {
            score -= 0.15;
            warnings.Add($"Low output resolution ({outputDpi} DPI); at least 250-300 DPI is recommended for optimal OCR.");
        }

        return (Math.Max(0.0, Math.Min(1.0, Math.Round(score, 2))), warnings);
    }
    #endregion

    #region GetDpi
    /// <summary>
    ///     Reads horizontal DPI, converting centimeter units and treating unspecified units as missing metadata.
    /// </summary>
    private static double GetDpi(MagickImage image)
    {
        var density = image.Density;
        if (density.Units == DensityUnit.Undefined)
            return 0;

        var dpi = density.ChangeUnits(DensityUnit.PixelsPerInch).X;
        return dpi > 0 && !double.IsInfinity(dpi) && !double.IsNaN(dpi) ? dpi : 0;
    }
    #endregion

    #region NormalizeResolution
    /// <summary>
    ///     Fits a paper canvas or normalizes resolution while preserving aspect ratio.
    /// </summary>
    private static double NormalizeResolution(MagickImage image, PreprocessingOptions options, double sourceDpi)
    {
        var scaleFactor = 1.0;

        if (options.TargetPaperFormat.HasValue && options.TargetPaperFormat != PaperFormat.Default)
        {
            var dimensions = PaperDimensionsHelper.GetDimensions(options.TargetPaperFormat.Value, options.Orientation, options.TargetResolution!.Value);
            if (options.TrimExcessMargins)
            {
                image.Trim();
                image.ResetPage();
            }

            scaleFactor = Math.Min((double)dimensions.Width / image.Width, (double)dimensions.Height / image.Height);
            image.Resize(new MagickGeometry((uint)dimensions.Width, (uint)dimensions.Height) { IgnoreAspectRatio = false });
            image.ResetPage();
            image.Extent((uint)dimensions.Width, (uint)dimensions.Height, MapToMagickGravity(options.Alignment), MagickColors.White);
            image.ResetPage();
        }
        else if (options.TargetResolution.HasValue && sourceDpi > 0)
        {
            var requestedScale = (int)options.TargetResolution.Value / sourceDpi;
            if (Math.Abs(requestedScale - 1.0) > 0.05)
                scaleFactor = requestedScale;
            // ReSharper disable CompareOfFloatsByEqualityOperator
            if (scaleFactor != 1.0)
                image.Resize(new Percentage(scaleFactor * 100));
        }
        else
        {
            if (image.Width < options.TargetMinWidth && sourceDpi < options.MinDpi)
                scaleFactor = Math.Max(2.0, (double)options.TargetMinWidth / image.Width);
            else if (options.TargetResolution.HasValue && image.Width > options.TargetMinWidth * 1.5)
                scaleFactor = (double)options.TargetMinWidth / image.Width;

            if (scaleFactor != 1.0)
                image.Resize(new Percentage(scaleFactor * 100));
            // ReSharper restore CompareOfFloatsByEqualityOperator
        }

        if (!options.TargetResolution.HasValue) return scaleFactor;
        var dpi = (int)options.TargetResolution.Value;
        image.Density = new Density(dpi, dpi, DensityUnit.PixelsPerInch);

        return scaleFactor;
    }
    #endregion

    #region MapToMagickGravity
    /// <summary>
    ///     Maps a canvas anchor to the corresponding ImageMagick gravity.
    /// </summary>
    private static Gravity MapToMagickGravity(CanvasAlignment alignment) => alignment switch
    {
        CanvasAlignment.TopLeft => Gravity.Northwest,
        CanvasAlignment.TopCenter => Gravity.North,
        CanvasAlignment.TopRight => Gravity.Northeast,
        CanvasAlignment.MiddleLeft => Gravity.West,
        CanvasAlignment.Center => Gravity.Center,
        CanvasAlignment.MiddleRight => Gravity.East,
        CanvasAlignment.BottomLeft => Gravity.Southwest,
        CanvasAlignment.BottomCenter => Gravity.South,
        CanvasAlignment.BottomRight => Gravity.Southeast,
        _ => throw new ArgumentOutOfRangeException(nameof(alignment))
    };
    #endregion

    #region ValidateOptions
    /// <summary>
    ///     Rejects option values that cannot be used by the pipeline.
    /// </summary>
    private static void ValidateOptions(PreprocessingOptions options)
    {
        if (options.TargetResolution.HasValue && !Enum.IsDefined(typeof(OcrResolution), options.TargetResolution.Value))
            throw new ArgumentOutOfRangeException(nameof(options.TargetResolution));

        if (options.TargetPaperFormat.HasValue && !Enum.IsDefined(typeof(PaperFormat), options.TargetPaperFormat.Value))
            throw new ArgumentOutOfRangeException(nameof(options.TargetPaperFormat));

        if (options is { TargetPaperFormat: not null, TargetResolution: null } &&
            options.TargetPaperFormat != PaperFormat.Default)
            throw new ArgumentException("A target paper format requires a target resolution.", nameof(options.TargetResolution));

        if (!Enum.IsDefined(typeof(PageOrientation), options.Orientation))
            throw new ArgumentOutOfRangeException(nameof(options.Orientation));

        if (!Enum.IsDefined(typeof(CanvasAlignment), options.Alignment))
            throw new ArgumentOutOfRangeException(nameof(options.Alignment));

        if (options.TargetMinWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(options.TargetMinWidth));

        if (options.MinDpi < 0)
            throw new ArgumentOutOfRangeException(nameof(options.MinDpi));

        if (double.IsNaN(options.BrightnessThreshold) || options.BrightnessThreshold < 0 || options.BrightnessThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(options.BrightnessThreshold));

        if (double.IsNaN(options.ContrastStdDevThreshold) || options.ContrastStdDevThreshold < 0 || options.ContrastStdDevThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(options.ContrastStdDevThreshold));

        if (double.IsNaN(options.DeskewThresholdPercentage) || options.DeskewThresholdPercentage < 0 || options.DeskewThresholdPercentage > 100)
            throw new ArgumentOutOfRangeException(nameof(options.DeskewThresholdPercentage));

        if (options.BorderPaddingPixels < 0)
            throw new ArgumentOutOfRangeException(nameof(options.BorderPaddingPixels));
    }
    #endregion
}