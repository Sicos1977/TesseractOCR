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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Pix;
using ZXing;
using ZXing.Common;
using ZXing.Rendering;

namespace TesseractOCR.Barcodes.Tests;

[TestClass]
public sealed class BarcodeExtensionsTests
{
    #region ReadBarcodes
    [TestMethod]
    [DataRow(BarcodeFormat.QR_CODE, "QR code value", 8)]
    [DataRow(BarcodeFormat.CODE_128, "CODE128-TEST-42", 24)]
    [DataRow(BarcodeFormat.EAN_13, "5901234123457", 32)]
    public void ReadBarcodesDecodesSupportedFormatsFromPix(BarcodeFormat format, string text, int depth)
    {
        using var image = CreateBarcode(text, format, depth);

        var result = image.ReadBarcodes(new[] { format }, tryHarder: true).Single();

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(format, result.Format);
        Assert.IsTrue(result.BoundingBox.Width > 0);
        Assert.IsTrue(result.BoundingBox.Height > 0);
        if (format != BarcodeFormat.QR_CODE)
            Assert.IsTrue(result.BoundingBox.Height > image.Height / 2, $"The 1D barcode bounds do not cover the bars: {result.BoundingBox}.");
    }

    [TestMethod]
    public void ReadBarcodesLogsDetectedCountWithoutBarcodeContents()
    {
        const string text = "private barcode value";
        using var image = CreateBarcode(text, BarcodeFormat.QR_CODE, 8);
        var logger = new RecordingLogger();

        var results = image.ReadBarcodes(new[] { BarcodeFormat.QR_CODE }, logger: logger);

        Assert.AreEqual(1, results.Count);
        Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Detected '1' barcode(s).")));
        Assert.IsFalse(logger.Entries.Any(entry => entry.Message.Contains(text)));
    }
    #endregion

    #region PixLuminanceSource
    [TestMethod]
    public unsafe void LuminanceRowsRespectLeptonicaWordAlignedStride()
    {
        using var image = Image.Create(5, 2, 8);
        var data = image.GetData();
        var pixels = (uint*)data.PixData;
        Data.SetDataByte(pixels, 0, 10);
        Data.SetDataByte(pixels, 4, 50);
        Data.SetDataByte(pixels, data.WordsPerLine * sizeof(uint), 105);

        var source = new PixLuminanceSource(image);

        Assert.AreEqual(10, source.Matrix[0]);
        Assert.AreEqual(50, source.Matrix[4]);
        Assert.AreEqual(105, source.Matrix[5]);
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
        var region = new BarcodeResult("x", BarcodeFormat.CODE_128, new Rect(2, 1, 4, 3));

        using var masked = source.MaskBarcodes(new[] { region });
        var maskedData = masked.GetData();
        var maskedPixels = (uint*)maskedData.PixData;

        Assert.AreEqual(255u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 3));
        Assert.AreEqual(0u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 8));
        Assert.AreEqual(0u, Data.GetDataByte(pixels, 2 * data.WordsPerLine * sizeof(uint) + 3));
    }
    #endregion

    #region CreateBarcode
    private static unsafe Image CreateBarcode(string value, BarcodeFormat format, int depth)
    {
        var writer = new BarcodeWriterPixelData
        {
            Format = format,
            Options = new EncodingOptions { Width = 480, Height = format == BarcodeFormat.QR_CODE ? 240 : 120, Margin = 8 }
        };
        var barcode = writer.Write(value);
        var image = Image.Create(barcode.Width, barcode.Height, depth == 8 ? 8 : 32);
        var data = image.GetData();
        var pixels = (uint*)data.PixData;
        for (var y = 0; y < barcode.Height; y++)
        {
            for (var x = 0; x < barcode.Width; x++)
            {
                var valueByte = barcode.Pixels[(y * barcode.Width + x) * 4];
                if (depth == 8)
                    Data.SetDataByte(pixels, y * data.WordsPerLine * sizeof(uint) + x, valueByte);
                else
                    Data.SetDataFourByte(pixels, y * data.WordsPerLine + x, Data.EncodeAsRGBA(valueByte, valueByte, valueByte, 255));
            }
        }

        if (depth != 24)
            return image;

        var bmp = Encode24BitBmp(barcode);
        image.Dispose();
        return Image.LoadFromMemory(bmp);
    }
    #endregion

    #region Encode24BitBmp
    private static byte[] Encode24BitBmp(PixelData pixels)
    {
        var rowStride = (pixels.Width * 3 + 3) & ~3;
        var imageSize = rowStride * pixels.Height;
        var bmp = new byte[54 + imageSize];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2), bmp.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), pixels.Width);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), pixels.Height);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(26), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(28), 24);
        BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(34), imageSize);

        for (var y = 0; y < pixels.Height; y++)
        {
            for (var x = 0; x < pixels.Width; x++)
            {
                var value = pixels.Pixels[(y * pixels.Width + x) * 4];
                var offset = 54 + (pixels.Height - y - 1) * rowStride + x * 3;
                bmp[offset] = value;
                bmp[offset + 1] = value;
                bmp[offset + 2] = value;
            }
        }
        return bmp;
    }
    #endregion

    #region RecordingLogger
    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new List<(LogLevel Level, string Message)>();

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
            Func<TState, Exception, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
    #endregion
}
