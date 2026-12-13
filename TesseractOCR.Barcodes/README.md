# TesseractOCR.Barcodes

Barcode recognition and hOCR integration as an optional companion to `TesseractOCR`. The core package remains free of barcode dependencies; this package uses ZXing.Net, a managed C# implementation.

```csharp
using System.IO;
using TesseractOCR;
using TesseractOCR.Barcodes;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using ZXing;

using var image = Image.LoadFromFile("scan.png");
var options = new BarcodeReadOptions
{
    TryHarder = true,
    PureBarcode = false,
    AutoRotate = false,
    UseCode39ExtendedMode = false,
    UseCode39RelaxedExtendedMode = false
};
var formats = new[] { BarcodeFormat.QR_CODE, BarcodeFormat.CODE_128 };
var barcodes = image.ReadBarcodes(options, formats);
using var engine = new Engine(".", Language.English);
var result = engine.ProcessWithBarcodes(image, options, formats);
var hocr = engine.GetHOcrWithBarcodes(image, out var detected, options, formats);

File.WriteAllText("scan.hocr", result.Hocr);
```

This reproduces the DocumentServices settings: the other options (`AssumeCode39CheckDigit`, `ReturnCodabarStartEnd`, `AssumeGS1`, and `AssumeMSICheckDigit`) default to false. The options overloads require a format argument; use `null` for ZXing's default formats. The original overloads remain available: `tryHarder` defaults to false, auto-rotation to true, and ZXing.Net's Code 39 extended and relaxed modes to true. A new `BarcodeReadOptions` has the same defaults. Options can be set independently; relaxed Code 39 mode only applies when extended mode is enabled.

### ZXing.Net limitations

- `PureBarcode` assumes a single pure monochrome symbol and is format/reader dependent. In particular, ZXing's QR-only multiple reader does not use this hint. Pure Data Matrix decoding can return no result points, yielding an empty bounding box that cannot be masked or positioned in hOCR.
- MSI must be explicitly included in `formats`; it is not part of ZXing's default format set. `AssumeMSICheckDigit` validates the Luhn check digit but ZXing retains it in the returned text.
- `AutoRotate = false` disables the reader's rotation retries, but `TryHarder = true` may still rotate 1D decoding internally. ZXing's multiple-reader rotation stops at the first successful orientation and in version 0.16.11 retries the same 90-degree rotation rather than successively rotating. Result points from a rotation retry are not converted back to the original coordinates by ZXing; their bounding boxes may therefore be incorrect and must not be relied on for masking or hOCR placement. Rotate the source image before decoding when reliable positioning is required.
- Multiple detection is not exhaustive: ZXing's generic multiple reader deduplicates results by decoded text and may omit identical symbols.

`ReadBarcodes` returns the decoded text, ZXing format, and a `TesseractOCR.Rect` in image pixel coordinates, subject to the limitations above. `MaskBarcodes` creates an independent image copy with those regions white; indexed images are converted to grayscale for that copy. `ProcessWithBarcodes` detects barcodes on the original, OCRs a masked copy and injects barcode words into XHTML hOCR. `ReadBarcodes`, `ProcessWithBarcodes`, and `GetHOcrWithBarcodes` accept an optional `Microsoft.Extensions.Logging.ILogger` to report decoding and workflow progress without logging barcode contents. ZXing.Net does not expose an ILogger integration. The caller retains ownership of the original image, engine, and returned results.

For full-color searchable PDF output, pass the original image (or its original encoded bytes) together with the enriched hOCR to `HocrPdfRenderer` in the optional `TesseractOCR.Pdf.SkiaSharp` package.