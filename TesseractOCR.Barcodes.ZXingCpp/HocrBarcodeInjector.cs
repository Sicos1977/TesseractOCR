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
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace TesseractOCR.Barcodes.ZXingCpp;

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

        using var input = new System.IO.StringReader(hocr);
        using var reader = XmlReader.Create(input, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null
        });

        var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        var page = document.Descendants().FirstOrDefault(element =>
            element.Name.LocalName == "div" && HasClass(element, "ocr_page"));
        
        if (page == null)
            throw new FormatException("The hOCR document does not contain an ocr_page element.");

        var ns = page.Name.Namespace;
        var index = 0;
        
        foreach (var barcode in barcodes)
        {
            if (barcode == null)
                throw new ArgumentException("A barcode collection cannot contain null entries.", nameof(barcodes));

            var box = barcode.BoundingBox;
            var bbox = string.Format(CultureInfo.InvariantCulture, "bbox {0} {1} {2} {3}", box.X1, box.Y1, box.X2, box.Y2);
            var id = index++.ToString(CultureInfo.InvariantCulture);
            page.Add(new XElement(ns + "div",
                new XAttribute("class", "ocr_carea"),
                new XAttribute("id", "block_bc_" + id),
                new XAttribute("title", bbox),
                new XElement(ns + "p",
                    new XAttribute("class", "ocr_par"),
                    new XAttribute("id", "par_bc_" + id),
                    new XAttribute("title", bbox),
                    new XElement(ns + "span",
                        new XAttribute("class", "ocr_line"),
                        new XAttribute("id", "line_bc_" + id),
                        new XAttribute("title", bbox),
                        new XElement(ns + "span",
                            new XAttribute("class", "ocrx_word"),
                            new XAttribute("id", "word_bc_" + id),
                            new XAttribute("title", bbox + "; x_wconf 100"),
                            new XAttribute("data-barcode-format", barcode.Format.ToString()),
                            barcode.Text)))));
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }
    #endregion

    #region HasClass
    /// <summary>
    ///     Determines whether an element has the specified CSS class.
    /// </summary>
    /// <param name="element">The XML element to inspect.</param>
    /// <param name="className">The CSS class name to find.</param>
    /// <returns>true if the element's class attribute contains the specified class; otherwise, false.</returns>
    private static bool HasClass(XElement element, string className)
    {
        var value = (string?)element.Attribute("class");
        return value != null && value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(className);
    }
    #endregion
}