//
// HocrRectExtensions.cs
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

namespace TesseractOCR.HOCR;

/// <summary>Converts between Tesseract and hOCR image coordinates.</summary>
public static class HocrRectExtensions
{
    #region ToHocrRect
    /// <summary>Converts a Tesseract rectangle to an hOCR rectangle.</summary>
    public static HocrRect ToHocrRect(this Rect rectangle) => new(rectangle.X1, rectangle.Y1, rectangle.Width, rectangle.Height);
    #endregion

    #region ToTesseractRect
    /// <summary>Converts an hOCR rectangle to a Tesseract rectangle.</summary>
    public static Rect ToTesseractRect(this HocrRect rectangle) => new(rectangle.X1, rectangle.Y1, rectangle.Width, rectangle.Height);
    #endregion

    #region FindWords
    /// <summary>Finds words inside a Tesseract rectangle in image pixels.</summary>
    public static IReadOnlyList<HocrWord> FindWords(this HocrPage page, Rect zone) =>
        page == null ? throw new ArgumentNullException(nameof(page)) : page.FindWords(zone.ToHocrRect());
    #endregion
}