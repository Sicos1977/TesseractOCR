# TesseractOCR.Barcodes

Barcode recognition and hOCR integration as an optional companion to `TesseractOCR`. The core package remains free of barcode dependencies; this package uses ZXingCpp and its native barcode decoder.

### Dependency injection

Register `services.AddBarcodeReader()` and inject `IBarcodeReader`. Registration uses `TryAddSingleton`, so repeated calls do not replace an existing registration. The container owns and disposes the singleton it creates; do not dispose a resolved instance manually. Instances supplied by the caller remain caller-owned.

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR.Barcodes;

var services = new ServiceCollection();
services.AddBarcodeReader();
using var provider = services.BuildServiceProvider();
var reader = provider.GetRequiredService<IBarcodeReader>();
using var image = TesseractOCR.Pix.Image.LoadFromFile("scan.png");
var barcodes = reader.ReadBarcodes(image);
```

The singleton serializes calls and reuses a lazily created native reader only for calls with default settings and no format filter. Other calls use isolated readers, so changes to options or formats cannot leak between calls. Do not mutate or dispose an image, options object, or format collection during a call. Callbacks such as loggers and format enumerators must not recursively read or dispose the service; these attempts throw `InvalidOperationException`. ZXingCpp does not use an ONNX model and offers no model warming; registration does not load or warm a model. Native loading and decoding failures propagate to the caller.

```csharp
using System.IO;
using TesseractOCR;
using TesseractOCR.Barcodes;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using ZXingCpp;

using var image = Image.LoadFromFile("scan.png");
var options = new BarcodeReadOptions
{
    TryHarder = true,
    PureBarcode = false,
    AutoRotate = false,
    UseCode39ExtendedMode = false,
    UseCode39RelaxedExtendedMode = false
};
var formats = new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128 };
var barcodes = image.ReadBarcodes(options, formats);
using var engine = new Engine(".", Language.English);
var result = engine.ProcessWithBarcodes(image, options, formats);
var hocr = engine.GetHOcrWithBarcodes(image, out var detected, options, formats);

File.WriteAllText("scan.hocr", result.Hocr);
var document = result.GetHocrDocument(); // Parse without repeating OCR.
```

The package depends on `TesseractOCR.HOCR`. Alternatively, `engine.GetHocrDocumentWithBarcodes(image, out var barcodes)` runs the workflow and returns an `HocrDocument`. Barcode attributes and coordinates remain available in the parsed words. The existing string APIs remain unchanged; parsing invalid hOCR throws `FormatException`.

The default options preserve the original API's `TryHarder = false` and automatic rotation. `UseCode39ExtendedMode`, `UseCode39RelaxedExtendedMode`, `AssumeCode39CheckDigit`, and `ReturnCodabarStartEnd` are retained for source compatibility, but ZXingCpp applies native Code 39/Codabar behavior rather than these ZXing.Net-specific settings. `AssumeGS1` requests ZXingCpp's human-readable GS1 text mode, and `AssumeMSICheckDigit` forwards optional checksum validation.

### ZXingCpp behavior

- With `PureBarcode = true`, results have an empty bounding box and cannot be masked or positioned in hOCR.
- When no format filter is supplied, ZXingCpp attempts its readable formats. MSI can be requested explicitly with `BarcodeFormat.MSI`.
- `AutoRotate` maps to ZXingCpp's rotation retry option. `TryHarder` also enables downscaling, and ZXingCpp may retry rotations for difficult images.
- This package uses ZXingCpp 0.5.6. Its NuGet package supplies native runtimes for Windows, Linux, and macOS on supported architectures.

`ReadBarcodes` returns the decoded text, ZXingCpp format, and a `TesseractOCR.Rect` in image pixel coordinates, subject to the limitations above. `MaskBarcodes` creates an independent image copy with those regions white; indexed images are converted to grayscale for that copy. `ProcessWithBarcodes` detects barcodes on the original, OCRs a masked copy and injects barcode words into XHTML hOCR. `ReadBarcodes`, `ProcessWithBarcodes`, and `GetHOcrWithBarcodes` accept an optional `Microsoft.Extensions.Logging.ILogger` to report decoding and workflow progress without logging barcode contents. The caller retains ownership of the original image, engine, and returned results.

For full-color searchable PDF output, pass the original image (or its original encoded bytes) together with the enriched hOCR to `HocrPdfRenderer` in the optional `TesseractOCR.Pdf.SkiaSharp` package.