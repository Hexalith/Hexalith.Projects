// <copyright file="CompetingProjectsAsyncWriter.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests;

using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;

/// <summary>Represents an invalid second writer that must never process a command.</summary>
internal sealed class CompetingProjectsAsyncWriter : IAsyncDomainProcessor
{
    /// <inheritdoc />
    public Task<DomainResult> ProcessAsync(CommandEnvelope command, object? currentState, CancellationToken cancellationToken)
        => throw new InvalidOperationException("The conflicting writer must never process commands.");
}
