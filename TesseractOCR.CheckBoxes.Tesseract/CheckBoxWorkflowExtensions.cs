//
// CheckBoxWorkflowExtensions.cs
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
using SkiaSharp;
using TesseractOCR.Enums;
using TesseractOCR.SkiaSharp;

namespace TesseractOCR.CheckBoxes;

/// <summary>Provides Tesseract workflows for checkbox detection.</summary>
public static class CheckBoxWorkflowExtensions
{
    #region ProcessWithCheckBoxes
    /// <summary>Detects checkboxes, OCRs a masked copy and adds checkbox values to hOCR.</summary>
    public static CheckBoxProcessingResult ProcessWithCheckBoxes(this Engine engine, SKBitmap image,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null)
    {
        return engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, null);
    }

    /// <summary>Detects checkboxes and runs OCR with an optional detection logger.</summary>
    public static CheckBoxProcessingResult ProcessWithCheckBoxes(this Engine engine, SKBitmap image,
        CheckBoxDetector? detector, CheckBoxOptions? options, PageSegMode? pageSegMode, ILogger? logger)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        options ??= new CheckBoxOptions();
        var checkBoxes = image.ReadCheckBoxes(detector, options, logger);
        using var masked = image.MaskCheckBoxes(checkBoxes);
        using var pix = masked.ToPix(options.Dpi);
        using var page = engine.Process(pix, pageSegMode);
        var hocr = new HocrCheckBoxInjector().Inject(page.HOcrText(true), checkBoxes, options.ValueFormat);
        return new CheckBoxProcessingResult(hocr, checkBoxes);
    }
    #endregion

    #region GetHOcrWithCheckBoxes
    /// <summary>Runs checkbox-aware OCR and returns hOCR and detected checkboxes.</summary>
    public static string GetHOcrWithCheckBoxes(this Engine engine, SKBitmap image, out IReadOnlyList<CheckBoxResult> checkBoxes,
        CheckBoxDetector? detector = null, CheckBoxOptions? options = null, PageSegMode? pageSegMode = null)
    {
        return engine.GetHOcrWithCheckBoxes(image, out checkBoxes, detector, options, pageSegMode, null);
    }

    /// <summary>Runs checkbox-aware OCR with an optional detection logger.</summary>
    public static string GetHOcrWithCheckBoxes(this Engine engine, SKBitmap image, out IReadOnlyList<CheckBoxResult> checkBoxes,
        CheckBoxDetector? detector, CheckBoxOptions? options, PageSegMode? pageSegMode, ILogger? logger)
    {
        var result = engine.ProcessWithCheckBoxes(image, detector, options, pageSegMode, logger);
        checkBoxes = result.CheckBoxes;
        return result.Hocr;
    }
    #endregion
}