# TesseractOCR.Handwriting.Latin

Recognizes Latin-script text, including Dutch, using the PaddleOCR `latin_PP-OCRv5_mobile_rec` ONNX model and the shared PaddleOCR text-line detector. It returns image-coordinate line zones and supports enriched hOCR, like the English package.

```powershell
dotnet add package TesseractOCR.Handwriting.Latin
```

```csharp
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Handwriting.English;
using TesseractOCR.Handwriting.Latin;
using TesseractOCR.Pix;

using var recognizer = LatinHandwritingRecognizer.Create();
using var image = Image.LoadFromFile("formulier.png");
using var engine = new Engine(@"tessdata", Language.Dutch);

var result = engine.ProcessWithHandwriting(image, recognizer);
var hocr = result.Hocr;
var document = result.GetHocrDocument();
foreach (var line in result.Handwriting)
	System.Console.WriteLine($"{line.Text} ({line.Confidence:P0}): {line.BoundingBox}");
```

Install and deploy Dutch Tesseract language data separately when using `Language.Dutch`; it is not needed for `recognizer.Recognize` alone. Pass the recognizer explicitly to handwriting extension methods: omitting it creates the English model. The returned recognizer implements `IDisposable` and can be reused. The shared API and options live in the `TesseractOCR.Handwriting.English` namespace, a dependency of this package.

For known zones, call `recognizer.Recognize(image, zones, options)`. `HandwritingOptions.LineMode` supports `SingleLine`, `MultipleLines` and `AutoDetect`. The English package guide explains zone detection, hOCR injection, confidence filtering and logging. `GetHOcrWithHandwriting` returns a string; `GetHocrDocumentWithHandwriting` returns a parsed object.

## Model and limitations

The recognition model and its 836-entry dictionary come from [Sdcb.SimdPaddleOCR.Models.LatinV5 1.0.1](https://www.nuget.org/packages/Sdcb.SimdPaddleOCR.Models.LatinV5/1.0.1), which embeds the official [PaddleOCR ONNX export](https://huggingface.co/PaddlePaddle/latin_PP-OCRv5_mobile_rec_onnx) (Apache-2.0). The package manifest pins revision `89d3a50e2c27e2e7cceeab0e944c25c807d5db4f`; model SHA-256 `7888113072263cb471b93f66dd5e2ad70548dc526fa1ace760d0d973dd121498`, dictionary SHA-256 `ccbcc45730b3fbbd9050c5bc74db6a99067141ef1035e3d14889a84a6b9b1aff`. The shared language-independent PP-OCRv5 detector is included by the English package; see its model documentation for provenance. Both model packages are runtime dependencies; no model download is needed at runtime.

The Latin model covers numerous Latin-script languages, not every European language or script. It is a general text-recognition model, not specifically trained for handwriting, and cannot distinguish print from handwriting. Accuracy depends on writing style, language, image quality and segmentation. The default workflow excludes lines Tesseract recognizes confidently; set `PrintedTextConfidenceThreshold = null` to include all detected lines. Zones are axis-aligned and lines should be horizontal.

Targets .NET Standard 2.0 and 2.1; native ONNX Runtime availability follows the English package.
