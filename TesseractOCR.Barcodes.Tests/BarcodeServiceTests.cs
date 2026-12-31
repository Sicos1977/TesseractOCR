//
// BarcodeServiceTests.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2021-2027 Kees van Spelde
//
// Licensed under the Apache License, Version 2.0 (the "License");
//
// - You may not use this file except in compliance with the License.
// - You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using BarcodeFormat = ZXingCpp.BarcodeFormat;
using TesseractOCR.HOCR;

namespace TesseractOCR.Barcodes.Tests;

/// <summary>Exercises the dependency-injected barcode service.</summary>
[TestClass]
public sealed class BarcodeServiceTests
{
    #region IndependentAssembly
    /// <summary>Ensures barcode detection does not directly reference Tesseract or its SkiaSharp bridge.</summary>
    [TestMethod]
    public void IndependentAssembly()
    {
        Assert.IsFalse(typeof(BarcodeResult).Assembly.GetReferencedAssemblies().Any(assembly =>
            assembly.Name == "TesseractOCR" || assembly.Name == "TesseractOCR.SkiaSharp"));
    }
    #endregion

    #region Registration
    /// <summary>Checks idempotent singleton registration and container ownership.</summary>
    [TestMethod]
    public void RegistrationIsIdempotentAndSingletonIsDisposedByProvider()
    {
        var services = new ServiceCollection();
        Assert.AreSame(services, services.AddBarcodeReader());
        services.AddBarcodeReader();
        Assert.AreEqual(1, services.Count(descriptor => descriptor.ServiceType == typeof(IBarcodeReader)));
        var provider = services.BuildServiceProvider();
        var reader = provider.GetRequiredService<IBarcodeReader>();
        using (var scope = provider.CreateScope())
            Assert.AreSame(reader, scope.ServiceProvider.GetRequiredService<IBarcodeReader>());
        provider.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.ReadBarcodes(null!));
    }

    /// <summary>Verifies existing registrations and externally owned instances are preserved.</summary>
    [TestMethod]
    public void RegistrationPreservesExistingInstanceAndOwnership()
    {
        using var existing = new BarcodeService();
        var services = new ServiceCollection();
        services.AddSingleton<IBarcodeReader>(existing);
        services.AddBarcodeReader();
        using (var provider = services.BuildServiceProvider())
            Assert.AreSame(existing, provider.GetRequiredService<IBarcodeReader>());
        Assert.ThrowsExactly<ArgumentNullException>(() => existing.ReadBarcodes(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => ServiceCollectionExtensions.AddBarcodeReader(null!));
    }
    #endregion

    #region ReadBarcodes
    /// <summary>Ensures settings are isolated and errors do not poison the reusable reader.</summary>
    [TestMethod]
    public void ReadBarcodesRespectsOptionsAndFormatsAfterErrors()
    {
        using var reader = new BarcodeService();
        using var image = CreateBarcode("service-qr");
        Assert.AreEqual("service-qr", reader.ReadBarcodes(image).Single().Text);
        Assert.AreEqual(0, reader.ReadBarcodes(image, new[] { BarcodeFormat.Code128 }).Count);
        var options = new BarcodeReadOptions { PureBarcode = true, AutoRotate = false };
        var pure = reader.ReadBarcodes(image, options, new[] { BarcodeFormat.QRCode }).Single();
        Assert.AreEqual("service-qr", pure.Text);
        Assert.AreEqual(HocrRect.Empty, pure.BoundingBox);
        options.PureBarcode = false;
        Assert.IsTrue(reader.ReadBarcodes(image, options, new[] { BarcodeFormat.QRCode }).Single().BoundingBox.Width > 0);
        Assert.ThrowsExactly<ArgumentNullException>(() => reader.ReadBarcodes(image, (BarcodeReadOptions)null!, null));
        Assert.ThrowsExactly<InvalidOperationException>(() => reader.ReadBarcodes(image, FailingFormats()));
        Assert.AreEqual("service-qr", reader.ReadBarcodes(image).Single().Text);
        reader.Dispose();
        reader.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => reader.ReadBarcodes(image, options, null));
    }

    /// <summary>Rejects recursive reads and disposal from a format callback without damaging the service.</summary>
    [TestMethod]
    public void CallbacksCannotReenterOrDisposeService()
    {
        using var reader = new BarcodeService();
        using var image = CreateBarcode("callback");
        var formats = CallbackFormats(() =>
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => reader.ReadBarcodes(image));
            Assert.ThrowsExactly<InvalidOperationException>(() => reader.Dispose());
        });
        Assert.AreEqual("callback", reader.ReadBarcodes(image, formats).Single().Text);
        Assert.AreEqual("callback", reader.ReadBarcodes(image).Single().Text);
    }

    /// <summary>Uses the shared service concurrently with independently owned images and settings.</summary>
    [TestMethod]
    public void ParallelCallsDecodeWithoutLeakingSettings()
    {
        using var provider = new ServiceCollection().AddBarcodeReader().BuildServiceProvider();
        var reader = provider.GetRequiredService<IBarcodeReader>();
        Parallel.For(0, 20, index =>
        {
            using var image = CreateBarcode("parallel-" + index);
            var results = index % 2 == 0
                ? reader.ReadBarcodes(image)
                : reader.ReadBarcodes(image, new BarcodeReadOptions { PureBarcode = true }, new[] { BarcodeFormat.QRCode });
            Assert.AreEqual("parallel-" + index, results.Single().Text);
            if (index % 2 != 0)
                Assert.AreEqual(HocrRect.Empty, results.Single().BoundingBox);
        });
    }
    #endregion

    #region CallbackFormats
    /// <summary>Runs a callback when the format sequence is enumerated.</summary>
    private static IEnumerable<BarcodeFormat> CallbackFormats(Action callback)
    {
        callback();
        yield return BarcodeFormat.QRCode;
    }
    #endregion

    #region FailingFormats
    /// <summary>Creates a format sequence that fails during enumeration.</summary>
    private static IEnumerable<BarcodeFormat> FailingFormats()
    {
        yield return BarcodeFormat.QRCode;
        throw new InvalidOperationException("Format enumeration failed.");
    }
    #endregion

    #region CreateBarcode
    /// <summary>Creates a real QR code image for decoding.</summary>
    private static SKBitmap CreateBarcode(string value)
    {
        using var creatorOptions = new ZXingCpp.CreatorOptions(BarcodeFormat.QRCode, "");
        using var barcode = new ZXingCpp.Barcode(value, creatorOptions);
        using var writerOptions = new ZXingCpp.WriterOptions { Scale = 4, AddQuietZones = true };
        using var encoded = barcode.ToImage(writerOptions);
        var luminances = encoded.ToArray();
        var image = new SKBitmap(new SKImageInfo(encoded.Width, encoded.Height, SKColorType.Gray8, SKAlphaType.Opaque));
        for (var y = 0; y < encoded.Height; y++)
            System.Runtime.InteropServices.Marshal.Copy(luminances, y * encoded.Width, IntPtr.Add(image.GetPixels(), y * image.RowBytes), encoded.Width);
        return image;
    }
    #endregion
}
