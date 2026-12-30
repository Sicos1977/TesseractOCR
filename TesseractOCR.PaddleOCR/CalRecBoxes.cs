//
// CalRecBoxes.cs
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
// Adapted from RapidOcrNet by BobLd and RapidOCR contributors; namespace and
// model path changes. See NOTICE.txt for upstream attribution.
//
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Builds word and character boxes from recognized text-line geometry.
/// </summary>
internal static class CalRecBoxes
{
    #region Build
    /// <summary>
    ///     Build per-word (or per-char) polygons for a single recognized text line and map them
    ///     back to the original padded source-image coordinates.
    /// </summary>
    /// <param name="line">Recognizer output for this crop, with CharCols populated.</param>
    /// <param name="crop">
    ///     Geometry bookkeeping from
    ///     <see cref="OcrUtils.GetRotateCropImage(SKBitmap, IReadOnlyList{SKPointI}, out CropContext)" />.
    /// </param>
    /// <param name="cls180">Whether the angle classifier applied a 180° flip after the crop step.</param>
    /// <param name="returnSingleCharBox">If true, emit per-char polygons even for Latin/numeric lines.</param>
    public static WordBox[]? Build(TextLine line, in CropContext crop, bool cls180, bool returnSingleCharBox)
    {
        if (line.Chars is null || line.CharColumns is null || line.CharScores is null
            || line.Chars.Count == 0 || line.ColCount <= 0)
            return null;

        var lineText = string.Concat(line.Chars);
        if (lineText.Length == 0) return null;

        var info = BuildWordInfo(line);
        if (info.Words.Count == 0) return null;

        // Recognized image dimensions (the image the recognizer actually saw, i.e. possibly
        // 90°-rotated partImg, possibly 180°-flipped by classifier).
        var recImgWidth = crop.Rotated90 ? crop.PartImgHeight : crop.PartImgWidth;
        var recImgHeight = crop.Rotated90 ? crop.PartImgWidth : crop.PartImgHeight;

        var avgColWidth = recImgWidth / info.LineTextLength;

        var isAllEnNum = info.WordTypes.All(t => t == WordType.EnNum);
        var perWord = isAllEnNum && !returnSingleCharBox;

        // Compute avg char width (for char-cell horizontal extent).
        var charWidths = new List<float>();
        foreach (var wordCols in info.WordColumns)
        {
            if (wordCols.Count <= 1) continue;

            var total = (wordCols[^1] - wordCols[0]) * avgColWidth;
            charWidths.Add(total / (wordCols.Count - 1));
        }

        var avgCharWidth = charWidths.Count > 0
            ? charWidths.Average()
            : lineText.Length > 0 ? (float)recImgWidth / lineText.Length : avgColWidth;

        // Build cells in recognized-image coords.
        // Each cell is a rect [x0,0,x1,recImgHeight] expanded to 4 corners (TL, TR, BR, BL).
        var cellsWithText = new List<(string text, float score, SKPoint[] cell)>();
        var charIdx = 0;
        for (var wIdx = 0; wIdx < info.Words.Count; wIdx++)
        {
            var word = info.Words[wIdx];
            var wordCols = info.WordColumns[wIdx];

            if (perWord)
            {
                var perCharCells = BuildCellsForWord(wordCols, avgCharWidth, avgColWidth, recImgWidth, recImgHeight);
                if (perCharCells.Count == 0) continue;

                // Word-level bounding box of all per-char cells.
                float xMin = float.MaxValue, yMin = float.MaxValue;
                float xMax = float.MinValue, yMax = float.MinValue;
                foreach (var p in perCharCells.SelectMany(cell => cell))
                {
                    if (p.X < xMin) xMin = p.X;
                    if (p.Y < yMin) yMin = p.Y;
                    if (p.X > xMax) xMax = p.X;
                    if (p.Y > yMax) yMax = p.Y;
                }

                var wordCell = new SKPoint[]
                {
                    new(xMin, yMin), new(xMax, yMin), new(xMax, yMax), new(xMin, yMax)
                };

                var wordText = string.Concat(word);
                var wordScore = AverageRange(line.CharScores!, charIdx, word.Count);
                cellsWithText.Add((wordText, wordScore, wordCell));
            }
            else
            {
                var perCharCells = BuildCellsForWord(wordCols, avgCharWidth, avgColWidth, recImgWidth, recImgHeight);
                for (var c = 0; c < perCharCells.Count && c < word.Count; c++) cellsWithText.Add((word[c], line.CharScores![charIdx + c], perCharCells[c]));
            }

            charIdx += word.Count;
        }

        if (cellsWithText.Count == 0) return null;

        // Halve horizontal overlap between neighboring cells (after sorting left-to-right).
        cellsWithText.Sort((a, b) => a.cell[0].X.CompareTo(b.cell[0].X));
        AdjustBoxOverlap(cellsWithText);

        // Map each cell back to original padded-source coords.
        var result = new WordBox[cellsWithText.Count];
        for (var i = 0; i < cellsWithText.Count; i++)
        {
            var mapped = ReverseMap(cellsWithText[i].cell, in crop, cls180, recImgWidth, recImgHeight);
            mapped = OrderPoints(mapped);
            result[i] = new WordBox
            {
                Text = cellsWithText[i].text,
                Score = cellsWithText[i].score,
                BoxPoints = ToPointI(mapped)
            };
        }

        return result;
    }
    #endregion

