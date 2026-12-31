//
// HocrRow.cs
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
///     Lines at the same height, possibly from different blocks, such as the columns of a table row.
/// </summary>
public sealed class HocrRow
{
    #region Properties
    /// <summary>
    ///     The lines from left to right.
    /// </summary>
    public IReadOnlyList<HocrLine> Lines { get; }

    /// <summary>
    ///     The words from left to right, line by line.
    /// </summary>
    public IReadOnlyList<HocrWord> Words => [.. Lines.SelectMany(line => line.Words)];

    /// <summary>
    ///     The area covering all lines.
    /// </summary>
    public HocrRect BoundingBox => HocrRect.FromCoords(Lines.Min(line => line.BoundingBox!.Value.X1), Lines.Min(line => line.BoundingBox!.Value.Y1),
        Lines.Max(line => line.BoundingBox!.Value.X2), Lines.Max(line => line.BoundingBox!.Value.Y2));

    /// <summary>
    ///     The text of the row.
    /// </summary>
    public string Text => string.Join(" ", Lines.Select(line => line.Text));
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a row.
    /// </summary>
    internal HocrRow(IReadOnlyList<HocrLine> lines) => Lines = lines;
    #endregion
}