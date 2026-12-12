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

using Microsoft.Extensions.Logging;

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Preprocesses document images for OCR.
/// </summary>
public interface IDocumentPreprocessor
{
    /// <summary>
    ///     Preprocesses an encoded image.
    /// </summary>
    PreprocessingResult Process(byte[] imageBytes, PreprocessingOptions? options = null, ILogger? logger = null);

    /// <summary>
    ///     Asynchronously reads an image stream and preprocesses it.
    /// </summary>
    /// <remarks>
    ///     Cancellation applies to reading and before processing; native image operations cannot be interrupted.
    /// </remarks>
    Task<PreprocessingResult> ProcessAsync(Stream imageStream, PreprocessingOptions? options = null, CancellationToken cancellationToken = default, ILogger? logger = null);
}