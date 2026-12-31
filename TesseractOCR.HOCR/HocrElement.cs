//
// HocrElement.cs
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

/// <summary>
///     The base of every positioned hOCR element.
/// </summary>
public abstract class HocrElement
{
    #region Properties
    /// <summary>
    ///     The hOCR id, or an empty string.
    /// </summary>
    public string Id { get; internal set; } = string.Empty;

    /// <summary>
    ///     The hOCR class, for example ocr_line.
    /// </summary>
    public string ClassName { get; internal set; } = string.Empty;

    /// <summary>
    ///     The position in image pixels, or null when the element has no bounding box.
    /// </summary>
    public HocrRect? BoundingBox { get; internal set; }

    /// <summary>
    ///     All properties of the title attribute, by name.
    /// </summary>
    public IReadOnlyDictionary<string, string> Properties { get; internal set; } = new Dictionary<string, string>();

    /// <summary>
    ///     All XML attributes, including data attributes added by other packages.
    /// </summary>
    public IReadOnlyDictionary<string, string> Attributes { get; internal set; } = new Dictionary<string, string>();

    /// <summary>
    ///     The text of the element.
    /// </summary>
    public abstract string Text { get; }
    #endregion

    #region GetPointBoundingBox
    /// <summary>
    ///     Converts the bounding box to PDF points, or returns null without a bounding box.
    /// </summary>
    /// <param name="dpi">The resolution of the image.</param>
    public HocrPointRect? GetPointBoundingBox(float dpi)
    {
        if (!(dpi > 0))
            throw new ArgumentOutOfRangeException(nameof(dpi));

        return BoundingBox is { } box
            ? new HocrPointRect(box.X1 * 72 / dpi, box.Y1 * 72 / dpi, box.Width * 72 / dpi, box.Height * 72 / dpi)
            : null;
    }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns the text.
    /// </summary>
    public override string ToString() => Text;
    #endregion
}