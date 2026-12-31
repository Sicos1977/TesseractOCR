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
