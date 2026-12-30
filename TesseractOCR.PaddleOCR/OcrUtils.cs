//
// OcrUtils.cs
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
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
// ReSharper disable UnusedMember.Global

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Provides image preprocessing and geometry helpers for the OCR pipeline.
/// </summary>
internal static class OcrUtils
{
    #region Fields and Properties
    /// <summary>
    ///     Sampling used for detector / classifier / recognizer network inputs. Python
    ///     uses cv2.INTER_LINEAR; bilinear sampling would be the natural analogue, but
    ///     empirically the bundled PP-OCRv5 ONNX models behave better when fed with the
    ///     same Mitchell cubic resampler the original C# port used. Switching to bilinear
    ///     shifts pixel values enough to flip 180° on borderline classifier inputs.
    /// </summary>
    public static readonly SKSamplingOptions NetworkSampling = new(SKCubicResampler.Mitchell);

    /// <summary>
    ///     Sampling used for the rotate-crop perspective warp. Python uses
    ///     cv2.INTER_CUBIC; Mitchell is what the bundled ONNX models were tuned with.
    /// </summary>
    public static readonly SKSamplingOptions WarpSampling = new(SKCubicResampler.Mitchell);
    #endregion

    #region SubtractMeanNormalize
    /// <summary>
    ///     Converts image pixels to a normalized channel-first model input tensor.
    /// </summary>
    public static Tensor<float> SubtractMeanNormalize(SKBitmap src, float[] meanVals, float[] normVals)
    {
        const int batchSize = 1; // Currently a single image per batch, at index 0

        var cols = src.Width;
        var rows = src.Height;
        var channels = src.BytesPerPixel;
        var rowBytes = src.RowBytes; // Use actual row stride (may include padding)

        const int expChannels = 3; // Size of meanVals, we ignore alpha channel

        var inputTensor = new DenseTensor<float>([batchSize, expChannels, rows, cols]);

        var dst = inputTensor.Buffer.Span;
        var channelStride = rows * cols;

        ReadOnlySpan<byte> span = src.GetPixelSpan();

        if (src.Info.ColorType == SKColorType.Gray8)
        {
            float mean0 = meanVals[0], mean1 = meanVals[1], mean2 = meanVals[2];
            float norm0 = normVals[0], norm1 = normVals[1], norm2 = normVals[2];
            for (var r = 0; r < rows; ++r)
            {
                var rowBase = r * rowBytes;
                var pixelRowBase = r * cols;
                for (var c = 0; c < cols; ++c)
                {
                    var value = span[rowBase + c];
                    var p = pixelRowBase + c;
                    dst[p] = (value - mean0) * norm0;
                    dst[channelStride + p] = (value - mean1) * norm1;
                    dst[2 * channelStride + p] = (value - mean2) * norm2;
                }
            }
        }
        else if (src.Info.ColorType == SKColorType.Bgra8888)
        {
            for (var r = 0; r < rows; ++r)
            {
                var rowBase = r * rowBytes;
                var pixelRowBase = r * cols;
                for (var c = 0; c < cols; ++c)
                {
                    var pixelBase = rowBase + c * channels;
                    var p = pixelRowBase + c;
                    for (var ch = 0; ch < expChannels; ++ch)
                    {
                        var value = span[pixelBase + ch];
                        dst[ch * channelStride + p] = (value - meanVals[ch]) * normVals[ch];
                    }
                }
            }
        }
        else if (src.Info.ColorType == SKColorType.Rgba8888)
        {
            for (var r = 0; r < rows; ++r)
            {
                var rowBase = r * rowBytes;
                var pixelRowBase = r * cols;
                for (var c = 0; c < cols; ++c)
                {
                    var pixelBase = rowBase + c * channels;
                    var p = pixelRowBase + c;
                    for (var ch = 0; ch < expChannels; ++ch)
                    {
                        var value = span[pixelBase + (expChannels - 1 - ch)];
                        dst[ch * channelStride + p] = (value - meanVals[ch]) * normVals[ch];
                    }
                }
            }
        }
        else
        {
            throw new ArgumentException(
                $"This image needs to be '{SKColorType.Bgra8888}', '{SKColorType.Rgba8888}' or " +
                $"'{SKColorType.Gray8}', but got '{src.Info.ColorType}'.");
        }

        return inputTensor;
    }
    #endregion

