//
// CanvasAlignment.cs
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

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Specifies the anchor for placing an image on its paper canvas.
/// </summary>
public enum CanvasAlignment
{
    /// <summary>
    ///     Aligns the image to the top-left corner.
    /// </summary>
    TopLeft,

    /// <summary>
    ///     Centers the image along the top edge.
    /// </summary>
    TopCenter,

    /// <summary>
    ///     Aligns the image to the top-right corner.
    /// </summary>
    TopRight,

    /// <summary>
    ///     Centers the image along the left edge.
    /// </summary>
    MiddleLeft,

    /// <summary>
    ///     Centers the image horizontally and vertically.
    /// </summary>
    Center,

    /// <summary>
    ///     Centers the image along the right edge.
    /// </summary>
    MiddleRight,

    /// <summary>
    ///     Aligns the image to the bottom-left corner.
    /// </summary>
    BottomLeft,

    /// <summary>
    ///     Centers the image along the bottom edge.
    /// </summary>
    BottomCenter,

    /// <summary>
    ///     Aligns the image to the bottom-right corner.
    /// </summary>
    BottomRight
}