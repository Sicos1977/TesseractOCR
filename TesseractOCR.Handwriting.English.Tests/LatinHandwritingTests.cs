//
// LatinHandwritingTests.cs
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
using TesseractOCR.Handwriting.Latin;
using TesseractOCR.Pix;

namespace TesseractOCR.Handwriting.English.Tests;

/// <summary>Exercises the Latin model with synthetic Dutch handwriting and hOCR.</summary>
[TestClass]
public sealed class LatinHandwritingTests
{
    #region Recognize
    /// <summary>Recognizes Dutch lines and their zones in all line modes.</summary>
    [TestMethod]
    public void RecognizeDutchHandwriting()
    {
        using var recognizer = LatinHandwritingRecognizer.Create();
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "TestData", "latin-handwriting.png"));
        var lines = recognizer.Recognize(image);
        CollectionAssert.AreEqual(new[] { "Factuur nummer 12345", "Graag leveren op vrijdag" }, lines.Select(line => line.Text).ToArray());
        Assert.IsTrue(lines[0].BoundingBox.Y1 < lines[1].BoundingBox.Y1);
        var single = recognizer.Recognize(image, new[] { lines[0].BoundingBox }, new HandwritingOptions { LineMode = HandwritingLineMode.SingleLine });
        Assert.AreEqual("Factuur nummer 12345", single.Single().Text);
        var multiple = recognizer.Recognize(image, new[] { new Rect(0, 0, image.Width, image.Height) }, new HandwritingOptions { LineMode = HandwritingLineMode.MultipleLines });
        CollectionAssert.AreEqual(lines.Select(line => line.Text).ToArray(), multiple.Select(line => line.Text).ToArray());
    }

    /// <summary>Recognizes accented characters with the Latin dictionary.</summary>
    [TestMethod]
    public void RecognizeAccentedLatinText()
    {
        using var recognizer = LatinHandwritingRecognizer.Create();
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "TestData", "latin-accents.png"));
        var line = recognizer.Recognize(image).Single();
        Assert.AreEqual("café ideeën crème", line.Text);
    }
    #endregion

    #region ProcessWithHandwriting
    /// <summary>Returns the recognized Dutch lines in both string and parsed hOCR.</summary>
    [TestMethod]
    public void ProcessWithHandwritingIncludesDutchLines()
    {
        using var recognizer = LatinHandwritingRecognizer.Create();
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "TestData", "latin-handwriting.png"));
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var result = engine.ProcessWithHandwriting(image, recognizer, new HandwritingOptions { PrintedTextConfidenceThreshold = null });
        var words = result.GetHocrDocument().Words.Where(word => word.Attributes.ContainsKey("data-handwriting")).ToArray();
        Assert.AreEqual(2, words.Length);
        CollectionAssert.AreEqual(result.Handwriting.Select(line => line.Text).ToArray(), words.Select(word => word.Text).ToArray());
        Assert.IsTrue(words.All(word => word.BoundingBox != null && word.Attributes["data-handwriting"] == "true"));
        StringAssert.Contains(result.Hocr, "data-handwriting");
        var document = engine.GetHocrDocumentWithHandwriting(image, out var detected, recognizer, new HandwritingOptions { PrintedTextConfidenceThreshold = null });
        CollectionAssert.AreEqual(detected.Select(line => line.Text).ToArray(), document.Words.Where(word => word.Attributes.ContainsKey("data-handwriting")).Select(word => word.Text).ToArray());
    }
    #endregion
}
