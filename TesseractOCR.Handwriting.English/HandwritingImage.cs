//
// HandwritingImage.cs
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
using TesseractOCR.Pix;

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Converts and samples images used by handwriting recognition.
/// </summary>
internal static class HandwritingImage
{
    #region ReadGrayscale
    /// <summary>
    ///     Reads one grayscale byte per pixel, compositing alpha against white.
    /// </summary>
    internal static unsafe byte[] ReadGrayscale(Image image)
    {
        Image? converted = null;
        var source = image;

        try
        {
            if (source.Depth == 32)
            {
                converted = source.RemoveAlpha();
                source = converted;
            }

            if (source.Depth != 8 || source.Colormap != null)
            {
                var gray = source.ConvertToGray();
                converted?.Dispose();
                converted = gray;
                source = gray;
            }

            var pixels = new byte[checked(source.Width * source.Height)];
            var data = source.GetData();
            var words = (uint*)data.PixData;

            for (var y = 0; y < source.Height; y++)
            for (var x = 0; x < source.Width; x++)
                pixels[y * source.Width + x] = (byte)Data.GetDataByte(words, y * data.WordsPerLine * sizeof(uint) + x);

            return pixels;
        }
        finally
        {
            converted?.Dispose();
        }
    }
    #endregion

    #region Resize
    /// <summary>
    ///     Bilinearly resizes a region of a grayscale image to values from 0 to 255.
    /// </summary>
    internal static float[] Resize(byte[] pixels, int imageWidth, Rect region, int targetWidth, int targetHeight)
    {
        var result = new float[checked(targetWidth * targetHeight)];

        for (var y = 0; y < targetHeight; y++)
        {
            var sourceY = Math.Max(0, Math.Min(region.Height - 1, (y + 0.5f) * region.Height / targetHeight - 0.5f));
            var y0 = (int)sourceY;
            var y1 = Math.Min(y0 + 1, region.Height - 1);
            var fy = sourceY - y0;
            var row0 = (region.Y1 + y0) * imageWidth + region.X1;
            var row1 = (region.Y1 + y1) * imageWidth + region.X1;

            for (var x = 0; x < targetWidth; x++)
            {
                var sourceX = Math.Max(0, Math.Min(region.Width - 1, (x + 0.5f) * region.Width / targetWidth - 0.5f));
                var x0 = (int)sourceX;
                var x1 = Math.Min(x0 + 1, region.Width - 1);
                var fx = sourceX - x0;
                var top = pixels[row0 + x0] * (1 - fx) + pixels[row0 + x1] * fx;
                var bottom = pixels[row1 + x0] * (1 - fx) + pixels[row1 + x1] * fx;
                result[y * targetWidth + x] = top * (1 - fy) + bottom * fy;
            }
        }

        return result;
    }
    #endregion
}