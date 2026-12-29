//
// HocrBlock.cs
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
///     A text area, image or separator line on a page.
/// </summary>
public sealed class HocrBlock : HocrElement
{
    #region Properties
    /// <summary>
    ///     The kind of block.
    /// </summary>
    public HocrBlockType Type { get; internal set; }

    /// <summary>
    ///     The paragraphs; empty for images and separators.
    /// </summary>
    public IReadOnlyList<HocrParagraph> Paragraphs { get; internal set; } = [];

    /// <inheritdoc />
    public override string Text => string.Join("\n\n", Paragraphs.Select(paragraph => paragraph.Text));
    #endregion
}