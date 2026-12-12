//
// HocrPdfOptions.cs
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

namespace TesseractOCR.Pdf.SkiaSharp;

/// <summary>
///     Controls image resolution, compression, and metadata for hOCR PDF output.
/// </summary>
public sealed class HocrPdfOptions
{
    #region Properties
    /// <summary>
    ///     Resolution used to size pages, in dots per inch.
    /// </summary>
    public int Dpi { get; set; } = 300;

    /// <summary>
    ///     JPEG quality used when embedding raster backgrounds, from 0 to 100.
    /// </summary>
    public int JpegQuality { get; set; } = 90;

    /// <summary>
    ///     Optional PDF title metadata.
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    ///     Optional PDF author metadata.
    /// </summary>
    public string? Author { get; set; }
    #endregion
}
