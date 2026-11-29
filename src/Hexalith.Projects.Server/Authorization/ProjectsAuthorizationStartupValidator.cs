// <copyright file="ProjectsAuthorizationStartupValidator.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Authorization;

using Hexalith.Projects.Authorization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>Rejects permissive development authorization providers before the runtime accepts requests.</summary>
internal sealed class ProjectsAuthorizationStartupValidator(
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment) : IHostedLifecycleService
{
    /// <inheritdoc />
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        if (environment.IsDevelopment())
        {
            return;
        }

        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            if (scope.ServiceProvider.GetServices<IProjectEventStoreAuthorizationValidator>()
                .Any(static validator => validator is AllowingProjectEventStoreAuthorizationValidator)
                || scope.ServiceProvider.GetServices<IProjectDaprPolicyEvidenceProvider>()
                    .Any(static provider => provider is AllowingProjectDaprPolicyEvidenceProvider))
            {
                throw new InvalidOperationException("Projects allow-all authorization providers require explicit Development composition.");
            }
        }
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
