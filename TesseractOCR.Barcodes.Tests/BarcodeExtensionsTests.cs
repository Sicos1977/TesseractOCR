//
// BarcodeExtensionsTests.cs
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
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TesseractOCR.Pix;
using TesseractOCR.SkiaSharp;
using BarcodeFormat = ZXingCpp.BarcodeFormat;
using TesseractOCR.HOCR;

namespace TesseractOCR.Barcodes.Tests;

[TestClass]
public sealed class BarcodeExtensionsTests
{
    #region ReadBarcodes
    [TestMethod]
    [DataRow("QRCode", "QR code value")]
    [DataRow("Code128", "CODE128-TEST-42")]
    [DataRow("EAN13", "5901234123457")]
    public void ReadBarcodesDecodesSupportedFormatsFromBitmap(string formatName, string text)
    {
        var format = BarcodeFormat.Parse(formatName);
        using var image = CreateBarcode(text, format);

        var result = image.ReadBarcodes(new[] { format }, tryHarder: true).Single();

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(format, result.Format);
        Assert.IsTrue(result.BoundingBox.Width > 0);
        Assert.IsTrue(result.BoundingBox.Height > 0);
    }

    [TestMethod]
    public void ReadBarcodesDecodesProvidedDataMatrixImage()
    {
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "2d_matrix.jpg"));
        using var binarized = image.Binarize(80);
        using var scaled = binarized.Scale(2, 2);
        using var enlarged = scaled.ToSKBitmap();

        var result = enlarged.ReadBarcodes(new BarcodeReadOptions { TryHarder = true }, new[] { BarcodeFormat.DataMatrix }).Single();

        Assert.AreEqual("0203910001537446000434000100910", result.Text);
        Assert.AreEqual(BarcodeFormat.DataMatrix, result.Format);
    }

    [TestMethod]
    public void PureBarcodeReturnsNoBounds()
    {
        using var image = CreateBarcode("pure-data", BarcodeFormat.DataMatrix);
        var result = image.ReadBarcodes(new BarcodeReadOptions { PureBarcode = true, AutoRotate = false }, new[] { BarcodeFormat.DataMatrix }).Single();

        Assert.AreEqual("pure-data", result.Text);
        Assert.AreEqual(HocrRect.Empty, result.BoundingBox);
    }

    [TestMethod]
    public void ReadBarcodesLogsDetectedCountWithoutBarcodeContents()
    {
        const string text = "private barcode value";
        using var image = CreateBarcode(text, BarcodeFormat.QRCode);
        var logger = new RecordingLogger();

        var results = image.ReadBarcodes(new[] { BarcodeFormat.QRCode }, logger: logger);

        Assert.AreEqual(1, results.Count);
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Detected '1' barcode(s).")));
        Assert.IsFalse(logger.Entries.Any(entry => entry.Message.Contains(text)));
    }
    #endregion

    #region GetHocrDocumentWithBarcodes
    /// <summary>Returns the same barcode information in parsed hOCR through both workflow overloads.</summary>
    [TestMethod]
    public void GetHocrDocumentWithBarcodesReturnsDecodedData()
    {
        using var image = CreateBarcode("QR value", BarcodeFormat.QRCode);
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Enums.Language.English);
        var formats = new[] { BarcodeFormat.QRCode };
        var first = engine.GetHocrDocumentWithBarcodes(image, out var barcodes, formats);
        var second = engine.GetHocrDocumentWithBarcodes(image, out var otherBarcodes, new BarcodeReadOptions { TryHarder = true }, formats);

        Assert.AreEqual("QR value", barcodes.Single().Text);
        Assert.AreEqual("QR value", otherBarcodes.Single().Text);
        foreach (var document in new[] { first, second })
        {
            var word = document.Words.Single(item => item.Attributes.ContainsKey("data-barcode-format"));
            Assert.AreEqual("QR value", word.Text);
            Assert.AreEqual("QR Code", word.Attributes["data-barcode-format"]);
            Assert.IsNotNull(word.BoundingBox);
        }
    }
    #endregion

    #region MaskBarcodes
    [TestMethod]
    public void MaskBarcodesReturnsIndependentWhiteMaskedCopy()
    {
        using var source = new SKBitmap(12, 8, SKColorType.Rgba8888, SKAlphaType.Opaque);
        source.Erase(SKColors.Red);
        var region = new BarcodeResult("x", BarcodeFormat.Code128, new HocrRect(2, 1, 4, 3));

        using var masked = source.MaskBarcodes(new[] { region });

        Assert.AreEqual(source.ColorType, masked.ColorType);
        Assert.AreEqual(SKColors.White, masked.GetPixel(3, 2));
        Assert.AreEqual(SKColors.Red, masked.GetPixel(8, 2));
        Assert.AreEqual(SKColors.Red, source.GetPixel(3, 2));
    }
    #endregion

    #region CreateBarcode
    private static SKBitmap CreateBarcode(string value, BarcodeFormat format)
    {
        using var creatorOptions = new ZXingCpp.CreatorOptions(format, "");
        using var barcode = new ZXingCpp.Barcode(value, creatorOptions);
        using var writerOptions = new ZXingCpp.WriterOptions { Scale = 4, AddQuietZones = true };
        using var encoded = barcode.ToImage(writerOptions);
        var luminances = encoded.ToArray();
        var image = new SKBitmap(new SKImageInfo(encoded.Width, encoded.Height, SKColorType.Gray8, SKAlphaType.Opaque));
        for (var y = 0; y < encoded.Height; y++)
            Marshal.Copy(luminances, y * encoded.Width, IntPtr.Add(image.GetPixels(), y * image.RowBytes), encoded.Width);

        return image;
    }
    #endregion

    #region RecordingLogger
    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
    #endregion
}
