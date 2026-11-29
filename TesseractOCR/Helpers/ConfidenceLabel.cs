//
// ConfidenceLabel.cs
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
using System.Globalization;
using TesseractOCR.Pix;

namespace TesseractOCR.Helpers;

/// <summary>
///     Provides functionality for drawing confidence percentage labels on images.
/// </summary>
internal static class ConfidenceLabel
{
    #region Fields
    /// <summary>
    ///     Line segments for each digit and the percent sign, in a 10 by 14 coordinate space.
    /// </summary>
    private static readonly float[][] Glyphs =
    {
        new float[] { 5,1, 2,2, 2,2, 1,5, 1,5, 1,9, 1,9, 2,12, 2,12, 5,13, 5,13, 8,12, 8,12, 9,9, 9,9, 9,5, 9,5, 8,2, 8,2, 5,1 },
        new float[] { 2,4, 5,1, 5,1, 5,13, 2,13, 8,13 },
        new float[] { 1,4, 2,2, 2,2, 5,1, 5,1, 8,2, 8,2, 9,4, 9,4, 8,6, 8,6, 1,13, 1,13, 9,13 },
        new float[] { 1,2, 4,1, 4,1, 8,2, 8,2, 9,4, 9,4, 8,6, 8,6, 5,7, 5,7, 8,8, 8,8, 9,10, 9,10, 8,12, 8,12, 4,13, 4,13, 1,12 },
        new float[] { 7,1, 1,9, 1,9, 9,9, 7,1, 7,13 },
        new float[] { 9,1, 2,1, 2,1, 1,7, 1,7, 5,6, 5,6, 8,7, 8,7, 9,9, 9,9, 8,12, 8,12, 5,13, 5,13, 1,12 },
        new float[] { 8,2, 5,1, 5,1, 2,3, 2,3, 1,7, 1,7, 2,11, 2,11, 4,13, 4,13, 7,13, 7,13, 9,11, 9,11, 9,9, 9,9, 7,7, 7,7, 4,7, 4,7, 1,8 },
        new float[] { 1,1, 9,1, 9,1, 4,13 },
        new float[] { 5,7, 2,6, 2,6, 1,4, 1,4, 2,2, 2,2, 5,1, 5,1, 8,2, 8,2, 9,4, 9,4, 8,6, 8,6, 5,7, 5,7, 2,8, 2,8, 1,10, 1,10, 2,12, 2,12, 5,13, 5,13, 8,12, 8,12, 9,10, 9,10, 8,8, 8,8, 5,7 },
        new float[] { 9,6, 6,7, 6,7, 3,7, 3,7, 1,5, 1,5, 1,3, 1,3, 3,1, 3,1, 6,1, 6,1, 8,3, 8,3, 9,7, 9,7, 8,11, 8,11, 5,13, 5,13, 2,12 },
        new float[] { 1,13, 9,1, 2,1, 4,1, 4,1, 4,4, 4,4, 2,4, 2,4, 2,1, 6,10, 8,10, 8,10, 8,13, 8,13, 6,13, 6,13, 6,10 }
    };
    #endregion

    #region Draw
    /// <summary>Draws a scaled, anti-aliased confidence label in the bounding box color.</summary>
    /// <param name="image">The image on which to draw.</param>
    /// <param name="data">The pixel data for the image.</param>
    /// <param name="left">The left edge of the bounding box.</param>
    /// <param name="top">The top edge of the bounding box.</param>
    /// <param name="bottom">The bottom edge of the bounding box.</param>
    /// <param name="confidence">The confidence percentage to draw.</param>
    /// <param name="color">The RGBA outline color.</param>
    /// <param name="height">The label height in pixels.</param>
    internal static unsafe void Draw(Image image, Data data, int left, int top, int bottom, float confidence, uint color, int height)
    {
        var percentage = (int)System.Math.Round(System.Math.Max(0, System.Math.Min(100, confidence)), MidpointRounding.AwayFromZero);
        var text = percentage.ToString(CultureInfo.InvariantCulture) + "%";
        var scale = (height - 2) / 14.0;
        var advance = 12 * scale;
        var width = (int)System.Math.Ceiling(text.Length * advance + 2);
        var x = System.Math.Max(0, System.Math.Min(left, image.Width - width));
        var y = top >= height ? top - height : bottom + height <= image.Height ? bottom : System.Math.Max(0, image.Height - height);
        var pixels = (uint*)data.PixData;
        if (pixels == null)
            throw new InvalidOperationException("Image pixel data is unavailable.");

        for (var row = 0; row < height && y + row < image.Height; row++)
        for (var column = 0; column < width && x + column < image.Width; column++)
        {
            var coverage = 0;
            for (var sy = 0; sy < 4; sy++)
            for (var sx = 0; sx < 4; sx++)
            {
                var localX = (column + (sx + 0.5) / 4 - 1) / scale;
                var localY = (row + (sy + 0.5) / 4 - 1) / scale;
                var index = (int)System.Math.Floor(localX / 12);
                if (index < 0 || index >= text.Length) continue;
                var glyph = Glyphs[text[index] == '%' ? 10 : text[index] - '0'];
                if (OnStroke(glyph, localX - index * 12, localY)) coverage++;
            }

            var red = (255 * (16 - coverage) + (int)(color >> 24) * coverage) / 16;
            var green = (255 * (16 - coverage) + (int)((color >> 16) & 255) * coverage) / 16;
            var blue = (255 * (16 - coverage) + (int)((color >> 8) & 255) * coverage) / 16;
            pixels[(y + row) * data.WordsPerLine + x + column] = (uint)(red << 24 | green << 16 | blue << 8 | 255);
        }
    }
    #endregion

    #region OnStroke
    /// <summary>Tests whether a point lies within a glyph's vector strokes.</summary>
    private static bool OnStroke(float[] segments, double x, double y)
    {
        for (var i = 0; i < segments.Length; i += 4)
        {
            var dx = segments[i + 2] - segments[i];
            var dy = segments[i + 3] - segments[i + 1];
            var fraction = ((x - segments[i]) * dx + (y - segments[i + 1]) * dy) / (dx * dx + dy * dy);
            fraction = System.Math.Max(0, System.Math.Min(1, fraction));
            var distanceX = x - (segments[i] + fraction * dx);
            var distanceY = y - (segments[i + 1] + fraction * dy);
            if (distanceX * distanceX + distanceY * distanceY <= 0.81) return true;
        }
        return false;
    }
    #endregion
}