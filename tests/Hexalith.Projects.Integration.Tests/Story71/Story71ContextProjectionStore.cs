// <copyright file="Story71ContextProjectionStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story71;

using System;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Projections;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;

/// <summary>Reads the separate Context projection's keys through the fixture's owned Redis component.</summary>
/// <param name="store">The replica's Dapr-backed store.</param>
internal sealed class Story71ContextProjectionStore(IReadModelStore store) : IReadModelStore
{
    /// <inheritdoc/>
    public Task<ReadModelEntry<T>> GetAsync<T>(string storeName, string key, CancellationToken cancellationToken = default)
        where T : class
        => store.GetAsync<T>(storeName == ConversationStartSetupProjectionHandler.StoreName
            ? DockerDaprRedisTwoReplicaFixture.StoreName : storeName, key, cancellationToken);

    /// <inheritdoc/>
    public Task SaveAsync<T>(string storeName, string key, T value, CancellationToken cancellationToken = default)
        where T : class
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<bool> TrySaveAsync<T>(string storeName, string key, T value, string expectedETag, CancellationToken cancellationToken = default)
        where T : class
        => throw new NotSupportedException();
}
#endif
