# TesseractOCR.AdaptivePreprocessor

`TesseractOCR.AdaptivePreprocessor` is an optional Magick.NET-based image-preprocessing package for TesseractOCR applications. It analyzes each image, chooses an adaptive cleanup path, corrects skew and exports PNG by default, or another selected image format.

## Install

```powershell
dotnet add package TesseractOCR.AdaptivePreprocessor
dotnet add package TesseractOCR.Languages.English
```

The package targets .NET Standard 2.0 and .NET Standard 2.1, and depends on `TesseractOCR.ImageMagick`, which supplies Magick.NET Q8 and TesseractOCR transitively. Preprocessing types and dependency-injection extensions use `TesseractOCR.AdaptivePreprocessor`; direct image conversion extensions now use `TesseractOCR.ImageMagick`.

## Preprocess and recognize an image

```csharp
using System;
using System.IO;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.AdaptivePreprocessor;

var dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
var sourceBytes = File.ReadAllBytes("invoice.png");

IDocumentPreprocessor preprocessor = new DocumentPreprocessor();
var (processedBytes, result) = preprocessor.Process(sourceBytes);

Console.WriteLine($"Adaptive cleanup: {result.DetectedAsLowContrastOrPhoto}");
Console.WriteLine($"Scale factor: {result.AppliedScaleFactor}");
Console.WriteLine($"Deskew corrected: {result.SkewAngleCorrected}");

using var image = Image.LoadFromMemory(processedBytes);
using var engine = new Engine(dataPath, Language.English);
using var page = engine.Process(image);
Console.WriteLine(page.Text);
```

The returned `ImageBytes` tuple element is PNG by default, regardless of the input format. Pass `outputFormat: MagickFormat.Tiff` (with `using ImageMagick;`) to `Process` or `ProcessAsync` to choose another writable format. Lossy formats such as JPEG can introduce artifacts and cannot preserve 1-bit binary output. Quality diagnostics describe the image before encoding. `Process` and `ProcessAsync` accept an optional `Microsoft.Extensions.Logging.ILogger` to report progress, quality warnings and failures. The returned `Pix.Image`, OCR `Engine` and `Page` are disposed by the example; the source byte array remains caller-owned.

## Direct MagickImage processing

```csharp
using ImageMagick;
using TesseractOCR.AdaptivePreprocessor;

using var source = new MagickImage("invoice.png");
IDocumentPreprocessor preprocessor = new DocumentPreprocessor();
var (image, result) = preprocessor.Process(source, cloneInput: true);
using var processed = image;
// Use processed directly; encode explicitly if image bytes are needed.
```

By default, `Process(source)` modifies and returns `source` in place; the caller remains responsible for disposing it. Pass `cloneInput: true` to leave the source unchanged: the returned image is a separate clone that the caller must dispose. No encoding occurs on the MagickImage path; encode the returned image explicitly if bytes are needed. The `outputFormat` parameter is only available on the byte-array and stream paths. In-place processing may leave the source partially modified if an operation fails. Diagnostics describe the image immediately after preprocessing and do not update if it is subsequently edited. `PreprocessingResult` contains diagnostics only and does not require disposal.

## Direct Pix conversion

For OCR without PNG encoding and decoding, use the concrete preprocessor's direct path:

```csharp
var preprocessor = new DocumentPreprocessor();
using var image = preprocessor.ProcessToPix(sourceBytes);
using var page = engine.Process(image);
```

Alternatively, convert an existing Magick.NET Q8 image using `using var image = magickImage.ToPix();` with **`using TesseractOCR.ImageMagick;`**. `MagickImageExtensions` has moved to that standalone package and namespace; update old imports and fully qualified/static references. AdaptivePreprocessor includes the bridge transitively, so no additional installation is needed. Use `using var magickCopy = image.ToMagickImage();` for the reverse conversion. See the [bridge guide](../TesseractOCR.ImageMagick/README.md).

