//
// PaddleHocrTests.cs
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
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TesseractOCR.HOCR;
using TesseractOCR.PaddleOCR;

namespace TesseractOCR.HOCR.Tests;

/// <summary>Tests conversion of PaddleOCR results into hOCR.</summary>
[TestClass]
public sealed class PaddleHocrTests
{
    #region IndependentAssembly
    /// <summary>Ensures PaddleOCR does not directly reference Tesseract.</summary>
    [TestMethod]
    public void IndependentAssembly()
    {
        Assert.IsFalse(typeof(OcrResult).Assembly.GetReferencedAssemblies().Any(assembly => assembly.Name == "TesseractOCR"));
    }
    #endregion

    #region ReadOnlyCharacterCollections
    /// <summary>Accepts read-only collections without requiring arrays.</summary>
    [TestMethod]
    public void ReadOnlyCharacterCollections()
    {
        var line = new TextLine
        {
            Chars = Array.AsReadOnly(new[] { "a", "b" }),
            CharScores = Array.AsReadOnly(new[] { 0.9f, 0.8f }),
            CharColumns = Array.AsReadOnly(new[] { 1, 3 })
        };
        var block = new TextBlock { Text = "ab", BoxPoints = [], Chars = line.Chars, CharScores = line.CharScores };
        Assert.AreEqual(2, line.Chars.Count);
        Assert.AreEqual(3, line.CharColumns[1]);
        Assert.AreEqual(0.8f, block.CharScores![1]);
        StringAssert.Contains(line.ToString(), "Text(ab)");
    }
    #endregion

    #region ReadOnlyResultCollections
    /// <summary>Accepts non-array lists for result blocks, word boxes, and polygon points.</summary>
    [TestMethod]
    public void ReadOnlyResultCollections()
    {
        var points = Array.AsReadOnly(new[] { new SKPointI(2, 3), new SKPointI(12, 3), new SKPointI(12, 9), new SKPointI(2, 9) });
        var word = new WordBox { Text = "test", Score = 0.9f, BoxPoints = points };
        var block = new TextBlock
        {
            Text = "test", BoxPoints = points, Chars = null, CharScores = null,
            WordResults = Array.AsReadOnly(new[] { word })
        };
        var result = new OcrResult { TextBlocks = Array.AsReadOnly(new[] { block }), StrRes = "test" };
        IBoxPoints box = word;
        var parsed = result.GetHocrDocument(20, 20);
        Assert.AreEqual(4, box.BoxPoints.Count);
        Assert.AreEqual("test", parsed.Words.Single().Text);
        Assert.AreEqual(2, parsed.Words.Single().BoundingBox!.Value.X1);
        Assert.AreEqual(12, parsed.Words.Single().BoundingBox!.Value.X2);
    }
    #endregion

    #region ReadOnlyImageCollections
    /// <summary>Classifier and recognizer accept non-array input collections.</summary>
    [TestMethod]
    public void ReadOnlyImageCollections()
    {
        using var bitmap = new SKBitmap(1, 1);
        using var classifier = new TextClassifier();
        var angles = classifier.GetAngles(Array.AsReadOnly(new[] { bitmap }), false, false);
        Assert.AreEqual(1, angles.Count);
        Assert.AreEqual(-1, angles[0].Index);
        using var recognizer = new TextRecognizer();
        var lines = recognizer.GetTextLines(Array.AsReadOnly(Array.Empty<SKBitmap>()));
        Assert.AreEqual(0, lines.Count);
    }
    #endregion

    #region ModelPresetValues
    /// <summary>Shared preset normalization values cannot be changed through a mutable list.</summary>
    [TestMethod]
    public void ModelPresetValues()
    {
        var values = (System.Collections.Generic.IList<float>)OcrModelSet.PpocRv6Small.DetMean;
        Assert.AreEqual(127.5f, values[0]);
        Assert.ThrowsExactly<NotSupportedException>(() => values[0] = 0);
        Assert.AreEqual(127.5f, OcrModelSet.PpocRv6Tiny.DetMean[0]);
    }
    #endregion

