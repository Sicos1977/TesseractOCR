//
// BaseApi.cs
//
// Author: Kees van Spelde <sicos2002@hotmail.com>
//
// Copyright 2012-2019 Charles Weld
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
using System.Runtime.InteropServices;
using System.Text;
using TesseractOCR.Enums;
using TesseractOCR.Internal;
using TesseractOCR.InteropDotNet;
#pragma warning disable CS1591

// ReSharper disable UnusedMember.Global
// ReSharper disable InconsistentNaming

namespace TesseractOCR.Interop;

/// <summary>
///     Provides managed access to the native Tesseract OCR APIs.
/// </summary>
/// <remarks>Initializes the native Leptonica and Tesseract runtimes on first use.</remarks>
internal static class TessApi
{
    #region Fields
    /// <summary>
    ///     Provides access to the native Tesseract API signatures.
    /// </summary>
    private static ITessApiSignatures native;
    #endregion

    #region Properties
    /// <summary>
    ///     Gets the native Tess API signatures.
    /// </summary>
    /// <remarks>The native API is initialized on first access.</remarks>
    public static ITessApiSignatures Native
    {
        get
        {
            if (native == null)
                Initialize();
            return native;
        }
    }
    #endregion

    #region BaseApiGetVersion
    /// <summary>
    ///     Gets the native Tesseract OCR library version.
    /// </summary>
    /// <returns>The native Tesseract OCR library version, or <see langword="null"/> if it is unavailable.</returns>
    public static string BaseApiGetVersion()
    {
        var versionHandle = Native.GetVersion();
        if (versionHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(versionHandle, Encoding.UTF8);
        return result;
    }
    #endregion

    #region BaseApiLoadedLanguages
    /// <summary>
    ///     Gets the languages loaded in the specified Tesseract base API.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract base API.</param>
    /// <returns>A list of the loaded languages.</returns>
    public static List<Language> BaseApiLoadedLanguages(HandleRef handle)
    {
        var languageHandle = Native.BaseAPIGetLoadedLanguagesAsVector(handle);
        var result = new List<Language>();
        var i = 0;
        var size = Marshal.SizeOf(typeof(IntPtr));
        var p = Marshal.ReadIntPtr(languageHandle, i);

        while (p != IntPtr.Zero)
        {
            var str = MarshalHelper.PtrToString(p, Encoding.UTF8);
            result.Add(LanguageHelper.StringToEnum(str));
            p = Marshal.ReadIntPtr(languageHandle, i += size);
        }

        return result;
    }
    #endregion

    #region BaseAPIGetAvailableLanguagesAsVector
    /// <summary>
    ///     Gets the available Tesseract languages.
    /// </summary>
    /// <param name="handle">A handle to the Tesseract API instance.</param>
    /// <returns>The available languages.</returns>
    public static List<Language> BaseAPIGetAvailableLanguagesAsVector(HandleRef handle)
    {
        var languageHandle = Native.BaseAPIGetAvailableLanguagesAsVector(handle);
        var result = new List<Language>();
        var i = 0;
        var size = Marshal.SizeOf(typeof(IntPtr));
        var p = Marshal.ReadIntPtr(languageHandle, i);

        while(p != IntPtr.Zero)
        {
            var str = MarshalHelper.PtrToString(p, Encoding.UTF8);
            result.Add(LanguageHelper.StringToEnum(str));
            p = Marshal.ReadIntPtr(languageHandle, i += size);
        }

        return result;
    }
    #endregion

    #region BaseApiGetHOcrText
    /// <summary>
    ///     Gets the hOCR text for a specified page.
    /// </summary>
    /// <param name="handle">The handle to the initialized API instance.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The hOCR text for the page, or null if no text is available.</returns>
    public static string BaseApiGetHOcrText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetHOcrTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetAltoText
    /// <summary>
    ///     Gets the ALTO-formatted OCR text for a page.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract API instance.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The ALTO-formatted OCR text, or null if the text is unavailable.</returns>
    public static string BaseApiGetAltoText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetAltoTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetTsvText
    /// <summary>
    ///     Gets the TSV text for the specified page.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract API instance.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The TSV text, or <see langword="null"/> if the text is unavailable.</returns>
    public static string BaseApiGetTsvText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetTsvTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetBoxText
    /// <summary>
    ///     Gets the recognized text in box format for the specified page.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract API instance.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The recognized text in box format, or <see langword="null"/> if no text is available.</returns>
    public static string BaseApiGetBoxText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetBoxTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetLSTMBoxText
    /// <summary>
    ///     Gets the LSTM box text for the specified page.
    /// </summary>
    /// <param name="handle">A handle to the Tesseract API instance.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The LSTM box text, or <see langword="null"/> if it is unavailable.</returns>
    public static string BaseApiGetLSTMBoxText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetLstmBoxTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetWordStrBoxText
    /// <summary>
    ///     Gets the word and string box text for the specified page.
    /// </summary>
    /// <param name="handle">A reference to the native API handle.</param>
    /// <param name="pageNum">The zero-based page number.</param>
    /// <returns>The word and string box text encoded as UTF-8, or <see langword="null"/> if no text is available.</returns>
    public static string BaseApiGetWordStrBoxText(HandleRef handle, int pageNum)
    {
        var txtHandle = Native.BaseApiGetWordStrBoxTextInternal(handle, pageNum);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetUNLVText
    /// <summary>
    ///     Retrieves the UNLV text for the specified Tesseract API handle.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract API instance.</param>
    /// <returns>The UNLV text, or <see langword="null"/> if no text is available.</returns>
    public static string BaseApiGetUnlvText(HandleRef handle)
    {
        var txtHandle = Native.BaseApiGetUnlvTextInternal(handle);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiGetStringVariable
    /// <summary>
    ///     Gets the value of a named string variable.
    /// </summary>
    /// <param name="handle">A handle that identifies the native API instance.</param>
    /// <param name="name">The name of the string variable.</param>
    /// <returns>The string variable value, or <see langword="null" /> when the variable is not available.</returns>
    public static string BaseApiGetStringVariable(HandleRef handle, string name)
    {
        var resultHandle = Native.BaseApiGetStringVariableInternal(handle, name);
        return resultHandle != IntPtr.Zero ? MarshalHelper.PtrToString(resultHandle, Encoding.UTF8) : null;
    }
    #endregion

    #region BaseApiGetUTF8Text
    /// <summary>
    ///     Gets the UTF-8 text associated with the specified handle.
    /// </summary>
    /// <remarks>The native text buffer is released after it is copied.</remarks>
    /// <param name="handle">The handle of the text to retrieve.</param>
    /// <returns>The UTF-8 text, or <see langword="null"/> when no text is associated with the handle.</returns>
    public static string BaseApiGetUTF8Text(HandleRef handle)
    {
        var txtHandle = Native.BaseApiGetUTF8TextInternal(handle);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region BaseApiInit
    /// <summary>
    ///     Initializes the Tesseract API with the specified language, mode, configuration files, and initial parameter
    /// values.
    /// </summary>
    /// <param name="handle">The handle of the Tesseract API instance.</param>
    /// <param name="datapath">The path to the traineddata files.</param>
    /// <param name="language">The language to load.</param>
    /// <param name="mode">The OCR engine mode.</param>
    /// <param name="configFiles">The configuration files to load.</param>
    /// <param name="initialValues">The initial variable names and values to set.</param>
    /// <param name="setOnlyNonDebugParams">Whether to set only parameters that are not debug parameters.</param>
    /// <returns>The result returned by the native initialization call.</returns>
    /// <exception cref="ArgumentException">A variable name is empty, a variable value is null, or a variable value type is unsupported.</exception>
    public static int BaseApiInit(HandleRef handle, string datapath, string language, int mode,
        IEnumerable<string> configFiles, IDictionary<string, object> initialValues, bool setOnlyNonDebugParams)
    {
        Guard.Require("handle", handle.Handle != IntPtr.Zero, "Handle for BaseApi, created through BaseApiCreate is required");
        Guard.RequireNotNullOrEmpty("language", language);
        Guard.RequireNotNull("configFiles", configFiles);
        Guard.RequireNotNull("initialValues", initialValues);

        var configFilesArray = new List<string>(configFiles).ToArray();
        var varNames = new string[initialValues.Count];
        var varValues = new string[initialValues.Count];
        var i = 0;

        foreach (var pair in initialValues)
        {
            Guard.Require("initialValues", !string.IsNullOrEmpty(pair.Key), "Variable must have a name");
            Guard.Require("initialValues", pair.Value != null, "Variable '{0}': The type '{1}' is not supported", pair.Key, pair.Value?.GetType());
            
            varNames[i] = pair.Key;

            if (TessConvert.TryToString(pair.Value, out var varValue))
                varValues[i] = varValue;
            else
                throw new ArgumentException(
                    $"Variable '{pair.Key}': The type '{pair.Value?.GetType()}' is not supported",
                    nameof(initialValues));
            i++;
        }

        return Native.BaseApiInit4(handle, datapath, language, mode,
            configFilesArray, configFilesArray.Length,
            varNames, varValues, new UIntPtr((uint)varNames.Length), setOnlyNonDebugParams);
    }
    #endregion

    #region BaseApiSetDebugVariable
    /// <summary>
    ///     Sets a Tesseract debug variable to the specified value.
    /// </summary>
    /// <param name="handle">The Tesseract API handle.</param>
    /// <param name="name">The name of the debug variable.</param>
    /// <param name="value">The value to assign to the debug variable.</param>
    /// <returns>The native API result.</returns>
    public static int BaseApiSetDebugVariable(HandleRef handle, string name, string value)
    {
        var valuePtr = IntPtr.Zero;
        try
        {
            valuePtr = MarshalHelper.StringToPtr(value, Encoding.UTF8);
            return Native.BaseApiSetDebugVariable(handle, name, valuePtr);
        }
        finally
        {
            if (valuePtr != IntPtr.Zero) Marshal.FreeHGlobal(valuePtr);
        }
    }
    #endregion

    #region BaseApiSetVariable
    /// <summary>
    ///     Sets a Base API variable.
    /// </summary>
    /// <param name="handle">The handle to the Tesseract instance.</param>
    /// <param name="name">The name of the variable.</param>
    /// <param name="value">The value to assign.</param>
    /// <returns>The result returned by the native Base API.</returns>
    public static int BaseApiSetVariable(HandleRef handle, string name, string value)
    {
        var valuePtr = IntPtr.Zero;

        try
        {
            valuePtr = MarshalHelper.StringToPtr(value, Encoding.UTF8);
            return Native.BaseApiSetVariable(handle, name, valuePtr);
        }
        finally
        {
            if (valuePtr != IntPtr.Zero) Marshal.FreeHGlobal(valuePtr);
        }
    }
    #endregion

    #region Initialize
    /// <summary>
    ///     Initializes the native Leptonica and Tesseract API runtime.
    /// </summary>
    /// <remarks>Subsequent calls have no effect after the native API instance is initialized.</remarks>
    public static void Initialize()
    {
        if (native != null) return;
        LeptonicaApi.Initialize();
        Helper.SetPath();
        native = InteropRuntimeImplementer.CreateInstance<ITessApiSignatures>();
    }
    #endregion

    #region ResultIteratorWordRecognitionLanguage
    /// <summary>
    ///     Gets the recognition language of the current word.
    /// </summary>
    /// <param name="handle">Handle to the result iterator.</param>
    /// <returns>The recognition language, or null if unavailable.</returns>
    public static string ResultIteratorWordRecognitionLanguage(HandleRef handle)
    {
        var txtHandle = Native.ResultIteratorWordRecognitionLanguageInternal(handle);

        return txtHandle != IntPtr.Zero
            ? MarshalHelper.PtrToString(txtHandle, Encoding.UTF8)
            : null;
    }
    #endregion

    #region ResultIteratorGetUTF8Text
    /// <summary>
    ///     Retrieves the UTF-8 text for the specified page iterator level.
    /// </summary>
    /// <param name="handle">A handle to the result iterator.</param>
    /// <param name="level">The page iterator level at which text is retrieved.</param>
    /// <returns>The UTF-8 text associated with the result iterator, or <see langword="null"/> if the text cannot be retrieved.</returns>
    public static string ResultIteratorGetUTF8Text(HandleRef handle, PageIteratorLevel level)
    {
        var txtHandle = Native.ResultIteratorGetUTF8TextInternal(handle, level);
        if (txtHandle == IntPtr.Zero) return null;
        var result = MarshalHelper.PtrToString(txtHandle, Encoding.UTF8);
        Native.DeleteText(txtHandle);
        return result;
    }
    #endregion

    #region ChoiceIteratorGetUTF8Text
    /// <summary>
    ///     Returns the null terminated UTF-8 encoded text string for the current choice
    /// </summary>
    /// <remarks>
    ///     NOTE: Unlike LTRResultIterator::GetUTF8Text, the return points to an
    ///     internal structure and should NOT be delete[]ed to free after use.
    /// </remarks>
    /// <param name="choiceIteratorHandle"></param>
    /// <returns>string</returns>
    internal static string ChoiceIteratorGetUTF8Text(HandleRef choiceIteratorHandle)
    {
        Guard.Require("choiceIteratorHandle", choiceIteratorHandle.Handle != IntPtr.Zero, "ChoiceIterator Handle cannot be a null IntPtr and is required");
        var txtChoiceHandle = Native.ChoiceIteratorGetUTF8TextInternal(choiceIteratorHandle);
        return MarshalHelper.PtrToString(txtChoiceHandle, Encoding.UTF8);
    }
    #endregion
}