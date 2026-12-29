//
// HocrDocument.cs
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
///     A parsed hOCR document.
/// </summary>
public sealed class HocrDocument
{
    #region Properties
    /// <summary>
    ///     The document title, or an empty string.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     The ocr-system meta value, or null.
    /// </summary>
    public string? OcrSystem { get; }

    /// <summary>
    ///     The ocr-capabilities meta values.
    /// </summary>
    public IReadOnlyList<string> OcrCapabilities { get; }

    /// <summary>
    ///     The pages.
    /// </summary>
    public IReadOnlyList<HocrPage> Pages { get; }

    /// <summary>
    ///     All words of all pages.
    /// </summary>
    public IEnumerable<HocrWord> Words => Pages.SelectMany(page => page.Words);

    /// <summary>
    ///     The text of all pages.
    /// </summary>
    public string Text => string.Join("\n\n", Pages.Select(page => page.Text));
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a document.
    /// </summary>
    internal HocrDocument(string title, string? ocrSystem, IReadOnlyList<string> ocrCapabilities, IReadOnlyList<HocrPage> pages)
    {
        Title = title;
        OcrSystem = ocrSystem;
        OcrCapabilities = ocrCapabilities;
        Pages = pages;
    }
    #endregion
}