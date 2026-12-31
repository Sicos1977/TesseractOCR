//
// RegionOfInterestTests.cs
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
using TesseractOCR.Enums;
using TesseractOCR.ImageMagick;
using PixImage = TesseractOCR.Pix.Image;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Verifies source-coordinate cropping, resolution changes and zone-only OCR.
/// </summary>
public sealed class RegionOfInterestTests
{
    #region CropsBeforeUpscalingInEveryOutputPath
    /// <summary>
    ///     Crops at 72-DPI source coordinates before resizing to 300 DPI, excluding all exterior pixels.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CropsBeforeUpscalingInEveryOutputPath(bool binary)
    {
        using var source = new MagickImage(MagickColors.Black, 100, 80);
        source.Density = new Density(72, 72, DensityUnit.PixelsPerInch);
        new Drawables().FillColor(MagickColors.White).Rectangle(60, 50, 83, 61).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Tiff);
        var originalBytes = bytes.ToArray();
        var options = new PreprocessingOptions
        {
            RegionOfInterest = new MagickGeometry(60, 50, 24, 12),
            TargetResolution = OcrResolution.Dpi300,
            BorderPaddingPixels = 0,
            OutputBinary = binary
        };
        var processor = new DocumentPreprocessor();
        var (imageBytes, result) = processor.Process(bytes, options);
        using var stream = new MemoryStream(bytes);
        var (asyncBytes, asyncResult) = await processor.ProcessAsync(stream, options);
        using var decoded = new MagickImage(bytes);
        var (processed, _) = processor.Process(decoded, options, cloneInput: true);
        using var processedImage = processed;
        using var grayPix = processedImage.ToPix();
        using var pix = binary ? grayPix.Binarize(128) : grayPix.Clone();
        using var png = new MagickImage(imageBytes);
        using var asyncPng = new MagickImage(asyncBytes);
        using var direct = pix.ToMagickImage();