    #region ResizeImageWithinBounds
    /// <summary>
    ///     PP-OCR-style image bounding: first downscale so the longer side is ≤
    ///     <paramref name="maxSideLen" /> (Python <c>reduce_max_side</c>), then upscale if
    ///     the shorter side is below <paramref name="minSideLen" /> (Python
    ///     <c>increase_min_side</c>). Dst dimensions are rounded to the nearest /32.
    ///     Returns the source unchanged if both bounds are non-positive or already met.
    /// </summary>
    public static SKBitmap ResizeImageWithinBounds(SKBitmap src, int minSideLen, int maxSideLen, out bool owned)
    {
        var srcW = src.Width;
        var srcH = src.Height;

        var dstW = srcW;
        var dstH = srcH;

        // Step 1: reduce_max_side
        var maxV = Math.Max(dstW, dstH);
        if (maxSideLen > 0 && maxV > maxSideLen)
        {
            var ratio = maxSideLen / (float)maxV;
            dstW = (int)(dstW * ratio);
            dstH = (int)(dstH * ratio);
        }

        // Step 2: increase_min_side
        var minV = Math.Min(dstW, dstH);
        if (minSideLen > 0 && minV < minSideLen)
        {
            var ratio = minSideLen / (float)minV;
            dstW = (int)(dstW * ratio);
            dstH = (int)(dstH * ratio);
        }

        // Round to nearest /32 to satisfy the detector's stride.
        dstW = RoundToMultiple32(dstW);
        dstH = RoundToMultiple32(dstH);

        if (dstW == srcW && dstH == srcH)
        {
            owned = false;
            return src;
        }

        var resized = src.Resize(new SKSizeI(dstW, dstH), NetworkSampling);
        owned = true;
        return resized;
    }
    #endregion

    #region RoundToMultiple32
    /// <summary>
    ///     Rounds a dimension to the nearest positive multiple of 32.
    /// </summary>
    private static int RoundToMultiple32(int value)
    {
        var rounded = (int)Math.Round(value / 32.0) * 32;
        return Math.Max(rounded, 32);
    }
    #endregion

    #region ApplyVerticalLetterbox
    /// <summary>
    ///     Apply Python-style conditional vertical letterbox: only adds top+bottom padding
    ///     when the input is too wide (w/h &gt; widthHeightRatio) or too short (h &lt; minHeight).
    ///     Returns the padded bitmap and the top-padding amount (left-padding is always 0).
    /// </summary>
    public static SKBitmap ApplyVerticalLetterbox(SKBitmap src, float widthHeightRatio, int minHeight, out int paddingTop)
    {
        paddingTop = 0;

        var w = src.Width;
        var h = src.Height;

        var useLimitRatio = widthHeightRatio > 0 && w / (float)h > widthHeightRatio;
        var tooShort = h <= minHeight;
        if (!useLimitRatio && !tooShort) return src;

        // Python: new_h = max(int(w / wh_ratio), min_height) * 2; padding_h = abs(new_h - h)/2
        var referenceWidth = widthHeightRatio > 0 ? (int)(w / widthHeightRatio) : minHeight;
        var newH = Math.Max(referenceWidth, minHeight) * 2;
        var padH = Math.Abs(newH - h) / 2;
        if (padH <= 0) return src;

        var info = src.Info;
        info.Height = h + 2 * padH;

        var padded = new SKBitmap(info);
        using (var canvas = new SKCanvas(padded))
        using (var image = SKImage.FromBitmap(src))
        {
            // White matches the rest of the C# pipeline's "light background" assumption
            // (the bundled PP-OCRv5 ONNX is tuned for it). Python uses BLACK here; the
            // model bundled with rapidocr-python was trained accordingly.
            canvas.Clear(SKColors.White);
            canvas.DrawImage(image, 0, padH, WarpSampling);
        }

        paddingTop = padH;
        return padded;
    }
    #endregion

