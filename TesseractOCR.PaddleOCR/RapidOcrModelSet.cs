//
// RapidOcrModelSet.cs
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
namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Describes a complete set of OCR models (detector, classifier, recognizer and the
///     recognizer's character dictionary) plus the detector's pixel-space normalization.
///     Use the static presets to pick the bundled PP-OCRv5 Latin or PP-OCRv6 tiny, small
///     and medium models, or build a custom set pointing at your own files.
/// </summary>
/// <remarks>
///     Preset paths are resolved relative to the application base directory under
///     <c>models/&lt;version&gt;/</c>, matching how <see cref="RapidOcr" /> resolves its
///     default model constants. The PP-OCRv6 presets reuse the PP-OCRv5 classifier model,
///     because PP-OCRv6 ships no classifier of its own.
/// </remarks>
public sealed record RapidOcrModelSet
{
    #region Fields and Properties
    /// <summary>
    ///     Path to the detector (DBNet) ONNX model.
    /// </summary>
    public required string DetModelPath { get; init; }

    /// <summary>
    ///     Path to the angle classifier ONNX model.
    /// </summary>
    public required string ClsModelPath { get; init; }

    /// <summary>
    ///     Path to the recognizer (CRNN) ONNX model.
    /// </summary>
    public required string RecModelPath { get; init; }

    /// <summary>
    ///     Path to the recognizer's character dictionary (keys) file.
    /// </summary>
    public required string KeysPath { get; init; }

    /// <summary>
    ///     Detector normalization mean, in pixel space (e.g. 0.5 maps to 127.5).
    ///     PP-OCRv5 uses ImageNet means; PP-OCRv6 uses 127.5.
    /// </summary>
    public required IReadOnlyList<float> DetMean { get; init; }

    /// <summary>
    ///     Detector normalization std, in pixel space (NOT pre-inverted). PP-OCRv5 uses
    ///     ImageNet stds; PP-OCRv6 uses 127.5.
    /// </summary>
    public required IReadOnlyList<float> DetStd { get; init; }

    /// <summary>
    ///     ImageNet detector mean in pixel space.
    /// </summary>
    private static readonly IReadOnlyList<float> ImageNetMean = Array.AsReadOnly(new[] { 0.485F * 255F, 0.456F * 255F, 0.406F * 255F });

    /// <summary>
    ///     ImageNet detector standard deviation in pixel space.
    /// </summary>
    private static readonly IReadOnlyList<float> ImageNetStd = Array.AsReadOnly(new[] { 0.229F * 255F, 0.224F * 255F, 0.225F * 255F });

    /// <summary>
    ///     PP-OCRv6 detector mean in pixel space.
    /// </summary>
    private static readonly IReadOnlyList<float> HalfMean = Array.AsReadOnly(new[] { 127.5F, 127.5F, 127.5F });

    /// <summary>
    ///     PP-OCRv6 detector standard deviation in pixel space.
    /// </summary>
    private static readonly IReadOnlyList<float> HalfStd = Array.AsReadOnly(new[] { 127.5F, 127.5F, 127.5F });

    /// <summary>
    ///     Filename of the classifier shared by the presets.
    /// </summary>
    private const string V5ClsModel = "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx";

    /// <summary>
    ///     The bundled PP-OCRv5 latin models (the library default).
    /// </summary>
    public static RapidOcrModelSet PpocRv5Latin { get; } = new()
    {
        DetModelPath = V5("ch_PP-OCRv5_mobile_det.onnx"),
        ClsModelPath = V5(V5ClsModel),
        RecModelPath = V5("latin_PP-OCRv5_rec_mobile_infer.onnx"),
        KeysPath = V5("ppocrv5_latin_dict.txt"),
        DetMean = ImageNetMean,
        DetStd = ImageNetStd
    };

    /// <summary>
    ///     PP-OCRv6 tiny models (smallest, fastest, lowest accuracy).
    /// </summary>
    public static RapidOcrModelSet PpocRv6Tiny { get; } = new()
    {
        DetModelPath = V6("PP-OCRv6_det_tiny.onnx"),
        ClsModelPath = V5(V5ClsModel),
        RecModelPath = V6("PP-OCRv6_rec_tiny.onnx"),
        KeysPath = V6("ppocrv6_tiny_dict.txt"),
        DetMean = HalfMean,
        DetStd = HalfStd
    };

    /// <summary>
    ///     PP-OCRv6 small models (balanced size/accuracy, the v6 default).
    /// </summary>
    public static RapidOcrModelSet PpocRv6Small { get; } = new()
    {
        DetModelPath = V6("PP-OCRv6_det_small.onnx"),
        ClsModelPath = V5(V5ClsModel),
        RecModelPath = V6("PP-OCRv6_rec_small.onnx"),
        KeysPath = V6("ppocrv6_dict.txt"),
        DetMean = HalfMean,
        DetStd = HalfStd
    };

    /// <summary>
    ///     PP-OCRv6 medium models (largest, most accurate, slowest).
    /// </summary>
    public static RapidOcrModelSet PpocRv6Medium { get; } = new()
    {
        DetModelPath = V6("PP-OCRv6_det_medium.onnx"),
        ClsModelPath = V5(V5ClsModel),
        RecModelPath = V6("PP-OCRv6_rec_medium.onnx"),
        KeysPath = V6("ppocrv6_dict.txt"),
        DetMean = HalfMean,
        DetStd = HalfStd
    };
    #endregion

    #region V5
    /// <summary>
    ///     Builds a path to a PP-OCRv5 model file.
    /// </summary>
    private static string V5(string fileName) => Path.Combine(AppContext.BaseDirectory, RapidOcr.ModelsFolderName, "v5", fileName);
    #endregion

    #region V6
    /// <summary>
    ///     Builds a path to a PP-OCRv6 model file.
    /// </summary>
    private static string V6(string fileName) => Path.Combine(AppContext.BaseDirectory, RapidOcr.ModelsFolderName, "v6", fileName);
    #endregion
}
