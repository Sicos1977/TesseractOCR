//
// TextBox.cs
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
///     Describes a detected text region.
/// </summary>
public sealed class TextBox : IBoxPoints
{
    #region Properties
    /// <summary>
    ///     Gets the vertices of the detected region.
    /// </summary>
    public required IReadOnlyList<SKPointI> BoxPoints { get; init; }

    /// <summary>
    ///     Gets the detection confidence score.
    /// </summary>
    public float Score { get; init; }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the detected region.
    /// </summary>
    public override string ToString()
    {
        return $"TextBox[score({Score}),[x: {BoxPoints[0].X}, y: {BoxPoints[0].Y}], [x: {BoxPoints[1].X}, y: {BoxPoints[1].Y}], [x: {BoxPoints[2].X}, y: {BoxPoints[2].Y}], [x: {BoxPoints[3].X}, y: {BoxPoints[3].Y}]]";
    }
    #endregion
}