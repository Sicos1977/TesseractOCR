//
// AdaptiveOcrComparisonTests.cs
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
//

using System.Diagnostics;
using ImageMagick;
using ImageMagick.Drawing;
using TesseractOCR.Enums;
using Xunit.Abstractions;

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Compares OCR of representative transformed text with the original fixture.
/// </summary>
public sealed class AdaptiveOcrComparisonTests
{
    #region Fields
    private const string ExpectedText = "This is a lot of 12 point text to test the";
    private readonly ITestOutputHelper _output;
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates the comparison test.
    /// </summary>
    public AdaptiveOcrComparisonTests(ITestOutputHelper output) => _output = output;
    #endregion

    #region CompareOriginalAndProcessedText
    /// <summary>
    ///     Reports character errors for original and processed images.
    /// </summary>
    [Theory]
    [InlineData("clean")]
    [InlineData("shadow")]
    [InlineData("small")]
    public void CompareOriginalAndProcessedText(string variant)
    {
        using var source = new MagickImage(Path.Combine(AppContext.BaseDirectory, "Data", "PSM_SingleLine.png"));
        if (variant == "shadow")
        {
            using var shade = new MagickImage(MagickColors.White, source.Width, source.Height);
            var drawing = new Drawables();
            for (var x = 0; x < (int)shade.Width; x++)
            {
                var value = (byte)(100 + 155 * x / (int)shade.Width);
                drawing.FillColor(new MagickColor(value, value, value)).Rectangle(x, 0, x, shade.Height - 1);
            }
            drawing.Draw(shade);
            source.Composite(shade, CompositeOperator.Multiply);
        }
        else if (variant == "small")
            source.Resize(new Percentage(60));

        var original = source.ToByteArray(MagickFormat.Png);
        var processor = new DocumentPreprocessor();
        var timer = Stopwatch.StartNew();
        var legacy = processor.Process(original);
        timer.Stop();
        var legacyTime = timer.ElapsedMilliseconds;
        timer.Restart();
        var adaptive = processor.Process(original, new PreprocessingOptions { UseProblemBasedCleanup = true });
        timer.Stop();
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var originalText = Recognize(engine, original);
        var legacyText = Recognize(engine, legacy.ImageBytes);
        var adaptiveText = Recognize(engine, adaptive.ImageBytes);
        _output.WriteLine($"{variant}: original character edits={Errors(ExpectedText.ToCharArray(), originalText.ToCharArray())}, word edits={Errors(ExpectedText.Split(' '), originalText.Split(' '))}; legacy character edits={Errors(ExpectedText.ToCharArray(), legacyText.ToCharArray())}, word edits={Errors(ExpectedText.Split(' '), legacyText.Split(' '))}, {legacyTime} ms; adaptive character edits={Errors(ExpectedText.ToCharArray(), adaptiveText.ToCharArray())}, word edits={Errors(ExpectedText.Split(' '), adaptiveText.Split(' '))}, {timer.ElapsedMilliseconds} ms");
        _output.WriteLine(string.Join(" | ", adaptive.Result.CleanupDecisions));
        Assert.Equal(ExpectedText, originalText);
        Assert.Equal(ExpectedText, legacyText);
        Assert.Equal(ExpectedText, adaptiveText);
    }
    #endregion

    #region CompareMultiLineOcr
    /// <summary>
    ///     Compares OCR of independently labeled repository fixtures across the three paths.
    /// </summary>
    [Theory]
    [InlineData("PSM_SingleBlock.png", PageSegMode.SingleBlock, "This is a lot of 12 point text to test the ocr code and see if it works on all types of file format.")]
    [InlineData("phototest.tif", PageSegMode.Auto, "This is a lot of 12 point text to test the ocr code and see if it works on all types of file format. The quick brown dog jumped over the lazy fox. The quick brown dog jumped over the lazy fox. The quick brown dog jumped over the lazy fox. The quick brown dog jumped over the lazy fox.")]
    public void CompareMultiLineOcr(string file, PageSegMode mode, string expected)
    {
        var original = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", file));
        var processor = new DocumentPreprocessor();
        var legacy = processor.Process(original).ImageBytes;
        var adaptive = processor.Process(original, new PreprocessingOptions { UseProblemBasedCleanup = true }).ImageBytes;
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var texts = new[] { original, legacy, adaptive }.Select(bytes => Normalize(Recognize(engine, bytes, mode))).ToArray();
        _output.WriteLine($"{file}: character errors {string.Join(", ", texts.Select(text => Errors(expected.ToCharArray(), text.ToCharArray())))}; word errors {string.Join(", ", texts.Select(text => Errors(expected.Split(' '), text.Split(' '))))}");
        Assert.All(texts, text => Assert.Equal(expected, text));
    }
    #endregion

    #region Normalize
    /// <summary>
    ///     Normalizes line breaks and whitespace for comparison with the expected text.
    /// </summary>
    private static string Normalize(string text) => string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    #endregion

    #region Errors
    /// <summary>
    ///     Counts edit errors between expected and recognized characters or words.
    /// </summary>
    private static int Errors<T>(T[] expected, T[] actual) where T : IEquatable<T>
    {
        var previous = Enumerable.Range(0, actual.Length + 1).ToArray();
        for (var i = 1; i <= expected.Length; i++)
        {
            var current = new int[actual.Length + 1];
            current[0] = i;
            for (var j = 1; j <= actual.Length; j++)
                current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + (expected[i - 1].Equals(actual[j - 1]) ? 0 : 1));
            previous = current;
        }
        return previous[actual.Length];
    }
    #endregion

    #region Recognize
    /// <summary>
    ///     Recognizes one line of text from an encoded image.
    /// </summary>
    private static string Recognize(Engine engine, byte[] bytes, PageSegMode mode = PageSegMode.SingleLine)
    {
        using var image = Pix.Image.LoadFromMemory(bytes);
        using var page = engine.Process(image, mode);
        return page.Text.Trim();
    }
    #endregion
}
