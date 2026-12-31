//
// CheckBoxOptions.cs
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

namespace TesseractOCR.CheckBoxes;

/// <summary>
///     Configures checkbox detection and hOCR representation.
/// </summary>
public sealed class CheckBoxOptions
{
    #region Properties
    /// <summary>
    ///     Minimum model confidence, from zero to one. Defaults to 0.3.
    /// </summary>
    public float ConfidenceThreshold { get; set; } = 0.3f;

    /// <summary>
    ///     Intersection-over-union threshold for merging overlapping detections. Defaults to 0.45.
    /// </summary>
    public float NmsThreshold { get; set; } = 0.45f;

    /// <summary>
    ///     Representation written into hOCR. Defaults to true and false.
    /// </summary>
    public CheckBoxValueFormat ValueFormat { get; set; } = CheckBoxValueFormat.Boolean;

    /// <summary>
    ///     Image resolution passed to the OCR engine. SkiaSharp bitmaps carry no DPI; zero (the default) means unknown.
    /// </summary>
    public int Dpi { get; set; }
    #endregion

    #region Validate
    /// <summary>
    ///     Validates the configured thresholds and output format.
    /// </summary>
    internal void Validate()
    {
        if (float.IsNaN(ConfidenceThreshold) || ConfidenceThreshold < 0 || ConfidenceThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(ConfidenceThreshold));

        if (float.IsNaN(NmsThreshold) || NmsThreshold < 0 || NmsThreshold > 1)
            throw new ArgumentOutOfRangeException(nameof(NmsThreshold));

        if (ValueFormat != CheckBoxValueFormat.Boolean && ValueFormat != CheckBoxValueFormat.Numeric)
            throw new ArgumentOutOfRangeException(nameof(ValueFormat));

        if (Dpi < 0)
            throw new ArgumentOutOfRangeException(nameof(Dpi));
    }
    #endregion
}