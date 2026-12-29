//
// HandwritingTests.cs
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
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

namespace TesseractOCR.Handwriting.English.Tests;

/// <summary>Tests handwriting recognition and hOCR representation.</summary>
[TestClass]
public sealed class HandwritingTests
{
    #region Fields
    /// <summary>
    ///     A page with a printed Arial line followed by a line in the Ink Free handwriting font.
    /// </summary>
    private static readonly string TestImage = Path.Combine(AppContext.BaseDirectory, "TestData", "handwriting.png");
    #endregion

    #region Recognize
    /// <summary>Tests that the embedded models find and read both lines with their zones.</summary>
    [TestMethod]
    public void RecognizeReturnsTextAndZones()
    {
        using var recognizer = new HandwritingRecognizer();
        using var image = Image.LoadFromFile(TestImage);
        var lines = recognizer.Recognize(image);

        Assert.AreEqual(2, lines.Count);
        Assert.AreEqual("Invoice number 12345", lines[0].Text);
        Assert.AreEqual("Please deliver on Friday", lines[1].Text);
        Assert.IsTrue(lines[1].BoundingBox.Y1 > 140 && lines[1].BoundingBox.Y2 < 260);
    }

    /// <summary>Tests recognition of a supplied zone that extends outside the image.</summary>
    [TestMethod]
    public void RecognizeReadsSuppliedZone()
    {
        using var recognizer = new HandwritingRecognizer();
        using var image = Image.LoadFromFile(TestImage);
        var lines = recognizer.Recognize(image, [new Rect(-10, 160, 600, 90), new Rect(5000, 0, 10, 10)]);

        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("Please deliver on Friday", lines[0].Text);
        Assert.AreEqual(0, lines[0].BoundingBox.X1);
    }
    #endregion

    #region LineMode
    /// <summary>Tests that a zone with two lines is split unless it is declared as a single line.</summary>
    [TestMethod]
    [DataRow(HandwritingLineMode.AutoDetect)]
    [DataRow(HandwritingLineMode.MultipleLines)]
    public void LineModeSplitsZoneWithTwoLines(HandwritingLineMode lineMode)
    {
        using var recognizer = new HandwritingRecognizer();
        using var image = Image.LoadFromFile(TestImage);
        var lines = recognizer.Recognize(image, [new Rect(0, 0, 1000, 300)], new HandwritingOptions { LineMode = lineMode });

        CollectionAssert.AreEqual(new[] { "Invoice number 12345", "Please deliver on Friday" }, lines.Select(line => line.Text).ToArray());
    }

    /// <summary>Tests that a small line in a large zone is narrowed to the detected line.</summary>
    [TestMethod]
    public void AutoDetectNarrowsLargeZoneWithOneLine()
    {
        using var recognizer = new HandwritingRecognizer();
        using var image = Image.LoadFromFile(TestImage);
        var lines = recognizer.Recognize(image, [new Rect(0, 100, 1000, 200)]);

        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("Please deliver on Friday", lines[0].Text);
        Assert.IsTrue(lines[0].BoundingBox.Height < 100);
    }

