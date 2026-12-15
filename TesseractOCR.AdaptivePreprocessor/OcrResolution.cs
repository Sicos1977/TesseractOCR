//
// OcrResolution.cs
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
///     Specifies a supported output resolution in dots per inch.
/// </summary>
public enum OcrResolution
{
    /// <summary>
    ///     72 dots per inch.
    /// </summary>
    Dpi72 = 72,

    /// <summary>
    ///     96 dots per inch.
    /// </summary>
    Dpi96 = 96,

    /// <summary>
    ///     100 dots per inch.
    /// </summary>
    Dpi100 = 100,

    /// <summary>
    ///     150 dots per inch.
    /// </summary>
    Dpi150 = 150,

    /// <summary>
    ///     200 dots per inch.
    /// </summary>
    Dpi200 = 200,

    /// <summary>
    ///     300 dots per inch.
    /// </summary>
    Dpi300 = 300,

    /// <summary>
    ///     600 dots per inch.
    /// </summary>
    Dpi600 = 600
}