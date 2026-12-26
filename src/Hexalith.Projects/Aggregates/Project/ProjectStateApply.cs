// <copyright file="ProjectStateApply.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Aggregates.Project;

using System;
using System.Collections.Frozen;
using System.Collections.Generic;

using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;

/// <summary>
/// Pure <c>Apply</c> for the Project aggregate (AR-3, AR-4). Mirrors the Folders <c>FolderStateApply</c>:
/// it enforces the expected canonical identity on every event (a foreign-tenant/foreign-project event
/// throws — <see cref="ProjectResultCode.TenantMismatch"/>), dedupes identical idempotent replays,
/// mutates only in-memory state, and throws on unknown event types (never a silent no-op).
/// </summary>
public static class ProjectStateApply
{
    /// <summary>
    /// Applies a single project event to the state, enforcing the expected canonical identity.
    /// </summary>
    /// <param name="state">The current state.</param>
    /// <param name="projectEvent">The event to apply.</param>
    /// <param name="expectedIdentity">The authoritative canonical identity loaded by the caller.</param>
    /// <returns>The resulting state.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the event targets a foreign identity or is of an unknown type.</exception>
    public static ProjectState Apply(ProjectState state, IProjectEvent projectEvent, ProjectIdentity expectedIdentity)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(projectEvent);
        ArgumentNullException.ThrowIfNull(expectedIdentity);

