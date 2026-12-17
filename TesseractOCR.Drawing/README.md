# TesseractOCR.Drawing

Optional, **Windows-only** `System.Drawing.Bitmap` support for `TesseractOCR.Pix.Image`.
The core `TesseractOCR` package remains independent of System.Drawing.

## Install

```powershell
dotnet add package TesseractOCR.Drawing
```

Targets .NET Framework 4.8, .NET Standard 2.0 and .NET Standard 2.1
(`net48;netstandard2.0;netstandard2.1`). The .NET Standard targets reference
System.Drawing.Common; .NET Framework uses its built-in System.Drawing.
.NET Standard describes API compatibility, not cross-platform support: all
conversions remain Windows-only and reject other operating systems at runtime.
The consuming application must also satisfy the runtime requirements of the
resolved dependencies. The usual TesseractOCR Windows native library and
Visual C++ runtime requirements still apply.

## Convert in both directions

```csharp
using System.Drawing;
using TesseractOCR.Drawing;
using PixImage = TesseractOCR.Pix.Image;

using var bitmap = new Bitmap(@"C:\scans\invoice.bmp");
using var image = bitmap.ToPix();
// image can be passed directly to engine.Process(image).

using var convertedBitmap = image.ToBitmap();
convertedBitmap.Save(@"C:\scans\converted.bmp", System.Drawing.Imaging.ImageFormat.Bmp);

// Any Pix image can also be converted, not just images created from bitmaps.
using var existingImage = PixImage.LoadFromFile(@"C:\scans\invoice.png");
using var preview = existingImage.ToBitmap();
```

Import `TesseractOCR.Drawing` to make both extension methods available. Each
conversion returns an **independent, disposable copy**. The caller owns the
result. Neither conversion modifies or disposes its source; the result remains
valid after the source is disposed. Do not modify or dispose an image while a
conversion is in progress.

Pixels are copied directly between locked Bitmap rows and the Leptonica Pix
buffer, respecting padding, signed bitmap stride, and Leptonica's byte order.
There are no intermediate files, streams, or PNG/BMP encoding steps.

## Pixel formats and metadata

- `Bitmap.ToPix()` accepts `Format1bppIndexed`, `Format4bppIndexed`,
  `Format8bppIndexed`, `Format24bppRgb`, `Format32bppRgb`, `Format32bppArgb`, and
  `Format32bppPArgb`. Other formats throw `NotSupportedException`.
- The returned Pix is always **32-bit RGB**. Indexed pixels are expanded using
  the bitmap's palette. Straight, premultiplied and palette transparency is
  **composited over white** for OCR. Alpha and the original indexed format are
  intentionally not retained.
- `Pix.Image.ToBitmap()` accepts all Pix depths: 1, 2, 4, 8, 16 and 32 bits,
  with or without a colormap. The returned bitmap is always `Format32bppRgb`
  and opaque. For 32-bit Pix images the low byte is ignored, including any
  alpha data stored there. This API does not provide an alpha-preserving round trip.
- Unmapped binary Pix pixels follow Leptonica's convention: 0 is white, 1 is
  black. Unmapped 2-, 4- and 8-bit values are scaled to 8-bit grayscale;
  16-bit grayscale uses the high byte.
- Bitmap DPI is rounded to whole numbers when copied to Pix. Positive Pix X/Y
  DPI is copied back to Bitmap; if either is unknown/nonpositive, the bitmap
  retains its System.Drawing default resolution. Other metadata (EXIF, ICC
  profiles, image names, multiple frames) is not copied. Conversion operates on
  the currently selected bitmap frame.

Null inputs throw `ArgumentNullException`; disposed Pix inputs throw
`ObjectDisposedException`. System.Drawing reports invalid or disposed bitmaps
through its own exceptions. Native allocation and conversion errors propagate
to the caller.
