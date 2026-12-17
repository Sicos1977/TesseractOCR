# TesseractOCR.ImageMagick

Optional, bidirectional conversion between **Magick.NET Q8** (`IMagickImage<byte>`)
and `TesseractOCR.Pix.Image`, without intermediate files or image encoding.
No preprocessing, PDF, Ghostscript or System.Drawing dependency is added.

## Install and use

```powershell
dotnet add package TesseractOCR.ImageMagick
```

```csharp
using ImageMagick;
using TesseractOCR.ImageMagick;

using var original = new MagickImage("invoice.png");
using var pix = original.ToPix();
// Pass pix directly to engine.Process(pix).
using var converted = pix.ToMagickImage();
converted.Write("converted.png");
```

Targets **.NET Standard 2.0 and 2.1**. Depends on TesseractOCR and
Magick.NET-Q8-AnyCPU (not Q16/HDRI). Platform support depends on both libraries'
native runtimes; see the repository README for OCR runtime prerequisites.
Applications must satisfy the runtime requirements of the resolved dependencies.

## Conversion contract

- `ToPix()` preserves grayscale as 8-bit, and produces 32-bit RGB otherwise.
  Other color spaces are converted to sRGB on a temporary clone. Straight alpha
  is composited over white for OCR. Known density is converted to whole DPI.
- `ToMagickImage()` accepts every Pix depth (1, 2, 4, 8, 16, 32), including
  colormaps, and returns an **opaque sRGB Q8 RGB image**. Binary Pix zero is
  white, one is black. Other grayscale is scaled to 8 bits; 16-bit grayscale
  uses the high byte. The unused low byte of 32-bit Pix pixels, including any
  stored alpha, is ignored. Positive X/Y DPI is copied when both axes are known;
  otherwise density is undefined.
- Each result is an independent disposable copy, owned by the caller. The
  source is not changed or disposed. Do not mutate or dispose sources during
  conversion. Returned images remain usable after the source is disposed.
- Alpha, palette representation, EXIF, ICC profiles, image names and multiple
  frames are not retained. These APIs are not alpha-preserving round trips.
- Pixels are copied in row chunks with Leptonica's word-aligned stride and
  packed pixel order respected. No PNG/BMP encoding or decoding takes place.
- Null inputs and disposed Pix inputs throw; image backend and native failures
  propagate to the caller. There are no empty-image fallbacks.

## Migrating from AdaptivePreprocessor

`MagickImageExtensions` has moved out of `TesseractOCR.AdaptivePreprocessor`.
Import **`TesseractOCR.ImageMagick`** for `ToPix()` and `ToMagickImage()`;
update fully qualified/static references to the new namespace as well.
AdaptivePreprocessor depends on this package transitively, so its users do not
need to install it separately. `ProcessToPix()` behavior is unchanged.

Publish TesseractOCR and this package before publishing the updated
AdaptivePreprocessor package. Project references in this repository become
NuGet dependencies when packed.
