//
// HocrInjector.cs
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

namespace TesseractOCR.HOCR;

/// <summary>
///     Adds words to an existing hOCR document.
/// </summary>
public static class HocrInjector
{
    #region Inject
    /// <summary>
    ///     Adds each word in its own area, paragraph and line to the first hOCR page while preserving the XHTML namespace.
    /// </summary>
    /// <param name="hocr">The hOCR document.</param>
    /// <param name="idKey">Distinguishes the generated ids, for example <c>bc</c> results in <c>word_bc_0</c>.</param>
    /// <param name="words">The words to add.</param>
    /// <returns>The enriched hOCR document.</returns>
    public static string Inject(string hocr, string idKey, IEnumerable<HocrInjectionWord> words)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));

        if (string.IsNullOrWhiteSpace(idKey))
            throw new ArgumentException("An id key is required.", nameof(idKey));

        if (words == null)
            throw new ArgumentNullException(nameof(words));

        using var input = new StringReader(hocr);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });

        var document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        var page = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "div" &&
            ((string?)element.Attribute("class"))?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("ocr_page") == true)
            ?? throw new FormatException("The hOCR document does not contain an ocr_page element.");

        var ns = page.Name.Namespace;
        var existingIds = new HashSet<string>(document.Descendants().Attributes("id").Select(attribute => attribute.Value));
        var prefixes = new[] { $"block_{idKey}_", $"par_{idKey}_", $"line_{idKey}_", $"word_{idKey}_" };
        var index = 0;

        foreach (var word in words)
        {
            if (word == null)
                throw new ArgumentException("A word collection cannot contain null entries.", nameof(words));

            string id;

            do { id = (index++).ToString(CultureInfo.InvariantCulture); }
            while (prefixes.Any(prefix => existingIds.Contains(prefix + id)));

            var bbox = string.Format(CultureInfo.InvariantCulture, "bbox {0} {1} {2} {3}", word.Left, word.Top, word.Right, word.Bottom);
            var wordElement = new XElement(ns + "span", new XAttribute("class", "ocrx_word"), new XAttribute("id", prefixes[3] + id),
                new XAttribute("title", bbox + "; x_wconf " + word.Confidence.ToString(CultureInfo.InvariantCulture)));

            if (word.Attributes != null)
                foreach (var attribute in word.Attributes)
                    wordElement.SetAttributeValue(attribute.Key, attribute.Value);

            wordElement.Add(word.Text);

            page.Add(new XElement(ns + "div", new XAttribute("class", "ocr_carea"), new XAttribute("id", prefixes[0] + id), new XAttribute("title", bbox),
                new XElement(ns + "p", new XAttribute("class", "ocr_par"), new XAttribute("id", prefixes[1] + id), new XAttribute("title", bbox),
                    new XElement(ns + "span", new XAttribute("class", "ocr_line"), new XAttribute("id", prefixes[2] + id), new XAttribute("title", bbox),
                        wordElement))));
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }
    #endregion
}