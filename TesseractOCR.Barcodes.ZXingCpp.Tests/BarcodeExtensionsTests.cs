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
using TesseractOCR.Barcodes.ZXingCpp;
using ZXingBarcodeFormat = global::ZXingCpp.BarcodeFormat;

namespace TesseractOCR.Barcodes.ZXingCpp.Tests;

[TestClass]
public sealed class BarcodeExtensionsTests
{
    #region ReadBarcodes
    [TestMethod]
    [DataRow("QRCode", "QR code value", 8)]
    [DataRow("Code128", "CODE128-TEST-42", 24)]
    [DataRow("EAN13", "5901234123457", 32)]
    public void ReadBarcodesDecodesSupportedFormatsFromPix(string formatName, string text, int depth)
    {
        var format = ZXingBarcodeFormat.Parse(formatName);
        using var image = CreateBarcode(text, format, depth);

        var result = image.ReadBarcodes(new[] { format }, tryHarder: true).Single();

        Assert.AreEqual(text, result.Text);
        Assert.AreEqual(format, result.Format);
        Assert.IsTrue(result.BoundingBox.Width > 0);
        Assert.IsTrue(result.BoundingBox.Height > 0);
        if (format != ZXingBarcodeFormat.QRCode)
            Assert.IsTrue(result.BoundingBox.Height > image.Height / 2, $"The 1D barcode bounds do not cover the bars: {result.BoundingBox}.");
    }