    #region ConvertPreservesWords
    /// <summary>Preserves word text, confidence and axis-aligned geometry.</summary>
    [TestMethod]
    public void ConvertPreservesWords()
    {
        var block = new TextBlock
        {
            Text = "A&B café",
            BoxPoints = [new(10, 11), new(100, 8), new(102, 30), new(9, 31)],
            Chars = null,
            CharScores = null,
            WordResults =
            [
                new WordBox { Text = "A&B", Score = 0.875f, BoxPoints = [new(10, 11), new(40, 8), new(42, 30), new(9, 31)] },
                new WordBox { Text = "café", Score = 0.9f, BoxPoints = [new(50, 10), new(100, 10), new(100, 30), new(50, 30)] }
            ]
        };
        var result = new OcrResult { TextBlocks = [block], StrRes = block.Text };
        var document = result.GetHocrDocument(200, 100);
        var page = document.Pages.Single();
        var line = page.Lines.Single();
        var words = line.Words.ToArray();

        Assert.AreEqual("PaddleOCR", document.OcrSystem);
        Assert.AreEqual(200, page.BoundingBox!.Value.Width);
        Assert.AreEqual(100, page.BoundingBox!.Value.Height);
        Assert.AreEqual("A&B café", line.Text);
        Assert.AreEqual(9, line.BoundingBox!.Value.X1);
        Assert.AreEqual(102, line.BoundingBox!.Value.X2);
        Assert.AreEqual(2, words.Length);
        Assert.AreEqual("A&B", words[0].Text);
        Assert.AreEqual(87.5f, words[0].Confidence);
        Assert.AreEqual(9, words[0].BoundingBox!.Value.X1);
        Assert.AreEqual(8, words[0].BoundingBox!.Value.Y1);
        Assert.AreEqual(42, words[0].BoundingBox!.Value.X2);
        Assert.AreEqual("café", words[1].Text);
        Assert.AreEqual(90f, words[1].Confidence);
        StringAssert.Contains(result.ToHocr(200, 100), "A&amp;B");
    }
    #endregion

    #region ConvertBlankPage
    /// <summary>Returns a valid page when no text was detected.</summary>
    [TestMethod]
    public void ConvertBlankPage()
    {
        var result = new OcrResult { TextBlocks = [], StrRes = string.Empty };
        var document = result.GetHocrDocument(40, 30);
        Assert.AreEqual(1, document.Pages.Count);
        Assert.AreEqual(0, document.Words.Count());
    }
    #endregion

