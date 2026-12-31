//
// BitmapLuminanceSource.cs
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
using SkiaSharp;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Provides an 8-bit grayscale luminance buffer for ZXingCpp barcode decoding.
/// </summary>
internal sealed class BitmapLuminanceSource
{
    #region Properties
    /// <summary>Gets the image width.</summary>
    public int Width { get; }

    /// <summary>Gets the image height.</summary>
    public int Height { get; }

    /// <summary>Gets the row-major grayscale pixel buffer.</summary>
    public byte[] Matrix { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Initializes a new instance of the <see cref="BitmapLuminanceSource"/> class from a bitmap.
    /// </summary>
    /// <param name="image">The bitmap containing the pixel values.</param>
    public BitmapLuminanceSource(SKBitmap image)
    {
        Validate(image);
        Width = image.Width;
        Height = image.Height;
        Matrix = ReadLuminances(image);
    }
    #endregion

    #region Validate
    /// <summary>
    ///     Ensures the bitmap is usable and contains readable pixels.
    /// </summary>
    internal static void Validate(SKBitmap image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        if (image.Handle == IntPtr.Zero)
            throw new ObjectDisposedException(nameof(image));

        if (image.Width <= 0 || image.Height <= 0 || image.GetPixels() == IntPtr.Zero)
            throw new ArgumentException("The bitmap must contain readable pixels.", nameof(image));
    }
    #endregion

    #region ReadLuminances
    /// <summary>
    ///     Reads one grayscale byte per pixel, compositing alpha against white.
    /// </summary>
    private static byte[] ReadLuminances(SKBitmap image)
    {
        var width = image.Width;
        var height = image.Height;
        var luminances = new byte[checked(width * height)];

        if (image.ColorType == SKColorType.Gray8)
        {
            for (var y = 0; y < height; y++)
                Marshal.Copy(IntPtr.Add(image.GetPixels(), checked(y * image.RowBytes)), luminances, y * width, width);

            GC.KeepAlive(image);
            return luminances;
        }

        using var colorSpace = SKColorSpace.CreateSrgb();
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul, colorSpace);
        using var normalized = new SKBitmap(info);

        if (normalized.GetPixels() == IntPtr.Zero)
            throw new InvalidOperationException("SkiaSharp could not allocate the conversion bitmap.");

        using var source = image.PeekPixels();

        if (source == null || !source.ReadPixels(info, normalized.GetPixels(), normalized.RowBytes))
            throw new NotSupportedException($"SkiaSharp could not convert the {image.ColorType} bitmap to sRGB pixels.");

        var row = new byte[checked(width * 4)];

        for (var y = 0; y < height; y++)
        {
            Marshal.Copy(IntPtr.Add(normalized.GetPixels(), checked(y * normalized.RowBytes)), row, 0, row.Length);

            for (var x = 0; x < width; x++)
            {
                var alpha = row[x * 4 + 3];
                var red = (row[x * 4] * alpha + 255 * (255 - alpha) + 127) / 255;
                var green = (row[x * 4 + 1] * alpha + 255 * (255 - alpha) + 127) / 255;
                var blue = (row[x * 4 + 2] * alpha + 255 * (255 - alpha) + 127) / 255;
                // Same luminance weights as Leptonica (0.3, 0.5, 0.2)
                luminances[y * width + x] = (byte)((3 * red + 5 * green + 2 * blue + 5) / 10);
            }
        }

        GC.KeepAlive(image);
        return luminances;
    }
    #endregion
}