    #region MakePadding
    /// <summary>
    ///     Adds a white border around an image when padding is positive.
    /// </summary>
    public static SKBitmap MakePadding(SKBitmap src, int padding)
    {
        if (padding <= 0) return src;

        var info = src.Info;

        info.Width += 2 * padding;
        info.Height += 2 * padding;

        var newBmp = new SKBitmap(info);
        using var canvas = new SKCanvas(newBmp);
        using var image = SKImage.FromBitmap(src);
        canvas.Clear(SKColors.White);
        canvas.DrawImage(image, padding, padding, WarpSampling);

        //#if DEBUG
//        using (var fs = new FileStream($"Padding_{Guid.NewGuid()}.png", FileMode.Create))
//        {
//            newBmp.Encode(fs, SKEncodedImageFormat.Png, 100);
//        }
//#endif

        return newBmp;
    }
    #endregion

    #region GetThickness
    /// <summary>
    ///     Determines a drawing thickness from the smaller image dimension.
    /// </summary>
    public static int GetThickness(SKBitmap boxImg)
    {
        var minSize = boxImg.Width > boxImg.Height ? boxImg.Height : boxImg.Width;
        return minSize / 1000 + 2;
    }
    #endregion

    #region GetPartImages
    /// <summary>
    ///     Crop and rectify every detection quad in <paramref name="textBoxes" />. Returns an
    ///     eagerly-allocated array; if any single crop throws partway through, all already
    ///     allocated bitmaps are disposed before the exception propagates.
    /// </summary>
    public static SKBitmap[] GetPartImages(SKBitmap src, IReadOnlyList<TextBox>? textBoxes)
    {
        if (textBoxes is null || textBoxes.Count == 0) return [];

        var images = new SKBitmap[textBoxes.Count];
        var produced = 0;
        try
        {
            for (var i = 0; i < textBoxes.Count; ++i)
            {
                images[i] = GetRotateCropImage(src, textBoxes[i].BoxPoints);
                produced = i + 1;
            }

            return images;
        }
        catch
        {
            for (var i = 0; i < produced; i++) images[i].Dispose();
            throw;
        }
    }
    #endregion

    #region GetPartImagesWithContext
    /// <summary>
    ///     Like <see cref="GetPartImages" /> but also records per-crop <see cref="CropContext" />
    ///     bookkeeping for later word-box inverse mapping. Same exception-safety contract.
    /// </summary>
    public static (SKBitmap[] PartImages, CropContext[] Contexts) GetPartImagesWithContext(SKBitmap src,
        IReadOnlyList<TextBox>? textBoxes)
    {
        if (textBoxes is null || textBoxes.Count == 0) return ([], []);

        var images = new SKBitmap[textBoxes.Count];
        var contexts = new CropContext[textBoxes.Count];
        var produced = 0;
        try
        {
            for (var i = 0; i < textBoxes.Count; ++i)
            {
                images[i] = GetRotateCropImage(src, textBoxes[i].BoxPoints, out contexts[i]);
                produced = i + 1;
            }

            return (images, contexts);
        }
        catch
        {
            for (var i = 0; i < produced; i++) images[i].Dispose();
            throw;
        }
    }
    #endregion