    #region ConvertRequiresWordBoxes
    /// <summary>Rejects results without word geometry instead of inventing word boxes.</summary>
    [TestMethod]
    public void ConvertRequiresWordBoxes()
    {
        var block = new TextBlock { Text = "hello", BoxPoints = [new SKPointI(1, 1)], Chars = null, CharScores = null };
        var result = new OcrResult { TextBlocks = [block], StrRes = block.Text };
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(40, 30));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => result.ToHocr(0, 30));
    }
    #endregion

    #region ConvertIndependentResult
    /// <summary>Converts a non-Paddle result, preserving hierarchy, geometry, escaping and confidence.</summary>
    [TestMethod]
    public void ConvertIndependentResult()
    {
        var first = new TestRectangle { Left = 1, Top = 2, Right = 30, Bottom = 10 };
        var second = new TestRectangle { Left = 3, Top = 12, Right = 40, Bottom = 20 };
        var result = new TestResult
        {
            Lines =
            [
                new TestLine { Text = "A&B", Bounds = first, Words = [new TestWord { Text = "A&B", Bounds = first, Score = 0.875f }] },
                new TestLine { Text = " ", Bounds = null, Words = null },
                new TestLine { Text = "other", Bounds = second, Words = [new TestWord { Text = "other", Bounds = second, Score = 1f }] }
            ]
        };
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            var xml = result.ToHocr(80, 60);
            StringAssert.Contains(xml, "A&amp;B");
            StringAssert.Contains(xml, "x_wconf 87.5");
            var document = result.GetHocrDocument(80, 60);
            var page = document.Pages.Single();
            Assert.AreEqual("Other engine", document.OcrSystem);
            Assert.AreEqual(2, page.Blocks.Count);
            var line = page.Blocks[0].Paragraphs.Single().Lines.Single();
            Assert.AreEqual(1, line.BoundingBox!.Value.X1);
            Assert.AreEqual(10, line.BoundingBox!.Value.Y2);
            Assert.AreEqual("A&B", line.Words.Single().Text);
            Assert.AreEqual(87.5f, line.Words.Single().Confidence);
            Assert.AreEqual("other", page.Blocks[1].Paragraphs.Single().Lines.Single().Words.Single().Text);
            Assert.AreEqual(100f, page.Words.Last().Confidence);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
    #endregion

    #region ConvertValidation
    /// <summary>Rejects missing geometry, missing words, invalid scores and invalid arguments.</summary>
    [TestMethod]
    public void ConvertValidation()
    {
        var bounds = new TestRectangle { Left = 1, Top = 2, Right = 10, Bottom = 12 };
        var word = new TestWord { Text = "x", Bounds = bounds, Score = 0.5f };
        var line = new TestLine { Text = "x", Bounds = bounds, Words = [word] };
        var result = new TestResult { Lines = [line] };
        Assert.ThrowsExactly<ArgumentNullException>(() => HocrRecognitionExtensions.ToHocr(null!, 1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => result.ToHocr(0, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => result.ToHocr(1, -1));
        foreach (var score in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -0.1f, 1.1f })
        {
            word.Score = score;
            Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
        }
        word.Score = 0.5f;
        word.Bounds = null;
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
        word.Bounds = bounds;
        line.Bounds = null;
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
        line.Bounds = bounds;
        line.Words = [];
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
        line.Words = null;
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
    }
    #endregion

    #region PaddleMissingGeometry
    /// <summary>Rejects empty Paddle polygons for lines and words.</summary>
    [TestMethod]
    public void PaddleMissingGeometry()
    {
        var word = new WordBox { Text = "x", Score = 1, BoxPoints = [] };
        var block = new TextBlock { Text = "x", BoxPoints = [new SKPointI(1, 1)], Chars = null, CharScores = null, WordResults = [word] };
        var result = new OcrResult { TextBlocks = [block], StrRes = "x" };
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
        block = new TextBlock { Text = "x", BoxPoints = [], Chars = null, CharScores = null, WordResults = [word] };
        result = new OcrResult { TextBlocks = [block], StrRes = "x" };
        Assert.ThrowsExactly<InvalidOperationException>(() => result.ToHocr(20, 20));
    }
    #endregion

    #region TestResult
    /// <summary>Recognition result from an independent engine.</summary>
    private sealed class TestResult : IHocrRecognitionResult
    {
        #region Properties
        /// <inheritdoc />
        public string OcrSystem => "Other engine";
        /// <inheritdoc />
        public IReadOnlyList<IHocrRecognitionLine> Lines { get; set; } = [];
        #endregion
    }
    #endregion

    #region TestLine
    /// <summary>Independent recognized line.</summary>
    private sealed class TestLine : IHocrRecognitionLine
    {
        #region Properties
        /// <inheritdoc />
        public string Text { get; set; } = string.Empty;
        /// <inheritdoc />
        public IHocrRectangle? Bounds { get; set; }
        /// <inheritdoc />
        public IReadOnlyList<IHocrRecognitionWord>? Words { get; set; }
        #endregion
    }
    #endregion

    #region TestWord
    /// <summary>Independent recognized word.</summary>
    private sealed class TestWord : IHocrRecognitionWord
    {
        #region Properties
        /// <inheritdoc />
        public string Text { get; set; } = string.Empty;
        /// <inheritdoc />
        public IHocrRectangle? Bounds { get; set; }
        /// <inheritdoc />
        public float Score { get; set; }
        #endregion
    }
    #endregion

    #region TestRectangle
    /// <summary>Independent pixel bounds.</summary>
    private sealed class TestRectangle : IHocrRectangle
    {
        #region Properties
        /// <inheritdoc />
        public int Left { get; set; }
        /// <inheritdoc />
        public int Top { get; set; }
        /// <inheritdoc />
        public int Right { get; set; }
        /// <inheritdoc />
        public int Bottom { get; set; }
        #endregion
    }
    #endregion

    #region RecognizeLatinText
    /// <summary>Recognizes Latin fixtures and exposes their actual word boxes through hOCR.</summary>
    [TestMethod]
    [DataRow("handwriting.png", "Invoice")]
    [DataRow("latin-handwriting.png", "Factuur")]
    [DataRow("latin-accents.png", "café")]
    public void RecognizeLatinText(string fileName, string expected)
    {
        using var ocr = new Ocr();
        var preset = OcrModelSet.PpocRv5Latin;
        ocr.InitModels(preset with
        {
            DetMean = Array.AsReadOnly(preset.DetMean.ToArray()),
            DetStd = Array.AsReadOnly(preset.DetStd.ToArray())
        });
        using var image = SKBitmap.Decode(Path.Combine(AppContext.BaseDirectory, fileName));
        var result = ocr.Detect(image, OcrOptions.Default with { ReturnWordBox = true });
        var document = result.GetHocrDocument(image.Width, image.Height);
        StringAssert.Contains(result.StrRes, expected);
        CollectionAssert.AreEqual(result.TextBlocks.SelectMany(block => block.WordResults ?? []).Select(word => word.Text).ToArray(),
            document.Words.Select(word => word.Text).ToArray());
        Assert.IsTrue(document.Words.All(word => word.BoundingBox != null && word.Confidence != null));
        Assert.IsTrue(result.TextBlocks.All(block => block.Chars != null && block.CharScores != null &&
                                                     block.Chars.Count == block.CharScores.Count &&
                                                     string.Concat(block.Chars) == block.Text));
        var boxes = ocr.DetectBoxes(image, OcrOptions.Default);
        Assert.IsTrue(result.TextBlocks.All(block => boxes.Any(box => box.BoxPoints.SequenceEqual(block.BoxPoints))));
        Assert.IsTrue(result.TextBlocks.SelectMany(block => block.WordResults ?? []).All(word =>
            word.BoxPoints.Count == 4 && word.BoxPoints.All(point => point.X >= 0 && point.X <= image.Width && point.Y >= 0 && point.Y <= image.Height)));
    }
    #endregion

    #region ReplaceUncertainWords
    /// <summary>Preserves confident words and replaces or adds uncertain and missing text.</summary>
    [TestMethod]
    public void ReplaceUncertainWords()
    {
        using var ocr = new Ocr();
        ocr.InitModels();
        using var image = SKBitmap.Decode(Path.Combine(AppContext.BaseDirectory, "latin-handwriting.png"));
        var empty = new OcrResult { TextBlocks = [], StrRes = string.Empty }.ToHocr(image.Width, image.Height);
        var filled = ocr.ReplaceUncertainWords(image, empty);
        var filledWords = HocrParser.Parse(filled).Words.ToArray();
        Assert.IsTrue(filledWords.Length > 2);
        Assert.IsTrue(filledWords.All(word => word.Attributes["data-ocr-source"] == "PaddleOCR"));
        Assert.IsTrue(filledWords.All(word => word.BoundingBox != null && word.Confidence != null));

        var xml = XDocument.Parse(filled);
        foreach (var word in xml.Descendants().Where(element => (string?)element.Attribute("class") == "ocrx_word"))
        {
            var title = ((string)word.Attribute("title")!).Split(';')[0];
            word.SetAttributeValue("title", title + "; x_wconf 20");
            word.Value = "uncertain";
        }

        var replaced = HocrParser.Parse(ocr.ReplaceUncertainWords(image, xml.ToString()));
        Assert.IsFalse(replaced.Words.Any(word => word.Text == "uncertain"));
        Assert.IsTrue(replaced.Words.Any(word => word.Text == "Factuur"));

        foreach (var word in xml.Descendants().Where(element => (string?)element.Attribute("class") == "ocrx_word"))
        {
            var title = ((string)word.Attribute("title")!).Split(';')[0];
            word.SetAttributeValue("title", title + "; x_wconf 95");
            word.Value = "confident";
        }

        var preserved = HocrParser.Parse(ocr.ReplaceUncertainWords(image, xml.ToString()));
        CollectionAssert.AreEqual(xml.Descendants().Where(element => (string?)element.Attribute("class") == "ocrx_word").Select(element => element.Value).ToArray(),
            preserved.Words.Select(word => word.Text).ToArray());
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ocr.ReplaceUncertainWords(image, empty, float.NaN));
        Assert.ThrowsExactly<ArgumentException>(() => ocr.ReplaceUncertainWords(image,
            new OcrResult { TextBlocks = [], StrRes = string.Empty }.ToHocr(image.Width + 1, image.Height)));
    }
    #endregion
}
