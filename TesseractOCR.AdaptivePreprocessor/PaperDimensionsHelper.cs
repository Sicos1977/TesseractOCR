//
// PaperDimensionsHelper.cs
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

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Calculates standard paper dimensions at an OCR resolution.
/// </summary>
public static class PaperDimensionsHelper
{
    #region GetDimensions
    /// <summary>
    ///     Gets rounded pixel dimensions, using exact millimeters for ISO paper sizes.
    /// </summary>
    /// <remarks>
    ///     Ledger is already landscape; explicitly selecting portrait swaps its native dimensions.
    /// </remarks>
    public static (int Width, int Height) GetDimensions(PaperFormat format, PageOrientation orientation = PageOrientation.Portrait, OcrResolution resolution = OcrResolution.Dpi300)
    {
        if (!Enum.IsDefined(typeof(PageOrientation), orientation))
            throw new ArgumentOutOfRangeException(nameof(orientation));

        if (!Enum.IsDefined(typeof(OcrResolution), resolution))
            throw new ArgumentOutOfRangeException(nameof(resolution));

        var (width, height) = format switch
        {
            PaperFormat.Letter => (8.5, 11.0),
            PaperFormat.Legal => (8.5, 14.0),
            PaperFormat.Tabloid => (11.0, 17.0),
            PaperFormat.Ledger => (17.0, 11.0),
            PaperFormat.A0 => (841 / 25.4, 1189 / 25.4),
            PaperFormat.A1 => (594 / 25.4, 841 / 25.4),
            PaperFormat.A2 => (420 / 25.4, 594 / 25.4),
            PaperFormat.A3 => (297 / 25.4, 420 / 25.4),
            PaperFormat.A4 => (210 / 25.4, 297 / 25.4),
            PaperFormat.A5 => (148 / 25.4, 210 / 25.4),
            PaperFormat.A6 => (105 / 25.4, 148 / 25.4),
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };

        if ((orientation == PageOrientation.Landscape && width < height) ||
            (orientation == PageOrientation.Portrait && width > height))
            (width, height) = (height, width);

        return ((int)Math.Round(width * (int)resolution), (int)Math.Round(height * (int)resolution));
    }
    #endregion
}