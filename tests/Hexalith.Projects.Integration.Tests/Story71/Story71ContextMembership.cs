// <copyright file="Story71ContextMembership.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story71;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.Projects.Server.Conversations;

/// <summary>Provides the frozen Conversation memberships of the isolated Context fixture.</summary>
/// <param name="tenant">The authenticated Tenant.</param>
/// <param name="actor">The original fixture actor.</param>
/// <param name="projectIds">The Projects with fixture membership.</param>
internal sealed class Story71ContextMembership(string tenant, string actor, IReadOnlySet<string> projectIds)
    : IProjectConversationMembershipDirectory
{
    /// <inheritdoc/>
    public Task<bool> IsCurrentMemberAsync(string tenantId, string projectId, string conversationId, string originalActorId,
        string correlationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(tenantId == tenant && originalActorId == actor && projectIds.Contains(projectId)
            && conversationId == $"conversation-{projectId}");
    }
}
#endif
