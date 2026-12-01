//
// BarcodeWorkflowExtensions.cs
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
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using ZXing;

namespace TesseractOCR.Barcodes;

/// <summary>Combines barcode detection, barcode masking, and Tesseract hOCR recognition.</summary>
public static class BarcodeWorkflowExtensions
{
    #region ProcessWithBarcodes
    /// <summary>Reads barcodes, masks them for OCR, and returns hOCR with barcode words restored.</summary>
    public static BarcodeProcessingResult ProcessWithBarcodes(this Engine engine, Image image,
        IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, PageSegMode? pageSegMode = null)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        var barcodes = image.ReadBarcodes(formats, tryHarder);
        using var masked = image.MaskBarcodes(barcodes);
        using var page = engine.Process(masked, pageSegMode);
        var hocr = page.HOcrText(true);
        return new BarcodeProcessingResult(new HocrBarcodeInjector().Inject(hocr, barcodes), barcodes);
    }
    #endregion

    #region GetHOcrWithBarcodes
    /// <summary>Returns hOCR enhanced with decoded barcodes and optionally returns the barcode results.</summary>
    public static string GetHOcrWithBarcodes(this Engine engine, Image image, out IReadOnlyList<BarcodeResult> barcodes,
        IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, PageSegMode? pageSegMode = null)
    {
        var result = engine.ProcessWithBarcodes(image, formats, tryHarder, pageSegMode);
        barcodes = result.Barcodes;
        return result.Hocr;
    }
    #endregion
}
