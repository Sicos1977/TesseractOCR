# Code style

- Begin every newly generated source code file with the following header, replacing `{name of file}` with the file name. Use the appropriate comment syntax for the language.

  ```csharp
  //
  // {name of file}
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
  ```

- Use `var` for local variables.
- Declare C# classes `sealed` by default unless inheritance is needed.
- Document classes and methods with summary comments.
- In C# files, organize fields and constants in `#region Fields`, and properties in `#region Properties`.
- Put a single constructor in `#region Constructor`; use `#region Constructors` when there are multiple constructors.
- Put each method in its own region named after the method, for example:

  ```csharp
  #region MyMethod
  /// <summary>Describes the method.</summary>
  private void MyMethod()
  {
  }
  #endregion
  ```

## Uniform hOCR output

hOCR (`TesseractOCR.HOCR`) is the single, uniform way to return everything recognized in an image (text, barcodes, checkboxes and any future feature), with locations in image pixels. When adding a new recognition feature:

- Return results that can be read as a `HocrDocument`: implement `IHocrProcessingResult` (existing hOCR) or `IHocrRecognitionResult` (another OCR engine).
- Add words to existing hOCR with `HocrInjector`; do not write separate hOCR XML logic.
- For a new kind of information, add a `HocrWordKind` value, mark the word with a `data-...` attribute and map that attribute in `HocrWord.Kind`. Add a test and update the HOCR README.
- `TesseractOCR.HOCR` must remain independent of the Tesseract engine, feature packages and their third-party libraries. Use `HocrRect` for image-pixel bounds.
- Keep Tesseract-specific extension methods in the appropriate optional `.Tesseract` integration package; standalone recognition packages must not transitively pull in the Tesseract engine.

## Package publishing

- When adding, removing, or renaming a publishable library project, update `_Powershell scripts_\Publish-Packages.ps1` to match the current solution. Keep project dependencies before packages that depend on them, and exclude test projects. Language packages are published separately by `Publish-LanguagePackages.ps1`.
- Validate publishing changes with the script's `-WhatIf` option; it builds and packs all listed libraries without uploading them.

## Runtime package updates

- Whenever bundled native runtime packages or binaries are updated, update the corresponding version numbers and platform details consistently everywhere they appear, including the root README, project documentation, package descriptions, API/source references, and version-sensitive tests. Search the repository for stale version references before finishing.
