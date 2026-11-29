//
// ConfidencePercentageTests.cs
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
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Layout;
using TesseractOCR.Pix;

namespace Tesseract.Tests;

/// <summary>Tests the formatted OCR confidence properties.</summary>
[TestClass]
public sealed class ConfidencePercentageTests
{
    #region PercentagePropertiesUseCorrectScalesAndCulture
    /// <summary>Checks page and layout percentages at every recognition level in two cultures.</summary>
    [TestMethod]
    public void PercentagePropertiesUseCorrectScalesAndCulture()
    {
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "Ocr", "phototest.tif"));
        using var page = engine.Process(image);
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var cultureName in new[] { "nl-NL", "en-US" })
            {
                var culture = CultureInfo.GetCultureInfo(cultureName);
                CultureInfo.CurrentCulture = culture;
                AssertPercentage(page.MeanConfidencePercentage, page.MeanConfidence * 100f, culture);
                var count = new int[5];
                using var blocks = page.Layout;
                foreach (var block in blocks)
                {
                    AssertElement(block, count, 0, culture);
                    foreach (var paragraph in block.Paragraphs)
                    {
                        AssertElement(paragraph, count, 1, culture);
                        foreach (var line in paragraph.TextLines)
                        {
                            AssertElement(line, count, 2, culture);
                            foreach (var word in line.Words)
                            {
                                AssertElement(word, count, 3, culture);
                                foreach (var symbol in word.Symbols)
                                    AssertElement(symbol, count, 4, culture);
                            }
                        }
                    }
                }
                foreach (var total in count) Assert.IsTrue(total > 0);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }
    #endregion

    #region AssertElement
    /// <summary>Verifies the confidence of an individual layout element.</summary>
    private static void AssertElement(EnumeratorBase element, int[] count, int level, CultureInfo culture)
    {
        if (element.BoundingBox == null) return;
        AssertPercentage(element.ConfidencePercentage, element.Confidence, culture);
        count[level]++;
    }
    #endregion

    #region AssertPercentage
    /// <summary>Checks the textual representation and numeric value of a percentage.</summary>
    private static void AssertPercentage(string formatted, float percentage, CultureInfo culture)
    {
        var separator = Regex.Escape(culture.NumberFormat.NumberDecimalSeparator);
        Assert.IsTrue(Regex.IsMatch(formatted, $@"^\d+{separator}\d{{2}}%$"), formatted);
        var value = float.Parse(formatted.Substring(0, formatted.Length - 1), culture);
        Assert.AreEqual(percentage, value, 0.0051f);
    }
    #endregion
}