        Assert.Equal(100, result.OutputWidth);
        Assert.Equal(50, result.OutputHeight);
        Assert.Equal(300.0 / 72, result.AppliedScaleFactor, 8);
        Assert.Equal(300, result.OutputDpi);
        Assert.Equal(result.OutputWidth, pix.Width);
        Assert.Equal(result.OutputHeight, pix.Height);
        Assert.Equal(300, pix.XRes);
        Assert.Equal(300, pix.YRes);
        Assert.Equal(binary ? 1 : 8, pix.Depth);
        Assert.Equal(result.OutputWidth, asyncResult.OutputWidth);
        Assert.Equal(result.OutputHeight, asyncResult.OutputHeight);
        Assert.Equal(result.AppliedScaleFactor, asyncResult.AppliedScaleFactor);
        Assert.Equal(result.QualityConfidence, asyncResult.QualityConfidence);
        Assert.False(result.SkewAngleCorrected);
        Assert.True(stream.CanRead);
        Assert.Equal(originalBytes, bytes);
        AssertWhite(png);
        AssertWhite(asyncPng);
        AssertWhite(direct);
    }
    #endregion

    #region NullAndFullImageRegionsPreserveExistingOutput
    /// <summary>
    ///     An unset region retains full-image behavior; an exact full-image rectangle is equivalent.
    /// </summary>
    [Fact]
    public void NullAndFullImageRegionsPreserveExistingOutput()
    {
        Assert.Null(new PreprocessingOptions().RegionOfInterest);
        using var source = new MagickImage(MagickColors.White, 80, 60);
        new Drawables().FillColor(MagickColors.Black).Rectangle(20, 15, 50, 45).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var processor = new DocumentPreprocessor();
        var (baselineBytes, baseline) = processor.Process(bytes, UnscaledOptions());
        var options = UnscaledOptions();
        options.RegionOfInterest = new MagickGeometry(0, 0, 80, 60);
        var (imageBytes, result) = processor.Process(bytes, options);
        Assert.Equal(baseline.OutputWidth, result.OutputWidth);
        Assert.Equal(baseline.OutputHeight, result.OutputHeight);
        Assert.Equal(baseline.AppliedScaleFactor, result.AppliedScaleFactor);
        Assert.Equal(baseline.QualityConfidence, result.QualityConfidence);
        Assert.Equal(baseline.DetectedAsLowContrastOrPhoto, result.DetectedAsLowContrastOrPhoto);
        using var expected = new MagickImage(baselineBytes);
        using var actual = new MagickImage(imageBytes);
        using var expectedPixels = expected.GetPixels();
        using var actualPixels = actual.GetPixels();
        Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), actualPixels.ToByteArray(PixelMapping.RGB));
    }
    #endregion

    #region RegionAtBottomRightAllowsExactBoundary
    /// <summary>
    ///     A one-pixel zone ending exactly at both image bounds is valid and rebased to zero.
    /// </summary>
    [Fact]
    public void RegionAtBottomRightAllowsExactBoundary()
    {
        using var source = new MagickImage(MagickColors.Black, 100, 80);
        new Drawables().FillColor(MagickColors.White).Rectangle(99, 79, 99, 79).Draw(source);
        var options = UnscaledOptions();
        options.RegionOfInterest = new MagickGeometry(99, 79, 1, 1);
        var (output, _) = new DocumentPreprocessor().Process(source, options);
        Assert.Equal(1u, output.Width);
        Assert.Equal(1u, output.Height);
        AssertWhite(output);
    }
    #endregion

    #region RejectsInvalidRegionsWithoutClipping
    /// <summary>
    ///     Invalid origins, extents and overflowing endpoints are rejected by both output paths.
    /// </summary>
    [Theory]
    [InlineData(-1, 0, 10, 10)]
    [InlineData(0, -1, 10, 10)]
    [InlineData(0, 0, 0, 10)]
    [InlineData(0, 0, 10, 0)]
    [InlineData(100, 0, 1, 1)]
    [InlineData(0, 80, 1, 1)]
    [InlineData(90, 0, 11, 10)]
    [InlineData(0, 70, 10, 11)]
    [InlineData(int.MaxValue, 0, int.MaxValue, 1)]
    [InlineData(0, int.MaxValue, 1, int.MaxValue)]
    public void RejectsInvalidRegionsWithoutClipping(int x, int y, int width, int height)
    {
        using var source = new MagickImage(MagickColors.White, 100, 80);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = UnscaledOptions();
        options.RegionOfInterest = new MagickGeometry(x, y, (uint)width, (uint)height);
        var processor = new DocumentPreprocessor();
        var pngException = Assert.Throws<ArgumentOutOfRangeException>(() => processor.Process(bytes, options));
        var imageException = Assert.Throws<ArgumentOutOfRangeException>(() => processor.Process(source, options, cloneInput: true));
        Assert.Equal(nameof(PreprocessingOptions.RegionOfInterest), pngException.ParamName);
        Assert.Equal(nameof(PreprocessingOptions.RegionOfInterest), imageException.ParamName);
    }
    #endregion

    #region OcrReceivesOnlyTheSelectedZone
    /// <summary>
    ///     Matches preprocessing an isolated text line even when unrelated dark content surrounds it.
    /// </summary>
    [Fact]
    public void OcrReceivesOnlyTheSelectedZone()
    {
        using var line = new MagickImage(Path.Combine(AppContext.BaseDirectory, "Data", "PSM_SingleLine.png"));
        using var source = new MagickImage(MagickColors.Black, line.Width + 160, line.Height + 120);
        source.Composite(line, 80, 60, CompositeOperator.Copy);
        var options = UnscaledOptions();
        options.BorderPaddingPixels = 20;
        var processor = new DocumentPreprocessor();
        using var expected = PixImage.LoadFromMemory(processor.Process(line.ToByteArray(MagickFormat.Png), options).ImageBytes);
        options.RegionOfInterest = new MagickGeometry(80, 60, line.Width, line.Height);
        using var actual = PixImage.LoadFromMemory(processor.Process(source.ToByteArray(MagickFormat.Png), options).ImageBytes);
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        using var expectedImage = expected.ToMagickImage();
        using var actualImage = actual.ToMagickImage();
        using var expectedPixels = expectedImage.GetPixels();
        using var actualPixels = actualImage.GetPixels();
        Assert.Equal(expectedPixels.ToByteArray(PixelMapping.RGB), actualPixels.ToByteArray(PixelMapping.RGB));
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        using var page = engine.Process(actual, PageSegMode.SingleLine);
        Assert.Contains("This is a lot of 12 point text to test the", page.Text);
    }
    #endregion

    #region UnscaledOptions
    /// <summary>
    ///     Disables scaling and padding to isolate cropping from later geometry changes.
    /// </summary>
    private static PreprocessingOptions UnscaledOptions() => new()
    {
        TargetResolution = null,
        TargetMinWidth = 1,
        MinDpi = 0,
        BorderPaddingPixels = 0
    };
    #endregion

    #region AssertWhite
    /// <summary>
    ///     Checks every returned channel to ensure no exterior black pixels survived cropping.
    /// </summary>
    private static void AssertWhite(MagickImage image)
    {
        using var pixels = image.GetPixels();
        var values = pixels.ToByteArray(PixelMapping.RGB);
        Assert.NotNull(values);
        Assert.NotEmpty(values);
        Assert.All(values, value => Assert.Equal((byte)255, value));
    }
    #endregion
}
