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
var barcodes = image.ReadBarcodes(new[] { BarcodeFormat.QR_CODE, BarcodeFormat.CODE_128 }, tryHarder: true);
using var engine = new Engine(".", Language.English);
var result = engine.ProcessWithBarcodes(image, tryHarder: true);

File.WriteAllText("scan.hocr", result.Hocr);
```

`ReadBarcodes` returns the decoded text, ZXing format, and a `TesseractOCR.Rect` in image pixel coordinates. `MaskBarcodes` creates an independent image copy with those regions white; indexed images are converted to grayscale for that copy. `ProcessWithBarcodes` detects barcodes on the original, OCRs a masked copy and injects barcode words into XHTML hOCR. `ReadBarcodes`, `ProcessWithBarcodes`, and `GetHOcrWithBarcodes` accept an optional `Microsoft.Extensions.Logging.ILogger` to report decoding and workflow progress without logging barcode contents. ZXing.Net does not expose an ILogger integration. The caller retains ownership of the original image, engine, and returned results.

For full-color searchable PDF output, pass the original image (or its original encoded bytes) together with the enriched hOCR to `HocrPdfRenderer` in the optional `TesseractOCR.Pdf.SkiaSharp` package.