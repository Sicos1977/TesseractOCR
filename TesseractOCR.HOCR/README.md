# TesseractOCR.HOCR

Parses hOCR into a typed object model. Targets .NET Standard 2.0 and 2.1 and does not depend on TesseractOCR or other third-party packages.

```powershell
dotnet add package TesseractOCR.HOCR
```

For `Page.GetHocrDocument()` install `TesseractOCR.HOCR.Tesseract` as well. It supplies the integration with Tesseract's `Page` without making the parser depend on Tesseract.

```csharp
using System;
using TesseractOCR.HOCR;

using var page = engine.Process(image);
var document = page.GetHocrDocument(characterBoxes: true);

foreach (var word in document.Words)
	Console.WriteLine($"{word.Text} {word.Confidence} {word.BoundingBox}");
```

Existing hOCR can be read with `HocrParser.Parse(string)`, `HocrParser.Parse(Stream)` or `HocrParser.ParseFile(fileName)`.

**Upgrading to 2.0:** bounding boxes and `FindWords` now use `HocrRect` instead of `TesseractOCR.Rect`. Install `TesseractOCR.HOCR.Tesseract` for the page extension and rectangle conversion helpers. Existing applications using `page.GetHocrDocument()` should keep `using TesseractOCR.HOCR;`.

## Converting other OCR results

The `TesseractOCR.HOCR` namespace also provides `ToHocr(width, height)` and
`GetHocrDocument(width, height)` for `IHocrRecognitionResult`. Implement the
result, line, word and rectangle interfaces to use another recognition engine. Bounds
are axis-aligned image pixel coordinates and word scores must be finite values from
0 to 1. Nonblank lines require word boxes; blank lines are skipped.

PaddleOCR results implement these interfaces directly. Enable word boxes when recognizing:

```csharp
using TesseractOCR.HOCR;
using TesseractOCR.PaddleOCR;

var result = ocr.Detect(image, RapidOcrOptions.Default with { ReturnWordBox = true });
var hocr = result.ToHocr(image.Width, image.Height);
var document = result.GetHocrDocument(image.Width, image.Height);
```

The conversion retains word order, confidence and bounding boxes, creating one text
area and paragraph per line. The Tesseract/PaddleOCR `ReplaceUncertainWords`
workflow remains available from the PaddleOCR namespace.

## Extending hOCR

`HocrInjector.Inject(hocr, idKey, words)` adds `HocrInjectionWord` entries (text, pixel bounds, confidence 0-100 and optional attributes) to the first page. Generated ids are unique.

Results that already contain hOCR can implement `IHocrProcessingResult` to get `GetHocrDocument()`. The barcode and checkbox processing results do this.

## Uniform output

All recognition results are available as a `HocrDocument` with coordinates in image pixels. `HocrWord.Kind` tells what a word represents: `Text`, `Barcode` or `CheckBox`. Details such as the barcode format remain available in `word.Attributes`.

Barcodes and checkboxes of the same image can be combined in one document. This example requires `TesseractOCR.Barcodes` and `TesseractOCR.CheckBoxes.Tesseract`:

```csharp
var barcodes = image.ReadBarcodes();
using var masked = image.MaskBarcodes(barcodes);

var result = engine.ProcessWithCheckBoxes(masked);
var hocr = new HocrBarcodeInjector().Inject(result.Hocr, barcodes);

foreach (var word in HocrParser.Parse(hocr).Words)
	Console.WriteLine($"{word.Kind}: {word.Text} {word.BoundingBox}");
```

Added words are placed at the end of the page. Use `page.GetRows()` to combine them with text on the same height.

## Model

`HocrDocument` → `HocrPage` → `HocrBlock` → `HocrParagraph` → `HocrLine` → `HocrWord` → `HocrSymbol`

| hOCR | Model |
| --- | --- |
| `ocr_page` (`image`, `bbox`, `ppageno`, `scan_res`) | `HocrPage` |
| `ocr_carea`, `ocr_photo`, `ocr_separator` | `HocrBlock.Type` |
| `ocr_par` (`lang`, `dir`) | `HocrParagraph` |
| `ocr_line`, `ocr_header`, `ocr_textfloat`, `ocr_caption` | `HocrLine.Type` |
| `baseline`, `textangle`, `x_size`, `x_descenders`, `x_ascenders` | `HocrLine` |
| `ocrx_word` (`x_wconf`, `x_font`, `x_fsize`, `lang`, `dir`, bold, italic, underline) | `HocrWord` |
| `ocrx_cinfo` (`hocr_char_boxes`) | `HocrWord.Symbols` |
| `lstm_choice_mode` 1 and 2 | `HocrWord.ChoiceGroups`, `HocrSymbol.Choices` |

Every element also exposes all `title` properties (`Properties`) and XML attributes (`Attributes`), so additions such as `data-handwriting`, `data-checkbox-checked` and `data-barcode-format` remain available.

## Helpers

- `page.FindWords(zone)` returns the words inside a `HocrRect` zone. In `TesseractOCR.HOCR.Tesseract`, `Rect` zones are also accepted, and `ToHocrRect()` / `ToTesseractRect()` convert between the types.
- `page.GetRows()` combines lines at the same height, for example table columns in different blocks.
- `element.GetPointBoundingBox(dpi)` converts pixels to PDF points.

The parser throws `FormatException` for XML that is not well-formed, for hOCR without a page, and for words outside the normal Tesseract structure. It is designed for Tesseract output, not for every hOCR dialect.
