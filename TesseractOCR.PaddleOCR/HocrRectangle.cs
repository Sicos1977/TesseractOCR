//
// HocrRectangle.cs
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

using SkiaSharp;
using TesseractOCR.HOCR;

namespace TesseractOCR.PaddleOCR;

/// <summary>Adapts PaddleOCR polygon geometry to hOCR pixel bounds.</summary>
internal sealed class HocrRectangle : IHocrRectangle
{
    #region Properties
    /// <inheritdoc />
    public int Left { get; }
    /// <inheritdoc />
    public int Top { get; }
    /// <inheritdoc />
    public int Right { get; }
    /// <inheritdoc />
    public int Bottom { get; }
    #endregion

    #region Constructor
    /// <summary>Computes the axis-aligned bounds of a non-empty polygon.</summary>
    private HocrRectangle(IReadOnlyList<SKPointI> points)
    {
        Left = points.Min(point => point.X);
        Top = points.Min(point => point.Y);
        Right = points.Max(point => point.X);
        Bottom = points.Max(point => point.Y);
    }
    #endregion

    #region FromPoints
    /// <summary>
    ///     Returns bounds, or null when no polygon points are available.
    /// </summary>
    internal static IHocrRectangle? FromPoints(IReadOnlyList<SKPointI>? points) =>
        points is { Count: > 0 } ? new HocrRectangle(points) : null;
    #endregion
}