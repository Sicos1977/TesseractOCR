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
using BarcodeFormat = ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes.ZXingCpp;

/// <summary>Provides parsed hOCR for barcode-aware OCR.</summary>
public static class HocrDocumentExtensions
{
    #region GetHocrDocument
    /// <summary>Parses the enriched hOCR without running recognition again.</summary>
    public static HocrDocument GetHocrDocument(this BarcodeProcessingResult result)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));

        return HocrParser.Parse(result.Hocr);
    }
    #endregion

    #region GetHocrDocumentWithBarcodes
    /// <summary>Runs barcode-aware OCR and returns parsed hOCR and detected barcodes.</summary>
    public static HocrDocument GetHocrDocumentWithBarcodes(this Engine engine, Image image, out IReadOnlyList<BarcodeResult> barcodes,
        IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        var result = engine.ProcessWithBarcodes(image, formats, tryHarder, pageSegMode, logger);
        var document = result.GetHocrDocument();
        barcodes = result.Barcodes;
        return document;
    }

    /// <summary>Runs barcode-aware OCR with the specified options and returns parsed hOCR and detected barcodes.</summary>
    public static HocrDocument GetHocrDocumentWithBarcodes<TOptions>(this Engine engine, Image image, out IReadOnlyList<BarcodeResult> barcodes,
        TOptions options, IEnumerable<BarcodeFormat>? formats, PageSegMode? pageSegMode = null, ILogger? logger = null) where TOptions : BarcodeReadOptions
    {
        var result = engine.ProcessWithBarcodes(image, options, formats, pageSegMode, logger);
        var document = result.GetHocrDocument();
        barcodes = result.Barcodes;
        return document;
    }
    #endregion
}
