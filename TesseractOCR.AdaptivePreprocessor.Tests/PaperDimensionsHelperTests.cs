//
// PaperDimensionsHelperTests.cs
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

namespace TesseractOCR.AdaptivePreprocessor.Tests;

/// <summary>
///     Verifies standard paper sizes independently of image processing.
/// </summary>
public sealed class PaperDimensionsHelperTests
{
    #region CalculatesAllPaperFormats
    /// <summary>
    ///     All standard sizes have exact portrait dimensions and reversed landscape dimensions.
    /// </summary>
    [Theory]
    [InlineData(PaperFormat.Letter, 2550, 3300)]
    [InlineData(PaperFormat.Legal, 2550, 4200)]
    [InlineData(PaperFormat.Tabloid, 3300, 5100)]
    [InlineData(PaperFormat.Ledger, 3300, 5100)]
    [InlineData(PaperFormat.A0, 9933, 14043)]
    [InlineData(PaperFormat.A1, 7016, 9933)]
    [InlineData(PaperFormat.A2, 4961, 7016)]
    [InlineData(PaperFormat.A3, 3508, 4961)]
    [InlineData(PaperFormat.A4, 2480, 3508)]
    [InlineData(PaperFormat.A5, 1748, 2480)]
    [InlineData(PaperFormat.A6, 1240, 1748)]
    public void CalculatesAllPaperFormats(PaperFormat format, int width, int height)
    {
        Assert.Equal((width, height), PaperDimensionsHelper.GetDimensions(format, PageOrientation.Portrait, OcrResolution.Dpi300));
        Assert.Equal((height, width), PaperDimensionsHelper.GetDimensions(format, PageOrientation.Landscape, OcrResolution.Dpi300));
    }
    #endregion

    #region CalculatesEverySupportedResolution
    /// <summary>
    ///     A4 is rounded correctly at each supported resolution.
    /// </summary>
    [Theory]
    [InlineData(OcrResolution.Dpi72, 595, 842)]
    [InlineData(OcrResolution.Dpi96, 794, 1123)]
    [InlineData(OcrResolution.Dpi100, 827, 1169)]
    [InlineData(OcrResolution.Dpi150, 1240, 1754)]
    [InlineData(OcrResolution.Dpi200, 1654, 2339)]
    [InlineData(OcrResolution.Dpi300, 2480, 3508)]
    [InlineData(OcrResolution.Dpi600, 4961, 7016)]
    public void CalculatesEverySupportedResolution(OcrResolution resolution, int width, int height)
    {
        Assert.Equal((width, height), PaperDimensionsHelper.GetDimensions(PaperFormat.A4, PageOrientation.Portrait, resolution));
    }
    #endregion

    #region RejectsInvalidValues
    /// <summary>
    ///     Undefined format, orientation and resolution values are not accepted.
    /// </summary>
    [Fact]
    public void RejectsInvalidValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaperDimensionsHelper.GetDimensions((PaperFormat)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaperDimensionsHelper.GetDimensions(PaperFormat.A4, (PageOrientation)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaperDimensionsHelper.GetDimensions(PaperFormat.A4, resolution: (OcrResolution)400));
    }
    #endregion
}
