//
// HandwritingRecognizer.cs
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
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using TesseractOCR.Pix;

namespace TesseractOCR.Handwriting.English;

/// <summary>
///     Finds text lines and reads English handwriting with the bundled PaddleOCR ONNX models.
/// </summary>
/// <remarks>
///     Reuse and dispose this recognizer to avoid reloading the models for each image.
/// </remarks>
public sealed class HandwritingRecognizer : IDisposable
{
    #region Fields
    /// <summary>
    ///     The input height of the recognition model.
    /// </summary>
    private const int LineHeight = 48;

    /// <summary>
    ///     The largest input width of the recognition model.
    /// </summary>
    private const int MaxLineWidth = 3200;

    /// <summary>
    ///     The text line detection session.
    /// </summary>
    private readonly InferenceSession _detection;

    /// <summary>
    ///     The text recognition session.
    /// </summary>
    private readonly InferenceSession _recognition;

    /// <summary>
    ///     The recognition characters; CTC class N maps to entry N - 1.
    /// </summary>
    private readonly List<string> _characters;

    /// <summary>
    ///     The optional logger used for model initialization and recognition.
    /// </summary>
    private readonly ILogger? _logger;
    #endregion

    #region Constructors
    /// <summary>
    ///     Loads the embedded models.
    /// </summary>
    public HandwritingRecognizer() : this(null)
    {
    }

    /// <summary>
    ///     Loads the embedded models with optional logging.
    /// </summary>
    /// <param name="logger">The logger used for model initialization and recognition.</param>
    public HandwritingRecognizer(ILogger? logger) : this(ReadResource("det.onnx"), ReadResource("rec.onnx"), ReadResource("dict.txt"), logger)
    {
    }

    /// <summary>
    ///     Loads other PaddleOCR ONNX models from disk, for example a newer or different export.
    /// </summary>
    /// <param name="detectionModelPath">The text line detection model.</param>
    /// <param name="recognitionModelPath">The CTC text recognition model.</param>
    /// <param name="dictionaryPath">The UTF-8 character dictionary of the recognition model.</param>
    /// <param name="logger">The logger used for model initialization and recognition.</param>
    public HandwritingRecognizer(string detectionModelPath, string recognitionModelPath, string dictionaryPath, ILogger? logger = null)
        : this(File.ReadAllBytes(detectionModelPath), File.ReadAllBytes(recognitionModelPath), File.ReadAllBytes(dictionaryPath), logger)
    {
    }

    /// <summary>
    ///     Creates the inference sessions.
    /// </summary>
    private HandwritingRecognizer(byte[] detectionModel, byte[] recognitionModel, byte[] dictionary, ILogger? logger)
    {
        _logger = logger;
        _characters = [];

        using (var reader = new StreamReader(new MemoryStream(dictionary), Encoding.UTF8))
        {
            while (reader.ReadLine() is { } line)
                _characters.Add(line);
        }

        InferenceSession? detection = null;
        InferenceSession? recognition = null;

        try
        {
            detection = new InferenceSession(detectionModel);
            recognition = new InferenceSession(recognitionModel);

            // PaddleOCR models append a space class after the dictionary entries
            var classes = recognition.OutputMetadata.Values.Single().Dimensions.Last();

            if (classes == _characters.Count + 2)
                _characters.Add(" ");
            else if (classes > 0 && classes != _characters.Count + 1)
                throw new InvalidOperationException($"The dictionary has {_characters.Count} entries but the recognition model has {classes} classes.");

            _detection = detection;
            _recognition = recognition;
            logger?.LogDebug("Loaded the handwriting models with {CharacterCount} characters.", _characters.Count);
        }
        catch (Exception exception)
        {
            detection?.Dispose();
            recognition?.Dispose();
            logger?.LogError(exception, "Failed to load the handwriting models.");
            throw;
        }
    }
    #endregion

    #region CreateWithEmbeddedDetector
    /// <summary>
    ///     Creates a recognizer using the embedded detector and the supplied PaddleOCR CTC model and UTF-8 dictionary.
    /// </summary>
    /// <param name="recognitionModel">The ONNX recognition model bytes.</param>
    /// <param name="dictionary">The UTF-8 character dictionary matching the recognition model.</param>
    /// <param name="logger">The optional logger used for model initialization and recognition.</param>
    public static HandwritingRecognizer CreateWithEmbeddedDetector(byte[] recognitionModel, byte[] dictionary, ILogger? logger = null)
    {
        if (recognitionModel == null)
            throw new ArgumentNullException(nameof(recognitionModel));

        if (dictionary == null)
            throw new ArgumentNullException(nameof(dictionary));

        return new HandwritingRecognizer(ReadResource("det.onnx"), recognitionModel, dictionary, logger);
    }
    #endregion

