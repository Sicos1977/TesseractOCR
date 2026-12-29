//
// HocrDocumentExtensions.cs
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
using Microsoft.Extensions.Logging;
using TesseractOCR.Enums;
using TesseractOCR.HOCR;
using TesseractOCR.Pix;

namespace TesseractOCR.Handwriting.English;

/// <summary>
    ///     Provides parsed hOCR for handwriting-aware OCR.
    /// </summary>
public static class HocrDocumentExtensions
{
    #region GetHocrDocument
    /// <summary>
    ///     Parses the enriched hOCR without running recognition again.
    /// </summary>
    public static HocrDocument GetHocrDocument(this HandwritingProcessingResult result)
    {
        return result == null ? throw new ArgumentNullException(nameof(result)) : HocrParser.Parse(result.Hocr);
    }
    #endregion

    #region GetHocrDocumentWithHandwriting
    /// <summary>
    ///     Runs handwriting-aware OCR and returns parsed hOCR and recognized handwriting zones.
    /// </summary>
    public static HocrDocument GetHocrDocumentWithHandwriting(this Engine engine, Image image, out IReadOnlyList<HandwritingResult> handwriting,
        HandwritingRecognizer? recognizer = null, HandwritingOptions? options = null, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        var result = engine.ProcessWithHandwriting(image, recognizer, options, pageSegMode, logger);
        var document = result.GetHocrDocument();
        handwriting = result.Handwriting;
        return document;
    }
    #endregion
}