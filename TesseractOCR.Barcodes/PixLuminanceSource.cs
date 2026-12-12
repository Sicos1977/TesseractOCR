//
// PixLuminanceSource.cs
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
using TesseractOCR.Pix;
using ZXing;
using ZXing.Common;

namespace TesseractOCR.Barcodes;

/// <summary>
///     Provides an 8-bit grayscale luminance source for barcode decoding.
/// </summary>
/// <remarks>
///     Converts the image to grayscale as needed, removing alpha and colormap data.
/// </remarks>
public sealed class PixLuminanceSource : BaseLuminanceSource
{
    #region Constructors
    /// <summary>
    ///     Initializes a new instance of the <see cref="PixLuminanceSource"/> class from an image.
    /// </summary>
    /// <param name="image">The image containing the pixel values.</param>
    public PixLuminanceSource(Image image) : this(image, ReadLuminances(image))
    {
    }

    private PixLuminanceSource(Image image, byte[] luminances) : base(luminances, image.Width, image.Height)
    {
    }

    private PixLuminanceSource(byte[] luminances, int width, int height) : base(luminances, width, height)
    {
    }
    #endregion

    #region CreateLuminanceSource
    /// <summary>
    ///     Creates a luminance source from the specified luminance data.
    /// </summary>
    /// <param name="newLuminances">The luminance values for the image pixels.</param>
    /// <param name="width">The image width in pixels.</param>
    /// <param name="height">The image height in pixels.</param>
    /// <returns>A luminance source containing the specified image data.</returns>
    protected override LuminanceSource CreateLuminanceSource(byte[] newLuminances, int width, int height)
    {
        return new PixLuminanceSource(newLuminances, width, height);
    }
    #endregion

    #region ReadLuminances
    /// <summary>
    ///     Reads the luminance values from an image.
    /// </summary>
    /// <param name="image">The image to read.</param>
    /// <returns>A byte array containing one luminance value per pixel.</returns>
    /// <exception cref="ArgumentNullException">The <paramref name="image"/> parameter is <see langword="null"/>.</exception>
    private static unsafe byte[] ReadLuminances(Image image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        Image? converted = null;
        var source = image;
        try
        {
            if (source.Depth == 32)
            {
                converted = source.RemoveAlpha();
                source = converted;
            }

            if (source.Depth != 8 || source.Colormap != null)
            {
                var grayscale = source.ConvertToGray();
                converted?.Dispose();
                converted = grayscale;
                source = grayscale;
            }

            var luminances = new byte[checked(source.Width * source.Height)];
            var data = source.GetData();
            var wordsPerLine = data.WordsPerLine;
            var pixels = (uint*)data.PixData;
            for (var y = 0; y < source.Height; y++)
            {
                var destinationOffset = y * source.Width;
                var sourceOffset = y * wordsPerLine * sizeof(uint);
                for (var x = 0; x < source.Width; x++)
                    luminances[destinationOffset + x] = (byte)Data.GetDataByte(pixels, sourceOffset + x);
            }

            return luminances;
        }
        finally
        {
            converted?.Dispose();
        }
    }
    #endregion
}