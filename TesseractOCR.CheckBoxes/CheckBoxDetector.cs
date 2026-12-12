//
// CheckBoxDetector.cs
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
using System.IO;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using TesseractOCR.Pix;

namespace TesseractOCR.CheckBoxes;

/// <summary>Detects checked and unchecked checkboxes using the bundled ONNX model.</summary>
/// <remarks>Reuse and dispose this detector to avoid reloading the model for each image.</remarks>
public sealed class CheckBoxDetector : IDisposable
{
    #region Fields
    private const int Size = 1024;
    private const int Stride = 820;
    private readonly InferenceSession _session;
    private readonly string _inputName;
    #endregion

    #region Constructor
    /// <summary>Loads the embedded checkbox detection model.</summary>
    public CheckBoxDetector()
    {
        using var stream = typeof(CheckBoxDetector).Assembly.GetManifestResourceStream("TesseractOCR.CheckBoxes.checkbox_yolo12n.onnx")
            ?? throw new InvalidOperationException("The embedded checkbox model was not found.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        _session = new InferenceSession(memory.ToArray());
        _inputName = _session.InputMetadata.Keys.Single();
    }
    #endregion

    #region Detect
    /// <summary>Detects checkboxes in the source image, returning source-image coordinates.</summary>
    /// <param name="image">The source image, which remains owned by the caller.</param>
    /// <param name="options">Optional confidence and overlap thresholds.</param>
    public IReadOnlyList<CheckBoxResult> Detect(Image image, CheckBoxOptions? options = null)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));
        options ??= new CheckBoxOptions();
        options.Validate();
        var pixels = CheckBoxImage.ReadGrayscale(image);
        var results = new List<CheckBoxResult>();
        foreach (var y in TilePositions(image.Height))
        foreach (var x in TilePositions(image.Width))
            DetectTile(pixels, image.Width, image.Height, x, y, options.ConfidenceThreshold, results);
        return SuppressOverlaps(results, options.NmsThreshold);
    }
    #endregion

    #region TilePositions
    /// <summary>Returns unique overlapping tile origins, including the final image edge.</summary>
    private static IEnumerable<int> TilePositions(int length)
    {
        var last = Math.Max(0, length - Size);
        for (var position = 0; position < last; position += Stride)
            yield return position;
        yield return last;
    }
    #endregion

    #region DetectTile
    /// <summary>Runs inference on one letterboxed tile and maps detections to image coordinates.</summary>
    private void DetectTile(byte[] pixels, int imageWidth, int imageHeight, int offsetX, int offsetY,
        float threshold, List<CheckBoxResult> results)
    {
        var width = Math.Min(Size, imageWidth - offsetX);
        var height = Math.Min(Size, imageHeight - offsetY);
        var scale = Math.Min((float)Size / width, (float)Size / height);
        var resizedWidth = Math.Max(1, (int)Math.Round(width * scale));
        var resizedHeight = Math.Max(1, (int)Math.Round(height * scale));
        var padX = (Size - resizedWidth) / 2;
        var padY = (Size - resizedHeight) / 2;
        var tensor = new DenseTensor<float>(new[] { 1, 3, Size, Size });
        tensor.Buffer.Span.Fill(114f / 255f);
        var plane = Size * Size;
        var buffer = tensor.Buffer.Span;
        for (var y = 0; y < resizedHeight; y++)
        {
            var sourceY = Math.Max(0, Math.Min(height - 1, (y + 0.5f) * height / resizedHeight - 0.5f));
            var y0 = (int)sourceY;
            var y1 = Math.Min(y0 + 1, height - 1);
            var fy = sourceY - y0;
            for (var x = 0; x < resizedWidth; x++)
            {
                var sourceX = Math.Max(0, Math.Min(width - 1, (x + 0.5f) * width / resizedWidth - 0.5f));
                var x0 = (int)sourceX;
                var x1 = Math.Min(x0 + 1, width - 1);
                var fx = sourceX - x0;
                var top = pixels[(offsetY + y0) * imageWidth + offsetX + x0] * (1 - fx) + pixels[(offsetY + y0) * imageWidth + offsetX + x1] * fx;
                var bottom = pixels[(offsetY + y1) * imageWidth + offsetX + x0] * (1 - fx) + pixels[(offsetY + y1) * imageWidth + offsetX + x1] * fx;
                var value = (top * (1 - fy) + bottom * fy) / 255f;
                var index = (y + padY) * Size + x + padX;
                buffer[index] = buffer[plane + index] = buffer[2 * plane + index] = value;
            }
        }

        using var output = _session.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) });
        var prediction = output.Single().AsTensor<float>();
        if (prediction.Rank != 3 || prediction.Dimensions[0] != 1 || prediction.Dimensions[1] != 6)
            throw new InvalidOperationException("The checkbox model returned an unexpected output shape.");
        for (var i = 0; i < prediction.Dimensions[2]; i++)
        {
            var checkedScore = prediction[0, 4, i];
            var uncheckedScore = prediction[0, 5, i];
            var confidence = Math.Max(checkedScore, uncheckedScore);
            if (float.IsNaN(confidence) || confidence < threshold || confidence > 1)
                continue;
            var cx = prediction[0, 0, i];
            var cy = prediction[0, 1, i];
            var w = prediction[0, 2, i];
            var h = prediction[0, 3, i];
            if (float.IsNaN(cx) || float.IsNaN(cy) || float.IsNaN(w) || float.IsNaN(h) ||
                float.IsInfinity(cx) || float.IsInfinity(cy) || float.IsInfinity(w) || float.IsInfinity(h) || w <= 0 || h <= 0)
                continue;
            var x1 = (int)Math.Floor(Math.Max(0, Math.Min(width, (cx - w / 2 - padX) / scale))) + offsetX;
            var y1 = (int)Math.Floor(Math.Max(0, Math.Min(height, (cy - h / 2 - padY) / scale))) + offsetY;
            var x2 = (int)Math.Ceiling(Math.Max(0, Math.Min(width, (cx + w / 2 - padX) / scale))) + offsetX;
            var y2 = (int)Math.Ceiling(Math.Max(0, Math.Min(height, (cy + h / 2 - padY) / scale))) + offsetY;
            if (x2 > x1 && y2 > y1)
                results.Add(new CheckBoxResult(checkedScore >= uncheckedScore, confidence, Rect.FromCoords(x1, y1, x2, y2)));
        }
    }
    #endregion

    #region SuppressOverlaps
    /// <summary>Suppresses overlapping detections, regardless of their predicted state.</summary>
    internal static IReadOnlyList<CheckBoxResult> SuppressOverlaps(IEnumerable<CheckBoxResult> results, float threshold)
    {
        var accepted = new List<CheckBoxResult>();
        foreach (var candidate in results.OrderByDescending(result => result.Confidence))
        {
            var box = candidate.BoundingBox;
            if (accepted.Any(other => IntersectionOverUnion(box, other.BoundingBox) > threshold))
                continue;
            accepted.Add(candidate);
        }
        return accepted.OrderBy(result => result.BoundingBox.Y1).ThenBy(result => result.BoundingBox.X1).ToArray();
    }
    #endregion

    #region IntersectionOverUnion
    /// <summary>Computes the intersection over union of two bounding rectangles.</summary>
    private static double IntersectionOverUnion(Rect a, Rect b)
    {
        var width = Math.Max(0, Math.Min(a.X2, b.X2) - Math.Max(a.X1, b.X1));
        var height = Math.Max(0, Math.Min(a.Y2, b.Y2) - Math.Max(a.Y1, b.Y1));
        var intersection = (double)width * height;
        return intersection / ((double)a.Width * a.Height + (double)b.Width * b.Height - intersection);
    }
    #endregion

    #region Dispose
    /// <summary>Releases the ONNX inference session.</summary>
    public void Dispose() => _session.Dispose();
    #endregion
}
