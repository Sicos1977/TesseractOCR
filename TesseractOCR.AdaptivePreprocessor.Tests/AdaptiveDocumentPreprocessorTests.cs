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
using TesseractOCR.ImageMagick;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Tests the adaptive document preprocessing pipeline.
/// </summary>
public sealed class AdaptiveDocumentPreprocessorTests
{
    #region ReadyImageIsPreservedAcrossPaths
    /// <summary>
    ///     A clean high-resolution page is passed through without modifying pixels or metadata.
    /// </summary>
    [Fact]
    public async Task ReadyImageIsPreservedAcrossPaths()
    {
        using var source = CreateReadyImage();
        var bytes = source.ToByteArray(MagickFormat.Png);
        using var decoded = new MagickImage(bytes);
        using var pixels = decoded.GetPixels();
        var expectedPixels = pixels.ToByteArray(PixelMapping.RGB);
        var logger = new RecordingLogger();
        var processor = new DocumentPreprocessor();
        var (encoded, result) = processor.Process(bytes, logger: logger);
        using var stream = new MemoryStream(bytes);
        var (asyncBytes, asyncResult) = await processor.ProcessAsync(stream);
        var (inPlace, inPlaceResult) = processor.Process(decoded);
        var (cloned, cloneResult) = processor.Process(decoded, cloneInput: true);
        using var clone = cloned;
        using var actualPixels = decoded.GetPixels();
        using var clonePixels = clone.GetPixels();
        var (tiffBytes, tiffResult) = processor.Process(bytes, outputFormat: MagickFormat.Tiff);
        using var tiff = new MagickImage(tiffBytes);
        using var tiffPixels = tiff.GetPixels();

        Assert.True(result.ProcessingSkipped);
        Assert.True(asyncResult.ProcessingSkipped);
        Assert.True(inPlaceResult.ProcessingSkipped);
        Assert.True(cloneResult.ProcessingSkipped);
        Assert.True(tiffResult.ProcessingSkipped);
        Assert.Equal(bytes, encoded);
        Assert.NotSame(bytes, encoded);
        Assert.Equal(bytes, asyncBytes);
        Assert.Same(decoded, inPlace);
        Assert.NotSame(decoded, clone);
        Assert.Equal(expectedPixels, actualPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(expectedPixels, clonePixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(expectedPixels, tiffPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(MagickFormat.Tiff, tiff.Format);
        Assert.Equal(source.Width, decoded.Width);
        Assert.Equal(source.Height, decoded.Height);
        Assert.Equal(1.0, result.AppliedScaleFactor);
        Assert.False(result.SkewAngleCorrected);
        Assert.Equal(300, result.OutputDpi);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("preprocessing was skipped"));
    }
    #endregion

    #region ReadyTextRemainsRecognizable
    /// <summary>
    ///     Skipping a clean text image preserves its pixels and its Tesseract recognition result.
    /// </summary>
    [Fact]
    public void ReadyTextRemainsRecognizable()
    {
        using var source = new MagickImage(Path.Combine(AppContext.BaseDirectory, "Data", "PSM_SingleLine.png"));
        source.Extent(605, 400, Gravity.Center, MagickColors.White);
        source.Density = new Density(300);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var processor = new DocumentPreprocessor();
        var (output, result) = processor.Process(bytes);
        using var input = Pix.Image.LoadFromMemory(output);
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        using var page = engine.Process(input, PageSegMode.SingleLine);

        Assert.True(result.ProcessingSkipped);
        Assert.Equal(bytes, output);
        Assert.Contains("This is a lot of 12 point text to test the", page.Text);
    }
    #endregion

    #region ForceProcessingAndRequestedOperationsAreHonored
    /// <summary>
    ///     The override and explicit transformations bypass the readiness shortcut.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ForceProcessingAndRequestedOperationsAreHonored(int mode)
    {
        using var source = CreateReadyImage();
        var options = new PreprocessingOptions { EnableDeskew = false };
        if (mode == 0) options.ForceProcessing = true;
        if (mode == 1) options.OutputBinary = true;
        if (mode == 2) options.RegionOfInterest = new MagickGeometry(0, 0, 400, 400);
        if (mode == 3) options.TargetPaperFormat = PaperFormat.A4;
        if (mode == 4) options.TargetResolution = OcrResolution.Dpi150;
        if (mode == 5) options.BorderPaddingPixels = 30;
        if (mode == 6) { options.TargetResolution = null; options.MinDpi = 400; }

        var (encoded, result) = new DocumentPreprocessor().Process(source.ToByteArray(MagickFormat.Png), options);
        using var output = new MagickImage(encoded);
        Assert.False(result.ProcessingSkipped);
        if (mode == 0) Assert.Equal(source.Width + 40, output.Width);
        if (mode == 1) Assert.Equal(1u, output.Depth);
        if (mode == 2) Assert.Equal(440u, output.Width);
        if (mode == 3) Assert.Equal(2480u, output.Width);
        if (mode == 4) Assert.Equal(150, result.OutputDpi);
        if (mode == 5) Assert.Equal(source.Width + 60, output.Width);
        if (mode == 6) Assert.True(result.AppliedScaleFactor > 1);
    }
    #endregion

    #region ImperfectInputsAreNotSkipped
    /// <summary>
    ///     Blank, colored, blurred, skewed and low-resolution images are not considered ready.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ImperfectInputsAreNotSkipped(int mode)
    {
        using var source = CreateReadyImage();
        if (mode == 0) source.Density = new Density(150);
        if (mode == 1) source.Blur(0, 2);
        if (mode == 2) { source.BackgroundColor = MagickColors.White; source.Rotate(5); }
        if (mode == 3) new Drawables().FillColor(MagickColors.Red).Rectangle(10, 10, 30, 30).Draw(source);
        if (mode == 4) { source.Read(MagickColors.White, 800, 600); source.Density = new Density(300); }
        if (mode == 5) { source.BackgroundColor = MagickColors.White; source.Rotate(5); source.Threshold(new Percentage(50)); }
        if (mode == 6) source.Density = new Density(300, 150);
        var (_, result) = new DocumentPreprocessor().Process(source.ToByteArray(MagickFormat.Png));
        Assert.False(result.ProcessingSkipped);
    }
    #endregion

    #region CreateReadyImage
    /// <summary>
    ///     Creates an opaque high-resolution page with straight black text-like strokes.
    /// </summary>
    private static MagickImage CreateReadyImage()
    {
        var image = new MagickImage(MagickColors.White, 800, 600) { Density = new Density(300) };
        var drawing = new Drawables().FillColor(MagickColors.Black);
        for (var y = 100; y < 500; y += 50)
        for (var x = 80; x < 700; x += 22)
            drawing.Rectangle(x, y, x + 7, y + 22);
        drawing.Draw(image);
        return image;
    }
    #endregion

    #region CleanScanProducesPngWithoutLowContrastBranch
    /// <summary>
    ///     A white image with black vector lettering retains the clean-scan path.
    /// </summary>
    [Fact]
    public void CleanScanProducesPngWithoutLowContrastBranch()
    {
        using var image = CreateTextImage();
        var (imageBytes, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), NoScaling());

        Assert.False(result.DetectedAsLowContrastOrPhoto);
        Assert.Equal(1.0, result.AppliedScaleFactor);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, imageBytes.Take(8));
        using var processed = new MagickImage(imageBytes);
        Assert.Equal(MagickFormat.Png, processed.Format);
        Assert.True(processed.Width >= image.Width + 40);
        Assert.True(processed.Height >= image.Height + 40);
    }
    #endregion

