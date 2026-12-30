# TesseractOCR.HOCR

Parses the hOCR output of Tesseract into a typed object model. Targets .NET Standard 2.0 and 2.1 and needs no extra third-party packages.

```powershell
dotnet add package TesseractOCR.HOCR
```

```csharp
using System;
using TesseractOCR.HOCR;

using var page = engine.Process(image);
var document = page.GetHocrDocument(characterBoxes: true);

foreach (var word in document.Words)
	Console.WriteLine($"{word.Text} {word.Confidence} {word.BoundingBox}");
```

Existing hOCR can be read with `HocrParser.Parse(string)`, `HocrParser.Parse(Stream)` or `HocrParser.ParseFile(fileName)`.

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

- `page.FindWords(zone)` returns the words inside a zone.
- `page.GetRows()` combines lines at the same height, for example table columns in different blocks.
- `element.GetPointBoundingBox(dpi)` converts pixels to PDF points.

The parser throws `FormatException` for XML that is not well-formed, for hOCR without a page, and for words outside the normal Tesseract structure. It is designed for Tesseract output, not for every hOCR dialect.
