//
// ImageConversionExtensionsTests.cs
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
using SkiaSharp;
using TesseractOCR.ImageMagick;
using TesseractOCR.Pix;
using TesseractOCR.SkiaSharp;
using PixImage = TesseractOCR.Pix.Image;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Verifies equivalent bidirectional behavior of the standalone image bridge packages.
/// </summary>
public sealed class ImageConversionExtensionsTests
{
    #region FromPixPreservesEveryDepth
    /// <summary>
    ///     Expands every Pix depth, respecting padding, binary polarity and chunk boundaries.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    public unsafe void FromPixPreservesEveryDepth(int depth)
    {
        using var source = PixImage.Create(35, 70, depth);
        source.XRes = 203;
        source.YRes = 300;
        var data = source.GetData();
        var expected = new byte[source.Width * source.Height * 3];
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var value = depth == 32
                ? Data.EncodeAsRGBA((byte)(x * 7), (byte)(y * 3), (byte)(x + y), (byte)(x * y))
                : (uint)((x + y * 7) % (1 << depth));
            WriteValue(data, depth, x, y, value);
            var offset = (y * source.Width + x) * 3;
            if (depth == 32)
            {
                expected[offset] = (byte)(value >> 24);
                expected[offset + 1] = (byte)(value >> 16);
                expected[offset + 2] = (byte)(value >> 8);
            }
            else
            {
                var gray = (byte)(depth == 1 ? (value == 0 ? 255u : 0u)
                    : depth == 16 ? value >> 8 : value * 255 / ((1u << depth) - 1));
                expected[offset] = expected[offset + 1] = expected[offset + 2] = gray;
            }
        }

