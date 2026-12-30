//
// TextBlock.cs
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

using System.Globalization;
using System.Text;
using SkiaSharp;

using TesseractOCR.HOCR;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Contains recognized text and the geometry and timing of its detected block.
/// </summary>
public sealed class TextBlock : ITextBox, IHocrRecognitionLine
{
    #region Properties
    /// <inheritdoc />
    IHocrRectangle? IHocrRecognitionLine.Bounds => HocrRectangle.FromPoints(BoxPoints);

    /// <inheritdoc />
    IReadOnlyList<IHocrRecognitionWord>? IHocrRecognitionLine.Words => WordResults;

    /// <summary>
    ///     Gets the recognized text.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    ///     Gets the vertices of the text block.
    /// </summary>
    public required IReadOnlyList<SKPointI> BoxPoints { get; init; }

    /// <summary>
    ///     Gets the text detection confidence.
    /// </summary>
    public float BoxScore { get; init; }

    /// <summary>
    ///     Gets the predicted orientation index.
    /// </summary>
    public int AngleIndex { get; init; }

    /// <summary>
    ///     Gets the orientation prediction confidence.
    /// </summary>
    public float AngleScore { get; init; }

    /// <summary>
    ///     Gets the orientation classification time in milliseconds.
    /// </summary>
    public float AngleTime { get; init; }

    /// <summary>
    ///     Gets the recognized characters.
    /// </summary>
    public required IReadOnlyList<string>? Chars { get; init; }

    /// <summary>
    ///     Gets the confidence scores for the recognized characters.
    /// </summary>
    public required IReadOnlyList<float>? CharScores { get; init; }

    /// <summary>
    ///     Gets the optional word-level results.
    /// </summary>
    public IReadOnlyList<WordBox>? WordResults { get; init; }

    /// <summary>
    ///     Wall-clock milliseconds spent recognizing this block's text line. Inflated by
    ///     concurrency — see <see cref="TextLine.Time" />, which it is taken from.
    /// </summary>
    public float CrnnTime { get; init; }

    /// <summary>
    ///     <see cref="AngleTime" /> plus <see cref="CrnnTime" />, so it carries the same caveat:
    ///     under <see cref="RapidOcrOptions.RecMaxDegreeOfParallelism" /> above 1 these are
    ///     overlapping wall-clock spans, and adding them up across blocks does not give the time
    ///     the page took.
    /// </summary>
    public float BlockTime { get; init; }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the text block.
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine("├─TextBlock");
        var textBox =
            $"│   ├──TextBox[score({BoxScore}),[x: {BoxPoints[0].X}, y: {BoxPoints[0].Y}], [x: {BoxPoints[1].X}, y: {BoxPoints[1].Y}], [x: {BoxPoints[2].X}, y: {BoxPoints[2].Y}], [x: {BoxPoints[3].X}, y: {BoxPoints[3].Y}]]";
        sb.AppendLine(textBox);
        var header = AngleIndex >= 0 ? "Angle" : "AngleDisabled";
        var angle = $"│   ├──{header}[Index({AngleIndex}), Score({AngleScore}), Time({AngleTime}ms)]";
        sb.AppendLine(angle);

        var textLine = $"│   ├──TextLine[Text({Text}),CharScores({string.Join(",", CharScores ?? [])}),Time({CrnnTime}ms)]";
        sb.AppendLine(textLine);
        sb.AppendLine(CultureInfo.InvariantCulture, $"│   └──BlockTime({BlockTime}ms)");
        return sb.ToString();
    }
    #endregion
}