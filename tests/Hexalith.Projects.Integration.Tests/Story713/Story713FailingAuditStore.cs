// <copyright file="Story713FailingAuditStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.Projects.SdkWriter.Workflow.Archive;

namespace Hexalith.Projects.Integration.Tests.Story713;

/// <summary>Audit sink double that simulates durable audit persistence failure so fail-closed Preview gating is proven.</summary>
internal sealed class Story713FailingAuditStore : IProjectArchiveAuditStore
{
    /// <inheritdoc />
    public Task<bool> AppendAsync(ProjectArchiveAuditEntry entry, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<IReadOnlyList<ProjectArchiveAuditEntry>> ListAsync(string tenantId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ProjectArchiveAuditEntry>>([]);
}
#endif
