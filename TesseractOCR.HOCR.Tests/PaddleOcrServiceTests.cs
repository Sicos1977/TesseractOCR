//
// PaddleOcrServiceTests.cs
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
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.PaddleOCR;

namespace TesseractOCR.HOCR.Tests;

/// <summary>Exercises the shared PaddleOCR registration and its lifetime.</summary>
[TestClass]
public sealed class PaddleOcrServiceTests
{
    #region SingletonIsInitializedAndReusable
    /// <summary>One initialized instance is shared across scopes and concurrent operations.</summary>
    [TestMethod]
    public async Task SingletonIsInitializedAndReusable()
    {
        var initialized = 0;
        var services = new ServiceCollection();
        services.AddPaddleOcr(ocr => { Interlocked.Increment(ref initialized); ocr.InitModels(); });
        services.AddPaddleOcr(_ => throw new InvalidOperationException("Duplicate registration was used."));
        Assert.AreEqual(1, services.Count(item => item.ServiceType == typeof(PaddleOcrService)));
        Assert.AreEqual(0, initialized);
        var path = Path.Combine(AppContext.BaseDirectory, "latin-handwriting.png");
        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<PaddleOcrService>();
        using var scope = provider.CreateScope();
        Assert.AreSame(service, scope.ServiceProvider.GetRequiredService<PaddleOcrService>());
        Assert.AreEqual(1, initialized);
        var options = RapidOcrOptions.Default with { ReturnWordBox = true };
        var results = await Task.WhenAll(service.DetectAsync(path, options), service.DetectAsync(path, options));
        Assert.IsTrue(results.All(result => result.StrRes.Contains("Factuur", StringComparison.Ordinal)));
        Assert.IsTrue(results.All(result => result.TextBlocks.Any(block => block.WordResults is { Count: > 0 })));
        Assert.IsTrue((await service.DetectBoxesAsync(path, options)).Count > 0);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => service.DetectAsync(path, options, cancelled.Token));
        Assert.AreEqual(1, initialized);
    }
    #endregion

    #region BundledV6ModelsCanBeSelected
    /// <summary>Bundled v6 presets initialize through DI and recognize an image with word boxes.</summary>
    [TestMethod]
    [DataRow("tiny")]
    [DataRow("small")]
    [DataRow("medium")]
    public void BundledV6ModelsCanBeSelected(string size)
    {
        var models = size switch
        {
            "tiny" => RapidOcrModelSet.PpocRv6Tiny,
            "small" => RapidOcrModelSet.PpocRv6Small,
            "medium" => RapidOcrModelSet.PpocRv6Medium,
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };
        var services = new ServiceCollection();
        services.AddPaddleOcr(ocr => ocr.InitModels(models));
        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<PaddleOcrService>();
        var path = Path.Combine(AppContext.BaseDirectory, "latin-handwriting.png");
        var result = service.Detect(path, RapidOcrOptions.PpocRv6 with { ReturnWordBox = true });
        Assert.IsTrue(result.StrRes.Contains("Factuur", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(result.TextBlocks.Any(block => block.WordResults is { Count: > 0 }));
    }
    #endregion

    #region ProviderDisposesService
    /// <summary>The container owns the singleton and calls fail after disposal.</summary>
    [TestMethod]
    public void ProviderDisposesService()
    {
        var services = new ServiceCollection();
        services.AddPaddleOcr();
        var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<PaddleOcrService>();
        var path = Path.Combine(AppContext.BaseDirectory, "latin-handwriting.png");
        var result = service.Detect(path, RapidOcrOptions.Default);
        Assert.IsTrue(result.StrRes.Contains("Factuur", StringComparison.Ordinal));
        provider.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => service.Detect("unused.png", RapidOcrOptions.Default));
        service.Dispose();
    }
    #endregion

    #region InvalidRegistrationAndInitialization
    /// <summary>Null registrations and failed model initialization surface errors.</summary>
    [TestMethod]
    public void InvalidRegistrationAndInitialization()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => ServiceCollectionExtensions.AddPaddleOcr(null!));
        var services = new ServiceCollection();
        services.AddPaddleOcr(_ => throw new InvalidOperationException("model initialization failed"));
        using var provider = services.BuildServiceProvider();
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetRequiredService<PaddleOcrService>());
        Assert.AreEqual("model initialization failed", exception.Message);
    }
    #endregion
}
