//
// PaddleOcrService.cs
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

using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Owns initialized PaddleOCR models and serializes access to the shared pipeline.
/// </summary>
public sealed class PaddleOcrService : IDisposable
{
    #region Fields
    private readonly RapidOcr _ocr;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _disposed;
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates and initializes a reusable OCR pipeline.
    /// </summary>
    internal PaddleOcrService(ILogger? logger, Action<RapidOcr>? initialize)
    {
        _ocr = new RapidOcr(logger);
        try
        {
            if (initialize == null)
                _ocr.InitModels();
            else
                initialize(_ocr);
        }
        catch
        {
            _ocr.Dispose();
            throw;
        }
    }
    #endregion

    #region Detect
    /// <summary>
    ///     Recognizes an image using the shared models.
    /// </summary>
    public OcrResult Detect(SKBitmap image, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(options);
        return Execute(() => _ocr.Detect(image, options, cancellationToken), cancellationToken);
    }

    /// <summary>
    ///     Recognizes an image file using the shared models.
    /// </summary>
    public OcrResult Detect(string path, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(options);
        return Execute(() => _ocr.Detect(path, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region DetectAsync
    /// <summary>
    ///     Recognizes an image asynchronously while retaining caller ownership of the bitmap.
    /// </summary>
    public Task<OcrResult> DetectAsync(SKBitmap image, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(options);
        return ExecuteAsync(() => _ocr.DetectAsync(image, options, cancellationToken), cancellationToken);
    }

    /// <summary>
    ///     Recognizes an image file asynchronously.
    /// </summary>
    public Task<OcrResult> DetectAsync(string path, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(options);
        return ExecuteAsync(() => _ocr.DetectAsync(path, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region DetectBoxes
    /// <summary>
    ///     Detects text boxes without running recognition.
    /// </summary>
    public IReadOnlyList<TextBox> DetectBoxes(SKBitmap image, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(options);
        return Execute(() => _ocr.DetectBoxes(image, options, cancellationToken), cancellationToken);
    }

    /// <summary>
    ///     Detects text boxes in an image file without running recognition.
    /// </summary>
    public IReadOnlyList<TextBox> DetectBoxes(string path, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(options);
        return Execute(() => _ocr.DetectBoxes(path, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region DetectBoxesAsync
    /// <summary>
    ///     Detects text boxes asynchronously.
    /// </summary>
    public Task<IReadOnlyList<TextBox>> DetectBoxesAsync(SKBitmap image, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(options);
        return ExecuteAsync(() => _ocr.DetectBoxesAsync(image, options, cancellationToken), cancellationToken);
    }

    /// <summary>
    ///     Detects text boxes in an image file asynchronously.
    /// </summary>
    public Task<IReadOnlyList<TextBox>> DetectBoxesAsync(string path, RapidOcrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(options);
        return ExecuteAsync(() => _ocr.DetectBoxesAsync(path, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region ReplaceUncertainWords
    /// <summary>
    ///     Combines Tesseract hOCR and PaddleOCR results using the shared models.
    /// </summary>
    public string ReplaceUncertainWords(SKBitmap image, string tesseractHocr, float confidenceThreshold = 0.8f,
        RapidOcrOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(tesseractHocr);
        return Execute(() => _ocr.ReplaceUncertainWords(image, tesseractHocr, confidenceThreshold, options, cancellationToken), cancellationToken);
    }
    #endregion

    #region Execute
    /// <summary>
    ///     Runs an operation exclusively against the initialized pipeline.
    /// </summary>
    private T Execute<T>(Func<T> operation, CancellationToken cancellationToken)
    {
        _gate.Wait(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return operation();
        }
        finally
        {
            _gate.Release();
        }
    }
    #endregion

    #region ExecuteAsync
    /// <summary>
    ///     Asynchronously waits for exclusive access and completes the operation.
    /// </summary>
    private async Task<T> ExecuteAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
    #endregion

    #region Dispose
    /// <summary>
    ///     Waits for active recognition and releases the shared models.
    /// </summary>
    public void Dispose()
    {
        _gate.Wait();
        try
        {
            if (_disposed)
                return;
            _disposed = true;
            _ocr.Dispose();
        }
        finally
        {
            _gate.Release();
        }
    }
    #endregion
}