        // Identity enforcement on the very first event too, so a misrouted event cannot poison state
        // before the IsCreated guard would fire. Derive the actual identity from the event and compare
        // against the authoritative expected identity. The exception message carries only the stable
        // result code (no event payload echo) to avoid a log-injection vector.
        string actualGlobalId = DeriveGlobalId(projectEvent);
        if (!string.Equals(actualGlobalId, expectedIdentity.GlobalId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Foreign project event in Apply: result code {ProjectResultCode.TenantMismatch}.");
        }

        if (projectEvent is ProjectSetupUpdated setup && !ProjectCommandValidator.HasValidSetupEventBinding(setup))
        {
            throw new InvalidOperationException("Invalid Setup event task binding.");
        }

        if (projectEvent is ProjectArchived archivedEvent && !ProjectCommandValidator.HasValidArchiveEventBinding(archivedEvent))
        {
            throw new InvalidOperationException("Invalid Archive event task binding.");
        }

        // Dedupe identical replays: if the same idempotency key and fingerprint are already recorded,
        // the event has already been applied; skipping prevents silent reapplication of state mutations.
        if (!string.IsNullOrWhiteSpace(projectEvent.IdempotencyKey)
            && state.IdempotencyFingerprints.TryGetValue(projectEvent.IdempotencyKey, out string? existingFingerprint)
            && string.Equals(existingFingerprint, projectEvent.IdempotencyFingerprint, StringComparison.Ordinal))
        {
            return state;
        }

        if (state.IsCreationAbandoned)
        {
            throw new InvalidOperationException(
                $"Cannot apply project event after terminal creation abandonment: result code {ProjectResultCode.StateTransitionInvalid}.");
        }

        return projectEvent switch
        {
            ProjectCreated created => ApplyCreated(state, created),

            ProjectCreationAbandoned abandoned => ApplyCreationAbandoned(state, abandoned),

            ProjectSetupUpdated updated => state with
            {
                Setup = updated.Setup,
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectFolderSet folderSet => state with
            {
                ProjectFolder = new ProjectFolderReference(
                    folderSet.FolderId,
                    folderSet.FolderMetadata.DisplayName,
                    ReferenceState.Included,
                    null,
                    folderSet.OccurredAt),
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectFolderCreationPending pending => state.ProjectFolder?.ReferenceState == ReferenceState.Included
                ? state with
                {
                    IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
                }
                : state with
                {
                    ProjectFolder = new ProjectFolderReference(
                        null,
                        pending.DisplayNameIntent,
                        ReferenceState.Pending,
                        pending.ReasonCode,
                        pending.OccurredAt),
                    IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
                },

            FileReferenceLinked linked => state with
            {
                FileReferences = AddFileReference(
                    state.FileReferences,
                    new ProjectFileReference(
                        linked.FileReferenceId,
                        linked.FolderId,
                        linked.FileMetadata.DisplayName,
                        ReferenceState.Included,
                        null,
                        linked.OccurredAt)),
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            FileReferenceUnlinked unlinked => state with
            {
                FileReferences = RemoveFileReference(state.FileReferences, unlinked.FileReferenceId),
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            MemoryLinked memoryLinked => state with
            {
                MemoryReferences = AddMemoryReference(
                    state.MemoryReferences,
                    new ProjectMemoryReference(
                        memoryLinked.MemoryReferenceId,
                        memoryLinked.MemoryMetadata.DisplayName,
                        ReferenceState.Included,
                        null,
                        memoryLinked.OccurredAt)),
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            MemoryUnlinked memoryUnlinked => state with
            {
                MemoryReferences = RemoveMemoryReference(state.MemoryReferences, memoryUnlinked.MemoryReferenceId),
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectArchived archived => state with
            {
                Lifecycle = archived.Lifecycle,
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectRestored restored => state with
            {
                Lifecycle = restored.Lifecycle,
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectResolutionConfirmed => state with
            {
                IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, projectEvent),
            },

            ProjectChatBotAuthorityGranted granted => ApplyGrant(state, granted),

            ProjectChatBotAuthorityRevoked revoked => ApplyRevocation(state, revoked),

            // Unknown event types fail loudly. Silently no-op'ing would let a future event type poison
            // the idempotency ledger on cold replay against an older code path (mirrors Folders).
            _ => throw new InvalidOperationException(
                $"Unhandled project event type: result code {ProjectResultCode.StateTransitionInvalid}."),
        };
    }

    private static ProjectState ApplyCreated(ProjectState state, ProjectCreated created)
    {
        if (state.IsCreated || state.IsCreationAbandoned)
        {
            throw new InvalidOperationException(
                $"Duplicate or fenced ProjectCreated in Apply: result code {ProjectResultCode.StateTransitionInvalid}.");
        }

        ProjectFolderReference? projectFolder = string.IsNullOrWhiteSpace(created.FolderId)
            ? null
            : new ProjectFolderReference(
                created.FolderId,
                created.FolderDisplayName,
                ReferenceState.Included,
                null,
                created.OccurredAt);

        return state with
        {
            IsCreated = true,
            TenantId = created.TenantId,
            ProjectId = created.ProjectId,
            Name = created.Name,
            Description = created.Description,
            SetupMetadata = created.SetupMetadata,
            Setup = null,
            ProjectFolder = projectFolder,
            FolderProvisioningReceiptId = created.FolderProvisioningReceiptId,
            FolderClaimGeneration = created.FolderClaimGeneration,
            FileReferences = FrozenDictionary<string, ProjectFileReference>.Empty,
            MemoryReferences = FrozenDictionary<string, ProjectMemoryReference>.Empty,
            Lifecycle = created.Lifecycle,
            IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, created),
        };
    }

    private static ProjectState ApplyCreationAbandoned(ProjectState state, ProjectCreationAbandoned abandoned)
    {
        if (state.IsCreated || state.IsCreationAbandoned)
        {
            throw new InvalidOperationException(
                $"Invalid ProjectCreationAbandoned in Apply: result code {ProjectResultCode.StateTransitionInvalid}.");
        }

        return state with
        {
            IsCreationAbandoned = true,
            TenantId = abandoned.TenantId,
            ProjectId = abandoned.ProjectId,
            CreationAbandonedReasonCode = abandoned.ReasonCode,
            FolderClaimGeneration = abandoned.FolderClaimGeneration,
            IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, abandoned),
        };
    }

    private static ProjectState ApplyGrant(ProjectState state, ProjectChatBotAuthorityGranted granted)
    {
        if (!state.IsCreated || state.ChatBotGrantIssuanceIds.Contains(granted.GrantId))
        {
            throw new InvalidOperationException("Invalid project authority grant history.");
        }

        string scope = ChatBotGrantScope.For(granted.PrincipalId, granted.Operation, granted.ActorClass, granted.Origin);
        if (state.ChatBotGrants.TryGetValue(scope, out ProjectChatBotGrant? current) &&
            !current.Revoked && current.ExpiresAt > granted.OccurredAt)
        {
            throw new InvalidOperationException("Overlapping project authority grant history.");
        }

        Dictionary<string, ProjectChatBotGrant> grants = new(state.ChatBotGrants, StringComparer.Ordinal)
        {
            [scope] = new(granted.GrantId, granted.ExpiresAt, false),
        };
        return state with
        {
            ChatBotGrants = grants.ToFrozenDictionary(StringComparer.Ordinal),
            ChatBotGrantIssuanceIds = state.ChatBotGrantIssuanceIds.Add(granted.GrantId),
            IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, granted),
        };
    }

    private static ProjectState ApplyRevocation(ProjectState state, ProjectChatBotAuthorityRevoked revoked)
    {
        string scope = ChatBotGrantScope.For(revoked.PrincipalId, revoked.Operation, revoked.ActorClass, revoked.Origin);
        if (!state.ChatBotGrants.TryGetValue(scope, out ProjectChatBotGrant? current) ||
            current.GrantId != revoked.GrantId || current.Revoked)
        {
            throw new InvalidOperationException("Invalid project authority revocation history.");
        }

        Dictionary<string, ProjectChatBotGrant> grants = new(state.ChatBotGrants, StringComparer.Ordinal)
        {
            [scope] = current with { Revoked = true },
        };
        return state with
        {
            ChatBotGrants = grants.ToFrozenDictionary(StringComparer.Ordinal),
            IdempotencyFingerprints = RecordIdempotency(state.IdempotencyFingerprints, revoked),
        };
    }

    // Derives the canonical {tenant}:projects:{projectId} identity from an event's own tenant/project
    // fields via ProjectIdentity, so the comparison uses the single derivation helper (never a raw
    // literal). A structurally-invalid event identity surfaces as a TenantMismatch (foreign) rather
    // than leaking a construction exception.
    private static string DeriveGlobalId(IProjectEvent projectEvent)
    {
        try
        {
            return new ProjectIdentity(projectEvent.TenantId, new ProjectId(projectEvent.ProjectId)).GlobalId;
        }
        catch (Exception exception) when (exception is ArgumentException or ArgumentNullException)
        {
            throw new InvalidOperationException(
                $"Malformed project event identity in Apply: result code {ProjectResultCode.TenantMismatch}.");
        }
    }

    private static IReadOnlyDictionary<string, ProjectFileReference> AddFileReference(
        IReadOnlyDictionary<string, ProjectFileReference> current,
        ProjectFileReference reference)
    {
        Dictionary<string, ProjectFileReference> next = new(current, StringComparer.Ordinal)
        {
            [reference.FileReferenceId] = reference,
        };
        return next.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string, ProjectFileReference> RemoveFileReference(
        IReadOnlyDictionary<string, ProjectFileReference> current,
        string fileReferenceId)
    {
        if (!current.ContainsKey(fileReferenceId))
        {
            return current;
        }

        Dictionary<string, ProjectFileReference> next = new(current, StringComparer.Ordinal);
        next.Remove(fileReferenceId);
        return next.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string, ProjectMemoryReference> AddMemoryReference(
        IReadOnlyDictionary<string, ProjectMemoryReference> current,
        ProjectMemoryReference reference)
    {
        Dictionary<string, ProjectMemoryReference> next = new(current, StringComparer.Ordinal)
        {
            [reference.MemoryReferenceId] = reference,
        };
        return next.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string, ProjectMemoryReference> RemoveMemoryReference(
        IReadOnlyDictionary<string, ProjectMemoryReference> current,
        string memoryReferenceId)
    {
        if (!current.ContainsKey(memoryReferenceId))
        {
            return current;
        }

        Dictionary<string, ProjectMemoryReference> next = new(current, StringComparer.Ordinal);
        next.Remove(memoryReferenceId);
        return next.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static IReadOnlyDictionary<string, string> RecordIdempotency(
        IReadOnlyDictionary<string, string> current,
        IProjectEvent projectEvent)
    {
        if (string.IsNullOrWhiteSpace(projectEvent.IdempotencyKey))
        {
            return current;
        }

        Dictionary<string, string> next = new(current, StringComparer.Ordinal)
        {
            [projectEvent.IdempotencyKey] = projectEvent.IdempotencyFingerprint,
        };
        return next.ToFrozenDictionary(StringComparer.Ordinal);
    }
}
