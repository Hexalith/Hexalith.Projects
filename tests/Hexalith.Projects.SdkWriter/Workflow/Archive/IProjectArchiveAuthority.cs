// <copyright file="IProjectArchiveAuthority.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Story 7.13 test-composition boundary for current original-actor archive, inspection, commit, and completion-read authorization. Step 2 (AD-35 outgoing claim release) is intentionally exempt per AD-35.</summary>
public interface IProjectArchiveAuthority
{
    /// <summary>Checks current same-Tenant archive authority for the verified interactive caller (Folder <c>manage_folder_access</c> for Project Users; Tenant-role authority on confidential Web for Tenant Operators and Tenant Project Administrators).</summary>
    /// <param name="caller">The verified ingress caller context.</param>
    /// <param name="target">The exact Tenant, original actor, Project, incumbent Folder, and expected version.</param>
    /// <param name="isPreview"><see langword="true"/> when evaluating a Preview request; <see langword="false"/> when evaluating confirmation, retry, cancellation, or polling.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The strict tri-state authority status (<see cref="ActorAuthorityStatus.Allowed"/>, <see cref="ActorAuthorityStatus.Denied"/>, or <see cref="ActorAuthorityStatus.Unavailable"/>).</returns>
    ValueTask<ActorAuthorityStatus> CheckArchiveAuthorityAsync(
        VerifiedProjectArchiveCaller caller,
        ProjectArchiveTaskTarget target,
        bool isPreview,
        CancellationToken cancellationToken);

    /// <summary>Checks current per-Tenant <c>projects:inspect_descriptive_metadata</c> authorization before disclosing Descriptive Metadata in a Tenant-role Preview body.</summary>
    /// <param name="caller">The verified Tenant Operator or Tenant Project Administrator caller.</param>
    /// <param name="target">The exact target Project scope.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The strict tri-state authority status.</returns>
    ValueTask<ActorAuthorityStatus> CheckDescriptiveMetadataInspectionAsync(
        VerifiedProjectArchiveCaller caller,
        ProjectArchiveTaskTarget target,
        CancellationToken cancellationToken);

    /// <summary>Rechecks current original-actor Tenant membership and archive authority immediately before irreversible step 1 (<c>ProjectArchived</c>).</summary>
    /// <param name="target">The committed target scope recovered from admission.</param>
    /// <param name="role">The admitting caller role.</param>
    /// <param name="taskId">The committed task identifier.</param>
    /// <param name="stepKey">The canonical step-1 key (<c>{taskId}/step/1</c>).</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The strict tri-state authority status.</returns>
    ValueTask<ActorAuthorityStatus> CheckCommitAsync(
        ProjectArchiveTaskTarget target,
        ProjectArchiveCallerRole role,
        string taskId,
        string stepKey,
        CancellationToken cancellationToken);

    /// <summary>Rechecks current original-actor read authority for step 3 (<c>{taskId}/step/3</c>) archive completion confirmation without an HTTP identity.</summary>
    /// <param name="target">The committed target scope recovered from admission.</param>
    /// <param name="role">The admitting caller role.</param>
    /// <param name="taskId">The committed task identifier.</param>
    /// <param name="stepKey">The canonical step-3 key (<c>{taskId}/step/3</c>).</param>
    /// <param name="fence">The current worker lease generation.</param>
    /// <param name="requestSha256">The committed normalized request digest.</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The strict tri-state authority status.</returns>
    ValueTask<ActorAuthorityStatus> CheckReadAsync(
        ProjectArchiveTaskTarget target,
        ProjectArchiveCallerRole role,
        string taskId,
        string stepKey,
        long fence,
        string requestSha256,
        CancellationToken cancellationToken);
}
#endif