The conversion to Pix copies pixels directly into an independent image (8-bit for grayscale, otherwise 32-bit), converts other color spaces to sRGB, composites transparency over white, and transfers known horizontal and vertical resolution as DPI. The reverse conversion returns opaque RGB and ignores Pix alpha. The source remains unchanged and caller-owned; dispose the result. No PNG is created. `ProcessToPix` reports quality warnings via its optional logger but does not return structured quality diagnostics; use `Process` when those diagnostics or the PNG are needed.

## Recognize only a zone (region of interest)

Set `RegionOfInterest` to a `TesseractOCR.Rect(x, y, width, height)` in **pixels
of the original decoded input**, measured from its top-left corner. Null (the
default) processes the whole image. The zone must have nonnegative X/Y,
positive width/height, and lie entirely within the source image; invalid zones
throw `ArgumentOutOfRangeException` rather than being clipped silently.

```csharp
using TesseractOCR;
using TesseractOCR.AdaptivePreprocessor;

var options = new PreprocessingOptions
{
    RegionOfInterest = new Rect(72, 144, 216, 72), // Source pixels, not millimeters.
    TargetResolution = OcrResolution.Dpi300
};
var preprocessor = new DocumentPreprocessor();
using var zoneImage = preprocessor.ProcessToPix(sourceBytes, options);
using var page = engine.Process(zoneImage);
Console.WriteLine(page.Text);
```

The preprocessor does not run OCR itself: it crops the source **before**
brightness/contrast analysis, cleanup, deskew, resizing, paper fitting and border
padding. Only that cropped content is passed to the OCR engine above. The same
option works with `Process`, `ProcessAsync` and `ProcessToPix`. Source bytes are
unchanged. Output size, quality diagnostics and OCR coordinates describe the
**processed crop**, not the original page. Deskew, scaling, trimming, padding
and canvas placement can change its coordinates; no source-to-output transform
is returned. A selected paper format fits the cropped zone onto that canvas.

### Zone coordinates depend on resolution

**X, Y, width and height are all pixel measurements.** For the same physical
area on scans at different resolutions, all four values change. For an image
actually resampled from 72 to 300 DPI, multiply each by `300.0 / 72` (about
4.1667). For example, `(72, 144, 216, 72)` at 72 DPI becomes
`(300, 600, 900, 300)` at 300 DPI. For dimensions in millimeters, use
`pixels = millimeters / 25.4 * dpi` on the corresponding axis.

`RegionOfInterest` always uses the **input** image's coordinates: when the
preprocessor itself upscales a 72-DPI input to 300 DPI, supply the 72-DPI zone;
the crop is performed first. If the input was already resampled to 300 DPI,
supply the 300-DPI zone instead. Changing only DPI metadata without resampling
pixels does **not** change pixel coordinates. For anisotropic scaling, use the
horizontal factor for X/width and the vertical factor for Y/height. When
converting fractional coordinates, round the left/top edges down and the
right/bottom edges up, then validate the resulting rectangle against the actual
input pixel dimensions. Rotation, differing margins and scanning offsets need
additional registration; DPI scaling alone cannot account for them.

## Avoiding Tesseract thresholding

Tesseract normally binarizes grayscale input itself for page segmentation. By default this package retains its existing grayscale processing. Set `OutputBinary = true` to output a 1-bit PNG or Pix, which Tesseract accepts without thresholding it again:

```csharp
var options = new PreprocessingOptions { OutputBinary = true };
using var image = preprocessor.ProcessToPix(sourceBytes, options);
using var page = engine.Process(image);
```

The final fixed 50% threshold runs after deskew and resizing, which can introduce gray pixels even after adaptive thresholding. Binary output also binarizes clean scans and can lose faint text or anti-aliased detail. Although Tesseract uses a binary image for page segmentation, its LSTM recognizer can also use the original grayscale image. Compare OCR results on representative documents. With the default `OutputBinary = false`, no final binary conversion is forced; the PNG encoder may still represent images containing only black and white as 1-bit. This option does not disable Tesseract's layout analysis, recognition or other internal processing, and no engine-wide settings are changed. Keep the 1-bit image intact when passing it to Tesseract; converting it back to grayscale causes Tesseract to threshold it again.

