# TesseractOCR.PaddleOCR

PaddleOCR ONNX text detection and recognition for .NET, based on RapidOcrNet. The default PP-OCRv5 Latin model can recognize both printed and handwritten text, including Dutch; it does not distinguish between them. Recognition quality depends on the image and writing style.

## Why PaddleOCR in TesseractOCR?

TesseractOCR began as a .NET wrapper for Tesseract. Over time it grew into an ecosystem with optional image preprocessing, PDF support, barcode and checkbox detection, and a shared hOCR model. Although the name still reflects its origins, this package adds PaddleOCR as another recognition option rather than replacing Tesseract. PaddleOCR results can be converted to the same hOCR model or combined with Tesseract results; applications can choose the packages and engines they need.

## Recognize text and obtain hOCR

```csharp
using System;
using System.IO;
using SkiaSharp;
using TesseractOCR.HOCR;
using TesseractOCR.PaddleOCR;

var modelDirectory = Path.Combine(AppContext.BaseDirectory, "models", "v5");
using var ocr = new RapidOcr();
ocr.InitModels(
	Path.Combine(modelDirectory, "ch_PP-OCRv5_mobile_det.onnx"),
	Path.Combine(modelDirectory, "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"),
	Path.Combine(modelDirectory, "latin_PP-OCRv5_rec_mobile_infer.onnx"),
	Path.Combine(modelDirectory, "ppocrv5_latin_dict.txt"));
using var image = SKBitmap.Decode("scan.png");
var result = ocr.Detect(image, RapidOcrOptions.Default with
{
    ReturnWordBox = true,
    MergeSameLineTextBoxes = true
});
var document = result.GetHocrDocument(image.Width, image.Height);
foreach (var word in document.Words)
	Console.WriteLine($"{word.Text}: {word.BoundingBox} ({word.Confidence})");
string hocr = result.ToHocr(image.Width, image.Height);
```

The hOCR conversion uses the same `TesseractOCR.HOCR.HocrDocument` model as Tesseract. PaddleOCR and HOCR do not depend on the Tesseract engine or its native runtime. Each detected line becomes a separate text area and paragraph; these containers do not imply document layout analysis. Set `MergeSameLineTextBoxes = true` to combine nearby detected regions that share vertical alignment before recognition, which can keep a label and its value together even when their text heights differ. This is a geometric heuristic and can combine neighboring columns, so leave it disabled when those must remain separate. Polygon bounds are converted to axis-aligned pixel rectangles, and word confidence is converted from 0–1 to 0–100. Enable `ReturnWordBox` and leave `ReturnSingleCharBox` disabled: the converter requires word boxes and does not synthesize character boxes, baseline, language or font information. `OcrResult` retains the original polygons. `ToHocr` also supports empty pages and throws if a nonempty line lacks word boxes.

Result collections, polygon points and model-normalization values are exposed as `IReadOnlyList<T>`; use `Count` and indexing rather than array-specific APIs. This interface prevents modification through the property but does not guarantee that the underlying collection or its elements are immutable. Shared built-in model normalization presets use read-only wrappers.

For Magick.NET Q8 input, install the optional [TesseractOCR.ImageMagick.SkiaSharp](../TesseractOCR.ImageMagick.SkiaSharp/README.md) bridge and call `magickImage.ToSKBitmap()` before recognition. It copies pixels without image encoding or a Pix intermediate; dispose the returned bitmap after recognition.

## Dependency injection

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR.PaddleOCR;

var services = new ServiceCollection();
services.AddPaddleOcr();
using var provider = services.BuildServiceProvider();
var ocr = provider.GetRequiredService<PaddleOcrService>(); // Resolve at startup to load the models.
var result = await ocr.DetectAsync("scan.png", RapidOcrOptions.Default with { ReturnWordBox = true });
```

`PaddleOcrService` is a container-owned singleton. Models load on first resolution, not during registration; resolving it at startup loads the ONNX sessions before the first request (it does not run inference). Repeated registrations keep the first registration. For custom model or session options, initialize the pipeline in the callback:

```csharp
using Microsoft.ML.OnnxRuntime;

