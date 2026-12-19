//
// PaperFormat.cs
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
//

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Specifies a standard document paper size.
/// </summary>
public enum PaperFormat
{
    /// <summary>
    ///     Uses the incoming image dimensions without applying a paper canvas.
    /// </summary>
    Default,

    /// <summary>
    ///     US Letter, 8.5 by 11 inches.
    /// </summary>
    Letter,

    /// <summary>
    ///     US Legal, 8.5 by 14 inches.
    /// </summary>
    Legal,

    /// <summary>
    ///     Tabloid, 11 by 17 inches.
    /// </summary>
    Tabloid,

    /// <summary>
    ///     Ledger, 17 by 11 inches, with orientation applied explicitly.
    /// </summary>
    Ledger,

    /// <summary>
    ///     ISO A0, 841 by 1189 millimeters.
    /// </summary>
    A0,

    /// <summary>
    ///     ISO A1, 594 by 841 millimeters.
    /// </summary>
    A1,

    /// <summary>
    ///     ISO A2, 420 by 594 millimeters.
    /// </summary>
    A2,

    /// <summary>
    ///     ISO A3, 297 by 420 millimeters.
    /// </summary>
    A3,

    /// <summary>
    ///     ISO A4, 210 by 297 millimeters.
    /// </summary>
    A4,

    /// <summary>
    ///     ISO A5, 148 by 210 millimeters.
    /// </summary>
    A5,

    /// <summary>
    ///     ISO A6, 105 by 148 millimeters.
    /// </summary>
    A6
}