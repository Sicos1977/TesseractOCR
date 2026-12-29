//
// LatinHandwritingRecognizer.cs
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

using System.IO;
using Microsoft.Extensions.Logging;
using Sdcb.SimdPaddleOCR.Models.LatinV5;
using TesseractOCR.Handwriting.English;

namespace TesseractOCR.Handwriting.Latin;

/// <summary>
///     Creates recognizers using PaddleOCR's multilingual Latin-script model.
/// </summary>
public static class LatinHandwritingRecognizer
{
    #region Create
    /// <summary>
    ///     Creates a recognizer using the Latin model and the shared PaddleOCR text-line detector.
    ///     The caller must dispose the returned recognizer.
    /// </summary>
    /// <param name="logger">The optional logger used for model initialization and recognition.</param>
    public static HandwritingRecognizer Create(ILogger? logger = null)
    {
        using var model = LatinV5Model.OpenRead();
        using var dictionary = LatinV5Model.OpenDictionary();
        using var modelBytes = new MemoryStream();
        using var dictionaryBytes = new MemoryStream();
        model.CopyTo(modelBytes);
        dictionary.CopyTo(dictionaryBytes);
        return HandwritingRecognizer.CreateWithEmbeddedDetector(modelBytes.ToArray(), dictionaryBytes.ToArray(), logger);
    }
    #endregion
}