services.AddPaddleOcr(ocr =>
{
    using var sessionOptions = new SessionOptions();
    ocr.InitModels(sessionOptions);
});
```

The callback executes at resolution, so create and dispose caller-owned session options inside it. Do not retain, reinitialize or dispose the supplied `RapidOcr`. Initialization failures propagate to the resolver and partially loaded resources are disposed.

The singleton serializes recognition, box detection and `ReplaceUncertainWords` to protect its shared pipeline. Cancellation applies while waiting as well as during recognition. The container disposes the model sessions at shutdown; callers must keep their input bitmaps valid until their operation completes, and must not dispose the service or provider while still submitting work. Do not synchronously re-enter the same service from a callback invoked during recognition.

## Combine Tesseract and PaddleOCR

Install `TesseractOCR.SkiaSharp` for the Pix-to-bitmap bridge. Given the initialized `ocr` above and a Tesseract `engine`:

```csharp
using TesseractOCR.Pix;
using TesseractOCR.SkiaSharp;
using TesseractOCR.HOCR;

using var pix = Image.LoadFromFile("scan.png");
using var page = engine.Process(pix);
using var bitmap = pix.ToSKBitmap();
var combined = ocr.ReplaceUncertainWords(bitmap, page.HOcrText(true));
var document = HocrParser.Parse(combined);
```

This retains confident Tesseract lines, replaces overlapping words on uncertain lines and adds lines Tesseract missed. The default width-weighted Tesseract confidence threshold is 0.8; pass `confidenceThreshold` to change it. Added words carry `data-ocr-source="PaddleOCR"`. The match uses axis-aligned overlap and is heuristic; it is not handwriting classification or a guarantee of higher accuracy. The source image and hOCR page dimensions must match.

## Models and migration

The package includes PP-OCRv5 Latin (the default), PP-OCRv6 tiny, small and medium. The v6 models use the included v5 orientation classifier. Select a model when initializing the pipeline; use the v6 recognition options for v6 models:

```csharp
using var ocr = new RapidOcr();
ocr.InitModels(RapidOcrModelSet.PpocRv6Small); // Or PpocRv6Tiny / PpocRv6Medium; InitModels() uses v5 Latin.
var result = ocr.Detect("scan.png", RapidOcrOptions.PpocRv6 with { ReturnWordBox = true });
```

For dependency injection, select the model when registering the service, and pass the v6 options to each recognition call:

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR.PaddleOCR;

var services = new ServiceCollection();
services.AddPaddleOcr(ocr => ocr.InitModels(RapidOcrModelSet.PpocRv6Small));
using var provider = services.BuildServiceProvider();
var result = await provider.GetRequiredService<PaddleOcrService>()
    .DetectAsync("scan.png", RapidOcrOptions.PpocRv6 with { ReturnWordBox = true });
```

Register before building the provider. Model selection happens on first resolution; repeat registrations retain the first one. Detection options are independent of model selection, so use `RapidOcrOptions.PpocRv6` with v6 rather than the v5-tuned default. When calling `ReplaceUncertainWords` with v6, also supply `options: RapidOcrOptions.PpocRv6`. Custom model sets and explicit paths are also supported. All model files must remain alongside the application, including for single-file publishing. The package is approximately 143 MiB and the bundled models occupy approximately 181 MiB when deployed. Consult `MODEL-INFO.txt` and `NOTICE.txt` for model provenance and licensing.

The project replaces `TesseractOCR.Handwriting.English` and `TesseractOCR.Handwriting.Latin`; their API is not source-compatible. Existing applications must update their package references and recognition calls. The default v5 Latin model differs from the former English-specific recognizer. The old zone-specific APIs, line modes and `data-handwriting` markers are not retained.

The PaddleOCR pipeline targets .NET 10. Deploy native ONNX Runtime and SkiaSharp assets appropriate for the application platform. Dispose the `RapidOcr` instance and input bitmaps when finished.