    #region GetPerspectiveTransform
    /// <summary>
    ///     Calculates a perspective transform from a quadrilateral to a rectangle.
    /// </summary>
    public static SKMatrix GetPerspectiveTransform(in SKPointI topLeft, in SKPointI topRight, in SKPointI botRight, in SKPointI botLeft,
        float width, float height)
    {
        // https://stackoverflow.com/questions/48416118/perspective-transform-in-skia

        float x1 = topLeft.X;
        float y1 = topLeft.Y;
        float x2 = topRight.X;
        float y2 = topRight.Y;
        float x3 = botRight.X;
        float y3 = botRight.Y;
        float x4 = botLeft.X;
        float y4 = botLeft.Y;

        var scaleX = (y1 * x2 * x4 - x1 * y2 * x4 + x1 * y3 * x4 - x2 * y3 * x4 - y1 * x2 * x3 + x1 * y2 * x3 - x1 * y4 * x3 + x2 * y4 * x3) / (x2 * y3 * width + y2 * x4 * width - y3 * x4 * width - x2 * y4 * width - y2 * width * x3 + y4 * width * x3);
        var skewX = (-x1 * x2 * y3 - y1 * x2 * x4 + x2 * y3 * x4 + x1 * x2 * y4 + x1 * y2 * x3 + y1 * x4 * x3 - y2 * x4 * x3 - x1 * y4 * x3) / (x2 * y3 * height + y2 * x4 * height - y3 * x4 * height - x2 * y4 * height - y2 * height * x3 + y4 * height * x3);
        var skewY = (-y1 * x2 * y3 + x1 * y2 * y3 + y1 * y3 * x4 - y2 * y3 * x4 + y1 * x2 * y4 - x1 * y2 * y4 - y1 * y4 * x3 + y2 * y4 * x3) / (x2 * y3 * width + y2 * x4 * width - y3 * x4 * width - x2 * y4 * width - y2 * width * x3 + y4 * width * x3);
        var scaleY = (-y1 * x2 * y3 - y1 * y2 * x4 + y1 * y3 * x4 + x1 * y2 * y4 - x1 * y3 * y4 + x2 * y3 * y4 + y1 * y2 * x3 - y2 * y4 * x3) / (x2 * y3 * height + y2 * x4 * height - y3 * x4 * height - x2 * y4 * height - y2 * height * x3 + y4 * height * x3);
        var persp0 = (x1 * y3 - x2 * y3 + y1 * x4 - y2 * x4 - x1 * y4 + x2 * y4 - y1 * x3 + y2 * x3) / (x2 * y3 * width + y2 * x4 * width - y3 * x4 * width - x2 * y4 * width - y2 * width * x3 + y4 * width * x3);
        var persp1 = (-y1 * x2 + x1 * y2 - x1 * y3 - y2 * x4 + y3 * x4 + x2 * y4 + y1 * x3 - y4 * x3) / (x2 * y3 * height + y2 * x4 * height - y3 * x4 * height - x2 * y4 * height - y2 * height * x3 + y4 * height * x3);
        float persp2 = 1;

        var persp = new SKMatrix(scaleX, skewX, x1, skewY, scaleY, y1, persp0, persp1, persp2);

        return persp.TryInvert(out var perspInv) ? perspInv : SKMatrix.Identity; // TODO - Check what's best to return
            // when not inv
    }
    #endregion

    #region GetRotateCropImage
    /// <summary>
    ///     Crops and rectifies a detected text quadrilateral.
    /// </summary>
    public static SKBitmap GetRotateCropImage(SKBitmap src, IReadOnlyList<SKPointI> box)
    {
        return GetRotateCropImage(src, box, out _);
    }
    #endregion