    #region BuildCellsForWord
    /// <summary>
    ///     Builds character cells in recognized-image coordinates.
    /// </summary>
    private static List<SKPoint[]> BuildCellsForWord(List<int> wordCols, float avgCharWidth, float avgColWidth,
        int recImgWidth, int recImgHeight)
    {
        var cells = new List<SKPoint[]>(wordCols.Count);
        foreach (var colIdx in wordCols)
        {
            var centerX = (colIdx + 0.5f) * avgColWidth;
            var x0 = MathF.Max(centerX - avgCharWidth / 2f, 0f);
            var x1 = MathF.Min(centerX + avgCharWidth / 2f, recImgWidth);
            if (x1 <= x0) x1 = MathF.Min(x0 + 1, recImgWidth);

            cells.Add([new SKPoint(x0, 0), new SKPoint(x1, 0), new SKPoint(x1, recImgHeight), new SKPoint(x0, recImgHeight)]);
        }

        cells.Sort((a, b) => a[0].X.CompareTo(b[0].X));
        return cells;
    }
    #endregion

    #region AdjustBoxOverlap
    /// <summary>
    ///     Splits overlaps between neighboring cells.
    /// </summary>
    private static void AdjustBoxOverlap(List<(string text, float score, SKPoint[] cell)> cells)
    {
        for (var i = 0; i < cells.Count - 1; i++)
        {
            var cur = cells[i].cell;
            var nxt = cells[i + 1].cell;
            if (cur[1].X > nxt[0].X)
            {
                var distance = MathF.Abs(cur[1].X - nxt[0].X);
                var half = distance / 2f;
                cur[1].X -= half;
                cur[2].X -= half;
                nxt[0].X += distance - half;
                nxt[3].X += distance - half;
            }
        }
    }
    #endregion

    #region ReverseMap
    /// <summary>
    ///     Maps recognized-image coordinates back to the padded source image.
    /// </summary>
    private static SKPoint[] ReverseMap(SKPoint[] cell, in CropContext crop, bool cls180, int recImgWidth,
        int recImgHeight)
    {
        var mapped = new SKPoint[cell.Length];
        for (var i = 0; i < cell.Length; i++)
        {
            var rx = cell[i].X;
            var ry = cell[i].Y;

            // 1. Undo 180° classifier flip.
            if (cls180)
            {
                rx = recImgWidth - rx;
                ry = recImgHeight - ry;
            }

            // 2. Undo 90° CW pre-rotation applied by GetRotateCropImage.
            //    Forward: partImg pixel (sx, sy) → rotated pixel (H_partImg - sy, sx).
            //    Inverse: rotated (rx, ry) → partImg (ry, H_partImg - rx).
            //    NOTE: Python uses CCW (np.rot90) here, but the bundled PP-OCRv5
            //    latin ONNX in this repo expects CW.
            //    Where H_partImg == recImgWidth (since rotation swapped W↔H).
            float px, py;
            if (crop.Rotated90)
            {
                px = ry;
                py = recImgWidth - rx;
            }
            else
            {
                px = rx;
                py = ry;
            }

            // 3. Undo perspective rectification: partImg → imgCrop.
            float cx, cy;
            if (crop.HasPerspective)
            {
                if (crop.PerspectiveMatrix.TryInvert(out var inv))
                {
                    var q = inv.MapPoint(new SKPoint(px, py));
                    cx = q.X;
                    cy = q.Y;
                }
                else
                {
                    cx = px;
                    cy = py;
                }
            }
            else
            {
                cx = px;
                cy = py;
            }

            // 4. Add (left, top) to return to original padded-source coords.
            mapped[i] = new SKPoint(cx + crop.Left, cy + crop.Top);
        }

        return mapped;
    }
    #endregion

    #region ToPointI
    /// <summary>
    ///     Rounds floating-point coordinates to integer points.
    /// </summary>
    private static SKPointI[] ToPointI(SKPoint[] points)
    {
        var result = new SKPointI[points.Length];
        for (var i = 0; i < points.Length; i++) result[i] = new SKPointI((int)MathF.Round(points[i].X), (int)MathF.Round(points[i].Y));

        return result;
    }
    #endregion

