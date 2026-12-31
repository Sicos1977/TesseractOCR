//
// BarcodeExtensions.cs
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
using Microsoft.Extensions.Logging;
using SkiaSharp;
using TesseractOCR.HOCR;
using BarcodeFormat = ZXingCpp.BarcodeFormat;
using BarcodeFormats = ZXingCpp.BarcodeFormats;
using BarcodeReader = ZXingCpp.BarcodeReader;
using ImageFormat = ZXingCpp.ImageFormat;
using Position = ZXingCpp.Position;
using TextMode = ZXingCpp.TextMode;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Barcode reading and masking extensions for SkiaSharp bitmaps.
/// </summary>
public static class BarcodeExtensions
{
    #region ReadBarcodes
    /// <summary>
    ///     Decodes all supported barcodes found in an image.
    /// </summary>
    /// <param name="image">The image to scan.</param>
    /// <param name="formats">The barcode formats to detect.</param>
    /// <param name="tryHarder">Whether barcode detection should use the more thorough detection strategy.</param>
    /// <param name="logger">The optional logger used to report decoding progress and errors.</param>
    /// <returns>The decoded barcodes and their estimated bounds.</returns>
    /// <remarks>ZXingCpp rotation retries may return bounds in rotated coordinates; see the package README.</remarks>
    /// <exception cref="ArgumentNullException">The <paramref name="image"/> parameter is null.</exception>
    public static IReadOnlyList<BarcodeResult> ReadBarcodes(this SKBitmap image, IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, ILogger? logger = null)
    {
        return image.ReadBarcodes(new BarcodeReadOptions { TryHarder = tryHarder }, formats, logger);
    }

    /// <summary>
    ///     Decodes barcodes using the specified decoding options and optional format filter.
    /// </summary>
    /// <typeparam name="TOptions">The barcode options type, inferred from the options argument.</typeparam>
    /// <param name="image">The image to scan.</param>
    /// <param name="options">The decoding options; cannot be null.</param>
    /// <param name="formats">The formats to detect, or null for ZXingCpp's default formats.</param>
    /// <param name="logger">The optional logger used to report decoding progress and errors.</param>
    /// <returns>The decoded barcodes and their estimated bounds.</returns>
    /// <exception cref="ArgumentNullException">The image or options parameter is null.</exception>
    /// <remarks>ZXingCpp rotation retries may return bounds in rotated coordinates. Pure symbols have no bounds; see the package README.</remarks>
    public static IReadOnlyList<BarcodeResult> ReadBarcodes<TOptions>(this SKBitmap image, TOptions options, IEnumerable<BarcodeFormat>? formats, ILogger? logger = null) where TOptions : BarcodeReadOptions
    {
        return ReadBarcodesCore(image, options, formats, logger, null);
    }

    /// <summary>Decodes using an optional caller-owned reader.</summary>
    internal static IReadOnlyList<BarcodeResult> ReadBarcodesCore(SKBitmap image, BarcodeReadOptions options, IEnumerable<BarcodeFormat>? formats, ILogger? logger, BarcodeReader? sharedReader)
    {
        BitmapLuminanceSource.Validate(image);

        if (options == null)
            throw new ArgumentNullException(nameof(options));

        logger?.LogDebug("Starting barcode decoding for a '{Width}'x'{Height}' image.", image.Width, image.Height);

        try
        {
            var luminanceSource = new BitmapLuminanceSource(image);
            using var ownedReader = sharedReader == null ? CreateReader(options, formats) : null;
            var reader = sharedReader ?? ownedReader!;
            var decoded = reader.Read(luminanceSource.Matrix,
                luminanceSource.Width,
                luminanceSource.Height,
                ImageFormat.Lum,
                luminanceSource.Width,
                1);

            if (decoded == null || decoded.Length == 0)
            {
                logger?.LogDebug("No barcodes were found.");
                return [];
            }

            var results = new List<BarcodeResult>();
            try
            {
                foreach (var result in decoded)
                {
                    if (!string.IsNullOrEmpty(result.Text))
                        results.Add(new BarcodeResult(result.Text,
                            result.Format,
                            options.PureBarcode ? HocrRect.Empty : GetBounds(result.Position, luminanceSource)));
                }
            }
            finally
            {
                foreach (var result in decoded)
                    result.Dispose();
            }

            logger?.LogInformation("Detected '{BarcodeCount}' barcode(s).", results.Count);

            return results;
        }
        catch (Exception exception)
        {
            logger?.LogError(exception, "Barcode decoding failed for a '{Width}'x'{Height}' image.", image.Width, image.Height);
            throw;
        }
    }
    #endregion

