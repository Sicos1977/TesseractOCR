//
// HocrParserTests.cs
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
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.Renderers;

namespace TesseractOCR.HOCR.Tests;

/// <summary>Tests the parser against real Tesseract output and hand written edge cases.</summary>
[TestClass]
public sealed class HocrParserTests
{
    #region IndependentBounds
    /// <summary>Checks the shared bounds and optional Tesseract conversions.</summary>
    [TestMethod]
    public void IndependentBounds()
    {
        var source = new TesseractOCR.Rect(10, 20, 30, 40);
        var bounds = source.ToHocrRect();
        Assert.AreEqual(HocrRect.FromCoords(10, 20, 40, 60), bounds);
        Assert.AreEqual(source, bounds.ToTesseractRect());
        Assert.AreEqual(HocrRect.Empty, new HocrRect());
        Assert.IsFalse(typeof(HocrDocument).Assembly.GetReferencedAssemblies().Any(assembly => assembly.Name == "TesseractOCR"));
    }
    #endregion

    #region InjectedWordsHaveKind
    /// <summary>Verifies that injected barcodes and checkboxes can be distinguished from text.</summary>
    [TestMethod]
    public void InjectedWordsHaveKind()
    {
        const string hocr = "<html><body><div class='ocr_page' title='bbox 0 0 100 100'><div class='ocr_carea'><p class='ocr_par'>" +
                            "<span class='ocr_line'><span class='ocrx_word' title='bbox 1 1 5 5'>text</span></span></p></div></div></body></html>";

        var result = HocrInjector.Inject(hocr, "bc", [new HocrInjectionWord("123", 10, 10, 20, 20, 100,
            new System.Collections.Generic.Dictionary<string, string> { ["data-barcode-format"] = "QRCode" })]);
        result = HocrInjector.Inject(result, "cb", [new HocrInjectionWord("true", 30, 30, 40, 40, 90,
            new System.Collections.Generic.Dictionary<string, string> { ["data-checkbox-checked"] = "true" })]);

        var kinds = HocrParser.Parse(result).Words.Select(word => word.Kind).ToArray();

        CollectionAssert.AreEqual(new[] { HocrWordKind.Text, HocrWordKind.Barcode, HocrWordKind.CheckBox }, kinds);
    }
    #endregion

    #region Parse
    /// <summary>Compares the parsed result with the plain text of Tesseract for every hOCR variant.</summary>
    [TestMethod]
    [DataRow(0, false, false)]
    [DataRow(0, true, false)]
    [DataRow(1, false, false)]
    [DataRow(1, true, false)]
    [DataRow(2, false, false)]
    [DataRow(2, true, false)]
    [DataRow(0, false, true)]
    [DataRow(2, true, true)]
    public void ParseMatchesTesseract(int choiceMode, bool characterBoxes, bool fontInfo)
    {
        using var engine = CreateEngine();
        engine.SetVariable("lstm_choice_mode", choiceMode);
        engine.SetVariable("hocr_font_info", fontInfo);
        var wordCount = 0;

        foreach (var (file, mode) in new[]
                 {
                     ("phototest.tif", PageSegMode.Auto), ("Fonts.tif", PageSegMode.Auto), ("table.png", PageSegMode.Auto),
                     ("PSM_SingleBlockVertText.png", PageSegMode.SingleBlockVertText), ("blank.tif", PageSegMode.Auto)
                 })
        {
            using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", file));
            using var page = engine.Process(image, mode);
            var xhtml = page.HOcrText(true, characterBoxes);
            var parsed = HocrParser.Parse(xhtml);
            var expected = page.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var words = parsed.Words.ToList();

            CollectionAssert.AreEqual(expected, words.Where(word => word.Text.Length > 0).SelectMany(word => word.Text.Split(' ')).ToArray(), file);
            CollectionAssert.AreEqual(words.Select(word => word.Text).ToArray(),
                HocrParser.Parse(page.HOcrText(false, characterBoxes)).Words.Select(word => word.Text).ToArray(), file);
            CollectionAssert.AreEqual(words.Select(word => word.Text).ToArray(),
                page.GetHocrDocument(characterBoxes).Words.Select(word => word.Text).ToArray(), file);
            Assert.AreEqual(image.Width, parsed.Pages.Single().BoundingBox!.Value.Width);
            Assert.IsTrue(words.All(word => word.BoundingBox != null && word.Confidence != null && word.Language != null), file);
            Assert.IsTrue(parsed.Pages[0].Lines.All(line => line.XSize != null && (line.Baseline != null || line.TextAngle != null)), file);

            if (characterBoxes)
                Assert.IsTrue(words.All(word => string.Concat(word.Symbols.Select(symbol => symbol.Text)) == word.Text &&
                                                word.Symbols.All(symbol => symbol.BoundingBox != null)), file);

            if (choiceMode != 0 && words.Count > 0)
                Assert.IsTrue(words.Any(word => word.ChoiceGroups.SelectMany(group => group.Steps).Any(step => step.Count > 0)), file);

            if (fontInfo)
                Assert.IsTrue(words.All(word => word.FontSize != null), file);

            wordCount += words.Count;
        }

        Assert.IsTrue(wordCount > 50);
    }

