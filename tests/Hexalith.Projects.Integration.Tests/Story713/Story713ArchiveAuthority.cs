// <copyright file="Story713ArchiveAuthority.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.Projects.SdkWriter.Workflow;
using Hexalith.Projects.SdkWriter.Workflow.Archive;

namespace Hexalith.Projects.Integration.Tests.Story713;

/// <summary>Controllable Story 7.13 original-actor authority boundary for two-replica Dapr/Redis qualification tests.</summary>
internal sealed class Story713ArchiveAuthority(string tenant, string project, string folder, params string[] allowedActors) : IProjectArchiveAuthority
{
    private readonly HashSet<string> _allowedActors = new(allowedActors, StringComparer.Ordinal);

    /// <summary>Gets or sets a value indicating whether Folder manage / archive authority is currently granted.</summary>
    public bool CanManage { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether per-Tenant descriptive metadata inspection is currently granted.</summary>
    public bool CanInspectDescriptiveMetadata { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether pre-commit authority recheck allows commit.</summary>
    public bool CanCommit { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether pre-commit authority is transiently unavailable.</summary>
    public bool CommitUnavailable { get; set; }

    /// <summary>Gets or sets a value indicating whether completion read authority is currently granted.</summary>
    public bool CanRead { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether completion read authority is transiently unavailable.</summary>
    public bool ReadUnavailable { get; set; }

    /// <summary>Gets or sets an optional hook invoked immediately before returning a pre-commit authority decision.</summary>
    public Func<CancellationToken, Task>? BeforeCommitDecision { get; set; }

    /// <summary>Gets or sets an optional hook invoked immediately before returning a step-3 read authority decision.</summary>
    public Func<CancellationToken, Task>? BeforeReadDecision { get; set; }

    /// <summary>Gets the recorded step-3 completion read checks.</summary>
    public List<(ProjectArchiveTaskTarget Target, ProjectArchiveCallerRole Role, string TaskId, string StepKey, long Fence, string Hash)> ReadChecks { get; } = [];

    /// <summary>Gets the count of archive authority checks invoked at Preview/Confirm/Cancel/Poll.</summary>
    public int ArchiveAuthorityChecks;

    /// <summary>Gets the count of descriptive-metadata inspection checks invoked.</summary>
    public int InspectionChecks;

    /// <summary>Gets the count of pre-commit authority rechecks invoked at Step 1.</summary>
    public int CommitChecks;

    /// <inheritdoc />
    public ValueTask<ActorAuthorityStatus> CheckArchiveAuthorityAsync(
        VerifiedProjectArchiveCaller caller,
        ProjectArchiveTaskTarget target,
        bool isPreview,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref ArchiveAuthorityChecks);
        bool allowed = CanManage
            && Matches(target)
            && string.Equals(caller.TenantId, tenant, StringComparison.Ordinal)
            && _allowedActors.Contains(caller.OriginalActorId);
        return ValueTask.FromResult(allowed ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied);
    }

    /// <inheritdoc />
    public ValueTask<ActorAuthorityStatus> CheckDescriptiveMetadataInspectionAsync(
        VerifiedProjectArchiveCaller caller,
        ProjectArchiveTaskTarget target,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref InspectionChecks);
        bool allowed = CanInspectDescriptiveMetadata
            && caller.HasDescriptiveMetadataInspectionPermission
            && Matches(target)
            && string.Equals(caller.TenantId, tenant, StringComparison.Ordinal)
            && _allowedActors.Contains(caller.OriginalActorId);
        return ValueTask.FromResult(allowed ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied);
    }

    /// <inheritdoc />
    public async ValueTask<ActorAuthorityStatus> CheckCommitAsync(
        ProjectArchiveTaskTarget target,
        ProjectArchiveCallerRole role,
        string taskId,
        string stepKey,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref CommitChecks);
        if (BeforeCommitDecision is not null)
        {
            await BeforeCommitDecision(cancellationToken).ConfigureAwait(false);
        }

        if (CommitUnavailable)
        {
            return ActorAuthorityStatus.Unavailable;
        }

        return CanCommit && CanManage && Matches(target) && string.Equals(stepKey, taskId + "/step/1", StringComparison.Ordinal)
            ? ActorAuthorityStatus.Allowed
            : ActorAuthorityStatus.Denied;
    }

    /// <inheritdoc />
    public async ValueTask<ActorAuthorityStatus> CheckReadAsync(
        ProjectArchiveTaskTarget target,
        ProjectArchiveCallerRole role,
        string taskId,
        string stepKey,
        long fence,
        string requestSha256,
        CancellationToken cancellationToken)
    {
        ReadChecks.Add((target, role, taskId, stepKey, fence, requestSha256));
        if (BeforeReadDecision is not null)
        {
            await BeforeReadDecision(cancellationToken).ConfigureAwait(false);
        }

        if (ReadUnavailable)
        {
            return ActorAuthorityStatus.Unavailable;
        }

        return CanRead
            && Matches(target)
            && string.Equals(stepKey, taskId + "/step/3", StringComparison.Ordinal)
            && fence > 0
            && requestSha256.Length == 64
                ? ActorAuthorityStatus.Allowed
                : ActorAuthorityStatus.Denied;
    }

    private bool Matches(ProjectArchiveTaskTarget target)
        => string.Equals(target.TenantId, tenant, StringComparison.Ordinal)
            && string.Equals(target.ProjectId, project, StringComparison.Ordinal)
            && string.Equals(target.FolderId, folder, StringComparison.Ordinal)
            && _allowedActors.Contains(target.OriginalActorId);
}
#endif
