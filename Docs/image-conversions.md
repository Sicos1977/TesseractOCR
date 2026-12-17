# Image conversion packages

Choose a bridge for the image library your application uses. These packages
convert pixels in memory; they do not recognize text, render PDFs, or run the
adaptive preprocessing pipeline by themselves. The core TesseractOCR package
stays independent of all three image backends.

| Application task | Package | Import | APIs |
| --- | --- | --- | --- |
| Load an image file or encoded bytes directly for OCR | `TesseractOCR` | `TesseractOCR.Pix` | `Image.LoadFromFile`, `Image.LoadFromMemory` |
| Work with System.Drawing.Bitmap on Windows | `TesseractOCR.Drawing` | `TesseractOCR.Drawing` | `bitmap.ToPix()`, `pix.ToBitmap()` |
| Work with Magick.NET Q8 images | `TesseractOCR.ImageMagick` | `TesseractOCR.ImageMagick` | `magickImage.ToPix()`, `pix.ToMagickImage()` |
| Work with SkiaSharp SKBitmap | `TesseractOCR.SkiaSharp` | `TesseractOCR.SkiaSharp` | `bitmap.ToPix(dpi: 300)`, `pix.ToSKBitmap()` |
| Automatically clean up a document for OCR | `TesseractOCR.AdaptivePreprocessor` | `TesseractOCR.AdaptivePreprocessor` | `Process`, `ProcessToPix`; includes the ImageMagick bridge transitively |
| Recognize PDF input | `TesseractOCR.Pdf.SkiaSharp` or `TesseractOCR.Pdf.ImageMagick` | The chosen PDF package's namespace | `ProcessPdf`, `ProcessPdfAsync` |

Install only the optional packages needed. Each bridge brings the core and its
image library as NuGet dependencies. Trained language data is needed for OCR,
not for image conversion. See [getting started](index.md#get-started) and the
[optional extensions guide](extensions.md) for OCR/PDF and barcode workflows.

## ImageMagick

```powershell
dotnet add package TesseractOCR.ImageMagick
```

```csharp
using ImageMagick;
using TesseractOCR.ImageMagick;

using var original = new MagickImage("invoice.png");
using var pix = original.ToPix();
using var converted = pix.ToMagickImage();
converted.Write("converted.png");
```

This bridge uses Magick.NET **Q8** (`IMagickImage<byte>`), not Q16/HDRI. Gray
images become 8-bit Pix; other images become 32-bit RGB. Non-sRGB/Gray sources
are converted on a temporary clone. Known density is converted to whole DPI.
The reverse conversion creates an opaque sRGB Q8 RGB image and transfers DPI
when both Pix axes are positive; otherwise density is undefined.

### AdaptivePreprocessor migration

`MagickImageExtensions` moved from `TesseractOCR.AdaptivePreprocessor` to
**`TesseractOCR.ImageMagick`**. Update the import and any static/fully qualified
references to that class. AdaptivePreprocessor now depends on the bridge, so
no extra installation is needed for its users. `ProcessToPix` continues to use
the same conversion behavior, including optional binary output. See the
[preprocessing guide](adaptive-preprocessor.md) for cleanup and OCR examples.

## SkiaSharp

```powershell
dotnet add package TesseractOCR.SkiaSharp
```

```csharp
using System.IO;
using SkiaSharp;
using TesseractOCR.SkiaSharp;

using var original = SKBitmap.Decode("invoice.png")
	?? throw new InvalidDataException("The image could not be decoded.");
using var pix = original.ToPix(dpi: 300);
using var converted = pix.ToSKBitmap();
```

Gray8 bitmaps become 8-bit Pix; other readable formats are normalized by Skia
to sRGB RGBA8888 and become 32-bit RGB. Premultiplied and straight alpha are
handled before compositing. Unsupported Skia pixel conversions throw.
SKBitmap has no DPI metadata: pass a positive `dpi` to set both Pix axes, or
omit it (zero) to leave them unknown. Negative DPI is rejected. Pix DPI cannot
be retained by the returned opaque sRGB RGBA8888 SKBitmap.

This is not a PDF renderer: use the PDF package for PDF input. Deploy matching
SkiaSharp native assets for your OS/architecture; Linux typically requires an
explicit compatible `SkiaSharp.NativeAssets.*` package.

## Shared conversion rules

- Both new bridge packages target **.NET Standard 2.0 and 2.1**. They have no
  Windows guard or System.Drawing dependency. Actual platform support depends
  on the intersection of OCR and image backend native runtimes. Applications
  must satisfy the runtime requirements of the resolved dependencies.
- Drawing remains **Windows-only** and also has a .NET Framework 4.8 target.
- All three bridges composite incoming transparency **over white** for OCR.
  Reverse conversions return **opaque** images. The low byte of 32-bit Pix
  pixels is ignored, even when it contains alpha. These are not alpha-preserving
  round trips.
- Reverse conversion supports Pix depths **1, 2, 4, 8, 16, 32**, with colormaps
  where applicable. Unmapped binary zero is white and one is black. Other
  grayscale is scaled to 8 bits; 16-bit grayscale uses the high byte.
- Every result is an independent disposable copy. The caller owns the result;
  the source is unchanged and remains caller-owned. Never dispose or mutate a
  source while converting. Dispose results with `using`.
- Conversions respect packed Pix byte order and row padding. There are no
  temporary files or image encoding/decoding steps in the conversion itself.
- EXIF, ICC profiles, original palette representation, image names and multiple
  frames are not retained. Only the DPI behavior explicitly described above
  is supported. Image colors may change during color-space conversion and
  transparency flattening.
- Null, disposed, unsupported input and native backend errors propagate as
  exceptions rather than empty-image fallbacks.

API reference entries are generated for the core, ImageMagick and SkiaSharp
bridge projects. See also the package guides for
[ImageMagick](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.ImageMagick),
[SkiaSharp](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.SkiaSharp)
and [Drawing](https://github.com/Sicos1977/TesseractOCR/tree/master/TesseractOCR.Drawing).
