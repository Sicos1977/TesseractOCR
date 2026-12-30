//
// ScaleParam.cs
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
// Adapted from RapidOcrNet by BobLd and RapidOCR contributors; namespace and
// model path changes. See NOTICE.txt for upstream attribution.
//
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Describes the source and destination dimensions of an image resize.
/// </summary>
public sealed record ScaleParam
{
    #region Properties
    /// <summary>
    ///     Gets the source image width.
    /// </summary>
    public int SrcWidth { get; }

    /// <summary>
    ///     Gets the source image height.
    /// </summary>
    public int SrcHeight { get; }

    /// <summary>
    ///     Gets the destination image width.
    /// </summary>
    public int DstWidth { get; }

    /// <summary>
    ///     Gets the destination image height.
    /// </summary>
    public int DstHeight { get; }

    /// <summary>
    ///     Gets the horizontal scaling factor.
    /// </summary>
    public float ScaleWidth { get; }

    /// <summary>
    ///     Gets the vertical scaling factor.
    /// </summary>
    public float ScaleHeight { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Initializes the dimensions and their scaling factors.
    /// </summary>
    public ScaleParam(int srcWidth, int srcHeight, int dstWidth, int dstHeight)
    {
        SrcWidth = srcWidth;
        SrcHeight = srcHeight;
        DstWidth = dstWidth;
        DstHeight = dstHeight;
        ScaleWidth = dstWidth / (float)srcWidth;
        ScaleHeight = dstHeight / (float)srcHeight;
    }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a textual description of the dimensions and scaling factors.
    /// </summary>
    public override string ToString()
    {
        return $"sw:{SrcWidth},sh:{SrcHeight},dw:{DstWidth},dh:{DstHeight},{ScaleWidth},{ScaleHeight}";
    }
    #endregion

    #region GetScaleParam
    /// <summary>
    ///     Legacy: treats <paramref name="dstSize" /> as a max-side cap, then rounds down
    ///     to /32. (Python rounds to nearest /32, but empirically the bundled PP-OCRv5
    ///     detector regresses on several inputs when fed nearest-rounded sizes, sticking
    ///     with the legacy round-down.) Prefer <see cref="GetAdaptiveScaleParam" /> for the
    ///     Python-style adaptive flow.
    /// </summary>
    public static ScaleParam GetScaleParam(SKBitmap src, int dstSize)
    {
        var srcWidth = src.Width;
        var dstWidth = src.Width;
        var srcHeight = src.Height;
        var dstHeight = src.Height;

        if (dstWidth > dstHeight)
        {
            var scale = dstSize / (float)dstWidth;
            dstWidth = dstSize;
            dstHeight = (int)(dstHeight * scale);
        }
        else
        {
            var scale = dstSize / (float)dstHeight;
            dstHeight = dstSize;
            dstWidth = (int)(dstWidth * scale);
        }

        if (dstWidth % 32 != 0)
        {
            dstWidth = (dstWidth / 32 - 1) * 32;
            dstWidth = Math.Max(dstWidth, 32);
        }

        if (dstHeight % 32 != 0)
        {
            dstHeight = (dstHeight / 32 - 1) * 32;
            dstHeight = Math.Max(dstHeight, 32);
        }

        return new ScaleParam(srcWidth, srcHeight, dstWidth, dstHeight);
    }
    #endregion

    #region GetAdaptiveScaleParam
    /// <summary>
    ///     PP-OCR-style detector resize matching Python rapidocr's default
    ///     <c>limit_type="min"</c> with <c>limit_side_len=736</c>: scale **up** so the
    ///     short side reaches <paramref name="limitSideLen" />; images whose short side is
    ///     already at or above the limit are left at native size. Dst dimensions are
    ///     rounded to the **nearest** /32 (Python: <c>int(round(x/32) * 32)</c>).
    /// </summary>
    /// <param name="src">Source bitmap.</param>
    /// <param name="limitSideLen">
    ///     Target short-side length. Default 736 matches Python's
    ///     <c>config.yaml: Det.limit_side_len: 736</c>.
    /// </param>
    public static ScaleParam GetAdaptiveScaleParam(SKBitmap src, int limitSideLen = 736)
    {
        var srcWidth = src.Width;
        var srcHeight = src.Height;

        var ratio = 1.0f;
        var minWh = Math.Min(srcWidth, srcHeight);
        if (limitSideLen > 0 && minWh < limitSideLen) ratio = limitSideLen / (float)minWh;

        var dstWidth = (int)(srcWidth * ratio);
        var dstHeight = (int)(srcHeight * ratio);

        dstWidth = RoundToMultiple(dstWidth, 32);
        dstHeight = RoundToMultiple(dstHeight, 32);

        return new ScaleParam(srcWidth, srcHeight, dstWidth, dstHeight);
    }
    #endregion

    #region RoundToMultiple
    /// <summary>
    ///     Rounds a dimension to the nearest positive multiple.
    /// </summary>
    private static int RoundToMultiple(int value, int m)
    {
        var rounded = (int)Math.Round(value / (double)m) * m;
        return Math.Max(rounded, m);
    }
    #endregion
}