        AssertBothExports(source, expected);
        Assert.False(source.IsDisposed);
        Assert.Equal(depth, source.Depth);
        Assert.Equal(203, source.XRes);
        Assert.Equal(300, source.YRes);
    }
    #endregion

    #region FromPixExpandsEveryColormap
    /// <summary>
    ///     Resolves arbitrary palette colors rather than treating indices as grayscale.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void FromPixExpandsEveryColormap(int depth)
    {
        using var source = PixImage.Create(35, 3, depth);
        var colormap = Colormap.Create(depth);
        source.Colormap = colormap;
        Assert.True(colormap.AddColor(new Pix.Color(21, 43, 65)));
        Assert.True(colormap.AddColor(new Pix.Color(201, 123, 45)));
        var data = source.GetData();
        var expected = new byte[source.Width * source.Height * 3];
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var index = (x + y) % 2;
            WriteValue(data, depth, x, y, (uint)index);
            var offset = (y * source.Width + x) * 3;
            expected[offset] = (byte)(index == 0 ? 21 : 201);
            expected[offset + 1] = (byte)(index == 0 ? 43 : 123);
            expected[offset + 2] = (byte)(index == 0 ? 65 : 45);
        }
        AssertBothExports(source, expected);
        Assert.Same(colormap, source.Colormap);
        Assert.Equal(2, colormap.Count);
    }
    #endregion

    #region SkiaToPixHandlesFormatsAndAlpha
    /// <summary>
    ///     Normalizes channel order, padded rows, straight alpha and premultiplied alpha.
    /// </summary>
    [Theory]
    [InlineData(SKColorType.Rgba8888, SKAlphaType.Unpremul)]
    [InlineData(SKColorType.Bgra8888, SKAlphaType.Unpremul)]
    [InlineData(SKColorType.Rgba8888, SKAlphaType.Premul)]
    [InlineData(SKColorType.Bgra8888, SKAlphaType.Premul)]
    [InlineData(SKColorType.Rgba8888, SKAlphaType.Opaque)]
    public unsafe void SkiaToPixHandlesFormatsAndAlpha(SKColorType colorType, SKAlphaType alphaType)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(3, 3, colorType, alphaType), 20);
        var premultiplied = alphaType == SKAlphaType.Premul;
        var opaque = alphaType == SKAlphaType.Opaque;
        for (var y = 0; y < bitmap.Height; y++)
        {
            var row = (byte*)bitmap.GetPixels() + y * bitmap.RowBytes;
            for (var x = 0; x < bitmap.Width; x++)
            {
                var red = (byte)(premultiplied ? 20 : 40);
                var blue = (byte)(premultiplied ? 60 : 120);
                row[x * 4] = colorType == SKColorType.Rgba8888 ? red : blue;
                row[x * 4 + 1] = (byte)(premultiplied ? 40 : 80);
                row[x * 4 + 2] = colorType == SKColorType.Rgba8888 ? blue : red;
                row[x * 4 + 3] = (byte)(opaque ? 255 : 128);
            }
        }
        using var image = bitmap.ToPix(dpi: 254);
        Assert.Equal(32, image.Depth);
        Assert.Equal(254, image.XRes);
        Assert.Equal(254, image.YRes);
        using var result = image.ToSKBitmap();
        var expected = opaque ? new SKColor(40, 80, 120) : new SKColor(147, 167, 187);
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
            Assert.Equal(expected, result.GetPixel(x, y));
        Assert.Equal(20, bitmap.RowBytes);
        Assert.Equal(alphaType, bitmap.AlphaType);
    }
    #endregion

    #region SkiaToPixCompositesFullyTransparentPixels
    /// <summary>
    ///     Fully transparent pixels become white rather than black.
    /// </summary>
    [Fact]
    public void SkiaToPixCompositesFullyTransparentPixels()
    {
        using var source = new SKBitmap(new SKImageInfo(3, 1, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        source.Erase(SKColors.Transparent);
        using var image = source.ToPix();
        using var result = image.ToSKBitmap();
        Assert.Equal(SKColors.White, result.GetPixel(0, 0));
        Assert.Equal(SKColors.White, result.GetPixel(2, 0));
        Assert.Equal(0, image.XRes);
        Assert.Equal(0, image.YRes);
    }
    #endregion

    #region SkiaToPixPreservesGrayscale
    /// <summary>
    ///     Reads padded Gray8 rows without converting output to color or losing lower bytes.
    /// </summary>
    [Fact]
    public unsafe void SkiaToPixPreservesGrayscale()
    {
        using var source = new SKBitmap(new SKImageInfo(3, 70, SKColorType.Gray8, SKAlphaType.Opaque), 8);
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
            *((byte*)source.GetPixels() + y * source.RowBytes + x) = (byte)(y + x * 50);

        using var image = source.ToPix();
        Assert.Equal(8, image.Depth);
        using var result = image.ToSKBitmap();
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var gray = (byte)(y + x * 50);
            Assert.Equal(new SKColor(gray, gray, gray), result.GetPixel(x, y));
        }
    }
    #endregion

    #region ResultsRemainIndependentAfterSourceDisposal
    /// <summary>
    ///     Neither source disposal nor result mutation affects another conversion result.
    /// </summary>
    [Fact]
    public void ResultsRemainIndependentAfterSourceDisposal()
    {
        using var source = new MagickImage(MagickColors.Red, 3, 2);
        using var pix = source.ToPix();
        source.Dispose();
        using var magick = pix.ToMagickImage();
        using var skia = pix.ToSKBitmap();
        pix.Dispose();
        Assert.Equal(SKColors.Red, skia.GetPixel(2, 1));
        using var pixels = magick.GetPixels();
        Assert.Equal(new byte[] { 255, 0, 0 }, pixels.ToByteArray(2, 1, 1, 1, PixelMapping.RGB));
        skia.Erase(SKColors.Blue);
        Assert.Equal(new byte[] { 255, 0, 0 }, pixels.ToByteArray(2, 1, 1, 1, PixelMapping.RGB));
    }
    #endregion

    #region InvalidInputsAreRejected
    /// <summary>
    ///     Rejects null, empty, disposed and invalid-DPI inputs explicitly.
    /// </summary>
    [Fact]
    public void InvalidInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => MagickImageExtensions.ToMagickImage(null!));
        Assert.Throws<ArgumentNullException>(() => SKBitmapExtensions.ToSKBitmap(null!));
        Assert.Throws<ArgumentNullException>(() => SKBitmapExtensions.ToPix(null!));
        using var pix = PixImage.Create(1, 1, 32);
        pix.Dispose();
        Assert.Throws<ObjectDisposedException>(() => pix.ToMagickImage());
        Assert.Throws<ObjectDisposedException>(() => pix.ToSKBitmap());
        using var empty = new SKBitmap();
        Assert.Throws<ArgumentException>(() => empty.ToPix());
        using var bitmap = new SKBitmap(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => bitmap.ToPix(-1));
        bitmap.Dispose();
        Assert.Throws<ObjectDisposedException>(() => bitmap.ToPix());
    }
    #endregion

    #region AssertBothExports
    /// <summary>
    ///     Compares every RGB pixel and its return conversion in both backends.
    /// </summary>
    private static void AssertBothExports(PixImage source, byte[] expected)
    {
        using var magick = source.ToMagickImage();
        using var skia = source.ToSKBitmap();
        Assert.Equal((uint)source.Width, magick.Width);
        Assert.Equal((uint)source.Height, magick.Height);
        Assert.False(magick.HasAlpha);
        Assert.Equal(ColorSpace.sRGB, magick.ColorSpace);
        if (source.XRes > 0 && source.YRes > 0)
        {
            Assert.Equal(DensityUnit.PixelsPerInch, magick.Density.Units);
            Assert.Equal((double)source.XRes, magick.Density.X);
            Assert.Equal((double)source.YRes, magick.Density.Y);
        }
        else
        {
            Assert.Equal(DensityUnit.Undefined, magick.Density.Units);
        }
        using var pixels = magick.GetPixels();
        Assert.Equal(expected, pixels.ToByteArray(PixelMapping.RGB));
        Assert.Equal(source.Width, skia.Width);
        Assert.Equal(source.Height, skia.Height);
        Assert.Equal(SKAlphaType.Opaque, skia.AlphaType);
        Assert.Equal(SKColorType.Rgba8888, skia.ColorType);
        using var magickRoundTrip = magick.ToPix();
        using var skiaRoundTrip = skia.ToPix();
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var offset = (y * source.Width + x) * 3;
            var expectedColor = new SKColor(expected[offset], expected[offset + 1], expected[offset + 2]);
            Assert.Equal(expectedColor, skia.GetPixel(x, y));
            var rgb = Data.EncodeAsRGBA(expectedColor.Red, expectedColor.Green, expectedColor.Blue, 0);
            Assert.Equal(rgb, ReadRgb(magickRoundTrip, x, y));
            Assert.Equal(rgb, ReadRgb(skiaRoundTrip, x, y));
        }
    }
    #endregion

    #region ReadRgb
    /// <summary>
    ///     Reads a returned RGB Pix pixel directly, independently of reverse conversion.
    /// </summary>
    private static unsafe uint ReadRgb(PixImage image, int x, int y)
    {
        Assert.Equal(32, image.Depth);
        var data = image.GetData();
        return *((uint*)data.PixData + (long)y * data.WordsPerLine + x);
    }
    #endregion

    #region WriteValue
    /// <summary>
    ///     Writes a raw packed test pixel at the specified depth.
    /// </summary>
    private static unsafe void WriteValue(Data data, int depth, int x, int y, uint value)
    {
        var row = (uint*)data.PixData + (long)y * data.WordsPerLine;
        switch (depth)
        {
            case 1: Data.SetDataBit(row, x, value); break;
            case 2: Data.SetDataDIBit(row, x, value); break;
            case 4: Data.SetDataQBit(row, x, value); break;
            case 8: Data.SetDataByte(row, x, value); break;
            case 16: Data.SetDataTwoByte(row, x, value); break;
            case 32: row[x] = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(depth));
        }
    }
    #endregion
}
