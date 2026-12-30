//
// RapidOcrSessionOptions.cs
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
using Microsoft.ML.OnnxRuntime;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Per-model ONNX Runtime <see cref="SessionOptions" /> used when loading the detector,
///     classifier and recognizer. Lets each model run on the execution provider that suits it,
///     e.g. CoreML for detection and recognition but plain CPU for the small classifier, where
///     the provider's overhead outweighs its gain.
/// </summary>
/// <remarks>
///     A <see langword="null" /> slot falls back to <see cref="RapidOcr.GetDefaultSessionOptions" />
///     with <see cref="NumThread" />; that fallback is created and disposed by
///     <see cref="RapidOcr" />. Options supplied here stay owned by the caller, who disposes them
///     once <c>InitModels</c> has returned (the sessions do not keep a reference to them). The same
///     instance may be used for several slots.
///     <para>
///         This is load-time configuration, unrelated to <see cref="RapidOcrOptions" />, which is passed
///         to each <c>Detect</c> call.
///     </para>
/// </remarks>
public sealed record RapidOcrSessionOptions
{
    #region Properties
    /// <summary>
    ///     Options for the detector session, or <see langword="null" /> for the default.
    /// </summary>
    public SessionOptions? Det { get; init; }

    /// <summary>
    ///     Options for the classifier session, or <see langword="null" /> for the default.
    /// </summary>
    public SessionOptions? Cls { get; init; }

    /// <summary>
    ///     Options for the recognizer session, or <see langword="null" /> for the default.
    /// </summary>
    public SessionOptions? Rec { get; init; }

    /// <summary>
    ///     Thread count for the default options built for any <see langword="null" /> slot.
    ///     0 lets ONNX Runtime choose. Ignored for slots with explicit options.
    /// </summary>
    public int NumThread { get; init; }
    #endregion
}
