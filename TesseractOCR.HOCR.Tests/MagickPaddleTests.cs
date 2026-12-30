//
// MagickPaddleTests.cs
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
using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.ImageMagick.SkiaSharp;
using TesseractOCR.PaddleOCR;

namespace TesseractOCR.HOCR.Tests;

/// <summary>Exercises PaddleOCR with an ImageMagick source.</summary>
[TestClass]
public sealed class MagickPaddleTests
{
    #region RecognizeMagickImage
    /// <summary>Recognizes text and word boxes from a converted ImageMagick image.</summary>
    [TestMethod]
    public void RecognizeMagickImage()
    {
        using var image = new MagickImage(Path.Combine(AppContext.BaseDirectory, "latin-handwriting.png"));
        using var bitmap = image.ToSKBitmap();
        using var ocr = new RapidOcr();
        ocr.InitModels();
        var result = ocr.Detect(bitmap, RapidOcrOptions.Default with { ReturnWordBox = true });
        Assert.IsTrue(result.StrRes.Contains("Factuur", StringComparison.Ordinal));
        Assert.IsTrue(result.TextBlocks.Any(block => block.WordResults is { Count: > 0 }));
    }
    #endregion
}
