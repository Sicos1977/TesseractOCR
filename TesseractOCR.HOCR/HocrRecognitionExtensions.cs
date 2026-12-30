//
// HocrRecognitionExtensions.cs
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
using System.Globalization;
using System.Xml.Linq;

namespace TesseractOCR.HOCR;

/// <summary>
///     Converts engine-independent recognition results to hOCR.
/// </summary>
public static class HocrRecognitionExtensions
{
    #region ToHocr
    /// <summary>
    ///     Creates an hOCR document with one page and one text area per detected line.
    /// </summary>
    /// <param name="result">A recognition result with word boxes.</param>
    /// <param name="imageWidth">The original image width in pixels.</param>
    /// <param name="imageHeight">The original image height in pixels.</param>
    /// <returns>Well-formed hOCR XML.</returns>
    public static string ToHocr(this IHocrRecognitionResult result, int imageWidth, int imageHeight)
    {
        if (result == null)
            throw new ArgumentNullException(nameof(result));
        if (imageWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(imageWidth));
        if (imageHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(imageHeight));

        var page = new XElement("div", new XAttribute("class", "ocr_page"), new XAttribute("id", "page_1"),
            new XAttribute("title", FormattableString.Invariant($"bbox 0 0 {imageWidth} {imageHeight}; ppageno 0")));
        var lineIndex = 0;
        var wordIndex = 0;

        foreach (var block in result.Lines)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            var words = block.Words;
            if (words is not { Count: > 0 })
                throw new InvalidOperationException("Word boxes are required for hOCR.");

            var box = BoundingBox(block.Bounds);
            var id = ++lineIndex;
            var line = new XElement("span", new XAttribute("class", "ocr_line"),
                new XAttribute("id", $"line_1_{id}"), new XAttribute("title", box));

            foreach (var word in words)
            {
                var score = word.Score;
                if (float.IsNaN(score) || float.IsInfinity(score) || score < 0 || score > 1)
                    throw new InvalidOperationException("Word confidence must be a finite value between 0 and 1.");

                var confidence = (score * 100).ToString("0.##", CultureInfo.InvariantCulture);
                line.Add(new XElement("span", new XAttribute("class", "ocrx_word"),
                    new XAttribute("id", $"word_1_{++wordIndex}"),
                    new XAttribute("title", $"{BoundingBox(word.Bounds)}; x_wconf {confidence}"), word.Text));
            }

            page.Add(new XElement("div", new XAttribute("class", "ocr_carea"), new XAttribute("id", $"block_1_{id}"),
                new XAttribute("title", box), new XElement("p", new XAttribute("class", "ocr_par"),
                    new XAttribute("id", $"par_1_{id}"), new XAttribute("title", box), line)));
        }

        var document = new XDocument(new XElement("html",
            new XElement("head", new XElement("meta", new XAttribute("name", "ocr-system"), new XAttribute("content", result.OcrSystem)),
                new XElement("meta", new XAttribute("name", "ocr-capabilities"),
                    new XAttribute("content", "ocr_page ocr_carea ocr_par ocr_line ocrx_word"))),
            new XElement("body", page)));

        return document.ToString(SaveOptions.DisableFormatting);
    }
    #endregion

    #region GetHocrDocument
    /// <summary>
    ///     Returns the recognition result as a parsed hOCR document.
    /// </summary>
    /// <param name="result">A recognition result with word boxes.</param>
    /// <param name="imageWidth">The original image width in pixels.</param>
    /// <param name="imageHeight">The original image height in pixels.</param>
    public static HocrDocument GetHocrDocument(this IHocrRecognitionResult result, int imageWidth, int imageHeight) => HocrParser.Parse(result.ToHocr(imageWidth, imageHeight));
    #endregion

    #region BoundingBox
    /// <summary>
    ///     Formats axis-aligned pixel bounds as an hOCR bounding box.
    /// </summary>
    private static string BoundingBox(IHocrRectangle? bounds)
    {
        if (bounds == null)
            throw new InvalidOperationException("A detected text item must have bounds.");

        return FormattableString.Invariant($"bbox {bounds.Left} {bounds.Top} {bounds.Right} {bounds.Bottom}");
    }
    #endregion
}
