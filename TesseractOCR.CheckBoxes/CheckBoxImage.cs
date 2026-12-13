//
// CheckBoxImage.cs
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
using System.Collections.Generic;
using TesseractOCR.Pix;

namespace TesseractOCR.CheckBoxes;

/// <summary>Converts and masks images used by checkbox recognition.</summary>
internal static class CheckBoxImage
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

    #region Mask
    /// <summary>
    ///     Creates a grayscale copy with the detected rectangles painted white.
    /// </summary>
    internal static unsafe Image Mask(Image image, IEnumerable<CheckBoxResult> checkBoxes)
    {
        var pixels = ReadGrayscale(image);

        foreach (var checkBox in checkBoxes)
        {
            if (checkBox == null)
                throw new ArgumentException("A checkbox collection cannot contain null entries.", nameof(checkBoxes));

            var box = checkBox.BoundingBox;
            var x1 = Math.Max(0, box.X1);
            var y1 = Math.Max(0, box.Y1);
            var x2 = (int)Math.Min(image.Width, Math.Max(box.X1, (long)box.X1 + box.Width));
            var y2 = (int)Math.Min(image.Height, Math.Max(box.Y1, (long)box.Y1 + box.Height));
            
            for (var y = y1; y < y2; y++)
            for (var x = x1; x < x2; x++)
                pixels[y * image.Width + x] = 255;
        }
        
        var copy = Image.Create(image.Width, image.Height, 8);
        
        try
        {
            copy.XRes = image.XRes;
            copy.YRes = image.YRes;
            copy.ImageName = image.ImageName;
            
            var data = copy.GetData();
            var words = (uint*)data.PixData;

            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                Data.SetDataByte(words, y * data.WordsPerLine * sizeof(uint) + x, pixels[y * image.Width + x]);
            
            var result = copy;
            copy = null;
            
            return result;
        }
        finally
        {
            copy?.Dispose();
        }
    }
    #endregion
}