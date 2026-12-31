//
// BarcodeResult.cs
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

using TesseractOCR.HOCR;
using BarcodeFormat = ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Represents the text, format, and source-image bounds of a decoded barcode.
/// </summary>
public sealed class BarcodeResult
{
    #region Properties
    /// <summary>
    ///     The decoded barcode text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     The ZXingCpp barcode format.
    /// </summary>
    public BarcodeFormat Format { get; }

    /// <summary>
    ///     The barcode bounds in source image pixels.
    /// </summary>
    public HocrRect BoundingBox { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Initializes a new instance of the <see cref="BarcodeResult"/> class.
    /// </summary>
    /// <param name="text">The decoded barcode text.</param>
    /// <param name="format">The barcode format.</param>
    /// <param name="boundingBox">The bounding box enclosing the barcode.</param>
    public BarcodeResult(string text, BarcodeFormat format, HocrRect boundingBox)
    {
        Text = text;
        Format = format;
        BoundingBox = boundingBox;
    }
    #endregion
}