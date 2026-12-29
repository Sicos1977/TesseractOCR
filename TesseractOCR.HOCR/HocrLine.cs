//
// HocrLine.cs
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
///     A text line.
/// </summary>
public sealed class HocrLine : HocrElement
{
    #region Properties
    /// <summary>
    ///     The kind of line.
    /// </summary>
    public HocrLineType Type { get; internal set; }

    /// <summary>
    ///     The words of the line.
    /// </summary>
    public IReadOnlyList<HocrWord> Words { get; internal set; } = [];

    /// <summary>
    ///     The baseline, or null (for example for rotated text).
    /// </summary>
    public HocrBaseline? Baseline { get; internal set; }

    /// <summary>
    ///     The rotation in degrees of text that is not upright, otherwise null.
    /// </summary>
    public float? TextAngle { get; internal set; }

    /// <summary>
    ///     The row height (x_size), or null.
    /// </summary>
    public float? XSize { get; internal set; }

    /// <summary>
    ///     The descender height (x_descenders), or null.
    /// </summary>
    public float? XDescenders { get; internal set; }

    /// <summary>
    ///     The ascender height (x_ascenders), or null.
    /// </summary>
    public float? XAscenders { get; internal set; }

    /// <inheritdoc />
    public override string Text => string.Join(" ", Words.Select(word => word.Text));
    #endregion
}