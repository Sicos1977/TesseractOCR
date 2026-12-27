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
public sealed class DocumentPreprocessor : IDocumentPreprocessor
{
    #region Process
    /// <summary>
    ///     Preprocesses an encoded image and returns it in the configured format, PNG by default.
    /// </summary>
    /// <param name="imageBytes">The encoded source image.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    /// <param name="outputFormat">The writable output format; PNG by default.</param>
    public (byte[] ImageBytes, PreprocessingResult Result) Process(byte[] imageBytes, PreprocessingOptions? options = null, ILogger? logger = null, MagickFormat outputFormat = MagickFormat.Png)
    {
        ValidateOutputFormat(outputFormat);
        return ProcessCore(imageBytes, options, logger, (image, lowContrast, scale, angle, dpi, score, warnings, _) =>
            (image.ToByteArray(outputFormat), new PreprocessingResult(lowContrast, scale, angle,
                checked((int)image.Width), checked((int)image.Height), dpi, score, warnings)));
    }

    /// <summary>
    ///     Preprocesses a MagickImage without encoding it.
    /// </summary>
    /// <remarks>
    ///     By default the source is modified in place and may be partially modified if processing fails.
    ///     When cloning is enabled, the source is unchanged and the caller owns the returned clone.
    ///     The caller remains responsible for disposing the source image.
    /// </remarks>
    /// <param name="image">The caller-owned source image.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    /// <param name="cloneInput">Whether to clone the source before processing; false by default.</param>
    public (MagickImage Image, PreprocessingResult Result) Process(MagickImage image, PreprocessingOptions? options = null, ILogger? logger = null, bool cloneInput = false)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        return ProcessCore(() => cloneInput ? new MagickImage(image) : image, options, logger, (processed, lowContrast, scale, angle, dpi, score, warnings, _) =>
            (processed, new PreprocessingResult(lowContrast, scale, angle,
                checked((int)processed.Width), checked((int)processed.Height), dpi, score, warnings)),
            transferImageOwnership: cloneInput, disposeImage: cloneInput);
    }
    #endregion

    #region ProcessToPix
    /// <summary>
    ///     Preprocesses an encoded image and returns a caller-owned Pix without encoding a PNG.
    /// </summary>
    /// <remarks>Quality warnings are reported through the optional logger.</remarks>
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

        logger?.LogInformation("Starting image preprocessing for '{ImageSize}' bytes.", imageBytes.Length);
        return ProcessCore(() => new MagickImage(imageBytes), options, logger, createResult);
    }

    /// <summary>
    ///     Runs the shared pipeline on an image supplied for the current request.
    /// </summary>
    private static T ProcessCore<T>(Func<MagickImage> createImage, PreprocessingOptions? options, ILogger? logger,
        Func<MagickImage, bool, double, bool, int, double, IReadOnlyList<string>, bool, T> createResult,
        bool transferImageOwnership = false, bool disposeImage = true)
    {
        options ??= new PreprocessingOptions();
        ValidateOptions(options);

        MagickImage? image = null;
        try
        {
            image = createImage();
            var sourceDpi = GetDpi(image);
            logger?.LogInformation("Loaded source image '{Width}'x'{Height}' with '{Dpi}' DPI.", image.Width, image.Height, sourceDpi > 0 ? sourceDpi : 0);

            if (options.RegionOfInterest is { } region)
            {
                CropRegion(image, region);
                logger?.LogInformation("Cropped source image to zone X={X}, Y={Y}, Width={Width}, Height={Height}.", region.X1, region.Y1, region.Width, region.Height);
            }

            image.ColorSpace = ColorSpace.Gray;

            var stats = image.Statistics().Composite();
            var meanBrightness = stats.Mean / Quantum.Max;
            var contrastStdDev = stats.StandardDeviation / Quantum.Max;
            var lowContrastOrPhoto = meanBrightness < options.BrightnessThreshold ||
                                     contrastStdDev < options.ContrastStdDevThreshold;
            using var beforeCleanup = image.Clone();

            logger?.LogInformation("Measured source brightness '{Brightness}' and contrast '{Contrast}'. Adaptive cleanup: '{Enabled}'.", Math.Round(meanBrightness, 4), Math.Round(contrastStdDev, 4), lowContrastOrPhoto);

            // Thresholding a uniform source can invent contrast instead of recovering document content.
            if (lowContrastOrPhoto && contrastStdDev > 0)
            {
                if (options.EnableShadowRemoval)
                {
                    logger?.LogInformation("Applying shadow removal.");
                    using var background = image.Clone();
                    background.Blur(0, 30);
                    image.Composite(background, CompositeOperator.DivideSrc);
                }

                logger?.LogInformation("Applying adaptive cleanup: despeckle, unclipped contrast stretch and 31x31 adaptive threshold.");
                image.Despeckle();
                image.ContrastStretch(new Percentage(0), new Percentage(0));
                // A negative bias keeps uniform backgrounds white while retaining darker local detail.
                image.AdaptiveThreshold(31, 31, -0.12 * Quantum.Max);
            }
            else
            {
                logger?.LogInformation("Applying standard contrast normalization.");
                image.Normalize();
            }

            var cleanupStats = image.Statistics().Composite();
            var cleanupMean = cleanupStats.Mean / Quantum.Max;
            var cleanupContrast = cleanupStats.StandardDeviation / Quantum.Max;
            var cleanupRejected = (meanBrightness > 0.85 && cleanupMean < 0.60 && meanBrightness - cleanupMean > 0.30) ||
                                  (contrastStdDev > 0.03 && cleanupContrast < 0.005);
            if (cleanupRejected)
                image.Composite(beforeCleanup, 0, 0, CompositeOperator.Copy);

            image.BackgroundColor = MagickColors.White;

            var angle = 0.0;

            if (options.EnableDeskew && contrastStdDev > 0)
            {
                angle = image.Deskew(new Percentage(options.DeskewThresholdPercentage));
                logger?.LogInformation("Deskew executed with threshold '{Threshold}'; correction angle '{Angle}' degrees.",
                    options.DeskewThresholdPercentage, angle);
            }
            else
                logger?.LogInformation("Deskew skipped: '{Enabled}' enabled, contrast '{Contrast}'.", options.EnableDeskew, Math.Round(contrastStdDev, 4));
            
            image.ResetPage();

            var scaleFactor = NormalizeResolution(image, options, sourceDpi, logger);

            image.BorderColor = MagickColors.White;

            if (options.TargetPaperFormat is null or PaperFormat.Default && options.BorderPaddingPixels > 0)
            {
                image.Border((uint)options.BorderPaddingPixels);
                logger?.LogInformation("Added '{Pixels}' pixels of white border padding.", options.BorderPaddingPixels);
            }

            var binary = options.OutputBinary;
            var binaryContrastLost = false;

            if (binary)
            {
                logger?.LogInformation("Applying final 50% threshold and 1-bit output conversion.");
                image.Alpha(AlphaAction.Remove);
                
                var beforeBinaryContrast = image.Statistics().Composite().StandardDeviation / Quantum.Max;
                
                image.Threshold(new Percentage(50));
                image.ColorType = ColorType.Bilevel;
                image.Depth = 1;

                var afterBinaryContrast = image.Statistics().Composite().StandardDeviation / Quantum.Max;
                binaryContrastLost = beforeBinaryContrast > 0.01 && afterBinaryContrast < 0.005;
            }

            var outputDpi = options.TargetResolution.HasValue ? (int)options.TargetResolution.Value : (int)Math.Round(sourceDpi);
            var quality = EvaluateOutputQuality(image, outputDpi);
            var warnings = new List<string>(quality.Warnings);

            if (cleanupRejected)
                warnings.Insert(0, "Cleanup was reverted because it greatly darkened a bright image or removed nearly all contrast; inspect the result and compare it with the original.");

            if (binaryContrastLost)
                warnings.Add("The final binary threshold removed nearly all contrast; try OutputBinary = false and compare the result with the original.");

            logger?.LogInformation("Preprocessed image to '{Width}'x'{Height}' at '{Dpi}' DPI with quality confidence '{QualityConfidence}'.",
                checked((int)image.Width), checked((int)image.Height), outputDpi, quality.Score);

            foreach (var warning in warnings)
                logger?.LogWarning("Preprocessing quality warning: '{Warning}'", warning);

            var result = createResult(image, lowContrastOrPhoto, scaleFactor, angle != 0, outputDpi, quality.Score, warnings, binary);
            
            if (transferImageOwnership)
                image = null;
            
            return result;
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Image preprocessing failed.");
            throw;
        }
        finally
        {
            if (disposeImage)
                image?.Dispose();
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
    /// <param name="outputFormat">The writable output format; PNG by default.</param>
    public async Task<(byte[] ImageBytes, PreprocessingResult Result)> ProcessAsync(Stream imageStream, PreprocessingOptions? options = null, CancellationToken cancellationToken = default, ILogger? logger = null, MagickFormat outputFormat = MagickFormat.Png)
    {
        if (imageStream == null)
            throw new ArgumentNullException(nameof(imageStream));

        ValidateOutputFormat(outputFormat);
        logger?.LogInformation("Reading image stream for preprocessing.");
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
        return Process(buffer.ToArray(), options, logger, outputFormat);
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
            warnings.Add("The processed image has low average brightness; this may indicate a dark background, shadows, or predominantly dark content.");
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

        if (outputDpi >= 200) return (Math.Max(0.0, Math.Min(1.0, Math.Round(score, 2))), warnings);
        score -= 0.15;
        warnings.Add($"Low output resolution ({outputDpi} DPI); at least 250-300 DPI is recommended for optimal OCR.");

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
    private static double NormalizeResolution(MagickImage image, PreprocessingOptions options, double sourceDpi, ILogger? logger)
    {
        var scaleFactor = 1.0;

        if (options.TargetPaperFormat.HasValue && options.TargetPaperFormat != PaperFormat.Default)
        {
            var dimensions = PaperDimensionsHelper.GetDimensions(options.TargetPaperFormat.Value, options.Orientation, options.TargetResolution!.Value);
            if (options.TrimExcessMargins)
            {
                image.Trim();
                image.ResetPage();
                logger?.LogInformation("Trimmed excess image margins before paper fitting.");
            }

            scaleFactor = Math.Min((double)dimensions.Width / image.Width, (double)dimensions.Height / image.Height);

            image.Resize(new MagickGeometry((uint)dimensions.Width, (uint)dimensions.Height) { IgnoreAspectRatio = false });
            image.ResetPage();
            image.Extent((uint)dimensions.Width, (uint)dimensions.Height, MapToMagickGravity(options.Alignment), MagickColors.White);
            image.ResetPage();

            logger?.LogInformation("Applied '{Format}' paper canvas '{Width}'x'{Height}' with '{Orientation}' orientation and '{Alignment}' alignment.",
                options.TargetPaperFormat, dimensions.Width, dimensions.Height, options.Orientation, options.Alignment);
        }
        else if (options.TargetResolution.HasValue && sourceDpi > 0)
        {
            var requestedScale = (int)options.TargetResolution.Value / sourceDpi;

            if (Math.Abs(requestedScale - 1.0) > 0.05)
                scaleFactor = requestedScale;

            // ReSharper disable CompareOfFloatsByEqualityOperator
            if (scaleFactor != 1.0)
            {
                image.Resize(new Percentage(scaleFactor * 100));
                logger?.LogInformation("Normalized resolution from '{SourceDpi}' to '{TargetDpi}' DPI using scale '{Scale}'.",
                    sourceDpi, (int)options.TargetResolution.Value, scaleFactor);
            }
        }
        else
        {
            if (image.Width < options.TargetMinWidth && sourceDpi < options.MinDpi)
                scaleFactor = Math.Max(2.0, (double)options.TargetMinWidth / image.Width);
            else if (options.TargetResolution.HasValue && image.Width > options.TargetMinWidth * 1.5)
                scaleFactor = (double)options.TargetMinWidth / image.Width;

            if (scaleFactor != 1.0)
            {
                image.Resize(new Percentage(scaleFactor * 100));
                logger?.LogInformation("Applied legacy width/DPI fallback scale '{Scale}'.", scaleFactor);
            }
            else
                logger?.LogInformation("No legacy width/DPI resize scale was needed.");
            // ReSharper restore CompareOfFloatsByEqualityOperator
        }

        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (scaleFactor == 1.0 && options.TargetPaperFormat is null or PaperFormat.Default)
            logger?.LogInformation("Image dimensions and resolution were preserved without a paper canvas or resize.");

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

    #region ValidateOutputFormat
    /// <summary>
    ///     Rejects formats that cannot be used for encoded output.
    /// </summary>
    private static void ValidateOutputFormat(MagickFormat outputFormat)
    {
        if (!Enum.IsDefined(typeof(MagickFormat), outputFormat) ||
            MagickFormatInfo.Create(outputFormat) is not { SupportsWriting: true })
            throw new ArgumentOutOfRangeException(nameof(outputFormat), "The output format must be writable by ImageMagick.");
    }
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