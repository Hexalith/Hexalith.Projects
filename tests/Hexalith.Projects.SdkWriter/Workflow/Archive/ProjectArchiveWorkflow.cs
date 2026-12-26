// <copyright file="ProjectArchiveWorkflow.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.ArchiveCompletion;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Claims;
using Hexalith.Projects.SdkWriter.Storage;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Isolated SDK-writer durable archive workflow (Story 7.13) built directly on EventStore's three AD-12 Durable Task primitives: Preview + 15-minute single-use Confirmation Artifact, atomic private-intent CAS admission, pre-commit original-actor authority recheck, O(1) fenced expected-version <c>ProjectArchived</c> commit, post-commit fenced AD-35 outgoing Folder claim release, and exact-version authorized completion read.</summary>
public sealed class ProjectArchiveWorkflow
{
    /// <summary>The versioned EventStore Durable Task operation identifier for archive admission.</summary>
    public const string AdmissionOperation = "projects.archive.v1";

    /// <summary>The canonical action identifier bound into every Confirmation Artifact.</summary>
    public const string ActionName = "project.archive";

    /// <summary>The explicit UTF-8 byte limit enforced on private archive workflow intent at admission.</summary>
    internal const int MaxPrivateIntentBytes = 64 * 1024;

    /// <summary>The exclusive lifetime of a single-use Confirmation Artifact (matching <see cref="DurableTaskAdmission"/>).</summary>
    internal static readonly TimeSpan ConfirmationLifetime = TimeSpan.FromMinutes(15);

    private readonly IReadModelStore _store;
    private readonly string _storeName;
    private readonly ProjectSdkAggregate _aggregate;
    private readonly ProjectFolderClaimAggregate _claimAggregate;
    private readonly IProjectArchiveAuthority _authority;
    private readonly IProjectArchiveAuditStore _auditStore;
    private readonly ProjectArchiveReadConfirmation _read;
    private readonly TimeProvider _clock;
    private readonly DurableTaskAdmission _trustedTasks;
    private readonly DurableTaskExecution _execution;
    private readonly IDurableTaskStepCommitStore _commitStore;
    private readonly Func<CancellationToken, Task>? _afterAppend;
    private readonly Func<CancellationToken, Task>? _afterClaimRelease;
    private readonly Func<CancellationToken, Task>? _afterReadReceipt;
    private readonly int _maxPrivateIntentBytes;

