//
// AdaptiveDocumentPreprocessorTests.cs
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

using System.Runtime.InteropServices;
using ImageMagick;
using ImageMagick.Drawing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TesseractOCR.AdaptivePreprocessor;
using TesseractOCR.Enums;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Tests the adaptive document preprocessing pipeline.
/// </summary>
public sealed class AdaptiveDocumentPreprocessorTests
{
    #region CleanScanProducesPngWithoutLowContrastBranch
    /// <summary>
    ///     A white image with black vector lettering retains the clean-scan path.
    /// </summary>
    [Fact]
    public void CleanScanProducesPngWithoutLowContrastBranch()
    {
        using var image = CreateTextImage();
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), NoScaling());

        Assert.False(result.DetectedAsLowContrastOrPhoto);
        Assert.Equal(1.0, result.AppliedScaleFactor);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, result.ProcessedImageBytes.Take(8));
        using var processed = new MagickImage(result.ProcessedImageBytes);
        Assert.Equal(MagickFormat.Png, processed.Format);
        Assert.True(processed.Width >= image.Width + 40);
        Assert.True(processed.Height >= image.Height + 40);
    }
    #endregion

    #region BinaryOutputMatchesAcrossPaths
    /// <summary>
    ///     Both cleanup branches produce equivalent 1-bit PNG and Pix output after resizing.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BinaryOutputMatchesAcrossPaths(bool adaptive)
    {
        using var source = CreateTextImage();
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = new PreprocessingOptions
        {
            OutputBinary = true,
            BrightnessThreshold = adaptive ? 1 : 0,
            ContrastStdDevThreshold = 0,
            TargetMinWidth = 201,
            EnableShadowRemoval = false
        };
        var preprocessor = new AdaptiveDocumentPreprocessor();
        using var stream = new MemoryStream(bytes);
        var result = await preprocessor.ProcessAsync(stream, options);
        using var png = Pix.Image.LoadFromMemory(result.ProcessedImageBytes);
        using var direct = preprocessor.ProcessToPix(bytes, options);

        Assert.Equal(adaptive, result.DetectedAsLowContrastOrPhoto);
        Assert.True(result.AppliedScaleFactor > 1);
        Assert.Equal(1, png.Depth);
        Assert.Equal(1, direct.Depth);
        Assert.Null(png.Colormap);
        Assert.Equal(result.OutputWidth, png.Width);
        Assert.Equal(result.OutputHeight, png.Height);
        Assert.Equal(png.Width, direct.Width);
        Assert.Equal(png.Height, direct.Height);
        Assert.Equal(result.OutputDpi, png.XRes);
        Assert.Equal(png.XRes, direct.XRes);
        Assert.Equal(png.YRes, direct.YRes);
        var blackPixels = 0;
        for (var y = 0; y < png.Height; y++)
        for (var x = 0; x < png.Width; x++)
        {
            var pixel = BinaryPixel(png, x, y);
            Assert.Equal(pixel, BinaryPixel(direct, x, y));
            blackPixels += pixel;
        }
        Assert.InRange(blackPixels, 1, png.Width * png.Height - 1);
        Assert.Equal(0, BinaryPixel(png, 0, 0));
    }
    #endregion

    #region AdaptiveOutputDefaultsToGrayscale
    /// <summary>
    ///     Adaptive cleanup does not force binary output unless requested.
    /// </summary>
    [Fact]
    public void AdaptiveOutputDefaultsToGrayscale()
    {
        using var source = CreateTextImage();
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        options.BrightnessThreshold = 1;
        options.EnableShadowRemoval = false;
        var processor = new AdaptiveDocumentPreprocessor();
        var result = processor.Process(bytes, options);
        using var direct = processor.ProcessToPix(bytes, options);
        options.OutputBinary = false;
        var explicitGrayscale = processor.Process(bytes, options);

        Assert.True(result.DetectedAsLowContrastOrPhoto);
        Assert.Equal(8, direct.Depth);
        Assert.Equal(explicitGrayscale.ProcessedImageBytes, result.ProcessedImageBytes);
    }
    #endregion

    #region UniformImageDoesNotAutomaticallyUseBinaryOutput
    /// <summary>
    ///     A uniform image does not run adaptive thresholding even when classified as dark.
    /// </summary>
    [Fact]
    public void UniformImageDoesNotAutomaticallyUseBinaryOutput()
    {
        using var source = new MagickImage(MagickColors.Black, 100, 80);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var processor = new AdaptiveDocumentPreprocessor();
        var result = processor.Process(bytes, NoScaling());
        using var direct = processor.ProcessToPix(bytes, NoScaling());

        Assert.True(result.DetectedAsLowContrastOrPhoto);
        Assert.Equal(8, direct.Depth);
    }
    #endregion

    #region BinaryOutputCompositesTransparencyOverWhite
    /// <summary>
    ///     Transparent pixels become white in both binary output paths.
    /// </summary>
    [Fact]
    public void BinaryOutputCompositesTransparencyOverWhite()
    {
        using var source = new MagickImage(MagickColors.Transparent, 100, 80);
        new Drawables().FillColor(MagickColors.White).Rectangle(20, 20, 80, 60)
            .FillColor(MagickColors.Black).Rectangle(30, 30, 70, 50).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        options.OutputBinary = true;
        options.BorderPaddingPixels = 0;
        options.BrightnessThreshold = 0;
        options.ContrastStdDevThreshold = 0;
        var processor = new AdaptiveDocumentPreprocessor();
        using var png = Pix.Image.LoadFromMemory(processor.Process(bytes, options).ProcessedImageBytes);
        using var direct = processor.ProcessToPix(bytes, options);

        Assert.Equal(0, BinaryPixel(png, 0, 0));
        Assert.Equal(0, BinaryPixel(direct, 0, 0));
        Assert.Equal(1, BinaryPixel(png, 50, 40));
        Assert.Equal(1, BinaryPixel(direct, 50, 40));
    }
    #endregion

    #region DefaultOutputRetainsGrayscale
    /// <summary>
    ///     The default direct path keeps intermediate gray values rather than binarizing clean scans.
    /// </summary>
    [Fact]
    public void DefaultOutputRetainsGrayscale()
    {
        using var source = CreateTextImage();
        new Drawables().FillColor(MagickColors.Gray).Rectangle(80, 20, 85, 55).Draw(source);
        using var result = new AdaptiveDocumentPreprocessor().ProcessToPix(source.ToByteArray(MagickFormat.Png), NoScaling());

        Assert.Equal(8, result.Depth);
        var data = result.GetData();
        var hasGray = false;
        for (var y = 0; y < result.Height && !hasGray; y++)
        for (var x = 0; x < result.Width; x++)
        {
            var value = Marshal.ReadByte(data.PixData, y * data.WordsPerLine * sizeof(uint) + (x ^ 3));
            if (value is > 0 and < 255)
            {
                hasGray = true;
                break;
            }
        }
        Assert.True(hasGray);
    }
    #endregion

    #region BinaryOutputIsUsedByTesseract
    /// <summary>
    ///     Tesseract recognizes the 1-bit image and retains its exact thresholded pixels.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BinaryOutputIsUsedByTesseract(bool direct)
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", "PSM_SingleLine.png"));
        var processor = new AdaptiveDocumentPreprocessor();
        var options = new PreprocessingOptions { OutputBinary = true };
        using var input = direct ? processor.ProcessToPix(bytes, options) : Pix.Image.LoadFromMemory(processor.Process(bytes, options).ProcessedImageBytes);
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        using var page = engine.Process(input, PageSegMode.SingleLine);
        Assert.Contains("This is a lot of 12 point text to test the", page.Text);
        using var thresholded = page.ThresholdedImage;
        Assert.Equal(1, input.Depth);
        Assert.Equal(input.Width, thresholded.Width);
        Assert.Equal(input.Height, thresholded.Height);
        for (var y = 0; y < input.Height; y++)
        for (var x = 0; x < input.Width; x++)
            Assert.Equal(BinaryPixel(input, x, y), BinaryPixel(thresholded, x, y));
    }
    #endregion

    #region BinaryPixel
    /// <summary>
    ///     Reads a 1-bit Leptonica pixel, where black is one.
    /// </summary>
    private static int BinaryPixel(Pix.Image image, int x, int y)
    {
        var data = image.GetData();
        var word = unchecked((uint)Marshal.ReadInt32(data.PixData, (y * data.WordsPerLine + x / 32) * sizeof(uint)));
        return (int)((word >> (31 - x % 32)) & 1);
    }
    #endregion

    #region ProcessLogsOutputAndWarnings
    /// <summary>
    ///     Preprocessing reports output quality and diagnostics to the supplied logger.
    /// </summary>
    [Fact]
    public void ProcessLogsOutputAndWarnings()
    {
        using var image = new MagickImage(MagickColors.White, 100, 80);
        var logger = new RecordingLogger();

        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), logger: logger);

        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Preprocessed image to"));
        Assert.Equal(result.Warnings.Count, logger.Entries.Count(entry => entry.Level == LogLevel.Warning));
        Assert.All(result.Warnings, warning =>
            Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(warning)));
    }
    #endregion

    #region DarkLowContrastImageUsesAdaptiveBranch
    /// <summary>
    ///     A dark, low-contrast image takes the adaptive cleanup path.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DarkLowContrastImageUsesAdaptiveBranch(bool enableShadowRemoval)
    {
        using var image = new MagickImage(MagickColors.DarkGray, 200, 120);
        new Drawables().FillColor(MagickColors.Gray).Rectangle(30, 30, 170, 90).Draw(image);
        var options = NoScaling();
        options.EnableShadowRemoval = enableShadowRemoval;

        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);

        Assert.True(result.DetectedAsLowContrastOrPhoto);
        using var processed = new MagickImage(result.ProcessedImageBytes);
        Assert.Equal(MagickFormat.Png, processed.Format);
    }
    #endregion

    #region RescalesOnlyWhenBothConditionsAreMet
    /// <summary>
    ///     Checks the width and density conditions and minimum scale factor.
    /// </summary>
    [Theory]
    [InlineData(250, 300)]
    [InlineData(150, 300)]
    [InlineData(100, 300)]
    [InlineData(250, 150)]
    public void RescalesOnlyWhenBothConditionsAreMet(int targetWidth, int minDpi)
    {
        using var image = CreateTextImage();
        image.Density = new Density(150, 150);
        var options = NoScaling();
        options.TargetMinWidth = targetWidth;
        options.MinDpi = minDpi;
        var bytes = image.ToByteArray(MagickFormat.Tiff);
        var preprocessor = new AdaptiveDocumentPreprocessor();
        var baselineOptions = NoScaling();
        baselineOptions.BorderPaddingPixels = 0;
        var baseline = preprocessor.Process(bytes, baselineOptions);
        var expectedScale = baseline.OutputWidth < targetWidth && 150 < minDpi
            ? Math.Max(2.0, (double)targetWidth / baseline.OutputWidth)
            : 1.0;
        var result = preprocessor.Process(bytes, options);

        Assert.Equal(expectedScale, result.AppliedScaleFactor, 5);
        Assert.Equal((int)Math.Round(baseline.OutputWidth * expectedScale, MidpointRounding.AwayFromZero) + 40, result.OutputWidth);
        Assert.Equal((int)Math.Round(baseline.OutputHeight * expectedScale, MidpointRounding.AwayFromZero) + 40, result.OutputHeight);
    }
    #endregion

    #region DeskewReportsActualCorrection
    /// <summary>
    ///     A rotated document reports that deskew applied a correction.
    /// </summary>
    [Fact]
    public void DeskewReportsActualCorrection()
    {
        using var image = CreateTextImage();
        image.BackgroundColor = MagickColors.White;
        image.Rotate(8);

        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), NoScaling());

        Assert.True(result.SkewAngleCorrected);
    }
    #endregion

    #region ProcessAsyncReadsAndLeavesStreamOpen
    /// <summary>
    ///     The asynchronous API reads from the current position and leaves the stream open.
    /// </summary>
    [Fact]
    public async Task ProcessAsyncReadsAndLeavesStreamOpen()
    {
        using var image = CreateTextImage();
        using var stream = new MemoryStream(image.ToByteArray(MagickFormat.Png));
        var result = await new AdaptiveDocumentPreprocessor().ProcessAsync(stream, NoScaling());

        Assert.False(result.DetectedAsLowContrastOrPhoto);
        Assert.True(stream.CanRead);
        using var processed = new MagickImage(result.ProcessedImageBytes);
        Assert.Equal(MagickFormat.Png, processed.Format);
    }
    #endregion

    #region ProcessAsyncHonorsCancellation
    /// <summary>
    ///     A pre-cancelled operation does not read the stream.
    /// </summary>
    [Fact]
    public async Task ProcessAsyncHonorsCancellation()
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new AdaptiveDocumentPreprocessor().ProcessAsync(stream, cancellationToken: cancellation.Token));
        Assert.Equal(0, stream.Position);
    }
    #endregion

    #region RegistrationIsSingleton
    /// <summary>
    ///     Registration resolves a single preprocessor instance.
    /// </summary>
    [Fact]
    public void RegistrationIsSingleton()
    {
        var services = new ServiceCollection();
        services.AddAdaptiveOcrPreprocessor().AddAdaptiveOcrPreprocessor();
        using var provider = services.BuildServiceProvider();

        Assert.IsType<AdaptiveDocumentPreprocessor>(provider.GetRequiredService<IDocumentPreprocessor>());
        Assert.Same(provider.GetRequiredService<IDocumentPreprocessor>(), provider.GetRequiredService<IDocumentPreprocessor>());
        Assert.Single(services, s => s.ServiceType == typeof(IDocumentPreprocessor));
    }
    #endregion

    #region InvalidOptionsAreRejected
    /// <summary>
    ///     Invalid options fail explicitly before decoding the image.
    /// </summary>
    [Fact]
    public void InvalidOptionsAreRejected()
    {
        var options = new PreprocessingOptions { BorderPaddingPixels = -1 };
        Assert.Throws<ArgumentOutOfRangeException>(() => new AdaptiveDocumentPreprocessor().Process(Array.Empty<byte>(), options));
    }
    #endregion

    #region SharpDocumentHasHighQualityConfidence
    /// <summary>
    ///     A sharp high-contrast document at 300 DPI has no quality penalties.
    /// </summary>
    [Fact]
    public void SharpDocumentHasHighQualityConfidence()
    {
        using var image = CreateTextImage();
        image.Density = new Density(300);
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png));

        Assert.InRange(result.QualityConfidence, 0.80, 1.0);
        Assert.True(result.IsRecommendedForOcr);
        Assert.Empty(result.Warnings);
    }
    #endregion

    #region BlankImageHasLowQualityConfidence
    /// <summary>
    ///     A blank image reports insufficient contrast and is not recommended for OCR.
    /// </summary>
    [Fact]
    public void BlankImageHasLowQualityConfidence()
    {
        using var image = new MagickImage(MagickColors.White, 200, 200);
        image.Density = new Density(300);
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png));

        Assert.InRange(result.QualityConfidence, 0.0, 0.49);
        Assert.False(result.IsRecommendedForOcr);
        Assert.Contains("The image has very little contrast or appears almost entirely white or blank after processing.", result.Warnings);
    }
    #endregion

    #region BlackImageHasLowQualityConfidence
    /// <summary>
    ///     A virtually black image does not produce a successful-looking quality recommendation.
    /// </summary>
    [Fact]
    public void BlackImageHasLowQualityConfidence()
    {
        using var image = new MagickImage(MagickColors.Black, 200, 200);
        image.Density = new Density(300);
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), new PreprocessingOptions { BorderPaddingPixels = 0 });

        Assert.InRange(result.QualityConfidence, 0.0, 0.49);
        Assert.False(result.IsRecommendedForOcr);
        Assert.NotEmpty(result.Warnings);
    }
    #endregion

    #region DarkOutputReportsBackgroundWarning
    /// <summary>
    ///     A dark output retaining contrast triggers the dark-background penalty.
    /// </summary>
    [Fact]
    public void DarkOutputReportsBackgroundWarning()
    {
        using var image = new MagickImage(MagickColors.Black, 200, 200);
        image.Density = new Density(300);
        new Drawables().FillColor(MagickColors.White).Rectangle(80, 80, 119, 119).Draw(image);
        var options = new PreprocessingOptions
        {
            BrightnessThreshold = 0,
            ContrastStdDevThreshold = 0,
            BorderPaddingPixels = 0
        };
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);

        Assert.InRange(result.QualityConfidence, 0.0, 0.50);
        Assert.False(result.IsRecommendedForOcr);
        Assert.Contains("The background is very dark; shadows or background color may not have been sufficiently removed.", result.Warnings);
    }
    #endregion

    #region LowResolutionReducesQualityConfidence
    /// <summary>
    ///     The same sharp pixels at 96 DPI receive exactly the resolution penalty.
    /// </summary>
    [Fact]
    public void LowResolutionReducesQualityConfidence()
    {
        using var image = CreateTextImage();
        image.Density = new Density(96);
        var bytes = image.ToByteArray(MagickFormat.Png);
        var preprocessor = new AdaptiveDocumentPreprocessor();
        image.Density = new Density(300);
        var baseline = preprocessor.Process(image.ToByteArray(MagickFormat.Png));
        var result = preprocessor.Process(bytes, new PreprocessingOptions { TargetResolution = OcrResolution.Dpi96 });

        Assert.Equal(0.85, result.QualityConfidence);
        Assert.True(result.IsRecommendedForOcr);
        Assert.Equal(0.15, baseline.QualityConfidence - result.QualityConfidence, 2);
        Assert.Empty(baseline.Warnings);
        Assert.Single(result.Warnings);
        Assert.Contains("Low output resolution (96 DPI); at least 250-300 DPI is recommended for optimal OCR.", result.Warnings);
    }
    #endregion

    #region CombinedQualityPenaltiesAreClampedToZero
    /// <summary>
    ///     A blank low-resolution output accumulates all applicable penalties without a negative score.
    /// </summary>
    [Fact]
    public void CombinedQualityPenaltiesAreClampedToZero()
    {
        using var image = new MagickImage(MagickColors.White, 200, 200);
        image.Density = new Density(96);
        var result = new AdaptiveDocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), new PreprocessingOptions { TargetResolution = OcrResolution.Dpi96 });

        Assert.Equal(0.0, result.QualityConfidence);
        Assert.False(result.IsRecommendedForOcr);
        Assert.Equal(3, result.Warnings.Count);
        Assert.Contains("Low edge sharpness detected; the image may be out of focus or affected by motion blur.", result.Warnings);
    }
    #endregion

    #region QualityRecommendationUsesExactThreshold
    /// <summary>
    ///     The recommendation threshold is inclusive and warnings are snapshotted.
    /// </summary>
    [Theory]
    [InlineData(0.59, false)]
    [InlineData(0.60, true)]
    [InlineData(1.0, true)]
    public void QualityRecommendationUsesExactThreshold(double score, bool expectedRecommendation)
    {
        var warnings = new List<string> { "Test warning" };
        var result = new PreprocessingResult(Array.Empty<byte>(), false, 1, false, 1, 1, 300, score, warnings);
        warnings.Clear();

        Assert.Equal(expectedRecommendation, result.IsRecommendedForOcr);
        Assert.Equal(score, result.QualityConfidence);
        Assert.Single(result.Warnings);
    }
    #endregion

    #region CreateTextImage
    /// <summary>
    ///     Draws black block lettering on white without relying on installed fonts.
    /// </summary>
    private static MagickImage CreateTextImage()
    {
        var image = new MagickImage(MagickColors.White, 100, 80);
        new Drawables().FillColor(MagickColors.Black)
            .Rectangle(10, 20, 13, 55).Rectangle(14, 20, 24, 23).Rectangle(14, 36, 22, 39).Rectangle(14, 52, 24, 55)
            .Rectangle(32, 20, 35, 55).Rectangle(36, 52, 47, 55)
            .Rectangle(55, 20, 58, 55).Rectangle(59, 20, 70, 23).Rectangle(59, 52, 70, 55).Rectangle(70, 20, 73, 55)
            .Draw(image);
        return image;
    }
    #endregion

    #region NoScaling
    /// <summary>
    ///     Creates options that keep the small test images at their original size.
    /// </summary>
    private static PreprocessingOptions NoScaling() => new() { TargetResolution = null, TargetMinWidth = 100, MinDpi = 0 };
    #endregion

    #region RecordingLogger
    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new List<(LogLevel Level, string Message)>();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) where TState : notnull
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
    #endregion
}