    [TestMethod]
    public void ReadBarcodesDecodesProvidedDataMatrixImage()
    {
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "2d_matrix.jpg"));
        using var binarized = image.Binarize(80);
        using var enlarged = binarized.Scale(2, 2);

        var result = enlarged.ReadBarcodes(new BarcodeReadOptions { TryHarder = true }, new[] { ZXingBarcodeFormat.DataMatrix }).Single();

        Assert.AreEqual("0203910001537446000434000100910", result.Text);
        Assert.AreEqual(ZXingBarcodeFormat.DataMatrix, result.Format);
    }

    [TestMethod]
    public void ReadBarcodesDecodesDebugBarcodePng()
    {
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "debug_barcode.png"));
        using var binarized = image.Binarize(80);

        var result = binarized.ReadBarcodes(new BarcodeReadOptions { TryHarder = true, PureBarcode = false}, new[] { ZXingBarcodeFormat.DataMatrix }).Single();

        Assert.AreEqual("0203910001537446000434000100910", result.Text);
        Assert.AreEqual(ZXingBarcodeFormat.DataMatrix, result.Format);
        Assert.IsTrue(result.BoundingBox.Width > 0);
        Assert.IsTrue(result.BoundingBox.Height > 0);
    }

    [TestMethod]
    public void ReadBarcodesLogsDetectedCountWithoutBarcodeContents()
    {
        const string text = "private barcode value";
        using var image = CreateBarcode(text, ZXingBarcodeFormat.QRCode, 8);
        var logger = new RecordingLogger();

        var results = image.ReadBarcodes(new[] { ZXingBarcodeFormat.QRCode }, logger: logger);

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

        using var image = CreateBarcode("abc", ZXingBarcodeFormat.Code39, 8);
        Assert.AreEqual(image.ReadBarcodes(new[] { ZXingBarcodeFormat.Code39 }).Single().Text,
            image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);
        Assert.AreEqual("ABC", image.ReadBarcodes(null, default).Single().Text);
        Assert.ThrowsExactly<ArgumentNullException>(() => image.ReadBarcodes((BarcodeReadOptions)null!, null));
    }

    [TestMethod]
    public void Code39ExtendedAndCheckDigitOptionsAffectDecoding()
    {
        using var extended = CreateBarcode("abc", ZXingBarcodeFormat.Code39, 8);
        var options = new BarcodeReadOptions { UseCode39ExtendedMode = false, AutoRotate = false };
        Assert.AreEqual("ABC", extended.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);
        options.UseCode39ExtendedMode = true;
        Assert.AreEqual("ABC", extended.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);

        using var checkedCode = CreateBarcode("ABCX", ZXingBarcodeFormat.Code39, 8);
        options.AssumeCode39CheckDigit = true;
        Assert.AreEqual("ABCX", checkedCode.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);
        options.AssumeCode39CheckDigit = false;
        Assert.AreEqual("ABCX", checkedCode.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);
    }

    [TestMethod]
    public void RelaxedCode39ReturnsInvalidExtendedSequenceOnlyWhenEnabled()
    {
        using var image = CreateBarcode("ABC$", ZXingBarcodeFormat.Code39, 8);
        var options = new BarcodeReadOptions { UseCode39ExtendedMode = true, UseCode39RelaxedExtendedMode = false, AutoRotate = false };
        Assert.AreEqual(1, image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Count);
        options.UseCode39RelaxedExtendedMode = true;
        Assert.AreEqual("ABC$", image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code39 }).Single().Text);
    }

        [TestMethod]
    public void CodabarOptionsPreserveNativeStartAndEndCharacters()
    {
        using var codabar = CreateBarcode("A12345B", ZXingBarcodeFormat.Codabar, 8);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual("A12345B", codabar.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Codabar }).Single().Text);
        options.ReturnCodabarStartEnd = true;
        Assert.AreEqual("A12345B", codabar.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Codabar }).Single().Text);
    }

    [TestMethod]
        public void PureBarcodeIsAppliedToDataMatrix()
    {
        using var image = CreateBarcode("pure-data", ZXingBarcodeFormat.DataMatrix, 8);
        var options = new BarcodeReadOptions { PureBarcode = true, AutoRotate = false };
        var result = image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.DataMatrix }).Single();
        Assert.AreEqual("pure-data", result.Text);
        Assert.AreEqual(Rect.Empty, result.BoundingBox);
        options.PureBarcode = false;
        Assert.IsTrue(image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.DataMatrix }).Single().BoundingBox.Width > 0);
    }

    [TestMethod]
    public void TryHarderFindsBarcodeOutsideDefaultScanRows()
    {
        using var barcode = CreateBarcode("TOP-OF-PAGE", ZXingBarcodeFormat.Code128, 8);
        using var image = PlaceAtTop(barcode);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual(0, image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code128 }).Count);
        options.TryHarder = true;
        Assert.AreEqual("TOP-OF-PAGE", image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code128 }).Single().Text);
        Assert.AreEqual("TOP-OF-PAGE", image.ReadBarcodes(new[] { ZXingBarcodeFormat.Code128 }, true).Single().Text);
    }

    [TestMethod]
    public void WorkflowOverloadsUseDecodingOptionsAndPreserveLegacyCalls()
    {
        using var image = CreateBarcode("A12345B", ZXingBarcodeFormat.Codabar, 8);
        using var engine = new Engine(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
        var formats = new[] { ZXingBarcodeFormat.Codabar };
        var options = new BarcodeReadOptions { ReturnCodabarStartEnd = true, AutoRotate = false };
        var result = engine.ProcessWithBarcodes(image, options, formats);
        Assert.AreEqual("A12345B", result.Barcodes.Single().Text);
        Assert.IsTrue(result.Hocr.Contains("A12345B"));
        var parsedWord = result.GetHocrDocument().Words.Single(word => word.Attributes.ContainsKey("data-barcode-format"));
        Assert.AreEqual("A12345B", parsedWord.Text);
        Assert.IsNotNull(parsedWord.BoundingBox);
        var direct = engine.GetHocrDocumentWithBarcodes(image, out var directBarcodes, options, formats);
        Assert.AreEqual("A12345B", directBarcodes.Single().Text);
        Assert.AreEqual("A12345B", direct.Words.Single(word => word.Attributes.ContainsKey("data-barcode-format")).Text);
        var defaultDocument = engine.GetHocrDocumentWithBarcodes(image, out var defaultDocumentBarcodes, formats);
        Assert.AreEqual("A12345B", defaultDocumentBarcodes.Single().Text);
        Assert.AreEqual("A12345B", defaultDocument.Words.Single(word => word.Attributes.ContainsKey("data-barcode-format")).Text);
        var hocr = engine.GetHOcrWithBarcodes(image, out var barcodes, options, formats);
        Assert.AreEqual("A12345B", barcodes.Single().Text);
        Assert.IsTrue(hocr.Contains("A12345B"));
        Assert.AreEqual("A12345B", engine.ProcessWithBarcodes(image, formats).Barcodes.Single().Text);
        engine.GetHOcrWithBarcodes(image, out var legacyBarcodes, formats);
        Assert.AreEqual("A12345B", legacyBarcodes.Single().Text);
        Assert.AreEqual("A12345B", engine.ProcessWithBarcodes(image, null, default).Barcodes.Single().Text);
        engine.GetHOcrWithBarcodes(image, out var defaultBarcodes, null, default);
        Assert.AreEqual("A12345B", defaultBarcodes.Single().Text);
    }

    [TestMethod]
    public void FormatSpecificOptionsDoNotChangeQrCodeResults()
    {
        using var image = CreateBarcode("unaffected", ZXingBarcodeFormat.QRCode, 8);
        var options = new BarcodeReadOptions
        {
            UseCode39ExtendedMode = false, UseCode39RelaxedExtendedMode = false,
            AssumeCode39CheckDigit = true, ReturnCodabarStartEnd = true, AssumeMSICheckDigit = true, AssumeGS1 = true
        };
        Assert.AreEqual("unaffected", image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.QRCode }).Single().Text);
        Assert.AreEqual(0, image.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code128 }).Count);
    }

    [TestMethod]
    public void AutoRotateFindsVerticalBarcodeWithoutTryHarder()
    {
        using var horizontal = CreateBarcode("ROTATE-TEST", ZXingBarcodeFormat.Code128, 8);
        using var vertical = RotateClockwise(horizontal);
        var options = new BarcodeReadOptions { AutoRotate = false };
        Assert.AreEqual(0, vertical.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code128 }).Count);
        options.AutoRotate = true;
        Assert.AreEqual("ROTATE-TEST", vertical.ReadBarcodes(options, new[] { ZXingBarcodeFormat.Code128 }).Single().Text);
        Assert.AreEqual("ROTATE-TEST", vertical.ReadBarcodes(new[] { ZXingBarcodeFormat.Code128 }).Single().Text);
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
        var region = new BarcodeResult("x", ZXingBarcodeFormat.Code128, new Rect(2, 1, 4, 3));

        using var masked = source.MaskBarcodes(new[] { region });
        var maskedData = masked.GetData();
        var maskedPixels = (uint*)maskedData.PixData;

        Assert.AreEqual(255u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 3));
        Assert.AreEqual(0u, Data.GetDataByte(maskedPixels, 2 * maskedData.WordsPerLine * sizeof(uint) + 8));
        Assert.AreEqual(0u, Data.GetDataByte(pixels, 2 * data.WordsPerLine * sizeof(uint) + 3));
    }
    #endregion

	#region CreateBarcode
	private static unsafe Image CreateBarcode(string value, ZXingBarcodeFormat format, int depth)
	{
		using var creatorOptions = new global::ZXingCpp.CreatorOptions(format, "");
		using var barcode = new global::ZXingCpp.Barcode(value, creatorOptions);
		using var writerOptions = new global::ZXingCpp.WriterOptions { Scale = 4, AddQuietZones = true };
		using var encoded = barcode.ToImage(writerOptions);
		var pixels = encoded.ToArray();
		var image = Image.Create(encoded.Width, encoded.Height, depth == 8 ? 8 : 32);
		var data = image.GetData();
		var destination = (uint*)data.PixData;
		for (var y = 0; y < encoded.Height; y++)
		{
			for (var x = 0; x < encoded.Width; x++)
			{
				var valueByte = pixels[y * encoded.Width + x];
				if (depth == 8)
					Data.SetDataByte(destination, y * data.WordsPerLine * sizeof(uint) + x, valueByte);
				else
					Data.SetDataFourByte(destination, y * data.WordsPerLine + x, Data.EncodeAsRGBA(valueByte, valueByte, valueByte, 255));
			}
		}

		if (depth != 24)
			return image;

		var bmp = Encode24BitBmp(pixels, encoded.Width, encoded.Height);
		image.Dispose();
		return Image.LoadFromMemory(bmp);
	}
	#endregion

	#region Encode24BitBmp
	private static byte[] Encode24BitBmp(byte[] pixels, int width, int height)
	{
		var rowStride = (width * 3 + 3) & ~3;
		var imageSize = rowStride * height;
		var bmp = new byte[54 + imageSize];
		bmp[0] = (byte)'B';
		bmp[1] = (byte)'M';
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(2), bmp.Length);
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(10), 54);
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14), 40);
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), width);
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), height);
		BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(26), 1);
		BinaryPrimitives.WriteInt16LittleEndian(bmp.AsSpan(28), 24);
		BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(34), imageSize);

		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
			{
				var value = pixels[y * width + x];
				var offset = 54 + (height - y - 1) * rowStride + x * 3;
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