    #region ReadResource
    /// <summary>
    ///     Reads an embedded model resource.
    /// </summary>
    private static byte[] ReadResource(string name)
    {
        using var stream = typeof(HandwritingRecognizer).Assembly.GetManifestResourceStream("TesseractOCR.Handwriting.English." + name)
            ?? throw new InvalidOperationException($"The embedded resource '{name}' was not found.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
    #endregion

    #region Recognize
    /// <summary>
    ///     Finds and reads text lines, returned in reading order with source-image zones.
    /// </summary>
    /// <param name="image">The source image, which remains owned by the caller.</param>
    /// <param name="options">Optional detection and recognition settings.</param>
    /// <param name="logger">Overrides the recognizer's logger when non-null.</param>
    /// <remarks>
    ///     The models read any English text; they do not tell handwriting and print apart. Use the
    ///     ProcessWithHandwriting extension to skip text that Tesseract already reads confidently.
    /// </remarks>
    public IReadOnlyList<HandwritingResult> Recognize(Image image, HandwritingOptions? options = null, ILogger? logger = null)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        options ??= new HandwritingOptions();
        options.Validate();
        var width = image.Width;
        var height = image.Height;
        var pixels = HandwritingImage.ReadGrayscale(image);
        var zones = options.LineMode == HandwritingLineMode.SingleLine
            ? [new Rect(0, 0, width, height)]
            : Detect(pixels, width, height, options);

        return ReadLines(pixels, width, zones, options, logger ?? _logger);
    }

    /// <summary>
    ///     Reads known zones, for example form fields. <see cref="HandwritingOptions.LineMode" /> determines
    ///     whether a zone is read as one line or is first searched for lines.
    /// </summary>
    /// <param name="image">The source image, which remains owned by the caller.</param>
    /// <param name="zones">The zones in source-image pixels; they are clipped to the image.</param>
    /// <param name="options">Optional recognition settings.</param>
    /// <param name="logger">Overrides the recognizer's logger when non-null.</param>
    public IReadOnlyList<HandwritingResult> Recognize(Image image, IEnumerable<Rect> zones, HandwritingOptions? options = null, ILogger? logger = null)
    {
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        if (zones == null)
            throw new ArgumentNullException(nameof(zones));

        options ??= new HandwritingOptions();
        options.Validate();
        var width = image.Width;
        var height = image.Height;
        var clipped = zones.Select(zone => Rect.FromCoords(Math.Max(0, zone.X1), Math.Max(0, zone.Y1),
            Math.Min(width, zone.X2), Math.Min(height, zone.Y2))).Where(zone => zone is { Width: > 0, Height: > 0 }).ToList();

        var pixels = HandwritingImage.ReadGrayscale(image);

        if (options.LineMode != HandwritingLineMode.SingleLine)
            clipped = clipped.SelectMany(zone => FindLines(pixels, width, zone, options)).ToList();

        return ReadLines(pixels, width, clipped, options, logger ?? _logger);
    }
    #endregion

    #region FindLines
    /// <summary>
    ///     Returns the line zones inside a zone, in source-image coordinates.
    /// </summary>
    private List<Rect> FindLines(byte[] pixels, int imageWidth, Rect zone, HandwritingOptions options)
    {
        // The detection model misses text that touches the border, so add a white margin
        const int margin = 32;
        var width = zone.Width + 2 * margin;
        var height = zone.Height + 2 * margin;
        var crop = new byte[checked(width * height)];
        crop.AsSpan().Fill(255);

        for (var y = 0; y < zone.Height; y++)
            System.Array.Copy(pixels, (zone.Y1 + y) * imageWidth + zone.X1, crop, (y + margin) * width + margin, zone.Width);

        var lines = Detect(crop, width, height, options)
            .Select(line => Rect.FromCoords(
                zone.X1 + Math.Max(0, line.X1 - margin), zone.Y1 + Math.Max(0, line.Y1 - margin),
                zone.X1 + Math.Min(zone.Width, line.X2 - margin), zone.Y1 + Math.Min(zone.Height, line.Y2 - margin)))
            .Where(line => line is { Width: > 0, Height: > 0 })
            .ToList();

        if (options.LineMode == HandwritingLineMode.MultipleLines)
            return lines;

        if (lines.Count == 0)
            return [zone];

        // Boxes that overlap vertically are parts of the same line
        var top = lines.Min(line => line.Y1);
        var bottom = lines.Max(line => line.Y2);
        var singleLine = lines.All(line => lines.All(other => line.Y1 + line.Height / 2 < other.Y2 && other.Y1 < line.Y1 + line.Height / 2));

        if (!singleLine)
            return lines;

        // A small line in a large zone would be squashed when the whole zone is read
        return (bottom - top) * 2 < zone.Height
            ? [Rect.FromCoords(lines.Min(line => line.X1), top, lines.Max(line => line.X2), bottom)]
            : [zone];
    }
    #endregion

    #region Detect
    /// <summary>
    ///     Returns text line zones in source-image coordinates, in reading order.
    /// </summary>
    private List<Rect> Detect(byte[] pixels, int width, int height, HandwritingOptions options)
    {
        var scale = Math.Min(1f, (float)options.MaxDetectionSide / Math.Max(width, height));
        var inputWidth = Math.Max(32, (int)Math.Round(width * scale / 32) * 32);
        var inputHeight = Math.Max(32, (int)Math.Round(height * scale / 32) * 32);
        var resized = HandwritingImage.Resize(pixels, width, new Rect(0, 0, width, height), inputWidth, inputHeight);
        var tensor = new DenseTensor<float>([1, 3, inputHeight, inputWidth]);
        var buffer = tensor.Buffer.Span;
        var plane = resized.Length;

        for (var i = 0; i < plane; i++)
        {
            var value = resized[i] / 255f;
            buffer[i] = (value - 0.485f) / 0.229f;
            buffer[plane + i] = (value - 0.456f) / 0.224f;
            buffer[2 * plane + i] = (value - 0.406f) / 0.225f;
        }

        using var output = _detection.Run([NamedOnnxValue.CreateFromTensor(_detection.InputMetadata.Keys.Single(), tensor)]);
        var map = output.First().AsTensor<float>();

        if (map.Length != plane)
            throw new InvalidOperationException("The detection model returned an unexpected output shape.");

        var zones = HandwritingDecoder.FindRegions(map.ToArray(), inputWidth, inputHeight, options.BoxThreshold, options.UnclipRatio)
            .Select(box => Rect.FromCoords(box.X1 * width / inputWidth, box.Y1 * height / inputHeight,
                Math.Min(width, (int)Math.Ceiling((double)box.X2 * width / inputWidth)),
                Math.Min(height, (int)Math.Ceiling((double)box.Y2 * height / inputHeight))));

        return SortInReadingOrder(zones);
    }
    #endregion

    #region SortInReadingOrder
    /// <summary>
    ///     Sorts zones top to bottom and, for zones on the same line, left to right.
    /// </summary>
    private static List<Rect> SortInReadingOrder(IEnumerable<Rect> zones)
    {
        var lines = new List<List<Rect>>();

        foreach (var zone in zones.OrderBy(zone => zone.Y1 + zone.Height / 2))
        {
            var line = lines.LastOrDefault();

            if (line != null && zone.Y1 + zone.Height / 2 < line[0].Y2)
                line.Add(zone);
            else
                lines.Add([zone]);
        }

        return lines.SelectMany(line => line.OrderBy(zone => zone.X1)).ToList();
    }
    #endregion

    #region ReadLines
    /// <summary>
    ///     Runs recognition on every zone and keeps confident, non-empty results.
    /// </summary>
    private List<HandwritingResult> ReadLines(byte[] pixels, int width, List<Rect> zones, HandwritingOptions options, ILogger? logger)
    {
        var timer = Stopwatch.StartNew();
        var results = new List<HandwritingResult>();
        var inputName = _recognition.InputMetadata.Keys.Single();

        foreach (var zone in zones)
        {
            var lineWidth = Math.Max(16, Math.Min(MaxLineWidth, (int)Math.Ceiling((double)LineHeight * zone.Width / zone.Height)));
            var resized = HandwritingImage.Resize(pixels, width, zone, lineWidth, LineHeight);
            var tensor = new DenseTensor<float>([1, 3, LineHeight, lineWidth]);
            var buffer = tensor.Buffer.Span;
            var plane = resized.Length;

            for (var i = 0; i < plane; i++)
                buffer[i] = buffer[plane + i] = buffer[2 * plane + i] = resized[i] / 127.5f - 1;

            using var output = _recognition.Run([NamedOnnxValue.CreateFromTensor(inputName, tensor)]);
            var prediction = output.First().AsTensor<float>();

            if (prediction.Rank != 3 || prediction.Dimensions[2] != _characters.Count + 1)
                throw new InvalidOperationException("The recognition model returned an unexpected output shape.");

            var text = HandwritingDecoder.DecodeText(prediction.ToArray(), prediction.Dimensions[1], _characters, out var confidence);

            if (text.Length > 0 && confidence >= options.ConfidenceThreshold)
                results.Add(new HandwritingResult(text, confidence, zone));
        }

        logger?.LogInformation("Read {LineCount} of {ZoneCount} text zone(s) in {ElapsedMilliseconds} ms.", results.Count, zones.Count, timer.ElapsedMilliseconds);
        return results;
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Releases the ONNX inference sessions.
    /// </summary>
    public void Dispose()
    {
        _detection.Dispose();
        _recognition.Dispose();
    }
    #endregion
}