    #region GetRotateCropImage
    /// <summary>
    ///     Crops and rectifies a text quadrilateral and records its inverse-mapping context.
    /// </summary>
    public static SKBitmap GetRotateCropImage(SKBitmap src, IReadOnlyList<SKPointI> box, out CropContext context)
    {
        System.Diagnostics.Debug.Assert(box.Count == 4);

        var b0 = box[0];
        var b1 = box[1];
        var b2 = box[2];
        var b3 = box[3];

        // NOTE: must be independent `if`s (not `if/else if`) — a monotonically-decreasing
        // sequence would otherwise update `left` every iteration and never touch `right`,
        // leaving it at int.MinValue and producing a degenerate SKRectI below.
        ReadOnlySpan<int> collectX = [b0.X, b1.X, b2.X, b3.X];
        var left = int.MaxValue;
        var right = int.MinValue;
        foreach (var v in collectX)
        {
            if (v < left) left = v;

            if (v > right) right = v;
        }

        ReadOnlySpan<int> collectY = [b0.Y, b1.Y, b2.Y, b3.Y];
        var top = int.MaxValue;
        var bottom = int.MinValue;
        foreach (var v in collectY)
        {
            if (v < top) top = v;

            if (v > bottom) bottom = v;
        }

        var rect = new SKRectI(left, top, right, bottom);

        var info = src.Info;
        info.Width = rect.Width;
        info.Height = rect.Height;

        var imgCrop = new SKBitmap(info);
        if (!src.ExtractSubset(imgCrop, rect))
        {
            imgCrop.Dispose();
            throw new InvalidOperationException($"Could not extract image subset for rect {rect} from {src.Width}x{src.Height} source.");
        }

        ref var p0 = ref b0;
        p0.X -= left;
        p0.Y -= top;

        ref var p1 = ref b1;
        p1.X -= left;
        p1.Y -= top;

        ref var p2 = ref b2;
        p2.X -= left;
        p2.Y -= top;

        ref var p3 = ref b3;
        p3.X -= left;
        p3.Y -= top;

        var imgCropWidth = (int)Math.Sqrt((p0.X - p1.X) * (p0.X - p1.X) + (p0.Y - p1.Y) * (p0.Y - p1.Y));
        var imgCropHeight = (int)Math.Sqrt((p0.X - p3.X) * (p0.X - p3.X) + (p0.Y - p3.Y) * (p0.Y - p3.Y));

        var m = GetPerspectiveTransform(in p0, in p1, in p2, in p3, imgCropWidth, imgCropHeight);

        if (m.IsIdentity)
        {
            var rotated = imgCrop.Height >= imgCrop.Width * 1.5;
            context = new CropContext(
                left, top,
                imgCrop.Width, imgCrop.Height,
                SKMatrix.Identity, hasPerspective: false,
                rotated90: rotated);

            if (rotated)
            {
                var rotated90 = BitmapRotateClockWise90(imgCrop);
                imgCrop.Dispose();
                return rotated90;
            }

            return imgCrop;
        }

        var info2 = imgCrop.Info;
        info2.Width = imgCropWidth;
        info2.Height = imgCropHeight;

        var partImg = new SKBitmap(info2);
        using (var canvas = new SKCanvas(partImg))
        using (var image = SKImage.FromBitmap(imgCrop))
        {
            canvas.SetMatrix(m);
            canvas.DrawImage(image, 0, 0, WarpSampling);
            canvas.Restore();
        }
        imgCrop.Dispose();

        var rotated90Flag = partImg.Height >= partImg.Width * 1.5;
        context = new CropContext(
            left, top,
            partImg.Width, partImg.Height,
            m, hasPerspective: true,
            rotated90: rotated90Flag);

        if (rotated90Flag)
        {
            var rotated90 = BitmapRotateClockWise90(partImg);
            partImg.Dispose();
            return rotated90;
        }

        return partImg;
    }
    #endregion

    #region BitmapRotateClockWise180
    /// <summary>
    ///     Creates a copy of the image rotated by 180 degrees.
    /// </summary>
    public static SKBitmap BitmapRotateClockWise180(SKBitmap src)
    {
        var rotated = new SKBitmap(src.Info);

        using var canvas = new SKCanvas(rotated);
        using var image = SKImage.FromBitmap(src);
        canvas.Translate(rotated.Width, rotated.Height);
        canvas.RotateDegrees(180);
        canvas.DrawImage(image, 0, 0, WarpSampling);
        canvas.Restore();

        return rotated;
    }
    #endregion

    #region BitmapRotateClockWise90
    /// <summary>
    ///     Creates a copy of the image rotated 90 degrees clockwise.
    /// </summary>
    public static SKBitmap BitmapRotateClockWise90(SKBitmap src)
    {
        var info = src.Info;
        (info.Width, info.Height) = (info.Height, info.Width);

        var rotated = new SKBitmap(info);

        using var canvas = new SKCanvas(rotated);
        using var image = SKImage.FromBitmap(src);
        canvas.Translate(rotated.Width, 0);
        canvas.RotateDegrees(90);
        canvas.DrawImage(image, 0, 0, WarpSampling);
        canvas.Restore();

        return rotated;
    }
    #endregion

    #region BitmapRotateCounterClockWise90
    /// <summary>
    ///     Counter-clockwise 90° rotation matching <c>numpy.rot90</c> (k=1, default axes).
    ///     Used as the pre-recognition rotation for tall (vertical) crops, so that the
    ///     recognizer reads top-to-bottom characters in the same order as Python.
    /// </summary>
    public static SKBitmap BitmapRotateCounterClockWise90(SKBitmap src)
    {
        var info = src.Info;
        (info.Width, info.Height) = (info.Height, info.Width);

        var rotated = new SKBitmap(info);

        using var canvas = new SKCanvas(rotated);
        using var image = SKImage.FromBitmap(src);
        canvas.Translate(0, rotated.Height);
        canvas.RotateDegrees(-90);
        canvas.DrawImage(image, 0, 0, WarpSampling);
        canvas.Restore();

        return rotated;
    }
    #endregion
}