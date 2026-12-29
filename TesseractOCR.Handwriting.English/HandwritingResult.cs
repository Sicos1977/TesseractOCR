//
// HandwritingResult.cs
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

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     A recognized line of handwriting and its zone on the source image.
/// </summary>
public sealed class HandwritingResult
{
    #region Properties
    /// <summary>
    ///     The recognized text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     The mean character confidence, from 0 to 1.
    /// </summary>
    public float Confidence { get; }

    /// <summary>
    ///     The zone of the text in source-image pixels.
    /// </summary>
    public Rect BoundingBox { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a handwriting result.
    /// </summary>
    public HandwritingResult(string text, float confidence, Rect boundingBox)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));

        if (!(confidence >= 0 && confidence <= 1))
            throw new ArgumentOutOfRangeException(nameof(confidence));

        Confidence = confidence;
        BoundingBox = boundingBox;
    }
    #endregion
}