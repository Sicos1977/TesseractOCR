//
// ServiceCollectionExtensions.cs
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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using TesseractOCR.Enums;

namespace TesseractOCR;

/// <summary>Registers reusable Tesseract OCR services.</summary>
public static class ServiceCollectionExtensions
{
    #region AddTesseractOcr
    /// <summary>Registers a singleton provider that warms the specified language pools when first resolved.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="dataPath">Directory containing the traineddata files.</param>
    /// <param name="warmLanguages">Language expressions to warm when the provider is resolved.</param>
    /// <param name="engineMode">Tesseract engine mode used by all pools.</param>
    /// <param name="maximumEngines">Maximum number of engines per pool, or null to use the processor count.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>Repeated registrations retain the first registration. Resolve the provider at startup to warm it eagerly.</remarks>
    public static IServiceCollection AddTesseractOcr(this IServiceCollection services, string dataPath,
        IEnumerable<string> warmLanguages = null, EngineMode engineMode = EngineMode.Default, int? maximumEngines = null)
    {
        if (services == null)
            throw new ArgumentNullException(nameof(services));
        var configuredLanguages = warmLanguages?.ToArray();
        services.TryAddSingleton(provider => new EnginePoolProvider(dataPath, configuredLanguages, engineMode,
            maximumEngines, provider.GetService<ILogger<EnginePoolProvider>>()));
        return services;
    }
    #endregion
}