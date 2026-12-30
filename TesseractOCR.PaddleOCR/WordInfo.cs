//
// WordInfo.cs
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
namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Stores decoded words and their recognition metadata.
/// </summary>
internal sealed class WordInfo
{
    #region Properties
    /// <summary>
    ///     Gets the character sequences grouped by word.
    /// </summary>
    public List<List<string>> Words { get; } = [];

    /// <summary>
    ///     Gets the recognition columns grouped by word.
    /// </summary>
    public List<List<int>> WordColumns { get; } = [];

    /// <summary>
    ///     Gets the type of each decoded word.
    /// </summary>
    public List<WordType> WordTypes { get; } = [];

    /// <summary>
    ///     Gets the character confidence scores.
    /// </summary>
    public List<float> Confidences { get; } = [];

    /// <summary>
    ///     Effective total column count (CTC time dimension), used for column→pixel mapping.
    /// </summary>
    public float LineTextLength { get; internal set; }
    #endregion
}