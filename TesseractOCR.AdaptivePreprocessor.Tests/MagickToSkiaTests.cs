//
// MagickToSkiaTests.cs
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

using ImageMagick;
using ImageMagick.Drawing;
using SkiaSharp;
using TesseractOCR.ImageMagick.SkiaSharp;
using Bridge = TesseractOCR.ImageMagick.SkiaSharp.MagickImageExtensions;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>Verifies direct Magick.NET to SkiaSharp pixel conversion.</summary>
public sealed class MagickToSkiaTests
{
    #region ToSKBitmapCopiesOpaqueAndGrayPixels
    /// <summary>Copies colors across chunk boundaries and preserves grayscale.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToSKBitmapCopiesOpaqueAndGrayPixels(bool gray)
    {
        using var source = new MagickImage(MagickColors.White, 3, 70);
        new Drawables().FillColor(gray ? MagickColors.Black : MagickColors.Red).Rectangle(1, 65, 1, 65).Draw(source);
        if (gray)
            source.ColorSpace = ColorSpace.Gray;
        source.Alpha(AlphaAction.Off);
        using var result = source.ToSKBitmap();
        Assert.Equal(3, result.Width);
        Assert.Equal(70, result.Height);
        Assert.Equal(SKColors.White, result.GetPixel(0, 0));
        Assert.Equal(gray ? SKColors.Black : SKColors.Red, result.GetPixel(1, 65));
        source.Dispose();
        Assert.Equal(gray ? SKColors.Black : SKColors.Red, result.GetPixel(1, 65));
    }
    #endregion

    #region ToSKBitmapCompositesAlpha
    /// <summary>Composites fully and partially transparent pixels over white without modifying the source.</summary>
    [Fact]
    public void ToSKBitmapCompositesAlpha()
    {
        using var source = new MagickImage(MagickColors.Transparent, 2, 1);
        using (var pixels = source.GetPixels())
            pixels.SetPixel(1, 0, new byte[] { 255, 0, 0, 128 });
        using var result = source.ToSKBitmap();
        Assert.Equal(SKColors.White, result.GetPixel(0, 0));
        Assert.Equal(new SKColor(255, 127, 127), result.GetPixel(1, 0));
        Assert.True(source.HasAlpha);
        using var original = source.GetPixels();
        Assert.Equal(128, original.ToByteArray(PixelMapping.RGBA)![7]);
    }
    #endregion

    #region ToSKBitmapCompositesGrayAlpha
    /// <summary>Composites transparent grayscale pixels without losing intensity.</summary>
    [Fact]
    public void ToSKBitmapCompositesGrayAlpha()
    {
        using var source = new MagickImage(MagickColors.Transparent, 2, 1);
        source.ColorSpace = ColorSpace.Gray;
        using (var pixels = source.GetPixels())
            pixels.SetPixel(1, 0, new byte[] { 0, 128 });
        using var result = source.ToSKBitmap();
        Assert.Equal(SKColors.White, result.GetPixel(0, 0));
        Assert.Equal(new SKColor(127, 127, 127), result.GetPixel(1, 0));
        Assert.Equal(ColorSpace.Gray, source.ColorSpace);
    }
    #endregion

    #region ToSKBitmapConvertsCmyk
    /// <summary>Converts other color spaces without changing the source.</summary>
    [Fact]
    public void ToSKBitmapConvertsCmyk()
    {
        using var source = new MagickImage(MagickColors.Red, 1, 1);
        source.ColorSpace = ColorSpace.CMYK;
        using var result = source.ToSKBitmap();
        Assert.Equal(SKColors.Red, result.GetPixel(0, 0));
        Assert.Equal(ColorSpace.CMYK, source.ColorSpace);
    }
    #endregion

    #region ToSKBitmapRejectsNull
    /// <summary>Rejects a null image.</summary>
    [Fact]
    public void ToSKBitmapRejectsNull() => Assert.Throws<ArgumentNullException>(() => Bridge.ToSKBitmap(null!));
    #endregion
}
