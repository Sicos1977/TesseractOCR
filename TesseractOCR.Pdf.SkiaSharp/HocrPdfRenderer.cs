//
// HocrPdfRenderer.cs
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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using TesseractOCR.Pix;

namespace TesseractOCR.Pdf.SkiaSharp;

/// <summary>
///     Renders original-color image backgrounds with invisible, searchable text from hOCR.
/// </summary>
public static class HocrPdfRenderer
{
    #region Render
    /// <summary>
    ///     Creates a searchable PDF from one original Pix image and its hOCR.
    /// </summary>
    /// <param name="output">The writable stream that receives the PDF document; it remains open.</param>
    /// <param name="image">The original image used as the page background; it remains caller-owned.</param>
    /// <param name="hocr">The hOCR text that supplies the searchable text layer.</param>
    /// <param name="options">Optional PDF metadata and rendering settings.</param>
    /// <param name="logger">The optional logger used to report PDF generation progress and errors.</param>
    public static void Render(Stream output, Image image, string hocr, HocrPdfOptions? options = null, ILogger? logger = null)
    {
        Render(output, new[] { new HocrPdfPage(image, hocr) }, options, logger);
    }

    /// <summary>
    ///     Creates a searchable PDF from original encoded image bytes and hOCR.
    /// </summary>
    /// <param name="output">The writable stream that receives the PDF document; it remains open.</param>
    /// <param name="imageBytes">The encoded original image used as the page background.</param>
    /// <param name="hocr">The hOCR text that supplies the searchable text layer.</param>
    /// <param name="options">Optional PDF metadata and rendering settings.</param>
    /// <param name="logger">The optional logger used to report PDF generation progress and errors.</param>
    public static void Render(Stream output, byte[] imageBytes, string hocr, HocrPdfOptions? options = null, ILogger? logger = null)
    {
        Render(output, new[] { new HocrPdfPage(imageBytes, hocr) }, options, logger);
    }

    /// <summary>
    ///     Creates a multi-page searchable PDF from original raster pages and their hOCR documents.
    /// </summary>
    /// <param name="output">The writable stream that receives the PDF document; it remains open.</param>
    /// <param name="pages">The source images and corresponding hOCR documents to render.</param>
    /// <param name="options">Optional PDF metadata and rendering settings.</param>
    /// <param name="logger">The optional logger used to report PDF generation progress and errors.</param>
    public static void Render(Stream output, IEnumerable<HocrPdfPage> pages, HocrPdfOptions? options = null, ILogger? logger = null)
    {
        if (output == null)
            throw new ArgumentNullException(nameof(output));
        if (!output.CanWrite)
            throw new ArgumentException("The output stream must be writable.", nameof(output));
        if (pages == null)
            throw new ArgumentNullException(nameof(pages));

        options ??= new HocrPdfOptions();
        ValidateOptions(options);
        logger?.LogDebug("Starting searchable PDF generation at '{Dpi}' DPI.", options.Dpi);
        try
        {
            var metadata = new SKDocumentPdfMetadata
            {
                EncodingQuality = options.JpegQuality,
                Title = options.Title,
                Author = options.Author
            };
            using var document = SKDocument.CreatePdf(output, metadata);
            if (document == null)
                throw new InvalidOperationException("SkiaSharp could not create the PDF document.");

            var pageCount = 0;
            foreach (var page in pages)
            {
                if (page == null)
                    throw new ArgumentException("A page collection cannot contain null entries.", nameof(pages));
                logger?.LogDebug("Adding searchable PDF page '{PageNumber}'.", pageCount + 1);
                using var bitmap = CreateBitmap(page);
                DrawPage(document, bitmap, page.Hocr, options.Dpi);
                pageCount++;
            }

            if (pageCount == 0)
                throw new ArgumentException("At least one page is required.", nameof(pages));
            document.Close();
            logger?.LogInformation("Generated searchable PDF with '{PageCount}' page(s).", pageCount);
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Searchable PDF generation failed.");
            throw;
        }
    }
    #endregion

