//
// HandwritingProcessingResult.cs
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

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Contains recognized handwriting and the enriched hOCR document.
/// </summary>
public sealed class HandwritingProcessingResult
{
    #region Properties
    /// <summary>
    ///     The hOCR document with the handwriting zones.
    /// </summary>
    public string Hocr { get; }

    /// <summary>
    ///     The recognized handwriting lines and their zones.
    /// </summary>
    public IReadOnlyList<HandwritingResult> Handwriting { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a handwriting processing result.
    /// </summary>
    public HandwritingProcessingResult(string hocr, IReadOnlyList<HandwritingResult> handwriting)
    {
        Hocr = hocr ?? throw new ArgumentNullException(nameof(hocr));
        Handwriting = handwriting ?? throw new ArgumentNullException(nameof(handwriting));
    }
    #endregion
}