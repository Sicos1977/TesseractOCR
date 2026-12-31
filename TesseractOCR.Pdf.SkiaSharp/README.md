# TesseractOCR.Pdf.SkiaSharp

Optional PDF input for `TesseractOCR.Engine` and `TesseractOCR.EnginePool`. The PDF input extension methods use the `TesseractOCR.Pdf.SkiaSharp` namespace.

```powershell
dotnet add package TesseractOCR.Pdf.SkiaSharp
dotnet add package TesseractOCR.Languages.English
```

```csharp
using System;
using System.IO;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Pdf.SkiaSharp;

var dataPath = Path.Combine(AppContext.BaseDirectory, "tessdata");
using var engine = new Engine(dataPath, Language.English);
var pages = engine.ProcessPdf("invoice.pdf");
foreach (var text in pages)
	Console.WriteLine(text);

using var pool = new EnginePool(dataPath, Language.English, maximumEngines: 2);
using var stream = File.OpenRead("invoice.pdf");
var pooledPages = await pool.ProcessPdfAsync(stream, dpi: 300);
```

Both methods accept a filename, `byte[]`, or readable, seekable `Stream`. Results contain one plain-text entry per page (including blank pages), in PDF order. All pages are rasterized and OCR'd, even when a PDF already contains selectable text. Optional arguments: `dpi` (positive, default 300), `pageSegMode`, `password` for encrypted PDFs, `cancellationToken`, and an `ILogger` for rendering and page progress. The logger is forwarded from PDF OCR to page rendering; configure the OCR engine or pool logger when creating it to receive Tesseract engine events. Invalid PDFs, wrong passwords, I/O and native dependency failures propagate as exceptions, not empty results. Streams remain open, are read from the beginning, and may have their position changed. Do not modify input bytes or streams during processing.

For image preprocessing, layout, confidence or other OCR output, render pages yourself:

```csharp
foreach (var image in PdfImage.RenderPages("invoice.pdf", dpi: 300))
{
	using (image)
	using (var page = engine.Process(image))
		Console.WriteLine($"{page.MeanConfidence}: {page.Text}");
}
```

Dispose every rendered `Pix.Image`. Enumeration is lazy; keep input streams open and dispose the enumerator when stopping early (`foreach` does this automatically). Extension methods dispose all their own images and OCR pages, never the caller's engine, pool or stream. Only one page image is retained at a time; text results are collected in memory. Do not use an `Engine` concurrently. Multiple documents can share an `EnginePool` from separate workers, but each document processes its pages sequentially. Waiting for pool capacity is asynchronous; rendering and OCR execute synchronously on the calling worker. Cancellation is checked between native operations and while waiting for pool capacity; it cannot interrupt native rendering or OCR already in progress.

## Full-color searchable PDFs from hOCR

The optional `TesseractOCR.Barcodes.Tesseract` package can recognize and mask barcodes, then inject decoded values into hOCR using Tesseract. Use the original image as the PDF background so that masking never affects the color scan:

```csharp
using System.IO;
using TesseractOCR.Barcodes;
using SkiaSharp;
using TesseractOCR.Pdf.SkiaSharp;

var originalImageBytes = File.ReadAllBytes("scan.png");
using var bitmap = SKBitmap.Decode(originalImageBytes);
var processed = engine.ProcessWithBarcodes(bitmap, tryHarder: true);
using var output = File.Create("scan.pdf");
HocrPdfRenderer.Render(output, originalImageBytes, processed.Hocr,
    new HocrPdfOptions { Dpi = 300, JpegQuality = 85, Title = "Scan", Author = "Example" });
```

`HocrPdfRenderer` also accepts a `Pix.Image` directly or a sequence of `HocrPdfPage` objects for multi-page PDFs, and its `Render` overloads accept an optional `ILogger` for progress and failures. It preserves the original raster colors and draws each hOCR word as transparent selectable PDF text, horizontally fitted to the word's `bbox`. PDF metadata, DPI and JPEG encoding quality are configurable. The output stream remains owned by the caller.

## Dependencies and platforms

SkiaSharp cannot read/render PDF documents by itself. This package uses [PDFtoImage](https://github.com/sungaila/PDFtoImage) (MIT), which renders with PDFium and returns SkiaSharp bitmaps. Pages are composited on white, including annotations and form values, converted losslessly in memory to `Pix.Image`, and given the requested DPI. No temporary image files or `System.Drawing.Common` are used. PDFium serializes native rendering within a process; an engine pool does not make PDF rendering parallel.

The package targets .NET Framework 4.8 and .NET Standard 2.1 (.NET Core 3.0+ / modern .NET). PDFtoImage supplies its PDFium and SkiaSharp native runtime dependencies transitively. Actual platform support is the intersection with TesseractOCR: bundled OCR binaries support Windows x86/x64/ARM64, glibc Linux x64/ARM64 and macOS x64/ARM64. Linux and macOS may require separately installed native dependencies. See the main repository README for Tesseract runtime prerequisites and language data.

Installing only `TesseractOCR` does **not** bring in PDFtoImage, PDFium or SkiaSharp. These dependencies are confined to this optional package. This package requires TesseractOCR 5.5.3 or later, which includes `EnginePool`; publish the updated core package before the PDF package. From the repository root, build both packages with:

```powershell
dotnet pack TesseractOCR\TesseractOCR.csproj -c Release -p:GeneratePackageOnBuild=false
dotnet pack TesseractOCR.Pdf.SkiaSharp\TesseractOCR.Pdf.SkiaSharp.csproj -c Release -p:GeneratePackageOnBuild=false
```

Run PDF regression tests with `dotnet test TesseractOCR.Pdf.Tests\TesseractOCR.Pdf.Tests.csproj -c Release`. The test project targets .NET 10; packing the library builds both .NET Framework 4.8 and .NET Standard 2.1 assemblies.
