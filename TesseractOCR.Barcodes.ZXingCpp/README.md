# TesseractOCR.Barcodes.ZXingCpp

Barcode recognition and hOCR integration as an optional companion to `TesseractOCR`. This package uses ZXingCpp 0.5.6 and its native barcode decoding library instead of ZXing.Net.

```csharp
using TesseractOCR.Barcodes.ZXingCpp;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using ZXingCpp;

using var image = Image.LoadFromFile("scan.png");
var options = new BarcodeReadOptions
{
	TryHarder = true,
	PureBarcode = false,
	AutoRotate = false
};
var formats = new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128 };
var barcodes = image.ReadBarcodes(options, formats);
using var engine = new Engine(".", Language.English);
var result = engine.ProcessWithBarcodes(image, options, formats);
var hocr = engine.GetHOcrWithBarcodes(image, out var detected, options, formats);
var document = result.GetHocrDocument(); // Parse without repeating OCR.
```

The package depends on `TesseractOCR.HOCR`. Alternatively, `engine.GetHocrDocumentWithBarcodes(image, out var detected)` runs the workflow and returns an `HocrDocument`. Barcode attributes and coordinates remain available in the parsed words. The string APIs remain unchanged; parsing invalid hOCR throws `FormatException`.

## Behavior

- `ReadBarcodes` returns decoded text, a ZXingCpp `BarcodeFormat`, and a `TesseractOCR.Rect` in source-image pixels.
- `TryHarder`, `TryRotate`, `IsPure`, GS1 text mode, and optional checksum validation are forwarded to ZXingCpp where supported.
- Native ZXingCpp format and text behavior can differ from ZXing.Net. For example, Code 39 and Codabar text handling is native to ZXingCpp and is not guaranteed to match ZXing.Net options.
- `MaskBarcodes` creates an independent image copy with detected barcode regions painted white.
- `ProcessWithBarcodes` detects barcodes on the original image, OCRs a masked copy, and injects barcode words into XHTML hOCR.
- The native ZXingCpp package includes runtimes for Windows, Linux, and macOS on supported architectures.

## Logging

`ReadBarcodes`, `ProcessWithBarcodes`, and `GetHOcrWithBarcodes` accept an optional `Microsoft.Extensions.Logging.ILogger`. ZXingCpp barcode contents are not included in log messages.
