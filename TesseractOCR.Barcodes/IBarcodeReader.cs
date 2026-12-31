//
// IBarcodeReader.cs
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
using Microsoft.Extensions.Logging;
using SkiaSharp;
using BarcodeFormat = ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Reads barcodes from caller-owned images.
/// </summary>
/// <remarks>
///     Calls are thread-safe, but callers must not mutate or dispose an image, options, or format collection during a call.
/// </remarks>
public interface IBarcodeReader
{
    /// <summary>
    ///     Decodes an image using the default options and an optional format filter.
    /// </summary>
    IReadOnlyList<BarcodeResult> ReadBarcodes(SKBitmap image, IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, ILogger? logger = null);

    /// <summary>
    ///     Decodes an image using the specified options and optional format filter.
    /// </summary>
    IReadOnlyList<BarcodeResult> ReadBarcodes<TOptions>(SKBitmap image, TOptions options, IEnumerable<BarcodeFormat>? formats, ILogger? logger = null) where TOptions : BarcodeReadOptions;
}
