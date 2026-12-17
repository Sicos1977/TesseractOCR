//
// SKBitmapExtensions.cs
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

using System;
using SkiaSharp;
using TesseractOCR.ImageConversion;
using TesseractOCR.Pix;

namespace TesseractOCR.SkiaSharp;

/// <summary>
///     Converts between SkiaSharp bitmaps and Leptonica images without image encoding.
/// </summary>
// ReSharper disable once InconsistentNaming
public static class SKBitmapExtensions
{
    #region ToPix
    /// <summary>
    ///     Copies a bitmap to a caller-owned Pix, compositing transparency over white for OCR.
    /// </summary>
    /// <remarks>
    ///     Gray8 becomes 8-bit grayscale; other readable formats are normalized by Skia to sRGB
    ///     and become 32-bit RGB. Premultiplied alpha is unpremultiplied before compositing.
    ///     Skia bitmaps do not carry DPI; zero leaves it unknown, and a positive value sets both axes.
    ///     The source is not modified or disposed.
    /// </remarks>
    public static unsafe Image ToPix(this SKBitmap bitmap, int dpi = 0)
    {
        if (bitmap == null)
            throw new ArgumentNullException(nameof(bitmap));

        if (bitmap.Handle == IntPtr.Zero)
            throw new ObjectDisposedException(nameof(bitmap));

        if (dpi < 0)
            throw new ArgumentOutOfRangeException(nameof(dpi), "DPI must be zero (unknown) or positive.");

        if (bitmap.Width <= 0 || bitmap.Height <= 0 || bitmap.GetPixels() == IntPtr.Zero)
            throw new ArgumentException("The bitmap must contain readable pixels.", nameof(bitmap));

        using var colorSpace = SKColorSpace.CreateSrgb();
        var grayscale = bitmap.ColorType == SKColorType.Gray8;
        var info = new SKImageInfo(bitmap.Width, bitmap.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul, colorSpace);
        using var normalized = new SKBitmap(info);

        if (normalized.GetPixels() == IntPtr.Zero)
            throw new InvalidOperationException("SkiaSharp could not allocate the conversion bitmap.");

        using var pixels = bitmap.PeekPixels();

        if (pixels == null || !pixels.ReadPixels(info, normalized.GetPixels(), normalized.RowBytes))
            throw new NotSupportedException($"SkiaSharp could not convert the {bitmap.ColorType} bitmap to sRGB pixels.");

        var image = Image.Create(info.Width, info.Height, grayscale ? 8 : 32);

        try
        {
            image.XRes = dpi;
            image.YRes = dpi;
            var destination = image.GetData();

            for (var y = 0; y < info.Height; y++)
            {
                var sourceRow = (byte*)normalized.GetPixels() + (long)y * normalized.RowBytes;
                var destinationRow = (uint*)destination.PixData + (long)y * destination.WordsPerLine;
                for (var x = 0; x < info.Width; x++)
                {
                    var alpha = sourceRow[x * 4 + 3];
                    var red = (byte)((sourceRow[x * 4] * alpha + 255 * (255 - alpha) + 127) / 255);
                    var green = (byte)((sourceRow[x * 4 + 1] * alpha + 255 * (255 - alpha) + 127) / 255);
                    var blue = (byte)((sourceRow[x * 4 + 2] * alpha + 255 * (255 - alpha) + 127) / 255);
                    if (grayscale)
                        Data.SetDataByte(destinationRow, x, red);
                    else
                        destinationRow[x] = Data.EncodeAsRGBA(red, green, blue, 0);
                }
            }
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
        finally
        {
            GC.KeepAlive(bitmap);
            GC.KeepAlive(image);
        }
    }
    #endregion

    #region ToSKBitmap
    /// <summary>
    ///     Copies any supported Pix depth or colormap to a caller-owned opaque sRGB RGBA8888 bitmap.
    /// </summary>
    /// <remarks>
    ///     Binary zero is white; other grayscale depths are scaled to 8 bits (16-bit uses the high byte).
    ///     The low byte of 32-bit Pix pixels is ignored. SKBitmap cannot retain Pix DPI or other metadata.
    ///     The source is not modified or disposed.
    /// </remarks>
    // ReSharper disable once InconsistentNaming
    public static unsafe SKBitmap ToSKBitmap(this Image image)
    {
        var reader = new PixPixelReader(image);
        using var colorSpace = SKColorSpace.CreateSrgb();

        var bitmap = new SKBitmap(new SKImageInfo(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Opaque, colorSpace));
        try
        {
            var pixels = bitmap.GetPixels();

            if (pixels == IntPtr.Zero)
                throw new InvalidOperationException("SkiaSharp could not allocate the output bitmap.");

            for (var y = 0; y < image.Height; y++)
            {
                var row = (byte*)pixels + (long)y * bitmap.RowBytes;
            
                for (var x = 0; x < image.Width; x++)
                {
                    var rgb = reader.Read(x, y);
                    row[x * 4] = (byte)(rgb >> 24);
                    row[x * 4 + 1] = (byte)(rgb >> 16);
                    row[x * 4 + 2] = (byte)(rgb >> 8);
                    row[x * 4 + 3] = 255;
                }
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
        finally
        {
            GC.KeepAlive(image);
        }
    }
    #endregion
}