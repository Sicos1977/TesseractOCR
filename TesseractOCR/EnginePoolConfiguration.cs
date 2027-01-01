//
// EnginePoolConfiguration.cs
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
using System.Text;
using TesseractOCR.Enums;
using TesseractOCR.Internal;

namespace TesseractOCR;

/// <summary>
///     Immutable initialization settings and file snapshots for a provider-owned pool.</summary>
/// <remarks>
///     Configuration files and user words are copied when this object is constructed. Only explicitly
///     supported instance-local variables are accepted; process-global and unverified variables are rejected.
///     Language expressions are sorted and deduplicated as in <see cref="EnginePoolProvider.GetPool(string)"/>.
/// </remarks>
public sealed class EnginePoolConfiguration
{
    #region Fields
    /// <summary>
    ///     Names of Tesseract variables supported by the engine pool configuration.
    /// </summary>
    private static readonly HashSet<string> SupportedVariables = new(StringComparer.Ordinal)
    {
        "load_system_dawg", "load_freq_dawg", "tessedit_char_whitelist", "tessedit_char_blacklist",
        "hocr_char_boxes", "preserve_interword_spaces"
    };

    /// <summary>
    ///     The initial engine options.
    /// </summary>
    private readonly Dictionary<string, object> _initialOptions;

    /// <summary>
    ///     Contains the configuration files.
    /// </summary>
    private readonly byte[][] _configFiles;

    /// <summary>
    ///     The words supplied by the user.
    /// </summary>
    private readonly byte[] _userWords;
    #endregion

    #region Properties
    /// <summary>
    ///     Gets the absolute traineddata directory.
    /// </summary>
    public string DataPath { get; }

    /// <summary>
    ///     Gets the normalized recognition languages.
    /// </summary>
    public string Languages { get; }

    /// <summary>
    ///     Gets the engine mode.
    /// </summary>
    public EngineMode EngineMode { get; }

    /// <summary>
    ///     Gets whether only non-debug variables are set during initialization.
    /// </summary>
    public bool SetOnlyNonDebugVariables { get; }

    /// <summary>
    ///     Gets the key.
    /// </summary>
    internal string Key { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Snapshots initialization options, configuration files and optional UTF-8 user words.
    /// </summary>
    /// <param name="dataPath">Directory containing traineddata files.</param>
    /// <param name="languages">Plus-separated language expression.</param>
    /// <param name="engineMode">Tesseract engine mode.</param>
    /// <param name="configFiles">Configuration file paths or names in tessdata/configs or tessdata/tessconfigs.</param>
    /// <param name="initialOptions">Supported initial variables. A user_words_file value is read and snapshotted.</param>
    /// <param name="setOnlyNonDebugVariables">Whether to set only non-debug initialization variables.</param>
    /// <param name="userWords">Optional contents of a UTF-8 user words file; mutually exclusive with user_words_file.</param>
    public EnginePoolConfiguration(string dataPath, string languages, EngineMode engineMode = EngineMode.Default,
        IEnumerable<string> configFiles = null, IDictionary<string, object> initialOptions = null,
        bool setOnlyNonDebugVariables = false, string userWords = null)
    {
        var effectivePath = string.IsNullOrEmpty(dataPath) 
                ? Environment.GetEnvironmentVariable("TESSDATA_PREFIX") 
                : dataPath;

        if (string.IsNullOrWhiteSpace(effectivePath))
            throw new ArgumentException("A data path or TESSDATA_PREFIX is required.", nameof(dataPath));

        DataPath = Path.GetFullPath(effectivePath.Trim());
        Languages = EnginePoolProvider.NormalizeLanguages(languages);
        EngineMode = engineMode;
        SetOnlyNonDebugVariables = setOnlyNonDebugVariables;
        _initialOptions = new Dictionary<string, object>(StringComparer.Ordinal);

        var words = userWords == null ? null : new UTF8Encoding(false, true).GetBytes(userWords);

        if (initialOptions != null)
        {
            foreach (var option in initialOptions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                if (option.Key == "user_words_file")
                {
                    if (words != null)
                        throw new ArgumentException("Specify user words only once.", nameof(initialOptions));
                    if (option.Value is not string path || string.IsNullOrWhiteSpace(path))
                        throw new ArgumentException("user_words_file must be a non-empty path.", nameof(initialOptions));
                    words = File.ReadAllBytes(path);
                    continue;
                }

                ValidateVariable(option.Key);

                if (!TessConvert.TryToString(option.Value, out var value))
                    throw new ArgumentException($"Unsupported value for '{option.Key}'.", nameof(initialOptions));

                ValidateValue(option.Key, value);
                _initialOptions.Add(option.Key, value);
            }
        }

        if (words != null)
        {
            var text = new UTF8Encoding(false, true).GetString(words);

            if (text.IndexOf('\0') >= 0 || (text.Length != 0 && text[0] == '\uFEFF'))
                throw new ArgumentException("User words must be UTF-8 without a BOM or null characters.", nameof(userWords));
        }

        _userWords = words;
        _configFiles = [.. (configFiles ?? []).Select(ReadConfiguration)];
        Key = CreateKey();
    }
    #endregion

    #region ReadConfiguration
    /// <summary>
    ///     Reads and validates one configuration file before it can affect native global state.
    /// </summary>
    private byte[] ReadConfiguration(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith("+", StringComparison.Ordinal) || name.StartsWith("-", StringComparison.Ordinal))
            throw new ArgumentException("A configuration file must have an unprefixed path or name.", nameof(name));

        var path = Path.Combine(DataPath, "configs", name);
        
        if (!File.Exists(path))
            path = Path.Combine(DataPath, "tessconfigs", name);
        
        if (!File.Exists(path))
            path = name;
        
        var bytes = File.ReadAllBytes(path);
        var text = new UTF8Encoding(false, true).GetString(bytes);
        
        if (text.Length > 0 && text[0] == '\uFEFF')
            throw new ArgumentException("Configuration files must be UTF-8 without a BOM.", nameof(name));
        
        using var reader = new StringReader(text);

        while (reader.ReadLine() is { } line)
        {
            if (line.IndexOf('\0') >= 0 || Encoding.UTF8.GetByteCount(line) > 200)
                throw new ArgumentException($"Configuration line in '{name}' is invalid or too long.", nameof(name));

            if (line.Length == 0 || line[0] == '#')
                continue;

            var separator = line.IndexOfAny([' ', '\t']);

            if (separator <= 0 || string.IsNullOrWhiteSpace(line.Substring(separator)))
                throw new ArgumentException($"Invalid configuration line in '{name}'.", nameof(name));

            var variable = line.Substring(0, separator);
            
            ValidateVariable(variable);
            ValidateValue(variable, line.Substring(separator).Trim());
        }
        return bytes;
    }
    #endregion