    /// <summary>Initializes a new instance of the <see cref="ProjectArchiveWorkflow"/> class.</summary>
    /// <param name="store">The shared EventStore/Dapr conditional state store.</param>
    /// <param name="storeName">The isolated state-store component name.</param>
    /// <param name="aggregate">The SDK Project aggregate.</param>
    /// <param name="claimAggregate">The AD-35 Folder claim aggregate.</param>
    /// <param name="authority">The separate archive original-actor authority boundary.</param>
    /// <param name="auditStore">The durable AD-26 Safe Metadata audit sink.</param>
    /// <param name="read">The internal authorized archive completion read delegate.</param>
    /// <param name="clock">The UTC clock used for confirmation expiry and worker leases.</param>
    /// <param name="afterAppend">Optional fixture hook invoked after step-1 commit before acknowledgement.</param>
    /// <param name="afterClaimRelease">Optional fixture hook invoked after step-2 claim release before acknowledgement.</param>
    /// <param name="afterReadReceipt">Optional fixture hook invoked after step-3 read receipt before terminal <c>Succeeded</c>.</param>
    /// <param name="commitStore">Optional injected bounded step commit store for deterministic race tests.</param>
    /// <param name="maxPrivateIntentBytes">Explicit UTF-8 byte bound enforced on private archive intent.</param>
    internal ProjectArchiveWorkflow(
        IReadModelStore store,
        string storeName,
        ProjectSdkAggregate aggregate,
        ProjectFolderClaimAggregate claimAggregate,
        IProjectArchiveAuthority authority,
        IProjectArchiveAuditStore auditStore,
        ProjectArchiveReadConfirmation read,
        TimeProvider clock,
        Func<CancellationToken, Task>? afterAppend = null,
        Func<CancellationToken, Task>? afterClaimRelease = null,
        Func<CancellationToken, Task>? afterReadReceipt = null,
        IDurableTaskStepCommitStore? commitStore = null,
        int maxPrivateIntentBytes = MaxPrivateIntentBytes)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPrivateIntentBytes);
        _storeName = storeName;
        _aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
        _claimAggregate = claimAggregate ?? throw new ArgumentNullException(nameof(claimAggregate));
        _authority = authority ?? throw new ArgumentNullException(nameof(authority));
        _auditStore = auditStore ?? throw new ArgumentNullException(nameof(auditStore));
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _afterAppend = afterAppend;
        _afterClaimRelease = afterClaimRelease;
        _afterReadReceipt = afterReadReceipt;
        _maxPrivateIntentBytes = maxPrivateIntentBytes;
        _trustedTasks = new(
            store,
            storeName,
            new ProjectArchiveAdmissionAuthorizer(async (scope, digest, ct) =>
            {
                ProjectArchiveTaskBinding? existing = await ReadBindingAsync(scope, digest, ct).ConfigureAwait(false);
                return new DurableTaskAdmissionAuthority(existing is not null, RequiresConfirmation: false, ConfirmationBindingSha256: null);
            }),
            clock);
        _execution = new(_trustedTasks, clock, TimeSpan.FromSeconds(30), dependencyFailureBudget: 5);
        _commitStore = commitStore ?? new DurableTaskStepCommitStore(store, storeName, _trustedTasks, clock);
    }

    /// <summary>Gets the trusted admission instance backed by EventStore's Durable Task primitives.</summary>
    internal DurableTaskAdmission TrustedTasks => _trustedTasks;

    /// <summary>Gets the bounded O(1) step commit store backing Project and AD-35 claim streams.</summary>
    internal IDurableTaskStepCommitStore CommitStore => _commitStore;

    /// <summary>Issues a server Preview and one 15-minute single-use opaque Confirmation Artifact for an authorized interactive caller.</summary>
    /// <param name="caller">The verified ingress caller context.</param>
    /// <param name="idempotencyKey">The caller's scoped idempotency key for this archive operation.</param>
    /// <param name="projectId">The target Active Project identifier.</param>
    /// <param name="expectedProjectVersion">The expected current stream version of the Active Project.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The Preview body, Preview digest, and opaque single-use Confirmation Artifact on success, or a fail-closed refusal.</returns>
    public async Task<ProjectArchivePreviewResult> RequestPreviewAsync(
        VerifiedProjectArchiveCaller caller,
        string idempotencyKey,
        string projectId,
        long expectedProjectVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (!HasValidCallerIdentity(caller)
            || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(idempotencyKey)
            || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(projectId)
            || expectedProjectVersion is < 1 or long.MaxValue)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Invalid", "invalid_archive_request", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(400, ReasonCode: "invalid_archive_request");
        }

        if (caller.Surface is ProjectArchiveSurface.McpCliCli or ProjectArchiveSurface.McpCliMcp)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "mcpcli_surface_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "mcpcli_surface_refused");
        }

        if (!IsInteractiveHumanCaller(caller))
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "non_interactive_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "non_interactive_refused");
        }

        if (IsTenantRole(caller.Role) && caller.Surface != ProjectArchiveSurface.ConfidentialWeb)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "confidential_web_required", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "confidential_web_required");
        }

        try
        {
            (ProjectSdkState state, DurableTaskStreamHead head) = await ReadStateAsync(
                _commitStore, caller.TenantId, projectId, cancellationToken).ConfigureAwait(false);
            ProjectState domain = state.DomainState;
            if (!domain.IsCreated
                || domain.IsCreationAbandoned
                || !string.Equals(domain.TenantId, caller.TenantId, StringComparison.Ordinal)
                || !string.Equals(domain.ProjectId, projectId, StringComparison.Ordinal)
                || domain.ProjectFolder is not { ReferenceState: ReferenceState.Included, FolderId: { } folderId }
                || string.IsNullOrWhiteSpace(domain.Name))
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return new(caller.Role == ProjectArchiveCallerRole.ProjectUser ? 404 : 403, ReasonCode: "project_unavailable");
            }

            ProjectArchiveTaskTarget target = new(
                caller.TenantId,
                caller.OriginalActorId,
                projectId,
                folderId,
                domain.FolderClaimGeneration,
                expectedProjectVersion);
            ActorAuthorityStatus authority = await _authority
                .CheckArchiveAuthorityAsync(caller, target, isPreview: true, cancellationToken)
                .ConfigureAwait(false);
            if (authority == ActorAuthorityStatus.Unavailable)
            {
                return new(503, ReasonCode: "dependency_unavailable");
            }

            if (authority != ActorAuthorityStatus.Allowed)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return new(caller.Role == ProjectArchiveCallerRole.ProjectUser ? 404 : 403, ReasonCode: "project_unavailable");
            }

            if (domain.Lifecycle != ProjectLifecycle.Active || head.Version != expectedProjectVersion)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Conflict", "stale_project_version", projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return new(409, ReasonCode: "stale_project_version");
            }

            if (IsTenantRole(caller.Role))
            {
                if (!caller.HasDescriptiveMetadataInspectionPermission)
                {
                    await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "inspection_permission_required", projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                    return new(403, ReasonCode: "inspection_permission_required");
                }

                ActorAuthorityStatus inspection = await _authority
                    .CheckDescriptiveMetadataInspectionAsync(caller, target, cancellationToken)
                    .ConfigureAwait(false);
                if (inspection == ActorAuthorityStatus.Unavailable)
                {
                    return new(503, ReasonCode: "dependency_unavailable");
                }

                if (inspection != ActorAuthorityStatus.Allowed)
                {
                    await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "inspection_permission_required", projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                    return new(403, ReasonCode: "inspection_permission_required");
                }
            }

            string expectedReferencesSha256 = ProjectArchiveReadRequest.HashReferences(
                domain.ProjectFolder,
                domain.FileReferences.Values.ToArray(),
                domain.MemoryReferences.Values.ToArray());
            ProjectArchivePreviewBody preview = new(
                projectId,
                domain.Name,
                domain.Description,
                folderId,
                domain.FolderClaimGeneration,
                expectedProjectVersion,
                domain.FileReferences.Count,
                domain.MemoryReferences.Count,
                ReleasesOutgoingFolderClaim: domain.FolderClaimGeneration.HasValue,
                RetainsAuditableReferences: true);
            string previewDigest = ComputePreviewDigest(caller.TenantId, preview, expectedReferencesSha256);
            string requestSha256 = NormalizedRequestDigest(target, expectedReferencesSha256, previewDigest);
            string bindingSha256 = ConfirmationBindingDigest(caller, target, previewDigest);
            DurableTaskScope scope = new(caller.TenantId, caller.OriginalActorId, AdmissionOperation, idempotencyKey);

            ActorAuthorityStatus lastAuthority = ActorAuthorityStatus.Allowed;
            ActorAuthorityStatus lastInspection = ActorAuthorityStatus.Allowed;
            bool versionChanged = false;
            DurableTaskAdmission previewAdmission = new(
                _store,
                _storeName,
                new ProjectArchiveAdmissionAuthorizer(async (candidate, hash, ct) =>
                {
                    if (candidate != scope || !string.Equals(hash, requestSha256, StringComparison.Ordinal))
                    {
                        return new DurableTaskAdmissionAuthority(false, true, null);
                    }

                    (ProjectSdkState currentState, DurableTaskStreamHead currentHead) = await ReadStateAsync(
                        _commitStore, target.TenantId, target.ProjectId, ct).ConfigureAwait(false);
                    versionChanged = currentHead.Version != target.ExpectedProjectVersion
                        || currentState.DomainState.Lifecycle != ProjectLifecycle.Active
                        || currentState.DomainState.FolderClaimGeneration != target.FolderClaimGeneration;
                    if (versionChanged)
                    {
                        return new DurableTaskAdmissionAuthority(false, true, null);
                    }

                    lastAuthority = await _authority.CheckArchiveAuthorityAsync(caller, target, isPreview: true, ct).ConfigureAwait(false);
                    if (lastAuthority != ActorAuthorityStatus.Allowed)
                    {
                        return new DurableTaskAdmissionAuthority(false, true, null);
                    }

                    if (IsTenantRole(caller.Role))
                    {
                        lastInspection = caller.HasDescriptiveMetadataInspectionPermission
                            ? await _authority.CheckDescriptiveMetadataInspectionAsync(caller, target, ct).ConfigureAwait(false)
                            : ActorAuthorityStatus.Denied;
                        if (lastInspection != ActorAuthorityStatus.Allowed)
                        {
                            return new DurableTaskAdmissionAuthority(false, true, null);
                        }
                    }

                    return new DurableTaskAdmissionAuthority(true, RequiresConfirmation: true, ConfirmationBindingSha256: bindingSha256);
                }),
                _clock);

            string? confirmationToken = await previewAdmission
                .IssueConfirmationAsync(scope, requestSha256, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(confirmationToken))
            {
                if (await _trustedTasks.ResolveWorkerSnapshotByScopeAsync(scope, cancellationToken).ConfigureAwait(false) is not null)
                {
                    await RecordAuditBestEffortAsync(caller, "archive.denial", "Conflict", "idempotency_conflict", projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                    return new(409, ReasonCode: "idempotency_conflict");
                }

                if (lastAuthority == ActorAuthorityStatus.Unavailable || lastInspection == ActorAuthorityStatus.Unavailable)
                {
                    return new(503, ReasonCode: "dependency_unavailable");
                }

                if (versionChanged)
                {
                    await RecordAuditBestEffortAsync(caller, "archive.denial", "Conflict", "stale_project_version", projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                    return new(409, ReasonCode: "stale_project_version");
                }

                string code = lastInspection != ActorAuthorityStatus.Allowed ? "inspection_permission_required" : "project_unavailable";
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", code, projectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return new(caller.Role == ProjectArchiveCallerRole.ProjectUser && code == "project_unavailable" ? 404 : 403, ReasonCode: code);
            }

            if (IsTenantRole(caller.Role))
            {
                // REQ-02: Durable AD-26 inspection audit MUST commit BEFORE disclosing Descriptive Metadata in Preview body.
                bool audited = await _auditStore.AppendAsync(
                    BuildAuditEntry(
                        UniqueIdHelper.GenerateSortableUniqueStringId(),
                        caller,
                        "archive.preview_inspection",
                        "Allowed",
                        "descriptive_metadata_inspected",
                        projectId,
                        folderId,
                        taskId: null),
                    cancellationToken).ConfigureAwait(false);
                if (!audited)
                {
                    return new(503, ReasonCode: "audit_unavailable");
                }
            }

            return new(
                200,
                Preview: preview,
                PreviewDigest: previewDigest,
                ConfirmationToken: confirmationToken,
                ConfirmationExpiresAt: _clock.GetUtcNow() + ConfirmationLifetime);
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return new(503, ReasonCode: "dependency_unavailable");
        }
    }

    /// <summary>Atomically consumes a valid single-use Confirmation Artifact and admits the archive Durable Task with bounded private intent, or returns the original task for an equivalent scoped retry.</summary>
    /// <param name="caller">The verified ingress caller context.</param>
    /// <param name="idempotencyKey">The caller's scoped idempotency key for this archive operation.</param>
    /// <param name="request">The confirmation payload carrying target, expected version, Preview digest, and Confirmation Artifact.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The pollable task identity and status on success, or a fail-closed refusal (<c>409 RenewPreview</c>, <c>409 idempotency_conflict</c>, <c>403</c>, <c>404</c>, or <c>503</c>).</returns>
    public async Task<ProjectArchiveTaskResult> ConfirmArchiveAsync(
        VerifiedProjectArchiveCaller caller,
        string idempotencyKey,
        ProjectArchiveConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (request is null
            || !HasValidCallerIdentity(caller)
            || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(idempotencyKey)
            || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(request.ProjectId)
            || request.ExpectedProjectVersion is < 1 or long.MaxValue)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Invalid", "invalid_archive_request", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(400, ReasonCode: "invalid_archive_request");
        }

        if (caller.Surface is ProjectArchiveSurface.McpCliCli or ProjectArchiveSurface.McpCliMcp)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "mcpcli_surface_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "mcpcli_surface_refused");
        }

        if (!IsInteractiveHumanCaller(caller))
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "RenewPreview", "non_interactive_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return RenewPreview();
        }

        if (IsTenantRole(caller.Role) && caller.Surface != ProjectArchiveSurface.ConfidentialWeb)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "confidential_web_required", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "confidential_web_required");
        }

        DurableTaskScope scope = new(caller.TenantId, caller.OriginalActorId, AdmissionOperation, idempotencyKey);
        try
        {
            // REQ-06: Check scoped idempotent retry BEFORE re-validating a spent Confirmation Artifact or live Project version.
            if (await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) is { } retry)
            {
                return retry;
            }

            (ProjectSdkState state, DurableTaskStreamHead head) = await ReadStateAsync(
                _commitStore, scope.TenantId, request.ProjectId, cancellationToken).ConfigureAwait(false);
            ProjectState domain = state.DomainState;
            if (!domain.IsCreated
                || domain.IsCreationAbandoned
                || !string.Equals(domain.TenantId, scope.TenantId, StringComparison.Ordinal)
                || !string.Equals(domain.ProjectId, request.ProjectId, StringComparison.Ordinal)
                || domain.ProjectFolder is not { ReferenceState: ReferenceState.Included, FolderId: { } folderId }
                || string.IsNullOrWhiteSpace(domain.Name))
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return Denied(caller.Role);
            }

            ProjectArchiveTaskTarget target = new(
                scope.TenantId,
                scope.ActorId,
                request.ProjectId,
                folderId,
                domain.FolderClaimGeneration,
                request.ExpectedProjectVersion);
            ActorAuthorityStatus permission = await _authority
                .CheckArchiveAuthorityAsync(caller, target, isPreview: false, cancellationToken)
                .ConfigureAwait(false);
            if (permission == ActorAuthorityStatus.Unavailable)
            {
                return Unavailable();
            }

            if (permission != ActorAuthorityStatus.Allowed)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return Denied(caller.Role);
            }

            if (domain.Lifecycle != ProjectLifecycle.Active || head.Version != request.ExpectedProjectVersion)
            {
                if (await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) is { } concurrentRetry)
                {
                    return concurrentRetry;
                }

                await RecordAuditBestEffortAsync(caller, "archive.denial", "RenewPreview", "stale_project_version", request.ProjectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return RenewPreview();
            }

            string expectedReferencesSha256 = ProjectArchiveReadRequest.HashReferences(
                domain.ProjectFolder,
                domain.FileReferences.Values.ToArray(),
                domain.MemoryReferences.Values.ToArray());
            ProjectArchivePreviewBody currentPreview = new(
                request.ProjectId,
                domain.Name,
                domain.Description,
                folderId,
                domain.FolderClaimGeneration,
                request.ExpectedProjectVersion,
                domain.FileReferences.Count,
                domain.MemoryReferences.Count,
                ReleasesOutgoingFolderClaim: domain.FolderClaimGeneration.HasValue,
                RetainsAuditableReferences: true);
            string expectedPreviewDigest = ComputePreviewDigest(scope.TenantId, currentPreview, expectedReferencesSha256);
            if (!string.Equals(request.PreviewDigest, expectedPreviewDigest, StringComparison.Ordinal))
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "RenewPreview", "preview_digest_mismatch", request.ProjectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return RenewPreview();
            }

            ProjectArchiveTaskBinding binding = new(
                target,
                caller.Role,
                caller.Surface,
                expectedReferencesSha256,
                expectedPreviewDigest);
            DurableTaskPrivateIntent privateIntent = new(
                JsonSerializer.Serialize(binding, JsonSerializerOptions.Web),
                _maxPrivateIntentBytes);
            try
            {
                privateIntent.Validate();
            }
            catch (ArgumentException)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Invalid", "private_intent_exceeded", request.ProjectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return new(400, ReasonCode: "invalid_archive_request");
            }

            string requestSha256 = NormalizedRequestDigest(target, expectedReferencesSha256, expectedPreviewDigest);
            string bindingSha256 = ConfirmationBindingDigest(caller, target, expectedPreviewDigest);
            ActorAuthorityStatus lastAuthority = ActorAuthorityStatus.Denied;
            bool versionChanged = false;
            DurableTaskAdmission admission = new(
                _store,
                _storeName,
                new ProjectArchiveAdmissionAuthorizer(async (candidate, hash, ct) =>
                {
                    if (candidate != scope || !string.Equals(hash, requestSha256, StringComparison.Ordinal))
                    {
                        return new DurableTaskAdmissionAuthority(false, true, null);
                    }

                    (ProjectSdkState currentState, DurableTaskStreamHead currentHead) = await ReadStateAsync(
                        _commitStore, target.TenantId, target.ProjectId, ct).ConfigureAwait(false);
                    versionChanged = currentHead.Version != target.ExpectedProjectVersion
                        || currentState.DomainState.Lifecycle != ProjectLifecycle.Active
                        || currentState.DomainState.FolderClaimGeneration != target.FolderClaimGeneration;
                    lastAuthority = await _authority
                        .CheckArchiveAuthorityAsync(caller, target, isPreview: false, ct)
                        .ConfigureAwait(false);
                    return !versionChanged && lastAuthority == ActorAuthorityStatus.Allowed
                        ? new DurableTaskAdmissionAuthority(true, RequiresConfirmation: true, ConfirmationBindingSha256: bindingSha256)
                        : new DurableTaskAdmissionAuthority(false, RequiresConfirmation: true, ConfirmationBindingSha256: null);
                }),
                _clock);

            DurableTaskAdmissionResult result = await admission
                .AdmitAsync(scope, requestSha256, privateIntent, request.ConfirmationToken, cancellationToken)
                .ConfigureAwait(false);
            if (result.Task is not null && result.Outcome == DurableTaskAdmissionOutcome.Admitted)
            {
                _ = await _auditStore.AppendAsync(
                    BuildAuditEntry(
                        "admitted:" + result.Task.TaskId,
                        caller,
                        "archive.task_admitted",
                        "Admitted",
                        null,
                        request.ProjectId,
                        folderId,
                        result.Task.TaskId),
                    cancellationToken).ConfigureAwait(false);
                return await ResultAsync(result.Task.TaskId, cancellationToken).ConfigureAwait(false);
            }

            if (await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) is { } racedRetry)
            {
                return racedRetry;
            }

            if (result.Outcome == DurableTaskAdmissionOutcome.Conflict)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Conflict", "idempotency_conflict", null, null, null, cancellationToken).ConfigureAwait(false);
                return Conflict();
            }

            if (result.Outcome == DurableTaskAdmissionOutcome.RenewConfirmation)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "RenewPreview", "confirmation_invalid_or_expired", request.ProjectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return RenewPreview();
            }

            if (lastAuthority == ActorAuthorityStatus.Unavailable)
            {
                return Unavailable();
            }

            if (versionChanged)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "RenewPreview", "stale_project_version", request.ProjectId, folderId, null, cancellationToken).ConfigureAwait(false);
                return RenewPreview();
            }

            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
            return Denied(caller.Role);
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return Unavailable();
        }
    }

    /// <summary>REQ-07 retained v1 Boolean-flag adapter in SDK-writer test composition: ignores any Boolean confirmation flag (such as <c>confirmed: true</c>), admits zero Durable Tasks, sends zero aggregate commands, writes one AD-26 Safe Metadata denial audit row, and returns <c>409 RequestPreview</c> in the v1 <c>SafeProblem</c> shape.</summary>
    /// <param name="caller">The caller metadata associated with the retained v1 request.</param>
    /// <param name="projectId">The requested Project identifier (sanitized before auditing).</param>
    /// <param name="rawBody">The raw retained v1 request body (intentionally ignored and never logged or echoed).</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>A <c>409 RequestPreview</c> v1 <c>SafeProblem</c> response.</returns>
    public async Task<ProjectArchiveSafeProblem> HandleRetainedV1ArchiveAsync(
        VerifiedProjectArchiveCaller caller,
        string projectId,
        ReadOnlyMemory<byte> rawBody,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        _ = rawBody; // Intentionally ignored: Boolean confirmation flags are never honored.

        string? safeProjectId = !string.IsNullOrWhiteSpace(projectId)
            && ProjectCommandValidator.IsSafePersistedReferenceIdentifier(projectId)
            ? projectId.Trim()
            : null;
        string? safeCorrelationId = SanitizeOptionalEnvelopeId(caller.CorrelationId);

        _ = await _auditStore.AppendAsync(
            BuildAuditEntry(
                UniqueIdHelper.GenerateSortableUniqueStringId(),
                caller,
                "archive.v1_boolean_flag_refused",
                "RequestPreview",
                "RequestPreview",
                safeProjectId,
                folderId: null,
                taskId: null),
            cancellationToken).ConfigureAwait(false);

        return new ProjectArchiveSafeProblem(
            Type: "https://hexalith.dev/errors/projects/RequestPreview",
            Title: "Confirmation preview required",
            Status: 409,
            Category: "confirmation_required",
            Code: "RequestPreview",
            Message: "An interactive server preview and single-use confirmation artifact are required before archiving a project.",
            CorrelationId: safeCorrelationId,
            Retryable: false,
            ClientAction: "request_preview",
            Details: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["visibility"] = "metadata_only",
            });
    }

    /// <summary>Cancels an admitted archive task before irreversible step 1 starts; returns <c>409</c> with current safe status once step 1 starts.</summary>
    /// <param name="caller">The verified original actor requesting cancellation.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The safe cancellation result omitting all private intent.</returns>
    public async Task<ProjectArchiveTaskResult> CancelAsync(
        VerifiedProjectArchiveCaller caller,
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (!HasValidCallerIdentity(caller) || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(taskId))
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "task_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
            return Denied(caller.Role);
        }

        if (caller.Surface is ProjectArchiveSurface.McpCliCli or ProjectArchiveSurface.McpCliMcp)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "mcpcli_surface_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "mcpcli_surface_refused");
        }

        if (!IsInteractiveHumanCaller(caller))
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "non_interactive_refused", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "non_interactive_refused");
        }

        if (IsTenantRole(caller.Role) && caller.Surface != ProjectArchiveSurface.ConfidentialWeb)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "confidential_web_required", null, null, null, cancellationToken).ConfigureAwait(false);
            return new(403, ReasonCode: "confidential_web_required");
        }

        try
        {
            DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
                .ResolveWorkerSnapshotAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is null
                || !string.Equals(caller.TenantId, snapshot.Task.Scope.TenantId, StringComparison.Ordinal)
                || !string.Equals(caller.OriginalActorId, snapshot.Task.Scope.ActorId, StringComparison.Ordinal)
                || DeserializeBinding(snapshot.PrivateIntent, snapshot.Task.Scope, snapshot.Task.RequestSha256) is not { } binding
                || caller.Role != binding.CallerRole)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "task_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return Denied(caller.Role);
            }

            ActorAuthorityStatus authority = await _authority
                .CheckArchiveAuthorityAsync(caller, binding.Target, isPreview: false, cancellationToken)
                .ConfigureAwait(false);
            if (authority == ActorAuthorityStatus.Unavailable)
            {
                return Unavailable();
            }

            if (authority != ActorAuthorityStatus.Allowed)
            {
                await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "task_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
                return Denied(caller.Role);
            }

            DurableTaskCancellationResult cancelled = await _trustedTasks
                .CancelAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (cancelled.Outcome == DurableTaskCancellationOutcome.NotFound || cancelled.Current is null)
            {
                return Denied(caller.Role);
            }

            if (cancelled.Outcome == DurableTaskCancellationOutcome.Cancelled)
            {
                await RecordAuditBestEffortAsync(
                    caller,
                    "archive.task_cancelled",
                    "Cancelled",
                    null,
                    binding.Target.ProjectId,
                    binding.Target.FolderId,
                    taskId,
                    cancellationToken).ConfigureAwait(false);
                return new(200, taskId, DurableTaskStatus.Cancelled);
            }

            return new(409, taskId, cancelled.Current.Progress.Status, "irreversible_step_started");
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return Unavailable();
        }
    }

    /// <summary>Returns safe task status only after reauthorizing the original actor for the persisted target, omitting all private intent.</summary>
    /// <param name="caller">The verified original actor polling task status.</param>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The safe task status result.</returns>
    public async Task<ProjectArchiveTaskResult> PollAsync(
        VerifiedProjectArchiveCaller caller,
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (!HasValidCallerIdentity(caller) || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(taskId))
        {
            return Denied(caller.Role);
        }

        if (caller.Surface is ProjectArchiveSurface.McpCliCli or ProjectArchiveSurface.McpCliMcp)
        {
            return new(403, ReasonCode: "mcpcli_surface_refused");
        }

        if (!IsInteractiveHumanCaller(caller))
        {
            return new(403, ReasonCode: "non_interactive_refused");
        }

        if (IsTenantRole(caller.Role) && caller.Surface != ProjectArchiveSurface.ConfidentialWeb)
        {
            return new(403, ReasonCode: "confidential_web_required");
        }

        try
        {
            DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
                .ResolveWorkerSnapshotAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is null
                || !string.Equals(caller.TenantId, snapshot.Task.Scope.TenantId, StringComparison.Ordinal)
                || !string.Equals(caller.OriginalActorId, snapshot.Task.Scope.ActorId, StringComparison.Ordinal)
                || DeserializeBinding(snapshot.PrivateIntent, snapshot.Task.Scope, snapshot.Task.RequestSha256) is not { } binding
                || caller.Role != binding.CallerRole)
            {
                return Denied(caller.Role);
            }

            ActorAuthorityStatus authority = await _authority
                .CheckArchiveAuthorityAsync(caller, binding.Target, isPreview: false, cancellationToken)
                .ConfigureAwait(false);
            return authority switch
            {
                ActorAuthorityStatus.Allowed => Result(snapshot),
                ActorAuthorityStatus.Unavailable => Unavailable(),
                _ => Denied(caller.Role),
            };
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return Unavailable();
        }
    }

    /// <summary>Advances or recovers an admitted archive task through steps 1, 2, and 3 using only its persisted private intent.</summary>
    /// <param name="taskId">A task identifier delivered by the trusted scheduler.</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The current safe task status result.</returns>
    public async Task<ProjectArchiveTaskResult> RunWorkerAsync(string taskId, CancellationToken cancellationToken = default)
        => (await RunWorkerWithReadOutcomeAsync(taskId, cancellationToken).ConfigureAwait(false)).Result;

    /// <summary>Advances or recovers an admitted archive task and exposes the attempted step-3 read outcome to the isolated runner without modifying public task status.</summary>
    /// <param name="taskId">The committed Durable Task identifier.</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The safe task status result and optional internal step-3 read outcome.</returns>
    internal async Task<(ProjectArchiveTaskResult Result, ProjectArchiveReadOutcome? ReadOutcome)> RunWorkerWithReadOutcomeAsync(
        string taskId,
        CancellationToken cancellationToken = default)
    {
        ProjectArchiveConfirmReadEffect? confirmation = null;
        try
        {
            DurableTaskLease? lease = await _commitStore
                .TakeOverWithBatchRecoveryAsync(_execution, taskId, cancellationToken)
                .ConfigureAwait(false);
            DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
                .ResolveWorkerSnapshotAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is null)
            {
                return (new(404, ReasonCode: "task_unavailable"), null);
            }

            if (snapshot.Progress.IsTerminal || snapshot.Progress.NeedsAttention)
            {
                return (Result(snapshot), null);
            }

            ProjectArchiveTaskBinding? binding = DeserializeBinding(
                snapshot.PrivateIntent,
                snapshot.Task.Scope,
                snapshot.Task.RequestSha256);
            if (binding is null)
            {
                return (Unavailable(), null);
            }

            if (lease is not null)
            {
                long committedVersion = binding.Target.ExpectedProjectVersion + 1;
                ProjectArchiveCommitEffect step1 = new(
                    _commitStore,
                    _trustedTasks,
                    _aggregate,
                    _authority,
                    binding,
                    lease.Owner,
                    _clock,
                    _afterAppend);
                string? step1Receipt = await _execution
                    .RunIrreversibleStepAsync(lease, 1, step1, cancellationToken)
                    .ConfigureAwait(false);
                if (step1Receipt is not null)
                {
                    if (!string.Equals(step1Receipt, ProjectArchiveCommitEffect.ReceiptFor(committedVersion), StringComparison.Ordinal))
                    {
                        return await FailInvalidReceiptAsync(lease, cancellationToken).ConfigureAwait(false);
                    }

                    ProjectArchiveReleaseClaimEffect step2 = new(
                        _commitStore,
                        _trustedTasks,
                        _claimAggregate,
                        binding,
                        lease.Owner,
                        _clock,
                        _afterClaimRelease);
                    string? step2Receipt = await _execution
                        .RunStepAsync(lease, 2, step2, cancellationToken)
                        .ConfigureAwait(false);
                    if (step2Receipt is not null)
                    {
                        if (!ProjectArchiveReleaseClaimEffect.IsReceipt(step2Receipt, binding.Target.ProjectId, binding.Target.FolderClaimGeneration))
                        {
                            return await FailInvalidReceiptAsync(lease, cancellationToken).ConfigureAwait(false);
                        }

                        confirmation = new(_read, binding, _trustedTasks, lease.Owner, _authority, _clock);
                        string? step3Receipt = await _execution
                            .RunStepAsync(lease, 3, confirmation, cancellationToken)
                            .ConfigureAwait(false);
                        if (step3Receipt is not null)
                        {
                            if (!ProjectArchiveConfirmReadEffect.IsReceipt(step3Receipt, committedVersion, lease.Fence))
                            {
                                return await FailInvalidReceiptAsync(lease, cancellationToken).ConfigureAwait(false);
                            }

                            if (_afterReadReceipt is not null)
                            {
                                await _afterReadReceipt(cancellationToken).ConfigureAwait(false);
                            }

                            _ = await _execution
                                .CompleteAsync(lease, DurableTaskStatus.Succeeded, cancellationToken)
                                .ConfigureAwait(false);
                        }
                    }
                }
            }

            return (await ResultAsync(taskId, cancellationToken).ConfigureAwait(false), confirmation?.Outcome);
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            try
            {
                return (await ResultAsync(taskId, cancellationToken).ConfigureAwait(false), confirmation?.Outcome);
            }
            catch (Exception statusException) when (IsDependencyFailure(statusException, cancellationToken))
            {
                return (Unavailable(), confirmation?.Outcome);
            }
        }
    }

    /// <summary>Reads the committed public task status and content-free receipts (omitting private intent).</summary>
    /// <param name="taskId">The committed task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The public task snapshot, or null when absent.</returns>
    public Task<DurableTaskSnapshot?> ReadTrustedStatusAsync(string taskId, CancellationToken cancellationToken = default)
        => _trustedTasks.GetStatusAsync(taskId, cancellationToken);

    /// <summary>Builds the canonical EventStore aggregate target for a Project stream.</summary>
    /// <param name="tenantId">The owning Tenant identifier.</param>
    /// <param name="projectId">The Project identifier.</param>
    /// <returns>The canonical aggregate target.</returns>
    internal static DurableTaskAggregateTarget TargetFor(string tenantId, string projectId)
        => new(tenantId, ProjectSdkAggregate.DomainName, projectId);

    /// <summary>Builds the canonical EventStore aggregate target for an AD-35 Folder claim stream.</summary>
    /// <param name="tenantId">The owning Tenant identifier.</param>
    /// <param name="folderId">The Folder identifier.</param>
    /// <returns>The canonical claim aggregate target.</returns>
    internal static DurableTaskAggregateTarget ClaimTargetFor(string tenantId, string folderId)
        => new(tenantId, ProjectFolderClaimAggregate.DomainName, folderId);

    /// <summary>Rehydrates the authoritative Project stream from EventStore's bounded O(1) step commit store.</summary>
    /// <param name="commitStore">The bounded step commit store.</param>
    /// <param name="tenantId">The owning Tenant identifier.</param>
    /// <param name="projectId">The Project identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The folded SDK state and current stream head.</returns>
    internal static async Task<(ProjectSdkState State, DurableTaskStreamHead Head)> ReadStateAsync(
        IDurableTaskStepCommitStore commitStore,
        string tenantId,
        string projectId,
        CancellationToken cancellationToken)
    {
        DurableTaskAggregateTarget target = TargetFor(tenantId, projectId);
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(target, cancellationToken).ConfigureAwait(false);
        if (head.Version == 0)
        {
            return (new ProjectSdkState(), head);
        }

        IReadOnlyList<DurableTaskStoredEvent> events = await commitStore
            .ReadEventsAsync(target, 1, head.Version, cancellationToken)
            .ConfigureAwait(false);
        return (FoldEvents(head, events), head);
    }

    /// <summary>Rehydrates the authoritative AD-35 Folder claim stream from EventStore's bounded O(1) step commit store.</summary>
    /// <param name="commitStore">The bounded step commit store.</param>
    /// <param name="claimTarget">The claim aggregate target.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The folded claim state, head, and stored events.</returns>
    internal static async Task<(ProjectFolderClaimState State, DurableTaskStreamHead Head, IReadOnlyList<DurableTaskStoredEvent> Events)> ReadClaimStateAsync(
        IDurableTaskStepCommitStore commitStore,
        DurableTaskAggregateTarget claimTarget,
        CancellationToken cancellationToken)
    {
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(claimTarget, cancellationToken).ConfigureAwait(false);
        if (head.Version == 0)
        {
            return (new ProjectFolderClaimState(), head, []);
        }

        IReadOnlyList<DurableTaskStoredEvent> events = await commitStore
            .ReadEventsAsync(claimTarget, 1, head.Version, cancellationToken)
            .ConfigureAwait(false);
        return (FoldClaimEvents(head, events), head, events);
    }

    /// <summary>Folds persisted Project events into a <see cref="ProjectSdkState"/>.</summary>
    /// <param name="head">The persisted stream head.</param>
    /// <param name="events">The persisted ordered stream events.</param>
    /// <returns>The folded SDK Project state.</returns>
    internal static ProjectSdkState FoldEvents(DurableTaskStreamHead head, IReadOnlyList<DurableTaskStoredEvent> events)
        => ProjectSetupUpdateWorkflow.FoldEvents(head, events);

    /// <summary>Folds persisted AD-35 Folder claim events into a <see cref="ProjectFolderClaimState"/>.</summary>
    /// <param name="head">The persisted claim stream head.</param>
    /// <param name="events">The persisted ordered claim stream events.</param>
    /// <returns>The folded claim state.</returns>
    internal static ProjectFolderClaimState FoldClaimEvents(DurableTaskStreamHead head, IReadOnlyList<DurableTaskStoredEvent> events)
    {
        ProjectFolderClaimState state = new();
        foreach (DurableTaskStoredEvent item in events)
        {
            if (item.SequenceNumber != state.Version + 1
                || !string.Equals(item.TenantId, head.TenantId, StringComparison.Ordinal)
                || !string.Equals(item.Domain, head.Domain, StringComparison.Ordinal)
                || !string.Equals(item.AggregateId, head.AggregateId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Folder claim stream event does not match its stored position.");
            }

            IEventPayload payload = ReadModelBackedEventStore.DeserializeEvent(item.EventTypeName, item.Payload);
            switch (payload)
            {
                case ProjectFolderClaimAcquired acquired:
                    state.Apply(acquired);
                    break;
                case ProjectFolderClaimReleased released:
                    state.Apply(released);
                    break;
                case ProjectFolderClaimClosed closed:
                    state.Apply(closed);
                    break;
                case ProjectFolderClaimRejected rejected:
                    state.Apply(rejected);
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported AD-35 claim event type '{payload.GetType().FullName}'.");
            }
        }

        return state.Version == head.Version
            ? state
            : throw new InvalidOperationException("Folder claim stream version does not match its contents.");
    }

    /// <summary>Computes the canonical lowercase SHA-256 digest of a server Preview.</summary>
    /// <param name="tenantId">The owning Tenant identifier.</param>
    /// <param name="preview">The server Preview body.</param>
    /// <param name="expectedReferencesSha256">The canonical structural reference digest.</param>
    /// <returns>A canonical 64-character lowercase SHA-256 hex digest.</returns>
    internal static string ComputePreviewDigest(
        string tenantId,
        ProjectArchivePreviewBody preview,
        string expectedReferencesSha256)
    {
        object canonical = new
        {
            Action = ActionName,
            TenantId = tenantId,
            preview.ProjectId,
            preview.ProjectName,
            preview.Description,
            preview.FolderId,
            preview.FolderClaimGeneration,
            preview.ExpectedProjectVersion,
            preview.LinkedFileCount,
            preview.LinkedMemoryCount,
            preview.ReleasesOutgoingFolderClaim,
            preview.RetainsAuditableReferences,
            ExpectedReferencesSha256 = expectedReferencesSha256,
        };
        return Digest(canonical);
    }

    /// <summary>Deserializes and validates the committed private archive intent bound to a Durable Task scope and digest.</summary>
    /// <param name="privateIntent">The raw private intent string from EventStore.</param>
    /// <param name="scope">The committed task scope.</param>
    /// <param name="requestSha256">The committed normalized request digest.</param>
    /// <returns>The validated private archive binding, or null when corrupt or mismatched.</returns>
    internal static ProjectArchiveTaskBinding? DeserializeBinding(string? privateIntent, DurableTaskScope scope, string requestSha256)
    {
        if (string.IsNullOrWhiteSpace(privateIntent))
        {
            return null;
        }

        try
        {
            ProjectArchiveTaskBinding? binding = JsonSerializer.Deserialize<ProjectArchiveTaskBinding>(privateIntent, JsonSerializerOptions.Web);
            return binding is { ExpectedReferencesSha256.Length: 64, PreviewDigest.Length: 64 }
                && string.Equals(binding.Target.TenantId, scope.TenantId, StringComparison.Ordinal)
                && string.Equals(binding.Target.OriginalActorId, scope.ActorId, StringComparison.Ordinal)
                && string.Equals(NormalizedRequestDigest(binding.Target, binding.ExpectedReferencesSha256, binding.PreviewDigest), requestSha256, StringComparison.Ordinal)
                    ? binding
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<ProjectArchiveTaskResult?> FindRetryAsync(
        VerifiedProjectArchiveCaller caller,
        DurableTaskScope scope,
        ProjectArchiveConfirmRequest request,
        CancellationToken cancellationToken)
    {
        DurableTaskWorkerSnapshot? existing = await _trustedTasks
            .ResolveWorkerSnapshotByScopeAsync(scope, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return null;
        }

        if (existing.Task.Scope != scope
            || DeserializeBinding(existing.PrivateIntent, scope, existing.Task.RequestSha256) is not { } original)
        {
            return Unavailable();
        }

        if (caller.Role != original.CallerRole)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
            return Denied(caller.Role);
        }

        ActorAuthorityStatus authority = await _authority
            .CheckArchiveAuthorityAsync(caller, original.Target, isPreview: false, cancellationToken)
            .ConfigureAwait(false);
        if (authority == ActorAuthorityStatus.Unavailable)
        {
            return Unavailable();
        }

        if (authority != ActorAuthorityStatus.Allowed)
        {
            await RecordAuditBestEffortAsync(caller, "archive.denial", "Denied", "project_unavailable", null, null, null, cancellationToken).ConfigureAwait(false);
            return Denied(caller.Role);
        }

        bool equivalent = string.Equals(original.Target.ProjectId, request.ProjectId, StringComparison.Ordinal)
            && original.Target.ExpectedProjectVersion == request.ExpectedProjectVersion
            && string.Equals(original.PreviewDigest, request.PreviewDigest, StringComparison.Ordinal);
        if (equivalent)
        {
            return await ResultAsync(existing.Task.TaskId, cancellationToken).ConfigureAwait(false);
        }

        await RecordAuditBestEffortAsync(caller, "archive.denial", "Conflict", "idempotency_conflict", null, null, null, cancellationToken).ConfigureAwait(false);
        return Conflict();
    }

    private async ValueTask<ProjectArchiveTaskBinding?> ReadBindingAsync(
        DurableTaskScope scope,
        string digest,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(scope.Operation, AdmissionOperation, StringComparison.Ordinal))
        {
            return null;
        }

        DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
            .ResolveWorkerSnapshotByScopeAsync(scope, cancellationToken)
            .ConfigureAwait(false);
        return snapshot is not null
            && snapshot.Task.Scope == scope
            && string.Equals(snapshot.Task.RequestSha256, digest, StringComparison.Ordinal)
                ? DeserializeBinding(snapshot.PrivateIntent, scope, digest)
                : null;
    }

    private async Task<(ProjectArchiveTaskResult, ProjectArchiveReadOutcome?)> FailInvalidReceiptAsync(
        DurableTaskLease lease,
        CancellationToken cancellationToken)
    {
        _ = await _execution.CompleteAsync(lease, DurableTaskStatus.Failed, cancellationToken).ConfigureAwait(false);
        return (await ResultAsync(lease.Task.TaskId, cancellationToken).ConfigureAwait(false), ProjectArchiveReadOutcome.WrongScope);
    }

    private async Task<ProjectArchiveTaskResult> ResultAsync(string taskId, CancellationToken cancellationToken)
        => await ReadTrustedStatusAsync(taskId, cancellationToken).ConfigureAwait(false) is { } snapshot
            ? Result(snapshot.Task, snapshot.Progress)
            : Unavailable();

    private static ProjectArchiveTaskResult Result(DurableTaskWorkerSnapshot snapshot)
        => Result(snapshot.Task, snapshot.Progress);

    private static ProjectArchiveTaskResult Result(CommittedDurableTaskAdmission task, DurableTaskProgress progress)
        => new(
            progress.Status == DurableTaskStatus.Succeeded ? 200 : 202,
            task.TaskId,
            progress.Status,
            progress.Status switch
            {
                DurableTaskStatus.Rejected => "task_rejected",
                DurableTaskStatus.WaitingForDependency => "dependency_unavailable",
                DurableTaskStatus.NeedsAttention => "needs_attention",
                _ => null,
            });

    private async Task RecordAuditBestEffortAsync(
        VerifiedProjectArchiveCaller caller,
        string eventType,
        string outcome,
        string? reasonCode,
        string? projectId,
        string? folderId,
        string? taskId,
        CancellationToken cancellationToken)
    {
        try
        {
            _ = await _auditStore.AppendAsync(
                BuildAuditEntry(
                    UniqueIdHelper.GenerateSortableUniqueStringId(),
                    caller,
                    eventType,
                    outcome,
                    reasonCode,
                    projectId,
                    folderId,
                    taskId),
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            // Denial paths remain fail-closed even if audit storage is transiently unavailable.
        }
    }

    private ProjectArchiveAuditEntry BuildAuditEntry(
        string auditId,
        VerifiedProjectArchiveCaller caller,
        string eventType,
        string outcome,
        string? reasonCode,
        string? projectId,
        string? folderId,
        string? taskId)
        => new(
            auditId,
            SanitizeEnvelopeId(caller.TenantId),
            SanitizeEnvelopeId(caller.OriginalActorId),
            eventType,
            outcome,
            reasonCode,
            Enum.IsDefined(caller.Role) ? caller.Role : null,
            Enum.IsDefined(caller.Surface) ? caller.Surface : null,
            SanitizeReferenceId(projectId),
            SanitizeReferenceId(folderId),
            SanitizeOptionalEnvelopeId(taskId),
            SanitizeOptionalEnvelopeId(caller.CorrelationId),
            _clock.GetUtcNow());

    private static string NormalizedRequestDigest(
        ProjectArchiveTaskTarget target,
        string expectedReferencesSha256,
        string previewDigest)
        => Digest(new
        {
            Operation = AdmissionOperation,
            Action = ActionName,
            target.TenantId,
            target.ProjectId,
            target.FolderId,
            target.FolderClaimGeneration,
            target.ExpectedProjectVersion,
            ExpectedReferencesSha256 = expectedReferencesSha256,
            PreviewDigest = previewDigest,
        });

    private static string ConfirmationBindingDigest(
        VerifiedProjectArchiveCaller caller,
        ProjectArchiveTaskTarget target,
        string previewDigest)
        => Digest(new
        {
            Action = ActionName,
            Operation = AdmissionOperation,
            caller.TenantId,
            caller.OriginalActorId,
            SessionId = caller.SessionId,
            Surface = caller.Surface.ToString(),
            Role = caller.Role.ToString(),
            caller.AuthorizationEvidenceVersion,
            target.ProjectId,
            target.FolderId,
            target.FolderClaimGeneration,
            target.ExpectedProjectVersion,
            PreviewDigest = previewDigest,
        });

    private static bool HasValidCallerIdentity(VerifiedProjectArchiveCaller caller)
        => Enum.IsDefined(caller.Role)
            && Enum.IsDefined(caller.Surface)
            && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.TenantId)
            && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.OriginalActorId)
            && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.AuthorizationEvidenceVersion);

    private static bool IsInteractiveHumanCaller(VerifiedProjectArchiveCaller caller)
        => caller.IsInteractive
            && caller.Surface is ProjectArchiveSurface.ConfidentialWeb or ProjectArchiveSurface.InteractiveWeb
            && caller.Role is ProjectArchiveCallerRole.ProjectUser or ProjectArchiveCallerRole.TenantOperator or ProjectArchiveCallerRole.TenantProjectAdministrator
            && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.SessionId);

    private static bool IsTenantRole(ProjectArchiveCallerRole role)
        => role is ProjectArchiveCallerRole.TenantOperator or ProjectArchiveCallerRole.TenantProjectAdministrator;

    private static string SanitizeEnvelopeId(string? value)
        => value is not null && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(value.Trim())
            ? value.Trim()
            : string.Empty;

    private static string? SanitizeOptionalEnvelopeId(string? value)
        => value is not null && ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(value.Trim())
            ? value.Trim()
            : null;

    private static string? SanitizeReferenceId(string? value)
        => value is not null && ProjectCommandValidator.IsSafePersistedReferenceIdentifier(value.Trim())
            ? value.Trim()
            : null;

    private static string Digest<T>(T value)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web)));

    private static bool IsDependencyFailure(Exception exception, CancellationToken cancellationToken)
        => exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;

    private static ProjectArchiveTaskResult Denied(ProjectArchiveCallerRole role)
        => new(role == ProjectArchiveCallerRole.ProjectUser ? 404 : 403, ReasonCode: "project_unavailable");

    private static ProjectArchiveTaskResult RenewPreview() => new(409, ReasonCode: "RenewPreview");

    private static ProjectArchiveTaskResult Conflict() => new(409, ReasonCode: "idempotency_conflict");

    private static ProjectArchiveTaskResult Unavailable() => new(503, ReasonCode: "dependency_unavailable");
}
#endif
