//
// HocrWord.cs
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

/// <summary>
///     A recognized word (ocrx_word).
/// </summary>
public sealed class HocrWord : HocrElement
{
    #region Fields
    /// <summary>
    ///     The word text.
    /// </summary>
    private readonly string _text;
    #endregion

    #region Properties
    /// <inheritdoc />
    // ReSharper disable once ConvertToAutoProperty
    public override string Text => _text;

    /// <summary>
    ///     The kind of information, derived from the data attributes of the word.
    /// </summary>
    public HocrWordKind Kind => Attributes.ContainsKey("data-barcode-format") ? HocrWordKind.Barcode
        : Attributes.ContainsKey("data-checkbox-checked") ? HocrWordKind.CheckBox
        : HocrWordKind.Text;

    /// <summary>
    ///     The confidence from 0 to 100 (x_wconf), or null.
    /// </summary>
    public float? Confidence { get; internal set; }

    /// <summary>
    ///     The language, inherited from the paragraph when the word does not specify one.
    /// </summary>
    public string? Language { get; internal set; }

    /// <summary>
    ///     The writing direction, inherited from the paragraph when the word does not specify one.
    /// </summary>
    public HocrTextDirection Direction { get; internal set; }

    /// <summary>
    ///     The font name (requires hocr_font_info), or null.
    /// </summary>
    public string? FontName { get; internal set; }

    /// <summary>
    ///     The font size in points (requires hocr_font_info), or null.
    /// </summary>
    public int? FontSize { get; internal set; }

    /// <summary>
    ///     True when the word is bold.
    /// </summary>
    public bool IsBold { get; internal set; }

    /// <summary>
    ///     True when the word is italic.
    /// </summary>
    public bool IsItalic { get; internal set; }

    /// <summary>
    ///     True when the word is underlined.
    /// </summary>
    public bool IsUnderlined { get; internal set; }

    /// <summary>
    ///     The characters; empty unless hocr_char_boxes was enabled.
    /// </summary>
    public IReadOnlyList<HocrSymbol> Symbols { get; internal set; } = [];

    /// <summary>
    ///     The LSTM alternatives; empty unless lstm_choice_mode was set.
    /// </summary>
    public IReadOnlyList<HocrChoiceGroup> ChoiceGroups { get; internal set; } = [];
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a word.
    /// </summary>
    internal HocrWord(string text) => _text = text;
    #endregion
}