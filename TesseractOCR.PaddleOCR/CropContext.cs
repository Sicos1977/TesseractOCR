//
// CropContext.cs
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
// Adapted from RapidOcrNet by BobLd and RapidOCR contributors; namespace and
// model path changes. See NOTICE.txt for upstream attribution.
//
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Geometry bookkeeping recorded while cropping a detection quad out of the source image.
///     Used to map word-box rectangles in recognized-image coords back to original source coords.
/// </summary>
internal readonly struct CropContext
{
    #region Fields
    /// <summary>
    ///     The left offset of the crop in the source image.
    /// </summary>
    public readonly int Left;

    /// <summary>
    ///     The top offset of the crop in the source image.
    /// </summary>
    public readonly int Top;

    /// <summary>
    ///     Width of the rectified strip (partImg) before any 90° pre-rotation.
    /// </summary>
    public readonly int PartImgWidth;

    /// <summary>
    ///     Height of the rectified strip (partImg) before any 90° pre-rotation.
    /// </summary>
    public readonly int PartImgHeight;

    /// <summary>
    ///     Forward perspective matrix mapping imgCrop coords → partImg coords.
    /// </summary>
    public readonly SKMatrix PerspectiveMatrix;

    /// <summary>
    ///     Whether a perspective transform was applied to the crop.
    /// </summary>
    public readonly bool HasPerspective;

    /// <summary>
    ///     True if a 90° CW rotation was applied to partImg before recognition.
    /// </summary>
    public readonly bool Rotated90;
    #endregion

    #region Constructor
    /// <summary>
    ///     Initializes the geometry used to map crop coordinates back to the source image.
    /// </summary>
    public CropContext(int left, int top, int partImgWidth, int partImgHeight,
        SKMatrix perspectiveMatrix, bool hasPerspective, bool rotated90)
    {
        Left = left;
        Top = top;
        PartImgWidth = partImgWidth;
        PartImgHeight = partImgHeight;
        PerspectiveMatrix = perspectiveMatrix;
        HasPerspective = hasPerspective;
        Rotated90 = rotated90;
    }
    #endregion
}