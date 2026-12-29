//
// ZXingCppBarcodeExtensionsTests.cs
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
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Pix;
using BarcodeFormat = ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes.Tests;

[TestClass]
public sealed class ZXingCppBarcodeExtensionsTests
{
    #region ReadBarcodes
    [TestMethod]
    [DataRow("QRCode", "QR code value")]
    [DataRow("Code128", "CODE128-TEST-42")]
    [DataRow("EAN13", "5901234123457")]
    public void ReadBarcodesDecodesSupportedFormatsFromPix(string formatName, string text)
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
        using var enlarged = binarized.Scale(2, 2);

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
        Assert.AreEqual(Rect.Empty, result.BoundingBox);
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
    public unsafe void MaskBarcodesReturnsIndependentWhiteMaskedCopy()
    {
        using var source = Image.Create(12, 8, 8);
        var data = source.GetData();
        var pixels = (uint*)data.PixData;
        Data.SetDataByte(pixels, 2 * data.WordsPerLine * sizeof(uint) + 3, 0);
        var region = new BarcodeResult("x", BarcodeFormat.Code128, new TesseractOCR.Rect(2, 1, 4, 3));

        using var masked = source.MaskBarcodes(new[] { region });
        var maskedData = masked.GetData();
        var maskedPixels = (uint*)maskedData.PixData;

        Assert.AreEqual(255u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 3));
        Assert.AreEqual(0u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 8));
        Assert.AreEqual(0u, Data.GetDataByte(pixels, 2 * data.WordsPerLine * sizeof(uint) + 3));
    }
    #endregion

    #region CreateBarcode
    private static unsafe Image CreateBarcode(string value, BarcodeFormat format)
    {
        using var creatorOptions = new ZXingCpp.CreatorOptions(format, "");
        using var barcode = new ZXingCpp.Barcode(value, creatorOptions);
        using var writerOptions = new ZXingCpp.WriterOptions { Scale = 4, AddQuietZones = true };
        using var encoded = barcode.ToImage(writerOptions);
        var luminances = encoded.ToArray();
        var image = Image.Create(encoded.Width, encoded.Height, 8);
        var data = image.GetData();
        var pixels = (uint*)data.PixData;
        for (var y = 0; y < encoded.Height; y++)
        for (var x = 0; x < encoded.Width; x++)
            Data.SetDataByte(pixels, y * data.WordsPerLine * sizeof(uint) + x, luminances[y * encoded.Width + x]);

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