    #region EncodesOutputInConfiguredFormat
    /// <summary>
    ///     Each input path emits bytes in the selected writable image format.
    /// </summary>
    [Theory]
    [InlineData(MagickFormat.Png)]
    [InlineData(MagickFormat.Jpeg)]
    [InlineData(MagickFormat.Tiff)]
    public async Task EncodesOutputInConfiguredFormat(MagickFormat format)
    {
        using var source = CreateTextImage();
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        IDocumentPreprocessor preprocessor = new DocumentPreprocessor();
        var byteResult = preprocessor.Process(bytes, options, outputFormat: format);
        using var stream = new MemoryStream(bytes);
        var streamResult = await preprocessor.ProcessAsync(stream, options, outputFormat: format);
        var (processed, imageResult) = preprocessor.Process(source, options, cloneInput: true);
        using var processedImage = processed;

        foreach (var result in new[] { byteResult, streamResult })
        {
            using var output = new MagickImage(result.ImageBytes);
            Assert.Equal(format, output.Format);
            Assert.Equal((uint)result.Result.OutputWidth, output.Width);
            Assert.Equal((uint)result.Result.OutputHeight, output.Height);
        }
        Assert.Equal((uint)imageResult.OutputWidth, processedImage.Width);
        Assert.Equal((uint)imageResult.OutputHeight, processedImage.Height);
    }
    #endregion

