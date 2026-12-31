//
// HocrBarcodeInjector.cs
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
using System.Linq;
using TesseractOCR.HOCR;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Injects decoded barcode words into a Tesseract hOCR document.
/// </summary>
public sealed class HocrBarcodeInjector
{
    #region Inject
    /// <summary>
    ///     Adds barcode blocks to the hOCR page while preserving its XHTML namespace.
    /// </summary>
    public string Inject(string hocr, IEnumerable<BarcodeResult> barcodes)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));
        if (barcodes == null)
            throw new ArgumentNullException(nameof(barcodes));

        return HocrInjector.Inject(hocr, "bc", barcodes.Select(barcode =>
        {
            if (barcode == null)
                throw new ArgumentException("A barcode collection cannot contain null entries.", nameof(barcodes));

            var box = barcode.BoundingBox;
            return new HocrInjectionWord(barcode.Text, box.X1, box.Y1, box.X2, box.Y2, 100,
                new Dictionary<string, string> { ["data-barcode-format"] = barcode.Format.ToString() });
        }));
    }
    #endregion
}