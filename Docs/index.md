# TesseractOCR documentation

TesseractOCR is an ecosystem of optional document-processing packages, originally built as a .NET wrapper for the Tesseract OCR engine. It also offers independent PaddleOCR, barcode and checkbox recognition, image preprocessing, and a shared hOCR model. This site contains the generated API reference and usage guides.

## Project and native library versions

- **Tesseract API:** 5.5.5
- **Leptonica:** 1.87.0
- **Core library targets:** .NET Standard 2.0 and .NET Standard 2.1

The Tesseract core bundles native libraries for Windows (x86, x64, and ARM64), Linux/glibc and Alpine/musl (x64 and ARM64), and macOS (x64 and ARM64). Linux and macOS system dependencies may need to be installed separately; see the main README. The wrapper uses Leptonica's `Pix.Image` API to load images. Other packages have their own target frameworks and native runtime requirements; PaddleOCR targets .NET 10.

## Get started

Install the NuGet package and provide trained language data in a `tessdata` directory. The `dataPath` argument points to the parent directory containing `tessdata`.

```powershell
dotnet add package TesseractOCR
```

```csharp
using System;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

using var engine = new Engine(@"./", Language.English);
using var image = Image.LoadFromFile(@"./invoice.png");
using var page = engine.Process(image);

Console.WriteLine(page.Text);
Console.WriteLine($"Mean confidence: {page.MeanConfidence}");
```

Download trained language files from [tessdata](https://github.com/tesseract-ocr/tessdata) or [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast).

## Choose the smallest package set

As the project grew, engine, image and feature dependencies became intertwined. The packages are now separated so applications do not need unrelated OCR engines, backends, native libraries or models. NuGet resolves each selected package's declared dependencies automatically; standalone packages still bring their own required dependencies. Shared hOCR provides a uniform model and image-pixel coordinates across recognition features.

| Task | Install |
| --- | --- |
| Tesseract OCR | `TesseractOCR` and trained language data or a `TesseractOCR.Languages.*` package |
| Parse existing hOCR | `TesseractOCR.HOCR` |
| Parse a Tesseract `Page` as hOCR | `TesseractOCR.HOCR.Tesseract` |
| Detect and mask barcodes | `TesseractOCR.Barcodes` |
| Detect barcodes and run Tesseract | `TesseractOCR.Barcodes.Tesseract` |
| Detect and mask checkboxes | `TesseractOCR.CheckBoxes` |
| Detect checkboxes and run Tesseract | `TesseractOCR.CheckBoxes.Tesseract` |
| PaddleOCR printed or handwritten text | `TesseractOCR.PaddleOCR` (.NET 10) |
| Image preprocessing | `TesseractOCR.AdaptivePreprocessor` |
| Image conversions | `TesseractOCR.Drawing` (Windows), `TesseractOCR.ImageMagick`, `TesseractOCR.SkiaSharp`, or `TesseractOCR.ImageMagick.SkiaSharp` as needed |
| PDF input and full-color searchable output | `TesseractOCR.Pdf.SkiaSharp`; alternatively `TesseractOCR.Pdf.ImageMagick` for PDF input with ImageMagick and Ghostscript |

HOCR, Barcodes, CheckBoxes, PaddleOCR, AdaptivePreprocessor and the ImageMagick-to-SkiaSharp bridge do not depend on Tesseract. The `.Tesseract` integration packages bring in the engine and their respective feature packages. CheckBoxes includes an ONNX model with AGPL licensing considerations. On Linux, standalone Barcodes and CheckBoxes require a compatible `SkiaSharp.NativeAssets.Linux` or `SkiaSharp.NativeAssets.Linux.NoDependencies` package; PaddleOCR already references the latter. Check platform and architecture support for all selected native assets.

Start with the [image conversion guide](image-conversions.md), [optional extensions guide](extensions.md), and the [main README](https://github.com/Sicos1977/TesseractOCR/blob/master/README.md) for examples and migration details.

For adaptive Magick.NET image preprocessing, see the [image preprocessing guide](adaptive-preprocessor.md). It covers grayscale cleanup, deskew, resolution normalization, standard paper canvases and alignment, ROI considerations, quality warnings, and application-controlled fallback to the original image.

## Render recognized text

Renderers produce different representations of recognized pages. Create a renderer with a base output path (without an extension), begin a document, add each recognized page, then dispose the renderer to finish the output.

```csharp
using System;
using System.IO;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
using TesseractOCR.Renderers;

var outputBase = @"./output/invoice";
Directory.CreateDirectory(@"./output");

using var engine = new Engine(@"./", Language.English);
using var image = Image.LoadFromFile(@"./invoice.png");
using var page = engine.Process(image);
using var renderer = Result.CreateTextRenderer(outputBase);

using (renderer.BeginDocument("invoice"))
{
	if (!renderer.AddPage(page))
		throw new InvalidOperationException("Failed to add the page to the renderer.");
}
```

| Format | Purpose |
| --- | --- |
| `Text` | Plain UTF-8 text. |
| `Hocr` | HTML with OCR structure, word locations, and confidence values. |
| `Pdf` | Searchable PDF with the original page image and an OCR text layer. |
| `PdfTextonly` | PDF containing only the OCR text layer. |
| `Unlv` | Legacy Tesseract text format. |
| `Box` | Character bounding boxes, commonly used for OCR training. |
| `Alto` | ALTO XML with recognized text and page layout. |
| `Page` | PAGE XML with page regions, lines, words, and text. |
| `Tsv` | Tab-separated layout, text, coordinates, and confidence values. |
| `LstmBox` | Box output for LSTM training workflows. |
| `WordStrBox` | Word-level bounding boxes. |

Use `AggregateResult` to send pages to multiple renderers in a single processing pass. See the [README](https://github.com/Sicos1977/TesseractOCR/blob/master/README.md) for a complete example and additional usage details.

## Build the documentation site

Install the [DocFX command-line tool](https://dotnet.github.io/docfx/) and run `build.bat` from the solution-level `Docs` directory. The script generates API metadata from the core, ImageMagick and SkiaSharp bridge projects and builds the site into `Docs/_site`. Run `serve.bat` to preview the generated site locally.

The GitHub Pages workflow builds and publishes the site on pushes to `master` and can also be run manually. In the repository's Pages settings, set the build and deployment source to **GitHub Actions**.

The API metadata job generates reference pages from the core `TesseractOCR`, `TesseractOCR.ImageMagick` and `TesseractOCR.SkiaSharp` projects. See the [image conversion guide](image-conversions.md), [optional extensions guide](extensions.md) and [adaptive image preprocessing guide](adaptive-preprocessor.md) for installation, deployment and usage.

## API reference

Use the **API Reference** entry in the navigation to browse public classes, methods, properties, and their XML documentation.