    #region CreateReader
    /// <summary>Creates a configured native reader owned by the caller.</summary>
    internal static BarcodeReader CreateReader(BarcodeReadOptions options, IEnumerable<BarcodeFormat>? formats)
    {
        var reader = new BarcodeReader();
        try
        {
            reader.TryHarder = options.TryHarder;
            reader.TryRotate = options.AutoRotate;
            reader.TryInvert = false;
            reader.TryDownscale = options.TryHarder;
            reader.IsPure = options.PureBarcode;
            reader.ValidateOptionalChecksum = options.AssumeMSICheckDigit;
            reader.TextMode = options.AssumeGS1 ? TextMode.HRI : TextMode.Plain;
            reader.Formats = formats == null ? BarcodeFormat.AllReadable : new BarcodeFormats(formats.Distinct().ToArray());
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }
    #endregion

    #region MaskBarcodes
    /// <summary>
    ///     Returns an independent image copy with each barcode region painted white.
    /// </summary>
    public static SKBitmap MaskBarcodes(this SKBitmap image, IEnumerable<BarcodeResult> barcodes)
    {
        BitmapLuminanceSource.Validate(image);
        if (barcodes == null)
            throw new ArgumentNullException(nameof(barcodes));

        var regions = barcodes.Select(barcode => barcode?.BoundingBox ?? throw new ArgumentException("A barcode collection cannot contain null entries.", nameof(barcodes)))
            .Where(region => region is { Width: > 0, Height: > 0 })
            .ToArray();

        var copy = image.Copy() ?? throw new InvalidOperationException("SkiaSharp could not copy the bitmap.");

        try
        {
            foreach (var region in regions)
                PaintWhite(copy, region);

            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }
    #endregion

    #region GetBounds
    /// <summary>
    ///     Gets the rectangular bounds of the specified result points.
    /// </summary>
    /// <param name="position">The ZXingCpp barcode position used to calculate the bounds.</param>
    /// <param name="source">The luminance source used to refine the vertical bounds.</param>
    /// <returns>The rectangle enclosing the points, or <see cref="HocrRect.Empty"/> if no points are specified.</returns>
    private static HocrRect GetBounds(Position position, BitmapLuminanceSource source)
    {
        var points = new[] { position.TopLeft, position.TopRight, position.BottomRight, position.BottomLeft };
        if (points.All(point => point.X == 0 && point.Y == 0))
            return HocrRect.Empty;

        var minX = points.Min(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxX = points.Max(point => point.X);
        var maxY = points.Max(point => point.Y);
        var x1 = minX;
        var y1 = minY;
        var x2 = Math.Max(x1 + 1, maxX + 1);
        var y2 = Math.Max(y1 + 1, maxY + 1);

        if (y2 - y1 > 2 || !TryGetVerticalBounds(source,
                x1,
                x2,
                (int)Math.Round(((double)minY + maxY) / 2),
                out var barcodeY1,
                out var barcodeY2)) return HocrRect.FromCoords(x1, y1, x2, y2);
        y1 = barcodeY1;
        y2 = barcodeY2;

        return HocrRect.FromCoords(x1, y1, x2, y2);
    }
    #endregion

    #region TryGetVerticalBounds
    /// <summary>
    ///     Finds the vertical bounds of the active row group nearest the specified center within a horizontal range.
    /// </summary>
    /// <param name="source">The luminance source to scan.</param>
    /// <param name="x1">The inclusive left edge of the horizontal range.</param>
    /// <param name="x2">The exclusive right edge of the horizontal range.</param>
    /// <param name="centerY">The row used to select the nearest active row group.</param>
    /// <param name="y1">Receives the inclusive top edge of the vertical bounds, or 0 if no bounds are found.</param>
    /// <param name="y2">Receives the exclusive bottom edge of the vertical bounds, or 0 if no bounds are found.</param>
    /// <returns>true if vertical bounds are found; otherwise, false.</returns>
    private static bool TryGetVerticalBounds(BitmapLuminanceSource source, int x1, int x2, int centerY, out int y1, out int y2)
    {
        x1 = Math.Max(0, x1);
        x2 = Math.Min(source.Width, x2);
        if (x2 <= x1)
        {
            y1 = y2 = 0;
            return false;
        }

        var minimumDarkPixels = Math.Max(1, (x2 - x1) / 20);
        var luminances = source.Matrix;
        var activeRows = new bool[source.Height];
        for (var y = 0; y < source.Height; y++)
        {
            var darkPixels = 0;
            var rowOffset = y * source.Width;
            for (var x = x1; x < x2; x++)
            {
                if (luminances[rowOffset + x] < 128)
                    darkPixels++;
            }
            activeRows[y] = darkPixels >= minimumDarkPixels;
        }

        var nearest = -1;
        var distance = int.MaxValue;
        for (var y = 0; y < activeRows.Length; y++)
        {
            if (!activeRows[y])
                continue;
            var currentDistance = Math.Abs(y - centerY);
            if (currentDistance < distance)
            {
                nearest = y;
                distance = currentDistance;
            }
        }

        if (nearest < 0)
        {
            y1 = y2 = 0;
            return false;
        }

        var top = nearest;
        var bottom = nearest;
        while (top > 0 && activeRows[top - 1])
            top--;
        while (bottom + 1 < activeRows.Length && activeRows[bottom + 1])
            bottom++;
        y1 = Math.Max(0, top - 1);
        y2 = Math.Min(source.Height, bottom + 2);
        return y2 > y1;
    }
    #endregion

    #region PaintWhite
    /// <summary>
    ///     Sets the pixels in the specified image region to white.
    /// </summary>
    /// <param name="image">The image to modify.</param>
    /// <param name="region">The rectangular region to set to white, clipped to the image bounds.</param>
    private static void PaintWhite(SKBitmap image, HocrRect region)
    {
        var x1 = Math.Max(0, region.X1);
        var y1 = Math.Max(0, region.Y1);
        var x2 = (int)Math.Min(image.Width, Math.Max(region.X1, (long)region.X1 + region.Width));
        var y2 = (int)Math.Min(image.Height, Math.Max(region.Y1, (long)region.Y1 + region.Height));

        if (x1 < x2 && y1 < y2)
            image.Erase(SKColors.White, new SKRectI(x1, y1, x2, y2));
    }
    #endregion
}