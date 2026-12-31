//
// HocrProcessingResultExtensions.cs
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
///     Provides parsed hOCR for processing results.
/// </summary>
public static class HocrProcessingResultExtensions
{
    #region GetHocrDocument
    /// <summary>
    ///     Parses the hOCR of the result without running recognition again.
    /// </summary>
    /// <param name="result">A processing result containing hOCR.</param>
    public static HocrDocument GetHocrDocument(this IHocrProcessingResult result) => result == null ? throw new ArgumentNullException(nameof(result)) : HocrParser.Parse(result.Hocr);
    #endregion
}