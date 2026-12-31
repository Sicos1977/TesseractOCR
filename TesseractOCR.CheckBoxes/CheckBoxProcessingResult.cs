//
// CheckBoxProcessingResult.cs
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
using TesseractOCR.HOCR;

namespace TesseractOCR.CheckBoxes;

/// <summary>
///     Contains detected checkboxes and the enriched hOCR document.
/// </summary>
public sealed class CheckBoxProcessingResult : IHocrProcessingResult
{
    #region Properties
    /// <summary>
    ///     The hOCR document with checkbox values.
    /// </summary>
    public string Hocr { get; }

    /// <summary>
    ///     The detected checkboxes.
    /// </summary>
    public IReadOnlyList<CheckBoxResult> CheckBoxes { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a checkbox processing result.
    /// </summary>
    public CheckBoxProcessingResult(string hocr, IReadOnlyList<CheckBoxResult> checkBoxes)
    {
        Hocr = hocr ?? throw new ArgumentNullException(nameof(hocr));
        CheckBoxes = checkBoxes ?? throw new ArgumentNullException(nameof(checkBoxes));
    }
    #endregion
}