    #region ValidateOptions
    private static void ValidateOptions(HocrPdfOptions options)
    {
        if (options.Dpi <= 0)
            throw new ArgumentOutOfRangeException(nameof(options.Dpi), "DPI must be positive.");
        if (options.JpegQuality < 0 || options.JpegQuality > 100)
            throw new ArgumentOutOfRangeException(nameof(options.JpegQuality), "JPEG quality must be between 0 and 100.");
    }
    #endregion

    #region CreateBitmap
    private static SKBitmap CreateBitmap(HocrPdfPage page)
    {
        if (page.ImageBytes != null)
        {
            var decoded = SKBitmap.Decode(page.ImageBytes);
            return decoded ?? throw new InvalidDataException("The encoded image bytes could not be decoded.");
        }

        return CreateBitmap(page.Image ?? throw new InvalidOperationException("The PDF page has no source image."));
    }
    #endregion

    #region CreateBitmap
    private static unsafe SKBitmap CreateBitmap(Image image)
    {
        var bitmap = new SKBitmap(image.Width, image.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        try
        {
            var data = image.GetData();
            var pixels = (uint*)data.PixData;
            var wordsPerLine = data.WordsPerLine;
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    var red = 255;
                    var green = 255;
                    var blue = 255;
                    var alpha = 255;
                    if (image.Colormap != null)
                    {
                        var index = GetIndexedPixel(pixels, image.Depth, wordsPerLine, x, y);
                        var color = image.Colormap[index];
                        red = color.Red;
                        green = color.Green;
                        blue = color.Blue;
                    }
                    else if (image.Depth == 1)
                    {
                        var bit = Data.GetDataBit(pixels, y * wordsPerLine * 32 + x);
                        red = green = blue = bit == 0 ? 255 : 0;
                    }
                    else if (image.Depth == 8)
                    {
                        var value = (int)Data.GetDataByte(pixels, y * wordsPerLine * sizeof(uint) + x);
                        red = green = blue = value;
                    }
                    else if (image.Depth == 16)
                    {
                        var value = (int)(Data.GetDataTwoByte(pixels, y * wordsPerLine * 2 + x) >> 8);
                        red = green = blue = value;
                    }
                    else if (image.Depth == 32)
                    {
                        var rgba = Data.GetDataFourByte(pixels, y * wordsPerLine + x);
                        red = (int)(rgba >> 24 & 0xff);
                        green = (int)(rgba >> 16 & 0xff);
                        blue = (int)(rgba >> 8 & 0xff);
                        alpha = (int)(rgba & 0xff);
                    }
                    else
                    {
                        throw new NotSupportedException($"The {image.Depth}-bit Pix image format is not supported.");
                    }

                    bitmap.SetPixel(x, y, new SKColor((byte)red, (byte)green, (byte)blue, (byte)alpha));
                }
            }
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }
    #endregion

    #region GetIndexedPixel
    private static unsafe int GetIndexedPixel(uint* pixels, int depth, int wordsPerLine, int x, int y)
    {
        var index = depth switch
        {
            1 => Data.GetDataBit(pixels, y * wordsPerLine * 32 + x),
            2 => Data.GetDataDIBit(pixels, y * wordsPerLine * 16 + x),
            4 => Data.GetDataQBit(pixels, y * wordsPerLine * 8 + x),
            8 => Data.GetDataByte(pixels, y * wordsPerLine * sizeof(uint) + x),
            _ => throw new NotSupportedException($"The {depth}-bit colormap is not supported.")
        };
        return checked((int)index);
    }
    #endregion

