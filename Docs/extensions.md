# Optional extension packages

This page documents the extension methods provided by the optional Drawing, ImageMagick, SkiaSharp, barcode, checkbox, handwriting, hOCR and PDF packages. They are separate from the `TesseractOCR` core package: add only the packages needed by your application. The barcode package uses ZXingCpp and includes native barcode runtimes.

## ImageMagick and SkiaSharp image bridges

For Magick.NET Q8 images, install `TesseractOCR.ImageMagick` and import `TesseractOCR.ImageMagick`: `magickImage.ToPix()` and `pix.ToMagickImage()` convert both ways. For SKBitmap, install `TesseractOCR.SkiaSharp` and import `TesseractOCR.SkiaSharp`: `bitmap.ToPix(dpi: 300)` and `pix.ToSKBitmap()` convert both ways. Both packages target .NET Standard 2.0 and 2.1 without PDF or preprocessing dependencies.

All results are independent, caller-owned disposable copies. Incoming transparency is composited on white; reverse conversion is opaque. See the [image conversion guide](image-conversions.md) for a package-selection table, examples, pixel formats, DPI and native deployment requirements. `MagickImageExtensions` moved from AdaptivePreprocessor into the ImageMagick bridge; update imports to `TesseractOCR.ImageMagick`. AdaptivePreprocessor depends on the bridge transitively.

## Windows Bitmap extensions

`TesseractOCR.Drawing` targets .NET Framework 4.8, .NET Standard 2.0 and .NET Standard 2.1. All targets remain Windows-only; .NET Standard specifies API compatibility, not operating-system support. Consuming applications must satisfy the runtime requirements of the resolved dependencies.

```powershell
dotnet add package TesseractOCR.Drawing
```

```csharp
using System.Drawing;
using TesseractOCR.Drawing;

using var bitmap = new Bitmap(@"C:\scans\invoice.bmp");
using var image = bitmap.ToPix();
using var result = image.ToBitmap();
```

Both methods copy pixels directly without image encoding and return independent, caller-owned disposable images. The source remains unchanged and is not disposed. `ToPix` accepts 1/4/8-bit indexed and 24/32-bit RGB/ARGB/PARGB bitmaps, expands palettes to 32-bit RGB, and composites transparency over white for OCR. `ToBitmap` accepts all Pix depths (1/2/4/8/16/32), including colormaps, and returns an opaque 32-bit RGB bitmap; Pix alpha is ignored. DPI is copied where known, rounded to whole DPI for Pix. Other metadata is not copied. This package works only on Windows and does not add System.Drawing dependencies to the core package. See the [package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.Drawing) for format, metadata and platform details.

## Checkbox extensions

Install `TesseractOCR.CheckBoxes` to detect checked and unchecked boxes with the bundled ONNX model. Use `image.ReadCheckBoxes(detector)` for detection, or `engine.ProcessWithCheckBoxes(image, detector)` to mask checkboxes for OCR and insert their states into hOCR. Set `CheckBoxOptions.ValueFormat` to `CheckBoxValueFormat.Numeric` for `1`/`0`; the default is `true`/`false`. See the [package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.CheckBoxes) for model details, licensing, options, and examples. The bundled model is treated as AGPL-3.0; the core package remains separate.

## Handwriting extensions

Install `TesseractOCR.Handwriting.English` to read English handwriting with the bundled PaddleOCR ONNX models. `engine.ProcessWithHandwriting(image, recognizer)` returns the handwriting zones and hOCR in which they are marked with `data-handwriting="true"`. The models cannot tell handwriting from print; lines that Tesseract reads confidently are treated as print. See the [package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.Handwriting.English) for options and limitations.

For Dutch and other Latin-script languages, install `TesseractOCR.Handwriting.Latin` and explicitly pass a recognizer from `LatinHandwritingRecognizer.Create()` to the shared handwriting extensions. Without a supplied recognizer those extensions use the English model. See the [Latin package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.Handwriting.Latin) for examples and limitations.

## hOCR parser

Install `TesseractOCR.HOCR` to parse Tesseract hOCR into pages, blocks, paragraphs, lines, words and symbols. Use `page.GetHocrDocument()` on a recognized page, or `HocrParser.Parse` / `HocrParser.ParseFile` for existing hOCR. See the [package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.HOCR) for the model and limitations.

