//
// PaperAndResolutionTests.cs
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

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Verifies exact output dimensions, DPI metadata and paper canvas positioning.
/// </summary>
public sealed class PaperAndResolutionTests
{
    #region NormalizesResolutionUpAndDown
    /// <summary>
    ///     Resizes after deskew and writes the requested resolution to the PNG metadata.
    /// </summary>
    [Theory]
    [InlineData(150, 2.0)]
    [InlineData(600, 0.5)]
    public void NormalizesResolutionUpAndDown(int sourceDpi, double expectedScale)
    {
        using var image = CreateBlockImage();
        image.Density = new Density(sourceDpi);
        var bytes = image.ToByteArray(MagickFormat.Tiff);
        var preprocessor = new DocumentPreprocessor();
        var baselineOptions = CleanOptions();
        baselineOptions.TargetResolution = null;
        var baseline = preprocessor.Process(bytes, baselineOptions);
        var result = preprocessor.Process(bytes, CleanOptions());

        Assert.Equal(expectedScale, result.Result.AppliedScaleFactor, 5);
        Assert.Equal((int)Math.Round(baseline.Result.OutputWidth * expectedScale, MidpointRounding.AwayFromZero), result.Result.OutputWidth);
        Assert.Equal((int)Math.Round(baseline.Result.OutputHeight * expectedScale, MidpointRounding.AwayFromZero), result.Result.OutputHeight);
        AssertOutput(result, result.Result.OutputWidth, result.Result.OutputHeight, 300);
    }
    #endregion

