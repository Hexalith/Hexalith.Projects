// <copyright file="ProjectDetailProjection.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Projections.ProjectDetail;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;

using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectList;

/// <summary>
/// Tenant-scoped, deterministic, rebuildable read-model projection backing the minimal
/// <c>GetProject</c> lifecycle/detail read (AR-8, FS-8). Same pattern as
/// <see cref="ProjectListProjection"/>: private constructor over a
/// <see cref="FrozenDictionary{TKey, TValue}"/>, an <see cref="Empty"/> singleton, deterministic
/// ordering, an envelope/event tenant-agreement guard, and a throw-on-unknown-event policy kept in sync
/// with <see cref="Hexalith.Projects.Aggregates.Project.ProjectStateApply"/>. Keys are the canonical <c>{tenant}:projects:{projectId}</c>
/// identity derived via <see cref="ProjectIdentity"/>.
/// </summary>
public sealed record ProjectDetailProjection
{
    private readonly FrozenSet<string> _abandonedProjects;

    private ProjectDetailProjection(
        IReadOnlyDictionary<string, ProjectDetailItem> projects,
        FrozenSet<string>? abandonedProjects = null)
    {
        Projects = projects;
        _abandonedProjects = abandonedProjects ?? FrozenSet<string>.Empty;
    }

    /// <summary>Gets the projected project details keyed by canonical identity.</summary>
    public IReadOnlyDictionary<string, ProjectDetailItem> Projects { get; }

    /// <summary>Gets the empty starting projection.</summary>
    public static ProjectDetailProjection Empty { get; } = new(
        FrozenDictionary<string, ProjectDetailItem>.Empty,
        FrozenSet<string>.Empty);

    /// <summary>
    /// Rebuilds the projection from a full event stream (FS-6, AR-8, NFR-7) — the explicit, repeatable
    /// "rebuild from the full event stream" entry point proven equivalent to incremental application in
    /// Story 1.5.
    /// </summary>
    /// <remarks>
    /// Defined as <b>exactly</b> <c><see cref="Empty"/>.<see cref="Apply"/>(envelopes)</c> so rebuild and
    /// incremental application share the single deterministic fold (zero duplication → they cannot drift).
    /// Pure, deterministic, order-stable (the <c>(Sequence, IdempotencyKey, IdempotencyFingerprint)</c>
    /// ordering makes the fold insensitive to source enumerable order), tenant-guarded and
    /// throw-on-unknown-event (both inherited from <see cref="Apply"/>), and uses no wall-clock / random /
    /// GUID — the watermark and timestamps come only from event-carried data. Runtime durable rebuild
    /// feeds this same fold after state-store reload or EventStore/dead-letter replay.
    /// </remarks>
    /// <param name="envelopes">The full event stream to rebuild from.</param>
    /// <returns>A projection rebuilt from the full stream, value-equal to incremental application.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an envelope carries an unknown event type.</exception>
    public static ProjectDetailProjection Rebuild(IEnumerable<ProjectProjectionEnvelope> envelopes)
        => Empty.Apply(envelopes);

    /// <summary>
    /// Seeds a projection from one previously-persisted item, so an incremental event slice can be
    /// folded via <see cref="Apply"/> onto already-known state instead of a full-stream <see cref="Rebuild"/>.
    /// </summary>
    /// <param name="item">The previously-persisted detail item.</param>
    /// <returns>A projection containing only <paramref name="item"/>, or <see cref="Empty"/> when its identity is malformed.</returns>
    public static ProjectDetailProjection Seed(ProjectDetailItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        string? key = TryKey(item.TenantId, item.ProjectId);
        return key is null
            ? Empty
            : new ProjectDetailProjection(new Dictionary<string, ProjectDetailItem>(StringComparer.Ordinal) { [key] = item }.ToFrozenDictionary(StringComparer.Ordinal));
    }

