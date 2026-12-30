# TesseractOCR.ImageMagick.SkiaSharp

Optional direct conversion from **Magick.NET Q8** (`IMagickImage<byte>`) to a SkiaSharp `SKBitmap`, suitable for PaddleOCR. The bridge has no dependency on either OCR engine and does not encode images or create an intermediate Pix.

```powershell
dotnet add package TesseractOCR.ImageMagick.SkiaSharp
dotnet add package TesseractOCR.PaddleOCR
```

```csharp
using ImageMagick;
using TesseractOCR.ImageMagick.SkiaSharp;
using TesseractOCR.PaddleOCR;

using var image = new MagickImage("scan.png");
using var bitmap = image.ToSKBitmap();
using var ocr = new RapidOcr();
ocr.InitModels();
var result = ocr.Detect(bitmap, RapidOcrOptions.Default with { ReturnWordBox = true });
```

`ToSKBitmap()` returns an independent, caller-owned, opaque sRGB RGBA bitmap. Transparent pixels are composited over white; other color spaces are converted to sRGB on a temporary clone. The source is not modified or disposed. Do not mutate or dispose it during conversion. DPI, profiles and other metadata are not copied. Pixels are exported in bounded row chunks without image encoding. Backend errors and invalid inputs propagate to the caller.

Targets .NET Standard 2.0 and 2.1. The bridge depends on Magick.NET-Q8-AnyCPU and SkiaSharp; applications must provide compatible native assets for their platform. The PaddleOCR package supplies additional runtime assets and models separately.