    /// <summary>Tests that single line mode reads the supplied zone or the whole image without detection.</summary>
    [TestMethod]
    public void SingleLineKeepsZone()
    {
        using var recognizer = new HandwritingRecognizer();
        using var image = Image.LoadFromFile(TestImage);
        var options = new HandwritingOptions { LineMode = HandwritingLineMode.SingleLine, ConfidenceThreshold = 0 };
        var zone = recognizer.Recognize(image, [new Rect(0, 160, 600, 90)], options).Single();

        Assert.AreEqual("Please deliver on Friday", zone.Text);
        Assert.AreEqual(160, zone.BoundingBox.Y1);
        Assert.AreEqual(90, zone.BoundingBox.Height);
        Assert.IsTrue(recognizer.Recognize(image, options).All(line => line.BoundingBox.Height == image.Height));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => recognizer.Recognize(image, new HandwritingOptions { LineMode = (HandwritingLineMode)42 }));
    }
    #endregion

    #region ProcessWithHandwriting
    /// <summary>Tests that every line replaces the Tesseract words when the print filter is disabled.</summary>
    [TestMethod]
    public void ProcessWithHandwritingInjectsZones()
    {
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        using var image = Image.LoadFromFile(TestImage);
        var result = engine.ProcessWithHandwriting(image, options: new HandwritingOptions { PrintedTextConfidenceThreshold = null });
        var words = XDocument.Parse(result.Hocr).Descendants().Where(e => (string?)e.Attribute("class") == "ocrx_word").ToArray();

        Assert.AreEqual(2, result.Handwriting.Count);
        CollectionAssert.AreEqual(result.Handwriting.Select(line => line.Text).ToArray(), words.Select(word => word.Value).ToArray());
        var parsed = result.GetHocrDocument();
        CollectionAssert.AreEqual(result.Handwriting.Select(line => line.Text).ToArray(), parsed.Words.Select(word => word.Text).ToArray());
        Assert.IsTrue(parsed.Words.All(word => word.Attributes["data-handwriting"] == "true" && word.BoundingBox != null));
        var direct = engine.GetHocrDocumentWithHandwriting(image, out var detected, options: new HandwritingOptions { PrintedTextConfidenceThreshold = null });
        CollectionAssert.AreEqual(detected.Select(line => line.Text).ToArray(), direct.Words.Select(word => word.Text).ToArray());
    }
    #endregion

    #region ExcludePrintedText
    /// <summary>Tests that confidently read lines are treated as print.</summary>
    [TestMethod]
    public void ExcludePrintedTextKeepsUncertainAndUnreadLines()
    {
        const string hocr = "<div class=\"ocr_page\"><span class=\"ocrx_word\" title=\"bbox 0 0 10 10; x_wconf 95\">print</span>" +
                            "<span class=\"ocrx_word\" title=\"bbox 0 20 10 30; x_wconf 30\">scrawl</span></div>";
        HandwritingResult[] lines =
        [
            new("print", 0.9f, new Rect(0, 0, 10, 10)),
            new("uncertain", 0.9f, new Rect(0, 20, 10, 10)),
            new("unread", 0.9f, new Rect(0, 40, 10, 10))
        ];

        var result = HocrHandwritingInjector.ExcludePrintedText(hocr, lines, 0.8f);

        CollectionAssert.AreEqual(new[] { "uncertain", "unread" }, result.Select(line => line.Text).ToArray());
    }
    #endregion

    #region Inject
    /// <summary>Tests zones, escaping, unique ids and removal of replaced words.</summary>
    [TestMethod]
    public void InjectReplacesOverlappingWords()
    {
        const string hocr = "<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><div class=\"ocr_page\">" +
                            "<div class=\"ocr_carea\"><span class=\"ocrx_word\" id=\"word_hw_0\" title=\"bbox 12 22 20 30; x_wconf 10\">junk</span></div>" +
                            "<span class=\"ocrx_word\" title=\"bbox 100 100 120 110; x_wconf 90\">keep</span></div></body></html>";
        var lines = new[] { new HandwritingResult("a < b", 0.83f, new Rect(10, 20, 30, 16)) };

        var document = XDocument.Parse(new HocrHandwritingInjector().Inject(hocr, lines, true));
        var words = document.Descendants().Where(e => (string?)e.Attribute("class") == "ocrx_word").ToArray();

        Assert.AreEqual(2, words.Length);
        Assert.AreEqual("keep", words[0].Value);
        Assert.AreEqual("a < b", words[1].Value);
        Assert.AreEqual("true", (string?)words[1].Attribute("data-handwriting"));
        Assert.AreEqual("bbox 10 20 40 36; x_wconf 83", (string?)words[1].Attribute("title"));
        Assert.AreEqual(1, document.Descendants().Count(e => (string?)e.Attribute("class") == "ocr_carea"));
        Assert.ThrowsExactly<FormatException>(() => new HocrHandwritingInjector().Inject("<div />", lines));
    }
    #endregion

    #region DecodeText
    /// <summary>Tests CTC blank and repeat collapsing.</summary>
    [TestMethod]
    public void DecodeTextCollapsesRepeats()
    {
        int[] classes = [1, 1, 0, 1, 2];
        var probabilities = new float[classes.Length * 3];

        for (var step = 0; step < classes.Length; step++)
            probabilities[step * 3 + classes[step]] = 0.9f;

        var text = HandwritingDecoder.DecodeText(probabilities, classes.Length, ["a", "b"], out var confidence);

        Assert.AreEqual("aab", text);
        Assert.AreEqual(0.9f, confidence, 0.001f);
    }
    #endregion
}
