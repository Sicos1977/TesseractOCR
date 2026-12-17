//
// BitmapExtensions.cs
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
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TesseractOCR.Pix;
using DrawingColor = System.Drawing.Color;
using PixImage = TesseractOCR.Pix.Image;

namespace TesseractOCR.Drawing;

/// <summary>
///     Provides Windows-only conversions between System.Drawing bitmaps and Leptonica images.
/// </summary>
public static class BitmapExtensions
{
    #region ToPix
    /// <summary>
    ///     Copies a bitmap to a new, caller-owned 32-bit RGB Pix image without image encoding.
    /// </summary>
    /// <remarks>
    ///     Supports 1-, 4- and 8-bit indexed, 24-bit RGB, and 32-bit RGB, ARGB and premultiplied ARGB
    ///     bitmaps. Palette colors are expanded, and transparency is composited over white for OCR.
    ///     Resolution is rounded to whole DPI. The source is not modified or disposed.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The bitmap is null.</exception>
    /// <exception cref="NotSupportedException">The bitmap pixel format is unsupported.</exception>
    /// <exception cref="PlatformNotSupportedException">The operating system is not Windows.</exception>
    public static unsafe PixImage ToPix(this Bitmap bitmap)
    {
        if (bitmap == null)
            throw new ArgumentNullException(nameof(bitmap));
        
        EnsureWindows();

        var format = bitmap.PixelFormat;
        if (format is not (PixelFormat.Format1bppIndexed or PixelFormat.Format4bppIndexed or
            PixelFormat.Format8bppIndexed or PixelFormat.Format24bppRgb or PixelFormat.Format32bppRgb or
            PixelFormat.Format32bppArgb or PixelFormat.Format32bppPArgb))
            throw new NotSupportedException($"Bitmap pixel format '{format}' is not supported.");

        var width = bitmap.Width;
        var height = bitmap.Height;
        var palette = bitmap.Palette.Entries;
        var image = PixImage.Create(width, height, 32);
        try
        {
            image.XRes = checked((int)Math.Round(bitmap.HorizontalResolution));
            image.YRes = checked((int)Math.Round(bitmap.VerticalResolution));
            var destination = image.GetData();
            var source = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, format);
            try
            {
                for (var y = 0; y < height; y++)
                {
                    var sourceRow = (byte*)source.Scan0 + (long)y * source.Stride;
                    var destinationRow = (uint*)destination.PixData + (long)y * destination.WordsPerLine;
                    for (var x = 0; x < width; x++)
                        destinationRow[x] = ReadBitmapPixel(sourceRow, x, format, palette);
                }
            }
            finally
            {
                bitmap.UnlockBits(source);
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

    #region ToBitmap
    /// <summary>
    ///     Copies a Pix image to a new, caller-owned 32-bit RGB bitmap without image encoding.
    /// </summary>
    /// <remarks>
    ///     Supports 1-, 2-, 4-, 8-, 16- and 32-bit Pix images, including colormaps.
    ///     Binary Pix uses zero for white and one for black. Sixteen-bit grayscale uses its high byte.
    ///     The unused low byte of 32-bit RGB Pix pixels is ignored; the bitmap is opaque.
    ///     Positive X/Y resolution is copied; otherwise the bitmap retains its default resolution.
    ///     The source is not modified or disposed.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    /// <exception cref="ObjectDisposedException">The image has been disposed.</exception>
    /// <exception cref="PlatformNotSupportedException">The operating system is not Windows.</exception>
    public static unsafe Bitmap ToBitmap(this PixImage image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        EnsureWindows();

        if (image.IsDisposed)
            throw new ObjectDisposedException(nameof(image));

        var bitmap = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppRgb);
        try
        {
            var xRes = image.XRes;
            var yRes = image.YRes;
            if (xRes > 0 && yRes > 0)
                bitmap.SetResolution(xRes, yRes);

            var source = image.GetData();
            var colormap = image.Colormap;
            var palette = colormap == null ? null : new uint[colormap.Count];
            if (colormap != null && palette != null)
            {
                for (var index = 0; index < palette.Length; index++)
                {
                    var color = colormap[index];
                    palette[index] = Data.EncodeAsRGBA(color.Red, color.Green, color.Blue, 0);
                }
            }

            var destination = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            try
            {
                for (var y = 0; y < image.Height; y++)
                {
                    var sourceRow = (uint*)source.PixData + (long)y * source.WordsPerLine;
                    var destinationRow = (byte*)destination.Scan0 + (long)y * destination.Stride;
                    for (var x = 0; x < image.Width; x++)
                    {
                        var rgb = ReadPixPixel(sourceRow, x, image.Depth, palette);
                        destinationRow[x * 4] = (byte)(rgb >> 8);
                        destinationRow[x * 4 + 1] = (byte)(rgb >> 16);
                        destinationRow[x * 4 + 2] = (byte)(rgb >> 24);
                        destinationRow[x * 4 + 3] = 255;
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(destination);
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

    #region ReadBitmapPixel
    /// <summary>
    ///     Reads a bitmap pixel and composites any transparency over white.
    /// </summary>
    private static unsafe uint ReadBitmapPixel(byte* row, int x, PixelFormat format, DrawingColor[] palette)
    {
        var color = format switch
        {
            PixelFormat.Format1bppIndexed => palette[(row[x >> 3] >> (7 - (x & 7))) & 1],
            PixelFormat.Format4bppIndexed => palette[(row[x >> 1] >> (4 * (1 - (x & 1)))) & 15],
            PixelFormat.Format8bppIndexed => palette[row[x]],
            PixelFormat.Format24bppRgb => DrawingColor.FromArgb(row[x * 3 + 2], row[x * 3 + 1], row[x * 3]),
            PixelFormat.Format32bppRgb => DrawingColor.FromArgb(row[x * 4 + 2], row[x * 4 + 1], row[x * 4]),
            _ => DrawingColor.FromArgb(row[x * 4 + 3], row[x * 4 + 2], row[x * 4 + 1], row[x * 4])
        };
        var premultiplied = format == PixelFormat.Format32bppPArgb;
        return Data.EncodeAsRGBA(CompositeChannel(color.R, color.A, premultiplied),
            CompositeChannel(color.G, color.A, premultiplied), CompositeChannel(color.B, color.A, premultiplied), 0);
    }
    #endregion

    #region CompositeChannel
    /// <summary>
    ///     Composites a straight or premultiplied color channel over white.
    /// </summary>
    private static byte CompositeChannel(byte channel, byte alpha, bool premultiplied)
    {
        return (byte)(premultiplied
            ? Math.Min(255, channel + 255 - alpha)
            : (channel * alpha + 255 * (255 - alpha) + 127) / 255);
    }
    #endregion

    #region ReadPixPixel
    /// <summary>
    ///     Expands a Pix pixel to RGB, respecting palette and grayscale conventions.
    /// </summary>
    private static unsafe uint ReadPixPixel(uint* row, int x, int depth, uint[]? palette)
    {
        var value = depth switch
        {
            1 => Data.GetDataBit(row, x),
            2 => Data.GetDataDIBit(row, x),
            4 => Data.GetDataQBit(row, x),
            8 => Data.GetDataByte(row, x),
            16 => Data.GetDataTwoByte(row, x),
            32 => row[x],
            _ => throw new NotSupportedException($"The {depth}-bit Pix format is not supported.")
        };

        if (palette != null)
            return palette[value];

        if (depth == 32)
            return value;

        var gray = (byte)(depth switch
        {
            1 => value == 0 ? 255u : 0u,
            16 => value >> 8,
            _ => value * 255 / ((1u << depth) - 1)
        });

        return Data.EncodeAsRGBA(gray, gray, gray, 0);
    }
    #endregion

    #region EnsureWindows
    /// <summary>
    ///     Rejects platforms on which System.Drawing.Bitmap is not supported.
    /// </summary>
    private static void EnsureWindows()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return;

        throw new PlatformNotSupportedException("TesseractOCR.Drawing is supported only on Windows.");
    }
    #endregion
}