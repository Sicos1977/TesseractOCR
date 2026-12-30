//
// BarcodeService.cs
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
using Microsoft.Extensions.Logging;
using TesseractOCR.Pix;
using BarcodeFormat = ZXingCpp.BarcodeFormat;
using NativeBarcodeReader = ZXingCpp.BarcodeReader;

namespace TesseractOCR.Barcodes;

/// <summary>A thread-safe barcode service that reuses its default native reader.</summary>
/// <remarks>The service serializes calls and owns its native reader. Callers retain ownership of images and options.</remarks>
public sealed class BarcodeService : IBarcodeReader, IDisposable
{
    #region Fields
    private readonly object _sync = new();
    private NativeBarcodeReader? _defaultReader;
    private bool _disposed;
    private bool _inUse;
    #endregion

    #region ReadBarcodes
    /// <summary>Decodes an image with default settings or a format filter.</summary>
    public IReadOnlyList<BarcodeResult> ReadBarcodes(Image image, IEnumerable<BarcodeFormat>? formats = null, bool tryHarder = false, ILogger? logger = null)
    {
        lock (_sync)
        {
            BeginRead();
            try
            {
                if (image == null)
                    throw new ArgumentNullException(nameof(image));

                var options = new BarcodeReadOptions { TryHarder = tryHarder };
                if (formats != null || tryHarder)
                    return BarcodeExtensions.ReadBarcodesCore(image, options, formats, logger, null);

                _defaultReader ??= BarcodeExtensions.CreateReader(options, null);
                return BarcodeExtensions.ReadBarcodesCore(image, options, null, logger, _defaultReader);
            }
            finally
            {
                _inUse = false;
            }
        }
    }

    /// <summary>Decodes an image with per-call options and an optional format filter.</summary>
    public IReadOnlyList<BarcodeResult> ReadBarcodes<TOptions>(Image image, TOptions options, IEnumerable<BarcodeFormat>? formats, ILogger? logger = null) where TOptions : BarcodeReadOptions
    {
        lock (_sync)
        {
            BeginRead();
            try
            {
                return BarcodeExtensions.ReadBarcodesCore(image, options, formats, logger, null);
            }
            finally
            {
                _inUse = false;
            }
        }
    }
    #endregion

    #region Dispose
    /// <summary>Releases the native reader after any active call completes.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            if (_inUse)
                throw new InvalidOperationException("Cannot dispose the barcode service from an active read callback.");

            _disposed = true;
            _defaultReader?.Dispose();
            _defaultReader = null;
        }
    }
    #endregion

    #region BeginRead
    /// <summary>Rejects calls after disposal or recursive calls from a read callback.</summary>
    private void BeginRead()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(BarcodeService));
        if (_inUse)
            throw new InvalidOperationException("Recursive barcode reads are not supported.");
        _inUse = true;
    }
    #endregion
}
