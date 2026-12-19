//
// IDocumentPreprocessor.cs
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

using ImageMagick;
using Microsoft.Extensions.Logging;

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Preprocesses document images for OCR.
/// </summary>
public interface IDocumentPreprocessor
{
    /// <summary>
    ///     Preprocesses an encoded image and returns its encoded output and diagnostics.
    /// </summary>
    /// <param name="imageBytes">The encoded source image.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    /// <param name="outputFormat">The writable output format; PNG by default.</param>
    (byte[] ImageBytes, PreprocessingResult Result) Process(byte[] imageBytes, PreprocessingOptions? options = null, ILogger? logger = null, MagickFormat outputFormat = MagickFormat.Png);

    /// <summary>
    ///     Preprocesses an image, optionally operating on the source in place.
    /// </summary>
    /// <remarks>
    ///     The source is modified in place by default; it remains caller-owned and may be partially modified if
    ///     processing fails. When cloning is enabled, the caller must dispose the returned image.
    /// </remarks>
    (MagickImage Image, PreprocessingResult Result) Process(MagickImage image, PreprocessingOptions? options = null, ILogger? logger = null, bool cloneInput = false);

    /// <summary>
    ///     Asynchronously reads an image stream and preprocesses it.
    /// </summary>
    /// <remarks>
    ///     Cancellation applies to reading and before processing; native image operations cannot be interrupted.
    /// </remarks>
    /// <param name="imageStream">The source image stream.</param>
    /// <param name="options">Optional preprocessing settings.</param>
    /// <param name="cancellationToken">A token used to cancel stream reading.</param>
    /// <param name="logger">The optional logger used to report preprocessing progress and diagnostics.</param>
    /// <param name="outputFormat">The writable output format; PNG by default.</param>
    Task<(byte[] ImageBytes, PreprocessingResult Result)> ProcessAsync(Stream imageStream, PreprocessingOptions? options = null, CancellationToken cancellationToken = default, ILogger? logger = null, MagickFormat outputFormat = MagickFormat.Png);
}