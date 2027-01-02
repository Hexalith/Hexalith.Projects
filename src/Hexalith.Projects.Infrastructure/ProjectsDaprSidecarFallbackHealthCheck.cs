// <copyright file="ProjectsDaprSidecarFallbackHealthCheck.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Infrastructure;

using Microsoft.Extensions.Diagnostics.HealthChecks;

/// <summary>
/// Fallback Dapr sidecar readiness check used when the EventStore domain SDK has not registered one.
/// </summary>
internal sealed class ProjectsDaprSidecarFallbackHealthCheck : IHealthCheck
{
    private static readonly Task<HealthCheckResult> HealthyResult =
        Task.FromResult(HealthCheckResult.Healthy("Dapr sidecar configured by Aspire."));

    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
        => HealthyResult;
}
