//
// HandwritingOptions.cs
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
///     Settings for handwriting detection and recognition.
/// </summary>
public sealed class HandwritingOptions
{
    #region Properties
    /// <summary>
    ///     Whether each zone, or the image when no zones are given, is a single line or can contain several lines.
    /// </summary>
    public HandwritingLineMode LineMode { get; set; } = HandwritingLineMode.AutoDetect;

    /// <summary>
    ///     The minimum recognition confidence (0 to 1) of a returned line.
    /// </summary>
    public float ConfidenceThreshold { get; set; } = 0.5f;

    /// <summary>
    ///     The minimum average probability (0 to 1) of a detected text region.
    /// </summary>
    public float BoxThreshold { get; set; } = 0.6f;

    /// <summary>
    ///     Controls how far detected regions are expanded before recognition.
    /// </summary>
    public float UnclipRatio { get; set; } = 1.5f;

    /// <summary>
    ///     The longest image side passed to the detection model; larger images are scaled down.
    /// </summary>
    public int MaxDetectionSide { get; set; } = 1536;

    /// <summary>
    ///     Used by the OCR workflow: a line that Tesseract reads with at least this mean word confidence (0 to 1)
    ///     is treated as printed text and is not returned as handwriting. Set to null to return every line.
    /// </summary>
    public float? PrintedTextConfidenceThreshold { get; set; } = 0.8f;
    #endregion

    #region Validate
    /// <summary>
    ///     Throws when a setting is outside its valid range.
    /// </summary>
    internal void Validate()
    {
        if (!Enum.IsDefined(typeof(HandwritingLineMode), LineMode))
            throw new ArgumentOutOfRangeException(nameof(LineMode));

        if (ConfidenceThreshold is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(ConfidenceThreshold));

        if (BoxThreshold is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(BoxThreshold));

        if (UnclipRatio is < 0 or > 10)
            throw new ArgumentOutOfRangeException(nameof(UnclipRatio));

        if (MaxDetectionSide < 32)
            throw new ArgumentOutOfRangeException(nameof(MaxDetectionSide));

        if (PrintedTextConfidenceThreshold is { } threshold && threshold is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(PrintedTextConfidenceThreshold));
    }
    #endregion
}