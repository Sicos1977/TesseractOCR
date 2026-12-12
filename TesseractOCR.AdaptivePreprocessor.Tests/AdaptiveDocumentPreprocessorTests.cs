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

using ImageMagick;
using ImageMagick.Drawing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TesseractOCR.AdaptivePreprocessor;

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
