//
// BitmapExtensionsTests.cs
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
//

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TesseractOCR.Drawing;
using TesseractOCR.Pix;
using DrawingColor = System.Drawing.Color;
using PixColor = TesseractOCR.Pix.Color;
using PixImage = TesseractOCR.Pix.Image;

namespace Tesseract.Tests;

/// <summary>
///     Verifies direct Windows Bitmap/Pix conversions with generated pixel data.
/// </summary>
[TestClass]
public sealed class BitmapExtensionsTests
{
    #region ToPixCopiesColorsAndResolution
    /// <summary>
    ///     Copies every pixel, including padded RGB rows, without changing the source.
    /// </summary>
    [TestMethod]
    [DataRow(PixelFormat.Format24bppRgb)]
    [DataRow(PixelFormat.Format32bppRgb)]
    [DataRow(PixelFormat.Format32bppArgb)]
    public void ToPixCopiesColorsAndResolution(PixelFormat format)
    {
        using var bitmap = new Bitmap(5, 3, format);
        bitmap.SetResolution(203.4f, 299.6f);
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
            bitmap.SetPixel(x, y, DrawingColor.FromArgb(x * 40, y * 80, (x + y) * 30));

        using var image = bitmap.ToPix();
        Assert.AreEqual(5, image.Width);
        Assert.AreEqual(3, image.Height);
        Assert.AreEqual(32, image.Depth);
        Assert.AreEqual(203, image.XRes);
        Assert.AreEqual(300, image.YRes);
        Assert.IsNull(image.Colormap);
        using var result = image.ToBitmap();
        Assert.AreEqual(PixelFormat.Format32bppRgb, result.PixelFormat);
        Assert.AreEqual(203f, result.HorizontalResolution);
        Assert.AreEqual(300f, result.VerticalResolution);
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var expected = DrawingColor.FromArgb(x * 40, y * 80, (x + y) * 30).ToArgb();
            Assert.AreEqual(expected, result.GetPixel(x, y).ToArgb(), $"Result at ({x}, {y}).");
            Assert.AreEqual(expected, bitmap.GetPixel(x, y).ToArgb(), $"Source at ({x}, {y}).");
        }
        Assert.IsFalse(image.IsDisposed);
    }
    #endregion

    #region ToPixExpandsIndexedPalettes
    /// <summary>
    ///     Expands packed palette indices across byte and word boundaries with row padding.
    /// </summary>
    [TestMethod]
    [DataRow(PixelFormat.Format1bppIndexed, 1)]
    [DataRow(PixelFormat.Format4bppIndexed, 4)]
    [DataRow(PixelFormat.Format8bppIndexed, 8)]
    public unsafe void ToPixExpandsIndexedPalettes(PixelFormat format, int depth)
    {
        using var bitmap = new Bitmap(35, 3, format);
        var palette = bitmap.Palette;
        palette.Entries[0] = DrawingColor.FromArgb(21, 43, 65);
        palette.Entries[1] = DrawingColor.FromArgb(201, 123, 45);
        bitmap.Palette = palette;
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly, format);
        try
        {
            for (var y = 0; y < bitmap.Height; y++)
            {
                var row = (byte*)data.Scan0 + y * data.Stride;
                for (var offset = 0; offset < data.Stride; offset++)
                    row[offset] = 0;
                for (var x = 0; x < bitmap.Width; x++)
                {
                    var index = (x + y) % 2;
                    if (depth == 1)
                        row[x >> 3] |= (byte)(index << (7 - (x & 7)));
                    else if (depth == 4)
                        row[x >> 1] |= (byte)(index << (4 * (1 - (x & 1))));
                    else
                        row[x] = (byte)index;
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        using var image = bitmap.ToPix();
        using var result = image.ToBitmap();
        for (var y = 0; y < bitmap.Height; y++)
        for (var x = 0; x < bitmap.Width; x++)
        {
            var expected = palette.Entries[(x + y) % 2].ToArgb();
            Assert.AreEqual(expected, result.GetPixel(x, y).ToArgb(), $"Pixel at ({x}, {y}).");
        }
        Assert.AreEqual(format, bitmap.PixelFormat);
        Assert.AreEqual(palette.Entries[0].ToArgb(), bitmap.Palette.Entries[0].ToArgb());
    }
    #endregion

    #region ToPixCompositesTransparencyOverWhite
    /// <summary>
    ///     Composites transparent and semitransparent ARGB pixels on white for OCR.
    /// </summary>
    [TestMethod]
    public void ToPixCompositesTransparencyOverWhite()
    {
        using var bitmap = new Bitmap(3, 1, PixelFormat.Format32bppArgb);
        bitmap.SetPixel(0, 0, DrawingColor.FromArgb(0, 40, 80, 120));
        bitmap.SetPixel(1, 0, DrawingColor.FromArgb(128, 40, 80, 120));
        bitmap.SetPixel(2, 0, DrawingColor.FromArgb(255, 40, 80, 120));
        using var image = bitmap.ToPix();
        using var result = image.ToBitmap();
        Assert.AreEqual(DrawingColor.White.ToArgb(), result.GetPixel(0, 0).ToArgb());
        Assert.AreEqual(DrawingColor.FromArgb(147, 167, 187).ToArgb(), result.GetPixel(1, 0).ToArgb());
        Assert.AreEqual(DrawingColor.FromArgb(40, 80, 120).ToArgb(), result.GetPixel(2, 0).ToArgb());
        Assert.AreEqual(128, (int)bitmap.GetPixel(1, 0).A);
    }
    #endregion

    #region ToPixCompositesPremultipliedTransparency
    /// <summary>
    ///     Reads premultiplied bytes without multiplying their alpha a second time.
    /// </summary>
    [TestMethod]
    public void ToPixCompositesPremultipliedTransparency()
    {
        using var bitmap = new Bitmap(1, 1, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            Marshal.Copy(new byte[] { 60, 40, 20, 128 }, 0, data.Scan0, 4);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
        using var image = bitmap.ToPix();
        using var result = image.ToBitmap();
        Assert.AreEqual(DrawingColor.FromArgb(147, 167, 187).ToArgb(), result.GetPixel(0, 0).ToArgb());
    }
    #endregion

    #region ToPixCompositesPaletteTransparency
    /// <summary>
    ///     Applies palette alpha rather than interpreting indexed pixels as grayscale.
    /// </summary>
    [TestMethod]
    public void ToPixCompositesPaletteTransparency()
    {
        using var bitmap = new Bitmap(1, 1, PixelFormat.Format8bppIndexed);
        var palette = bitmap.Palette;
        palette.Entries[0] = DrawingColor.FromArgb(128, 40, 80, 120);
        bitmap.Palette = palette;
        var data = bitmap.LockBits(new Rectangle(0, 0, 1, 1), ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            Marshal.WriteByte(data.Scan0, 0);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
        using var image = bitmap.ToPix();
        using var result = image.ToBitmap();
        Assert.AreEqual(DrawingColor.FromArgb(147, 167, 187).ToArgb(), result.GetPixel(0, 0).ToArgb());
    }
    #endregion

    #region ToPixSupportsNegativeStride
    /// <summary>
    ///     Preserves row order for a bottom-up bitmap backed by caller-owned memory.
    /// </summary>
    [TestMethod]
    public void ToPixSupportsNegativeStride()
    {
        var buffer = Marshal.AllocHGlobal(36);
        try
        {
            var scan0 = IntPtr.Add(buffer, 24);
            using var bitmap = new Bitmap(3, 3, -12, PixelFormat.Format24bppRgb, scan0);
            for (var y = 0; y < 3; y++)
                Marshal.Copy(new byte[] { 30, 20, (byte)(40 + y), 60, 50, (byte)(70 + y), 90, 80, (byte)(100 + y), 0, 0, 0 },
                    0, IntPtr.Add(scan0, -12 * y), 12);
            using var image = bitmap.ToPix();
            using var result = image.ToBitmap();
            for (var y = 0; y < 3; y++)
            for (var x = 0; x < 3; x++)
                Assert.AreEqual(DrawingColor.FromArgb(40 + x * 30 + y, 20 + x * 30, 30 + x * 30).ToArgb(),
                    result.GetPixel(x, y).ToArgb(), $"Pixel at ({x}, {y}).");
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
    #endregion

    #region ToBitmapExpandsGrayscale
    /// <summary>
    ///     Uses Leptonica's binary polarity and scales every supported grayscale depth.
    /// </summary>
    [TestMethod]
    [DataRow(1, 0, 255)]
    [DataRow(1, 1, 0)]
    [DataRow(2, 1, 85)]
    [DataRow(2, 3, 255)]
    [DataRow(4, 7, 119)]
    [DataRow(4, 15, 255)]
    [DataRow(8, 173, 173)]
    [DataRow(16, 43981, 171)]
    [DataRow(16, 65535, 255)]
    public unsafe void ToBitmapExpandsGrayscale(int depth, int value, int expected)
    {
        using var image = PixImage.Create(35, 3, depth);
        var data = image.GetData();
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var row = (uint*)data.PixData + y * data.WordsPerLine;
            switch (depth)
            {
                case 1: Data.SetDataBit(row, x, (uint)value); break;
                case 2: Data.SetDataDIBit(row, x, (uint)value); break;
                case 4: Data.SetDataQBit(row, x, (uint)value); break;
                case 8: Data.SetDataByte(row, x, (uint)value); break;
                case 16: Data.SetDataTwoByte(row, x, (uint)value); break;
            }
        }
        using var result = image.ToBitmap();
        Assert.AreEqual(35, result.Width);
        Assert.AreEqual(3, result.Height);
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
            Assert.AreEqual(DrawingColor.FromArgb(expected, expected, expected).ToArgb(), result.GetPixel(x, y).ToArgb());
    }
    #endregion

    #region ToBitmapExpandsPixColormaps
    /// <summary>
    ///     Resolves color maps at every supported palette depth without altering the Pix.
    /// </summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(8)]
    public unsafe void ToBitmapExpandsPixColormaps(int depth)
    {
        using var image = PixImage.Create(35, 3, depth);
        var colormap = Colormap.Create(depth);
        image.Colormap = colormap;
        Assert.IsTrue(colormap.AddColor(new PixColor(21, 43, 65)));
        Assert.IsTrue(colormap.AddColor(new PixColor(201, 123, 45)));
        var data = image.GetData();
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var row = (uint*)data.PixData + y * data.WordsPerLine;
            var index = (uint)((x + y) % 2);
            switch (depth)
            {
                case 1: Data.SetDataBit(row, x, index); break;
                case 2: Data.SetDataDIBit(row, x, index); break;
                case 4: Data.SetDataQBit(row, x, index); break;
                case 8: Data.SetDataByte(row, x, index); break;
            }
        }
        using var result = image.ToBitmap();
        for (var y = 0; y < image.Height; y++)
        for (var x = 0; x < image.Width; x++)
        {
            var expected = (x + y) % 2 == 0 ? DrawingColor.FromArgb(21, 43, 65) : DrawingColor.FromArgb(201, 123, 45);
            Assert.AreEqual(expected.ToArgb(), result.GetPixel(x, y).ToArgb());
        }
        Assert.AreSame(colormap, image.Colormap);
        Assert.AreEqual(2, colormap.Count);
    }
    #endregion

    #region ToBitmapIgnoresUnusedAlphaByte
    /// <summary>
    ///     Does not turn ordinary RGB Pix pixels transparent when the low byte is zero.
    /// </summary>
    [TestMethod]
    public unsafe void ToBitmapIgnoresUnusedAlphaByte()
    {
        using var image = PixImage.Create(3, 1, 32);
        var pixels = (uint*)image.GetData().PixData;
        pixels[0] = 0x12345600;
        pixels[1] = 0x789abc80;
        pixels[2] = 0xdef012ff;
        using var result = image.ToBitmap();
        Assert.AreEqual(DrawingColor.FromArgb(0x12, 0x34, 0x56).ToArgb(), result.GetPixel(0, 0).ToArgb());
        Assert.AreEqual(DrawingColor.FromArgb(0x78, 0x9a, 0xbc).ToArgb(), result.GetPixel(1, 0).ToArgb());
        Assert.AreEqual(DrawingColor.FromArgb(0xde, 0xf0, 0x12).ToArgb(), result.GetPixel(2, 0).ToArgb());
        Assert.AreEqual(0x12345600u, pixels[0]);
    }
    #endregion

    #region ConversionsReturnIndependentImages
    /// <summary>
    ///     Keeps results alive after their source is changed or disposed.
    /// </summary>
    [TestMethod]
    public void ConversionsReturnIndependentImages()
    {
        using var bitmap = new Bitmap(1, 1);
        bitmap.SetPixel(0, 0, DrawingColor.Crimson);
        using var image = bitmap.ToPix();
        bitmap.SetPixel(0, 0, DrawingColor.Blue);
        bitmap.Dispose();
        using var result = image.ToBitmap();
        image.Dispose();
        Assert.AreEqual(DrawingColor.Crimson.ToArgb(), result.GetPixel(0, 0).ToArgb());
        result.SetPixel(0, 0, DrawingColor.Green);
        Assert.AreEqual(DrawingColor.Green.ToArgb(), result.GetPixel(0, 0).ToArgb());
    }
    #endregion

    #region ConversionsRejectInvalidInputs
    /// <summary>
    ///     Reports null, disposed and unsupported inputs explicitly.
    /// </summary>
    [TestMethod]
    public void ConversionsRejectInvalidInputs()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => BitmapExtensions.ToPix(null));
        Assert.ThrowsExactly<ArgumentNullException>(() => BitmapExtensions.ToBitmap(null));
        using var image = PixImage.Create(1, 1, 32);
        image.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(() => image.ToBitmap());
        using var bitmap = new Bitmap(1, 1, PixelFormat.Format16bppRgb565);
        Assert.ThrowsExactly<NotSupportedException>(() => bitmap.ToPix());
    }
    #endregion
}