## Dependency injection

Register the service once in your application. It is registered as a singleton, and repeated calls do not add duplicate registrations.

```csharp
using TesseractOCR.AdaptivePreprocessor;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddAdaptiveOcrPreprocessor();
using var provider = services.BuildServiceProvider();
var preprocessor = provider.GetRequiredService<IDocumentPreprocessor>();
```

Image state is local to each processing call. Do not modify the input bytes, streams or options while they are being processed.

## Process a stream

```csharp
using var stream = File.OpenRead("invoice.png");
var (processedBytes, result) = await preprocessor.ProcessAsync(stream);
```

`ProcessAsync` reads from the stream's current position and leaves the stream open. Cancellation is honored while reading and immediately before native processing. ImageMagick processing itself is synchronous and cannot be interrupted once started. For synchronous processing, call `Process(byte[], options)`.

## Processing pipeline

Before modifying the image, the preprocessor conservatively checks for an opaque, black-and-white Gray, RGB or sRGB page of at least 300 by 300 pixels, with 0.1% to 25% black pixels, known horizontal and vertical resolution within 1 DPI of each other and at least 250 DPI, resolution within 1 DPI of the requested target (if set), and no deskew correction of 0.01 degrees or more using a 40% deskew threshold. Deskew detection operates on a copy. Passing this check skips cleanup, deskew, resizing and even the default border; `ProcessingSkipped` is true and an informational log entry is emitted. Set `ForceProcessing = true` to run the full pipeline, including default padding. An explicit ROI, fixed paper format, margin trimming, nondefault positive border, required legacy enlargement or `OutputBinary = true` also bypasses this shortcut. These tests are deliberately narrow: anti-aliased or grayscale scans are still processed, and passing cannot prove that text is sharp, legible or that OCR cannot be improved. Compare OCR results on representative images.

For skipped byte/stream input, original bytes are copied when the source format matches the requested output format. Otherwise the image is encoded in the requested format; lossy encoding can change it. The direct MagickImage path leaves the source unchanged (or returns a caller-owned clone), while `ProcessToPix` still converts it to Pix. Quality diagnostics are calculated on the source when processing is skipped.

Otherwise, the preprocessor first crops `RegionOfInterest` when set, then converts the remaining image to grayscale and measures brightness and contrast. When an `ILogger` is supplied, it reports source dimensions/DPI, ROI cropping, brightness and contrast measurements, cleanup and deskew decisions, resolution/canvas changes, padding and binary conversion. In the default route, low-contrast or dark images take the adaptive cleanup path: optional background-based shadow removal, despeckling, unclipped contrast stretching and adaptive thresholding. A mostly white page with sparse dark text can also have a low global standard deviation and enter this path. Shadow removal divides the image by a blurred background estimate; contrast stretching avoids percentile clipping that can merge sparse dark text with shadows. The adaptive threshold uses a negative bias to keep uniform backgrounds white while preserving darker local detail. Default adaptive cleanup itself produces black-and-white pixels even when `OutputBinary` is false; deskew and resizing can introduce gray levels. Other images are normalized without binarization to retain anti-aliased text. Deskew runs by default before any resizing or canvas positioning and can be disabled with `EnableDeskew = false`. Completely uniform sources skip adaptive cleanup and deskew, which cannot recover content from zero contrast and could introduce artificial edges. Temporary Magick.NET images, including the shadow-removal background copy, are disposed after processing.

### Problem-based cleanup

Set `UseProblemBasedCleanup = true` to use individual grayscale cleanup decisions instead of the default cleanup branch:

```csharp
var options = new PreprocessingOptions { UseProblemBasedCleanup = true };
var (processedBytes, result) = preprocessor.Process(sourceBytes, options);
foreach (var decision in result.CleanupDecisions)
    Console.WriteLine($"{decision.Step}: {decision.Outcome}; {decision.Details}");
```

