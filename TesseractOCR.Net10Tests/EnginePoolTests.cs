using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ObjectPool;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Exceptions;

namespace Tesseract.Tests;

[TestClass]
public class EnginePoolTests
{
    private static string DataPath => Path.Combine(AppContext.BaseDirectory, "tessdata");
    private static TesseractOCR.Pix.Image LoadTestPix() => TesseractOCR.Pix.Image.Create(100, 100, 1);

    [TestMethod]
    public async Task ParallelScansReturnExpectedTextAndPoolCanBeReused()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 2);
        var tasks = Enumerable.Range(0, 6).Select(_ => Task.Run(async () =>
        {
            using var image = CreateTextImage();
            return await pool.ProcessAsync(image, PageSegMode.SingleLine);
        })).ToArray();

        var texts = await Task.WhenAll(tasks);
        foreach (var text in texts)
            Assert.AreEqual("TEST TEST", text.Trim());

        using var nextImage = CreateTextImage();
        Assert.AreEqual("TEST TEST", (await pool.ProcessAsync(nextImage, PageSegMode.SingleLine)).Trim());
    }

    [TestMethod]
    public async Task RecognizesGeneratedText()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = CreateTextImage();
        var text = await pool.ProcessAsync(image, PageSegMode.SingleLine);
        Assert.AreEqual("TEST TEST", text.Trim());
    }

    [TestMethod]
    public async Task RecognizesWebPImageLoadedFromFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"tesseract-pool-{Guid.NewGuid():N}.webp");
        try
        {
            using (var original = CreateTextImage())
                original.Save(path, ImageFormat.WebP);
            using var image = TesseractOCR.Pix.Image.LoadFromFile(path);
            using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
            Assert.AreEqual("TEST TEST", (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task RecognizesBitmapLoadedFromFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"tesseract-pool-{Guid.NewGuid():N}.bmp");
        try
        {
            using (var original = CreateTextImage())
                original.Save(path);
            using var image = TesseractOCR.Pix.Image.LoadFromFile(path);
            using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
            Assert.AreEqual("TEST TEST", (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static unsafe TesseractOCR.Pix.Image CreateTextImage()
    {
        var glyphs = new[]
        {
            new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
            new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
            new[] { "11111", "10000", "10000", "11111", "00001", "00001", "11111" },
            new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" }
        };
        const int scale = 6;
        var image = TesseractOCR.Pix.Image.Create(400, 90, 1);
        var data = image.GetData();
        for (var letter = 0; letter < 8; letter++)
        for (var y = 0; y < 7; y++)
        for (var x = 0; x < 5; x++)
        {
            if (glyphs[letter % 4][y][x] != '1') continue;
            for (var dy = 0; dy < scale; dy++)
            for (var dx = 0; dx < scale; dx++)
            {
                var px = 10 + letter * 36 + (letter >= 4 ? 18 : 0) + x * scale + dx;
                var py = 15 + y * scale + dy;
                TesseractOCR.Pix.Data.SetDataBit((uint*)data.PixData + py * data.WordsPerLine, px, 1);
            }
        }
        return image;
    }

    [TestMethod]
    public async Task ReusesEngineAndDisposesItOnShutdown()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = LoadTestPix();
        await pool.ProcessAsync(image, PageSegMode.SingleLine);
        var objects = (ObjectPool<Engine>)typeof(EnginePool).GetField("_pool", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pool)!;
        var engine = objects.Get();
        objects.Return(engine);

        await pool.ProcessAsync(image, PageSegMode.SingleLine);
        var reused = objects.Get();
        Assert.AreSame(engine, reused);
        objects.Return(reused);
        pool.Dispose();
        Assert.IsTrue(engine.IsDisposed);
    }

    [TestMethod]
    public async Task LogsCreationAcquisitionReturnReuseAndDisposalAtDebugLevel()
    {
        var logger = new RecordingLogger();
        var pool = new EnginePool(DataPath, Language.English, logger, maximumEngines: 1);
        using var image = LoadTestPix();
        try
        {
            await pool.ProcessAsync(image, PageSegMode.SingleLine);
            await pool.ProcessAsync(image, PageSegMode.SingleLine);
        }
        finally
        {
            pool.Dispose();
        }

        var entries = logger.Entries.ToArray();
        Assert.AreEqual(8, entries.Length);
        Assert.IsTrue(entries.All(entry => entry.Level == LogLevel.Debug));
        StringAssert.Contains(entries[0].Message, "Engine pool created");
        StringAssert.Contains(entries[1].Message, "created");
        StringAssert.Contains(entries[2].Message, "acquired from pool");
        StringAssert.Contains(entries[3].Message, "returned to pool");
        StringAssert.Contains(entries[4].Message, "acquired from pool");
        StringAssert.Contains(entries[5].Message, "returned to pool");
        StringAssert.Contains(entries[6].Message, "disposed");
        StringAssert.Contains(entries[7].Message, "Engine pool closed");
        var id = entries[1].EngineId;
        Assert.IsNotNull(id);
        foreach (var entry in entries.Skip(2).Take(5))
            Assert.AreEqual(id, entry.EngineId);
    }

    [TestMethod]
    public async Task CancelAfterAcquisitionLogsDisposalInsteadOfReturn()
    {
        using var cancellation = new CancellationTokenSource();
        var logger = new RecordingLogger { OnAcquired = cancellation.Cancel };
        using var pool = new EnginePool(DataPath, Language.English, logger, maximumEngines: 1);
        using var image = LoadTestPix();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await pool.ProcessAsync(image, cancellationToken: cancellation.Token));
        var entries = logger.Entries.ToArray();
        Assert.AreEqual(1, entries.Count(entry => entry.Message.EndsWith(" disposed")));
        Assert.AreEqual(0, entries.Count(entry => entry.Message.Contains("returned to pool")));
        Assert.AreEqual(entries[1].EngineId, entries[^1].EngineId);
    }

    [TestMethod]
    public async Task ClosingPoolDuringScanLogsDisposalOnReturn()
    {
        var logger = new RecordingLogger();
        using var pool = new EnginePool(DataPath, Language.English, logger, maximumEngines: 1);
        logger.OnAcquired = pool.Dispose;
        using var image = LoadTestPix();

        Assert.AreEqual(string.Empty, (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        var entries = logger.Entries.ToArray();
        Assert.AreEqual(1, entries.Count(entry => entry.Message.EndsWith(" disposed")));
        Assert.AreEqual(0, entries.Count(entry => entry.Message.Contains("returned to pool")));
        Assert.AreEqual(entries[1].EngineId, entries[^1].EngineId);
    }

    [TestMethod]
    public async Task WaitingRequestCanBeCancelledWithoutLosingCapacity()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = LoadTestPix();
        var slots = GetSlots(pool);
        await slots.WaitAsync();
        using var cancellation = new CancellationTokenSource();
        var waiting = pool.ProcessAsync(image, cancellationToken: cancellation.Token);
        Assert.IsFalse(waiting.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        Assert.AreEqual(0, slots.CurrentCount);
        slots.Release();
        Assert.AreEqual(string.Empty, (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
    }

    [TestMethod]
    public async Task DisposeRejectsWaitersAndNewRequests()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = LoadTestPix();
        var slots = GetSlots(pool);
        await slots.WaitAsync();
        var waiting = pool.ProcessAsync(image);
        Assert.IsFalse(waiting.IsCompleted);
        pool.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await waiting);
        slots.Release();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await pool.ProcessAsync(image));
    }

    [TestMethod]
    public async Task FailedEngineCreationReleasesCapacity()
    {
        using var pool = new EnginePool("missing-tessdata-directory", Language.English, maximumEngines: 1);
        using var image = LoadTestPix();
        await Assert.ThrowsExactlyAsync<TesseractException>(async () => await pool.ProcessAsync(image));
        var second = pool.ProcessAsync(image);
        await Assert.ThrowsExactlyAsync<TesseractException>(async () => await second.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public void MaximumMustBePositive()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new EnginePool(DataPath, Language.English, maximumEngines: 0));
    }

    [TestMethod]
    public async Task PoolAcceptsMultipleLanguagesAsStringAndEnums()
    {
        using var byName = new EnginePool(DataPath, "eng+osd", maximumEngines: 1);
        using var byEnum = new EnginePool(DataPath, new[] { Language.English, Language.Osd }, maximumEngines: 1);
        using var image = CreateTextImage();
        Assert.AreEqual("TEST TEST", (await byName.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        Assert.AreEqual("TEST TEST", (await byEnum.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        Assert.ThrowsExactly<ArgumentException>(() => new EnginePool(DataPath, Array.Empty<Language>()));
    }

    [TestMethod]
    public async Task DependencyInjectionReusesWarmPoolsByLanguageSetAndDisposesThem()
    {
        var services = new ServiceCollection();
        services.AddTesseractOcr(DataPath, new[] { "osd+eng", "eng+osd", "eng" }, maximumEngines: 1);
        services.AddTesseractOcr("ignored", new[] { "missing" });
        var container = services.BuildServiceProvider();
        var provider = container.GetRequiredService<EnginePoolProvider>();
        Assert.AreSame(provider, container.GetRequiredService<EnginePoolProvider>());
        var pool = provider.GetPool("eng+osd");
        var concurrent = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => provider.GetPool(" osd + eng + eng "))));
        Assert.IsTrue(concurrent.All(item => ReferenceEquals(pool, item)));
        Assert.AreSame(pool, provider.GetPool(new[] { Language.Osd, Language.English }));
        Assert.AreSame(provider.GetPool("eng"), provider.GetPool(Language.English));
        Assert.AreNotSame(pool, provider.GetPool("eng"));
        var objects = (ObjectPool<Engine>)typeof(EnginePool).GetField("_pool", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pool)!;
        var engine = objects.Get();
        CollectionAssert.Contains(engine.LoadedLanguages, Language.English);
        CollectionAssert.Contains(engine.LoadedLanguages, Language.Osd);
        objects.Return(engine);
        using var image = CreateTextImage();
        Assert.AreEqual("TEST TEST", (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        container.Dispose();
        Assert.IsTrue(engine.IsDisposed);
        Assert.ThrowsExactly<ObjectDisposedException>(() => provider.GetPool("eng"));
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await pool.ProcessAsync(image));
    }

    [TestMethod]
    public async Task ConcurrentColdLookupsCreateOnlyOneWarmEnginePerLanguageSet()
    {
        var logger = new RecordingLogger();
        using var provider = new EnginePoolProvider(DataPath, maximumEngines: 2, logger: logger);
        var pools = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(() =>
            provider.GetPool(index % 2 == 0 ? "eng+osd" : "osd+eng"))));
        Assert.IsTrue(pools.All(pool => ReferenceEquals(pools[0], pool)));
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.EngineId != null && entry.Message.EndsWith(" created")));
        using var image = CreateTextImage();
        Assert.AreEqual("TEST TEST", (await pools[0].ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.EngineId != null && entry.Message.EndsWith(" created")));
    }

    [TestMethod]
    public void DependencyInjectionValidatesLanguagesAndReportsInitializationFailures()
    {
        using var provider = new EnginePoolProvider(DataPath);
        Assert.ThrowsExactly<ArgumentNullException>(() => provider.GetPool((string)null));
        Assert.ThrowsExactly<ArgumentException>(() => provider.GetPool("eng++osd"));
        Assert.ThrowsExactly<TesseractException>(() => provider.GetPool("missing"));
        Assert.IsNotNull(provider.GetPool("eng"));
        var logger = new RecordingLogger();
        Assert.ThrowsExactly<TesseractException>(() => new EnginePoolProvider(DataPath, new[] { "eng", "missing" }, logger: logger));
        Assert.AreEqual(1, logger.Entries.Count(entry => entry.EngineId != null && entry.Message.EndsWith(" disposed")));
        var services = new ServiceCollection();
        services.AddTesseractOcr("missing-tessdata", new[] { "eng" });
        using var container = services.BuildServiceProvider();
        Assert.ThrowsExactly<TesseractException>(() => container.GetRequiredService<EnginePoolProvider>());
    }

    [TestMethod]
    public void InvalidInitialOptionsDoNotPreventLaterEngineInitialization()
    {
        var options = new Dictionary<string, object> { ["invalid"] = new object() };
        Assert.ThrowsExactly<ArgumentException>(() => new Engine(DataPath, Language.English, initialOptions: options));
        using var engine = new Engine(DataPath, Language.English);
        using var image = LoadTestPix();
        using var page = engine.Process(image, PageSegMode.SingleLine);
        Assert.AreEqual(string.Empty, page.Text.Trim());
    }

    [TestMethod]
    public async Task ConfigurationsSnapshotInputsAndDistinguishEngineSettings()
    {
        var options = new Dictionary<string, object> { ["load_system_dawg"] = false, ["load_freq_dawg"] = false };
        var configPath = Path.GetTempFileName();
        try
        {
            File.WriteAllText(configPath, "tessedit_char_whitelist TEST\n");
            var configuration = new EnginePoolConfiguration(DataPath, "osd+eng", configFiles: new[] { configPath }, initialOptions: options);
            options["load_system_dawg"] = true;
            File.WriteAllText(configPath, "tessedit_char_whitelist DIFFERENT\n");
            using var provider = new EnginePoolProvider(DataPath, maximumEngines: 1);
            var pool = provider.GetPool(configuration);
            var duplicatePath = Path.GetTempFileName();
            try
            {
                File.WriteAllText(duplicatePath, "tessedit_char_whitelist TEST\n");
                var equivalent = new EnginePoolConfiguration(DataPath, "eng+osd+eng", configFiles: new[] { duplicatePath },
                    initialOptions: new Dictionary<string, object> { ["load_freq_dawg"] = false, ["load_system_dawg"] = false });
                Assert.AreSame(pool, provider.GetPool(equivalent));
            }
            finally { File.Delete(duplicatePath); }
            Assert.AreNotSame(pool, provider.GetPool(new EnginePoolConfiguration(DataPath, "eng+osd", configFiles: new[] { configPath }, initialOptions: options)));
            Assert.AreNotSame(pool, provider.GetPool(new EnginePoolConfiguration(DataPath, "eng+osd", EngineMode.LstmOnly,
                initialOptions: new Dictionary<string, object> { ["load_freq_dawg"] = false, ["load_system_dawg"] = false })));
            Assert.AreNotSame(provider.GetPool("eng"), provider.GetPool(new EnginePoolConfiguration(DataPath, "eng", setOnlyNonDebugVariables: true)));
            Assert.AreNotSame(provider.GetPool("eng"), provider.GetPool(new EnginePoolConfiguration(DataPath, "eng", EngineMode.LstmOnly)));
            var observed = await pool.ExecuteAsync(engine =>
            {
                Assert.IsTrue(engine.TryGetStringVariable("tessedit_char_whitelist", out var whitelist));
                Assert.IsTrue(engine.TryGetBoolVariable("load_system_dawg", out var system));
                Assert.IsTrue(engine.TryGetBoolVariable("load_freq_dawg", out var frequency));
                return Task.FromResult((whitelist, system, frequency));
            });
            Assert.AreEqual("TEST", observed.whitelist);
            Assert.IsFalse(observed.system);
            Assert.IsFalse(observed.frequency);
        }
        finally { File.Delete(configPath); }
    }

    [TestMethod]
    public async Task DifferentDataPathsCreateSeparatePools()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"tesseract-data-{Guid.NewGuid():N}");
        var trainedData = Path.Combine(directory, "eng.traineddata");
        Directory.CreateDirectory(directory);
        try
        {
            File.Copy(Path.Combine(DataPath, "eng.traineddata"), trainedData);
            using var provider = new EnginePoolProvider(DataPath, maximumEngines: 1);
            var original = provider.GetPool("eng");
            var other = provider.GetPool(new EnginePoolConfiguration(directory, "eng"));
            Assert.AreNotSame(original, other);
            using var image = CreateTextImage();
            Assert.AreEqual("TEST TEST", (await other.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        }
        finally
        {
            File.Delete(trainedData);
            Directory.Delete(directory);
        }
    }

    [TestMethod]
    public async Task UserWordsAreCopiedByContentAndOutliveActiveCallbacks()
    {
        var source = Path.GetTempFileName();
        var secondSource = Path.GetTempFileName();
        try
        {
            File.WriteAllText(source, "TEST\n");
            File.WriteAllText(secondSource, "TEST\n");
            var options = new Dictionary<string, object> { ["user_words_file"] = source, ["load_system_dawg"] = false, ["load_freq_dawg"] = false };
            var config = new EnginePoolConfiguration(DataPath, "eng", initialOptions: options);
            var provider = new EnginePoolProvider(DataPath, maximumEngines: 1);
            var pool = provider.GetPool(config);
            options["user_words_file"] = secondSource;
            Assert.AreSame(pool, provider.GetPool(new EnginePoolConfiguration(DataPath, "eng", initialOptions: options)));
            var differentWords = new Dictionary<string, object> { ["load_system_dawg"] = false, ["load_freq_dawg"] = false };
            Assert.AreNotSame(pool, provider.GetPool(new EnginePoolConfiguration(DataPath, "eng", initialOptions: differentWords, userWords: "OTHER\n")));
            File.Delete(source);
            File.Delete(secondSource);
            using var image = CreateTextImage();
            Engine firstEngine = null;
            await pool.ExecuteAsync(engine =>
            {
                firstEngine = engine;
                using var page = engine.Process(image, PageSegMode.SingleLine);
                using var blocks = page.Layout;
                return Task.FromResult(true);
            });
            Assert.IsTrue(firstEngine.IsDisposed);
            var entered = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var active = pool.ExecuteAsync(async engine =>
            {
                Assert.IsTrue(engine.TryGetStringVariable("user_words_file", out var copiedPath));
                Assert.AreEqual("TEST\n", File.ReadAllText(copiedPath));
                entered.SetResult(copiedPath);
                await release.Task;
                using var page = engine.Process(image, PageSegMode.SingleLine);
                var text = page.Text.Trim();
                using var blocks = page.Layout;
                var dictionaryMatch = false;
                foreach (var block in blocks)
                foreach (var paragraph in block.Paragraphs)
                foreach (var line in paragraph.TextLines)
                foreach (var word in line.Words)
                    dictionaryMatch |= word.Text.Trim() == "TEST" && word.IsFromDictionary;
                return (text, dictionaryMatch);
            });
            var path = await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            provider.Dispose();
            Assert.IsTrue(File.Exists(path));
            release.SetResult(true);
            var result = await active;
            Assert.AreEqual("TEST TEST", result.text);
            Assert.IsTrue(result.dictionaryMatch);
            Assert.IsFalse(File.Exists(path));
            Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(path)));
        }
        finally
        {
            File.Delete(source);
            File.Delete(secondSource);
        }
    }

    [TestMethod]
    public void ConfigurationRejectsUnverifiedAndGlobalParameters()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "textord_tabfind_find_tables 0\n");
            Assert.ThrowsExactly<ArgumentException>(() => new EnginePoolConfiguration(DataPath, "eng", configFiles: new[] { path }));
            Assert.ThrowsExactly<ArgumentException>(() => new EnginePoolConfiguration(DataPath, "eng",
                initialOptions: new Dictionary<string, object> { ["textord_tabfind_find_tables"] = false }));
            File.WriteAllText(path, "tessedit_char_whitelist " + new string('A', 260) + "\ntextord_tabfind_find_tables 0\n");
            Assert.ThrowsExactly<ArgumentException>(() => new EnginePoolConfiguration(DataPath, "eng", configFiles: new[] { path }));
            File.WriteAllText(path, "#" + new string('A', 260) + "\n");
            Assert.ThrowsExactly<ArgumentException>(() => new EnginePoolConfiguration(DataPath, "eng", configFiles: new[] { path }));
            Assert.ThrowsExactly<ArgumentException>(() => new EnginePoolConfiguration(DataPath, "eng",
                initialOptions: new Dictionary<string, object> { ["load_system_dawg"] = "invalid" }));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public async Task CallbackCanRenderPdfAndDetectOrientation()
    {
        using var pool = new EnginePool(DataPath, "eng+osd", maximumEngines: 1);
        using var image = TesseractOCR.Pix.Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "Ocr", "phototest.tif"));
        var output = Path.Combine(Path.GetTempPath(), $"tesseract-pool-{Guid.NewGuid():N}");
        try
        {
            var orientation = await pool.ExecuteAsync(engine =>
            {
                using var page = engine.Process(image, PageSegMode.OsdOnly);
                page.DetectOrientation(out var degrees, out var confidence);
                Assert.IsTrue(confidence >= 0);
                return Task.FromResult(degrees);
            });
            Assert.AreEqual(0, orientation);
            await pool.ExecuteAsync(engine =>
            {
                using var renderer = TesseractOCR.Renderers.Result.CreatePdfRenderer(output, DataPath, false);
                using var document = renderer.BeginDocument("Pool test");
                using var page = engine.Process(image);
                Assert.IsTrue(renderer.AddPage(page));
                return Task.FromResult(true);
            });
            var bytes = File.ReadAllBytes(output + ".pdf");
            Assert.IsTrue(bytes.Length > 100);
            Assert.AreEqual("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            File.Delete(output + ".pdf");
        }
    }

    [TestMethod]
    public async Task CallbackReturnsIndependentPageResultsAndDoesNotLeakVariables()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = CreateTextImage();
        Engine firstEngine = null;
        var result = await pool.ExecuteAsync(engine =>
        {
            firstEngine = engine;
            engine.DefaultPageSegMode = PageSegMode.SingleChar;
            Assert.IsTrue(engine.SetVariable("tessedit_char_whitelist", "TEST "));
            Assert.IsTrue(engine.SetVariable("tessedit_char_blacklist", "0123456789"));
            using var page = engine.Process(image, PageSegMode.SingleLine);
            return Task.FromResult((page.Text, page.MeanConfidence, page.HOcrText(hocrCharBoxes: true)));
        });
        Assert.AreEqual("TEST TEST", result.Text.Trim());
        Assert.IsTrue(result.MeanConfidence > 0);
        StringAssert.Contains(result.Item3, "ocr_page");
        await pool.ExecuteAsync(engine =>
        {
            Assert.AreSame(firstEngine, engine);
            Assert.AreEqual(PageSegMode.Auto, engine.DefaultPageSegMode);
            Assert.IsTrue(engine.TryGetStringVariable("tessedit_char_whitelist", out var whitelist));
            Assert.IsTrue(engine.TryGetStringVariable("tessedit_char_blacklist", out var blacklist));
            Assert.IsTrue(engine.TryGetBoolVariable("hocr_char_boxes", out var charBoxes));
            Assert.AreEqual(string.Empty, whitelist);
            Assert.AreEqual(string.Empty, blacklist);
            Assert.IsFalse(charBoxes);
            return Task.FromResult(true);
        });
    }

    [TestMethod]
    public async Task WhitelistAndBlacklistDoNotChangeNextRecognition()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        using var image = CreateTextImage();
        Engine firstEngine = null;
        var restricted = await pool.ExecuteAsync(engine =>
        {
            firstEngine = engine;
            Assert.IsTrue(engine.SetVariable("tessedit_char_whitelist", "T"));
            Assert.IsTrue(engine.SetVariable("tessedit_char_blacklist", "ES"));
            using var page = engine.Process(image, PageSegMode.SingleLine);
            return Task.FromResult(page.Text);
        });
        Assert.IsTrue(restricted.Contains('T'));
        Assert.IsFalse(restricted.Contains('E'));
        Assert.IsFalse(restricted.Contains('S'));
        var unrestricted = await pool.ExecuteAsync(engine =>
        {
            Assert.AreSame(firstEngine, engine);
            using var page = engine.Process(image, PageSegMode.SingleLine);
            return Task.FromResult(page.Text.Trim());
        });
        Assert.AreEqual("TEST TEST", unrestricted);
    }

    [TestMethod]
    public async Task CallbackRestoresConfiguredBaselineBeforeProcessAsync()
    {
        using var provider = new EnginePoolProvider(DataPath, maximumEngines: 1);
        var options = new Dictionary<string, object>
        {
            ["tessedit_char_whitelist"] = "TEST ",
            ["tessedit_char_blacklist"] = "0123456789"
        };
        var pool = provider.GetPool(new EnginePoolConfiguration(DataPath, "eng", initialOptions: options));
        using var image = CreateTextImage();
        Engine firstEngine = null;
        await pool.ExecuteAsync(engine =>
        {
            firstEngine = engine;
            Assert.IsTrue(engine.SetVariable("tessedit_char_whitelist", "T"));
            Assert.IsTrue(engine.SetVariable("tessedit_char_blacklist", "ES"));
            using var page = engine.Process(image, PageSegMode.SingleLine);
            return Task.FromResult(page.Text);
        });
        Assert.AreEqual("TEST TEST", (await pool.ProcessAsync(image, PageSegMode.SingleLine)).Trim());
        await pool.ExecuteAsync(engine =>
        {
            Assert.AreSame(firstEngine, engine);
            Assert.IsTrue(engine.TryGetStringVariable("tessedit_char_whitelist", out var whitelist));
            Assert.IsTrue(engine.TryGetStringVariable("tessedit_char_blacklist", out var blacklist));
            Assert.AreEqual("TEST ", whitelist);
            Assert.AreEqual("0123456789", blacklist);
            return Task.FromResult(true);
        });
    }

    [TestMethod]
    public async Task ConcurrentCallbacksReceiveDistinctEnginesAndRespectCapacity()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 2);
        var enteredFirst = new TaskCompletionSource<Engine>(TaskCreationOptions.RunContinuationsAsynchronously);
        var enteredSecond = new TaskCompletionSource<Engine>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = pool.ExecuteAsync(async engine =>
        {
            enteredFirst.SetResult(engine);
            await release.Task;
            return true;
        });
        var second = pool.ExecuteAsync(async engine =>
        {
            enteredSecond.SetResult(engine);
            await release.Task;
            return true;
        });
        var third = pool.ExecuteAsync(engine => Task.FromResult(true));
        try
        {
            Assert.AreNotSame(await enteredFirst.Task.WaitAsync(TimeSpan.FromSeconds(10)),
                await enteredSecond.Task.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.IsFalse(third.IsCompleted);
        }
        finally
        {
            release.TrySetResult(true);
        }
        Assert.IsTrue((await Task.WhenAll(first, second, third).WaitAsync(TimeSpan.FromSeconds(10))).All(result => result));
    }

    [TestMethod]
    public async Task CallbackWaitsExclusivelyAndCancellationDoesNotLoseCapacity()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = pool.ExecuteAsync(async engine =>
        {
            entered.SetResult(true);
            await release.Task;
            return engine.IsDisposed;
        });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        using var cancellation = new CancellationTokenSource();
        var waiting = pool.ExecuteAsync(engine => Task.FromResult(true), cancellation.Token);
        Assert.IsFalse(waiting.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await waiting);
        release.SetResult(true);
        Assert.IsFalse(await active);
        Assert.IsTrue(await pool.ExecuteAsync(engine => Task.FromResult(true)).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task CancelAfterAcquisitionDoesNotExecuteCallback()
    {
        using var cancellation = new CancellationTokenSource();
        var logger = new RecordingLogger { OnAcquired = cancellation.Cancel };
        using var pool = new EnginePool(DataPath, Language.English, logger, maximumEngines: 1);
        var called = false;
        await Assert.ThrowsAsync<OperationCanceledException>(async () => await pool.ExecuteAsync(engine =>
        {
            called = true;
            return Task.FromResult(true);
        }, cancellation.Token));
        Assert.IsFalse(called);
        logger.OnAcquired = null;
        Assert.IsTrue(await pool.ExecuteAsync(engine => Task.FromResult(true)).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task CallbackFailureAndUnsupportedMutationDiscardEngine()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        Engine failed = null;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await pool.ExecuteAsync<bool>(engine =>
        {
            failed = engine;
            throw new InvalidOperationException("callback failed");
        }));
        Assert.IsTrue(failed.IsDisposed);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await pool.ExecuteAsync(engine =>
            Task.FromResult(engine.SetVariable("textord_tabfind_find_tables", false))));
        Assert.IsTrue(await pool.ExecuteAsync(engine => Task.FromResult(true)).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task ResetFailureDiscardsEngineAndReleasesCapacity()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        var loggerType = typeof(Engine).Assembly.GetType("TesseractOCR.Helpers.Logger", throwOnError: true)!;
        var loggerField = loggerType.GetField("_logger", BindingFlags.NonPublic | BindingFlags.Static)!;
        var originalLogger = loggerField.GetValue(null);
        Engine failed = null;
        Task<bool> execution;
        try
        {
            execution = pool.ExecuteAsync(engine =>
            {
                failed = engine;
                loggerField.SetValue(null, new ResetFailureLogger());
                return Task.FromResult(true);
            });
        }
        finally
        {
            loggerField.SetValue(null, originalLogger);
        }
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await execution);
        Assert.IsTrue(failed.IsDisposed);
        Assert.IsTrue(await pool.ExecuteAsync(engine => Task.FromResult(true)).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public async Task DisposeRejectsWaitingCallbackAndAllowsActiveCallbackToFinish()
    {
        using var pool = new EnginePool(DataPath, Language.English, maximumEngines: 1);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Engine activeEngine = null;
        var active = pool.ExecuteAsync(async engine =>
        {
            activeEngine = engine;
            entered.SetResult(true);
            await release.Task;
            return !engine.IsDisposed;
        });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var waiting = pool.ExecuteAsync(engine => Task.FromResult(true));
        pool.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await waiting);
        release.SetResult(true);
        Assert.IsTrue(await active);
        Assert.IsTrue(activeEngine.IsDisposed);
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(async () => await pool.ExecuteAsync(engine => Task.FromResult(true)));
    }

    private static SemaphoreSlim GetSlots(EnginePool pool) =>
        (SemaphoreSlim)typeof(EnginePool).GetField("_slots", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(pool)!;

    private sealed class ResetFailureLogger : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            if (formatter(state, exception).Contains("Setting variable 'tessedit_char_whitelist'"))
                throw new InvalidOperationException("Injected reset failure.");
        }
    }

    private sealed class RecordingLogger : ILogger
    {
        public ConcurrentQueue<(LogLevel Level, string Message, object EngineId)> Entries { get; } = new();
        public Action OnAcquired { get; set; }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            var properties = state as IEnumerable<KeyValuePair<string, object>>;
            var id = properties?.FirstOrDefault(pair => pair.Key == "EngineId").Value;
            var message = formatter(state, exception);
            Entries.Enqueue((logLevel, message, id));
            if (message.Contains("acquired from pool"))
                OnAcquired?.Invoke();
        }
    }
}
