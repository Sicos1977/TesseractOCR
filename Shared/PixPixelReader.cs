//
// PixPixelReader.cs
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
using TesseractOCR.Pix;

namespace TesseractOCR.ImageConversion;

/// <summary>
///     Reads opaque RGB values consistently for the optional image conversion packages.
/// </summary>
internal sealed unsafe class PixPixelReader
{
    #region Fields
    private readonly Data _data;
    private readonly int _depth;
    private readonly uint[]? _palette;
    #endregion

    #region Constructor
    /// <summary>
    ///     Validates the source and snapshots its optional color map.
    /// </summary>
    internal PixPixelReader(Image image)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));
        if (image.IsDisposed)
            throw new ObjectDisposedException(nameof(image));

        _data = image.GetData();
        _depth = image.Depth;
        var colormap = image.Colormap;
        if (colormap == null)
            return;

        _palette = new uint[colormap.Count];
        for (var index = 0; index < _palette.Length; index++)
        {
            var color = colormap[index];
            _palette[index] = Data.EncodeAsRGBA(color.Red, color.Green, color.Blue, 0);
        }
    }
    #endregion

    #region Read
    /// <summary>
    ///     Expands packed palette or grayscale pixels to RGB and ignores the unused RGB low byte.
    /// </summary>
    internal uint Read(int x, int y)
    {
        var row = (uint*)_data.PixData + (long)y * _data.WordsPerLine;
        var value = _depth switch
        {
            1 => Data.GetDataBit(row, x),
            2 => Data.GetDataDIBit(row, x),
            4 => Data.GetDataQBit(row, x),
            8 => Data.GetDataByte(row, x),
            16 => Data.GetDataTwoByte(row, x),
            32 => row[x],
            _ => throw new NotSupportedException($"The {_depth}-bit Pix format is not supported.")
        };
        if (_palette != null)
            return _palette[value];
        if (_depth == 32)
            return value & 0xffffff00u;

        var gray = (byte)(_depth switch
        {
            1 => value == 0 ? 255u : 0u,
            16 => value >> 8,
            _ => value * 255 / ((1u << _depth) - 1)
        });
        return Data.EncodeAsRGBA(gray, gray, gray, 0);
    }
    #endregion
}
