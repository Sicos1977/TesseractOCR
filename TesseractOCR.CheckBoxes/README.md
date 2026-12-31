# TesseractOCR.CheckBoxes

Optional checkbox detection and hOCR integration for `TesseractOCR`. The package embeds the [wendys-llc checkbox detector](https://huggingface.co/wendys-llc/checkbox-detector) ONNX model and installs ONNX Runtime as a NuGet dependency; no model download is needed at runtime.

For this Tesseract OCR example, install `TesseractOCR.CheckBoxes.Tesseract`:

```csharp
using System.IO;
using SkiaSharp;
using TesseractOCR;
using TesseractOCR.CheckBoxes;
using TesseractOCR.Enums;
using TesseractOCR.HOCR; // GetHocrDocument()

using var detector = new CheckBoxDetector(); // Reuse across pages; dispose when finished.
using var image = SKBitmap.Decode("form.png");
using var engine = new Engine(".", Language.English);
var result = engine.ProcessWithCheckBoxes(image, detector);
foreach (var box in result.CheckBoxes)
	System.Console.WriteLine($"{box.IsChecked}: {box.Confidence:P0} at {box.BoundingBox}");
File.WriteAllText("form.hocr", result.Hocr);
var document = result.GetHocrDocument(); // Parse without repeating OCR.
```

## Image types

Images are passed as a SkiaSharp `SKBitmap`; `Pix` is not part of the public API. For Magick.NET Q8 images, add the optional `TesseractOCR.ImageMagick.SkiaSharp` package and convert with `ToSKBitmap()`:

```csharp
using ImageMagick;
using TesseractOCR.CheckBoxes;
using TesseractOCR.ImageMagick.SkiaSharp;

using var detector = new CheckBoxDetector();
using var image = new MagickImage("form.png");
using var bitmap = image.ToSKBitmap();
var boxes = bitmap.ReadCheckBoxes(detector);
```

SkiaSharp bitmaps carry no resolution. Set `CheckBoxOptions.Dpi` to pass it to the OCR engine; zero (the default) means unknown. `MaskCheckBoxes` returns a caller-owned `Gray8` `SKBitmap`. On Linux, add a matching `SkiaSharp.NativeAssets.*` package.

**Upgrading from 1.x:** replace `TesseractOCR.Pix.Image` with `SKBitmap`, or convert an existing `Pix` using `ToSKBitmap()` from `TesseractOCR.SkiaSharp`. Bounds now use `HocrRect`; install the integration package for engine workflows. Direct static calls to `CheckBoxExtensions.ProcessWithCheckBoxes` move to `CheckBoxWorkflowExtensions`; extension-call syntax is unchanged.

The detection package depends on `TesseractOCR.HOCR` and SkiaSharp, not TesseractOCR. Install `TesseractOCR.CheckBoxes.Tesseract` for this engine workflow and the other Tesseract-specific methods. Results use `HocrRect` for pixel bounds. Alternatively, `engine.GetHocrDocumentWithCheckBoxes(image, out var boxes, detector)` runs the workflow and returns an `HocrDocument`. Checkbox attributes and coordinates remain available in the parsed words. The string APIs remain unchanged; parsing invalid hOCR throws `FormatException`.

## Dependency injection

```csharp
using Microsoft.Extensions.DependencyInjection;
using TesseractOCR.CheckBoxes;

var services = new ServiceCollection();
services.AddCheckBoxes();
using var provider = services.BuildServiceProvider();
var detector = provider.GetRequiredService<CheckBoxDetector>(); // Resolve at startup to load the model.
// Pass detector to image.ReadCheckBoxes(detector) or engine.ProcessWithCheckBoxes(image, detector).
```

The container owns the singleton detector and disposes its ONNX session at shutdown. The model loads on first resolution, not during registration; resolving it at startup loads the session without running inference. Repeated registrations retain the first registration. An `ILogger<CheckBoxDetector>` is used if registered; logging is optional. Pass the resolved detector to each checkbox operation: omitting it creates a temporary detector and reloads the model. Do not dispose the detector or provider while operations are running; callers retain ownership of images and engines. Do not share an engine concurrently.

The default hOCR representation is `true` or `false`. Set `new CheckBoxOptions { ValueFormat = CheckBoxValueFormat.Numeric }` to write `1` or `0`. `IsChecked` always remains a Boolean. `image.ReadCheckBoxes(detector, options)` detects without running OCR; `image.MaskCheckBoxes(results)` returns an independent grayscale copy. `HocrCheckBoxInjector.Inject` can enrich existing hOCR, and `GetHOcrWithCheckBoxes` returns the hOCR and detections via an `out` parameter. The engine and original image remain caller-owned. As with other Engine operations, do not use an engine concurrently.

Pass a `Microsoft.Extensions.Logging.ILogger` to `new CheckBoxDetector(logger)` to log model loading and every detection using that detector. Alternatively, pass a per-call logger using `detector.Detect(image, options, logger)`, `image.ReadCheckBoxes(detector, options, logger)`, `engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, logger)`, or `engine.GetHOcrWithCheckBoxes(image, out checkBoxes, detector, options, pageSegMode, logger)`. Pass `null` for unused options or to create a temporary detector. A non-null per-call logger overrides the detector logger; a null logger falls back to it. Debug logs include image dimensions, thresholds and per-tile candidate counts; information logs summarize detections and timing, and errors are logged and rethrown. No image content or individual checkbox values are logged.

The model expects document imagery at approximately 72 DPI. Larger images are processed in overlapping 1024-pixel tiles; coordinates refer to the original image. `ConfidenceThreshold` (default 0.3) and `NmsThreshold` (default 0.45) control filtering and duplicate suppression. Detection is probabilistic: validate results for the intended forms and scan quality. For a searchable color PDF, use the original unmasked image with the enriched hOCR and `TesseractOCR.Pdf.SkiaSharp`.

The library targets .NET Standard 2.0 and 2.1, including .NET Framework 4.8 via .NET Standard 2.0. Its Microsoft.ML.OnnxRuntime 1.32.0 dependency supplies native CPU runtimes for Windows x64/ARM64, Linux x64/ARM64, and macOS ARM64 (among others); Windows x86 and macOS x64 are not included. Availability of the core Tesseract native libraries on a platform does not imply ONNX Runtime availability there.

### .NET Framework binding redirects

Enable automatic binding redirects in the executable project. Depending on the resolved dependencies, .NET Framework may also require an explicit `System.Memory` redirect. For example, with the `System.Memory` 4.6.3 NuGet package (assembly version `4.0.5.0`), add the following to the application's `App.config`:

```xml
<configuration>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <dependentAssembly>
        <assemblyIdentity name="System.Memory" publicKeyToken="cc7b13ffcd2ddd51" culture="neutral" />
        <bindingRedirect oldVersion="0.0.0.0-10.0.0.0" newVersion="4.0.5.0" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>
```

Adjust `newVersion` to match the actual deployed assembly if a different `System.Memory` package is resolved. Other application dependencies may require additional redirects.

## License

The C# source is Apache-2.0. The embedded model identifies itself as **AGPL-3.0** in its metadata; this package is distributed as `Apache-2.0 AND AGPL-3.0-only`. The supplied upstream model card identifies the model as Apache-2.0, conflicting with its embedded metadata. We conservatively treat the model as AGPL-3.0 and include the AGPL license text and original model card in the NuGet package. Review AGPL obligations before distribution or network deployment. Model SHA-256: `009bc514cfed35bb20699530269ca1ed16dadf1a972b1cbb22a4d3958fee4c44`.
