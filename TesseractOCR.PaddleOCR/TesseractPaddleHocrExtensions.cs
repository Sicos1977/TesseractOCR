//
// TesseractPaddleHocrExtensions.cs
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

using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SkiaSharp;
using TesseractOCR.HOCR;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Provides a Tesseract-first hOCR fallback using PaddleOCR word recognition.
/// </summary>
public static class TesseractPaddleHocrExtensions
{
    #region Fields
    /// <summary>
    ///     The minimum intersection, relative to the smaller box, for two boxes to be the same text.
    ///     Lower values are treated as neighbouring lines touching each other.
    /// </summary>
    private const double MinimumOverlap = 0.25;
    #endregion

    #region ReplaceUncertainWords
    /// <summary>
    ///     Replaces words on low-confidence Tesseract lines with PaddleOCR word boxes and adds the text lines
    ///     that Tesseract missed.
    /// </summary>
    /// <param name="paddleOcr">An initialized, reusable PaddleOCR recognizer.</param>
    /// <param name="image">The original page image in the same pixel coordinates as the Tesseract hOCR.</param>
    /// <param name="tesseractHocr">The hOCR produced from that image by Tesseract.</param>
    /// <param name="confidenceThreshold">The minimum width-weighted mean Tesseract word confidence for a line, from 0 to 1.</param>
    /// <param name="options">Optional PaddleOCR settings. Word boxes are enabled by this method.</param>
    /// <param name="cancellationToken">A token used to cancel PaddleOCR inference.</param>
    /// <returns>Well-formed hOCR in which confident Tesseract lines are preserved.</returns>
    /// <remarks>
    ///     No handwriting-versus-print classification is performed. Lines are selected solely by their
    ///     Tesseract word confidence; confident lines are preserved. PaddleOCR lines that do not overlap a
    ///     confident line are added, also when Tesseract found no text at all. When the source is a Tesseract
    ///     <c>Pix</c> image, callers can obtain the bitmap with <c>TesseractOCR.SkiaSharp</c>'s
    ///     <c>ToSKBitmap()</c> extension and pass that bitmap here. This assembly intentionally has no
    ///     source dependency on the Tesseract engine, Pix, or handwriting projects.
    /// </remarks>
    /// <exception cref="FormatException">The supplied hOCR is malformed or lacks required geometry/confidence.</exception>
    /// <exception cref="InvalidOperationException">PaddleOCR did not return valid word boxes.</exception>
    public static string ReplaceUncertainWords(this RapidOcr paddleOcr, SKBitmap image, string tesseractHocr,
        float confidenceThreshold = 0.8f, RapidOcrOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(paddleOcr);
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(tesseractHocr);

        if (!float.IsFinite(confidenceThreshold) || confidenceThreshold is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(confidenceThreshold), "Confidence threshold must be between 0 and 1.");

        HocrParser.Parse(tesseractHocr);
        var document = Load(tesseractHocr);
        var pages = document.Descendants().Where(element => HasClass(element, "ocr_page")).ToList();

        if (pages.Count != 1)
            throw new FormatException("Tesseract/PaddleOCR fallback requires hOCR for exactly one page.");

        var page = pages[0];
        var pageBounds = ReadBounds(page) ?? throw new FormatException("The hOCR page does not contain a valid bbox.");

        if (pageBounds.Left != 0 || pageBounds.Top != 0 || pageBounds.Right != image.Width || pageBounds.Bottom != image.Height)
            throw new ArgumentException("The image dimensions must match the hOCR page bbox, whose origin must be (0, 0).", nameof(image));

        var lines = ReadLines(page, confidenceThreshold);
        var requestedOptions = options ?? RapidOcrOptions.Default;
        var effectiveOptions = requestedOptions with { ReturnWordBox = true, ReturnSingleCharBox = false };
        var result = paddleOcr.Detect(image, effectiveOptions, cancellationToken);
        var replacements = new List<(LineInfo Line, FallbackWord Word)>();
        var missedLines = new List<List<FallbackWord>>();

        foreach (var fallbackLine in ReadFallbackLines(result))
        {
            var unmatched = new List<FallbackWord>();

            foreach (var word in fallbackLine)
            {
                var match = lines
                    .Select(line => (Line: line, Overlap: OverlapRatio(word.Bounds, line.Bounds)))
                    .Where(item => item.Overlap >= MinimumOverlap)
                    .OrderByDescending(item => item.Overlap)
                    .FirstOrDefault();

                if (match.Line == null)
                    unmatched.Add(word);
                else if (match.Line.IsUncertain)
                    replacements.Add((match.Line, word));
            }

            if (unmatched.Count == 0)
                continue;

            var fallbackBounds = Union(fallbackLine.Select(word => word.Bounds));

            if (!lines.Any(line => !line.IsUncertain && OverlapRatio(fallbackBounds, line.Bounds) >= MinimumOverlap))
                missedLines.Add(unmatched);
        }

        if (replacements.Count == 0 && missedLines.Count == 0)
            return tesseractHocr;

        var usedIds = new HashSet<string>(document.Descendants().Attributes("id").Select(attribute => attribute.Value), StringComparer.Ordinal);
        var nextId = 1;

        foreach (var lineGroup in replacements.GroupBy(item => item.Line))
        {
            var additions = lineGroup.Select(item => item.Word).ToList();

            foreach (var oldWord in lineGroup.Key.Words)
            {
                var oldBounds = ReadBounds(oldWord)!;

                if (additions.Any(word => Intersects(oldBounds, word.Bounds)))
                    oldWord.Remove();
            }

            foreach (var fallbackWord in additions.OrderBy(word => word.Bounds.Left).ThenBy(word => word.Bounds.Top))
            {
                var replacement = CreateWord(lineGroup.Key.Element.Name.Namespace, fallbackWord, NextId(usedIds, "word", ref nextId));
                var nextWord = lineGroup.Key.Element.Descendants()
                    .Where(element => HasClass(element, "ocrx_word"))
                    .Select(element => (Element: element, Bounds: ReadBounds(element)))
                    .Where(item => item.Bounds != null && item.Bounds.Left > fallbackWord.Bounds.Left)
                    .OrderBy(item => item.Bounds!.Left)
                    .FirstOrDefault();

                if (nextWord.Element != null)
                    nextWord.Element.AddBeforeSelf(replacement);
                else
                    lineGroup.Key.Element.Add(replacement);
            }
        }

        foreach (var missedLine in missedLines)
            page.Add(CreateArea(page.Name.Namespace, missedLine, usedIds, ref nextId));

        var hocr = document.ToString(SaveOptions.DisableFormatting);
        HocrParser.Parse(hocr);
        return hocr;
    }
    #endregion

