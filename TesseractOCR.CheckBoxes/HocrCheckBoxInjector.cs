//
// HocrCheckBoxInjector.cs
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
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace TesseractOCR.CheckBoxes;

/// <summary>Injects checkbox values into a Tesseract hOCR document.</summary>
public sealed class HocrCheckBoxInjector
{
    #region Inject
    /// <summary>
    ///     Adds checkbox blocks to the hOCR page while retaining the XHTML namespace.
    /// </summary>
    public string Inject(string hocr, IEnumerable<CheckBoxResult> checkBoxes, CheckBoxValueFormat format = CheckBoxValueFormat.Boolean)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));

        if (checkBoxes == null)
            throw new ArgumentNullException(nameof(checkBoxes));

        if (format != CheckBoxValueFormat.Boolean && format != CheckBoxValueFormat.Numeric)
            throw new ArgumentOutOfRangeException(nameof(format));

        using var input = new StringReader(hocr);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        
        var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        var page = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "div" &&
            ((string?)element.Attribute("class"))?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("ocr_page") == true)
            ?? throw new FormatException("The hOCR document does not contain an ocr_page element.");

        var ns = page.Name.Namespace;
        var existingIds = new HashSet<string>(document.Descendants().Attributes("id").Select(attribute => attribute.Value));
        var index = 0;

        foreach (var checkBox in checkBoxes)
        {
            if (checkBox == null)
                throw new ArgumentException("A checkbox collection cannot contain null entries.", nameof(checkBoxes));

            string id;
            
            do { id = (index++).ToString(CultureInfo.InvariantCulture); }
            
            while (new[] { "block_cb_", "par_cb_", "line_cb_", "word_cb_" }.Any(prefix => existingIds.Contains(prefix + id)));
            
            foreach (var prefix in new[] { "block_cb_", "par_cb_", "line_cb_", "word_cb_" })
                existingIds.Add(prefix + id);
            
            var box = checkBox.BoundingBox;
            var bbox = string.Format(CultureInfo.InvariantCulture, "bbox {0} {1} {2} {3}", box.X1, box.Y1, box.X2, box.Y2);
            var confidence = (int)Math.Round(checkBox.Confidence * 100);
            
            page.Add(new XElement(ns + "div", new XAttribute("class", "ocr_carea"), new XAttribute("id", "block_cb_" + id), new XAttribute("title", bbox),
                new XElement(ns + "p", new XAttribute("class", "ocr_par"), new XAttribute("id", "par_cb_" + id), new XAttribute("title", bbox),
                    new XElement(ns + "span", new XAttribute("class", "ocr_line"), new XAttribute("id", "line_cb_" + id), new XAttribute("title", bbox),
                        new XElement(ns + "span", new XAttribute("class", "ocrx_word"), new XAttribute("id", "word_cb_" + id),
                            new XAttribute("title", bbox + "; x_wconf " + confidence.ToString(CultureInfo.InvariantCulture)),
                            new XAttribute("data-checkbox-checked", checkBox.IsChecked ? "true" : "false"), checkBox.GetText(format))))));
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }
    #endregion
}