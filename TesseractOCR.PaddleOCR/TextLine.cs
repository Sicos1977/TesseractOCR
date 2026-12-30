//
// TextLine.cs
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
///     Contains the recognized characters and timing for a text line.
/// </summary>
public sealed class TextLine
{
    #region Properties
    /// <summary>
    ///     Gets the recognized characters.
    /// </summary>
    public IReadOnlyList<string>? Chars { get; init; }

    /// <summary>
    ///     Gets the confidence scores for the recognized characters.
    /// </summary>
    public IReadOnlyList<float>? CharScores { get; init; }

    /// <summary>
    ///     Gets the recognition column for each character.
    /// </summary>
    public IReadOnlyList<int>? CharColumns { get; init; }

    /// <summary>
    ///     Raw CTC time dimension (number of timesteps the recognizer emitted).
    /// </summary>
    public int ColCount { get; init; }

    /// <summary>
    ///     Effective time-column count for the actual (non-padded) portion of this crop,
    ///     computed as <c>ColCount * wh_ratio / max_wh_ratio</c>. Used by <see cref="CalRecBoxes" />
    ///     to map CTC column indices to pixel positions when batched with right-padding.
    ///     Defaults to <see cref="ColCount" />.
    /// </summary>
    public float LineTxtLen { get; internal set; }

    /// <summary>
    ///     Wall-clock milliseconds spent recognizing this crop.
    /// </summary>
    /// <remarks>
    ///     Wall clock, not work done: with
    ///     <see cref="RapidOcrOptions.RecMaxDegreeOfParallelism" /> above 1 this includes whatever
    ///     the crop spent sharing the intra-op thread pool with the others in flight, so it grows
    ///     roughly with the degree of parallelism even as the page as a whole gets faster. Summing
    ///     it across crops therefore overstates the page; only <see cref="OcrResult.DetectTime" />
    ///     stays comparable between the serial and parallel paths.
    /// </remarks>
    public float Time { get; internal set; }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the recognized line.
    /// </summary>
    public override string ToString()
    {
        if (Chars is null || CharScores is null) return "TextLine[No Data]";

        return $"TextLine[Text({string.Concat(Chars)}),CharScores({string.Join(",", CharScores)}),Time({Time}ms)]";
    }
    #endregion
}