    #region Load
    /// <summary>
    ///     Loads hOCR XML without resolving external resources.
    /// </summary>
    private static XDocument Load(string hocr)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, CheckCharacters = false };
        using var input = new StringReader(hocr);
        using var reader = XmlReader.Create(input, settings);

        try
        {
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            throw new FormatException("The hOCR document is not well-formed.", exception);
        }
    }
    #endregion

    #region ReadLines
    /// <summary>
    ///     Reads the Tesseract lines that contain text and determines which of them are uncertain.
    /// </summary>
    private static List<LineInfo> ReadLines(XElement page, float confidenceThreshold)
    {
        var lines = new List<LineInfo>();

        foreach (var line in page.Descendants().Where(IsLine))
        {
            var words = line.Descendants()
                .Where(element => HasClass(element, "ocrx_word") && !string.IsNullOrWhiteSpace(element.Value))
                .ToList();

            if (words.Count == 0)
                continue;

            var confidenceTotal = 0d;
            var widthTotal = 0d;

            foreach (var word in words)
            {
                var bounds = ReadBounds(word) ?? throw new FormatException("An hOCR word does not contain a valid bbox.");
                var width = Math.Max(1, bounds.Right - bounds.Left);
                confidenceTotal += ReadConfidence(word) * width;
                widthTotal += width;
            }

            var lineBounds = ReadBounds(line) ?? throw new FormatException("An hOCR line does not contain a valid bbox.");
            lines.Add(new LineInfo(line, lineBounds, words, confidenceTotal / widthTotal < confidenceThreshold * 100));
        }

        return lines;
    }
    #endregion

    #region IsLine
    /// <summary>
    ///     Tests whether an element is one of the Tesseract line types.
    /// </summary>
    private static bool IsLine(XElement element) =>
        HasClass(element, "ocr_line") || HasClass(element, "ocr_header") ||
        HasClass(element, "ocr_textfloat") || HasClass(element, "ocr_caption");
    #endregion

    #region CreateArea
    /// <summary>
    ///     Creates a text area with one paragraph and line for text that Tesseract missed.
    /// </summary>
    private static XElement CreateArea(XNamespace ns, List<FallbackWord> words, HashSet<string> usedIds, ref int nextId)
    {
        var bounds = Union(words.Select(word => word.Bounds));
        var title = FormattableString.Invariant($"bbox {bounds.Left} {bounds.Top} {bounds.Right} {bounds.Bottom}");
        var line = new XElement(ns + "span", new XAttribute("class", "ocr_line"),
            new XAttribute("id", NextId(usedIds, "line", ref nextId)), new XAttribute("title", title));

        foreach (var word in words)
            line.Add(CreateWord(ns, word, NextId(usedIds, "word", ref nextId)));

        return new XElement(ns + "div", new XAttribute("class", "ocr_carea"),
            new XAttribute("id", NextId(usedIds, "block", ref nextId)), new XAttribute("title", title),
            new XElement(ns + "p", new XAttribute("class", "ocr_par"),
                new XAttribute("id", NextId(usedIds, "par", ref nextId)), new XAttribute("title", title), line));
    }
    #endregion

    #region CreateWord
    /// <summary>
    ///     Creates an hOCR word for a PaddleOCR result.
    /// </summary>
    private static XElement CreateWord(XNamespace ns, FallbackWord word, string id)
    {
        var bounds = word.Bounds;
        var confidence = (word.Score * 100).ToString("0.##", CultureInfo.InvariantCulture);
        return new XElement(ns + "span", new XAttribute("class", "ocrx_word"), new XAttribute("id", id),
            new XAttribute("title", FormattableString.Invariant(
                $"bbox {bounds.Left} {bounds.Top} {bounds.Right} {bounds.Bottom}; x_wconf {confidence}")),
            new XAttribute("data-ocr-source", "PaddleOCR"), word.Text);
    }
    #endregion

    #region Union
    /// <summary>
    ///     Returns the box that encloses all boxes.
    /// </summary>
    private static Bounds Union(IEnumerable<Bounds> boxes)
    {
        var list = boxes.ToList();
        return new Bounds(list.Min(box => box.Left), list.Min(box => box.Top),
            list.Max(box => box.Right), list.Max(box => box.Bottom));
    }
    #endregion

    #region ReadFallbackLines
    /// <summary>
    ///     Validates PaddleOCR's word-level results, grouped per detected text line.
    /// </summary>
    private static List<List<FallbackWord>> ReadFallbackLines(OcrResult result)
    {
        var lines = new List<List<FallbackWord>>();

        foreach (var block in result.TextBlocks)
        {
            if (string.IsNullOrWhiteSpace(block.Text))
                continue;

            if (block.WordResults is not { Count: > 0 })
                throw new InvalidOperationException("PaddleOCR returned recognized text without word boxes. Word-box output is required for hOCR fallback.");

            var words = new List<FallbackWord>();

            foreach (var word in block.WordResults)
            {
                if (string.IsNullOrWhiteSpace(word.Text))
                    continue;

                if (!float.IsFinite(word.Score) || word.Score is < 0 or > 1)
                    throw new InvalidOperationException("PaddleOCR returned a word confidence outside the range 0 to 1.");

                var bounds = GetBounds(word.BoxPoints);
                if (bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top)
                    throw new InvalidOperationException("PaddleOCR returned a word box with no area.");

                words.Add(new FallbackWord(word.Text, word.Score, bounds));
            }

            if (words.Count > 0)
                lines.Add(words);
        }

        return lines;
    }
    #endregion

    #region GetBounds
    /// <summary>
    ///     Returns the axis-aligned bounds of PaddleOCR's word polygon.
    /// </summary>
    private static Bounds GetBounds(IReadOnlyList<SKPointI> points)
    {
        if (points == null || points.Count == 0)
            throw new InvalidOperationException("PaddleOCR returned a word without polygon points.");

        return new Bounds(points.Min(point => point.X), points.Min(point => point.Y),
            points.Max(point => point.X), points.Max(point => point.Y));
    }
    #endregion

    #region ReadBounds
    /// <summary>
    ///     Reads an hOCR bbox property, returning null when it is absent or invalid.
    /// </summary>
    private static Bounds? ReadBounds(XElement element)
    {
        foreach (var property in ((string?)element.Attribute("title") ?? string.Empty).Split(';'))
        {
            var parts = property.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 5 || parts[0] != "bbox")
                continue;

            var values = new int[4];
            for (var index = 0; index < values.Length; index++)
                if (!int.TryParse(parts[index + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[index]))
                    return null;

            if (values[2] <= values[0] || values[3] <= values[1])
                return null;

            return new Bounds(values[0], values[1], values[2], values[3]);
        }

        return null;
    }
    #endregion

    #region ReadConfidence
    /// <summary>
    ///     Reads a Tesseract x_wconf score from its hOCR title.
    /// </summary>
    private static float ReadConfidence(XElement element)
    {
        foreach (var property in ((string?)element.Attribute("title") ?? string.Empty).Split(';'))
        {
            var parts = property.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || parts[0] != "x_wconf")
                continue;

            if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var confidence) ||
                !float.IsFinite(confidence) || confidence is < 0 or > 100)
                throw new FormatException("An hOCR x_wconf value is not a valid number from 0 to 100.");

            return confidence;
        }

        throw new FormatException("An hOCR word does not contain an x_wconf confidence value.");
    }
    #endregion

    #region OverlapRatio
    /// <summary>
    ///     Calculates the intersection as a ratio of the smaller bounding box area.
    /// </summary>
    private static double OverlapRatio(Bounds first, Bounds second)
    {
        var width = Math.Max(0, Math.Min(first.Right, second.Right) - Math.Max(first.Left, second.Left));
        var height = Math.Max(0, Math.Min(first.Bottom, second.Bottom) - Math.Max(first.Top, second.Top));
        var intersection = (double)width * height;

        if (intersection <= 0)
            return 0;

        var firstArea = (double)(first.Right - first.Left) * (first.Bottom - first.Top);
        var secondArea = (double)(second.Right - second.Left) * (second.Bottom - second.Top);
        return intersection / Math.Min(firstArea, secondArea);
    }
    #endregion

    #region Intersects
    /// <summary>
    ///     Tests whether two word boxes have a positive-area intersection.
    /// </summary>
    private static bool Intersects(Bounds first, Bounds second) =>
        Math.Min(first.Right, second.Right) > Math.Max(first.Left, second.Left) &&
        Math.Min(first.Bottom, second.Bottom) > Math.Max(first.Top, second.Top);
    #endregion

    #region NextId
    /// <summary>
    ///     Creates a collision-free ID for an added element.</summary>
    private static string NextId(HashSet<string> usedIds, string kind, ref int index)
    {
        string id;
        do
        {
            id = "paddle_" + kind + "_" + (index++).ToString(CultureInfo.InvariantCulture);
        } while (!usedIds.Add(id));

        return id;
    }
    #endregion

    #region HasClass
    /// <summary>
    ///     Tests whether an element has a class token.</summary>
    private static bool HasClass(XElement element, string className) =>
        ((string?)element.Attribute("class"))?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(className) == true;
    #endregion

    #region LineInfo
    /// <summary>
    ///     Stores an hOCR line, its words and whether Tesseract is uncertain about it.</summary>
    private sealed record LineInfo(XElement Element, Bounds Bounds, List<XElement> Words, bool IsUncertain);
    #endregion

    #region FallbackWord
    /// <summary>
    ///     Stores a validated PaddleOCR word, confidence, and pixel bounds.</summary>
    private sealed record FallbackWord(string Text, float Score, Bounds Bounds);
    #endregion

    #region Bounds
    /// <summary>
    ///     Represents an axis-aligned box in page pixel coordinates.</summary>
    private sealed record Bounds(int Left, int Top, int Right, int Bottom);
    #endregion
}