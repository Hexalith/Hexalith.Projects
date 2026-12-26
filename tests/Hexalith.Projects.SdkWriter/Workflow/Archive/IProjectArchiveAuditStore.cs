// <copyright file="IProjectArchiveAuditStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Durable AD-26 Safe Metadata audit sink for Story 7.13 archive Preview inspection, denials, admission, and v1 Boolean-flag refusals.</summary>
public interface IProjectArchiveAuditStore
{
    /// <summary>Durably persists one Safe Metadata audit entry.</summary>
    /// <param name="entry">The allowlisted Safe Metadata audit entry.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns><see langword="true"/> when the audit entry was durably stored; otherwise <see langword="false"/>.</returns>
    Task<bool> AppendAsync(ProjectArchiveAuditEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Lists all persisted Safe Metadata audit entries recorded for the specified Tenant.</summary>
    /// <param name="tenantId">The managed Tenant identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The persisted Safe Metadata audit entries in chronological order.</returns>
    Task<IReadOnlyList<ProjectArchiveAuditEntry>> ListAsync(string tenantId, CancellationToken cancellationToken = default);
}
#endif
