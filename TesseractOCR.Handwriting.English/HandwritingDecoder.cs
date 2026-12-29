//
// HandwritingDecoder.cs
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
using System.Text;

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Turns PaddleOCR model output into regions and text.
/// </summary>
internal static class HandwritingDecoder
{
    #region Fields
    /// <summary>
    ///     The probability above which a detection pixel belongs to text.
    /// </summary>
    private const float PixelThreshold = 0.3f;

    /// <summary>
    ///     The smallest component side, in detection pixels, that is considered text.
    /// </summary>
    private const int MinimumSide = 3;
    #endregion

    #region FindRegions
    /// <summary>
    ///     Finds axis-aligned text regions in a detection probability map (DB post processing).
    /// </summary>
    /// <returns>Rectangles in probability map coordinates.</returns>
    internal static List<Rect> FindRegions(float[] map, int width, int height, float boxThreshold, float unclipRatio)
    {
        var regions = new List<Rect>();
        var visited = new bool[map.Length];
        var pending = new Stack<int>();

        for (var start = 0; start < map.Length; start++)
        {
            if (visited[start] || !(map[start] > PixelThreshold))
                continue;

            int minX = width, minY = height, maxX = 0, maxY = 0, count = 0;
            var sum = 0d;
            visited[start] = true;
            pending.Push(start);

            while (pending.Count > 0)
            {
                var index = pending.Pop();
                var x = index % width;
                var y = index / width;
                sum += map[index];
                count++;
                minX = Math.Min(minX, x);
                minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x);
                maxY = Math.Max(maxY, y);

                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(height - 1, y + 1); ny++)
                for (var nx = Math.Max(0, x - 1); nx <= Math.Min(width - 1, x + 1); nx++)
                {
                    var next = ny * width + nx;

                    if (visited[next] || !(map[next] > PixelThreshold))
                        continue;

                    visited[next] = true;
                    pending.Push(next);
                }
            }

            var boxWidth = maxX - minX + 1;
            var boxHeight = maxY - minY + 1;

            if (boxWidth < MinimumSide || boxHeight < MinimumSide || sum / count < boxThreshold)
                continue;

            var distance = (int)Math.Round(boxWidth * (double)boxHeight * unclipRatio / (2d * (boxWidth + boxHeight)));

            regions.Add(Rect.FromCoords(Math.Max(0, minX - distance), Math.Max(0, minY - distance),
                Math.Min(width, maxX + 1 + distance), Math.Min(height, maxY + 1 + distance)));
        }

        return regions;
    }
    #endregion

    #region DecodeText
    /// <summary>
    ///     Greedy CTC decoding; class 0 is the blank and class N is the N-th dictionary entry.
    /// </summary>
    internal static string DecodeText(float[] probabilities, int steps, IReadOnlyList<string> characters, out float confidence)
    {
        var classes = characters.Count + 1;
        var text = new StringBuilder();
        var sum = 0f;
        var count = 0;
        var previous = 0;

        for (var step = 0; step < steps; step++)
        {
            var best = 0;
            var score = probabilities[step * classes];

            for (var index = 1; index < classes; index++)
            {
                if (probabilities[step * classes + index] <= score)
                    continue;

                best = index;
                score = probabilities[step * classes + index];
            }

            if (best != 0 && best != previous)
            {
                text.Append(characters[best - 1]);
                sum += score;
                count++;
            }

            previous = best;
        }

        confidence = count == 0 ? 0 : Math.Min(1, sum / count);
        return text.ToString().Trim();
    }
    #endregion
}