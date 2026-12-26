// <copyright file="ProjectArchiveThrowingReadModelStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using Hexalith.EventStore.Client.Projections;

namespace Hexalith.Projects.Server.Tests.Queries;

/// <summary>Read-model store test double that throws <see cref="IOException"/> to prove fail-closed <c>Unavailable</c> archive confirmation.</summary>
internal sealed class ProjectArchiveThrowingReadModelStore : IReadModelStore
{
    /// <inheritdoc />
    public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
        where TValue : class
        => throw new IOException("Simulated state-store outage.");

    /// <inheritdoc />
    public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
        where TValue : class
        => throw new IOException("Simulated state-store outage.");

    /// <inheritdoc />
    public Task<bool> TrySaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        CancellationToken cancellationToken = default)
        where TValue : class
        => throw new IOException("Simulated state-store outage.");
}
