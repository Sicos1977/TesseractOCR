//
// MagickImageExtensions.cs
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

using System;
using System.Runtime.InteropServices;
using ImageMagick;
using SkiaSharp;

namespace TesseractOCR.ImageMagick.SkiaSharp;

/// <summary>Converts Magick.NET Q8 images to SkiaSharp bitmaps for OCR.</summary>
public static class MagickImageExtensions
{
    #region ToSKBitmap
    /// <summary>
    ///     Copies an image to a caller-owned opaque sRGB bitmap without encoding it.
    /// </summary>
    /// <param name="image">The source Magick.NET Q8 image.</param>
    /// <returns>An independent bitmap that the caller must dispose.</returns>
    /// <remarks>Transparency is composited over white. The source is not changed or disposed; metadata and DPI are not retained.</remarks>
    // ReSharper disable once InconsistentNaming
    public static unsafe SKBitmap ToSKBitmap(this IMagickImage<byte> image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        var width = checked((int)image.Width);
        var height = checked((int)image.Height);
        
        if (width <= 0 || height <= 0)
            throw new ArgumentException("The image must contain pixels.", nameof(image));

        using var converted = image.ColorSpace is ColorSpace.sRGB or ColorSpace.Gray ? null : image.Clone();
        
        if (converted != null)
            converted.ColorSpace = ColorSpace.sRGB;

        var source = converted ?? image;

        using var sourcePixels = source.GetPixels();
        using var colorSpace = SKColorSpace.CreateSrgb();

        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque, colorSpace));

        try
        {
            var destination = bitmap.GetPixels();
            if (destination == IntPtr.Zero)
                throw new InvalidOperationException("SkiaSharp could not allocate the output bitmap.");

            var rowBytes = checked(width * 4);

            for (var y = 0; y < height;)
            {
                var rows = Math.Min(64, height - y);
                var values = sourcePixels.ToByteArray(0, y, (uint)width, (uint)rows, "RGBA")
                    ?? throw new InvalidOperationException("Failed to export ImageMagick pixels.");

                for (var row = 0; row < rows; row++)
                {
                    var offset = row * rowBytes;
                    var target = (byte*)destination + (long)(y + row) * bitmap.RowBytes;
                    if (!source.HasAlpha)
                    {
                        Marshal.Copy(values, offset, (IntPtr)target, rowBytes);
                        continue;
                    }

                    for (var x = 0; x < rowBytes; x += 4)
                    {
                        var alpha = values[offset + x + 3];
                        target[x] = (byte)((values[offset + x] * alpha + 255 * (255 - alpha) + 127) / 255);
                        target[x + 1] = (byte)((values[offset + x + 1] * alpha + 255 * (255 - alpha) + 127) / 255);
                        target[x + 2] = (byte)((values[offset + x + 2] * alpha + 255 * (255 - alpha) + 127) / 255);
                        target[x + 3] = 255;
                    }
                }
                y += rows;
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