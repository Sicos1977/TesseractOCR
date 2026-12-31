//
// BarcodeReadOptions.cs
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

namespace TesseractOCR.Barcodes;

/// <summary>
///     Controls barcode decoding. Defaults match the existing ReadBarcodes overload.
/// </summary>
/// <remarks>The options overloads infer this type to preserve overload resolution for existing null and default arguments.</remarks>
/// <example>
///     <code>
///     var options = new BarcodeReadOptions { TryHarder = true, AutoRotate = false,
///         UseCode39ExtendedMode = false, UseCode39RelaxedExtendedMode = false };
///     var barcodes = image.ReadBarcodes(options, formats: null);
///     </code>
/// </example>
public class BarcodeReadOptions
{
    #region Properties
    /// <summary>Search more thoroughly for difficult barcodes. Defaults to false.</summary>
    public bool TryHarder { get; set; }

    /// <summary>Treat the image as a pure monochrome barcode. Defaults to false.</summary>
    public bool PureBarcode { get; set; }

    /// <summary>Requests Code 39 extended decoding; ZXingCpp applies native Code 39 handling instead.</summary>
    public bool UseCode39ExtendedMode { get; set; } = true;

    /// <summary>Requests relaxed Code 39 handling; ZXingCpp applies native Code 39 handling instead.</summary>
    public bool UseCode39RelaxedExtendedMode { get; set; } = true;

    /// <summary>Validate and remove the Code 39 check digit. Defaults to false.</summary>
    public bool AssumeCode39CheckDigit { get; set; }

    /// <summary>Include Codabar start and end characters in the result. Defaults to false.</summary>
    public bool ReturnCodabarStartEnd { get; set; }

    /// <summary>Request human-readable GS1 text handling. Defaults to false.</summary>
    public bool AssumeGS1 { get; set; }

    /// <summary>Validate the MSI check digit. MSI must be included in the format filter. Defaults to false.</summary>
    /// <remarks>ZXingCpp native optional-checksum behavior may differ from ZXing.Net.</remarks>
    public bool AssumeMSICheckDigit { get; set; }

    /// <summary>Retry decoding with rotated images. Defaults to true, matching the existing API.</summary>
    /// <remarks>ZXingCpp may also retry rotations when TryHarder is enabled.</remarks>
    public bool AutoRotate { get; set; } = true;

    /// <summary>
    ///     Image resolution passed to the OCR engine. SkiaSharp bitmaps carry no DPI; zero (the default) means unknown.
    /// </summary>
    public int Dpi { get; set; }
    #endregion
}
