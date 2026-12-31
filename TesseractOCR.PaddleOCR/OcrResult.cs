//
// OcrResult.cs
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

using TesseractOCR.HOCR;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Contains the text blocks and timings produced by an OCR operation.
/// </summary>
public sealed class OcrResult : IHocrRecognitionResult
{
    #region Properties
    /// <inheritdoc />
    string IHocrRecognitionResult.OcrSystem => "PaddleOCR";

    /// <inheritdoc />
    IReadOnlyList<IHocrRecognitionLine> IHocrRecognitionResult.Lines => TextBlocks;

    /// <summary>
    ///     Gets the detected and recognized text blocks.
    /// </summary>
    public required IReadOnlyList<TextBlock> TextBlocks { get; init; }

    /// <summary>
    ///     Gets the text detection time in milliseconds.
    /// </summary>
    public float DbNetTime { get; init; }

    /// <summary>
    ///     Gets the overall OCR operation time in milliseconds.
    /// </summary>
    public float DetectTime { get; init; }

    /// <summary>
    ///     Gets the combined recognized text.
    /// </summary>
    public required string StrRes { get; init; }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the OCR result.
    /// </summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine("OcrResult");
        foreach (var x in TextBlocks) sb.Append(x);

        sb.AppendLine(CultureInfo.InvariantCulture, $"├─DbNetTime({DbNetTime}ms)");
        sb.AppendLine(CultureInfo.InvariantCulture, $"├─DetectTime({DetectTime}ms)");
        sb.AppendLine($"└─StrRes({StrRes})");
        return sb.ToString();
    }
    #endregion
}