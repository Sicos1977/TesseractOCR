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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace TesseractOCR.PaddleOCR;

/// <summary>
///     Registers the reusable PaddleOCR service.
/// </summary>
public static class ServiceCollectionExtensions
{
    #region AddPaddleOcr
    /// <summary>
    ///     Registers a singleton that initializes the models when first resolved.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="initialize">Optional model initializer; the default loads the bundled Latin models.</param>
    /// <remarks>
    ///     Repeated registrations retain the first registration. The initializer must initialize the
    ///     supplied recognizer without retaining or disposing it. Its dependencies must remain valid
    ///     until the service is resolved. Resolve the service at startup to load the models eagerly.
    /// </remarks>
    public static IServiceCollection AddPaddleOcr(this IServiceCollection services, Action<RapidOcr>? initialize = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(provider => new PaddleOcrService(provider.GetService<ILogger<PaddleOcrService>>(), initialize));
        return services;
    }
    #endregion
}