    #region DrawPage
    private static void DrawPage(SKDocument document, SKBitmap bitmap, string hocr, int dpi)
    {
        var pageBox = GetPageBox(hocr, bitmap.Width, bitmap.Height);
        var scaleX = 72f / dpi;
        var pageWidth = bitmap.Width * scaleX;
        var pageHeight = bitmap.Height * scaleX;
        var canvas = document.BeginPage(pageWidth, pageHeight);
        using var backgroundPaint = new SKPaint { IsAntialias = true };
        canvas.DrawBitmap(bitmap, new SKRect(0, 0, pageWidth, pageHeight), new SKSamplingOptions(SKFilterMode.Linear), backgroundPaint);
        DrawTextLayer(canvas, hocr, pageBox, pageWidth, pageHeight);
        document.EndPage();
    }
    #endregion

    #region GetPageBox
    private static Box GetPageBox(string hocr, int imageWidth, int imageHeight)
    {
        var document = LoadHocr(hocr);
        var page = document.Descendants().FirstOrDefault(element =>
            element.Name.LocalName == "div" && HasClass(element, "ocr_page"));
        if (page == null)
            throw new FormatException("The hOCR document does not contain an ocr_page element.");
        var title = (string?)page.Attribute("title");
        return title == null ? new Box(0, 0, imageWidth, imageHeight) : ParseBox(title);
    }
    #endregion

    #region DrawTextLayer
    private static void DrawTextLayer(SKCanvas canvas, string hocr, Box pageBox, float pageWidth, float pageHeight)
    {
        var document = LoadHocr(hocr);
        var scaleX = pageWidth / pageBox.Width;
        var scaleY = pageHeight / pageBox.Height;
        using var paint = new SKPaint { Color = SKColors.Transparent, IsAntialias = true };

        foreach (var word in document.Descendants().Where(element => HasClass(element, "ocrx_word")))
        {
            var text = word.Value;
            if (string.IsNullOrWhiteSpace(text))
                continue;

            var title = (string?)word.Attribute("title") ?? throw new FormatException("An ocrx_word element has no title attribute.");
            var box = ParseBox(title);
            var x = (box.X1 - pageBox.X1) * scaleX;
            var y = (box.Y2 - pageBox.Y1) * scaleY;
            var width = box.Width * scaleX;
            var height = box.Height * scaleY;
            if (width <= 0 || height <= 0)
                continue;

            using var font = new SKFont(SKTypeface.Default, height, 1, 0);
            var measuredWidth = font.MeasureText(text, paint);
            if (measuredWidth <= 0)
                continue;

            var baseline = y - font.Metrics.Descent;
            canvas.Save();
            canvas.Translate(x, baseline);
            canvas.Scale(width / measuredWidth, 1);
            canvas.DrawText(text, 0, 0, SKTextAlign.Left, font, paint);
            canvas.Restore();
        }
    }
    #endregion

    #region LoadHocr
    private static XDocument LoadHocr(string hocr)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));
        using var input = new StringReader(hocr);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
        return XDocument.Load(reader);
    }
    #endregion

    #region ParseBox
    private static Box ParseBox(string title)
    {
        var bbox = title.Split(';').Select(part => part.Trim()).FirstOrDefault(part => part.StartsWith("bbox ", StringComparison.Ordinal));
        if (bbox == null)
            throw new FormatException("An hOCR title does not contain a bbox.");
        var values = bbox.Substring(5).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length != 4 || !int.TryParse(values[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x1) ||
            !int.TryParse(values[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y1) ||
            !int.TryParse(values[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x2) ||
            !int.TryParse(values[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y2) || x2 <= x1 || y2 <= y1)
            throw new FormatException("An hOCR bbox has invalid coordinates.");
        return new Box(x1, y1, x2, y2);
    }
    #endregion

    #region HasClass
    private static bool HasClass(XElement element, string className)
    {
        var value = (string?)element.Attribute("class");
        return value != null && value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains(className);
    }
    #endregion

    #region Box
    private readonly struct Box
    {
        public Box(int x1, int y1, int x2, int y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }

        public int X1 { get; }
        public int Y1 { get; }
        public int X2 { get; }
        public int Y2 { get; }
        public int Width => X2 - X1;
        public int Height => Y2 - Y1;
    }
    #endregion
}