    #region WritesEverySupportedOutputResolution
    /// <summary>
    ///     Every supported target resolution is preserved in result and PNG metadata.
    /// </summary>
    [Theory]
    [InlineData(OcrResolution.Dpi72)]
    [InlineData(OcrResolution.Dpi96)]
    [InlineData(OcrResolution.Dpi100)]
    [InlineData(OcrResolution.Dpi150)]
    [InlineData(OcrResolution.Dpi200)]
    [InlineData(OcrResolution.Dpi300)]
    [InlineData(OcrResolution.Dpi600)]
    public void WritesEverySupportedOutputResolution(OcrResolution resolution)
    {
        using var image = CreateBlockImage();
        image.Density = new Density(300);
        var options = CleanOptions();
        options.TargetResolution = resolution;
        var result = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Tiff), options);

        Assert.Equal((int)resolution / 300.0, result.Result.AppliedScaleFactor, 5);
        AssertOutput(result, result.Result.OutputWidth, result.Result.OutputHeight, (int)resolution);
    }
    #endregion

    #region DefaultOptionsNormalizeTo300Dpi
    /// <summary>
    ///     Default options retain their explicit resolution, orientation and alignment defaults.
    /// </summary>
    [Fact]
    public void DefaultOptionsNormalizeTo300Dpi()
    {
        var options = new PreprocessingOptions();
        Assert.Equal(OcrResolution.Dpi300, options.TargetResolution);
        Assert.Null(options.TargetPaperFormat);
        Assert.Equal(PageOrientation.Portrait, options.Orientation);
        Assert.Equal(CanvasAlignment.Center, options.Alignment);
        Assert.True(options.EnableDeskew);
        Assert.False(options.TrimExcessMargins);
    }
    #endregion

    #region ConvertsCentimeterDensityBeforeScaling
    /// <summary>
    ///     PNG's centimeter-based density is converted to DPI before calculating the scale factor.
    /// </summary>
    [Fact]
    public void ConvertsCentimeterDensityBeforeScaling()
    {
        using var image = CreateBlockImage();
        image.Density = new Density(150);
        var result = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), CleanOptions());

        Assert.InRange(result.Result.AppliedScaleFactor, 1.999, 2.001);
        AssertOutput(result, result.Result.OutputWidth, result.Result.OutputHeight, 300);
    }
    #endregion

    #region KeepsDimensionsWithinFivePercentTolerance
    /// <summary>
    ///     Small density differences update metadata without resampling the pixels.
    /// </summary>
    [Fact]
    public void KeepsDimensionsWithinFivePercentTolerance()
    {
        using var image = CreateBlockImage();
        image.Density = new Density(299);
        var bytes = image.ToByteArray(MagickFormat.Tiff);
        var options = CleanOptions();
        options.TargetResolution = null;
        var baseline = new DocumentPreprocessor().Process(bytes, options);
        var result = new DocumentPreprocessor().Process(bytes, CleanOptions());

        Assert.Equal(1.0, result.Result.AppliedScaleFactor);
        AssertOutput(result, baseline.Result.OutputWidth, baseline.Result.OutputHeight, 300);
    }
    #endregion

    #region MissingDensityUsesWidthFallback
    /// <summary>
    ///     Missing density triggers smart enlargement or reduction based on width.
    /// </summary>
    [Theory]
    [InlineData(250, 2.5)]
    [InlineData(150, 2.0)]
    [InlineData(100, 1.0)]
    [InlineData(50, 0.5)]
    public void MissingDensityUsesWidthFallback(int targetWidth, double expectedScale)
    {
        using var image = new MagickImage(MagickColors.White, 100, 80);
        var bytes = image.ToByteArray(MagickFormat.Bmp);
        var preprocessor = new DocumentPreprocessor();
        var baselineOptions = CleanOptions();
        baselineOptions.TargetResolution = null;
        var baseline = preprocessor.Process(bytes, baselineOptions);
        var options = CleanOptions();
        options.TargetMinWidth = targetWidth;
        options.MinDpi = 250;
        var result = preprocessor.Process(bytes, options);

        Assert.Equal(expectedScale, result.Result.AppliedScaleFactor, 5);
        AssertOutput(result,
            (int)Math.Round(baseline.Result.OutputWidth * expectedScale, MidpointRounding.AwayFromZero),
            (int)Math.Round(baseline.Result.OutputHeight * expectedScale, MidpointRounding.AwayFromZero), 300);
    }
    #endregion

    #region A4CanvasHasExactDimensions
    /// <summary>
    ///     Paper canvases ignore border padding and use exact ISO millimeter dimensions.
    /// </summary>
    [Theory]
    [InlineData(PageOrientation.Portrait, 2480, 3508)]
    [InlineData(PageOrientation.Landscape, 3508, 2480)]
    public void A4CanvasHasExactDimensions(PageOrientation orientation, int width, int height)
    {
        using var image = CreateBlockImage();
        var options = CleanOptions();
        options.TargetPaperFormat = PaperFormat.A4;
        options.Orientation = orientation;
        options.BorderPaddingPixels = 20;
        var result = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);

        AssertOutput(result, width, height, 300);
    }
    #endregion

    #region AlignsBlackContentOnPaper
    /// <summary>
    ///     Checks black content and white padding for every horizontal and vertical canvas anchor.
    /// </summary>
    [Theory]
    [InlineData(CanvasAlignment.TopLeft, 0, 0)]
    [InlineData(CanvasAlignment.TopCenter, 1, 0)]
    [InlineData(CanvasAlignment.TopRight, 2, 0)]
    [InlineData(CanvasAlignment.MiddleLeft, 0, 1)]
    [InlineData(CanvasAlignment.Center, 1, 1)]
    [InlineData(CanvasAlignment.MiddleRight, 2, 1)]
    [InlineData(CanvasAlignment.BottomLeft, 0, 2)]
    [InlineData(CanvasAlignment.BottomCenter, 1, 2)]
    [InlineData(CanvasAlignment.BottomRight, 2, 2)]
    public void AlignsBlackContentOnPaper(CanvasAlignment alignment, int horizontalAnchor, int verticalAnchor)
    {
        foreach (var tall in new[] { false, true })
        {
            using var image = new MagickImage(MagickColors.White, 80, 80);
            new Drawables().FillColor(MagickColors.Black)
                .Rectangle(20, 20, tall ? 39 : 59, tall ? 59 : 39).Draw(image);
            var options = CleanOptions();
            options.TargetPaperFormat = PaperFormat.A4;
            options.Alignment = alignment;
            options.TrimExcessMargins = true;
            var result = new DocumentPreprocessor().Process(image.ToByteArray(MagickFormat.Png), options);
            using var output = new MagickImage(result.ImageBytes);
            using var pixels = output.GetPixels();

            var contentWidth = tall ? 1754 : 2480;
            var contentHeight = tall ? 3508 : 1240;
            var x = (2480 - contentWidth) * horizontalAnchor / 2;
            var y = (3508 - contentHeight) * verticalAnchor / 2;
            Assert.InRange(pixels.GetPixel(x + contentWidth / 8, y + contentHeight / 8).ToColor()!.R, (byte)0, (byte)5);
            Assert.InRange(pixels.GetPixel(x + contentWidth * 7 / 8, y + contentHeight * 7 / 8).ToColor()!.R, (byte)0, (byte)5);
            if (tall)
            {
                var whiteX = horizontalAnchor == 2 ? 10 : 2470;
                Assert.Equal(Quantum.Max, pixels.GetPixel(whiteX, 1754).ToColor()!.R);
            }
            else
            {
                var whiteY = verticalAnchor == 2 ? 10 : 3498;
                Assert.Equal(Quantum.Max, pixels.GetPixel(1240, whiteY).ToColor()!.R);
            }
        }
    }
    #endregion

    #region DefaultFormatPreservesIncomingDimensions
    /// <summary>
    ///     Default uses the incoming image dimensions instead of creating a paper canvas.
    /// </summary>
    [Fact]
    public void DefaultFormatPreservesIncomingDimensions()
    {
        using var image = CreateBlockImage();
        var bytes = image.ToByteArray(MagickFormat.Png);
        var baselineOptions = CleanOptions();
        baselineOptions.TargetResolution = null;
        var defaultOptions = CleanOptions();
        defaultOptions.TargetResolution = null;
        defaultOptions.TargetPaperFormat = PaperFormat.Default;

        var preprocessor = new DocumentPreprocessor();
        var baseline = preprocessor.Process(bytes, baselineOptions);
        var result = preprocessor.Process(bytes, defaultOptions);

        Assert.Equal((baseline.Result.OutputWidth, baseline.Result.OutputHeight), (result.Result.OutputWidth, result.Result.OutputHeight));
    }
    #endregion

    #region TrimChangesContentScaleButNotCanvas
    /// <summary>
    ///     Trimming removes source margins before fitting without changing the exact output canvas.
    /// </summary>
    [Fact]
    public void TrimChangesContentScaleButNotCanvas()
    {
        using var image = CreateBlockImage();
        var bytes = image.ToByteArray(MagickFormat.Png);
        var options = CleanOptions();
        options.TargetPaperFormat = PaperFormat.A4;
        options.TargetResolution = OcrResolution.Dpi72;
        var preprocessor = new DocumentPreprocessor();
        var untrimmed = preprocessor.Process(bytes, options);
        options.TrimExcessMargins = true;
        var trimmed = preprocessor.Process(bytes, options);

        Assert.True(trimmed.Result.AppliedScaleFactor > untrimmed.Result.AppliedScaleFactor);
        AssertOutput(trimmed, untrimmed.Result.OutputWidth, untrimmed.Result.OutputHeight, 72);
    }
    #endregion

    #region PaddingOnlyChangesFreeSizeOutput
    /// <summary>
    ///     Free-size outputs include the configured border in the reported dimensions.
    /// </summary>
    [Fact]
    public void PaddingOnlyChangesFreeSizeOutput()
    {
        using var image = CreateBlockImage();
        image.Density = new Density(300);
        var bytes = image.ToByteArray(MagickFormat.Tiff);
        var options = CleanOptions();
        var preprocessor = new DocumentPreprocessor();
        var unpadded = preprocessor.Process(bytes, options);
        options.BorderPaddingPixels = 7;
        var padded = preprocessor.Process(bytes, options);

        AssertOutput(padded, unpadded.Result.OutputWidth + 14, unpadded.Result.OutputHeight + 14, 300);
    }
    #endregion

    #region RejectsInvalidPaperOptions
    /// <summary>
    ///     Invalid enums and a paper format without resolution fail explicitly.
    /// </summary>
    [Fact]
    public void RejectsInvalidPaperOptions()
    {
        var preprocessor = new DocumentPreprocessor();
        Assert.Throws<ArgumentException>(() => preprocessor.Process(Array.Empty<byte>(), new PreprocessingOptions { TargetPaperFormat = PaperFormat.A4, TargetResolution = null }));
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(Array.Empty<byte>(), new PreprocessingOptions { TargetResolution = (OcrResolution)400 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(Array.Empty<byte>(), new PreprocessingOptions { TargetPaperFormat = (PaperFormat)999 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(Array.Empty<byte>(), new PreprocessingOptions { Alignment = (CanvasAlignment)999 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => preprocessor.Process(Array.Empty<byte>(), new PreprocessingOptions { Orientation = (PageOrientation)999 }));
    }
    #endregion

    #region CreateBlockImage
    /// <summary>
    ///     Creates a simple document with explicit white margins and black content.
    /// </summary>
    private static MagickImage CreateBlockImage()
    {
        var image = new MagickImage(MagickColors.White, 100, 80);
        new Drawables().FillColor(MagickColors.Black).Rectangle(20, 20, 79, 59).Draw(image);
        return image;
    }
    #endregion

    #region CleanOptions
    /// <summary>
    ///     Disables adaptive thresholding and fallback enlargement for geometry-focused tests.
    /// </summary>
    private static PreprocessingOptions CleanOptions() => new()
    {
        TargetResolution = OcrResolution.Dpi300,
        TargetMinWidth = 100,
        MinDpi = 0,
        BrightnessThreshold = 0,
        ContrastStdDevThreshold = 0,
        BorderPaddingPixels = 0
    };
    #endregion

    #region AssertOutput
    /// <summary>
    ///     Checks result metadata against the actual encoded PNG and its physical resolution.
    /// </summary>
    private static void AssertOutput((byte[] ImageBytes, PreprocessingResult Result) output, int width, int height, int dpi)
    {
        Assert.Equal(width, output.Result.OutputWidth);
        Assert.Equal(height, output.Result.OutputHeight);
        Assert.Equal(dpi, output.Result.OutputDpi);
        using var image = new MagickImage(output.ImageBytes);
        Assert.Equal(MagickFormat.Png, image.Format);
        Assert.Equal((uint)width, image.Width);
        Assert.Equal((uint)height, image.Height);
        var density = image.Density.ChangeUnits(DensityUnit.PixelsPerInch);
        Assert.InRange(density.X, dpi - 0.02, dpi + 0.02);
        Assert.InRange(density.Y, dpi - 0.02, dpi + 0.02);
    }
    #endregion
}
