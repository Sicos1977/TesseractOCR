//
// HocrParser.cs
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
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace TesseractOCR.HOCR;

/// <summary>
///     Parses hOCR produced by Tesseract: the output of <c>Page.HOcrText</c> (XHTML, HTML or without header)
///     and the files of the hOCR renderer.
/// </summary>
public static class HocrParser
{
    #region Parse
    /// <summary>
    ///     Parses hOCR text.
    /// </summary>
    /// <exception cref="FormatException">The text is not well-formed hOCR.</exception>
    public static HocrDocument Parse(string hocr)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));

        // The native API returns only the page divs, without a single root element
        if (hocr.TrimStart().StartsWith("<div", StringComparison.Ordinal))
            hocr = "<body>" + hocr + "</body>";

        XDocument document;

        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, CheckCharacters = false };
            using var input = new StringReader(hocr);
            using var reader = XmlReader.Create(input, settings);
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException exception)
        {
            throw new FormatException("The hOCR document is not well-formed.", exception);
        }

        var pages = document.Descendants().Where(element => HasClass(element, "ocr_page")).Select(ParsePage).ToList();

        if (pages.Count == 0)
            throw new FormatException("The hOCR document does not contain an ocr_page element.");

        var title = document.Descendants().FirstOrDefault(element => element.Name.LocalName == "title")?.Value ?? string.Empty;
        var capabilities = ReadMeta(document, "ocr-capabilities")?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];

        return new HocrDocument(title, ReadMeta(document, "ocr-system"), capabilities, pages);
    }

    /// <summary>
    ///     Parses a UTF-8 hOCR stream, which remains open.
    /// </summary>
    public static HocrDocument Parse(Stream stream)
    {
        if (stream == null)
            throw new ArgumentNullException(nameof(stream));

        using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096, true);
        return Parse(reader.ReadToEnd());
    }
    #endregion

    #region ParseFile
    /// <summary>
    ///     Parses an hOCR file.
    /// </summary>
    public static HocrDocument ParseFile(string fileName)
    {
        return Parse(File.ReadAllText(fileName, Encoding.UTF8));
    }
    #endregion

    #region ReadMeta
    /// <summary>
    ///     Returns the content of a meta element, or null.
    /// </summary>
    private static string? ReadMeta(XDocument document, string name)
    {
        return (string?)document.Descendants()
            .FirstOrDefault(element => element.Name.LocalName == "meta" && (string?)element.Attribute("name") == name)?.Attribute("content");
    }
    #endregion

    #region ParsePage
    /// <summary>
    ///     Parses a page and verifies that no word was lost.
    /// </summary>
    private static HocrPage ParsePage(XElement element)
    {
        var page = Fill(new HocrPage(), element);
        page.PageNumber = ReadInteger(page, "ppageno", 0) ?? 0;
        page.HorizontalResolution = ReadInteger(page, "scan_res", 0);
        page.VerticalResolution = ReadInteger(page, "scan_res", 1);

        if (page.Properties.TryGetValue("image", out var image))
        {
            image = image.Length > 1 && image[0] == '"' && image[image.Length - 1] == '"' ? image.Substring(1, image.Length - 2) : image;
            page.ImageName = image == "unknown" ? null : image;
        }

        page.Blocks =
        [
            .. element.Descendants()
                .Where(child => HasClass(child, "ocr_carea") || HasClass(child, "ocr_photo") ||
                                HasClass(child, "ocr_separator"))
                .Select(ParseBlock)
        ];

        if (page.Words.Count() != element.Descendants().Count(IsWord))
            throw new FormatException("The hOCR page contains words outside the block, paragraph and line structure.");

        return page;
    }
    #endregion

    #region ParseBlock
    /// <summary>
    ///     Parses a text area, image or separator.
    /// </summary>
    private static HocrBlock ParseBlock(XElement element)
    {
        var block = Fill(new HocrBlock(), element);
        block.Type = HasClass(element, "ocr_photo") ? HocrBlockType.Photo
            : HasClass(element, "ocr_separator") ? HocrBlockType.Separator
            : HocrBlockType.Text;
        block.Paragraphs = [.. element.Descendants().Where(child => HasClass(child, "ocr_par")).Select(ParseParagraph)];
        return block;
    }
    #endregion

    #region ParseParagraph
    /// <summary>
    ///     Parses a paragraph.
    /// </summary>
    private static HocrParagraph ParseParagraph(XElement element)
    {
        var paragraph = Fill(new HocrParagraph(), element);
        paragraph.Language = (string?)element.Attribute("lang");
        paragraph.Direction = ReadDirection(element, HocrTextDirection.LeftToRight);
        paragraph.Lines =
        [
            .. element.Descendants().Where(child => GetLineType(child) != null)
                .Select(child => ParseLine(child, paragraph))
        ];
        return paragraph;
    }
    #endregion

    #region ParseLine
    /// <summary>
    ///     Parses a text line.
    /// </summary>
    private static HocrLine ParseLine(XElement element, HocrParagraph paragraph)
    {
        var line = Fill(new HocrLine(), element);
        line.Type = GetLineType(element)!.Value;
        line.TextAngle = ReadNumber(line, "textangle", 0);
        line.XSize = ReadNumber(line, "x_size", 0);
        line.XDescenders = ReadNumber(line, "x_descenders", 0);
        line.XAscenders = ReadNumber(line, "x_ascenders", 0);

        if (ReadNumber(line, "baseline", 0) is { } slope && ReadNumber(line, "baseline", 1) is { } offset)
            line.Baseline = new HocrBaseline(slope, offset);

        line.Words = [.. element.Descendants().Where(IsWord).Select(child => ParseWord(child, paragraph))];
        return line;
    }
    #endregion

    #region ParseWord
    /// <summary>
    ///     Parses a word, including optional character boxes and LSTM alternatives.
    /// </summary>
    private static HocrWord ParseWord(XElement element, HocrParagraph paragraph)
    {
        var text = new StringBuilder();
        var symbols = new List<HocrSymbol>();
        var groups = new List<HocrChoiceGroup>();
        ReadWordContent(element, text, symbols, groups);

        var word = Fill(new HocrWord(text.ToString().Trim()), element);
        word.Confidence = ReadNumber(word, "x_wconf", 0);
        word.FontName = word.Properties.TryGetValue("x_font", out var font) ? font : null;
        word.FontSize = ReadInteger(word, "x_fsize", 0);
        word.Language = (string?)element.Attribute("lang") ?? paragraph.Language;
        word.Direction = ReadDirection(element, paragraph.Direction);
        word.IsBold = element.Descendants().Any(child => child.Name.LocalName == "strong");
        word.IsItalic = element.Descendants().Any(child => child.Name.LocalName == "em");
        word.IsUnderlined = element.Descendants().Any(child => child.Name.LocalName == "u");
        word.Symbols = symbols;
        word.ChoiceGroups = groups;
        return word;
    }
    #endregion

    #region ReadWordContent
    /// <summary>
    ///     Separates the text of a word from the character boxes and alternatives nested in it.
    /// </summary>
    private static void ReadWordContent(XElement element, StringBuilder text, List<HocrSymbol> symbols, List<HocrChoiceGroup> groups)
    {
        var nested = element.Elements().Any();

        foreach (var node in element.Nodes())
        {
            if (node is XText value)
            {
                // Whitespace around nested elements is indentation, not text
                text.Append(nested ? value.Value.Trim() : value.Value);
                continue;
            }

            if (node is not XElement child)
                continue;

            var id = (string?)child.Attribute("id") ?? string.Empty;

            if (HasClass(child, "ocr_symbol") || (HasClass(child, "ocrx_cinfo") && id.StartsWith("lstm_choices_", StringComparison.Ordinal)))
            {
                var steps = HasClass(child, "ocr_symbol") ? child.Elements() : [child];
                var group = new HocrChoiceGroup(id, [.. steps.Select(ParseChoices)]);
                groups.Add(group);

                if (symbols.Count > 0)
                    symbols[symbols.Count - 1].Choices = group;
            }
            else if (HasClass(child, "ocrx_cinfo"))
            {
                var symbol = Fill(new HocrSymbol(child.Value), child);
                symbol.Confidence = ReadNumber(symbol, "x_conf", 0) ?? 0;
                symbols.Add(symbol);
                text.Append(child.Value);
            }
            else
                ReadWordContent(child, text, symbols, groups);
        }
    }
    #endregion

    #region ParseChoices
    /// <summary>
    ///     Parses the alternatives of one timestep.
    /// </summary>
    private static IReadOnlyList<HocrChoice> ParseChoices(XElement step)
    {
        return
        [
            .. step.Elements().Select(choice => new HocrChoice((string?)choice.Attribute("id") ?? string.Empty,
                choice.Value,
                ParseNumber(ParseTitle((string?)choice.Attribute("title")), "x_confs", 0) ?? 0))
        ];
    }
    #endregion

    #region Fill
    /// <summary>
    ///     Fills the properties shared by all elements.
    /// </summary>
    private static T Fill<T>(T target, XElement element) where T : HocrElement
    {
        target.Id = (string?)element.Attribute("id") ?? string.Empty;
        target.ClassName = (string?)element.Attribute("class") ?? string.Empty;
        target.Attributes = element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration)
            .GroupBy(attribute => attribute.Name.LocalName).ToDictionary(group => group.Key, group => group.First().Value);
        target.Properties = ParseTitle((string?)element.Attribute("title"));

        var boxName = target.Properties.ContainsKey("x_bboxes") ? "x_bboxes" : "bbox";

        if (ReadInteger(target, boxName, 0) is { } x1 && ReadInteger(target, boxName, 1) is { } y1 &&
            ReadInteger(target, boxName, 2) is { } x2 && ReadInteger(target, boxName, 3) is { } y2)
            target.BoundingBox = HocrRect.FromCoords(x1, y1, x2, y2);

        return target;
    }
    #endregion

    #region ParseTitle
    /// <summary>
    ///     Splits a title attribute into properties. The image name is quoted and may contain semicolons.
    /// </summary>
    private static Dictionary<string, string> ParseTitle(string? title)
    {
        var properties = new Dictionary<string, string>();

        if (title == null)
            return properties;

        if (title.StartsWith("image \"", StringComparison.Ordinal))
        {
            var end = title.LastIndexOf("\"; bbox ", StringComparison.Ordinal);

            if (end < 0 && title.EndsWith("\"", StringComparison.Ordinal))
                end = title.Length - 1;

            if (end >= 6)
            {
                properties["image"] = title.Substring(6, end - 5);
                title = title.Substring(end + 1);
            }
        }

        foreach (var property in title.Split(';'))
        {
            var value = property.Trim();

            if (value.Length == 0)
                continue;

            var space = value.IndexOf(' ');
            properties[space < 0 ? value : value.Substring(0, space)] = space < 0 ? string.Empty : value.Substring(space + 1).Trim();
        }

        return properties;
    }
    #endregion

    #region ParseNumber
    /// <summary>
    ///     Returns one number of a property, or null.
    /// </summary>
    private static float? ParseNumber(IReadOnlyDictionary<string, string> properties, string name, int index)
    {
        if (!properties.TryGetValue(name, out var value))
            return null;

        var parts = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return index < parts.Length && float.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
    #endregion

    #region ReadNumber
    /// <summary>
    ///     Returns one number of an element property, or null.
    /// </summary>
    private static float? ReadNumber(HocrElement element, string name, int index) => ParseNumber(element.Properties, name, index);
    #endregion

    #region ReadInteger
    /// <summary>
    ///     Returns one integer of an element property, or null.
    /// </summary>
    private static int? ReadInteger(HocrElement element, string name, int index) => (int?)ReadNumber(element, name, index);
    #endregion

    #region ReadDirection
    /// <summary>
    ///     Reads the dir attribute.
    /// </summary>
    private static HocrTextDirection ReadDirection(XElement element, HocrTextDirection fallback)
    {
        return (string?)element.Attribute("dir") switch
        {
            "rtl" => HocrTextDirection.RightToLeft,
            "ltr" => HocrTextDirection.LeftToRight,
            _ => fallback
        };
    }
    #endregion

    #region GetLineType
    /// <summary>
    ///     Returns the line type of an element, or null when it is not a line.
    /// </summary>
    private static HocrLineType? GetLineType(XElement element)
    {
        if (HasClass(element, "ocr_line"))
            return HocrLineType.Line;

        if (HasClass(element, "ocr_header"))
            return HocrLineType.Header;

        if (HasClass(element, "ocr_textfloat"))
            return HocrLineType.TextFloat;

        return HasClass(element, "ocr_caption") ? HocrLineType.Caption : null;
    }
    #endregion

    #region IsWord
    /// <summary>
    ///     Tests whether an element is a word.
    /// </summary>
    private static bool IsWord(XElement element) => HasClass(element, "ocrx_word");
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
}