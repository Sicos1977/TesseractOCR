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
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Enums;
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
    public void ReadBarcodesDecodesProvidedDataMatrixImage()
    {
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "2d_matrix.jpg"));
        using var binarized = image.Binarize(80);
        using var enlarged = binarized.Scale(2, 2);

        var result = enlarged.ReadBarcodes(new BarcodeReadOptions { TryHarder = true }, new[] { BarcodeFormat.DATA_MATRIX }).Single();

        Assert.AreEqual("0203910001537446000434000100910", result.Text);
        Assert.AreEqual(BarcodeFormat.DATA_MATRIX, result.Format);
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

    #region BarcodeReadOptions
    [TestMethod]
    public void DefaultsMatchLegacyReader()
    {
        var options = new BarcodeReadOptions();
        Assert.IsFalse(options.TryHarder);
        Assert.IsFalse(options.PureBarcode);
        Assert.IsTrue(options.UseCode39ExtendedMode);
        Assert.IsTrue(options.UseCode39RelaxedExtendedMode);
        Assert.IsFalse(options.AssumeCode39CheckDigit);
        Assert.IsFalse(options.ReturnCodabarStartEnd);
        Assert.IsFalse(options.AssumeGS1);
        Assert.IsFalse(options.AssumeMSICheckDigit);
        Assert.IsTrue(options.AutoRotate);

        using var image = CreateBarcode("abc", BarcodeFormat.CODE_39, 8);
        Assert.AreEqual(image.ReadBarcodes(new[] { BarcodeFormat.CODE_39 }).Single().Text,
            image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);
        Assert.AreEqual("abc", image.ReadBarcodes(null, default).Single().Text);
        Assert.ThrowsExactly<ArgumentNullException>(() => image.ReadBarcodes((BarcodeReadOptions)null!, null));
    }

    [TestMethod]
    public void Code39ExtendedAndCheckDigitOptionsAffectDecoding()
    {
        using var extended = CreateBarcode("abc", BarcodeFormat.CODE_39, 8);
        var options = new BarcodeReadOptions { UseCode39ExtendedMode = false, AutoRotate = false };
        Assert.AreEqual("+A+B+C", extended.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);
        options.UseCode39ExtendedMode = true;
        Assert.AreEqual("abc", extended.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);

        using var checkedCode = CreateBarcode("ABCX", BarcodeFormat.CODE_39, 8);
        options.AssumeCode39CheckDigit = true;
        Assert.AreEqual("ABC", checkedCode.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);
        options.AssumeCode39CheckDigit = false;
        Assert.AreEqual("ABCX", checkedCode.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);
    }

    [TestMethod]
    public void RelaxedCode39ReturnsInvalidExtendedSequenceOnlyWhenEnabled()
    {
        using var image = CreateBarcode("ABC$", BarcodeFormat.CODE_39, 8);
        var options = new BarcodeReadOptions { UseCode39ExtendedMode = true, UseCode39RelaxedExtendedMode = false, AutoRotate = false };
        Assert.AreEqual(0, image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Count);
        options.UseCode39RelaxedExtendedMode = true;
        Assert.AreEqual("ABC$", image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_39 }).Single().Text);
    }

    [TestMethod]
    public void CodabarAndGs1OptionsChangeTheirFormatsOnly()
    {
        using var codabar = CreateBarcode("A12345B", BarcodeFormat.CODABAR, 8);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual("12345", codabar.ReadBarcodes(options, new[] { BarcodeFormat.CODABAR }).Single().Text);
        options.ReturnCodabarStartEnd = true;
        Assert.AreEqual("A12345B", codabar.ReadBarcodes(options, new[] { BarcodeFormat.CODABAR }).Single().Text);

        using var gs1 = CreateBarcode("\u00f10112345678901231", BarcodeFormat.CODE_128, 8);
        Assert.AreEqual("0112345678901231", gs1.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Single().Text);
        options.AssumeGS1 = true;
        Assert.AreEqual("]C10112345678901231", gs1.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Single().Text);
        Assert.AreEqual(0, gs1.ReadBarcodes(options, new[] { BarcodeFormat.QR_CODE }).Count);
    }

    [TestMethod]
    public void MsiCheckDigitIsValidatedAndRetained()
    {
        using var valid = CreateBarcode("123455", BarcodeFormat.MSI, 8);
        using var invalid = CreateBarcode("123456", BarcodeFormat.MSI, 8);
        var options = new BarcodeReadOptions { AssumeMSICheckDigit = true, AutoRotate = false };
        Assert.AreEqual("123455", valid.ReadBarcodes(options, new[] { BarcodeFormat.MSI }).Single().Text);
        Assert.AreEqual(0, invalid.ReadBarcodes(options, new[] { BarcodeFormat.MSI }).Count);
        options.AssumeMSICheckDigit = false;
        Assert.AreEqual("123456", invalid.ReadBarcodes(options, new[] { BarcodeFormat.MSI }).Single().Text);
    }

    [TestMethod]
    public void PureBarcodeIsAppliedToDataMatrix()
    {
        using var image = CreateBarcode("pure-data", BarcodeFormat.DATA_MATRIX, 8);
        var options = new BarcodeReadOptions { PureBarcode = true, AutoRotate = false };
        var result = image.ReadBarcodes(options, new[] { BarcodeFormat.DATA_MATRIX }).Single();
        Assert.AreEqual("pure-data", result.Text);
        Assert.AreEqual(Rect.Empty, result.BoundingBox);
        options.PureBarcode = false;
        Assert.IsTrue(image.ReadBarcodes(options, new[] { BarcodeFormat.DATA_MATRIX }).Single().BoundingBox.Width > 0);
    }

    [TestMethod]
    public void TryHarderFindsBarcodeOutsideDefaultScanRows()
    {
        using var barcode = CreateBarcode("TOP-OF-PAGE", BarcodeFormat.CODE_128, 8);
        using var image = PlaceAtTop(barcode);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual(0, image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Count);
        options.TryHarder = true;
        Assert.AreEqual("TOP-OF-PAGE", image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Single().Text);
        Assert.AreEqual("TOP-OF-PAGE", image.ReadBarcodes(new[] { BarcodeFormat.CODE_128 }, true).Single().Text);
    }

    [TestMethod]
    public void WorkflowOverloadsUseDecodingOptionsAndPreserveLegacyCalls()
    {
        using var image = CreateBarcode("A12345B", BarcodeFormat.CODABAR, 8);
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var formats = new[] { BarcodeFormat.CODABAR };
        var options = new BarcodeReadOptions { ReturnCodabarStartEnd = true, AutoRotate = false };
        var result = engine.ProcessWithBarcodes(image, options, formats);
        Assert.AreEqual("A12345B", result.Barcodes.Single().Text);
        Assert.IsTrue(result.Hocr.Contains("A12345B"));
        var hocr = engine.GetHOcrWithBarcodes(image, out var barcodes, options, formats);
        Assert.AreEqual("A12345B", barcodes.Single().Text);
        Assert.IsTrue(hocr.Contains("A12345B"));
        Assert.AreEqual("12345", engine.ProcessWithBarcodes(image, formats).Barcodes.Single().Text);
        engine.GetHOcrWithBarcodes(image, out var legacyBarcodes, formats);
        Assert.AreEqual("12345", legacyBarcodes.Single().Text);
        Assert.AreEqual("12345", engine.ProcessWithBarcodes(image, null, default).Barcodes.Single().Text);
        engine.GetHOcrWithBarcodes(image, out var defaultBarcodes, null, default);
        Assert.AreEqual("12345", defaultBarcodes.Single().Text);
    }

    [TestMethod]
    public void FormatSpecificOptionsDoNotChangeQrCodeResults()
    {
        using var image = CreateBarcode("unaffected", BarcodeFormat.QR_CODE, 8);
        var options = new BarcodeReadOptions
        {
            UseCode39ExtendedMode = false, UseCode39RelaxedExtendedMode = false,
            AssumeCode39CheckDigit = true, ReturnCodabarStartEnd = true, AssumeMSICheckDigit = true, AssumeGS1 = true
        };
        Assert.AreEqual("unaffected", image.ReadBarcodes(options, new[] { BarcodeFormat.QR_CODE }).Single().Text);
        Assert.AreEqual(0, image.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Count);
    }

    [TestMethod]
    public void AutoRotateFindsVerticalBarcodeWithoutTryHarder()
    {
        using var horizontal = CreateBarcode("ROTATE-TEST", BarcodeFormat.CODE_128, 8);
        using var vertical = RotateClockwise(horizontal);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual(0, vertical.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Count);
        options.AutoRotate = true;
        Assert.AreEqual("ROTATE-TEST", vertical.ReadBarcodes(options, new[] { BarcodeFormat.CODE_128 }).Single().Text);
        Assert.AreEqual("ROTATE-TEST", vertical.ReadBarcodes(new[] { BarcodeFormat.CODE_128 }).Single().Text);
    }
    #endregion

    #region PlaceAtTop
    private static unsafe Image PlaceAtTop(Image source)
    {
        var image = Image.Create(source.Width, source.Height * 8, 8);
        var data = image.GetData();
        var sourceData = source.GetData();
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var value = y < source.Height
                ? Data.GetDataByte((uint*)sourceData.PixData, y * sourceData.WordsPerLine * sizeof(uint) + x)
                : 255u;
            Data.SetDataByte((uint*)data.PixData, y * data.WordsPerLine * sizeof(uint) + x, value);
        }
        return image;
    }
    #endregion

    #region RotateClockwise
    private static unsafe Image RotateClockwise(Image source)
    {
        var rotated = Image.Create(source.Height, source.Width, 8);
        var sourceData = source.GetData();
        var destinationData = rotated.GetData();
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
        {
            var value = Data.GetDataByte((uint*)sourceData.PixData, y * sourceData.WordsPerLine * sizeof(uint) + x);
            Data.SetDataByte((uint*)destinationData.PixData, x * destinationData.WordsPerLine * sizeof(uint) + source.Height - y - 1, value);
        }
        return rotated;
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
