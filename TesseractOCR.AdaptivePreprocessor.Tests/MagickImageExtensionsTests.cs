//
// MagickImageExtensionsTests.cs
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
using TesseractOCR.ImageMagick;
using TesseractOCR.Pix;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Tests direct conversion from ImageMagick images to Pix.
/// </summary>
public sealed class MagickImageExtensionsTests
{
    #region ToPixCopiesPixelsAndResolution
    /// <summary>
    ///     Copies color pixels across chunk boundaries and converts both density axes to DPI.
    /// </summary>
    [Fact]
    public void ToPixCopiesPixelsAndResolution()
    {
        using var source = new MagickImage(MagickColors.Red, 3, 70);
        source.Density = new Density(100, 50, DensityUnit.PixelsPerCentimeter);
        new Drawables().FillColor(MagickColors.Blue).Rectangle(1, 65, 1, 65).Draw(source);

        using var pix = source.ToPix();
        Assert.Equal(3, pix.Width);
        Assert.Equal(70, pix.Height);
        Assert.Equal(32, pix.Depth);
        Assert.Equal(254, pix.XRes);
        Assert.Equal(127, pix.YRes);
        Assert.Equal(0xff000000u, Pixel(pix, 0, 0));
        Assert.Equal(0x0000ff00u, Pixel(pix, 1, 65));
        Assert.Equal(0xff000000u, Pixel(pix, 2, 69));
        source.Dispose();
        Assert.Equal(0x0000ff00u, Pixel(pix, 1, 65));
    }
    #endregion

    #region ToPixCopiesGrayscaleWithPaddedRows
    /// <summary>
    ///     Grayscale pixels retain their values across padded rows and chunk boundaries.
    /// </summary>
    [Fact]
    public void ToPixCopiesGrayscaleWithPaddedRows()
    {
        using var source = new MagickImage(MagickColors.White, 3, 70);
        new Drawables().FillColor(MagickColors.Black).Rectangle(1, 65, 1, 65).Draw(source);
        source.ColorSpace = ColorSpace.Gray;
        source.Alpha(AlphaAction.Off);
        using var pix = source.ToPix();
        Assert.Equal(8, pix.Depth);
        Assert.Equal(0xffffff00u, Pixel(pix, 0, 0));
        Assert.Equal(0u, Pixel(pix, 1, 65));
        Assert.Equal(0xffffff00u, Pixel(pix, 2, 69));
    }
    #endregion

    #region ToPixCompositesGrayscaleTransparency
    /// <summary>
    ///     Transparent grayscale is flattened to white in an 8-bit Pix.
    /// </summary>
    [Fact]
    public void ToPixCompositesGrayscaleTransparency()
    {
        using var source = new MagickImage(MagickColors.Transparent, 2, 1);
        source.ColorSpace = ColorSpace.Gray;
        using (var pixels = source.GetPixels())
            pixels.SetPixel(1, 0, new byte[] { 0, 128 });

        using var pix = source.ToPix();
        Assert.Equal(8, pix.Depth);
        Assert.Equal(0xffffff00u, Pixel(pix, 0, 0));
        Assert.Equal(0x7f7f7f00u, Pixel(pix, 1, 0));
    }
    #endregion

    #region ToPixCompositesTransparencyOverWhite
    /// <summary>
    ///     Transparent and partially transparent pixels are composited without mutating the source.
    /// </summary>
    [Fact]
    public void ToPixCompositesTransparencyOverWhite()
    {
        using var source = new MagickImage(MagickColors.Transparent, 2, 1);
        using (var pixels = source.GetPixels())
            pixels.SetPixel(1, 0, new byte[] { 255, 0, 0, 128 });

        using var pix = source.ToPix();
        Assert.Equal(0xffffff00u, Pixel(pix, 0, 0));
        Assert.Equal(0xff7f7f00u, Pixel(pix, 1, 0));
        Assert.True(source.HasAlpha);
        using var originalPixels = source.GetPixels();
        Assert.Equal(128, originalPixels.ToByteArray(PixelMapping.RGBA)![7]);
    }
    #endregion

    #region ToPixConvertsCmykWithoutModifyingSource
    /// <summary>
    ///     Non-RGB source colors are converted before pixel extraction.
    /// </summary>
    [Fact]
    public void ToPixConvertsCmykWithoutModifyingSource()
    {
        using var source = new MagickImage(MagickColors.Red, 1, 1);
        source.ColorSpace = ColorSpace.CMYK;
        using var pix = source.ToPix();
        Assert.Equal(0xff000000u, Pixel(pix, 0, 0));
        Assert.Equal(ColorSpace.CMYK, source.ColorSpace);
    }
    #endregion

    #region ProcessToPixMatchesPngOutput
    /// <summary>
    ///     The direct path preserves dimensions, resolution and pixel values from the PNG pipeline.
    /// </summary>
    [Fact]
    public void ProcessToPixMatchesPngOutput()
    {
        using var source = new MagickImage(MagickColors.White, 31, 25);
        new Drawables().FillColor(MagickColors.Black).Rectangle(5, 5, 20, 18).Draw(source);
        var bytes = source.ToByteArray(MagickFormat.Png);
        var options = new PreprocessingOptions { TargetResolution = OcrResolution.Dpi300, BorderPaddingPixels = 3 };
        var processor = new AdaptiveDocumentPreprocessor();
        var result = processor.Process(bytes, options);
        using var expected = new MagickImage(result.ProcessedImageBytes);
        using var expectedPixels = expected.GetPixels();
        var rgba = expectedPixels.ToByteArray(PixelMapping.RGBA)!;
        using var actual = processor.ProcessToPix(bytes, options);

        Assert.Equal(result.OutputWidth, actual.Width);
        Assert.Equal(result.OutputHeight, actual.Height);
        Assert.Equal(result.OutputDpi, actual.XRes);
        Assert.Equal(result.OutputDpi, actual.YRes);
        for (var y = 0; y < actual.Height; y++)
        for (var x = 0; x < actual.Width; x++)
        {
            var offset = (y * actual.Width + x) * 4;
            var alpha = rgba[offset + 3];
            var red = (rgba[offset] * alpha + 255 * (255 - alpha) + 127) / 255;
            var green = (rgba[offset + 1] * alpha + 255 * (255 - alpha) + 127) / 255;
            var blue = (rgba[offset + 2] * alpha + 255 * (255 - alpha) + 127) / 255;
            Assert.Equal(Data.EncodeAsRGBA((byte)red, (byte)green, (byte)blue, 0), Pixel(actual, x, y));
        }
    }
    #endregion

    #region ToPixRejectsNull
    /// <summary>
    ///     Null source images are rejected explicitly.
    /// </summary>
    [Fact]
    public void ToPixRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => MagickImageExtensions.ToPix(null!));
    }
    #endregion

    #region Pixel
    /// <summary>
    ///     Reads a Pix pixel as packed RGB.
    /// </summary>
    private static uint Pixel(Image image, int x, int y)
    {
        var data = image.GetData();
        if (image.Depth == 8)
        {
            var value = Marshal.ReadByte(data.PixData, y * data.WordsPerLine * sizeof(uint) + (x ^ 3));
            return Data.EncodeAsRGBA(value, value, value, 0);
        }

        return unchecked((uint)Marshal.ReadInt32(data.PixData, (y * data.WordsPerLine + x) * sizeof(uint)));
    }
    #endregion
}
