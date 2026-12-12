//
// CheckBoxExtensions.cs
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
using System.Collections.Generic;
using TesseractOCR.Enums;
using TesseractOCR.Pix;

namespace TesseractOCR.CheckBoxes;

/// <summary>Provides checkbox detection, masking, and hOCR workflow extensions.</summary>
public static class CheckBoxExtensions
{
    #region ReadCheckBoxes
    /// <summary>Detects checkboxes, using a supplied reusable detector or a temporary detector.</summary>
    public static IReadOnlyList<CheckBoxResult> ReadCheckBoxes(this Image image, CheckBoxDetector? detector = null, CheckBoxOptions? options = null)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));
        if (detector != null)
            return detector.Detect(image, options);
        using var temporary = new CheckBoxDetector();
        return temporary.Detect(image, options);
    }
    #endregion

    #region MaskCheckBoxes
    /// <summary>Returns an independent grayscale image with checkbox rectangles painted white.</summary>
    public static Image MaskCheckBoxes(this Image image, IEnumerable<CheckBoxResult> checkBoxes)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));
        if (checkBoxes == null)
            throw new ArgumentNullException(nameof(checkBoxes));
        return CheckBoxImage.Mask(image, checkBoxes);
    }
    #endregion

    #region ProcessWithCheckBoxes
    /// <summary>Detects checkboxes, OCRs a masked copy and adds checkbox values to hOCR.</summary>
    public static CheckBoxProcessingResult ProcessWithCheckBoxes(this Engine engine, Image image,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));
        if (image == null)
            throw new ArgumentNullException(nameof(image));
        options ??= new CheckBoxOptions();
        options.Validate();
        var checkBoxes = image.ReadCheckBoxes(detector, options);
        using var masked = image.MaskCheckBoxes(checkBoxes);
        using var page = engine.Process(masked, pageSegMode);
        var hocr = new HocrCheckBoxInjector().Inject(page.HOcrText(true), checkBoxes, options.ValueFormat);
        return new CheckBoxProcessingResult(hocr, checkBoxes);
    }
    #endregion

    #region GetHOcrWithCheckBoxes
    /// <summary>Runs checkbox-aware OCR and returns hOCR and detected checkboxes.</summary>
    public static string GetHOcrWithCheckBoxes(this Engine engine, Image image, out IReadOnlyList<CheckBoxResult> checkBoxes,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null)
    {
        var result = engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode);
        checkBoxes = result.CheckBoxes;
        return result.Hocr;
    }
    #endregion
}
