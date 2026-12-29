//
// HocrExtensions.cs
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

namespace TesseractOCR.HOCR;

/// <summary>
///     Provides hOCR parsing for Tesseract pages.
/// </summary>
public static class HocrExtensions
{
    #region GetHocrDocument
    /// <summary>
    ///     Returns the recognized page as a parsed hOCR document.
    /// </summary>
    /// <param name="page">The OCR page.</param>
    /// <param name="characterBoxes">True to include the position of every character.</param>
    public static HocrDocument GetHocrDocument(this Page page, bool characterBoxes = false)
    {
        if (page == null)
            throw new ArgumentNullException(nameof(page));

        return HocrParser.Parse(page.HOcrText(true, characterBoxes));
    }
    #endregion
}