The barcode, checkbox and handwriting packages depend on the parser. Their processing results retain `Hocr` as a string and offer `GetHocrDocument()` to parse it without repeating OCR. The corresponding engine methods `GetHocrDocumentWithBarcodes`, `GetHocrDocumentWithCheckBoxes`, and `GetHocrDocumentWithHandwriting` return a parsed document and detected results. Parsing errors are reported as exceptions.

## Barcode extensions

Install `TesseractOCR.Barcodes` and import `TesseractOCR.Barcodes`, `TesseractOCR.Pix`, and `ZXingCpp`:

```powershell
dotnet add package TesseractOCR.Barcodes
```

### ReadBarcodes

```csharp
IReadOnlyList<BarcodeResult> barcodes = image.ReadBarcodes(
	formats: new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128, BarcodeFormat.EAN13 },
	tryHarder: true);
```

`ReadBarcodes` returns an empty collection when no symbols are found. `formats` is optional; when supplied, only those ZXingCpp formats are attempted. `tryHarder` asks ZXingCpp to spend more effort on difficult images. For additional decoding options, use the overload shared by all three barcode APIs:

```csharp
var options = new BarcodeReadOptions
{
    TryHarder = true,
    AutoRotate = false,
    UseCode39ExtendedMode = false,
    UseCode39RelaxedExtendedMode = false
};
var barcodes = image.ReadBarcodes(options, formats: null);
var result = engine.ProcessWithBarcodes(image, options, formats: null);
```

The default options retain automatic rotation. Code 39/Codabar-specific options remain for source compatibility, but ZXingCpp applies native format handling. See the [barcode package guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.Barcodes) for all options, native runtime requirements, and limitations of pure symbols. Each `BarcodeResult` contains:

- `Text`: the decoded value.
- `Format`: the ZXingCpp `BarcodeFormat`.
- `BoundingBox`: a `TesseractOCR.Rect` in pixels of the original image, with `X1`, `Y1`, `X2`, and `Y2` coordinates.

The reader consumes pixels directly from Leptonica's in-memory Pix buffer; it does not encode or save an intermediate image. It respects Leptonica's word-aligned row stride. Eight-bit grayscale is read directly; other depths and colormapped images are converted to temporary grayscale Pix images, which are disposed after decoding. For 32-bit images, alpha is first removed against white. ZXingCpp's `BarcodeFormat` enum is used for format filters and results.

### MaskBarcodes

```csharp
using var ocrImage = image.MaskBarcodes(barcodes);
using var page = engine.Process(ocrImage);
```

`MaskBarcodes` returns a new independent Pix image. The source image and its pixels are not modified. Barcode rectangles are clipped to image bounds and painted white; this prevents barcode bars from being mistaken for OCR characters. Indexed/colormapped input is converted to grayscale for the returned image. Resolution and image name are copied from the original.

Dispose the returned image when finished. Do not dispose or mutate the source image while it is being used by another operation.

### ProcessWithBarcodes and GetHOcrWithBarcodes

The end-to-end workflow reads the unmodified source first, masks the detected regions, runs Tesseract on the masked copy, obtains XHTML hOCR, and injects each decoded barcode as an `ocr_carea` / `ocr_par` / `ocr_line` / `ocrx_word` hierarchy:

```csharp
BarcodeProcessingResult result = engine.ProcessWithBarcodes(
	image,
	formats: new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128 },
	tryHarder: true);

string enrichedHocr = result.Hocr;
IReadOnlyList<BarcodeResult> barcodes = result.Barcodes;
```

`GetHOcrWithBarcodes` provides the same workflow when a string result and an `out IReadOnlyList<BarcodeResult>` are more convenient:

```csharp
string enrichedHocr = engine.GetHOcrWithBarcodes(image, out var barcodes, tryHarder: true);
```

`HocrBarcodeInjector.Inject(hocr, barcodes)` can also be used independently. It parses XML with DTD processing disabled, retains the existing XHTML namespace, XML-escapes barcode text, and adds `data-barcode-format` to each word. Bounding boxes are emitted in the original image's pixel coordinates. The input must be a well-formed hOCR document containing a `div.ocr_page`; malformed XML or a missing page is reported rather than silently ignored.

The workflow owns and disposes its masked image and OCR `Page`, but not the caller's `Engine` or original image. The engine is subject to the same single-operation-at-a-time rule as other `Engine.Process` calls.

## PDF input extensions

The optional PDF packages add `ProcessPdf` extension methods for `Engine`, and `ProcessPdfAsync` methods for `EnginePool`. The SkiaSharp package is installed with:

```powershell
dotnet add package TesseractOCR.Pdf.SkiaSharp
```

Import its `TesseractOCRPdf` namespace:

