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
//

using System;
using ImageMagick;
using TesseractOCR.ImageConversion;
using TesseractOCR.Pix;

namespace TesseractOCR.ImageMagick;

/// <summary>
///     Converts between Magick.NET Q8 images and Leptonica images without image encoding.
/// </summary>
public static class MagickImageExtensions
{
    #region ToPix
    /// <summary>
    ///     Copies an image directly to a caller-owned Pix without encoding it.
    /// </summary>
    /// <remarks>
    ///     Grayscale images use 8 bits per pixel; other images use 32 bits per pixel.
    ///     Transparency is composited over white. The source is not modified or disposed.
    ///     Known resolution metadata is converted to DPI and rounded to whole numbers.
    /// </remarks>
    public static unsafe Image ToPix(this IMagickImage<byte> image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        var width = checked((int)image.Width);
        var height = checked((int)image.Height);

        using var converted = image.ColorSpace is ColorSpace.sRGB or ColorSpace.Gray ? null : image.Clone();
        if (converted != null)
            converted.ColorSpace = ColorSpace.sRGB;

        var source = converted ?? image;
        var grayscale = source.ColorSpace == ColorSpace.Gray;
        var hasAlpha = source.HasAlpha;
        using var pixels = source.GetPixels();
        var pix = Image.Create(width, height, grayscale ? 8 : 32);
        try
        {
            var density = image.Density;
            if (density.Units != DensityUnit.Undefined)
            {
                var dpi = density.ChangeUnits(DensityUnit.PixelsPerInch);
                pix.XRes = checked((int)Math.Round(dpi.X));
                pix.YRes = checked((int)Math.Round(dpi.Y));
            }

            var data = pix.GetData();
            for (var y = 0; y < height;)
            {
                var rows = Math.Min(64, height - y);
                var mapping = grayscale ? (hasAlpha ? "IA" : "I") : "RGBA";
                var values = pixels.ToByteArray(0, y, (uint)width, (uint)rows, mapping)
                    ?? throw new InvalidOperationException("Failed to export ImageMagick pixels.");
                var offset = 0;
                for (var row = 0; row < rows; row++)
                {
                    var destination = (uint*)data.PixData + (long)(y + row) * data.WordsPerLine;
                    for (var x = 0; x < width; x++)
                    {
                        if (grayscale)
                        {
                            var gray = values[offset++];
                            if (hasAlpha)
                            {
                                var opacity = values[offset++];
                                gray = (byte)((gray * opacity + 255 * (255 - opacity) + 127) / 255);
                            }
                            Data.SetDataByte(destination, x, gray);
                            continue;
                        }

                        var alpha = values[offset + 3];
                        var red = (values[offset] * alpha + 255 * (255 - alpha) + 127) / 255;
                        var green = (values[offset + 1] * alpha + 255 * (255 - alpha) + 127) / 255;
                        var blue = (values[offset + 2] * alpha + 255 * (255 - alpha) + 127) / 255;
                        destination[x] = Data.EncodeAsRGBA((byte)red, (byte)green, (byte)blue, 0);
                        offset += 4;
                    }
                }
                y += rows;
            }
            return pix;
        }
        catch
        {
            pix.Dispose();
            throw;
        }
        finally
        {
            GC.KeepAlive(pix);
            GC.KeepAlive(image);
        }
    }
    #endregion

    #region ToMagickImage
    /// <summary>
    ///     Copies any supported Pix depth or colormap to a caller-owned opaque sRGB Magick.NET Q8 image.
    /// </summary>
    /// <remarks>
    ///     Binary zero is white; other grayscale depths are scaled to 8 bits (16-bit uses the high byte).
    ///     The low byte of 32-bit Pix pixels is ignored. Positive X/Y DPI is copied where both are known.
    ///     The source is not modified or disposed; no file metadata other than DPI is copied.
    /// </remarks>
    public static MagickImage ToMagickImage(this Image image)
    {
        var reader = new PixPixelReader(image);
        var result = new MagickImage(MagickColors.Black, (uint)image.Width, (uint)image.Height);
        try
        {
            result.ColorSpace = ColorSpace.sRGB;
            result.ColorType = ColorType.TrueColor;
            result.Alpha(AlphaAction.Off);
            if (image.XRes > 0 && image.YRes > 0)
                result.Density = new Density(image.XRes, image.YRes, DensityUnit.PixelsPerInch);
            else
                result.Density = new Density(0, 0, DensityUnit.Undefined);

            using var pixels = result.GetPixels();
            for (var y = 0; y < image.Height;)
            {
                var rows = Math.Min(64, image.Height - y);
                var values = new byte[checked(image.Width * rows * 3)];
                var offset = 0;
                for (var row = 0; row < rows; row++)
                for (var x = 0; x < image.Width; x++)
                {
                    var rgb = reader.Read(x, y + row);
                    values[offset++] = (byte)(rgb >> 24);
                    values[offset++] = (byte)(rgb >> 16);
                    values[offset++] = (byte)(rgb >> 8);
                }
                pixels.SetArea(0, y, (uint)image.Width, (uint)rows, values);
                y += rows;
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
        finally
        {
            GC.KeepAlive(image);
        }
    }
    #endregion
}
