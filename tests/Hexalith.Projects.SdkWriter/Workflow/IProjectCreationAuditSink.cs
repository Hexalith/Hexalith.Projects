// <copyright file="IProjectCreationAuditSink.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Safe Metadata audit sink receiving allowlisted Story 7.1 Project creation workflow outcomes (AD-26, Inv 5).
/// </summary>
public interface IProjectCreationAuditSink
{
    /// <summary>Records an allowlisted Safe Metadata workflow audit entry.</summary>
    /// <param name="entry">The Safe Metadata audit entry to record.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A value task that completes when the entry has been recorded.</returns>
    ValueTask RecordAsync(ProjectCreationAuditEntry entry, CancellationToken cancellationToken = default);
}
