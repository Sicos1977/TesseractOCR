//
// CheckBoxTests.cs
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
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TesseractOCR.Enums;
using TesseractOCR.HOCR;

namespace TesseractOCR.CheckBoxes.Tests;

/// <summary>Tests checkbox detection, masking, and hOCR representation.</summary>
[TestClass]
public sealed class CheckBoxTests
{
    #region IndependentAssembly
    /// <summary>Ensures checkbox detection does not directly reference Tesseract or its SkiaSharp bridge.</summary>
    [TestMethod]
    public void IndependentAssembly()
    {
        Assert.IsFalse(typeof(CheckBoxResult).Assembly.GetReferencedAssemblies().Any(assembly =>
            assembly.Name == "TesseractOCR" || assembly.Name == "TesseractOCR.SkiaSharp"));
    }
    #endregion

    #region AddCheckBoxes
    /// <summary>
    ///     Verifies lazy initialization, reuse across scopes, logging, and container ownership.
    /// </summary>
    [TestMethod]
    public void AddCheckBoxesReusesAndDisposesDetector()
    {
        var logger = new RecordingLogger();
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<CheckBoxDetector>>(logger);
        Assert.AreSame(services, services.AddCheckBoxes());
        services.AddCheckBoxes();
        Assert.AreEqual(1, services.Count(descriptor => descriptor.ServiceType == typeof(CheckBoxDetector)));
        Assert.AreEqual(0, logger.Entries.Count);

        var provider = services.BuildServiceProvider();
        var detector = provider.GetRequiredService<CheckBoxDetector>();
        var scope = provider.CreateScope();
        Assert.AreSame(detector, scope.ServiceProvider.GetRequiredService<CheckBoxDetector>());
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.Message.Contains("Loaded the embedded")));

        using var image = CreateBitmap(64, 64, SKColors.Black);
        detector.Detect(image);
        image.ReadCheckBoxes(scope.ServiceProvider.GetRequiredService<CheckBoxDetector>());
        Assert.AreEqual(2, logger.Entries.Count(entry => entry.Level == LogLevel.Information));
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.Message.Contains("Loaded the embedded")));

        scope.Dispose();
        provider.Dispose();
        Assert.Throws<Exception>(() => detector.Detect(image));
    }

    /// <summary>
    ///     Verifies null validation and that existing registrations are retained.
    /// </summary>
    [TestMethod]
    public void AddCheckBoxesValidatesAndRetainsExistingRegistration()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ServiceCollectionExtensions.AddCheckBoxes(null!));
        using var detector = new CheckBoxDetector();
        var services = new ServiceCollection();
        services.AddSingleton(detector);
        services.AddCheckBoxes();
        using var provider = services.BuildServiceProvider();
        Assert.AreSame(detector, provider.GetRequiredService<CheckBoxDetector>());

        var defaultServices = new ServiceCollection();
        defaultServices.AddCheckBoxes();
        using var defaultProvider = defaultServices.BuildServiceProvider();
        Assert.IsNotNull(defaultProvider.GetRequiredService<CheckBoxDetector>());
    }
    #endregion

    #region Inject
    /// <summary>Tests both output formats and original-image bounding boxes.</summary>
    [TestMethod]
    [DataRow(CheckBoxValueFormat.Boolean, "true", "false")]
    [DataRow(CheckBoxValueFormat.Numeric, "1", "0")]
    public void InjectWritesBothStates(CheckBoxValueFormat format, string checkedText, string uncheckedText)
    {
        const string input = "<html xmlns=\"http://www.w3.org/1999/xhtml\"><body><div class=\"ocr_page\"><span id=\"word_cb_0\">original</span></div></body></html>";
        var boxes = new[] { new CheckBoxResult(true, 0.83f, new HocrRect(10, 20, 15, 16)), new CheckBoxResult(false, 0.9f, new HocrRect(40, 50, 12, 14)) };
        var doc = XDocument.Parse(new HocrCheckBoxInjector().Inject(input, boxes, format));
        var ns = XNamespace.Get("http://www.w3.org/1999/xhtml");
        var words = doc.Descendants(ns + "span").Where(e => (string?)e.Attribute("class") == "ocrx_word").ToArray();
        Assert.AreEqual(2, words.Length);
        Assert.AreEqual(checkedText, words[0].Value);
        Assert.AreEqual(uncheckedText, words[1].Value);
        Assert.AreEqual("true", (string?)words[0].Attribute("data-checkbox-checked"));
        Assert.AreEqual("false", (string?)words[1].Attribute("data-checkbox-checked"));
        Assert.AreEqual("bbox 10 20 25 36; x_wconf 83", (string?)words[0].Attribute("title"));
        Assert.AreEqual("word_cb_1", (string?)words[0].Attribute("id"));
        Assert.AreEqual("word_cb_2", (string?)words[1].Attribute("id"));
    }

    /// <summary>Tests defaults and invalid hOCR or values.</summary>
    [TestMethod]
    public void InjectUsesBooleanByDefaultAndRejectsInvalidInput()
    {
        var injector = new HocrCheckBoxInjector();
        var boxes = new[] { new CheckBoxResult(true, 0.5f, new HocrRect(1, 2, 3, 4)) };
        StringAssert.Contains(injector.Inject("<div class=\"ocr_page\" />", boxes), ">true</span>");
        Assert.ThrowsExactly<FormatException>(() => injector.Inject("<div />", boxes));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => injector.Inject("<div class=\"ocr_page\" />", boxes, (CheckBoxValueFormat)42));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new CheckBoxResult(false, float.NaN, new HocrRect(0, 0, 1, 1)));
    }
    #endregion

    #region MaskCheckBoxes
    /// <summary>
    ///     Tests clipped masking without modifying the original image.
    /// </summary>
    [TestMethod]
    public void MaskCreatesIndependentImage()
    {
        using var source = CreateBitmap(13, 8, SKColors.Black);
        source.SetPixel(3, 2, new SKColor(12, 12, 12));
        var boxes = new[] { new CheckBoxResult(true, 0.8f, new HocrRect(2, 1, 4, 3)), new CheckBoxResult(false, 0.7f, new HocrRect(12, 7, 5, 5)) };
        using var masked = source.MaskCheckBoxes(boxes);
        Assert.AreEqual(SKColorType.Gray8, masked.ColorType);
        Assert.AreEqual((byte)255, masked.GetPixel(3, 2).Red);
        Assert.AreEqual((byte)255, masked.GetPixel(12, 7).Red);
        Assert.AreEqual((byte)0, masked.GetPixel(8, 2).Red);
        Assert.AreEqual((byte)12, source.GetPixel(3, 2).Red);
    }

    /// <summary>
    ///     Verifies luminance conversion and compositing of transparency over white.
    /// </summary>
    [TestMethod]
    public void MaskConvertsColorAndTransparencyToGray()
    {
        using var source = new SKBitmap(new SKImageInfo(2, 1, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        source.SetPixel(0, 0, SKColors.Red);
        source.SetPixel(1, 0, SKColors.Transparent);
        using var masked = source.MaskCheckBoxes([]);
        Assert.AreEqual((byte)77, masked.GetPixel(0, 0).Red);
        Assert.AreEqual((byte)255, masked.GetPixel(1, 0).Red);
    }
    #endregion

    #region Detect
    /// <summary>
    ///     Runs the embedded model on a blank document.
    /// </summary>
    [TestMethod]
    public void EmbeddedModelRunsOnBlankPage()
    {
        using var image = CreateBitmap(1024, 1024, SKColors.White);
        
        var logger = new RecordingLogger();
        
        using var detector = new CheckBoxDetector(logger);
        Assert.AreEqual(0, detector.Detect(image).Count);
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Detected '0' checkbox(es): '0' checked and '0' unchecked")));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => detector.Detect(image, new CheckBoxOptions { ConfidenceThreshold = float.NaN }));
    }

    /// <summary>
    ///     Detects checked and unchecked boxes in overlapping tiles.
    /// </summary>
    [TestMethod]
    public void EmbeddedModelRecognizesBothStatesAcrossTiles()
    {
        using var image = CreateBitmap(1500, 1024, SKColors.White);

        foreach (var left in new[] { 650, 950 })
            for (var y = 200; y < 240; y++)

        for (var x = left; x < left + 40; x++)
        {
            var localX = x - left;
            var localY = y - 200;
            var border = localX < 3 || localX >= 37 || localY < 3 || localY >= 37;
            var tick = left == 650 && ((localX is >= 8 and <= 17 && Math.Abs(localY - (localX + 11)) <= 2) ||
                                       (localX is >= 17 and <= 33 &&
                                        Math.Abs(localY - (29 - (localX - 17))) <= 2));
            if (border || tick)
                image.SetPixel(x, y, SKColors.Black);
        }

        var logger = new RecordingLogger();
        using var detector = new CheckBoxDetector(logger);
        var results = detector.Detect(image);
        var description = string.Join(", ", results.Select(r => $"{r.IsChecked} {r.Confidence} {r.BoundingBox}"));

        Assert.AreEqual(2, results.Count, description);
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Loaded the embedded")));
        Assert.AreEqual(2, logger.Entries.Count(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Processed checkbox tile")));
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Detected '2' checkbox(es): '1' checked and '1' unchecked") && entry.Message.Contains("'2' tile(s)")));
        Assert.IsTrue(results[0].IsChecked, description);
        Assert.IsFalse(results[1].IsChecked, description);
        Assert.IsTrue(results[0].BoundingBox is { X1: >= 645, X2: <= 695 }, description);
        Assert.IsTrue(results[1].BoundingBox is { X1: >= 945, X2: <= 995 }, description);

        using var cropped = new SKBitmap();
        Assert.IsTrue(image.ExtractSubset(cropped, SKRectI.Create(600, 0, 500, 1024)));
        var croppedResults = detector.Detect(cropped);
        var croppedDescription = string.Join(", ", croppedResults.Select(r => $"{r.IsChecked} {r.Confidence} {r.BoundingBox}"));

        Assert.AreEqual(2, croppedResults.Count, croppedDescription);
        Assert.IsTrue(croppedResults.Any(r => r is { IsChecked: true, BoundingBox: { X1: >= 45, X2: <= 95 } }), croppedDescription);
        Assert.IsTrue(croppedResults.Any(r => r is { IsChecked: false, BoundingBox: { X1: >= 345, X2: <= 395 } }), croppedDescription);

        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var callLogger = new RecordingLogger();
        var booleanResult = engine.ProcessWithCheckBoxes(image, detector, null, null, callLogger);
        var numericResult = engine.ProcessWithCheckBoxes(image, detector, new CheckBoxOptions { ValueFormat = CheckBoxValueFormat.Numeric });
        var hocr = engine.GetHOcrWithCheckBoxes(image, out var hocrBoxes, detector, null, null, callLogger);
        Assert.AreEqual(2, hocrBoxes.Count);
        Assert.IsTrue(hocr.Contains("data-checkbox-checked"));

        Assert.AreEqual(2, callLogger.Entries.Count(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Detected '2' checkbox(es)")));
        var booleanWords = XDocument.Parse(booleanResult.Hocr).Descendants().Where(e => e.Attribute("data-checkbox-checked") != null).Select(e => e.Value).ToArray();
        var numericWords = XDocument.Parse(numericResult.Hocr).Descendants().Where(e => e.Attribute("data-checkbox-checked") != null).Select(e => e.Value).ToArray();

        CollectionAssert.AreEqual(new[] { "true", "false" }, booleanWords);
        CollectionAssert.AreEqual(new[] { "1", "0" }, numericWords);
        Assert.AreEqual(2, booleanResult.CheckBoxes.Count);
        Assert.AreEqual(2, numericResult.CheckBoxes.Count);
        var parsed = numericResult.GetHocrDocument();
        var parsedBoxes = parsed.Words.Where(word => word.Attributes.ContainsKey("data-checkbox-checked")).ToArray();
        CollectionAssert.AreEqual(new[] { "1", "0" }, parsedBoxes.Select(word => word.Text).ToArray());
        CollectionAssert.AreEqual(new[] { "true", "false" }, parsedBoxes.Select(word => word.Attributes["data-checkbox-checked"]).ToArray());
        Assert.IsTrue(parsedBoxes.All(word => word.BoundingBox != null));
        var direct = engine.GetHocrDocumentWithCheckBoxes(image, out var detected, detector, new CheckBoxOptions { ValueFormat = CheckBoxValueFormat.Numeric });
        Assert.AreEqual(2, detected.Count);
        CollectionAssert.AreEqual(new[] { "1", "0" }, direct.Words.Where(word => word.Attributes.ContainsKey("data-checkbox-checked")).Select(word => word.Text).ToArray());
    }

    /// <summary>
    ///     Verifies logger precedence, temporary detectors, and error propagation.
    /// </summary>
    [TestMethod]
    public void DetectionLogsThroughAllDetectorPathsAndRethrowsFailures()
    {
        using var image = CreateBitmap(64, 64, SKColors.Black);
        var detectorLogger = new RecordingLogger();
        var callLogger = new RecordingLogger();
        var detector = new CheckBoxDetector(detectorLogger);

        image.ReadCheckBoxes(detector, null, callLogger);
        Assert.IsTrue(callLogger.Entries.Any(entry => entry.Level == LogLevel.Information));
        Assert.IsFalse(detectorLogger.Entries.Any(entry => entry.Level == LogLevel.Information));
        detector.Detect(image, null, null);
        Assert.IsTrue(detectorLogger.Entries.Any(entry => entry.Level == LogLevel.Information));

        var temporaryLogger = new RecordingLogger();
        image.ReadCheckBoxes(null, null, temporaryLogger);
        Assert.IsTrue(temporaryLogger.Entries.Any(entry => entry.Level == LogLevel.Debug && entry.Message.Contains("Loaded the embedded")));
        Assert.IsTrue(temporaryLogger.Entries.Any(entry => entry.Level == LogLevel.Information));

        detector.Dispose();
        var exception = Assert.Throws<Exception>(() => detector.Detect(image, null, callLogger));
        Assert.IsTrue(callLogger.Entries.Any(entry => entry.Level == LogLevel.Error && ReferenceEquals(entry.Exception, exception)));
    }
    #endregion

    #region CreateBitmap
    /// <summary>
    ///     Creates a grayscale bitmap filled with a single color.
    /// </summary>
    private static SKBitmap CreateBitmap(int width, int height, SKColor color)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Gray8, SKAlphaType.Opaque));
        bitmap.Erase(color);
        return bitmap;
    }
    #endregion

    #region RecordingLogger
    /// <summary>
    ///     Captures log entries for verification.
    /// </summary>
    private sealed class RecordingLogger : ILogger<CheckBoxDetector>
    {
        #region Properties
        /// <summary>
        ///     Gets the captured log entries.
        /// </summary>
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];
        #endregion

        #region BeginScope
        /// <summary>
        ///     Creates no scope for this logger.
        /// </summary>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        #endregion

        #region IsEnabled
        /// <summary>
        ///     Enables all log levels.
        /// </summary>
        public bool IsEnabled(LogLevel logLevel) => true;
        #endregion

        #region Log
        /// <summary>
        ///     Records a formatted log entry and its exception.
        /// </summary>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception), exception));
        }
        #endregion
    }
    #endregion
}