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
using Microsoft.Extensions.Logging;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using ZXing;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Combines barcode detection, barcode masking, and Tesseract hOCR recognition.
/// </summary>
// ReSharper disable once UnusedMember.Global
public static class BarcodeWorkflowExtensions
{
    #region ProcessWithBarcodes
    /// <summary>
    ///     Processes an image with OCR while masking detected barcodes and injecting barcode data into the generated HOCR
    /// text.
    /// </summary>
    /// <param name="engine">The OCR engine used to process the image.</param>
    /// <param name="image">The image to process.</param>
    /// <param name="formats">The barcode formats to detect.</param>
    /// <param name="tryHarder">Whether barcode detection should use the more thorough detection strategy.</param>
    /// <param name="pageSegMode">The page segmentation mode used by the OCR engine.</param>
    /// <param name="logger">The optional logger used to report barcode processing progress and errors.</param>
    /// <returns>The OCR result with injected barcode data and the detected barcodes.</returns>
    /// <exception cref="ArgumentNullException">engine or image is null.</exception>
    public static BarcodeProcessingResult ProcessWithBarcodes(this Engine engine, Image image,
        IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        logger?.LogDebug("Starting OCR with barcode detection.");
        var barcodes = image.ReadBarcodes(formats, tryHarder, logger);
        logger?.LogInformation("Processing image with '{BarcodeCount}' detected barcode(s).", barcodes.Count);
        try
        {
            using var masked = image.MaskBarcodes(barcodes);
            using var page = engine.Process(masked, pageSegMode);
            var hocr = page.HOcrText(true);
            var result = new BarcodeProcessingResult(new HocrBarcodeInjector().Inject(hocr, barcodes), barcodes);
            logger?.LogDebug("Completed OCR and injected '{BarcodeCount}' barcode(s) into hOCR.", barcodes.Count);
            return result;
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Barcode-aware OCR processing failed.");
            throw;
        }
    }
    #endregion

    #region GetHOcrWithBarcodes
    /// <summary>
    ///     Returns hOCR enhanced with decoded barcodes and optionally returns the barcode results.
    /// </summary>
    /// <param name="engine">The OCR engine used to process the image.</param>
    /// <param name="image">The image to process.</param>
    /// <param name="barcodes">Receives the barcode results detected in the image.</param>
    /// <param name="formats">The barcode formats to detect.</param>
    /// <param name="tryHarder">Whether barcode detection should use the more thorough detection strategy.</param>
    /// <param name="pageSegMode">The page segmentation mode used by the OCR engine.</param>
    /// <param name="logger">The optional logger used to report barcode processing progress and errors.</param>
    // ReSharper disable once UnusedMember.Global
    public static string GetHOcrWithBarcodes(this Engine engine, Image image, out IReadOnlyList<BarcodeResult> barcodes,
        IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        var result = engine.ProcessWithBarcodes(image, formats, tryHarder, pageSegMode, logger);
        barcodes = result.Barcodes;
        return result.Hocr;
    }
    #endregion
}