```csharp
using TesseractOCR.Pdf.SkiaSharp;

IReadOnlyList<string> pageTexts = engine.ProcessPdf("invoice.pdf", dpi: 300);
IReadOnlyList<string> pooledPageTexts = await pool.ProcessPdfAsync("invoice.pdf", dpi: 300);
```

Both extension families accept a filename, PDF `byte[]`, or readable and seekable PDF `Stream`:

| Extension | Input overloads | Result |
| --- | --- | --- |
| `Engine.ProcessPdf` | filename, bytes, or stream | Synchronously rendered/OCR'd text, one string per PDF page. |
| `EnginePool.ProcessPdfAsync` | filename, bytes, or stream | Asynchronously waits for a pooled engine; returns one string per page. |

Optional parameters include `dpi` (positive, default 300), `pageSegMode`, a PDF `password`, and `cancellationToken`. Pages are rendered and processed sequentially, including blank pages. The supplied stream remains open and may be repositioned. `PdfImage.RenderPages` is also available to render PDF pages as disposable `Pix.Image` objects when an application needs to preprocess pages or produce other OCR output. See the [SkiaSharp PDF package guide](https://github.com/Sicos1977/TesseractOCR/blob/master/TesseractOCR.Pdf.SkiaSharp/README.md) and [ImageMagick PDF package guide](https://github.com/Sicos1977/TesseractOCR/blob/master/TesseractOCR.Pdf.ImageMagick/README.md) for renderer-specific installation and runtime requirements.

## Full-color searchable PDFs from hOCR

Tesseract's normal searchable PDF renderer uses a thresholded image. For a full-color scan with an invisible, selectable text layer, use `HocrPdfRenderer` from `TesseractOCR.Pdf.SkiaSharp` with the original image and hOCR. When using barcodes, pass the **original unmasked image**, not the temporary OCR image:

```csharp
using System.IO;
using TesseractOCR;
using TesseractOCR.Barcodes;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.Pdf.SkiaSharp;
using ZXingCpp;

var dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
var originalBytes = File.ReadAllBytes("invoice.png");
using var image = Image.LoadFromMemory(originalBytes);
using var engine = new Engine(dataPath, Language.English);
var processed = engine.ProcessWithBarcodes(image,
	formats: new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128 },
	tryHarder: true);

using var pdf = File.Create("invoice-searchable.pdf");
HocrPdfRenderer.Render(pdf, originalBytes, processed.Hocr,
	new HocrPdfOptions
	{
		Dpi = 300,
		JpegQuality = 85,
		Title = "Invoice",
		Author = "Example"
	});
```

The renderer accepts an original `Pix.Image`, original encoded image bytes (for example PNG or JPEG), or a sequence of `HocrPdfPage` objects for a multi-page document:

```csharp
var pages = new[]
{
	new HocrPdfPage(firstOriginalImageBytes, firstEnrichedHocr),
	new HocrPdfPage(secondOriginalImageBytes, secondEnrichedHocr)
};
HocrPdfRenderer.Render(pdf, pages, options);
```

Each `HocrPdfPage` retains a reference to the caller's Pix image or encoded byte array; do not dispose or modify the source before rendering finishes. The renderer does not dispose caller-provided images, output streams, or page data. The output stream must be writable and at least one page must be supplied.

### PDF rendering options and text placement

`HocrPdfOptions` configures:

- `Dpi`: positive image resolution used to calculate PDF page dimensions (`pixel dimension × 72 / Dpi`). Defaults to 300.
- `JpegQuality`: JPEG encoding quality from 0 to 100 for embedded image backgrounds. Defaults to 90.
- `Title` and `Author`: optional PDF metadata.

For each page, SkiaSharp draws the original-color image first. The renderer then reads hOCR `ocrx_word` elements and their `bbox` values. It maps those coordinates from the `ocr_page` bounding box to the PDF page, measures each word, horizontally scales its font to the word-box width, and draws it using `SKColors.Transparent`. The text remains selectable and searchable without obscuring the color image. Words without valid bounding boxes are reported as malformed hOCR; zero-sized boxes are skipped. The hOCR document must be well-formed XML and contain an `ocr_page`.

For a complete feature overview, see the [repository README](https://github.com/Sicos1977/TesseractOCR/blob/master/README.md#read-barcodes-and-create-full-color-searchable-pdfs). API reference pages are generated for the core `TesseractOCR` project and the ImageMagick and SkiaSharp image bridges; other optional-package APIs are described here and in each package's README.
