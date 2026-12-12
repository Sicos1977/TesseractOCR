//
// HocrPdfPage.cs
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
using TesseractOCR.Pix;

namespace TesseractOCR.Pdf.SkiaSharp;

/// <summary>
///     Pairs an original raster image with its hOCR text for searchable PDF rendering.
/// </summary>
public sealed class HocrPdfPage
{
    #region Constructors
    /// <summary>
    ///     Creates a page from the original encoded image bytes.
    /// </summary>
    public HocrPdfPage(byte[] imageBytes, string hocr)
    {
        ImageBytes = imageBytes ?? throw new ArgumentNullException(nameof(imageBytes));
        Hocr = hocr ?? throw new ArgumentNullException(nameof(hocr));
    }

    /// <summary>
    ///     Creates a page from an existing Leptonica image, which remains owned by the caller.
    /// </summary>
    public HocrPdfPage(Image image, string hocr)
    {
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Hocr = hocr ?? throw new ArgumentNullException(nameof(hocr));
    }
    #endregion

    #region Properties
    /// <summary>
    ///     Encoded source image bytes, when this page was created from bytes.
    /// </summary>
    public byte[]? ImageBytes { get; }

    /// <summary>
    ///     Leptonica source image, when this page was created from a Pix.
    /// </summary>
    public Image? Image { get; }

    /// <summary>
    ///     The hOCR document for this page.
    /// </summary>
    public string Hocr { get; }
    #endregion
}
