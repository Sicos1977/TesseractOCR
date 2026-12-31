//
// HocrInjectionWord.cs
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

namespace TesseractOCR.HOCR;

/// <summary>
///     A word to add to an existing hOCR document with <see cref="HocrInjector" />.
/// </summary>
public sealed class HocrInjectionWord
{
    #region Properties
    /// <summary>
    ///     The word text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     The left coordinate in image pixels.
    /// </summary>
    public int Left { get; }

    /// <summary>
    ///     The top coordinate in image pixels.
    /// </summary>
    public int Top { get; }

    /// <summary>
    ///     The right coordinate in image pixels.
    /// </summary>
    public int Right { get; }

    /// <summary>
    ///     The bottom coordinate in image pixels.
    /// </summary>
    public int Bottom { get; }

    /// <summary>
    ///     The confidence from 0 to 100.
    /// </summary>
    public int Confidence { get; }

    /// <summary>
    ///     Additional attributes for the word element, for example <c>data-barcode-format</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Attributes { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a word to inject.
    /// </summary>
    public HocrInjectionWord(string text, int left, int top, int right, int bottom, int confidence, IReadOnlyDictionary<string, string>? attributes = null)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
        Confidence = confidence;
        Attributes = attributes;
    }
    #endregion
}