When enabled, blurred-background variation is measured only if shadow removal is enabled. Shadow removal is attempted at a normalized variation of at least 0.08; unclipped contrast stretching is attempted when the intensity range is below 0.5 and standard deviation is at least 0.02. Despeckling and adaptive thresholding are skipped, preserving grayscale until an explicitly requested `OutputBinary` conversion. Each candidate is rejected if any pixel below 96 becomes brighter than 192 (Q8 values). This conservative check can reject helpful corrections, does not recognize text, and does not protect faint marks or every other harmful change. Applied operations can also be reverted by the overall cleanup safeguard; decisions report `Applied`, `Skipped`, `Rejected` or `Reverted`. Decisions are empty when the input passes the readiness check or problem-based cleanup is disabled. `ForceProcessing` bypasses the readiness check, not the safeguards.

Problem-based cleanup is disabled by default. Its thresholds are not validated for every document. Deskew, resolution scaling, paper fitting and the final binary threshold still use the existing behavior and are not individually protected by the candidate check. Scaling does not estimate character size. Explicit ROI and output options still apply. The candidate comparison allocates two full RGB pixel arrays in addition to image copies, which can use substantial memory. No heuristic guarantees improved OCR; retain the original and compare recognized text on representative scans before enabling the mode.

By default, the output resolution is 300 DPI. Without a fixed paper format, images with valid horizontal resolution metadata are resized by `targetDpi / sourceDpi`, allowing both enlargement and reduction. Differences of at most 5% update the metadata without resampling. Pixels-per-centimeter metadata is converted to DPI before calculating the factor; unspecified density units count as missing metadata.

Without valid density metadata, images narrower than `TargetMinWidth` are enlarged by at least 2x when the density is below `MinDpi`. Images wider than `TargetMinWidth * 1.5` are reduced to `TargetMinWidth`. Setting `TargetResolution = null` disables DPI normalization and reduction, retaining the legacy minimum-width/minimum-DPI enlargement rule. Encoded images default to PNG; metadata support depends on the selected format.

## Exact paper canvases and ROI positioning

Set `TargetPaperFormat` and `TargetResolution` to produce an exact paper-sized canvas. Cleanup and deskew run first. Optional trimming removes empty margins, then the image is resized proportionally to fit, without stretching or cropping. Remaining space is filled with white at the selected anchor. Border padding is ignored for fixed paper formats so ROI coordinates remain relative to an exact canvas.

```csharp
var (processedBytes, result) = preprocessor.Process(sourceBytes, new PreprocessingOptions
{
    TargetResolution = OcrResolution.Dpi300,
    TargetPaperFormat = PaperFormat.A4,
    Orientation = PageOrientation.Portrait,
    Alignment = CanvasAlignment.TopCenter,
    TrimExcessMargins = true
});
// result.OutputWidth == 2480; result.OutputHeight == 3508; result.OutputDpi == 300
```

 Supported formats are Letter, Legal, Tabloid, Ledger, A0 through A6 and Default. `Default` preserves the incoming image dimensions without creating a paper canvas. ISO dimensions use the exact millimeter sizes, not rounded inch approximations. A4 at 300 DPI is 2480 x 3508 pixels in portrait and 3508 x 2480 in landscape. Ledger's native size is 17 x 11 inches; selecting portrait uses 11 x 17 inches. Orientation controls the canvas dimensions, not rotation of the document content.

Use `PaperDimensionsHelper.GetDimensions(PaperFormat.A4, PageOrientation.Portrait, OcrResolution.Dpi300)` to calculate canvas dimensions without processing an image. Supported resolutions are 72, 96, 100, 150, 200, 300 and 600 DPI. Alignment supports all nine anchors: TopLeft, TopCenter, TopRight, MiddleLeft, Center, MiddleRight, BottomLeft, BottomCenter and BottomRight. Fixed canvas dimensions and alignment make positioning predictable, but content locations still depend on source margins, trimming and deskew; they are not document-layout registration.

