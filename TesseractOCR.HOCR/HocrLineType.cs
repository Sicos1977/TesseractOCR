//
// HocrLineType.cs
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

namespace TesseractOCR.HOCR;

/// <summary>
///     The kind of a text line.
/// </summary>
public enum HocrLineType
{
    /// <summary>
    ///     A normal line (ocr_line).
    /// </summary>
    Line,

    /// <summary>
    ///     A heading (ocr_header).
    /// </summary>
    Header,

    /// <summary>
    ///     A pull-out text (ocr_textfloat).
    /// </summary>
    TextFloat,

    /// <summary>
    ///     A caption (ocr_caption).
    /// </summary>
    Caption
}