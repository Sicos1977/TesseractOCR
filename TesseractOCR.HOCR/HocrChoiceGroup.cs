//
// HocrChoiceGroup.cs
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

using System.Collections.Generic;

namespace TesseractOCR.HOCR;

/// <summary>
///     Alternatives written when lstm_choice_mode is 1 or 2.
/// </summary>
public sealed class HocrChoiceGroup
{
    #region Properties
    /// <summary>
    ///     The hOCR id.
    /// </summary>
    public string Id { get; }

    /// <summary>
    ///     The alternatives per timestep; mode 2 has a single step.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<HocrChoice>> Steps { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a choice group.
    /// </summary>
    internal HocrChoiceGroup(string id, IReadOnlyList<IReadOnlyList<HocrChoice>> steps)
    {
        Id = id;
        Steps = steps;
    }
    #endregion
}