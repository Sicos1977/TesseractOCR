//
// Angle.cs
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
///     Describes a text-line orientation prediction.
/// </summary>
public sealed class Angle
{
    #region Properties
    /// <summary>
    ///     Gets the predicted orientation index, or a negative value when disabled.
    /// </summary>
    public int Index { get; internal set; }

    /// <summary>
    ///     Gets the confidence of the orientation prediction.
    /// </summary>
    public float Score { get; internal init; }

    /// <summary>
    ///     Gets the orientation classification time in milliseconds.
    /// </summary>
    public float Time { get; internal set; }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the prediction.
    /// </summary>
    public override string ToString()
    {
        var header = Index >= 0 ? "Angle" : "AngleDisabled";
        return $"{header}[Index({Index}), Score({Score}), Time({Time}ms)]";
    }
    #endregion
}