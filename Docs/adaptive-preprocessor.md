# Adaptive OCR image preprocessing

`TesseractOCR.AdaptivePreprocessor` is an optional Magick.NET-based package that prepares document images for TesseractOCR or another OCR engine. It converts images to grayscale, analyzes brightness and contrast, selects a cleanup path, corrects skew and returns PNG by default or another selected format. It can also normalize image resolution or fit the image to a standard paper-sized canvas.

## Install

```powershell
dotnet add package TesseractOCR.AdaptivePreprocessor
dotnet add package TesseractOCR.Languages.English
```

The package targets .NET Standard 2.0 and .NET Standard 2.1. It depends on `TesseractOCR.ImageMagick`, which supplies Magick.NET Q8 and TesseractOCR transitively. Install trained language data separately, as described in [Get started](index.md#get-started).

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
var preprocessor = new DocumentPreprocessor();
var (processedBytes, result) = preprocessor.Process(sourceBytes);

Console.WriteLine($"Adaptive cleanup: {result.DetectedAsLowContrastOrPhoto}");
Console.WriteLine($"Output quality: {result.QualityConfidence:F2}");
foreach (var warning in result.Warnings)
	Console.WriteLine(warning);

using var image = Image.LoadFromMemory(processedBytes);
using var engine = new Engine(dataPath, Language.English);
using var page = engine.Process(image);
Console.WriteLine(page.Text);
```

The input can be supplied as encoded `byte[]` data or a readable `Stream`. The returned `ImageBytes` tuple element defaults to PNG regardless of input format; pass `outputFormat: MagickFormat.Tiff` to `Process` or `ProcessAsync` (with `using ImageMagick;`) to choose another writable format. Lossy formats can alter pixels and may not preserve binary output; quality diagnostics describe the image before encoding. The example owns and disposes the `Pix.Image`, OCR engine and page; input bytes remain caller-owned.

A `MagickImage` can also be passed directly to `Process`, which returns `(Image, Result)`. By default the returned image is the source, modified in place and still caller-owned. Pass `cloneInput: true` to preserve the source; the caller must dispose the returned clone. In-place processing can leave the source partially modified on failure. This path does not encode image bytes; encode the returned image explicitly if needed. Result diagnostics do not require disposal and describe the image immediately after preprocessing.

## Direct Pix conversion

Use `using var image = preprocessor.ProcessToPix(sourceBytes);` to avoid PNG encoding and decoding. Its existing preprocessing and optional binary-output behavior are unchanged.

For direct conversion of existing Magick.NET Q8 images, import **`TesseractOCR.ImageMagick`** and use `magickImage.ToPix()` or `pix.ToMagickImage()`. `MagickImageExtensions` has moved out of the preprocessing namespace; update old imports and fully qualified/static references. The bridge is installed transitively. See the [image conversion guide](image-conversions.md) for both directions, alpha, DPI and ownership rules.

## Recognize only a zone (region of interest)

Use `PreprocessingOptions.RegionOfInterest` to select a
`TesseractOCR.Rect(x, y, width, height)` in **original input-image pixels**.
The origin is the top-left of the decoded source. Null processes the entire
image. X/Y must be nonnegative, width/height positive, and the zone must lie
entirely inside the source; otherwise `ArgumentOutOfRangeException` is thrown.
Zones are never clipped silently.

```csharp
using TesseractOCR;
using TesseractOCR.AdaptivePreprocessor;

var options = new PreprocessingOptions
{
    RegionOfInterest = new Rect(72, 144, 216, 72),
    TargetResolution = OcrResolution.Dpi300
};
var preprocessor = new DocumentPreprocessor();
using var zoneImage = preprocessor.ProcessToPix(sourceBytes, options);
using var page = engine.Process(zoneImage);
Console.WriteLine(page.Text);
```

The preprocessor crops **before** statistics, cleanup, deskew, resizing, paper
fitting and border padding. It does not recognize text itself: the OCR engine
receives only the processed zone in the example. This option also works with
`Process` and `ProcessAsync`. Source bytes stay unchanged. Output dimensions,
quality diagnostics and OCR coordinates refer to the processed crop, not the
original page. Paper fitting fits the zone, not the whole source page. Later
deskew, trimming, scaling, padding and canvas positioning can move the content;
no source-to-output coordinate transform is returned.

### Resolution and zone coordinates

**X, Y, width and height all depend on the image's pixel resolution.** For the
same physical zone on an image actually resampled from 72 to 300 DPI, scale
all four values by `300.0 / 72` (approximately 4.1667):

| Scan resolution | X | Y | Width | Height |
| --- | ---: | ---: | ---: | ---: |
| 72 DPI | 72 | 144 | 216 | 72 |
| 300 DPI | 300 | 600 | 900 | 300 |

Use the coordinates of the **input** image, not `TargetResolution`. If the
preprocessor upscales a 72-DPI scan to 300 DPI, pass the 72-DPI rectangle;
it crops before upscaling. Only when the input has already been resampled to
300 DPI should you pass the 300-DPI rectangle. Updating DPI metadata alone
without changing pixels does **not** change pixel coordinates.

For physical measurements, `pixels = millimeters / 25.4 * dpi`. If the two
axes have different scale factors, apply the horizontal factor to X/width and
the vertical factor to Y/height. For fractional results, round left/top down
and right/bottom up, then validate against the actual source width/height.
Different scan offsets, rotation, margins or prior cropping require additional
registration; resolution conversion alone cannot correct them.

## Dependency injection

Import `TesseractOCR.AdaptivePreprocessor` and register the service using the `IServiceCollection` extension. Registration is singleton and repeated calls do not add duplicate preprocessor registrations.

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR.AdaptivePreprocessor;

var services = new ServiceCollection();
services.AddAdaptiveOcrPreprocessor();
using var provider = services.BuildServiceProvider();
var preprocessor = provider.GetRequiredService<IDocumentPreprocessor>();
```

## Processing pipeline

Before modifying the source, a conservative readiness check can skip preprocessing for opaque, straight, black-and-white Gray, RGB or sRGB pages with known horizontal and vertical resolution within 1 DPI of each other and at least 250 DPI. It requires dimensions of at least 300 by 300 pixels, 0.1% to 25% black pixels, target resolution within 1 DPI when set, and a deskew estimate below 0.01 degrees using a 40% threshold. It logs the decision and sets `ProcessingSkipped`. Set `ForceProcessing = true` to run the full pipeline, including default padding. ROI, fixed paper format, margin trimming, nondefault positive border, required legacy enlargement and binary output bypass the shortcut. The check cannot guarantee OCR accuracy or detect every defect, and many good grayscale or anti-aliased images still go through processing. If the requested encoding differs, skipped images are re-encoded; direct Pix conversion also still occurs. Otherwise matching encoded input is returned byte-for-byte, and direct MagickImage input stays unchanged.

For images not skipped, the processing steps are:

1. Crop the original source to `RegionOfInterest` when set, then convert to grayscale and measure normalized image brightness and contrast within that zone.
2. In the default route, for images below the configured brightness or contrast thresholds, optionally estimate and divide out a blurred background, then despeckle, stretch contrast without clipping and apply adaptive thresholding. Other images are normalized without binarization to retain anti-aliased text. The `UseProblemBasedCleanup` route assesses shadow and contrast separately and preserves grayscale unless binary output is requested.
3. Deskew before resizing or positioning when `EnableDeskew` is `true` (the default). Set it to `false` to skip deskew. Completely uniform images skip adaptive cleanup and deskew because there is no image detail to recover; processing them could invent edges.
4. Normalize resolution or fit the image proportionally onto a paper canvas.
5. Add a white border when no fixed paper canvas is selected, evaluate the output quality, and produce the requested output.

Temporary Magick.NET images, including the shadow-removal background copy and the reduced edge-analysis copy, are disposed during processing.

### Problem-based cleanup

```csharp
var options = new PreprocessingOptions { UseProblemBasedCleanup = true };
var (processedBytes, result) = preprocessor.Process(sourceBytes, options);
foreach (var decision in result.CleanupDecisions)
    Console.WriteLine($"{decision.Step}: {decision.Outcome}; {decision.Details}");
```

This opt-in retains the default pipeline unless enabled. It tests shadow removal and contrast stretching separately, rejects candidates that turn a dark Q8 pixel (<96) nearly white (>192), and skips despeckle and adaptive thresholding. Outcomes include skipped, applied, rejected and subsequently reverted operations. This is a conservative pixel heuristic, not OCR validation: it can miss faint-detail loss or reject useful corrections, and needs two full RGB arrays in addition to image copies. Readiness skipping still applies unless overridden with `ForceProcessing`. Deskew, resizing, paper fitting and explicit binary output continue to use existing behavior and are not protected by this candidate check. Scaling does not assess character size. Compare OCR on representative scans and retain the original. See the [package guide](../TesseractOCR.AdaptivePreprocessor/README.md#problem-based-cleanup) for thresholds and limitations.

## Resolution normalization

`TargetResolution` defaults to `OcrResolution.Dpi300`. When the source has valid resolution metadata, the image is resampled by the ratio of target DPI to source DPI; both enlargement and reduction are supported. If the ratio is within 5% of 1, pixels are left unchanged and only the output DPI metadata is updated. Pixels-per-centimeter metadata is converted to DPI before calculating the scale factor. The selected DPI is applied to the image; whether it is preserved in encoded output depends on the format.

When resolution metadata is missing or has unspecified units, the width fallback uses `TargetMinWidth` and `MinDpi`: a small image below both configured limits is enlarged by at least 2x; an image wider than `TargetMinWidth * 1.5` is reduced to `TargetMinWidth`. Set `TargetResolution = null` to disable DPI normalization and reduction and use the legacy minimum-width/minimum-DPI enlargement rule. If the source resolution is unknown and no target resolution is selected, `OutputDpi` is `0`.

## Paper sizes, orientation and canvas alignment

 Set both `TargetPaperFormat` and `TargetResolution` to produce an exact paper-sized canvas. Set `TargetPaperFormat` to `PaperFormat.Default` to preserve the incoming image dimensions without creating a paper canvas. After cleanup and deskew, optional margin trimming is performed, then the image is resized proportionally to fit inside the canvas without stretching or cropping. The remaining area is filled white and the image is positioned using `Alignment`. `BorderPaddingPixels` is not applied to fixed paper canvases, so it cannot change their exact dimensions.

```csharp
var (processedBytes, result) = preprocessor.Process(sourceBytes, new PreprocessingOptions
{
	TargetResolution = OcrResolution.Dpi300,
	TargetPaperFormat = PaperFormat.A4,
	Orientation = PageOrientation.Portrait,
	Alignment = CanvasAlignment.TopCenter,
	TrimExcessMargins = true
});

// 2480 x 3508 pixels at 300 DPI.
Console.WriteLine($"{result.OutputWidth} x {result.OutputHeight} @ {result.OutputDpi} DPI");
```

Supported paper formats are Letter, Legal, Tabloid, Ledger and ISO A0 through A6. ISO dimensions use their exact millimeter sizes; for example, A4 at 300 DPI is **2480 × 3508** pixels in portrait or **3508 × 2480** in landscape. Ledger is natively 17 × 11 inches; selecting portrait swaps it to 11 × 17 inches. Orientation changes the output canvas, not the orientation of the source content.

Supported OCR resolutions are 72, 96, 100, 150, 200, 300 and 600 DPI. `PaperDimensionsHelper.GetDimensions(format, orientation, resolution)` returns the corresponding rounded `(Width, Height)` in pixels without processing an image. Canvas anchors are `TopLeft`, `TopCenter`, `TopRight`, `MiddleLeft`, `Center`, `MiddleRight`, `BottomLeft`, `BottomCenter` and `BottomRight`.

The canvas origin and image placement are deterministic for the same input and options, which is useful when mapping regions of interest (ROIs) in a downstream workflow. However, the preprocessor does not return a source-to-output coordinate transform: source margins, optional trimming, scaling and deskew can all move content. An exact canvas alone does not guarantee that an ROI has the same coordinates as on the original scan.

## Options

Pass `PreprocessingOptions` to `Process` or `ProcessAsync`, or omit it to use the defaults.

| Option | Default | Description |
| --- | ---: | --- |
| `RegionOfInterest` | `null` | Optional `Rect(x, y, width, height)` in original source pixels; cropped before preprocessing. Must lie entirely inside the source. |
| `ForceProcessing` | `false` | Force the full pipeline even when the readiness check passes. |
| `UseProblemBasedCleanup` | `false` | Use independently assessed grayscale cleanup. |
| `TargetResolution` | `Dpi300` | Target DPI and output density metadata. `null` disables DPI normalization and reduction. |
| `TargetPaperFormat` | `null` | Optional exact output paper canvas; `Default` preserves incoming dimensions. Fixed formats require a target resolution. |
| `Orientation` | `Portrait` | Portrait or landscape paper canvas. |
| `Alignment` | `Center` | Anchor used to position the fitted image on the canvas. |
| `TrimExcessMargins` | `false` | Trim excess margins before fitting the paper canvas. |
| `TargetMinWidth` | `2500` | Width threshold used by the missing-density fallback. |
| `MinDpi` | `250` | Horizontal-density threshold used by the width fallback or legacy enlargement. |
| `EnableDeskew` | `true` | Automatically deskews images when contrast is present. Set to `false` to skip deskew. |
| `BrightnessThreshold` | `0.75` | Below this normalized brightness, select the adaptive cleanup path. |
| `ContrastStdDevThreshold` | `0.18` | Below this normalized contrast standard deviation, select the adaptive cleanup path. |
| `DeskewThresholdPercentage` | `40.0` | Threshold passed to ImageMagick deskew. |
| `BorderPaddingPixels` | `20` | White border per edge for free-size output; ignored for a fixed paper canvas. Set to `0` to disable. |
| `EnableShadowRemoval` | `true` | Remove estimated background on the adaptive cleanup path. |

## Streams and cancellation

`ProcessAsync` reads from the stream's current position and leaves the stream open. Cancellation is checked while reading and immediately before native image processing. Once Magick.NET processing starts, it is synchronous and cannot be interrupted. Do not modify the source bytes, stream or options while processing.

## Quality diagnostics and fallback

`QualityConfidence` is a heuristic from 0.0 to 1.0, rounded to two decimal places. The preprocessor evaluates contrast and brightness, edge sharpness and output DPI immediately before exporting the final image. It starts at 1.0 and subtracts these penalties:

| Check | Penalty |
| --- | ---: |
| Normalized mean brightness above 0.995 or contrast standard deviation below 0.03 | 0.65 |
| Otherwise, normalized mean brightness below 0.35 | 0.50 |
| Edge standard deviation below 0.08 after scaling a copy to 25% and applying an edge filter | 0.25 |
| Output DPI below 200, including unknown resolution reported as 0 | 0.15 |

Applicable penalties accumulate; the final score is clamped to 0.0–1.0. Each detected condition adds a specific warning in English to `Warnings`. The read-only list is empty when no penalties are detected. `IsRecommendedForOcr` is `true` when `QualityConfidence >= 0.60`; it is a threshold-based recommendation, not an OCR accuracy probability.

Applications can use the recommendation to choose the original encoded input as a fallback. The readiness check and cleanup safeguard described in the [package guide](../TesseractOCR.AdaptivePreprocessor/README.md#quality-diagnostics-and-fallback) also operate automatically:

```csharp
var (processedBytes, result) = preprocessor.Process(sourceBytes);
foreach (var warning in result.Warnings)
	Console.WriteLine(warning);

var bytesForOcr = result.IsRecommendedForOcr
	? processedBytes
	: sourceBytes;
using var image = Image.LoadFromMemory(bytesForOcr);
using var page = engine.Process(image);
```

A low score may describe a genuinely blank page or sparse content on a large white canvas; a high score does not prove that the text survived processing. Treat the score as a diagnostic signal, validate it on representative documents and compare actual OCR results when accuracy matters.

## Result properties and errors

The `Process` tuple contains the encoded `ImageBytes` (or `Image` for MagickImage input) and a `Result` with diagnostics. `PreprocessingResult` contains:

- `DetectedAsLowContrastOrPhoto`: whether the legacy brightness or contrast thresholds were met; false when processing was skipped. It does not select problem-based cleanup operations and is not a document/photo classifier.
- `ProcessingSkipped`: whether the readiness check skipped image preprocessing.
- `CleanupDecisions`: read-only problem-based cleanup decisions and measurements; empty in default mode or when processing is skipped.
- `AppliedScaleFactor`: the factor used to resize after deskew and optional trimming. Canvas expansion and border padding do not affect it; pixel rounding can make output dimensions differ slightly from a raw multiplication.
- `SkewAngleCorrected`: whether ImageMagick returned a nonzero deskew correction.
- `OutputWidth` and `OutputHeight`: processed image dimensions, including paper canvas or border padding.
- `OutputDpi`: requested target DPI, or rounded source DPI in legacy mode; `0` means source resolution is unknown in legacy mode.
- `QualityConfidence`, `Warnings` and `IsRecommendedForOcr`: the heuristic quality diagnostics described above.

Null inputs, invalid options, unsupported or corrupt images, and Magick.NET failures are reported as exceptions. They are not silently converted into empty, success-shaped results. Large or high-resolution images can require significant memory.

## Dependencies and platforms

This package uses Magick.NET Q8 AnyCPU and TesseractOCR. Magick.NET supplies the image-processing backend; TesseractOCR supplies the OCR APIs and native OCR runtimes. Consult the [main documentation](index.md) for Tesseract language data and native runtime prerequisites, and the [Magick.NET documentation](https://github.com/dlemstra/Magick.NET) for image backend requirements.

## Build and test

From the repository root:

```powershell
dotnet pack TesseractOCR.AdaptivePreprocessor\TesseractOCR.AdaptivePreprocessor.csproj -c Release -p:GeneratePackageOnBuild=false
dotnet test TesseractOCR.AdaptivePreprocessor.Tests\TesseractOCR.AdaptivePreprocessor.Tests.csproj -c Release
```
