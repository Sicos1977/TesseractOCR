//
// HocrRect.cs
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

namespace TesseractOCR.HOCR;

/// <summary>
///     A rectangle in image pixels, with an exclusive bottom-right corner.
/// </summary>
public readonly struct HocrRect : IEquatable<HocrRect>
{
    #region Fields
    /// <summary>An empty rectangle.</summary>
    public static readonly HocrRect Empty = new();
    #endregion

    #region Properties
    /// <summary>The left coordinate.</summary>
    public int X1 { get; }
    /// <summary>The top coordinate.</summary>
    public int Y1 { get; }
    /// <summary>The exclusive right coordinate.</summary>
    public int X2 => X1 + Width;
    /// <summary>The exclusive bottom coordinate.</summary>
    public int Y2 => Y1 + Height;
    /// <summary>The width.</summary>
    public int Width { get; }
    /// <summary>The height.</summary>
    public int Height { get; }
    #endregion

    #region Constructor
    /// <summary>Creates a rectangle from its position and dimensions.</summary>
    public HocrRect(int x, int y, int width, int height)
    {
        X1 = x;
        Y1 = y;
        Width = width;
        Height = height;
    }
    #endregion

    #region FromCoords
    /// <summary>Creates a rectangle from its top-left and exclusive bottom-right coordinates.</summary>
    public static HocrRect FromCoords(int x1, int y1, int x2, int y2) => new(x1, y1, x2 - x1, y2 - y1);
    #endregion

    #region Equals
    /// <summary>Determines whether two rectangles have the same coordinates.</summary>
    public bool Equals(HocrRect other) => X1 == other.X1 && Y1 == other.Y1 && Width == other.Width && Height == other.Height;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is HocrRect other && Equals(other);
    #endregion

    #region GetHashCode
    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = X1;
            hash = (hash * 397) ^ Y1;
            hash = (hash * 397) ^ Width;
            return (hash * 397) ^ Height;
        }
    }
    #endregion

    #region Operators
    /// <summary>Returns whether the rectangles are equal.</summary>
    public static bool operator ==(HocrRect left, HocrRect right) => left.Equals(right);
    /// <summary>Returns whether the rectangles are different.</summary>
    public static bool operator !=(HocrRect left, HocrRect right) => !left.Equals(right);
    #endregion

    #region ToString
    /// <inheritdoc />
    public override string ToString() => $"[Rect X={X1}, Y={Y1}, Width={Width}, Height={Height}]";
    #endregion
}