## Options

Pass a `PreprocessingOptions` instance to `Process` or `ProcessAsync`, or omit it to use the defaults.

| Option | Default | Description |
| --- | ---: | --- |
| `RegionOfInterest` | `null` | Optional `Rect(x, y, width, height)` in original source pixels; cropped before all preprocessing. Must lie entirely inside the source. |
| `ForceProcessing` | `false` | Run the full pipeline even when the input passes the readiness check. |
| `UseProblemBasedCleanup` | `false` | Use independently assessed grayscale cleanup. |
| `TargetResolution` | `Dpi300` | Target DPI for resizing and metadata; null selects legacy enlargement. |
| `TargetPaperFormat` | `null` | Optional exact paper canvas; `Default` preserves incoming dimensions. Fixed formats require a target resolution. |
| `Orientation` | `Portrait` | Portrait or landscape paper canvas. |
| `Alignment` | `Center` | One of nine anchors on the paper canvas. |
| `TrimExcessMargins` | `false` | Trim empty margins before fitting a paper canvas. |
| `TargetMinWidth` | `2500` | Width for fallback enlargement or reduction when density is missing. |
| `MinDpi` | `250` | Horizontal-density threshold used for fallback or legacy enlargement. |
| `BrightnessThreshold` | `0.75` | Below this normalized mean brightness, use the adaptive cleanup path. |
| `ContrastStdDevThreshold` | `0.18` | Below this normalized contrast standard deviation, use the adaptive cleanup path. |
| `EnableDeskew` | `true` | Automatically deskews images when contrast is present. Set to `false` to skip deskew. |
| `DeskewThresholdPercentage` | `40.0` | ImageMagick threshold, as a percentage, passed to deskew. |
| `BorderPaddingPixels` | `20` | White padding per edge after resizing, only without a fixed paper canvas; `0` disables it. |
| `EnableShadowRemoval` | `true` | Apply background-based shadow removal on the adaptive cleanup path. |
| `OutputBinary` | `false` | Apply a final fixed 50% threshold and 1-bit conversion; the chosen encoding must support 1-bit output to retain it. |

## Results and errors

The `Process` tuple contains the encoded `ImageBytes` (or `Image` for MagickImage input) and a `Result` with diagnostics. `PreprocessingResult` contains:

- `DetectedAsLowContrastOrPhoto`: whether the legacy brightness or contrast thresholds were met; false when processing was skipped. It does not select problem-based cleanup operations and is not a document/photo classifier.
- `ProcessingSkipped`: whether the conservative input readiness check skipped preprocessing.
- `CleanupDecisions`: read-only problem-based cleanup step outcomes and measurements; empty in default mode or when preprocessing is skipped.
- `AppliedScaleFactor`: the resize factor after deskew and optional trimming, or `1.0` when not resized. Canvas expansion and border padding do not affect this value; pixel dimensions may be rounded.
- `SkewAngleCorrected`: whether ImageMagick's deskew operation returned a nonzero correction angle.
- `OutputWidth` and `OutputHeight`: final image dimensions, including any canvas or border padding.
- `OutputDpi`: requested output DPI, or rounded source DPI in legacy mode; `0` indicates missing source resolution in legacy mode.
- `QualityConfidence`: a heuristic output-quality score from 0.0 to 1.0, rounded to two decimal places.
- `Warnings`: a read-only list of diagnostic warnings, including any cleanup fallback or binary contrast-loss warning.
- `IsRecommendedForOcr`: true when `QualityConfidence >= 0.60`.

Null inputs, invalid option values, unsupported or corrupt images, and ImageMagick failures are reported as exceptions; they are not converted into successful-looking empty results. Native image operations may require substantial memory for large or high-resolution images.

## Quality diagnostics and fallback

