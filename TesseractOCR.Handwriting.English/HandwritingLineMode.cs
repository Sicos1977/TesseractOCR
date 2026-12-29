//
// HandwritingLineMode.cs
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

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Describes how many text lines a zone, or an image without zones, contains.
/// </summary>
public enum HandwritingLineMode
{
    /// <summary>
    ///     Uses text detection to find out whether there are one or more lines.
    /// </summary>
    AutoDetect,

    /// <summary>
    ///     The whole zone or image is one line; text detection is not used.
    /// </summary>
    SingleLine,

    /// <summary>
    ///     Text detection finds every line and only the detected parts are read.
    /// </summary>
    MultipleLines
}