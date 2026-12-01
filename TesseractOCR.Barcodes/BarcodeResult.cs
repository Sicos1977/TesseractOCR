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

using TesseractOCR;
using ZXing;

namespace TesseractOCR.Barcodes;

/// <summary>Represents decoded barcode content and its image location.</summary>
public sealed class BarcodeResult
{
    #region Constructor
    /// <summary>Creates a result for a decoded barcode.</summary>
    public BarcodeResult(string text, BarcodeFormat format, Rect boundingBox)
    {
        Text = text;
        Format = format;
        BoundingBox = boundingBox;
    }
    #endregion

    #region Properties
    /// <summary>The decoded barcode text.</summary>
    public string Text { get; }

    /// <summary>The ZXing barcode format.</summary>
    public BarcodeFormat Format { get; }

    /// <summary>The barcode bounds in source image pixels.</summary>
    public Rect BoundingBox { get; }
    #endregion
}
