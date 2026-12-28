//
// CleanupDecision.cs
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

namespace TesseractOCR.AdaptivePreprocessor;

/// <summary>
///     Describes a problem-based cleanup decision and its measurements.
/// </summary>
public sealed class CleanupDecision
{
    #region Properties
    /// <summary>
    ///     Gets the name of the cleanup step.
    /// </summary>
    public string Step { get; }

    /// <summary>
    ///     Gets the outcome of the cleanup step.
    /// </summary>
    public CleanupOutcome Outcome { get; }

    /// <summary>
    ///     Gets the reason and measured values for the decision.
    /// </summary>
    public string Details { get; }
    #endregion

    #region Constructor
    /// <summary>
    ///     Creates a cleanup decision.
    /// </summary>
    internal CleanupDecision(string step, CleanupOutcome outcome, string details)
    {
        Step = step;
        Outcome = outcome;
        Details = details;
    }
    #endregion

    #region ToString
    /// <summary>
    ///     Returns a human-readable description of the decision.
    /// </summary>
    public override string ToString() => $"{Step}: {Outcome}; {Details}";
    #endregion
}