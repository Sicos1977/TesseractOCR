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
    ///     Gets the 3-by-5 pixel patterns used to render numeric characters.
    /// </summary>
    private static readonly string[] Glyphs =
    {
        "111101101101111", "010110010010111", "111001111100111", "111001111001111",
        "101101111001001", "111100111001111", "111100111101111", "111001001001001",
        "111101111101111", "111101111001111", "101001010100101"
    };
    #endregion

    #region Draw
    /// <summary>
    ///     Draws a confidence percentage label onto an image.
    /// </summary>
    /// <param name="image">The image on which to draw the confidence label.</param>
    /// <param name="data">The pixel data for the image.</param>
    /// <param name="left">The horizontal position used to place the label.</param>
    /// <param name="top">The upper boundary of the text region.</param>
    /// <param name="bottom">The lower boundary of the text region.</param>
    /// <param name="confidence">The confidence percentage to draw.</param>
    internal static unsafe void Draw(Image image, Data data, int left, int top, int bottom, float confidence)
    {
        var percentage = (int)System.Math.Round(System.Math.Max(0, System.Math.Min(100, confidence)), MidpointRounding.AwayFromZero);
        var text = percentage.ToString(CultureInfo.InvariantCulture) + "%";
        const int height = 12;
        var width = text.Length * 8 + 1;
        var x = System.Math.Max(0, System.Math.Min(left, image.Width - width));
        var y = top >= height ? top - height : bottom + height <= image.Height ? bottom : System.Math.Max(0, image.Height - height);
        var pixels = (uint*)data.PixData;

        for (var row = 0; row < height && y + row < image.Height; row++)
        for (var column = 0; column < width && x + column < image.Width; column++)
            if (pixels != null)
                pixels[(y + row) * data.WordsPerLine + x + column] = 0xffffffffu;

        for (var i = 0; i < text.Length; i++)
        {
            var glyph = Glyphs[text[i] == '%' ? 10 : text[i] - '0'];
            for (var row = 0; row < 5; row++)
            for (var column = 0; column < 3; column++)
            {
                if (glyph[row * 3 + column] != '1') continue;
                for (var dy = 0; dy < 2; dy++)
                for (var dx = 0; dx < 2; dx++)
                {
                    var px = x + 1 + i * 8 + column * 2 + dx;
                    var py = y + 1 + row * 2 + dy;
                    if (px >= image.Width || py >= image.Height) continue;
                    if (pixels != null)
                        pixels[py * data.WordsPerLine + px] = 0x000000ffu;
                }
            }
        }
    }
    #endregion
}