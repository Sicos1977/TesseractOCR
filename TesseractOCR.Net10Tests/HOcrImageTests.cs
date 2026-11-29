using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR;
using TesseractOCR.Enums;
using TesseractOCR.Layout;
using TesseractOCR.Pix;

namespace Tesseract.Tests;

[TestClass]
public unsafe class HOcrImageTests
{
    private static Engine CreateEngine() => new(Path.Combine(AppContext.BaseDirectory, "tessdata"), Language.English);
    private static Image LoadImage() => Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "Ocr", "phototest.tif"));
    private static uint Pixel(Image image, int x, int y)
    {
        var data = image.GetData();
        return Data.GetDataFourByte((uint*)data.PixData + y * data.WordsPerLine, x);
    }

    private static void Add(List<(Rect box, float confidence)> items, EnumeratorBase element)
    {
        if (element.BoundingBox is Rect box)
            items.Add((box, element.Confidence));
    }

    [TestMethod]
    public void OutlinesEachRecognitionLevelUsingItsBoundingBoxesAndConfidence()
    {
        using var engine = CreateEngine();
        using var image = LoadImage();
        using var page = engine.Process(image);
        var elements = new List<(Rect box, float confidence)>[5];
        for (var i = 0; i < elements.Length; i++) elements[i] = new();
        using (var blocks = page.Layout)
        {
            foreach (var block in blocks)
            {
                Add(elements[0], block);
                foreach (var paragraph in block.Paragraphs)
                {
                    Add(elements[1], paragraph);
                    foreach (var line in paragraph.TextLines)
                    {
                        Add(elements[2], line);
                        foreach (var word in line.Words)
                        {
                            Add(elements[3], word);
                            foreach (var symbol in word.Symbols) Add(elements[4], symbol);
                        }
                    }
                }
            }
        }

        for (var level = 0; level < elements.Length; level++)
        {
            Assert.IsTrue(elements[level].Count > 0, $"No elements at level {level}");
            using var annotated = page.GetHOcrImage((PageIteratorLevel)level);
            using var withoutLabels = page.GetHOcrImage((PageIteratorLevel)level, false);
            Assert.AreEqual(image.Width, annotated.Width);
            Assert.AreEqual(image.Height, annotated.Height);
            Assert.AreEqual(32, annotated.Depth);
            var first = elements[level][0];
            var expected = first.confidence < 50 ? 0xbb2828ffu : first.confidence < 80 ? 0xc36a00ffu : 0x23804fffu;
            Assert.AreEqual(expected, Pixel(annotated, first.box.X1, first.box.Y1), $"Level {level}");
            Assert.AreEqual(expected, Pixel(withoutLabels, first.box.X1, first.box.Y1), $"Level {level}");
            var annotatedData = annotated.GetData();
            var plainData = withoutLabels.GetData();
            var different = false;
            for (var y = 0; y < image.Height && !different; y++)
            for (var x = 0; x < image.Width && !different; x++)
                different = ((uint*)annotatedData.PixData)[y * annotatedData.WordsPerLine + x] !=
                            ((uint*)plainData.PixData)[y * plainData.WordsPerLine + x];
            Assert.IsTrue(different, $"Missing confidence label at level {level}");
        }
        Assert.IsTrue(page.HOcrText().Contains("ocrx_word"));
    }

    [TestMethod]
    public void LabelUsesBoxColorAndCanBeDisabledOrScaled()
    {
        using var engine = CreateEngine();
        using var image = LoadImage();
        using var page = engine.Process(image, PageSegMode.SingleBlock);
        var elements = new List<(Rect box, float confidence)>();
        using (var blocks = page.Layout)
            foreach (var block in blocks) Add(elements, block);
        Assert.AreEqual(1, elements.Count);
        var element = elements[0];
        Assert.IsTrue(element.box.Y1 >= 24);
        var color = element.confidence < 50 ? 0xbb2828ffu : element.confidence < 80 ? 0xc36a00ffu : 0x23804fffu;
        using var annotated = page.GetHOcrImage(PageIteratorLevel.Block);
        using var enabled = page.GetHOcrImage(PageIteratorLevel.Block, true, 12);
        using var disabled = page.GetHOcrImage(PageIteratorLevel.Block, false);
        using var larger = page.GetHOcrImage(PageIteratorLevel.Block, true, 24);
        Assert.IsTrue(annotated.Equals(enabled));
        Assert.IsFalse(annotated.Equals(disabled));
        Assert.IsFalse(annotated.Equals(larger));
        Assert.AreEqual(color, Pixel(larger, element.box.X1, element.box.Y1));
        var found = false;
        for (var y = element.box.Y1 - 12; y < element.box.Y1; y++)
        for (var x = element.box.X1; x < element.box.X1 + 20; x++)
            found |= Pixel(annotated, x, y) == color;
        Assert.IsTrue(found, "Label must use the box color.");
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => page.GetHOcrImage(PageIteratorLevel.Word, true, 7));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => page.GetHOcrImage(PageIteratorLevel.Word, true, 129));
    }

    [TestMethod]
    public void VectorLabelsRenderEachColorWithAntialiasingAndFitEdges()
    {
        var helper = typeof(Page).Assembly.GetType("TesseractOCR.Helpers.ConfidenceLabel")!;
        var draw = helper.GetMethod("Draw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var color in new[] { 0xbb2828ffu, 0xc36a00ffu, 0x23804fffu })
        foreach (var height in new[] { 8, 24, 128 })
        {
            using var image = Image.Create(500, 300, 32);
            draw.Invoke(null, new object[] { image, image.GetData(), 499, 0, 7, 100f, color, height });
            var full = false;
            var partial = false;
            for (var y = 7; y < 7 + height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var pixel = Pixel(image, x, y);
                full |= pixel == color;
                partial |= pixel != 0 && pixel != 0xffffffffu && pixel != color;
            }
            Assert.IsTrue(full, $"Missing color {color:x} at height {height}");
            Assert.IsTrue(partial, $"Missing anti-aliasing at height {height}");
        }
        using var bottomEdge = Image.Create(40, 24, 32);
        draw.Invoke(null, new object[] { bottomEdge, bottomEdge.GetData(), 39, 23, 24, 100f, 0xff0000ffu, 12 });
        Assert.AreEqual(0xffffffffu, Pixel(bottomEdge, 5, 11));
        Assert.AreEqual(0u, Pixel(bottomEdge, 5, 10));
        using var tiny = Image.Create(2, 2, 32);
        draw.Invoke(null, new object[] { tiny, tiny.GetData(), 0, 0, 1, 49.5f, 0xff0000ffu, 12 });
        Assert.AreEqual(0xffffffffu, Pixel(tiny, 0, 0));
    }

    [TestMethod]
    public void VectorLabelsRoundConfidenceAndRenderDifferentDigits()
    {
        var helper = typeof(Page).Assembly.GetType("TesseractOCR.Helpers.ConfidenceLabel")!;
        var draw = helper.GetMethod("Draw", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        using var roundedDown = Image.Create(100, 40, 32);
        using var twelve = Image.Create(100, 40, 32);
        using var roundedUp = Image.Create(100, 40, 32);
        using var thirteen = Image.Create(100, 40, 32);
        foreach (var item in new[] { (roundedDown, 12.49f), (twelve, 12f), (roundedUp, 12.5f), (thirteen, 13f) })
            draw.Invoke(null, new object[] { item.Item1, item.Item1.GetData(), 0, 24, 30, item.Item2, 0xff0000ffu, 24 });
        Assert.IsTrue(roundedDown.Equals(twelve));
        Assert.IsTrue(roundedUp.Equals(thirteen));
        Assert.IsFalse(twelve.Equals(thirteen));
    }

    [TestMethod]
    public void RegionUsesOriginalCoordinatesAndDoesNotModifyGrayscaleSource()
    {
        using var engine = CreateEngine();
        using var original = LoadImage();
        using var source = original.ConvertToGray();
        using var page = engine.Process(source, new Rect(20, 70, source.Width - 40, source.Height - 80));
        Rect box = default;
        float confidence = 0;
        using (var blocks = page.Layout)
            foreach (var block in blocks)
            foreach (var paragraph in block.Paragraphs)
            foreach (var line in paragraph.TextLines)
            foreach (var word in line.Words)
            {
                if (box.Width != 0 || word.BoundingBox is not Rect found) continue;
                box = found;
                confidence = word.Confidence;
            }
        Assert.IsTrue(box.Width > 0);
        var before = source.GetData();
        var originalPixel = Data.GetDataByte((uint*)before.PixData + box.Y1 * before.WordsPerLine, box.X1);
        var corner = Data.GetDataByte((uint*)before.PixData, 0);
        using var annotated = page.GetHOcrImage();
        Assert.AreEqual(originalPixel, Data.GetDataByte((uint*)before.PixData + box.Y1 * before.WordsPerLine, box.X1));
        var expectedColor = confidence < 50 ? 0xbb2828ffu : confidence < 80 ? 0xc36a00ffu : 0x23804fffu;
        Assert.AreEqual(expectedColor, Pixel(annotated, box.X1, box.Y1));
        Assert.AreEqual((corner << 24) | (corner << 16) | (corner << 8), Pixel(annotated, 0, 0) & 0xffffff00u);
        using var noLabels = page.GetHOcrImage(showConfidence: false);
        using var explicitLevel = page.GetHOcrImage(PageIteratorLevel.Word, false);
        Assert.IsTrue(noLabels.Equals(explicitLevel));
    }

    [TestMethod]
    public void BlankPageReturnsIndependentImageAndInvalidLevelsAreRejected()
    {
        using var engine = CreateEngine();
        using var image = Image.LoadFromFile(Path.Combine(AppContext.BaseDirectory, "Data", "Ocr", "blank.tif"));
        using var page = engine.Process(image);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => page.GetHOcrImage((PageIteratorLevel)99));
        using var result = page.GetHOcrImage();
        Assert.AreEqual(image.Width, result.Width);
        Assert.AreEqual(image.Height, result.Height);
        Assert.AreEqual(32, result.Depth);
    }

    [TestMethod]
    public void RgbSourceIsCopiedRatherThanShared()
    {
        using var engine = CreateEngine();
        using var source = Image.Create(100, 100, 32);
        var data = source.GetData();
        for (var y = 0; y < source.Height; y++)
        for (var x = 0; x < source.Width; x++)
            Data.SetDataFourByte((uint*)data.PixData + y * data.WordsPerLine, x, 0xffffff00u);
        using var page = engine.Process(source);
        using var result = page.GetHOcrImage();
        var resultData = result.GetData();
        Data.SetDataFourByte((uint*)resultData.PixData, 0, 0xff0000ffu);
        Assert.AreEqual(0xffffff00u, Pixel(source, 0, 0));
        Assert.AreEqual(0xff0000ffu, Pixel(result, 0, 0));
    }
}
