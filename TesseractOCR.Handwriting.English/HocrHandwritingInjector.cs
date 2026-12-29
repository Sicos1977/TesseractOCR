//
// HocrHandwritingInjector.cs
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

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Injects handwriting zones into a Tesseract hOCR document.
/// </summary>
public sealed class HocrHandwritingInjector
{
    #region Fields
    /// <summary>
    ///     The id prefixes of the injected elements.
    /// </summary>
    private static readonly string[] Prefixes = ["block_hw_", "par_hw_", "line_hw_", "word_hw_"];
    #endregion

    #region Inject
    /// <summary>
    ///     Adds one block per handwriting line, marked with data-handwriting="true".
    /// </summary>
    /// <param name="hocr">The hOCR document.</param>
    /// <param name="handwriting">The recognized lines.</param>
    /// <param name="replaceOverlappingWords">Removes existing words whose center lies in a handwriting zone.</param>
    public string Inject(string hocr, IEnumerable<HandwritingResult> handwriting, bool replaceOverlappingWords = false)
    {
        if (handwriting == null)
            throw new ArgumentNullException(nameof(handwriting));

        var results = handwriting.ToList();

        if (results.Any(result => result == null))
            throw new ArgumentException("A handwriting collection cannot contain null entries.", nameof(handwriting));

        var document = Load(hocr);
        var page = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "div" && HasClass(element, "ocr_page"))
            ?? throw new FormatException("The hOCR document does not contain an ocr_page element.");

        if (replaceOverlappingWords)
            RemoveWords(page, results);

        var ns = page.Name.Namespace;
        var existingIds = new HashSet<string>(document.Descendants().Attributes("id").Select(attribute => attribute.Value));
        var index = 0;

        foreach (var result in results)
        {
            string id;

            do { id = (index++).ToString(CultureInfo.InvariantCulture); }

            while (Prefixes.Any(prefix => existingIds.Contains(prefix + id)));

            var box = result.BoundingBox;
            var bbox = string.Format(CultureInfo.InvariantCulture, "bbox {0} {1} {2} {3}", box.X1, box.Y1, box.X2, box.Y2);
            var confidence = ((int)Math.Round(result.Confidence * 100)).ToString(CultureInfo.InvariantCulture);

            page.Add(new XElement(ns + "div", new XAttribute("class", "ocr_carea"), new XAttribute("id", Prefixes[0] + id), new XAttribute("title", bbox),
                new XElement(ns + "p", new XAttribute("class", "ocr_par"), new XAttribute("id", Prefixes[1] + id), new XAttribute("title", bbox),
                    new XElement(ns + "span", new XAttribute("class", "ocr_line"), new XAttribute("id", Prefixes[2] + id), new XAttribute("title", bbox),
                        new XElement(ns + "span", new XAttribute("class", "ocrx_word"), new XAttribute("id", Prefixes[3] + id),
                            new XAttribute("title", bbox + "; x_wconf " + confidence),
                            new XAttribute("data-handwriting", "true"), result.Text)))));
        }

        return document.ToString(SaveOptions.DisableFormatting);
    }
    #endregion

    #region ExcludePrintedText
    /// <summary>
    ///     Returns the lines for which the hOCR words inside their zone have a mean confidence below the threshold.
    /// </summary>
    internal static IReadOnlyList<HandwritingResult> ExcludePrintedText(string hocr, IEnumerable<HandwritingResult> handwriting, float threshold)
    {
        var words = Load(hocr).Descendants().Where(element => HasClass(element, "ocrx_word"))
            .Where(element => !string.IsNullOrWhiteSpace(element.Value))
            .Select(element => (Box: ReadProperty(element, "bbox", 4), Confidence: ReadProperty(element, "x_wconf", 1)))
            .Where(word => word is { Box: not null, Confidence: not null })
            .ToList();

        return handwriting.Where(result =>
        {
            var inside = words.Where(word => ContainsCenter(result.BoundingBox, word.Box!)).ToList();

            if (inside.Count == 0)
                return true;

            // Weighted by width so that small noise words do not dominate the line
            var totalWidth = inside.Sum(word => Math.Max(1, word.Box![2] - word.Box[0]));
            var confidence = inside.Sum(word => word.Confidence![0] * Math.Max(1, word.Box![2] - word.Box[0])) / totalWidth;
            return confidence < threshold * 100;
        }).ToList();
    }
    #endregion

    #region Load
    /// <summary>
    ///     Parses hOCR without resolving external resources.
    /// </summary>
    private static XDocument Load(string hocr)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));

        using var input = new StringReader(hocr);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }
    #endregion

    #region HasClass
    /// <summary>
    ///     Tests whether an element has the given class.
    /// </summary>
    private static bool HasClass(XElement element, string name)
    {
        return ((string?)element.Attribute("class"))?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(name) == true;
    }
    #endregion

    #region ReadProperty
    /// <summary>
    ///     Reads the numbers of a property in an hOCR title attribute, or null when absent.
    /// </summary>
    private static int[]? ReadProperty(XElement element, string name, int count)
    {
        foreach (var property in ((string?)element.Attribute("title") ?? string.Empty).Split(';'))
        {
            var parts = property.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != count + 1 || parts[0] != name)
                continue;

            var values = new int[count];

            for (var i = 0; i < count; i++)
                if (!int.TryParse(parts[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                    return null;

            return values;
        }

        return null;
    }
    #endregion

    #region ContainsCenter
    /// <summary>
    ///     Tests whether the center of an hOCR box lies inside a zone.
    /// </summary>
    private static bool ContainsCenter(Rect zone, int[] box)
    {
        var x = (box[0] + box[2]) / 2;
        var y = (box[1] + box[3]) / 2;
        return x >= zone.X1 && x < zone.X2 && y >= zone.Y1 && y < zone.Y2;
    }
    #endregion

    #region RemoveWords
    /// <summary>
    ///     Removes words covered by handwriting zones, including containers that become empty.
    /// </summary>
    private static void RemoveWords(XElement page, List<HandwritingResult> results)
    {
        var words = page.Descendants().Where(element => HasClass(element, "ocrx_word")).Where(element =>
        {
            var box = ReadProperty(element, "bbox", 4);
            return box != null && results.Any(result => ContainsCenter(result.BoundingBox, box));
        }).ToList();

        foreach (var word in words)
        {
            var parent = word.Parent;
            word.Remove();

            while (parent != null && parent != page && !parent.Elements().Any())
            {
                var next = parent.Parent;
                parent.Remove();
                parent = next;
            }
        }
    }
    #endregion
}