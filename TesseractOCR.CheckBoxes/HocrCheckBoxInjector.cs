//
// HocrCheckBoxInjector.cs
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
using System.Linq;
using TesseractOCR.HOCR;

namespace TesseractOCR.CheckBoxes;

/// <summary>Injects checkbox values into a Tesseract hOCR document.</summary>
public sealed class HocrCheckBoxInjector
{
    #region Inject
    /// <summary>
    ///     Adds checkbox blocks to the hOCR page while retaining the XHTML namespace.
    /// </summary>
    public string Inject(string hocr, IEnumerable<CheckBoxResult> checkBoxes, CheckBoxValueFormat format = CheckBoxValueFormat.Boolean)
    {
        if (hocr == null)
            throw new ArgumentNullException(nameof(hocr));

        if (checkBoxes == null)
            throw new ArgumentNullException(nameof(checkBoxes));

        if (format != CheckBoxValueFormat.Boolean && format != CheckBoxValueFormat.Numeric)
            throw new ArgumentOutOfRangeException(nameof(format));

        return HocrInjector.Inject(hocr, "cb", checkBoxes.Select(checkBox =>
        {
            if (checkBox == null)
                throw new ArgumentException("A checkbox collection cannot contain null entries.", nameof(checkBoxes));

            var box = checkBox.BoundingBox;
            return new HocrInjectionWord(checkBox.GetText(format), box.X1, box.Y1, box.X2, box.Y2, (int)Math.Round(checkBox.Confidence * 100),
                new Dictionary<string, string> { ["data-checkbox-checked"] = checkBox.IsChecked ? "true" : "false" });
        }));
    }
    #endregion
}