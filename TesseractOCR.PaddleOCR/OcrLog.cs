//
// OcrLog.cs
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
using Microsoft.Extensions.Logging;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Provides shared diagnostic logging for OCR model loading.
/// </summary>
internal static class OcrLog
{
    #region LoadModel
    /// <summary>
    ///     Logs model initialization and preserves any exception raised by the loader.
    /// </summary>
    internal static void LoadModel(ILogger? logger, string stage, Action load)
    {
        logger?.LogInformation("Loading {ModelStage} model", stage);

        try
        {
            load();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogError(ex, "Failed to load {ModelStage} model", stage);
            throw;
        }

        logger?.LogInformation("Loaded {ModelStage} model", stage);
    }
    #endregion
}