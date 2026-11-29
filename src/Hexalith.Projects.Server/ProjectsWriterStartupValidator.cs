// <copyright file="ProjectsWriterStartupValidator.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server;

using Hexalith.EventStore.Client.Aggregates;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.Projects.Contracts.Routing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>Prevents the Projects host from opening its receivers with an ambiguous writer or replay.</summary>
internal sealed class ProjectsWriterStartupValidator(IServiceScopeFactory scopeFactory) : IHostedLifecycleService
{
    /// <inheritdoc />
    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        const string domain = ProjectsServerModule.DomainName;
        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            IServiceProvider services = scope.ServiceProvider;
            IDomainProcessor[] processors = services.GetKeyedServices<IDomainProcessor>(domain).ToArray();
            if (processors.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one keyed IDomainProcessor for domain '{domain}', found {processors.Length}.");
            }

            Type writerType = processors[0].GetType();
            IAsyncDomainProcessor[] asyncProcessors = services.GetKeyedServices<IAsyncDomainProcessor>(domain).ToArray();
            // Singular lookup also resolves a wildcard fallback when there is no exact registration.
            IAsyncDomainProcessor? asyncProcessor = asyncProcessors.Length == 0
                ? services.GetKeyedService<IAsyncDomainProcessor>(domain)
                : asyncProcessors[0];
            if (asyncProcessors.Length > 1 || (asyncProcessor is not null && asyncProcessor.GetType() != writerType))
            {
                throw new InvalidOperationException($"A competing keyed IAsyncDomainProcessor is registered for domain '{domain}'.");
            }

            IAsyncAggregateReplay[] replay = services.GetKeyedServices<IAsyncAggregateReplay>(domain).ToArray();
            if (replay.Length != 1 || replay[0].GetType() != writerType)
            {
                throw new InvalidOperationException(
                    $"Expected exactly one keyed IAsyncAggregateReplay matching the writer for domain '{domain}'.");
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