    /// <summary>
    /// Folds a batch of projection envelopes into a new projection. Pure and deterministic.
    /// </summary>
    /// <param name="envelopes">The envelopes to apply.</param>
    /// <returns>A new projection reflecting the applied envelopes.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an envelope carries an unknown event type.</exception>
    public ProjectDetailProjection Apply(IEnumerable<ProjectProjectionEnvelope> envelopes)
    {
        ArgumentNullException.ThrowIfNull(envelopes);

        Dictionary<string, ProjectDetailItem> projects = new(Projects, StringComparer.Ordinal);
        HashSet<string> abandoned = new(_abandonedProjects, StringComparer.Ordinal);

        IEnumerable<ProjectProjectionEnvelope> ordered = envelopes
            .Where(static envelope => envelope is not null)
            .Where(static envelope => envelope.Event is not null)
            .OrderBy(static envelope => envelope.Sequence)
            .ThenBy(static envelope => envelope.Event.IdempotencyKey, StringComparer.Ordinal)
            .ThenBy(static envelope => envelope.Event.IdempotencyFingerprint, StringComparer.Ordinal);

        foreach (ProjectProjectionEnvelope envelope in ordered)
        {
            if (!string.Equals(envelope.TenantId, envelope.Event.TenantId, StringComparison.Ordinal))
            {
                continue;
            }

            string? key = TryKey(envelope.Event.TenantId, envelope.Event.ProjectId);
            if (key is null)
            {
                continue;
            }

            switch (envelope.Event)
            {
                case ProjectCreated created:
                    if (abandoned.Contains(key))
                    {
                        break;
                    }

                    projects[key] = new ProjectDetailItem(
                        created.TenantId,
                        created.ProjectId,
                        created.Name,
                        created.Description,
                        created.SetupMetadata,
                        null,
                        string.IsNullOrWhiteSpace(created.FolderId)
                            ? null
                            : new ProjectFolderReference(
                                created.FolderId,
                                created.FolderDisplayName,
                                ReferenceState.Included,
                                null,
                                created.OccurredAt),
                        [],
                        [],
                        created.Lifecycle,
                        created.OccurredAt,
                        created.OccurredAt,
                        envelope.Sequence);
                    break;

                case ProjectCreationAbandoned:
                    if (projects.ContainsKey(key))
                    {
                        throw new InvalidOperationException(
                            $"ProjectDetailProjection cannot apply ProjectCreationAbandoned after ProjectCreated at sequence {envelope.Sequence}.");
                    }

                    abandoned.Add(key);
                    break;

                case ProjectSetupUpdated updated:
                    if (!ProjectCommandValidator.HasValidSetupEventBinding(updated)
                        || updated.ExpectedProjectVersion is { } expected && expected != envelope.Sequence - 1)
                    {
                        throw new InvalidOperationException("Invalid Setup projection event binding.");
                    }

                    if (projects.TryGetValue(key, out ProjectDetailItem? setupDetail))
                    {
                        projects[key] = setupDetail with
                        {
                            Setup = updated.Setup,
                            UpdatedAt = updated.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case ProjectFolderSet folderSet:
                    if (projects.TryGetValue(key, out ProjectDetailItem? folderDetail))
                    {
                        projects[key] = folderDetail with
                        {
                            ProjectFolder = new ProjectFolderReference(
                                folderSet.FolderId,
                                folderSet.FolderMetadata.DisplayName,
                                ReferenceState.Included,
                                null,
                                folderSet.OccurredAt),
                            UpdatedAt = folderSet.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case ProjectFolderCreationPending pending:
                    if (projects.TryGetValue(key, out ProjectDetailItem? pendingDetail)
                        && pendingDetail.ProjectFolder?.ReferenceState != ReferenceState.Included)
                    {
                        projects[key] = pendingDetail with
                        {
                            ProjectFolder = new ProjectFolderReference(
                                null,
                                pending.DisplayNameIntent,
                                ReferenceState.Pending,
                                pending.ReasonCode,
                                pending.OccurredAt),
                            UpdatedAt = pending.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case FileReferenceLinked linked:
                    if (projects.TryGetValue(key, out ProjectDetailItem? linkedDetail))
                    {
                        projects[key] = linkedDetail with
                        {
                            FileReferences = UpsertFileReference(
                                linkedDetail.FileReferences,
                                new ProjectFileReference(
                                    linked.FileReferenceId,
                                    linked.FolderId,
                                    linked.FileMetadata.DisplayName,
                                    ReferenceState.Included,
                                    null,
                                    linked.OccurredAt)),
                            UpdatedAt = linked.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case FileReferenceUnlinked unlinked:
                    if (projects.TryGetValue(key, out ProjectDetailItem? unlinkedDetail))
                    {
                        projects[key] = unlinkedDetail with
                        {
                            FileReferences = RemoveFileReference(unlinkedDetail.FileReferences, unlinked.FileReferenceId),
                            UpdatedAt = unlinked.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case MemoryLinked memoryLinked:
                    if (projects.TryGetValue(key, out ProjectDetailItem? memoryLinkedDetail))
                    {
                        projects[key] = memoryLinkedDetail with
                        {
                            MemoryReferences = UpsertMemoryReference(
                                memoryLinkedDetail.MemoryReferences,
                                new ProjectMemoryReference(
                                    memoryLinked.MemoryReferenceId,
                                    memoryLinked.MemoryMetadata.DisplayName,
                                    ReferenceState.Included,
                                    null,
                                    memoryLinked.OccurredAt)),
                            UpdatedAt = memoryLinked.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case MemoryUnlinked memoryUnlinked:
                    if (projects.TryGetValue(key, out ProjectDetailItem? memoryUnlinkedDetail))
                    {
                        projects[key] = memoryUnlinkedDetail with
                        {
                            MemoryReferences = RemoveMemoryReference(memoryUnlinkedDetail.MemoryReferences, memoryUnlinked.MemoryReferenceId),
                            UpdatedAt = memoryUnlinked.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case ProjectArchived archived:
                    if (!ProjectCommandValidator.HasValidArchiveEventBinding(archived)
                        || archived.ExpectedProjectVersion is { } expectedArchiveVersion && expectedArchiveVersion != envelope.Sequence - 1)
                    {
                        throw new InvalidOperationException("Invalid Archive projection event binding.");
                    }

                    if (projects.TryGetValue(key, out ProjectDetailItem? archivedDetail))
                    {
                        projects[key] = archivedDetail with
                        {
                            Lifecycle = archived.Lifecycle,
                            UpdatedAt = archived.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case ProjectRestored restored:
                    if (projects.TryGetValue(key, out ProjectDetailItem? restoredDetail))
                    {
                        projects[key] = restoredDetail with
                        {
                            Lifecycle = restored.Lifecycle,
                            UpdatedAt = restored.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                case ProjectResolutionConfirmed confirmed:
                    if (projects.TryGetValue(key, out ProjectDetailItem? confirmedDetail))
                    {
                        projects[key] = confirmedDetail with
                        {
                            UpdatedAt = confirmed.OccurredAt,
                            Sequence = envelope.Sequence,
                        };
                    }

                    break;

                default:
                    throw new InvalidOperationException(
                        $"ProjectDetailProjection received an unsupported event type "
                        + $"'{envelope.Event.GetType().FullName}' at sequence {envelope.Sequence}.");
            }
        }

        return new ProjectDetailProjection(
            projects.ToFrozenDictionary(StringComparer.Ordinal),
            abandoned.ToFrozenSet(StringComparer.Ordinal));
    }

    /// <summary>Gets the projected detail for the given tenant/project, or null when absent.</summary>
    /// <param name="tenantId">The managed tenant identifier.</param>
    /// <param name="projectId">The project identifier value.</param>
    /// <returns>The detail item, or null.</returns>
    public ProjectDetailItem? Get(string tenantId, string projectId)
    {
        string? key = TryKey(tenantId, projectId);
        return key is not null && Projects.TryGetValue(key, out ProjectDetailItem? item) ? item : null;
    }

    private static string? TryKey(string tenantId, string projectId)
    {
        try
        {
            return new ProjectIdentity(tenantId, new ProjectId(projectId)).GlobalId;
        }
        catch (Exception exception) when (exception is ArgumentException or ArgumentNullException)
        {
            return null;
        }
    }

    // Adds or replaces a file reference, keeping the list deterministically ordered by reference id so
    // rebuild and incremental application stay value-equal regardless of delivery order.
    private static IReadOnlyList<ProjectFileReference> UpsertFileReference(
        IReadOnlyList<ProjectFileReference> current,
        ProjectFileReference reference)
    {
        List<ProjectFileReference> next = current
            .Where(existing => !string.Equals(existing.FileReferenceId, reference.FileReferenceId, StringComparison.Ordinal))
            .Append(reference)
            .OrderBy(item => item.FileReferenceId, StringComparer.Ordinal)
            .ToList();
        return next;
    }

    private static IReadOnlyList<ProjectFileReference> RemoveFileReference(
        IReadOnlyList<ProjectFileReference> current,
        string fileReferenceId)
        => current
            .Where(existing => !string.Equals(existing.FileReferenceId, fileReferenceId, StringComparison.Ordinal))
            .OrderBy(item => item.FileReferenceId, StringComparer.Ordinal)
            .ToList();

    private static IReadOnlyList<ProjectMemoryReference> UpsertMemoryReference(
        IReadOnlyList<ProjectMemoryReference> current,
        ProjectMemoryReference reference)
    {
        List<ProjectMemoryReference> next = current
            .Where(existing => !string.Equals(existing.MemoryReferenceId, reference.MemoryReferenceId, StringComparison.Ordinal))
            .Append(reference)
            .OrderBy(item => item.MemoryReferenceId, StringComparer.Ordinal)
            .ToList();
        return next;
    }

    private static IReadOnlyList<ProjectMemoryReference> RemoveMemoryReference(
        IReadOnlyList<ProjectMemoryReference> current,
        string memoryReferenceId)
        => current
            .Where(existing => !string.Equals(existing.MemoryReferenceId, memoryReferenceId, StringComparison.Ordinal))
            .OrderBy(item => item.MemoryReferenceId, StringComparer.Ordinal)
            .ToList();
}
