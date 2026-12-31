//
// IHocrRecognitionResult.cs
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

using System.Collections.Generic;

namespace TesseractOCR.HOCR;

/// <summary>Describes a recognition result that can be converted to hOCR.</summary>
public interface IHocrRecognitionResult
{
    /// <summary>
    ///     Gets the name of the recognition engine.
    /// </summary>
    string OcrSystem { get; }

    /// <summary>
    ///     Gets the recognized lines in reading order.
    /// </summary>
    IReadOnlyList<IHocrRecognitionLine> Lines { get; }
}

/// <summary>Describes a recognized text line.</summary>
public interface IHocrRecognitionLine
{
    /// <summary>
    ///     Gets the recognized line text.
    /// </summary>
    string Text { get; }

    /// <summary>
    ///     Gets its axis-aligned pixel bounds, or null when unavailable.
    /// </summary>
    IHocrRectangle? Bounds { get; }

    /// <summary>
    ///     Gets its words in reading order, or null when word boxes are unavailable.
    /// </summary>
    IReadOnlyList<IHocrRecognitionWord>? Words { get; }
}

/// <summary>Describes a recognized word.</summary>
public interface IHocrRecognitionWord
{
    /// <summary>
    ///     Gets the recognized word text.
    /// </summary>
    string Text { get; }

    /// <summary>
    ///     Gets its axis-aligned pixel bounds, or null when unavailable.
    /// </summary>
    IHocrRectangle? Bounds { get; }

    /// <summary>
    ///     Gets its recognition confidence, from 0 to 1.
    /// </summary>
    float Score { get; }
}

/// <summary>
///     Describes an axis-aligned rectangle in image pixel coordinates.
/// </summary>
public interface IHocrRectangle
{
    /// <summary>
    ///     Gets the left coordinate.
    /// </summary>
    int Left { get; }

    /// <summary>
    ///     Gets the top coordinate.
    /// </summary>
    int Top { get; }

    /// <summary>
    ///     Gets the right coordinate.
    /// </summary>
    int Right { get; }

    /// <summary>
    ///     Gets the bottom coordinate.
    /// </summary>
    int Bottom { get; }
}