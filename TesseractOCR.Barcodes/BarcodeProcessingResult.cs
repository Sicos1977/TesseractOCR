//
// BarcodeProcessingResult.cs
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

using System.Collections.Generic;
using TesseractOCR.HOCR;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Contains barcode results and hOCR enhanced with those results.
/// </summary>
public sealed class BarcodeProcessingResult : IHocrProcessingResult
{
    #region Properties
    /// <summary>
    ///     The hOCR document with decoded barcode words injected.
    /// </summary>
    public string Hocr { get; }

    /// <summary>
    ///     The decoded barcodes in source-image coordinates.
    /// </summary>
    public IReadOnlyList<BarcodeResult> Barcodes { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Initializes a new instance of the <see cref="BarcodeProcessingResult"/> class.
    /// </summary>
    /// <param name="hocr">The HOCR text produced for the processed image.</param>
    /// <param name="barcodes">The barcode results detected in the processed image.</param>
    public BarcodeProcessingResult(string hocr, IReadOnlyList<BarcodeResult> barcodes)
    {
        Hocr = hocr;
        Barcodes = barcodes;
    }
    #endregion
}