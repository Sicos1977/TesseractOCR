//
// CheckBoxResult.cs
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
using TesseractOCR.HOCR;

namespace TesseractOCR.CheckBoxes;

/// <summary>
    ///     Specifies how checkbox values are written to hOCR.
    /// </summary>
public enum CheckBoxValueFormat
{
    /// <summary>
    ///     Use true and false.
    /// </summary>
    Boolean,

    /// <summary>
    ///     Use 1 and 0.
    /// </summary>
    Numeric
}

/// <summary>
///     Represents a detected checkbox in source-image coordinates.
/// </summary>
public sealed class CheckBoxResult
{
    #region Properties
    /// <summary>
    ///     Whether the checkbox is checked.
    /// </summary>
    public bool IsChecked { get; }

    /// <summary>
    ///     The model confidence, between zero and one.
    /// </summary>
    public float Confidence { get; }

    /// <summary>
    ///     The checkbox bounds in source-image pixels.
    /// </summary>
    public HocrRect BoundingBox { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a checkbox result.
    /// </summary>
    public CheckBoxResult(bool isChecked, float confidence, HocrRect boundingBox)
    {
        if (float.IsNaN(confidence) || confidence < 0 || confidence > 1)
            throw new ArgumentOutOfRangeException(nameof(confidence));
        
        if (boundingBox.Width <= 0 || boundingBox.Height <= 0)
            throw new ArgumentException("The checkbox bounds must have positive dimensions.", nameof(boundingBox));

        IsChecked = isChecked;
        Confidence = confidence;
        BoundingBox = boundingBox;
    }
    #endregion

    #region GetText
    /// <summary>
    ///     Formats the checkbox state using the requested representation.
    /// </summary>
    public string GetText(CheckBoxValueFormat format = CheckBoxValueFormat.Boolean)
    {
        return format switch
        {
            CheckBoxValueFormat.Boolean => IsChecked ? "true" : "false",
            CheckBoxValueFormat.Numeric => IsChecked ? "1" : "0",
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };
    }
    #endregion
}