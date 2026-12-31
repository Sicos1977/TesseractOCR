//
// HocrPage.cs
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

using System.Collections.Generic;
using System.Linq;

namespace TesseractOCR.HOCR;

/// <summary>
///     A page (ocr_page).
/// </summary>
public sealed class HocrPage : HocrElement
{
    #region Properties
    /// <summary>
    ///     The zero based page number (ppageno).
    /// </summary>
    public int PageNumber { get; internal set; }

    /// <summary>
    ///     The name of the source image, or null when unknown.
    /// </summary>
    public string? ImageName { get; internal set; }

    /// <summary>
    ///     The horizontal scan resolution, or null.
    /// </summary>
    public int? HorizontalResolution { get; internal set; }

    /// <summary>
    ///     The vertical scan resolution, or null.
    /// </summary>
    public int? VerticalResolution { get; internal set; }

    /// <summary>
    ///     The blocks in reading order.
    /// </summary>
    public IReadOnlyList<HocrBlock> Blocks { get; internal set; } = [];

    /// <summary>
    ///     All paragraphs of the page.
    /// </summary>
    public IEnumerable<HocrParagraph> Paragraphs => Blocks.SelectMany(block => block.Paragraphs);

    /// <summary>
    ///     All lines of the page.
    /// </summary>
    public IEnumerable<HocrLine> Lines => Paragraphs.SelectMany(paragraph => paragraph.Lines);

    /// <summary>
    ///     All words of the page.
    /// </summary>
    public IEnumerable<HocrWord> Words => Lines.SelectMany(line => line.Words);

    /// <inheritdoc />
    public override string Text => string.Join("\n\n", Blocks.Where(block => block.Type == HocrBlockType.Text).Select(block => block.Text));
    #endregion

    #region FindWords
    /// <summary>
    ///     Returns the words whose center lies inside a zone, in reading order.
    /// </summary>
    /// <param name="zone">The zone in image pixels.</param>
    public IReadOnlyList<HocrWord> FindWords(HocrRect zone)
    {
        return
        [
            .. Words.Where(word => word.BoundingBox is { } box &&
                                   (box.X1 + box.X2) / 2 >= zone.X1 && (box.X1 + box.X2) / 2 < zone.X2 &&
                                   (box.Y1 + box.Y2) / 2 >= zone.Y1 && (box.Y1 + box.Y2) / 2 < zone.Y2)
        ];
    }
    #endregion

    #region GetRows
    /// <summary>
    ///     Groups lines that are at the same height, from top to bottom. Lines without a bounding box are skipped.
    /// </summary>
    public IReadOnlyList<HocrRow> GetRows()
    {
        var rows = new List<List<HocrLine>>();

        foreach (var line in Lines.Where(line => line.BoundingBox != null)
                     .OrderBy(line => line.BoundingBox!.Value.Y1 + line.BoundingBox!.Value.Y2))
        {
            var box = line.BoundingBox!.Value;
            var row = rows.LastOrDefault();

            if (row != null && (box.Y1 + box.Y2) / 2 < row[0].BoundingBox!.Value.Y2)
                row.Add(line);
            else
                rows.Add([line]);
        }

        return [.. rows.Select(row => new HocrRow([.. row.OrderBy(line => line.BoundingBox!.Value.X1)]))];
    }
    #endregion
}