    /// <summary>Tests the file written by the hOCR renderer, including two pages and an image name.</summary>
    [TestMethod]
    public void ParseFileReadsRendererOutput()
    {
        var output = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var fileName = output + ".hocr";

        try
        {
            using (var engine = CreateEngine())
            using (var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "phototest.tif")))
            using (var renderer = Result.CreateHOcrRenderer(output))
            using (renderer.BeginDocument("R&D; \"test\""))
            {
                for (var i = 0; i < 2; i++)
                {
                    using var page = engine.Process(image, "a;b & c.tif");
                    Assert.IsTrue(renderer.AddPage(page));
                }
            }

            var document = HocrParser.ParseFile(fileName);

            Assert.AreEqual("R&D; \"test\"", document.Title);
            StringAssert.StartsWith(document.OcrSystem, "tesseract");
            CollectionAssert.Contains(document.OcrCapabilities.ToArray(), "ocrx_word");
            CollectionAssert.AreEqual(new[] { 0, 1 }, document.Pages.Select(page => page.PageNumber).ToArray());
            Assert.AreEqual("a;b & c.tif", document.Pages[0].ImageName);
            Assert.IsNotNull(document.Pages[0].HorizontalResolution);

            using var stream = File.OpenRead(fileName);
            Assert.AreEqual(document.Text, HocrParser.Parse(stream).Text);
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    /// <summary>Tests output that the English test data does not produce and data attributes of other packages.</summary>
    [TestMethod]
    public void ParseReadsAllTesseractFeatures()
    {
        const string hocr = """
            <div class='ocr_page' id='page_1' title='image "unknown"; bbox 0 0 200 100; ppageno 0; scan_res 300 300'>
             <div class='ocr_photo' id='block_1_1' title="bbox 0 0 5 5"></div>
             <div class='ocr_separator' id='block_1_2' title="bbox 0 6 200 8"></div>
             <div class='ocr_carea' id='block_1_3' title="bbox 10 10 190 30">
              <p class='ocr_par' dir='rtl' id='par_1_1' lang='heb' title="bbox 10 10 190 30">
               <span class='ocr_caption' id='line_1_1' title="bbox 10 10 190 30; baseline -0.01 -3; x_size 20.5; x_descenders 4; x_ascenders 5">
                <span class='ocrx_word' id='word_1_1' title='bbox 10 10 40 30; x_wconf 91; x_font Times New Roman; x_fsize 12' lang='eng' dir='ltr'><strong><em><u>a&lt;b</u></em></strong></span>
                <span class='ocrx_word' id='word_1_2' title='bbox 50 10 90 30' data-handwriting='true'>x</span>
               </span>
              </p>
             </div>
            </div>
            """;

        var page = HocrParser.Parse(hocr).Pages.Single();
        var line = page.Lines.Single();
        var word = line.Words[0];

        CollectionAssert.AreEqual(new[] { HocrBlockType.Photo, HocrBlockType.Separator, HocrBlockType.Text }, page.Blocks.Select(block => block.Type).ToArray());
        Assert.IsNull(page.ImageName);
        Assert.AreEqual(HocrLineType.Caption, line.Type);
        Assert.AreEqual(-0.01, line.Baseline!.Slope, 0.0001);
        Assert.AreEqual(20.5f, line.XSize);
        Assert.AreEqual("a<b", word.Text);
        Assert.AreEqual("Times New Roman", word.FontName);
        Assert.AreEqual(12, word.FontSize);
        Assert.IsTrue(word.IsBold && word.IsItalic && word.IsUnderlined);
        Assert.AreEqual("eng", word.Language);
        Assert.AreEqual(HocrTextDirection.LeftToRight, word.Direction);
        Assert.AreEqual("heb", line.Words[1].Language);
        Assert.AreEqual(HocrTextDirection.RightToLeft, line.Words[1].Direction);
        Assert.AreEqual("true", line.Words[1].Attributes["data-handwriting"]);
        Assert.AreEqual(7.2f, word.GetPointBoundingBox(300)!.Width, 0.001f);
        Assert.AreSame(word, page.FindWords(new HocrRect(0, 0, 45, 40)).Single());
        Assert.AreSame(word, page.FindWords(new TesseractOCR.Rect(0, 0, 45, 40)).Single());
    }

    /// <summary>Tests that columns at the same height form one row.</summary>
    [TestMethod]
    public void GetRowsCombinesLinesAtTheSameHeight()
    {
        static string Block(int x, int y, string text) =>
            $"<div class='ocr_carea'><p class='ocr_par'><span class='ocr_line' title='bbox {x} {y} {x + 20} {y + 10}'><span class='ocrx_word'>{text}</span></span></p></div>";

        var rows = HocrParser.Parse($"<div class='ocr_page'>{Block(0, 0, "Name")}{Block(0, 40, "Total")}{Block(50, 41, "12")}{Block(50, 1, "Kees")}</div>")
            .Pages[0].GetRows();

        CollectionAssert.AreEqual(new[] { "Name Kees", "Total 12" }, rows.Select(row => row.Text).ToArray());
        Assert.AreEqual(70, rows[0].BoundingBox.Width);
    }

    /// <summary>Tests that invalid input is reported.</summary>
    [TestMethod]
    [DataRow("not xml")]
    [DataRow("<html><body/></html>")]
    [DataRow("<div class='ocr_page'><span class='ocrx_word'>lost</span></div>")]
    public void ParseRejectsInvalidInput(string hocr)
    {
        Assert.ThrowsExactly<FormatException>(() => HocrParser.Parse(hocr));
    }
    #endregion

    #region CreateEngine
    /// <summary>Creates an English engine.</summary>
    private static Engine CreateEngine() => new(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
    #endregion
}
