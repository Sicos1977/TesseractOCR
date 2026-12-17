# TesseractOCR.SkiaSharp

Optional, bidirectional conversion between **SkiaSharp `SKBitmap`** and
`TesseractOCR.Pix.Image`, without intermediate files or image encoding.
No PDFium, PDFtoImage, preprocessing or System.Drawing dependency is added.

## Install and use

```powershell
dotnet add package TesseractOCR.SkiaSharp
```

```csharp
using SkiaSharp;
using TesseractOCR.SkiaSharp;

using var original = SKBitmap.Decode("invoice.png");
using var pix = original.ToPix(dpi: 300);
// Pass pix directly to engine.Process(pix).
using var converted = pix.ToSKBitmap();
```

Check for a null result from `SKBitmap.Decode` in application code.
Targets **.NET Standard 2.0 and 2.1**. Depends on TesseractOCR and SkiaSharp.
Skia native assets must be deployed for your OS and architecture; depending on
your platform, install the matching `SkiaSharp.NativeAssets.*` package, using
its SkiaSharp-compatible version. Linux in particular typically needs an
explicit native-assets package. See the repository README for OCR runtime
prerequisites. Applications must satisfy all resolved dependency requirements.
For PDF input, use `TesseractOCR.Pdf.SkiaSharp` instead of expecting SKBitmap to
render PDFs.

## Conversion contract

- `ToPix(dpi: 0)` accepts nonempty bitmaps whose pixels Skia can convert to
  sRGB RGBA8888. Gray8 produces an 8-bit grayscale Pix; other formats produce
  32-bit RGB. Premultiplied and straight alpha are normalized and composited
  over white for OCR. Unsupported conversions throw `NotSupportedException`.
- SKBitmap has no DPI metadata. The optional `dpi` argument sets both Pix axes;
  zero means unknown and negative values throw `ArgumentOutOfRangeException`.
- `ToSKBitmap()` accepts every Pix depth (1, 2, 4, 8, 16, 32), including
  colormaps, and returns an **opaque sRGB RGBA8888 bitmap**. Binary Pix zero is
  white, one is black. Other grayscale is scaled to 8 bits; 16-bit grayscale
  uses the high byte. The unused low byte of 32-bit Pix pixels, including any
  stored alpha, is ignored. SKBitmap cannot retain Pix DPI.
- Each result is an independent disposable copy, owned by the caller. The
  source is not changed or disposed. Do not mutate or dispose sources during
  conversion. Results remain usable after the source is disposed.
- Alpha, palette representation, EXIF, ICC profiles, image names and multiple
  frames are not retained. These APIs are not alpha-preserving round trips.
- Direct pixel copies respect bitmap row stride and Leptonica packed pixel
  order. No PNG/BMP encoding or decoding takes place during conversion.
- Null, disposed or empty inputs and native failures are reported explicitly;
  there are no empty-image fallbacks.
