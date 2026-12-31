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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace TesseractOCR.CheckBoxes;

/// <summary>
///     Registers the reusable checkbox detector.
/// </summary>
public static class ServiceCollectionExtensions
{
    #region AddCheckBoxes
    /// <summary>
    ///     Registers a singleton detector that loads the model when first resolved.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <remarks>
    ///     Repeated registrations retain the first registration. Resolve the detector at startup
    ///     to load the model eagerly. The container owns and disposes the detector.
    /// </remarks>
    public static IServiceCollection AddCheckBoxes(this IServiceCollection services)
    {
        if (services == null)
            throw new ArgumentNullException(nameof(services));

        services.TryAddSingleton(provider => new CheckBoxDetector(provider.GetService<ILogger<CheckBoxDetector>>()));
        return services;
    }
    #endregion
}