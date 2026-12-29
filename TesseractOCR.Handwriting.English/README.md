# TesseractOCR.Handwriting.English

Reads English handwriting with PaddleOCR PP-OCRv5 ONNX models and returns the zone of every recognized line, optionally merged into Tesseract hOCR. The models are embedded in the assembly. Targets .NET Standard 2.0 and 2.1.

```powershell
dotnet add package TesseractOCR.Handwriting.English
```

## OCR with handwriting zones

```csharp
using System;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Handwriting.English;
using TesseractOCR.Pix;

using var engine = new Engine(@"tessdata", Language.English);
using var recognizer = new HandwritingRecognizer();
using var image = Image.LoadFromFile("form.png");

var result = engine.ProcessWithHandwriting(image, recognizer);

foreach (var line in result.Handwriting)
	Console.WriteLine($"{line.Text} ({line.Confidence:P0}) {line.BoundingBox.X1},{line.BoundingBox.Y1} - {line.BoundingBox.X2},{line.BoundingBox.Y2}");

var hocr = result.Hocr;
var document = result.GetHocrDocument(); // Parse without repeating OCR.
```

The package depends on `TesseractOCR.HOCR`. Alternatively, `engine.GetHocrDocumentWithHandwriting(image, out var lines, recognizer)` runs the workflow and returns an `HocrDocument`. Handwriting attributes and coordinates remain available in the parsed words. The string APIs remain unchanged; parsing invalid hOCR throws `FormatException`.

Injected words have `data-handwriting="true"` and ids starting with `word_hw_`. Tesseract words inside a handwriting zone are replaced. `GetHOcrWithHandwriting` offers the same workflow with an `out` parameter, and `HocrHandwritingInjector.Inject` can be used on its own.

## Handwriting versus print

The recognition model reads any English text; **it cannot tell handwriting and print apart**. The workflow therefore treats a line as printed, and leaves it to Tesseract, when Tesseract reads it with a mean confidence of at least `HandwritingOptions.PrintedTextConfidenceThreshold` (default 0.8). Poorly scanned print can end up in the handwriting results, and very neat handwriting that Tesseract reads confidently can be skipped. Set the threshold to `null` to get every line.

## Only recognition

```csharp
var lines = image.ReadHandwriting(recognizer);                                  // detect and read all lines
var fields = recognizer.Recognize(image, new[] { new Rect(100, 200, 600, 60) }); // known form fields

var singleLine = new HandwritingOptions { LineMode = HandwritingLineMode.SingleLine };
var names = recognizer.Recognize(image, new[] { new Rect(100, 200, 600, 60) }, singleLine);
```

`LineMode` tells what each zone contains, or the whole image when no zones are given:

| Value | Behaviour |
| --- | --- |
| `AutoDetect` (default) | Detects lines. A zone with several lines is split; a zone with one line is read as a whole, or narrowed to the text when the text is less than half as high as the zone. |
| `SingleLine` | Reads the whole zone or image as one line, without detection. Fastest. |
| `MultipleLines` | Detects lines and reads only the detected parts. Returns nothing for a zone without detected text. |

Use separate calls when a form has both single-line and multi-line fields.

`SingleLine` zones skip detection, which is useful for forms. Keep some margin above and below the text: the model is sensitive to cropping, which mainly affects upper and lower case.

## Options

| Property | Default | Description |
| --- | --- | --- |
| `LineMode` | `AutoDetect` | See above. |
| `ConfidenceThreshold` | 0.5 | Minimum recognition confidence. |
| `BoxThreshold` | 0.6 | Minimum detection probability of a zone. |
| `UnclipRatio` | 1.5 | Expansion of detected zones. |
| `MaxDetectionSide` | 1536 | Larger images are scaled down for detection. |
| `PrintedTextConfidenceThreshold` | 0.8 | See above; used by the OCR workflow only. |

## Limitations

- English only.
- Zones are axis-aligned; deskew pages first. Text lines must be horizontal.
- The models are general PaddleOCR models, not specialised handwriting models. Cursive or sloppy handwriting can give poor results.

Other PaddleOCR ONNX exports can be loaded with `new HandwritingRecognizer(detectionModelPath, recognitionModelPath, dictionaryPath)`. See [MODEL-README.md](MODEL-README.md) for the model sources.
