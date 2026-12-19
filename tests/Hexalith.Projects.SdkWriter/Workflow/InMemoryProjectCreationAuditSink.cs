// <copyright file="InMemoryProjectCreationAuditSink.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.SdkWriter.Workflow;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Thread-safe in-memory <see cref="IProjectCreationAuditSink"/> for Story 7.1 workflow verification.
/// </summary>
public sealed class InMemoryProjectCreationAuditSink : IProjectCreationAuditSink
{
    private readonly ConcurrentQueue<ProjectCreationAuditEntry> _entries = new();

    /// <summary>Gets a point-in-time snapshot of all recorded Safe Metadata audit entries.</summary>
    public IReadOnlyList<ProjectCreationAuditEntry> Entries => _entries.ToArray();

    /// <inheritdoc />
    public ValueTask RecordAsync(ProjectCreationAuditEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entries.Enqueue(entry);
        return ValueTask.CompletedTask;
    }
}
