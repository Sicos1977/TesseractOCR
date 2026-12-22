//
// HocrPdfRendererTests.cs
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
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using TesseractOCR;
using TesseractOCR.Barcodes;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using Image = TesseractOCR.Pix.Image;
using ZXingCpp;

namespace TesseractOCR.Pdf.SkiaSharp.Test;

[TestClass]
public sealed class HocrPdfRendererTests
{
    #region Render
    [TestMethod]
    public unsafe void ProcessWithBarcodesCreatesColorSearchablePdfWithOcrAndDecodedBarcodeText()
    {
        var originalBytes = CreateInvoiceImage();
        using var image = Image.LoadFromMemory(originalBytes);
        using var engine = new Engine(System.IO.Path.Combine(System.AppContext.BaseDirectory, "tessdata"), Language.English);
        var processed = engine.ProcessWithBarcodes(image, new[] { BarcodeFormat.Code128 }, tryHarder: true);

        Assert.AreEqual("BC-123456", processed.Barcodes.Single().Text);
        Assert.IsTrue(processed.Hocr.Contains("INVOICE"), processed.Hocr);
        Assert.IsTrue(processed.Hocr.Contains("BC-123456"), processed.Hocr);
        using var pdf = new MemoryStream();
        var logger = new RecordingLogger();
        var pages = new[] { new HocrPdfPage(originalBytes, processed.Hocr), new HocrPdfPage(originalBytes, processed.Hocr) };
        HocrPdfRenderer.Render(pdf, pages, new HocrPdfOptions { Dpi = 72, JpegQuality = 100, Title = "Barcode scan", Author = "Tests" }, logger);

        Assert.IsTrue(pdf.Length > 0);
        var pdfBytes = pdf.ToArray();
        var extractedText = ReadPdfiumText(pdfBytes);
        Assert.IsTrue(extractedText.Contains("INVOICE"), extractedText);
        Assert.IsTrue(extractedText.Contains("BC-123456"), extractedText);
        var renderedPages = PdfImage.RenderPages(pdfBytes, 72, logger: logger).ToList();
        try
        {
            Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("Generated searchable PDF with '2' page(s).")));
            Assert.IsTrue(logger.Entries.Any(entry => entry.Level == LogLevel.Information && entry.Message.Contains("PDFium rendered '2' PDF page(s).")));
            Assert.AreEqual(2, renderedPages.Count);
            Assert.AreEqual(image.Width, renderedPages[0].Width);
            Assert.AreEqual(image.Height, renderedPages[0].Height);
            var data = renderedPages[0].GetData();
            var pixel = (uint*)data.PixData;
            var color = Data.GetDataFourByte(pixel, 200 * data.WordsPerLine + 20);
            Assert.IsTrue((color >> 24) > 170, $"The original red color channel was not retained: 0x{color:x8}.");
            Assert.IsTrue(((color >> 16) & 0xff) > 180, $"The original green color channel was not retained: 0x{color:x8}.");
        }
        finally
        {
            foreach (var rendered in renderedPages)
                rendered.Dispose();
        }
    }
    #endregion

    #region RecordingLogger
    private sealed class RecordingLogger : ILogger
    {
        public System.Collections.Generic.List<(LogLevel Level, string Message)> Entries { get; } = new System.Collections.Generic.List<(LogLevel Level, string Message)>();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) where TState : notnull
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }
    #endregion

    #region ReadPdfiumText
    private static string ReadPdfiumText(byte[] pdfBytes)
    {
        FPDF_InitLibrary();
        var document = FPDF_LoadMemDocument(pdfBytes, pdfBytes.Length, null);
        if (document == IntPtr.Zero)
            throw new InvalidOperationException("PDFium could not open the generated PDF.");

        try
        {
            var page = FPDF_LoadPage(document, 0);
            if (page == IntPtr.Zero)
                throw new InvalidOperationException("PDFium could not open the first page.");
            try
            {
                var textPage = FPDFText_LoadPage(page);
                if (textPage == IntPtr.Zero)
                    throw new InvalidOperationException("PDFium could not open the first page's text layer.");
                try
                {
                    var count = FPDFText_CountChars(textPage);
                    var buffer = new ushort[count + 1];
                    var length = FPDFText_GetText(textPage, 0, count, buffer);
                    var bytes = new byte[length * sizeof(ushort)];
                    Buffer.BlockCopy(buffer, 0, bytes, 0, bytes.Length);
                    return Encoding.Unicode.GetString(bytes).TrimEnd('\0');
                }
                finally
                {
                    FPDFText_ClosePage(textPage);
                }
            }
            finally
            {
                FPDF_ClosePage(page);
            }
        }
        finally
        {
            FPDF_CloseDocument(document);
        }
    }
    #endregion

    #region PdfiumImports
    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern void FPDF_InitLibrary();

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr FPDF_LoadMemDocument(byte[] data, int size, string? password);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern void FPDF_CloseDocument(IntPtr document);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern void FPDF_ClosePage(IntPtr page);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern IntPtr FPDFText_LoadPage(IntPtr page);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern int FPDFText_CountChars(IntPtr textPage);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern int FPDFText_GetText(IntPtr textPage, int startIndex, int count, [Out] ushort[] result);

    [DllImport("pdfium", CallingConvention = CallingConvention.Winapi)]
    private static extern void FPDFText_ClosePage(IntPtr textPage);
    #endregion

    #region CreateInvoiceImage
    private static byte[] CreateInvoiceImage()
    {
        using var bitmap = new SKBitmap(900, 320, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(205, 225, 250));
            using var textPaint = new SKPaint();
            textPaint.Color = SKColors.Black;
            textPaint.IsAntialias = true;
            using var font = new SKFont(SKTypeface.Default, 72, 1, 0);
            canvas.DrawText("INVOICE", 50, 105, SKTextAlign.Left, font, textPaint);

            using var creatorOptions = new ZXingCpp.CreatorOptions(BarcodeFormat.Code128, "");
            using var barcode = new ZXingCpp.Barcode("BC-123456", creatorOptions);
            using var writerOptions = new ZXingCpp.WriterOptions { Scale = 4, AddQuietZones = true };
            using var barcodeImage = barcode.ToImage(writerOptions);
            var barcodePixels = barcodeImage.ToArray();
            using var barcodeBitmap = new SKBitmap(barcodeImage.Width, barcodeImage.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            for (var y = 0; y < barcodeImage.Height; y++)
            {
                for (var x = 0; x < barcodeImage.Width; x++)
                {
                    var luminance = barcodePixels[y * barcodeImage.Width + x];
                    barcodeBitmap.SetPixel(x, y, new SKColor(luminance, luminance, luminance, 255));
                }
            }
            canvas.DrawBitmap(barcodeBitmap, new SKPoint(180, 160), new SKSamplingOptions(SKFilterMode.Nearest), null);
        }

        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }
    #endregion
}