    #region OrderPoints
    /// <summary>
    ///     Sort the four corners of a (possibly rotated) quad in TL, TR, BR, BL order.
    ///     Matches Python's CalRecBoxes.order_points behavior for typical (non-degenerate) cases.
    /// </summary>
    private static SKPoint[] OrderPoints(SKPoint[] pts)
    {
        if (pts.Length != 4) return pts;

        // Standard order-points heuristic: TL/BR by sum, TR/BL by diff.
        int tl = 0, tr = 0, br = 0, bl = 0;
        float minSum = float.MaxValue, maxSum = float.MinValue;
        float minDiff = float.MaxValue, maxDiff = float.MinValue;

        for (var i = 0; i < 4; i++)
        {
            var s = pts[i].X + pts[i].Y;
            var d = pts[i].Y - pts[i].X;
            if (s < minSum)
            {
                minSum = s;
                tl = i;
            }

            if (s > maxSum)
            {
                maxSum = s;
                br = i;
            }

            if (d < minDiff)
            {
                minDiff = d;
                tr = i;
            }

            if (d > maxDiff)
            {
                maxDiff = d;
                bl = i;
            }
        }

        return [pts[tl], pts[tr], pts[br], pts[bl]];
    }
    #endregion

    #region AverageRange
    /// <summary>
    ///     Computes the average of a range of confidence values.
    /// </summary>
    private static float AverageRange(IReadOnlyList<float> values, int offset, int count)
    {
        if (count <= 0) return 0f;

        float sum = 0;
        for (var i = 0; i < count; i++) sum += values[offset + i];

        return sum / count;
    }
    #endregion

    #region BuildWordInfo
    /// <summary>
    ///     Groups recognized characters and columns into words.
    /// </summary>
    private static WordInfo BuildWordInfo(TextLine line)
    {
        var info = new WordInfo
        {
            // Prefer the batched-aware effective length set by TextRecognizer;
            // fall back to the raw column count for older call paths.
            LineTextLength = line.LineTxtLen > 0 ? line.LineTxtLen : line.ColCount
        };

        var chars = line.Chars!;
        var cols = line.CharColumns!;
        var n = chars.Count;
        if (n == 0) return info;

        // Per Python: colWidth[i] = cols[i] - cols[i-1], with a special first value.
        var firstChar = chars[0];
        var firstColWidthCap = HasChineseChar(firstChar) ? 3 : 2;
        var firstColWidth = Math.Min(firstColWidthCap, cols[0]);

        var currentWord = new List<string>();
        var currentCols = new List<int>();
        WordType? state = null;

        for (var i = 0; i < n; i++)
        {
            var ch = chars[i];

            if (string.IsNullOrEmpty(ch) || (ch.Length == 1 && char.IsWhiteSpace(ch[0])))
            {
                if (currentWord.Count > 0)
                {
                    info.Words.Add(currentWord);
                    info.WordColumns.Add(currentCols);
                    info.WordTypes.Add(state ?? WordType.EnNum);
                    currentWord = [];
                    currentCols = [];
                }
                continue;
            }

            var cState = HasChineseChar(ch) ? WordType.Cn : WordType.EnNum;
            state ??= cState;

            var colWidth = i == 0 ? firstColWidth : cols[i] - cols[i - 1];
            if (state != cState || colWidth > 5)
            {
                if (currentWord.Count > 0)
                {
                    info.Words.Add(currentWord);
                    info.WordColumns.Add(currentCols);
                    info.WordTypes.Add(state.Value);
                    currentWord = [];
                    currentCols = [];
                }
                state = cState;
            }

            currentWord.Add(ch);
            currentCols.Add(cols[i]);
        }

        if (currentWord.Count > 0)
        {
            info.Words.Add(currentWord);
            info.WordColumns.Add(currentCols);
            info.WordTypes.Add(state ?? WordType.EnNum);
        }

        info.Confidences.AddRange(line.CharScores!);
        return info;
    }
    #endregion

    #region HasChineseChar
    /// <summary>
    ///     Checks whether the text contains a character in the supported CJK ranges.
    /// </summary>
    private static bool HasChineseChar(string s)
    {
        for (var i = 0; i < s.Length; i++)
            if (IsChineseChar(s[i]))
                return true;

        return false;
    }
    #endregion

    #region IsChineseChar
    /// <summary>
    ///     Checks whether a character belongs to the supported CJK ranges.
    /// </summary>
    private static bool IsChineseChar(char c)
    {
        return c is >= '一' and <= '鿿'   // CJK Unified Ideographs
            || c is >= '　' and <= '〿'   // CJK punctuation
            || c is >= '＀' and <= '￯';  // full-width forms
    }
    #endregion
}
