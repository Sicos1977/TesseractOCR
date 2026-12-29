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

namespace TesseractOCR.CheckBoxes;

/// <summary>Provides parsed hOCR for checkbox-aware OCR.</summary>
public static class HocrDocumentExtensions
{
    #region GetHocrDocument
    /// <summary>Parses the enriched hOCR without running recognition again.</summary>
    public static HocrDocument GetHocrDocument(this CheckBoxProcessingResult result)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        return HocrParser.Parse(result.Hocr);
    }
    #endregion

    #region GetHocrDocumentWithCheckBoxes
    /// <summary>Runs checkbox-aware OCR and returns parsed hOCR and detected checkboxes.</summary>
    public static HocrDocument GetHocrDocumentWithCheckBoxes(this Engine engine, Image image, out IReadOnlyList<CheckBoxResult> checkBoxes,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        var result = engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, logger);
        var document = result.GetHocrDocument();
        checkBoxes = result.CheckBoxes;
        return document;
    }
    #endregion
}
