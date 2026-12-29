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
using Microsoft.Extensions.Logging;
using TesseractOCR.Enums;
using TesseractOCR.Pix;
// ReSharper disable UnusedMember.Global

namespace TesseractOCR.CheckBoxes;

/// <summary>Provides checkbox detection, masking, and hOCR workflow extensions.</summary>
public static class CheckBoxExtensions
{
    #region ReadCheckBoxes
    /// <summary>Detects checkboxes, using a supplied reusable detector or a temporary detector.</summary>
    public static IReadOnlyList<CheckBoxResult> ReadCheckBoxes(this Image image, CheckBoxDetector? detector = null, CheckBoxOptions? options = null)
    {
        return image.ReadCheckBoxes(detector, options, null);
    }

    /// <summary>Detects checkboxes with an optional per-call logger.</summary>
    /// <param name="image">The source image.</param>
    /// <param name="detector">A reusable detector, or null to create a temporary one.</param>
    /// <param name="options">Optional detection settings.</param>
    /// <param name="logger">Overrides the detector's logger when non-null.</param>
    public static IReadOnlyList<CheckBoxResult> ReadCheckBoxes(this Image image, CheckBoxDetector? detector, CheckBoxOptions? options, ILogger? logger)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        if (detector != null)
            return detector.Detect(image, options, logger);
        
        using var temporary = new CheckBoxDetector(logger);
        
        return temporary.Detect(image, options);
    }
    #endregion

    #region MaskCheckBoxes
    /// <summary>Returns an independent grayscale image with checkbox rectangles painted white.</summary>
    public static Image MaskCheckBoxes(this Image image, IEnumerable<CheckBoxResult> checkBoxes)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        return checkBoxes == null 
            ? throw new ArgumentNullException(nameof(checkBoxes)) 
            : CheckBoxImage.Mask(image, checkBoxes);
    }
    #endregion

    #region ProcessWithCheckBoxes
    /// <summary>Detects checkboxes, OCRs a masked copy and adds checkbox values to hOCR.</summary>
    public static CheckBoxProcessingResult ProcessWithCheckBoxes(this Engine engine, Image image,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null)
    {
        return engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, null);
    }

    /// <summary>Detects checkboxes and runs OCR with an optional detection logger.</summary>
    /// <param name="engine">The OCR engine.</param>
    /// <param name="image">The source image.</param>
    /// <param name="detector">A reusable detector, or null to create a temporary one.</param>
    /// <param name="options">Optional detection settings.</param>
    /// <param name="pageSegMode">Optional page segmentation mode.</param>
    /// <param name="logger">Overrides the detector's logger when non-null.</param>
    public static CheckBoxProcessingResult ProcessWithCheckBoxes(this Engine engine, Image image,
        CheckBoxDetector? detector, CheckBoxOptions? options, PageSegMode? pageSegMode, ILogger? logger)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));

        if (image == null)
            throw new ArgumentNullException(nameof(image));

        options ??= new CheckBoxOptions();
        options.Validate();

        var checkBoxes = image.ReadCheckBoxes(detector, options, logger);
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
        return engine.GetHOcrWithCheckBoxes(image, out checkBoxes, detector, options, pageSegMode, null);
    }

    /// <summary>Runs checkbox-aware OCR with an optional detection logger.</summary>
    /// <param name="engine">The OCR engine.</param>
    /// <param name="image">The source image.</param>
    /// <param name="checkBoxes">Receives the detected checkboxes.</param>
    /// <param name="detector">A reusable detector, or null to create a temporary one.</param>
    /// <param name="options">Optional detection settings.</param>
    /// <param name="pageSegMode">Optional page segmentation mode.</param>
    /// <param name="logger">Overrides the detector's logger when non-null.</param>
    public static string GetHOcrWithCheckBoxes(this Engine engine, Image image, out IReadOnlyList<CheckBoxResult> checkBoxes,
        CheckBoxDetector? detector, CheckBoxOptions? options, PageSegMode? pageSegMode, ILogger? logger)
    {
        var result = engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, logger);
        checkBoxes = result.CheckBoxes;
        return result.Hocr;
    }
    #endregion
}