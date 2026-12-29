//
// HandwritingExtensions.cs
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

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Provides handwriting recognition and hOCR workflow extensions.
/// </summary>
public static class HandwritingExtensions
{
    #region ReadHandwriting
    /// <summary>
    ///     Reads text lines, using a supplied reusable recognizer or a temporary recognizer.
    /// </summary>
    public static IReadOnlyList<HandwritingResult> ReadHandwriting(this Image image, HandwritingRecognizer? recognizer = null,
        HandwritingOptions? options = null, ILogger? logger = null)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        if (recognizer != null)
            return recognizer.Recognize(image, options, logger);

        using var temporary = new HandwritingRecognizer(logger);
        return temporary.Recognize(image, options);
    }
    #endregion

    #region ProcessWithHandwriting
    /// <summary>
    ///     Runs Tesseract, reads lines that Tesseract is not confident about as handwriting and adds them to the hOCR.
    /// </summary>
    /// <param name="engine">The OCR engine.</param>
    /// <param name="image">The source image.</param>
    /// <param name="recognizer">A reusable recognizer, or null to create a temporary one.</param>
    /// <param name="options">Optional recognition settings.</param>
    /// <param name="pageSegMode">Optional page segmentation mode.</param>
    /// <param name="logger">Overrides the recognizer's logger when non-null.</param>
    public static HandwritingProcessingResult ProcessWithHandwriting(this Engine engine, Image image,
        HandwritingRecognizer? recognizer = null, HandwritingOptions? options = null, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        if (engine == null)
            throw new ArgumentNullException(nameof(engine));

        if (image == null)
            throw new ArgumentNullException(nameof(image));

        options ??= new HandwritingOptions();
        options.Validate();
        var handwriting = image.ReadHandwriting(recognizer, options, logger);

        using var page = engine.Process(image, pageSegMode);
        var hocr = page.HOcrText(true);

        if (options.PrintedTextConfidenceThreshold is { } threshold)
            handwriting = HocrHandwritingInjector.ExcludePrintedText(hocr, handwriting, threshold);

        return new HandwritingProcessingResult(new HocrHandwritingInjector().Inject(hocr, handwriting, true), handwriting);
    }
    #endregion

    #region GetHOcrWithHandwriting
    /// <summary>
    ///     Runs handwriting-aware OCR and returns hOCR and the handwriting zones.
    /// </summary>
    public static string GetHOcrWithHandwriting(this Engine engine, Image image, out IReadOnlyList<HandwritingResult> handwriting,
        HandwritingRecognizer? recognizer = null, HandwritingOptions? options = null, PageSegMode? pageSegMode = null, ILogger? logger = null)
    {
        var result = engine.ProcessWithHandwriting(image, recognizer, options, pageSegMode, logger);
        handwriting = result.Handwriting;
        return result.Hocr;
    }
    #endregion
}