![image](https://user-images.githubusercontent.com/6692947/150184680-1ae82d62-891e-4dbd-b52b-e975c57f9761.png)


What is TesseractOCR
====================

TesseractOCR started as a .NET wrapper for Tesseract OCR and has grown into an ecosystem of optional document-processing packages. The core native API bindings target Tesseract 5. The bundled Windows, Linux and macOS runtimes include Tesseract 5.5.5 and Leptonica 1.87.0, including Alpine/musl binaries for x64 and ARM64. The Windows native binaries are named `tesseract55.dll` and `leptonica-1.87.0.dll` (the Tesseract DLL name identifies the 5.5 series).

Along the way, the project gained image conversion and preprocessing, PDF support, barcode and checkbox detection, and a shared hOCR model. It may seem surprising to find PaddleOCR under the TesseractOCR name: the name reflects where the project began, not a restriction to one recognition engine. The optional [PaddleOCR package](TesseractOCR.PaddleOCR/README.md) provides another way to recognize printed or handwritten text, and its results can be converted to the same hOCR model or combined with Tesseract results. It does not replace the core Tesseract engine, and its dependencies are not added to the core package.

For concurrent OCR with reusable engines, see [Recognize images in parallel with EnginePool](#recognize-images-in-parallel-with-enginepool).

## Documentation
Documentation can be found [here](https://sicos1977.github.io/TesseractOCR/)

## Why Choose TesseractOCR Over Commercial Wrappers?

Commercial .NET OCR vendors love writing blog posts claiming open-source Tesseract is too hard or risky to use—while selling that exact same engine under the hood for thousands of dollars. *(No doubt they'll soon publish another SEO article trying to debunk this one too.)*

With **TesseractOCR**, you get the **Tesseract 5** engine and Leptonica native image processing completely free under their open-source licenses—including NuGet-managed language packs (`TesseractOCR.Languages.*`), optional PDF support, and thread-safe concurrency via `EnginePool`. Native versions vary by platform; see the platform details below.

👉 **[Read the full comparison and myth-busting guide on the Wiki](https://github.com/Sicos1977/TesseractOCR/wiki/Why-Choose-TesseractOCR-Over-Commercial-Wrappers)**

## Install and prepare language data

### Which package do I need?

The packages originally grew around the Tesseract engine, and over time their responsibilities and dependencies became tangled. That made applications pull in engines, image backends, native libraries or models they did not need. We separated the independent components from Tesseract-specific integrations so applications can install only the functionality they use, while sharing the same hOCR result model. This split introduces breaking changes; see each package guide for migration details.

Install the package for your task below; NuGet resolves its declared dependencies automatically. Add an integration package only when you need that integration. The independent recognition packages still require their own image libraries and native runtimes; independence from Tesseract does not mean they have no dependencies.

| What you want to do | Install | Namespace / entry point |
| --- | --- | --- |
| Recognize image files or encoded bytes | `TesseractOCR` + trained language data (a `TesseractOCR.Languages.*` package or manual files) | `TesseractOCR`, `TesseractOCR.Pix`: `Engine.Process`, `Image.LoadFromFile` / `LoadFromMemory` |
| Convert Windows System.Drawing.Bitmap to/from Pix | [TesseractOCR.Drawing](TesseractOCR.Drawing/README.md) | `TesseractOCR.Drawing`: `ToPix()` / `ToBitmap()` |
| Convert Magick.NET Q8 images to/from Pix | [TesseractOCR.ImageMagick](TesseractOCR.ImageMagick/README.md) | `TesseractOCR.ImageMagick`: `ToPix()` / `ToMagickImage()` |
| Convert SkiaSharp SKBitmap to/from Pix | [TesseractOCR.SkiaSharp](TesseractOCR.SkiaSharp/README.md) | `TesseractOCR.SkiaSharp`: `ToPix(dpi: 300)` / `ToSKBitmap()` |
| Use Magick.NET Q8 images with PaddleOCR | [TesseractOCR.ImageMagick.SkiaSharp](TesseractOCR.ImageMagick.SkiaSharp/README.md) | `TesseractOCR.ImageMagick.SkiaSharp`: `ToSKBitmap()` |
| Automatically clean up images or select a zone before OCR | [TesseractOCR.AdaptivePreprocessor](TesseractOCR.AdaptivePreprocessor/README.md) | `TesseractOCR.AdaptivePreprocessor`: `Process`, optional `RegionOfInterest`; does not depend on TesseractOCR |
| Recognize PDF input / create full-color searchable PDFs | [TesseractOCR.Pdf.SkiaSharp](TesseractOCR.Pdf.SkiaSharp/README.md) | `TesseractOCR.Pdf.SkiaSharp`: `ProcessPdf` / `HocrPdfRenderer` |
| Recognize PDF input using ImageMagick and separately installed Ghostscript | [TesseractOCR.Pdf.ImageMagick](TesseractOCR.Pdf.ImageMagick/README.md) | `TesseractOCR.Pdf.ImageMagick`: `ProcessPdf` |
| Read and mask barcodes | [TesseractOCR.Barcodes](TesseractOCR.Barcodes/README.md) | `TesseractOCR.Barcodes`: `ReadBarcodes` / `MaskBarcodes` |
| Detect checkboxes | [TesseractOCR.CheckBoxes](TesseractOCR.CheckBoxes/README.md) | `TesseractOCR.CheckBoxes`: `ReadCheckBoxes`; review model licensing |
| Recognize printed or handwritten text using PaddleOCR | [TesseractOCR.PaddleOCR](TesseractOCR.PaddleOCR/README.md) | `TesseractOCR.PaddleOCR`: `RapidOcr` / `GetHocrDocument` |
| Parse hOCR into a typed object model | [TesseractOCR.HOCR](TesseractOCR.HOCR/README.md) | `TesseractOCR.HOCR`: `HocrParser` / `GetHocrDocument` |
| Combine Tesseract OCR with hOCR, barcodes or checkboxes | `TesseractOCR.HOCR.Tesseract`, `TesseractOCR.Barcodes.Tesseract`, or `TesseractOCR.CheckBoxes.Tesseract` | Install only the integration needed |


HOCR, Barcodes, CheckBoxes, PaddleOCR, AdaptivePreprocessor and the ImageMagick-to-SkiaSharp bridge do not depend on the Tesseract core. Tesseract-specific integrations pull in the core and their required backends. Installing the core alone does not activate integrations. Tesseract OCR requires trained language data; PaddleOCR uses its bundled models instead. Deploy the chosen backend's native runtimes for your OS and architecture.

For example, `TesseractOCR.Barcodes` alone reads and masks barcodes; install `TesseractOCR.Barcodes.Tesseract` instead for the barcode-aware Tesseract workflow. The same applies to `TesseractOCR.CheckBoxes` and `TesseractOCR.CheckBoxes.Tesseract`. Install `TesseractOCR.HOCR.Tesseract` for `Page.GetHocrDocument()` and rectangle conversion helpers. The three integration packages pull in their corresponding components automatically. PaddleOCR targets .NET 10; the checkbox model has AGPL licensing considerations.

On Linux, standalone Barcodes and CheckBoxes need a compatible `SkiaSharp.NativeAssets.Linux` or `SkiaSharp.NativeAssets.Linux.NoDependencies` package in addition to their own native decoder or ONNX runtime. Match the resolved SkiaSharp version and choose assets supported by the deployment platform; PaddleOCR already references the NoDependencies Linux package. See the [image conversion guide](https://sicos1977.github.io/TesseractOCR/image-conversions.html) for pixel formats, resource ownership and platform details.

Install the NuGet package:

```powershell
dotnet add package TesseractOCR
```

For **Windows-only** `System.Drawing.Bitmap` support, install [TesseractOCR.Drawing](TesseractOCR.Drawing/README.md). Import `TesseractOCR.Drawing` and use `bitmap.ToPix()` or `image.ToBitmap()` to create independent disposable copies without image encoding. Transparency is composited over white for OCR; returned bitmaps are opaque. The package targets .NET Framework 4.8, .NET Standard 2.0 and .NET Standard 2.1 without adding System.Drawing to the core package. The .NET Standard targets remain Windows-only; consuming applications must satisfy the resolved dependencies' runtime requirements.

```powershell
dotnet add package TesseractOCR.Drawing
```

For **Magick.NET Q8** or **SkiaSharp SKBitmap** interoperability, choose the corresponding lightweight bridge. Both target .NET Standard 2.0 and 2.1 and support both directions without PDF or preprocessing dependencies:

```powershell
dotnet add package TesseractOCR.ImageMagick
# Or, for SkiaSharp:
dotnet add package TesseractOCR.SkiaSharp
```

```csharp
// ImageMagick bridge:
using TesseractOCR.ImageMagick;
using var pix = magickImage.ToPix();
using var magickCopy = pix.ToMagickImage();
```

```csharp
// SkiaSharp bridge:
using TesseractOCR.SkiaSharp;
using var pix = skBitmap.ToPix(dpi: 300);
using var skiaCopy = pix.ToSKBitmap();
```

Results are independent caller-owned disposable copies. Incoming transparency is composited over white; reverse conversion is opaque and ignores Pix alpha. ImageMagick transfers known DPI; SKBitmap cannot retain DPI. Native platform support depends on the selected backend. AdaptivePreprocessor does not include the ImageMagick bridge; direct `MagickImageExtensions` calls now require the `TesseractOCR.ImageMagick` namespace instead of `TesseractOCR.AdaptivePreprocessor`.

Barcode detection is available as a separate optional package and does not add dependencies to `TesseractOCR`:

```powershell
dotnet add package TesseractOCR.Barcodes
```

Checkbox detection is available through `TesseractOCR.CheckBoxes`; install `TesseractOCR.CheckBoxes.Tesseract` for the Tesseract OCR workflow. Its embedded model is treated as AGPL-3.0; see the [package guide](TesseractOCR.CheckBoxes/README.md) for licensing and usage.

```powershell
dotnet add package TesseractOCR.CheckBoxes
```

[TesseractOCR.PaddleOCR](TesseractOCR.PaddleOCR/README.md) replaces the English and Latin handwriting projects with a PaddleOCR-based recognition pipeline. It bundles PP-OCRv5 Latin by default and offers PP-OCRv6 tiny, small and medium as selectable alternatives. The Latin model can recognize printed and handwritten text but cannot distinguish between them. The package can convert detected lines and word boxes to the same parsed hOCR object model as Tesseract; see its guide for model and migration details.

```powershell
dotnet add package TesseractOCR.PaddleOCR
```

To read words, lines, coordinates and confidences from hOCR, use the independent `TesseractOCR.HOCR` package; see the [package guide](TesseractOCR.HOCR/README.md). Install `TesseractOCR.HOCR.Tesseract` for `page.GetHocrDocument()`.

```powershell
dotnet add package TesseractOCR.HOCR
```

For an adaptive Magick.NET image-preprocessing pipeline, install the optional package and see its [usage guide](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.AdaptivePreprocessor):

```powershell
dotnet add package TesseractOCR.AdaptivePreprocessor
```

For full-color searchable PDFs, also install `TesseractOCR.Pdf.SkiaSharp` as described below.

Tesseract also needs trained language data. Choose one of these options:

- **NuGet:** Find the `TesseractOCR.Languages.*` packages on [nuget.org](https://www.nuget.org/packages?q=TesseractOCR.Languages%20Sicos1977&includeComputedFrameworks=true&prerel=true&sortby=relevance). For example, install English with:

  ```powershell
  dotnet add package TesseractOCR.Languages.English
  ```

  In projects using PackageReference, the language package copies its model to `tessdata` in the build and publish output. Pass `Path.Combine(AppContext.BaseDirectory, "tessdata")` as the engine data path. The default `TesseractOCR.Languages.English` package contains a `tessdata_fast` model; the `TesseractOCR.Languages.Best.English` package contains a `tessdata_best` model. Both support the LSTM engine only, not the legacy engine. The `TesseractOCR.Languages.Osd` and `TesseractOCR.Languages.Best.Osd` packages supply orientation and script detection data, not a recognition language.

  For most applications, `tessdata_fast` is more than sufficient and is generally faster while using less memory. Choose the `Best` package when recognition accuracy matters more than speed and resource use—for example, if testing on representative documents shows that `tessdata_fast` misses important text or makes unacceptable recognition errors. Results depend on the document and language, so compare both models with your own input before deciding; `tessdata_best` does not guarantee better results for every scan.

  To use another output location, set `TesseractOCRLanguageDataDirectory` in `Directory.Build.props` before NuGet imports the package, and update the engine data path accordingly. The property is relative to the build and publish output directories; see the language package README for an example.

- **Manual download:** Download the required `.traineddata` files from Tesseract's [tessdata](https://github.com/tesseract-ocr/tessdata), [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast) or [tessdata_best](https://github.com/tesseract-ocr/tessdata_best) repository, place them in a directory such as `tessdata`, and pass that directory as the engine data path. Choose data compatible with the selected engine mode; both `tessdata_fast` and `tessdata_best` support LSTM only.

In the examples below, `dataPath` is the directory containing the `.traineddata` files (for example, `./tessdata`).

## Microsoft Visual C++ runtimes

The Windows native DLLs are compiled with Visual Studio 2026, so you need these C++ runtimes on your computer:

- X86: https://aka.ms/vs/18/release/vc_redist.x86.exe
- X64: https://aka.ms/vs/18/release/vc_redist.x64.exe
- ARM64: https://aka.ms/vs/18/release/vc_redist.arm64.exe

Windows native binaries are included for x86, x64 and arm64 under the NuGet runtime asset paths `runtimes/win-x86/native`, `runtimes/win-x64/native` and `runtimes/win-arm64/native`. NuGet selects the appropriate files when publishing for a Windows runtime identifier. The loader also accepts the existing architecture-specific directories for applications that deploy the libraries manually.

## Linux native libraries

The package includes glibc-based `linux-x64` and `linux-arm64` Tesseract 5.5.5 and Leptonica 1.87.0 libraries from [conda-forge](https://conda-forge.org/). Their other native dependencies are **not included**. In particular, they require recent conda-forge builds of the C++ runtime, libarchive, curl, and image codecs; standard distribution packages may not satisfy these requirements. These bundled glibc binaries are not compatible with musl-based distributions such as Alpine.

### Alpine Linux (musl)

The package includes musl-native Tesseract 5.5.5 and Leptonica 1.87.0 libraries for x64 and ARM64 under `runtimes/linux-musl-x64/native` and `runtimes/linux-musl-arm64/native`. These are from the Alpine edge community packages for [Tesseract x64](https://pkgs.alpinelinux.org/package/edge/community/x86_64/tesseract-ocr), [Tesseract ARM64](https://pkgs.alpinelinux.org/package/edge/community/aarch64/tesseract-ocr), [Leptonica x64](https://pkgs.alpinelinux.org/package/edge/community/x86_64/leptonica) and [Leptonica ARM64](https://pkgs.alpinelinux.org/package/edge/community/aarch64/leptonica). The loader detects musl and selects these libraries instead of the glibc builds. They provide the compatible `libtesseract.so.5` and `libleptonica.so.6` ABIs. Their other native dependencies (including the C++ runtime, OpenMP runtime and Leptonica image codecs) are not bundled. Install Alpine's `tesseract-ocr` package or the matching shared-library dependencies with `apk`. Language data must still be installed separately.

```sh
apk add tesseract-ocr
```

The musl libraries are sourced from Alpine edge community packages. If you provide alternative musl-native builds, place them in the matching runtime directory or application/custom search directory.

One way to provide the matching glibc dependencies is to create a conda-forge environment and start the application with its library directory on the dynamic linker search path:

```bash
conda create -n tesseract-native -c conda-forge tesseract=5.5.5 leptonica=1.87.0
conda activate tesseract-native
export LD_LIBRARY_PATH="$CONDA_PREFIX/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
dotnet MyApplication.dll
```

Set `LD_LIBRARY_PATH` before starting the process. Install the environment for the same architecture as the application. The NuGet package supplies only the two OCR libraries; conda supplies their dependencies and their own licenses. Native library licenses are included in the NuGet package under `native-licenses`. The builds are conda-forge `tesseract` builds `h9f0f3d7_0` (x64) and `hd98b3ef_0` (ARM64), and `leptonica` builds `hd4727f9_2` (x64) and `h775db3d_2` (ARM64).

## macOS native libraries

The package includes `osx-x64` and `osx-arm64` Tesseract 5.5.5 and Leptonica 1.87.0 libraries from [conda-forge](https://conda-forge.org/). Other native dependencies are **not included**; install the matching conda-forge dependencies for the same architecture as the application. For example:

```bash
conda create -n tesseract-native -c conda-forge tesseract=5.5.5 leptonica=1.87.0
conda activate tesseract-native
export DYLD_FALLBACK_LIBRARY_PATH="$CONDA_PREFIX/lib${DYLD_FALLBACK_LIBRARY_PATH:+:$DYLD_FALLBACK_LIBRARY_PATH}"
dotnet MyApplication.dll
```

The NuGet package supplies only Tesseract and Leptonica; conda supplies their dependencies and their own licenses. Native library licenses are included in the NuGet package under `native-licenses`.

## Recognize a page

```csharp
using System;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

var dataPath = @"./tessdata";
var imagePath = @"./invoice.png";voeg

using var engine = new Engine(dataPath, Language.English, EngineMode.Default);
using var image = Image.LoadFromFile(imagePath);
using var page = engine.Process(image);

Console.WriteLine($"Mean confidence: {page.MeanConfidence}");
Console.WriteLine(page.Text);
```

For multiple images, reuse engines safely with [EnginePool](#recognize-images-in-parallel-with-enginepool) instead of sharing one `Engine` between concurrent scans.

### Visualize recognized regions

```csharp
using var annotated = page.GetHOcrImage(PageIteratorLevel.Word);
annotated.Save("recognized.png", ImageFormat.Png);
// To omit the percentage labels:
using var boxesOnly = page.GetHOcrImage(PageIteratorLevel.Word, showConfidence: false);
// Use larger labels when rendering a high-resolution image:
using var largerLabels = page.GetHOcrImage(PageIteratorLevel.Word, showConfidence: true, labelHeight: 24);
```

Example output from `GetHOcrImage(PageIteratorLevel.Word)`:

![Recognized words outlined in green with confidence percentages above them](images/ocr-confidence.png)

Choose `Block`, `Paragraph`, `TextLine`, `Word`, or `Symbol` to draw one level at a time. Outlines and labels are red below 50% confidence, orange from 50% to below 80%, and green at 80% or above. By default, labels show confidence rounded to a whole percentage; pass `showConfidence: false` to omit them. Labels are anti-aliased and rendered at a height of 12 pixels by default; `labelHeight` accepts values from 8 through 128 pixels. Labels can overlap on dense pages or be clipped on very small images. The boxes use Tesseract's recognition results, even for symbols when character boxes are not enabled in hOCR. The returned 32-bit image is an independent copy and must be disposed; the original is unchanged. For exact confidence values and recognized text, inspect `page.Layout`. A region of interest limits recognition, but boxes remain in the original image's coordinates.

## Recognize PDF documents (optional packages)

Choose one PDF renderer without adding its dependencies to the base package:

- [TesseractOCR.Pdf.SkiaSharp](TesseractOCR.Pdf.SkiaSharp/README.md) uses PDFium and SkiaSharp.
- [TesseractOCR.Pdf.ImageMagick](TesseractOCR.Pdf.ImageMagick/README.md) uses ImageMagick and requires a separately installed Ghostscript. The free/open-source Ghostscript distribution is typically licensed under the GNU AGPL; review its [licensing requirements](https://ghostscript.com/licensing/) before deployment. Its namespace is `TesseractOCR.Pdf.ImageMagick`.

For example, with the SkiaSharp package:

```powershell
dotnet add package TesseractOCR.Pdf.SkiaSharp
```

```csharp
using TesseractOCR.Pdf.SkiaSharp;

var pages = engine.ProcessPdf("invoice.pdf", dpi: 300);
var pooledPages = await pool.ProcessPdfAsync("invoice.pdf", dpi: 300);
```

Alternatively, install the ImageMagick package and a compatible [Ghostscript](https://ghostscript.com/releases/gsdnld.html) for the application's architecture:

```powershell
dotnet add package TesseractOCR.Pdf.ImageMagick
```

```csharp
using TesseractOCR.Pdf.ImageMagick;

var pages = engine.ProcessPdf("invoice.pdf", dpi: 300);
var pooledPages = await pool.ProcessPdfAsync("invoice.pdf", dpi: 300);
```

Ghostscript's free/open-source distribution is typically licensed under the GNU AGPL; a commercial license is also available. Check the [Ghostscript licensing terms](https://ghostscript.com/licensing/) and your obligations before deployment. On Windows, `MagickNET.SetGhostscriptDirectory` can specify its installation directory.

Both backends accept files, byte arrays and readable, seekable streams, and return one text entry per page in document order. Streams remain open. `PdfImage.RenderPages` exposes disposable `Pix.Image` pages for preprocessing or advanced OCR output. Import only the chosen backend's namespace for extension methods. See the package READMEs for platform requirements, cancellation and resource ownership; ImageMagick renders the entire document before yielding the first page and may use substantial memory and temporary disk space.

## Read barcodes and create full-color searchable PDFs

The optional [TesseractOCR.Barcodes](TesseractOCR.Barcodes/README.md) package uses ZXingCpp to decode 1D and 2D barcodes from SkiaSharp `SKBitmap` images. The core `TesseractOCR` package does not depend on a barcode library. `ReadBarcodes` returns decoded text, format and bounding boxes; optionally specify allowed formats and decoding options. `MaskBarcodes` returns a new image with barcode areas painted white, so OCR is less likely to mistake barcode lines for text. See the [barcode package guide](TesseractOCR.Barcodes/README.md) for native runtime requirements and ZXingCpp behavior.

Install `TesseractOCR.Barcodes.Tesseract` for the Tesseract workflow. `ProcessWithBarcodes` detects barcodes on the original image, masks them for OCR, and injects the decoded values into the resulting XHTML hOCR. Pass that enriched hOCR and the **original unmasked image** to `HocrPdfRenderer` from `TesseractOCR.Pdf.SkiaSharp` to retain the color scan as the PDF background while keeping both recognized words and barcode values selectable/searchable:

```powershell
dotnet add package TesseractOCR.Barcodes.Tesseract
dotnet add package TesseractOCR.Pdf.SkiaSharp
```

```csharp
using System;
using System.IO;
using TesseractOCR;
using TesseractOCR.Barcodes;
using TesseractOCR.Enums;
using SkiaSharp;
using TesseractOCR.Pdf.SkiaSharp;
using ZXingCpp;

var dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
var originalImageBytes = File.ReadAllBytes("invoice.png");
using var image = SKBitmap.Decode(originalImageBytes);
using var engine = new Engine(dataPath, Language.English);
var options = new BarcodeReadOptions
{
    TryHarder = true,
    AutoRotate = false,
    UseCode39ExtendedMode = false,
    UseCode39RelaxedExtendedMode = false
};
var result = engine.ProcessWithBarcodes(image, options,
    formats: new[] { BarcodeFormat.QRCode, BarcodeFormat.Code128, BarcodeFormat.EAN13 });

Console.WriteLine($"Decoded {result.Barcodes.Count} barcode(s).");
using var pdf = File.Create("invoice-searchable.pdf");
HocrPdfRenderer.Render(pdf, originalImageBytes, result.Hocr,
    new HocrPdfOptions { Dpi = 300, JpegQuality = 85, Title = "Invoice", Author = "Example" });
```

For multi-page output, create an `HocrPdfPage` for each original image (or its original encoded bytes) and enriched hOCR, then pass the page sequence to `HocrPdfRenderer.Render`. Configure resolution, JPEG quality and PDF title/author with `HocrPdfOptions`. The hOCR and PDF renderer preserve their XHTML structure and image colors; masking is only applied to the separate copy used for OCR. See the [barcode package README](TesseractOCR.Barcodes/README.md) and [SkiaSharp PDF README](TesseractOCR.Pdf.SkiaSharp/README.md) for API details and lifetime requirements.

## Recognize images in parallel with EnginePool

`EnginePool` belongs to this package and pools `TesseractOCR.Engine`, not the separate Charles Weld `Tesseract` package's `TesseractEngine`. Existing `Engine` constructors and `Process` overloads remain available. Create one pool for a group of scans or for the application lifetime, reuse it across workers, and dispose it after the workers finish. Creating a pool for each image prevents engine reuse.

The pool bounds both active and retained engines; requests wait asynchronously when all engines are busy. `maximumEngines` must be positive and defaults to `Environment.ProcessorCount` when omitted. Engines are created lazily and exclusively used for one scan at a time. Each page is disposed before its engine is returned and adaptive classifier state is cleared between scans. Failed scans discard their engine. `ProcessAsync` returns recognized plain text; optionally pass a `PageSegMode` to select the page layout for a scan.

To use multiple languages in a standalone pool, pass a Tesseract expression such as `new EnginePool(dataPath, "eng+nld")` or a sequence such as `new EnginePool(dataPath, new[] { Language.English, Language.Dutch })`. The supplied order is preserved for standalone pools.

To observe pool activity, pass an `ILogger` as the third argument, for example `new EnginePool(dataPath, Language.English, logger, maximumEngines: workers)`. Configure the logger to enable `Debug`: pool creation and closure, engine creation and disposal, and acquisition and return are logged at that level. Engine IDs correlate events within a process. This logger is used for pool events only and is not passed to the existing thread-local engine logger. With no logger, pool logging is disabled.

### Dependency injection and warmed language pools

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR;

services.AddTesseractOcr(dataPath, new[] { "eng", "eng+nld" }, maximumEngines: 2);

// Resolve at application startup to initialize the configured language pools.
var pools = serviceProvider.GetRequiredService<EnginePoolProvider>();
var pool = pools.GetPool("nld+eng"); // Reuses the warmed eng+nld pool.
using var image = TesseractOCR.Pix.Image.LoadFromFile("invoice.bmp");
var text = await pool.ProcessAsync(image);
```

As with `AddPaddleOcr`, registration is lazy: resolving the singleton warms one engine for each configured language combination. Resolve it during startup if the first request must not pay initialization costs. Other combinations are initialized and warmed on first lookup. Each pool can create additional engines on demand up to `maximumEngines`; this limit applies per combination, not globally. Limit the combinations accepted from untrusted input to avoid unbounded resource usage. The DI container owns the provider and its pools; callers must not dispose them. Initialization errors propagate and already-created pools are cleaned up. Repeated registrations retain the first registration.

The provider trims, sorts and deduplicates language names using ordinal, case-sensitive comparison: `nld+eng` and `eng+nld` share the same pool. This also means Tesseract receives the sorted order, which can affect recognition compared with a deliberately ordered expression. Use a standalone `EnginePool` if language priority must be preserved. Install all requested traineddata files before warming a pool.

For initialization settings other than the provider defaults, construct an immutable configuration and warm it explicitly at startup:

```csharp
using System.Collections.Generic;
using TesseractOCR.Enums;

var settings = new EnginePoolConfiguration(dataPath, "eng", EngineMode.LstmOnly,
    initialOptions: new Dictionary<string, object>
    {
        ["load_system_dawg"] = false,
        ["load_freq_dawg"] = false
    },
    userWords: "invoiceword\ncustomerword\n");
var configuredPool = pools.GetPool(settings); // Initializes and warms this configuration.
```

A configuration snapshots its options, configuration file bytes and UTF-8 user words at construction. Alternatively, pass `user_words_file` in `initialOptions`; its contents, not its source path, determine identity. Files are copied into pool-owned temporary storage and deleted only after shutdown and the last active engine is disposed. Data path, normalized languages, engine mode, initial options, ordered configuration file contents, `setOnlyNonDebugVariables` and word contents all contribute to pool identity. Keep traineddata files unchanged while pools use them. Different configurations have separate capacity limits; restrict untrusted configuration input.

To prevent process-wide Tesseract parameter changes, configuration files and initial options currently accept only `load_system_dawg`, `load_freq_dawg`, `tessedit_char_whitelist`, `tessedit_char_blacklist`, `hocr_char_boxes` and `preserve_interword_spaces`; `user_words_file` is accepted only in `initialOptions`. Other variables, including instance-local ones not yet verified, are rejected. Configuration files must be UTF-8 without BOM, contain at most 200 UTF-8 bytes per line and use unindented parameter lines. Tesseract's native LSTM implementation may use its own dictionary defaults even when the corresponding engine variables are set; verify dictionary behavior for the installed native runtime and language data.

`ExecuteAsync` provides exclusive engine access until the asynchronous callback completes. Use and dispose pages, iterators and renderers inside the callback, and return only independent results. Never dispose or retain the engine. A callback can change `DefaultPageSegMode`, the string variables `tessedit_char_whitelist` and `tessedit_char_blacklist`, and the boolean `hocr_char_boxes`. These are restored and verified, and adaptive classifier and document dictionary state is cleared before reuse. Tesseract's native adaptive reset returns no status, so its success cannot be independently checked. Other variables and global cache changes are rejected because some Tesseract parameters are process-wide. If the callback uses other native operations, including layout iterators, orientation detection, PDF rendering or a named input, the engine is discarded instead of reused because their full state cannot be verified. Callback or reset failures also discard the engine.

```csharp
// The DI container owns pools and engines; each request owns its image.
var pool = pools.GetPool("eng");
async Task<OcrResult> RecognizeAsync(string path, CancellationToken token)
{
    using var image = TesseractOCR.Pix.Image.LoadFromFile(path);
    return await pool.ExecuteAsync(engine =>
    {
        using var page = engine.Process(image);
        return Task.FromResult(new OcrResult(page.Text, page.MeanConfidence, page.HOcrText()));
    }, token);
}

var first = await RecognizeAsync("invoice1.bmp", CancellationToken.None);
var second = await RecognizeAsync("invoice2.bmp", CancellationToken.None);

record OcrResult(string Text, float MeanConfidence, string Hocr);
```

Set `OMP_THREAD_LIMIT` at process startup, before any Tesseract or OpenMP initialization. It is process-wide and may affect other OpenMP libraries; setting it later may have no effect. Tune the pool size for available memory and workload rather than assuming more engines are always faster.

The following example targets .NET 6 or later (`Parallel.ForEachAsync`); the library itself also supports .NET Standard. Each worker owns and disposes its image. Exceptions propagate from `Parallel.ForEachAsync`, and disposal occurs even on failure:

```csharp
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

Environment.SetEnvironmentVariable("OMP_THREAD_LIMIT", "1");
string dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
string[] paths = { "invoice1.bmp", "invoice2.bmp", "invoice3.bmp" };
string[] results = new string[paths.Length];
int workers = Environment.ProcessorCount;

using var pool = new EnginePool(dataPath, Language.English, EngineMode.LstmOnly, workers);
using var cancellation = new CancellationTokenSource();
await Parallel.ForEachAsync(Enumerable.Range(0, paths.Length),
    new ParallelOptions { MaxDegreeOfParallelism = workers, CancellationToken = cancellation.Token },
    async (index, token) =>
    {
        using var image = Image.LoadFromFile(paths[index]);
        results[index] = await pool.ProcessAsync(image, cancellationToken: token);
    });

for (int i = 0; i < paths.Length; i++)
    Console.WriteLine($"{paths[i]}: {results[i]}");
```

The example uses BMP files. Image format support depends on the native Leptonica build.

`ProcessAsync` and `ExecuteAsync` wait asynchronously for capacity, but native recognition runs synchronously on the calling worker. Cancellation stops waiting and is checked before execution; it cannot interrupt a native scan already in progress. Do not share or dispose an image during a scan. Disposing the pool rejects new and waiting requests and disposes idle engines immediately; callbacks already running may finish and dispose their engines on return. Await all workers before disposing the pool when shutdown must wait for them.

## Choose an OCR engine and page segmentation mode

`EngineMode` selects the recognition engine when you create an `Engine`. `PageSegMode` tells Tesseract what layout to expect in each image; pass it to `Process` or set `Engine.DefaultPageSegMode`.

### Engine modes

| Mode | What it does |
| --- | --- |
| `TesseractOnly` | Uses the legacy OCR engine. Choose this only when your language data includes legacy engine data. |
| `LstmOnly` | Uses the newer neural-network (LSTM) engine. This is the recommended choice for current language data, including `tessdata_fast` models. |
| `TesseractAndLstm` | Uses the combined legacy and LSTM engine. The language data must support both engines; LSTM-only models cannot be used with this mode. |
| `Default` | Lets Tesseract select its default engine mode. This currently uses the LSTM engine. |

### Page segmentation modes

| Mode | What it assumes or does |
| --- | --- |
| `OsdOnly` | Detects page orientation and script only; it does not recognize text. |
| `AutoOsd` | Automatically segments the page, detects orientation and script, and recognizes text. |
| `AutoOnly` | Analyses the page layout automatically, without orientation/script detection or text recognition. |
| `Auto` | Automatically segments the page and recognizes text, without orientation/script detection. This is the default. |
| `SingleColumn` | A single column of text, with variable-sized text. |
| `SingleBlockVertText` | A single block of vertically aligned text. |
| `SingleBlock` | A single, uniform block of text. |
| `SingleLine` | A single line of text. |
| `SingleWord` | A single word. |
| `CircleWord` | A single word arranged in a circle. |
| `SingleChar` | A single character. |
| `SparseText` | Finds as much text as possible, without assuming a particular reading order. |
| `SparseTextOsd` | Finds sparse text and also detects orientation and script. |
| `RawLine` | A single text line, bypassing Tesseract-specific line-recognition heuristics. |

OSD means orientation and script detection, and requires suitable `osd` language data. For example, use a single-line mode for a cropped line rather than asking automatic page segmentation to interpret it as a full page:

```csharp
using var engine = new Engine(dataPath, Language.English, EngineMode.LstmOnly);
using var image = Image.LoadFromFile(imagePath);
using var page = engine.Process(image, PageSegMode.SingleLine);
```

`PageSegMode.Count` is an internal enum sentinel, not a mode to pass to `Process`.

## Prepare images for OCR

The image API can convert to grayscale (`ConvertToGray`), normalize an uneven background (`NormalizeBackground` or `NormalizeBackgroundFlexible`), normalize contrast (`NormalizeContrast`), filter noise (`MedianFilter`), invert pixels, binarize using a fixed threshold (`Binarize`), and crop or add/remove borders. Binary images also support `Dilate`, `Erode`, `Open`, and `Close`. `RemoveAlpha` composites 32-bit RGBA images on white; for other images it returns a shared reference.

Each result must be disposed. Test preprocessing choices against your own images: Tesseract already performs preprocessing, and extra operations can reduce accuracy.

For an automatic Magick.NET preprocessing pipeline with image analysis, adaptive cleanup, deskew and configurable image output (PNG by default), install the optional [TesseractOCR.AdaptivePreprocessor package](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.AdaptivePreprocessor). It normalizes resolution to 300 DPI by default, supporting enlargement and reduction. Configure `TargetResolution`, `TargetPaperFormat`, `Orientation` and `Alignment` for exact paper canvases and predictable ROI positioning; A4 at 300 DPI is 2480 x 3508 pixels in portrait or 3508 x 2480 in landscape, without additional border padding. Set `TargetPaperFormat` to `PaperFormat.Default` to use the incoming dimensions without an output paper canvas. Set `EnableDeskew = false` to skip automatic deskew. Set `TrimExcessMargins` to remove empty margins before fitting the canvas. It is separate from the core image helpers shown here and does not change their behavior. Compare its results with the built-in image helpers on your own scans; applying multiple preprocessing pipelines can reduce OCR accuracy.

```csharp
using System;
using System.IO;
using TesseractOCR.AdaptivePreprocessor;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

var imageBytes = File.ReadAllBytes("invoice.png");
var (processedBytes, result) = new DocumentPreprocessor().Process(imageBytes);
foreach (var warning in result.Warnings)
    Console.WriteLine(warning);

Console.WriteLine($"Output quality: {result.QualityConfidence:F2}");
var bytesForOcr = result.IsRecommendedForOcr ? processedBytes : imageBytes;
using var preprocessedImage = Image.LoadFromMemory(bytesForOcr);
using var engine = new Engine(dataPath, Language.English);
using var page = engine.Process(preprocessedImage);
Console.WriteLine(page.Text);
```

A conservative input check can skip preprocessing for certain already clean black-and-white pages; inspect `ProcessingSkipped` and set `ForceProcessing = true` to force the pipeline. This check is not proof of OCR accuracy. Opt-in `UseProblemBasedCleanup` independently assesses grayscale shadow and contrast operations and reports `CleanupDecisions`; it does not individually guard deskew, scaling or explicit binary output. Compare recognized text on representative scans before enabling it. The preprocessor evaluates final-image contrast, brightness, edge sharpness and output DPI. `QualityConfidence` ranges from 0.0 to 1.0, `Warnings` explains detected problems in English, and `IsRecommendedForOcr` is true at scores of at least 0.60. The example explicitly falls back to the original bytes below that threshold. This heuristic is not an OCR accuracy probability or proof that one image is better than another. Blank pages, sparse content and large white canvases can lower the score. See the [preprocessor quality diagnostics](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.AdaptivePreprocessor#quality-diagnostics-and-fallback) for thresholds and limitations.

```csharp
using System;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

using var image = Image.LoadFromFile(@"./invoice.png");
using var gray = image.ConvertToGray();
using var normalized = gray.NormalizeBackground();
using var binary = normalized.Binarize(160);
using var bordered = binary.AddBorder(10);
using var engine = new Engine(@"./tessdata", Language.English);
using var page = engine.Process(bordered);
Console.WriteLine(page.Text);
```

## Realistic expectations

TesseractOCR and its optional preprocessing library aim to get the best possible results from your documents, but there is no magic wand that makes every type of scan 100% perfect or guarantees error-free OCR. Blur, shadows, compression, handwriting, complex layouts and poor originals can all limit recognition. Preprocessing cannot reliably restore missing detail, and a transformation that helps one scan may reduce accuracy on another.

Evaluate representative documents, compare results with and without preprocessing, and tune language data, page segmentation and image settings for your workload. Keep the original images and validate recognized text; critical workflows should include human review or other checks instead of relying on perfect recognition.

## Inspect page layout

A recognized page exposes blocks, paragraphs, text lines, words, and symbols. Use their bounding boxes and confidence values when you need more than the combined text. `ConfidencePercentage` formats an element's confidence with two decimal places and a percent sign using the current culture; `page.MeanConfidencePercentage` does the same for the page average. The existing numeric `Confidence` uses a 0–100 scale, whereas `MeanConfidence` uses a 0–1 scale. Skew and orientation confidence scores are not percentages.

```csharp
using System;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

using var engine = new Engine(@"./tessdata", Language.English);
using var image = Image.LoadFromFile(@"./invoice.png");
using var page = engine.Process(image);

foreach (var block in page.Layout)
{
    Console.WriteLine($"Block (confidence {block.ConfidencePercentage}): {block.Text}");

    foreach (var paragraph in block.Paragraphs)
    foreach (var line in paragraph.TextLines)
    foreach (var word in line.Words)
    {
        var box = word.BoundingBox;
        Console.WriteLine($"{word.Text}: confidence {word.ConfidencePercentage}, " +
                          $"box {box?.X1},{box?.Y1} - {box?.X2},{box?.Y2}");
    }
}
```

## Write OCR output with a renderer

Renderers write OCR results to common text, document, and training formats. The output path passed to a renderer is a base path; Tesseract adds the format-specific extension.

This example writes recognized text to a `.txt` file:

```csharp
using System;
using System.IO;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.Renderers;

var dataPath = @"./tessdata";
var imagePath = @"./invoice.png";
var outputBase = @"./output/invoice"; // Do not include an extension
Directory.CreateDirectory(@"./output");

using var engine = new Engine(dataPath, Language.English);
using var image = Image.LoadFromFile(imagePath);
using var page = engine.Process(image);
using var renderer = Result.CreateTextRenderer(outputBase);

using (renderer.BeginDocument(Path.GetFileNameWithoutExtension(imagePath)))
{
    if (!renderer.AddPage(page))
        throw new InvalidOperationException("Failed to add the page to the renderer.");
}
```

Choose a renderer based on the output you need:

| Renderer / format | Output |
| --- | --- |
| `Text` | UTF-8 plain text for straightforward text extraction. |
| `Hocr` | HTML with hOCR markup, word positions, and confidence; the renderer can optionally include font information. |
| `Pdf` | Searchable PDF with the source page image and an OCR text layer. |
| `PdfTextonly` | PDF containing only the OCR text layer, without page images. |
| `Unlv` | Legacy Tesseract UNLV text format. |
| `Box` | Character-level bounding boxes, commonly used by OCR training workflows. |
| `Alto` | ALTO XML with structured page layout and recognized text. |
| `Page` | PAGE XML with page regions, lines, words, and recognized text. |
| `Tsv` | Tab-separated page, layout, word, bounding-box, and confidence data. |
| `LstmBox` | Box output for Tesseract LSTM training workflows. |
| `WordStrBox` | Word-level box output, with one box for each recognized word. |

Other formats can be created directly with `Result.CreateHOcrRenderer(outputBase)`, `Result.CreatePdfRenderer(outputBase, dataPath, textonly: false)`, or `Result.CreateTsvRenderer(outputBase)`.

To write several formats from one OCR pass, combine the renderers with `AggregateResult`. It forwards document and page operations and disposes its child renderers:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.Renderers;

var dataPath = @"./tessdata";
var imagePath = @"./invoice.png";
var outputBase = @"./output/invoice";
Directory.CreateDirectory(@"./output");

using var engine = new Engine(dataPath, Language.English);
using var image = Image.LoadFromFile(imagePath);
using var page = engine.Process(image);
using var renderer = new AggregateResult(Result.CreateRenderers(
    outputBase,
    dataPath,
    new List<RenderFormat> { RenderFormat.Text, RenderFormat.Hocr, RenderFormat.Tsv }));

using (renderer.BeginDocument(Path.GetFileNameWithoutExtension(imagePath)))
{
    if (!renderer.AddPage(page))
        throw new InvalidOperationException("Failed to add the page to one or more renderers.");
}
```

For more examples, see the [examples on the project wiki](https://github.com/Sicos1977/TesseractOCR/wiki/examples.md).

Supported input formats
=======================

Tesseract uses the bundled Leptonica 1.87.0 library to read images. Supported formats depend on the codecs included in the native Leptonica build and include:

- PNG (libpng and zlib)
- JPEG (libjpeg or libjpeg-turbo)
- TIFF (libtiff and zlib)
- JPEG 2000 (OpenJPEG)
- GIF (giflib)
- WebP (libwebp)
- BMP and PNM

The core loads images through Leptonica-backed `Pix.Image`, keeping image loading independent of System.Drawing. Use the optional Drawing, ImageMagick or SkiaSharp bridge above to convert an existing image object to/from Pix; the core does not accept those backend objects directly. To save a WebP image, specify the format explicitly: `image.Save("output.webp", ImageFormat.WebP)` (`ImageFormat` is in `TesseractOCR.Enums`).

Logging
=======

TesseractOCR accepts the Microsoft `ILogger` interface, so you can use any compatible logging provider. Built-in logger implementations are available in the `TesseractOCR.Loggers` namespace. For example, pass the built-in console logger to the engine:

```csharp
using var logger = new TesseractOCR.Loggers.Console();
using var engine = new Engine(@"./tessdata", Language.English, logger: logger);
```

In Visual Studio's Package Manager Console, install the package with:

```powershell
Install-Package TesseractOCR
```


## License Information

* Copyright 2012-2019 Charles Weld (https://github.com/charlesw)
* Copyright 2021-2027 Kees van Spelde

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

    http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.

Core Team
=========
* [Sicos1977](https://github.com/sicos1977) (Kees van Spelde)