    #region ValidateVariable
    /// <summary>
    ///     Rejects variables not verified to be local to an engine.
    /// </summary>
    private static void ValidateVariable(string name)
    {
        if (name == null || !SupportedVariables.Contains(name))
            throw new ArgumentException($"Initialization variable '{name}' is not supported by engine pools.");
    }
    #endregion

    #region ValidateValue
    /// <summary>
    ///     Rejects values that native initialization would silently ignore or truncate.
    /// </summary>
    private static void ValidateValue(string name, string value)
    {
        if (value == null || value.IndexOf('\0') >= 0)
            throw new ArgumentException($"Invalid value for '{name}'.");

        switch (name)
        {
            case "tessedit_char_whitelist":
            case "tessedit_char_blacklist":
                return;

            case "preserve_interword_spaces":
            {
                if (value != "0" && value != "1")
                    throw new ArgumentException($"Variable '{name}' requires 0 or 1.");
                break;
            }

            default:
            {
                if (value != "0" && value != "1" && !string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Variable '{name}' requires a boolean value.");
                break;
            }
        }
    }
    #endregion

    #region CreateKey
    /// <summary>
    ///     Encodes every initialization input without ambiguous separators.
    /// </summary>
    private string CreateKey()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            writer.Write(DataPath);
            writer.Write(Languages);
            writer.Write((int)EngineMode);
            writer.Write(SetOnlyNonDebugVariables);
            writer.Write(_initialOptions.Count);

            foreach (var option in _initialOptions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.Write(option.Key);
                writer.Write((string)option.Value);
            }

            writer.Write(_configFiles.Length);
            
            foreach (var file in _configFiles)
            {
                writer.Write(file.Length);
                writer.Write(file);
            }
            
            writer.Write(_userWords != null);

            if (_userWords == null) 
                return Convert.ToBase64String(stream.ToArray());

            writer.Write(_userWords.Length);
            writer.Write(_userWords);
        }

        return Convert.ToBase64String(stream.ToArray());
    }
    #endregion

    #region Materialize
    /// <summary>
    ///     Creates pool-owned files from the snapshots and returns native initialization inputs.
    /// </summary>
    internal (string Directory, string[] ConfigFiles, Dictionary<string, object> Options) Materialize()
    {
        var options = new Dictionary<string, object>(_initialOptions, StringComparer.Ordinal);

        if (_configFiles.Length == 0 && _userWords == null)
            return (null, [], options);

        var directory = Path.Combine(Path.GetTempPath(), $"TesseractOCR-pool-{Guid.NewGuid():N}");
        
        Directory.CreateDirectory(directory);

        var files = new List<string>();
        var complete = false;

        try
        {
            for (var index = 0; index < _configFiles.Length; index++)
            {
                var path = Path.Combine(directory, $"config-{index}");
                files.Add(path);
                File.WriteAllBytes(path, _configFiles[index]);
            }

            if (_userWords != null)
            {
                var path = Path.Combine(directory, "user-words");
                files.Add(path);
                File.WriteAllBytes(path, _userWords);
                options.Add("user_words_file", path);
            }

            complete = true;

            return (directory, [.. files.Take(_configFiles.Length)], options);
        }
        finally
        {
            if (!complete)
            {
                foreach (var file in files)
                    File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
    #endregion
}