    #region RejectsInvalidOutputFormat
    /// <summary>
    ///     Invalid output formats fail before encoded input is read or processed.
    /// </summary>
    [Theory]
    [InlineData(MagickFormat.Unknown)]
    [InlineData((MagickFormat)int.MaxValue)]
    public async Task RejectsInvalidOutputFormat(MagickFormat format)
    {
        IDocumentPreprocessor processor = new DocumentPreprocessor();
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => processor.Process(Array.Empty<byte>(), outputFormat: format));
        Assert.Equal("outputFormat", exception.ParamName);
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var asyncException = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => processor.ProcessAsync(stream, outputFormat: format));
        Assert.Equal("outputFormat", asyncException.ParamName);
        Assert.Equal(0, stream.Position);
    }
    #endregion

    #region MagickImageInputMatchesEncodedInput
    /// <summary>
    ///     Direct input preserves the source and produces the same pixels and diagnostics as encoded input.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MagickImageInputMatchesEncodedInput(bool binary)
    {
        using var original = CreateTextImage();
        original.Density = new Density(300);
        var sourceBytes = original.ToByteArray(MagickFormat.Png);
        using var source = new MagickImage(sourceBytes);
        var sourceSnapshot = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        options.OutputBinary = binary;
        IDocumentPreprocessor preprocessor = new DocumentPreprocessor();
        var (expectedBytes, expected) = preprocessor.Process(sourceBytes, options);
        var (actualImage, actual) = preprocessor.Process(source, options, cloneInput: true);
        using var outputImage = actualImage;

        Assert.NotSame(source, outputImage);
        Assert.Equal(sourceSnapshot, source.ToByteArray(MagickFormat.Png));
        Assert.Equal(expected.OutputWidth, actual.OutputWidth);
        Assert.Equal(expected.OutputHeight, actual.OutputHeight);
        Assert.Equal(expected.OutputDpi, actual.OutputDpi);
        Assert.Equal(expected.AppliedScaleFactor, actual.AppliedScaleFactor);
        Assert.Equal(expected.SkewAngleCorrected, actual.SkewAngleCorrected);
        Assert.Equal(expected.DetectedAsLowContrastOrPhoto, actual.DetectedAsLowContrastOrPhoto);
        Assert.Equal(expected.QualityConfidence, actual.QualityConfidence);
        Assert.Equal(expected.Warnings, actual.Warnings);

        using var encodedOutput = new MagickImage(expectedBytes);
        using var expectedPixels = encodedOutput.GetPixels();
        using var actualPixels = outputImage.GetPixels();
        Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), actualPixels.ToByteArray(PixelMapping.RGB));
        using var roundTrip = new MagickImage(outputImage.ToByteArray(MagickFormat.Png));
        using var roundTripPixels = roundTrip.GetPixels();
        Assert.Equal(actualPixels.ToByteArray(PixelMapping.RGB), roundTripPixels.ToByteArray(PixelMapping.RGB));
    }
    #endregion

    #region ClonedOutputSurvivesSourceDisposal
    /// <summary>
    ///     The caller-owned output clone remains usable after disposing the source.
    /// </summary>
    [Fact]
    public void ClonedOutputSurvivesSourceDisposal()
    {
        var source = CreateTextImage();
        var (image, result) = new DocumentPreprocessor().Process(source, NoScaling(), cloneInput: true);
        using var output = image;
        source.Dispose();

        Assert.Equal((uint)result.OutputWidth, output.Width);
        Assert.Equal((uint)result.OutputHeight, output.Height);
    }
    #endregion

    #region MagickInputCanBeProcessedInPlace
    /// <summary>
    ///     The default modifies the source and leaves its lifetime with the caller.
    /// </summary>
    [Fact]
    public void MagickInputCanBeProcessedInPlace()
    {
        using var source = CreateTextImage();
        var options = NoScaling();
        options.EnableDeskew = false;
        IDocumentPreprocessor preprocessor = new DocumentPreprocessor();
        var (cloned, expected) = preprocessor.Process(source, options, cloneInput: true);
        using var expectedImage = cloned;
        var (processed, result) = preprocessor.Process(source, options);

        Assert.Same(source, processed);
        Assert.Equal(140u, source.Width);
        Assert.Equal(120u, source.Height);
        using (var expectedPixels = expectedImage.GetPixels())
        using (var actualPixels = source.GetPixels())
            Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), actualPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(expected.QualityConfidence, result.QualityConfidence);
        Assert.Equal(expected.Warnings, result.Warnings);

        Assert.Equal(140u, source.Width);
        using var output = new MagickImage(source);
        Assert.Equal(120u, output.Height);
    }
    #endregion

    #region MagickInputRejectsInvalidValues
    /// <summary>
    ///     Invalid direct inputs are rejected without disposing the source image.
    /// </summary>
    [Fact]
    public void MagickInputRejectsInvalidValues()
    {
        var preprocessor = new DocumentPreprocessor();
        Assert.Throws<ArgumentNullException>(() => preprocessor.Process((MagickImage)null!));
        using var source = CreateTextImage();
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(source, new PreprocessingOptions { BorderPaddingPixels = -1 }));
        var invalidRegion = new PreprocessingOptions { RegionOfInterest = new MagickGeometry(-1, 0, 10, 10) };
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(source, invalidRegion));
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(source, invalidRegion, cloneInput: true));
        Assert.Equal(100u, source.Width);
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
        var preprocessor = new DocumentPreprocessor();
        using var stream = new MemoryStream(bytes);
        var (imageBytes, result) = await preprocessor.ProcessAsync(stream, options);
        using var png = Pix.Image.LoadFromMemory(imageBytes);
        using var direct = ProcessToBinaryPix(preprocessor, bytes, options);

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
        var processor = new DocumentPreprocessor();
        var (imageBytes, result) = processor.Process(bytes, options);
        var (processed, _) = processor.Process(source, options, cloneInput: true);
        using var processedImage = processed;
        using var direct = processedImage.ToPix();
        options.OutputBinary = false;
        var (explicitGrayscale, _) = processor.Process(bytes, options);
        using var defaultImage = new MagickImage(imageBytes);
        using var explicitImage = new MagickImage(explicitGrayscale);
        using var defaultPixels = defaultImage.GetPixels();
        using var explicitPixels = explicitImage.GetPixels();

        Assert.True(result.DetectedAsLowContrastOrPhoto);
        Assert.Equal(8, direct.Depth);
        Assert.Equal(defaultImage.Width, explicitImage.Width);
        Assert.Equal(defaultImage.Height, explicitImage.Height);
        Assert.Equal(defaultPixels.ToByteArray(PixelMapping.RGB), explicitPixels.ToByteArray(PixelMapping.RGB));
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
        var processor = new DocumentPreprocessor();
        var (processed, result) = processor.Process(source, NoScaling(), cloneInput: true);
        using var processedImage = processed;
        using var direct = processedImage.ToPix();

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
        var processor = new DocumentPreprocessor();
        using var png = Pix.Image.LoadFromMemory(processor.Process(bytes, options).ImageBytes);
        using var direct = ProcessToBinaryPix(processor, bytes, options);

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
        var (processed, _) = new DocumentPreprocessor().Process(source, NoScaling(), cloneInput: true);
        using var processedImage = processed;
        using var result = processedImage.ToPix();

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
        var processor = new DocumentPreprocessor();
        var options = new PreprocessingOptions { OutputBinary = true };
        using var input = direct ? ProcessToBinaryPix(processor, bytes, options) : Pix.Image.LoadFromMemory(processor.Process(bytes, options).ImageBytes);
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

    #region ProcessToBinaryPix
    /// <summary>
    ///     Preprocesses a decoded image and converts it to a 1-bit Pix through the ImageMagick bridge.
    /// </summary>
    private static Pix.Image ProcessToBinaryPix(DocumentPreprocessor processor, byte[] bytes, PreprocessingOptions options)
    {
        using var source = new MagickImage(bytes);
        processor.Process(source, options);
        using var pix = source.ToPix();
        return pix.Binarize(128);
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

        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), logger: logger);

        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Loaded source image"));
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Measured source brightness"));
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Deskew skipped"));
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Information && entry.Message.Contains("Preprocessed image to"));
        Assert.NotEmpty(result.Warnings);
        Assert.Equal(result.Warnings.Count, logger.Entries.Count(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Preprocessing quality warning")));
        Assert.All(result.Warnings, warning =>
            Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains(warning)));
    }
    #endregion

    #region ProblemBasedCleanupPreservesTextAndGrayscale
    /// <summary>
    ///     Independent cleanup retains dark text and gray output on encoded and direct paths.
    /// </summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task ProblemBasedCleanupPreservesTextAndGrayscale(bool shadowRemoval, bool binary)
    {
        using var source = new MagickImage(MagickColors.White, 400, 300);
        var drawing = new Drawables();
        for (var x = 0; x < 400; x++)
        {
            var shade = (byte)(100 + x * 130 / 399);
            drawing.FillColor(new MagickColor(shade, shade, shade)).Rectangle(x, 0, x, 299);
        }
        drawing.FillColor(MagickColors.Black).Rectangle(70, 110, 80, 140).Rectangle(270, 110, 280, 140).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        options.UseProblemBasedCleanup = true;
        options.EnableShadowRemoval = shadowRemoval;
        options.EnableDeskew = false;
        options.BorderPaddingPixels = 0;
        options.OutputBinary = binary;
        var logger = new RecordingLogger();
        var processor = new DocumentPreprocessor();
        using var decoded = new MagickImage(bytes);
        var (encoded, result) = processor.Process(bytes, options, logger);
        var (direct, directResult) = processor.Process(decoded, options, cloneInput: true);
        using var directImage = direct;
        using var output = new MagickImage(encoded);
        using var pixels = output.GetPixels();
        using var directPixels = directImage.GetPixels();
        using var stream = new MemoryStream(bytes);
        var (streamBytes, streamResult) = await processor.ProcessAsync(stream, options);
        using var streamImage = new MagickImage(streamBytes);
        using var streamPixels = streamImage.GetPixels();

        Assert.Equal(pixels.ToByteArray(PixelMapping.RGB), directPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(pixels.ToByteArray(PixelMapping.RGB), streamPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(result.CleanupDecisions.Select(decision => decision.ToString()), streamResult.CleanupDecisions.Select(decision => decision.ToString()));
        Assert.Equal(result.CleanupDecisions.Select(decision => decision.ToString()), directResult.CleanupDecisions.Select(decision => decision.ToString()));
        Assert.Contains(result.CleanupDecisions, decision => decision.Step == "Shadow removal" && decision.Outcome == (shadowRemoval ? CleanupOutcome.Applied : CleanupOutcome.Skipped));
        Assert.Contains(result.CleanupDecisions, decision => decision.Details.Contains("grayscale retained"));
        Assert.Contains(logger.Entries, entry => entry.Message.Contains("Shadow removal"));
        Assert.InRange(pixels.GetPixel(75, 125).ToColor()!.R, (byte)0, (byte)40);
        Assert.InRange(pixels.GetPixel(275, 125).ToColor()!.R, (byte)0, (byte)40);
        if (binary)
            Assert.All(pixels.ToByteArray(PixelMapping.RGB)!, value => Assert.True(value is 0 or 255));
        else
            Assert.Contains(pixels.ToByteArray(PixelMapping.RGB)!, value => value is > 0 and < 255);
    }
    #endregion

    #region ProblemBasedCleanupRejectsLocalDarkLoss
    /// <summary>
    ///     A candidate that erases a dark region is rejected before it modifies the image.
    /// </summary>
    [Fact]
    public void ProblemBasedCleanupRejectsLocalDarkLoss()
    {
        using var source = new MagickImage(MagickColors.White, 400, 300);
        new Drawables().FillColor(new MagickColor("#505050")).Rectangle(0, 0, 190, 299).Draw(source);
        var options = NoScaling();
        options.UseProblemBasedCleanup = true;
        options.EnableDeskew = false;
        options.BorderPaddingPixels = 0;
        var (encoded, result) = new DocumentPreprocessor().Process(source.ToByteArray(MagickFormat.Png), options);
        using var output = new MagickImage(encoded);
        using var pixels = output.GetPixels();
        Assert.Contains(result.CleanupDecisions, decision => decision.Step == "Shadow removal" && decision.Outcome == CleanupOutcome.Rejected);
        Assert.Contains(result.Warnings, warning => warning.Contains("cleanup step was rejected"));
        Assert.InRange(pixels.GetPixel(50, 150).ToColor()!.R, (byte)75, (byte)85);
    }
    #endregion

    #region SparseShadowedAndDarkPagesRetainText
    /// <summary>
    ///     Adaptive cleanup preserves dark strokes and brightens backgrounds on both input paths.
    /// </summary>
    [Theory]
    [InlineData(0, false, false)]
    [InlineData(0, false, true)]
    [InlineData(0, true, false)]
    [InlineData(0, true, true)]
    [InlineData(1, false, false)]
    [InlineData(1, false, true)]
    [InlineData(1, true, false)]
    [InlineData(1, true, true)]
    [InlineData(2, false, false)]
    [InlineData(2, false, true)]
    [InlineData(2, true, false)]
    [InlineData(2, true, true)]
    public void SparseShadowedAndDarkPagesRetainText(int page, bool binary, bool shadowRemoval)
    {
        using var source = new MagickImage(new MagickColor(page == 2 ? "#646464" : "#ffffff"), 400, 300);
        var drawing = new Drawables();
        if (page == 1)
            drawing.FillColor(new MagickColor("#808080")).Rectangle(0, 0, 199, 299);
        drawing.FillColor(new MagickColor(page == 2 ? "#101010" : "#000000"))
            .Rectangle(70, 110, 80, 140).Rectangle(270, 110, 280, 140).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = NoScaling();
        options.BorderPaddingPixels = 0;
        options.EnableDeskew = false;
        options.OutputBinary = binary;
        options.EnableShadowRemoval = shadowRemoval;
        var processor = new DocumentPreprocessor();

        var (encoded, encodedResult) = processor.Process(bytes, options);
        var (direct, directResult) = processor.Process(source, options, cloneInput: true);
        using var directImage = direct;
        using var encodedImage = new MagickImage(encoded);
        using var encodedPixels = encodedImage.GetPixels();
        using var directPixels = directImage.GetPixels();
        Assert.True(encodedResult.DetectedAsLowContrastOrPhoto);
        Assert.DoesNotContain(encodedResult.Warnings, warning => warning.StartsWith("Cleanup was reverted"));
        Assert.Equal(encodedResult.DetectedAsLowContrastOrPhoto, directResult.DetectedAsLowContrastOrPhoto);
        Assert.Equal(encodedPixels.ToByteArray(PixelMapping.RGB), directPixels.ToByteArray(PixelMapping.RGB));
        Assert.InRange(encodedImage.Statistics().Composite().Mean / Quantum.Max, 0.90, 1.0);
        Assert.InRange(encodedPixels.GetPixel(20, 20).ToColor()!.R, (byte)230, byte.MaxValue);
        Assert.InRange(encodedPixels.GetPixel(380, 20).ToColor()!.R, (byte)230, byte.MaxValue);
        foreach (var x in new[] { 75, 275 })
        for (var y = 115; y <= 135; y++)
            Assert.InRange(encodedPixels.GetPixel(x, y).ToColor()!.R, (byte)0, (byte)40);
        if (binary)
            Assert.All(encodedPixels.ToByteArray(PixelMapping.RGB)!, value => Assert.True(value is 0 or 255));
    }
    #endregion

    #region GradientShadowRetainsDarkText
    /// <summary>
    ///     Smooth illumination changes are removed without erasing text on either side of the page.
    /// </summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GradientShadowRetainsDarkText(bool binary, bool shadowRemoval)
    {
        using var source = new MagickImage(MagickColors.White, 400, 300);
        var drawing = new Drawables();
        for (var x = 0; x < 400; x++)
        {
            var shade = (byte)(100 + x * 130 / 399);
            drawing.FillColor(new MagickColor(shade, shade, shade)).Rectangle(x, 0, x, 299);
        }
        drawing.FillColor(new MagickColor("#101010"))
            .Rectangle(70, 110, 80, 140).Rectangle(270, 110, 280, 140).Draw(source);
        var options = NoScaling();
        options.BrightnessThreshold = 1;
        options.BorderPaddingPixels = 0;
        options.EnableDeskew = false;
        options.EnableShadowRemoval = shadowRemoval;
        options.OutputBinary = binary;

        var (encoded, result) = new DocumentPreprocessor().Process(source.ToByteArray(MagickFormat.Png), options);
        using var output = new MagickImage(encoded);
        using var pixels = output.GetPixels();
        Assert.DoesNotContain(result.Warnings, warning => warning.StartsWith("Cleanup was reverted"));
        Assert.InRange(output.Statistics().Composite().Mean / Quantum.Max, 0.90, 1.0);
        Assert.InRange(pixels.GetPixel(20, 20).ToColor()!.R, (byte)230, byte.MaxValue);
        Assert.InRange(pixels.GetPixel(380, 20).ToColor()!.R, (byte)230, byte.MaxValue);
        foreach (var x in new[] { 75, 275 })
        for (var y = 115; y <= 135; y++)
            Assert.InRange(pixels.GetPixel(x, y).ToColor()!.R, (byte)0, (byte)40);
    }
    #endregion

    #region ExcessiveDarkeningRevertsCleanup
    /// <summary>
    ///     A cleanup that greatly darkens a bright page is reverted and reported on both input paths.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExcessiveDarkeningRevertsCleanup(bool binary)
    {
        using var original = new MagickImage(new MagickColor("#dddddd"), 400, 300);
        new Drawables().FillColor(MagickColors.White).Rectangle(360, 0, 399, 299)
            .FillColor(MagickColors.Black).Rectangle(70, 110, 80, 140).Draw(original);
        var bytes = original.ToByteArray(MagickFormat.Png);
        using var expected = new MagickImage(bytes);
        expected.ColorSpace = ColorSpace.Gray;
        if (binary)
        {
            expected.Alpha(AlphaAction.Remove);
            expected.Threshold(new Percentage(50));
        }
        using var source = new MagickImage(bytes);
        var options = NoScaling();
        options.BrightnessThreshold = 0;
        options.ContrastStdDevThreshold = 0;
        options.EnableDeskew = false;
        options.BorderPaddingPixels = 0;
        options.OutputBinary = binary;
        var logger = new RecordingLogger();
        var processor = new DocumentPreprocessor();

        var (encoded, encodedResult) = processor.Process(bytes, options, logger);
        var (direct, directResult) = processor.Process(source, options);
        using var output = new MagickImage(encoded);
        using var expectedPixels = expected.GetPixels();
        using var outputPixels = output.GetPixels();
        using var directPixels = direct.GetPixels();
        Assert.Same(source, direct);
        Assert.False(encodedResult.DetectedAsLowContrastOrPhoto);
        Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), outputPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(outputPixels.ToByteArray(PixelMapping.RGB), directPixels.ToByteArray(PixelMapping.RGB));
        Assert.InRange(outputPixels.GetPixel(20, 20).ToColor()!.R, (byte)220, byte.MaxValue);
        Assert.InRange(outputPixels.GetPixel(75, 125).ToColor()!.R, (byte)0, (byte)40);
        Assert.Contains(encodedResult.Warnings, warning => warning.StartsWith("Cleanup was reverted"));
        Assert.Equal(encodedResult.Warnings, directResult.Warnings);
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Cleanup was reverted"));
    }
    #endregion

    #region LostContrastRevertsCleanup
    /// <summary>
    ///     Cleanup that removes essentially all source contrast restores the original grayscale pixels.
    /// </summary>
    [Fact]
    public void LostContrastRevertsCleanup()
    {
        using var original = new MagickImage(MagickColors.White, 3, 3);
        new Drawables().FillColor(MagickColors.Black).Point(0, 0).Point(0, 2).Point(2, 0).Point(2, 2).Draw(original);
        var bytes = original.ToByteArray(MagickFormat.Png);
        using var expected = new MagickImage(bytes);
        expected.ColorSpace = ColorSpace.Gray;
        using var source = new MagickImage(bytes);
        var options = NoScaling();
        options.BrightnessThreshold = 1;
        options.EnableShadowRemoval = false;
        options.EnableDeskew = false;
        options.BorderPaddingPixels = 0;
        var processor = new DocumentPreprocessor();

        var (encoded, encodedResult) = processor.Process(bytes, options);
        var (direct, directResult) = processor.Process(source, options, cloneInput: true);
        using var output = new MagickImage(encoded);
        using var directImage = direct;
        using var expectedPixels = expected.GetPixels();
        using var outputPixels = output.GetPixels();
        using var directPixels = directImage.GetPixels();
        Assert.True(encodedResult.DetectedAsLowContrastOrPhoto);
        Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), outputPixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(outputPixels.ToByteArray(PixelMapping.RGB), directPixels.ToByteArray(PixelMapping.RGB));
        Assert.Contains(encodedResult.Warnings, warning => warning.StartsWith("Cleanup was reverted"));
        Assert.Equal(encodedResult.Warnings, directResult.Warnings);
    }
    #endregion

    #region BinaryContrastLossIsReported
    /// <summary>
    ///     Binary output remains binary but warns if its fixed threshold removes the remaining contrast.
    /// </summary>
    [Fact]
    public void BinaryContrastLossIsReported()
    {
        using var original = new MagickImage(new MagickColor("#dddddd"), 400, 300);
        new Drawables().FillColor(MagickColors.White).Rectangle(360, 0, 399, 299)
            .FillColor(new MagickColor("#aaaaaa")).Rectangle(70, 110, 80, 140).Draw(original);
        var options = NoScaling();
        options.BrightnessThreshold = 0;
        options.ContrastStdDevThreshold = 0;
        options.EnableDeskew = false;
        options.BorderPaddingPixels = 0;
        options.OutputBinary = true;
        var logger = new RecordingLogger();

        var (encoded, result) = new DocumentPreprocessor().Process(original.ToByteArray(MagickFormat.Png), options, logger);
        using var output = new MagickImage(encoded);
        Assert.InRange(output.Statistics().Composite().StandardDeviation / Quantum.Max, 0, 0.005);
        Assert.Contains(result.Warnings, warning => warning.StartsWith("The final binary threshold removed nearly all contrast"));
        Assert.Contains(logger.Entries, entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The final binary threshold removed nearly all contrast"));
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

        var (imageBytes, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);

        Assert.True(result.DetectedAsLowContrastOrPhoto);
        using var processed = new MagickImage(imageBytes);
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
        var preprocessor = new DocumentPreprocessor();
        var baselineOptions = NoScaling();
        baselineOptions.BorderPaddingPixels = 0;
        var (_, baseline) = preprocessor.Process(bytes, baselineOptions);
        var expectedScale = baseline.OutputWidth < targetWidth && 150 < minDpi
            ? Math.Max(2.0, (double)targetWidth / baseline.OutputWidth)
            : 1.0;
        var (_, result) = preprocessor.Process(bytes, options);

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

        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), NoScaling());

        Assert.True(result.SkewAngleCorrected);

        var disabledOptions = NoScaling();
        disabledOptions.EnableDeskew = false;
        var (_, disabledResult) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), disabledOptions);

        Assert.False(disabledResult.SkewAngleCorrected);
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
        var (imageBytes, result) = await new DocumentPreprocessor().ProcessAsync(stream, NoScaling());

        Assert.False(result.DetectedAsLowContrastOrPhoto);
        Assert.True(stream.CanRead);
        using var processed = new MagickImage(imageBytes);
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

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new DocumentPreprocessor().ProcessAsync(stream, cancellationToken: cancellation.Token));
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

        Assert.IsType<DocumentPreprocessor>(provider.GetRequiredService<IDocumentPreprocessor>());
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
        Assert.Throws<ArgumentOutOfRangeException>(() => new DocumentPreprocessor().Process(Array.Empty<byte>(), options));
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
        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png));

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
        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png));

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
        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), new PreprocessingOptions { BorderPaddingPixels = 0 });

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
        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);

        Assert.InRange(result.QualityConfidence, 0.0, 0.50);
        Assert.False(result.IsRecommendedForOcr);
        Assert.Contains("The processed image has low average brightness; this may indicate a dark background, shadows, or predominantly dark content.", result.Warnings);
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
        var preprocessor = new DocumentPreprocessor();
        image.Density = new Density(300);
        var (_, baseline) = preprocessor.Process(image.ToByteArray(MagickFormat.Png));
        var (_, result) = preprocessor.Process(bytes, new PreprocessingOptions { TargetResolution = OcrResolution.Dpi96 });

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
        var (_, result) = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), new PreprocessingOptions { TargetResolution = OcrResolution.Dpi96 });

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
        var result = new PreprocessingResult(false, 1, false, 1, 1, 300, score, warnings);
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