Before deskew and resizing, a safety check compares the grayscale image immediately before and after cleanup. If source mean brightness exceeds 0.85 and cleanup drops it below 0.60 by more than 0.30, or if source contrast standard deviation exceeds 0.03 and cleanup drops it below 0.005, cleanup is reverted to the grayscale input and a warning is returned and logged. The requested deskew, resizing, padding and binary conversion still run. The decision flag `DetectedAsLowContrastOrPhoto` describes the selected route even when cleanup was reverted. This guard uses an additional image copy and detects only severe global changes; it cannot guarantee that all text survives or that OCR improves.

When `OutputBinary` is enabled, the requested fixed 50% conversion is still applied. If contrast standard deviation drops from above 0.01 to below 0.005 during that conversion, a warning suggests retrying without binary output. The result remains binary; compare it with the original. These safeguard warnings do not themselves alter the quality score, so inspect `Warnings` even when `IsRecommendedForOcr` is true.

Quality is evaluated on the processed image, including its canvas and borders, before any output encoding. Starting from 1.0, the following penalties are applied and the rounded score is limited to 0.0-1.0:

| Check | Penalty |
| --- | ---: |
| Normalized mean brightness above 0.995 or contrast standard deviation below 0.03 | 0.65 |
| Otherwise, normalized mean brightness below 0.35 | 0.50 |
| Edge standard deviation below 0.08 after resizing a copy to 25% and applying an edge filter | 0.25 |
| Output resolution below 200 DPI, including unknown resolution reported as 0 | 0.15 |

Each detected problem adds a warning in English. The low-brightness warning measures the average over the entire processed image, not the background separately; dark content can also cause it. Contrast/brightness, sharpness and resolution penalties can accumulate. Use the recommendation and warnings to decide whether to retry with different settings, request review or try OCR on the original image:

```csharp
var (processedBytes, result) = preprocessor.Process(sourceBytes);
foreach (var warning in result.Warnings)
    Console.WriteLine(warning);

Console.WriteLine($"Output quality: {result.QualityConfidence:F2}");
var bytesForOcr = result.IsRecommendedForOcr ? processedBytes : sourceBytes;
using var image = Image.LoadFromMemory(bytesForOcr);
using var page = engine.Process(image);
```

The cleanup safeguard described above is automatic; choosing the original encoded image instead of the processed result remains an application decision. The score is **not an OCR accuracy probability**, a guarantee that preprocessing succeeded, or proof that the original is better. A low score can also describe a genuinely blank page or a sparse document on a large white canvas. A high score cannot establish that text survived preprocessing. Validate the heuristic on representative documents and compare actual OCR results when accuracy matters.

## Realistic expectations

This library aims to prepare scans for OCR as effectively as possible, but there is no magic wand that can make every type of scan 100% perfect. Results depend on the source image, including blur, shadows, compression, handwriting, page layout and the quality of the original document. Preprocessing cannot reliably recover detail that was never captured, and settings that improve one scan can remove useful detail from another.

Test the defaults and any custom settings against representative documents, compare OCR results with and without preprocessing, and retain the original images. Better source scans and document-specific settings often help more than additional processing. For critical workflows, validate recognized text and provide a review step rather than assuming error-free output.

## Dependencies and platforms

This package uses Magick.NET Q8 AnyCPU for image decoding and processing. The core TesseractOCR package is also a package dependency, so you can pass the returned PNG to its `Pix.Image` and OCR APIs without adding another direct reference. Runtime compatibility depends on the target framework, Magick.NET's native support and the deployment platform; consult the Magick.NET documentation and the main [TesseractOCR README](../README.md) for OCR runtime and language-data requirements.

## Build and test

From the repository root:

```powershell
dotnet pack TesseractOCR.AdaptivePreprocessor\TesseractOCR.AdaptivePreprocessor.csproj -c Release -p:GeneratePackageOnBuild=false
dotnet test TesseractOCR.AdaptivePreprocessor.Tests\TesseractOCR.AdaptivePreprocessor.Tests.csproj -c Release
```
