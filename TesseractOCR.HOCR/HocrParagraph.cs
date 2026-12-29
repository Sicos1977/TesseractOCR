//
// HocrParagraph.cs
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
///     A paragraph (ocr_par).
/// </summary>
public sealed class HocrParagraph : HocrElement
{
    #region Properties
    /// <summary>
    ///     The language of the paragraph, or null.
    /// </summary>
    public string? Language { get; internal set; }

    /// <summary>
    ///     The writing direction.
    /// </summary>
    public HocrTextDirection Direction { get; internal set; }

    /// <summary>
    ///     The lines of the paragraph.
    /// </summary>
    public IReadOnlyList<HocrLine> Lines { get; internal set; } = [];

    /// <inheritdoc />
    public override string Text => string.Join("\n", Lines.Select(line => line.Text));
    #endregion
}