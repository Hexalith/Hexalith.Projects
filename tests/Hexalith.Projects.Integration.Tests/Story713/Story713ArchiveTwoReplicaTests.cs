// <copyright file="Story713ArchiveTwoReplicaTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Queries;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.ArchiveCompletion;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Integration.Tests.Story71;
using Hexalith.Projects.Integration.Tests.Story72;
using Hexalith.Projects.Projections.ProjectAuditTimeline;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectList;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Projections.ProjectReferenceIndex;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.Resolution;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Claims;
using Hexalith.Projects.SdkWriter.Storage;
using Hexalith.Projects.SdkWriter.Workflow.Archive;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Projections.ProjectReads;
using Hexalith.Projects.Server.Queries;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

namespace Hexalith.Projects.Integration.Tests.Story713;

/// <summary>
/// Live two-replica Dapr + Redis qualification suite for Story 7.13 ("Archive an Active Project")
/// verifying every <c>REQ-01</c>..<c>REQ-12</c> and <c>INV-1</c>..<c>INV-7</c> requirement against
/// real persisted <c>Hexalith.EventStore</c> Durable Task primitives.
/// </summary>
public sealed class Story713ArchiveTwoReplicaTests(DockerDaprRedisTwoReplicaFixture fixture) : IClassFixture<DockerDaprRedisTwoReplicaFixture>
{
    private const string ProjectId = "01KAAZ831ABCDEFABCDEFAB713";
    private const string ProjectIdB = "01KAAZ831ABCDEFABCDEFAB714";
    private const string FolderId = "folder-archive-713";
    private const string FileId = "file-archive-713";
    private const string MemoryId = "01HZMEMORY0000000000000713";
    private const string Actor = "archive-user-a";
    private const string ActorB = "archive-user-b";
    private const string TenantOperatorActor = "tenant-operator-a";
    private const string TenantAdminActor = "tenant-admin-a";
    private const string SensitiveProjectName = "Confidential Board Strategy 713";
    private const string SensitiveDescription = "Executive Board Roadmap Summary 713";
    private const string StoreName = DockerDaprRedisTwoReplicaFixture.StoreName;
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Story", "7.13")]
    public async Task ProjectUserHappyPath_CommitsArchiveReleasesClaimConfirmsReadExcludesResolutionAndRetainsReferencesAcrossRestart()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);
        await ProjectAsync(fixture.ReplicaAStore, projectTarget, baselineEvents, "baseline-713", ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);

        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-1");
        ProjectArchivePreviewResult preview = await replicaA.RequestPreviewAsync(caller, "archive-happy", ProjectId, baselineHead.Version, ct);
        preview.HttpStatusCode.ShouldBe(200);
        preview.Preview.ShouldNotBeNull();
        preview.Preview.ProjectName.ShouldBe(SensitiveProjectName);
        preview.Preview.Description.ShouldBe(SensitiveDescription);
        preview.Preview.FolderId.ShouldBe(FolderId);
        preview.Preview.FolderClaimGeneration.ShouldBe(1);
        preview.Preview.LinkedFileCount.ShouldBe(1);
        preview.Preview.LinkedMemoryCount.ShouldBe(1);
        preview.Preview.ReleasesOutgoingFolderClaim.ShouldBeTrue();
        preview.Preview.RetainsAuditableReferences.ShouldBeTrue();
        preview.PreviewDigest.ShouldNotBeNullOrWhiteSpace();
        preview.ConfirmationToken.ShouldNotBeNullOrWhiteSpace();
        preview.ConfirmationExpiresAt.ShouldBe(Start.AddMinutes(15));
        preview.ToString().ShouldNotContain(preview.ConfirmationToken);
        preview.ToString().ShouldNotContain(SensitiveProjectName);

        // Plaintext ConfirmationToken must NEVER be persisted in Redis (only SHA-256 hash).
        string admissionKey = AdmissionKey(new DurableTaskScope(tenant, Actor, ProjectArchiveWorkflow.AdmissionOperation, "archive-happy"));
        string rawRedisValue = await fixture.ExecRedisCliAsync($"GET {admissionKey}", ct);
        rawRedisValue.ShouldNotContain(preview.ConfirmationToken);

        ProjectArchiveConfirmRequest confirmRequest = new(ProjectId, baselineHead.Version, preview.PreviewDigest, preview.ConfirmationToken);
        ProjectArchiveTaskResult admitted = await replicaB.ConfirmArchiveAsync(caller, "archive-happy", confirmRequest, ct);
        admitted.HttpStatusCode.ShouldBe(202);
        string taskId = admitted.TaskId.ShouldNotBeNull();
        admitted.Status.ShouldBe(DurableTaskStatus.Pending);

        // Public status, progress, poll, and AD-26 audit rows omit Descriptive Metadata, Preview body, token, and private intent.
        DurableTaskSnapshot publicStatus = (await replicaA.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        DurableTaskProgress publicProgress = (await replicaA.TrustedTasks.GetProgressAsync(publicStatus.Task.Scope, publicStatus.Task.RequestSha256, ct)).ShouldNotBeNull();
        ProjectArchiveTaskResult polled = await replicaA.PollAsync(caller, taskId, ct);
        IReadOnlyList<ProjectArchiveAuditEntry> auditRows = await auditStoreB.ListAsync(tenant, ct);
        auditRows.ShouldContain(row => row.EventType == "archive.task_admitted" && row.TaskId == taskId);
        foreach (string serialized in new[]
        {
            JsonSerializer.Serialize(admitted),
            JsonSerializer.Serialize(publicStatus),
            JsonSerializer.Serialize(publicProgress),
            JsonSerializer.Serialize(polled),
            JsonSerializer.Serialize(auditRows),
        })
        {
            serialized.ShouldNotContain(SensitiveProjectName);
            serialized.ShouldNotContain(SensitiveDescription);
            serialized.ShouldNotContain(preview.ConfirmationToken);
        }

        // Worker runs Step 1 (ProjectArchived) + Step 2 (AD-35 claim release), then waits at Step 3 while projection lags.
        (ProjectArchiveTaskResult waitingResult, ProjectArchiveReadOutcome? laggingOutcome) =
            await replicaA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        waitingResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        laggingOutcome.ShouldBe(ProjectArchiveReadOutcome.Stale);

        DurableTaskStreamHead archivedHead = await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct);
        archivedHead.Version.ShouldBe(baselineHead.Version + 1);
        IReadOnlyList<DurableTaskStoredEvent> archivedEvents = await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        ProjectArchived archivedEvent = DeserializeEvent(archivedEvents[^1]).ShouldBeOfType<ProjectArchived>();
        archivedEvent.Lifecycle.ShouldBe(ProjectLifecycle.Archived);
        archivedEvent.TaskStepKey.ShouldBe(taskId + "/step/1");
        archivedEvent.ExpectedProjectVersion.ShouldBe(baselineHead.Version);
        archivedEvent.ActorPrincipalId.ShouldBe(Actor);

        // Verify AD-35 outgoing claim released cleanly by Step 2 naming exact (ProjectId, Generation == 1).
        (ProjectFolderClaimState claimAfterStep2, DurableTaskStreamHead claimHeadAfterStep2, IReadOnlyList<DurableTaskStoredEvent> claimEvents) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, ct);
        claimAfterStep2.IsActive.ShouldBeFalse();
        claimAfterStep2.ActiveClaim.ShouldBeNull();
        claimHeadAfterStep2.Version.ShouldBe(2);
        ProjectFolderClaimReleased releasedEvent = DeserializeEvent(claimEvents[^1]).ShouldBeOfType<ProjectFolderClaimReleased>();
        releasedEvent.ProjectId.ShouldBe(ProjectId);
        releasedEvent.ReleasedGeneration.ShouldBe(1);
        releasedEvent.TaskId.ShouldBe(taskId);
        releasedEvent.TaskStepKey.ShouldBe(taskId + "/step/2");
        releasedEvent.ReasonCode.ShouldBe("project_archived");

        // Project exact version onto fresh restarted Replica B store, expire lease, and complete Step 3 -> Succeeded!
        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        await ProjectAsync(restartedB, projectTarget, archivedEvents, "archive-projected-713", ct);
        clock.ExpireLease();
        ProjectArchiveWorkflow freshB = Workflow(restartedB, authority, new ReadModelProjectArchiveAuditStore(restartedB, StoreName), clock);
        (ProjectArchiveTaskResult completed, ProjectArchiveReadOutcome? readOutcome) =
            await freshB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        completed.HttpStatusCode.ShouldBe(200);
        completed.Status.ShouldBe(DurableTaskStatus.Succeeded);
        readOutcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);

        DurableTaskSnapshot finalStatus = (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        finalStatus.Progress.Status.ShouldBe(DurableTaskStatus.Succeeded);
        finalStatus.Progress.Receipts.ShouldBe(
        [
            $"archive-committed:v{archivedHead.Version}",
            $"claim-released:{ProjectId}:g1",
            $"archive-read-confirmed:v{archivedHead.Version}:f2",
        ]);
        JsonSerializer.Serialize(finalStatus).ShouldNotContain(SensitiveProjectName);
        JsonSerializer.Serialize(finalStatus).ShouldNotContain(preview.ConfirmationToken);

        // Verify read model, reference index auditability, deduplicated audit timeline, and resolution exclusion!
        ReadModelEntry<ProjectReadModel> readEntry = await restartedB.GetAsync<ProjectReadModel>(
            ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Detail(tenant, ProjectId), ct);
        ProjectDetailItem detail = readEntry.Value.ShouldNotBeNull().Detail.ShouldNotBeNull();
        detail.Lifecycle.ShouldBe(ProjectLifecycle.Archived);
        detail.Sequence.ShouldBe(archivedHead.Version);
        detail.ProjectFolder.ShouldNotBeNull().FolderId.ShouldBe(FolderId);
        detail.FileReferences.ShouldHaveSingleItem().FileReferenceId.ShouldBe(FileId);
        detail.MemoryReferences.ShouldHaveSingleItem().MemoryReferenceId.ShouldBe(MemoryId);

        ProjectProjectionEnvelope[] envelopes = archivedEvents
            .Select(item => new ProjectProjectionEnvelope(tenant, item.SequenceNumber, (IProjectEvent)DeserializeEvent(item)))
            .ToArray();
        ProjectReferenceIndexProjection refIndex = ProjectReferenceIndexProjection.Empty.Apply(envelopes);
        refIndex.List(tenant, ProjectId).Count.ShouldBe(3);

        ProjectProjectionEnvelope duplicateAtLaterSeq = envelopes[^1] with { Sequence = archivedHead.Version + 11 };
        ProjectAuditTimelineItem auditRow = ProjectAuditTimelineProjection.Empty
            .Apply(envelopes)
            .Apply([duplicateAtLaterSeq])
            .List(tenant, ProjectId, null)
            .Where(item => item.OperationType == "project.archived")
            .ShouldHaveSingleItem();
        auditRow.TaskId.ShouldBe(taskId);
        JsonSerializer.Serialize(auditRow).ShouldNotContain(SensitiveProjectName);

        ProjectResolutionEngine resolutionEngine = new();
        ProjectResolutionCandidateEvidence candidate = new(
            ProjectId,
            detail.Name,
            detail.Lifecycle,
            [new ProjectResolutionMatchSignal("folder", FolderId, ProjectReasonCode.ProjectFolderMatched, ReferenceState.Included, clock.GetUtcNow())]);
        resolutionEngine.Resolve(
            new ProjectResolutionContext(tenant, tenant, IncludeArchived: false, Now: clock.GetUtcNow(), CorrelationId: "c1", TaskId: "t1"),
            [candidate]).Result.ShouldBe(ResolutionResult.NoMatch);
        resolutionEngine.Resolve(
            new ProjectResolutionContext(tenant, tenant, IncludeArchived: true, Now: clock.GetUtcNow(), CorrelationId: "c2", TaskId: "t2"),
            [candidate]).Result.ShouldBe(ResolutionResult.SingleCandidate);
    }

    [Theory]
    [InlineData(ProjectArchiveCallerRole.TenantOperator)]
    [InlineData(ProjectArchiveCallerRole.TenantProjectAdministrator)]
    [Trait("Story", "7.13")]
    public async Task TenantRole_RequiresConfidentialWebInspectionPermissionAndDurableInspectionAuditBeforePreviewDisclosure(
        ProjectArchiveCallerRole role)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        string actor = role == ProjectArchiveCallerRole.TenantOperator ? TenantOperatorActor : TenantAdminActor;
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);
        await ProjectAsync(fixture.ReplicaAStore, projectTarget, baselineEvents, "tenant-role-baseline", ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);

        // 1. Non-confidential Web surface refused fail-closed.
        VerifiedProjectArchiveCaller nonConfidential = new(
            tenant, actor, role, ProjectArchiveSurface.InteractiveWeb, "sess-op", true, "auth-v1", true, "corr-nonweb");
        ProjectArchivePreviewResult nonWebPreview = await replicaA.RequestPreviewAsync(nonConfidential, "non-web", ProjectId, baselineHead.Version, ct);
        nonWebPreview.HttpStatusCode.ShouldBe(403);
        nonWebPreview.ReasonCode.ShouldBe("confidential_web_required");
        nonWebPreview.Preview.ShouldBeNull();
        nonWebPreview.ConfirmationToken.ShouldBeNull();

        // 2. Confidential Web WITHOUT projects:inspect_descriptive_metadata refused fail-closed without disclosing Descriptive Metadata.
        VerifiedProjectArchiveCaller withoutInspect = new(
            tenant, actor, role, ProjectArchiveSurface.ConfidentialWeb, "sess-op", true, "auth-v1", HasDescriptiveMetadataInspectionPermission: false, "corr-noinspect");
        ProjectArchivePreviewResult noInspectPreview = await replicaA.RequestPreviewAsync(withoutInspect, "no-inspect", ProjectId, baselineHead.Version, ct);
        noInspectPreview.HttpStatusCode.ShouldBe(403);
        noInspectPreview.ReasonCode.ShouldBe("inspection_permission_required");
        noInspectPreview.Preview.ShouldBeNull();
        noInspectPreview.ConfirmationToken.ShouldBeNull();
        JsonSerializer.Serialize(noInspectPreview).ShouldNotContain(SensitiveProjectName);

        // 3. Audit sink failure during preview_inspection fails closed and discloses ZERO Descriptive Metadata.
        VerifiedProjectArchiveCaller authorizedOperator = withoutInspect with { HasDescriptiveMetadataInspectionPermission = true, CorrelationId = "corr-ok" };
        ProjectArchiveWorkflow failingAuditWorkflow = Workflow(fixture.ReplicaAStore, authority, new Story713FailingAuditStore(), clock);
        ProjectArchivePreviewResult failedAudit = await failingAuditWorkflow.RequestPreviewAsync(authorizedOperator, "audit-fail", ProjectId, baselineHead.Version, ct);
        failedAudit.HttpStatusCode.ShouldBe(503);
        failedAudit.Preview.ShouldBeNull();
        failedAudit.ConfirmationToken.ShouldBeNull();

        // 4. Confidential Web WITH projects:inspect_descriptive_metadata persists durable AD-26 inspection audit BEFORE disclosing Preview, then completes archive!
        ProjectArchivePreviewResult preview = await replicaA.RequestPreviewAsync(authorizedOperator, "tenant-role-happy", ProjectId, baselineHead.Version, ct);
        preview.HttpStatusCode.ShouldBe(200);
        preview.Preview.ShouldNotBeNull().ProjectName.ShouldBe(SensitiveProjectName);
        preview.ConfirmationToken.ShouldNotBeNullOrWhiteSpace();

        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        IReadOnlyList<ProjectArchiveAuditEntry> durableAudit = await new ReadModelProjectArchiveAuditStore(restartedB, StoreName).ListAsync(tenant, ct);
        durableAudit.ShouldContain(row => row.EventType == "archive.preview_inspection" && row.ActorId == actor && row.ProjectId == ProjectId);
        durableAudit.ShouldContain(row => row.EventType == "archive.denial" && row.ReasonCode == "confidential_web_required");
        durableAudit.ShouldContain(row => row.EventType == "archive.denial" && row.ReasonCode == "inspection_permission_required");
        JsonSerializer.Serialize(durableAudit).ShouldNotContain(SensitiveProjectName);
        JsonSerializer.Serialize(durableAudit).ShouldNotContain(preview.ConfirmationToken);

        ProjectArchiveTaskResult admitted = await replicaB.ConfirmArchiveAsync(
            authorizedOperator, "tenant-role-happy", new(ProjectId, baselineHead.Version, preview.PreviewDigest!, preview.ConfirmationToken), ct);
        string taskId = admitted.TaskId.ShouldNotBeNull();
        (await replicaA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        IReadOnlyList<DurableTaskStoredEvent> events = await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        await ProjectAsync(restartedB, projectTarget, events, "tenant-role-projected", ct);
        clock.ExpireLease();
        (await Workflow(restartedB, authority, new ReadModelProjectArchiveAuditStore(restartedB, StoreName), clock)
            .RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task ConfirmationSecurityAndSurfaceMatrix_RefusesAllUnauthorizedCrossBoundStaleExpiredReplayedAndTamperedRequests()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor, ActorB);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);

        VerifiedProjectArchiveCaller validUser = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-a");

        // 1. Folder read-only -> nondisclosing 404 on Preview and Confirm.
        authority.CanManage = false;
        (await replicaA.RequestPreviewAsync(validUser, "ro-key", ProjectId, baselineHead.Version, ct)).HttpStatusCode.ShouldBe(404);
        (await replicaA.ConfirmArchiveAsync(validUser, "ro-key", new(ProjectId, baselineHead.Version, new string('0', 64), new string('1', 64)), ct)).HttpStatusCode.ShouldBe(404);
        authority.CanManage = true;

        // 2. Cross-Tenant caller -> nondisclosing 404.
        VerifiedProjectArchiveCaller crossTenant = validUser with { TenantId = NewTenant() };
        (await replicaA.RequestPreviewAsync(crossTenant, "xt-key", ProjectId, baselineHead.Version, ct)).HttpStatusCode.ShouldBe(404);
        (await replicaA.ConfirmArchiveAsync(crossTenant, "xt-key", new(ProjectId, baselineHead.Version, new string('0', 64), new string('1', 64)), ct)).HttpStatusCode.ShouldBe(404);

        // 3. Issue a genuine Preview on InteractiveWeb, session-a, auth-v1.
        ProjectArchivePreviewResult preview = await replicaA.RequestPreviewAsync(validUser, "sec-main", ProjectId, baselineHead.Version, ct);
        preview.HttpStatusCode.ShouldBe(200);
        ProjectArchiveConfirmRequest validConfirm = new(ProjectId, baselineHead.Version, preview.PreviewDigest!, preview.ConfirmationToken!);

        // 4. Public McpCli CLI and MCP heads refused even with IsInteractive = true and valid token.
        foreach (ProjectArchiveSurface mcpSurface in new[] { ProjectArchiveSurface.McpCliCli, ProjectArchiveSurface.McpCliMcp })
        {
            VerifiedProjectArchiveCaller mcpCaller = validUser with { Surface = mcpSurface };
            (await replicaA.RequestPreviewAsync(mcpCaller, "mcp-prev", ProjectId, baselineHead.Version, ct)).HttpStatusCode.ShouldBe(403);
            ProjectArchiveTaskResult mcpConfirm = await replicaB.ConfirmArchiveAsync(mcpCaller, "sec-main", validConfirm, ct);
            mcpConfirm.HttpStatusCode.ShouldBe(403);
            mcpConfirm.ReasonCode.ShouldBe("mcpcli_surface_refused");
            mcpConfirm.TaskId.ShouldBeNull();
        }

        // 5. Service/Workflow, DelegatedService, NonInteractiveApi, IsInteractive=false, blank SessionId -> refused / 409 RenewPreview.
        VerifiedProjectArchiveCaller[] nonInteractiveCallers =
        [
            validUser with { Role = ProjectArchiveCallerRole.ServiceOrWorkflow },
            validUser with { Role = ProjectArchiveCallerRole.DelegatedService },
            validUser with { Surface = ProjectArchiveSurface.NonInteractiveApi },
            validUser with { IsInteractive = false },
            validUser with { SessionId = null },
        ];
        foreach (VerifiedProjectArchiveCaller nonInteractive in nonInteractiveCallers)
        {
            (await replicaA.RequestPreviewAsync(nonInteractive, "ni-prev", ProjectId, baselineHead.Version, ct)).HttpStatusCode.ShouldBe(403);
            ProjectArchiveTaskResult refused = await replicaB.ConfirmArchiveAsync(nonInteractive, "sec-main", validConfirm, ct);
            refused.HttpStatusCode.ShouldBe(409);
            refused.ReasonCode.ShouldBe("RenewPreview");
            refused.TaskId.ShouldBeNull();
        }

        // 6. Cross-session, cross-surface, changed authEvidenceVersion, different actor, tampered token -> 409 RenewPreview.
        (VerifiedProjectArchiveCaller Caller, ProjectArchiveConfirmRequest Request)[] renewCases =
        [
            (validUser with { SessionId = "session-other" }, validConfirm),
            (validUser with { Surface = ProjectArchiveSurface.ConfidentialWeb }, validConfirm),
            (validUser with { AuthorizationEvidenceVersion = "auth-v2" }, validConfirm),
            (validUser with { OriginalActorId = ActorB }, validConfirm),
            (validUser, validConfirm with { ConfirmationToken = FlipHex(validConfirm.ConfirmationToken) }),
        ];
        foreach ((VerifiedProjectArchiveCaller caller, ProjectArchiveConfirmRequest req) in renewCases)
        {
            ProjectArchiveTaskResult refused = await replicaB.ConfirmArchiveAsync(caller, "sec-main", req, ct);
            refused.HttpStatusCode.ShouldBe(409);
            refused.ReasonCode.ShouldBe("RenewPreview");
            refused.TaskId.ShouldBeNull();
        }

        // 7. Expired confirmation (> 15 minutes) -> 409 RenewPreview.
        clock.Advance(TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1)));
        ProjectArchiveTaskResult expired = await replicaB.ConfirmArchiveAsync(validUser, "sec-main", validConfirm, ct);
        expired.HttpStatusCode.ShouldBe(409);
        expired.ReasonCode.ShouldBe("RenewPreview");
        expired.TaskId.ShouldBeNull();

        // 8. Fresh Preview, then Project stream advances before Confirm -> 409 RenewPreview (stale version).
        ProjectArchivePreviewResult stalePreview = await replicaA.RequestPreviewAsync(validUser, "sec-stale", ProjectId, baselineHead.Version, ct);
        stalePreview.HttpStatusCode.ShouldBe(200);
        long advanced = await replicaB.CommitStore.AppendNonTaskEventsAsync(
            projectTarget,
            baselineHead.Version,
            [ToStepEvent(new ProjectSetupUpdated(tenant, ProjectId, ProjectSetup.Empty with { Goals = ["Concurrent setup"] }, Actor, "c", "t", "k", "f", clock.GetUtcNow()), clock.GetUtcNow())],
            Actor,
            "c",
            "k",
            ct);
        advanced.ShouldBe(baselineHead.Version + 1);
        ProjectArchiveTaskResult staleConfirm = await replicaB.ConfirmArchiveAsync(
            validUser, "sec-stale", new(ProjectId, baselineHead.Version, stalePreview.PreviewDigest!, stalePreview.ConfirmationToken!), ct);
        staleConfirm.HttpStatusCode.ShouldBe(409);
        staleConfirm.ReasonCode.ShouldBe("RenewPreview");
        staleConfirm.TaskId.ShouldBeNull();

        // 9. Fresh Preview at new version, confirm once, then replay consumed token under a DIFFERENT idempotency key -> 409 RenewPreview!
        ProjectArchivePreviewResult replayPreview = await replicaA.RequestPreviewAsync(validUser, "sec-consume-1", ProjectId, advanced, ct);
        replayPreview.HttpStatusCode.ShouldBe(200);
        ProjectArchiveConfirmRequest consumeReq = new(ProjectId, advanced, replayPreview.PreviewDigest!, replayPreview.ConfirmationToken!);
        ProjectArchiveTaskResult firstConsume = await replicaA.ConfirmArchiveAsync(validUser, "sec-consume-1", consumeReq, ct);
        firstConsume.HttpStatusCode.ShouldBe(202);
        firstConsume.TaskId.ShouldNotBeNull();

        ProjectArchiveTaskResult replayedOnNewScope = await replicaB.ConfirmArchiveAsync(validUser, "sec-consume-2", consumeReq, ct);
        replayedOnNewScope.HttpStatusCode.ShouldBe(409);
        replayedOnNewScope.ReasonCode.ShouldBe("RenewPreview");
        replayedOnNewScope.TaskId.ShouldBeNull();

        // Zero ProjectArchived events emitted throughout the entire security matrix; AD-26 denial audits recorded with zero leakage.
        (await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct))
            .Select(DeserializeEvent).OfType<ProjectArchived>().ShouldBeEmpty();
        IReadOnlyList<ProjectArchiveAuditEntry> audits = await auditStoreB.ListAsync(tenant, ct);
        audits.Count(row => row.EventType == "archive.denial").ShouldBeGreaterThanOrEqualTo(10);
        JsonSerializer.Serialize(audits).ShouldNotContain(SensitiveProjectName);
        JsonSerializer.Serialize(audits).ShouldNotContain(preview.ConfirmationToken!);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task RetainedV1BooleanConfirmationFlag_Returns409RequestPreviewSafeProblemAdmitsZeroTasksAndWritesOneAuditRow()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "sess-v1", correlationId: "corr-v1-flag");

        byte[] booleanConfirmedBody = Encoding.UTF8.GetBytes("{\"requestSchemaVersion\":\"v1\",\"archiveIntent\":\"archive\",\"confirmed\":true,\"secretMarker\":\"never-echo-v1-body\"}");
        ProjectArchiveSafeProblem problem = await replicaA.HandleRetainedV1ArchiveAsync(caller, ProjectId, booleanConfirmedBody, ct);

        problem.Status.ShouldBe(409);
        problem.Code.ShouldBe("RequestPreview");
        problem.ClientAction.ShouldBe("request_preview");
        problem.Retryable.ShouldBeFalse();
        problem.CorrelationId.ShouldBe("corr-v1-flag");
        problem.Details.ShouldContainKeyAndValue("visibility", "metadata_only");
        JsonSerializer.Serialize(problem).ShouldNotContain("never-echo-v1-body");

        // Zero Durable Tasks admitted, zero Project events appended, AD-35 claim untouched, exactly ONE AD-26 denial audit row written!
        (await replicaA.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(baselineHead.Version);
        (await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaA.CommitStore, claimTarget, ct)).State.IsActive.ShouldBeTrue();
        IReadOnlyList<ProjectArchiveAuditEntry> auditRows = await auditStoreB.ListAsync(tenant, ct);
        ProjectArchiveAuditEntry row = auditRows.ShouldHaveSingleItem();
        row.EventType.ShouldBe("archive.v1_boolean_flag_refused");
        row.Outcome.ShouldBe("RequestPreview");
        row.ReasonCode.ShouldBe("RequestPreview");
        row.TaskId.ShouldBeNull();
        row.ProjectId.ShouldBe(ProjectId);
        JsonSerializer.Serialize(row).ShouldNotContain("never-echo-v1-body");
        JsonSerializer.Serialize(row).ShouldNotContain(SensitiveProjectName);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task ScopedIdempotentRetryChangedIntentConflictAndCancelBeforeVsAfterStep1()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-retry");

        // Part A: Cancel BEFORE irreversible step 1 starts -> Cancelled, zero event, claim intact.
        ProjectArchivePreviewResult cancelPreview = await replicaA.RequestPreviewAsync(caller, "cancel-before-step1", ProjectId, baselineHead.Version, ct);
        ProjectArchiveTaskResult cancelAdmitted = await replicaA.ConfirmArchiveAsync(
            caller, "cancel-before-step1", new(ProjectId, baselineHead.Version, cancelPreview.PreviewDigest!, cancelPreview.ConfirmationToken!), ct);
        string cancelTaskId = cancelAdmitted.TaskId.ShouldNotBeNull();
        ProjectArchiveTaskResult cancelResult = await replicaB.CancelAsync(caller, cancelTaskId, ct);
        cancelResult.HttpStatusCode.ShouldBe(200);
        cancelResult.Status.ShouldBe(DurableTaskStatus.Cancelled);
        (await replicaB.RunWorkerAsync(cancelTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Cancelled);
        (await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(baselineHead.Version);
        (await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, ct)).State.IsActive.ShouldBeTrue();

        // Part B: Concurrent equivalent Confirm across Replica A & Replica B converges to single TaskId;
        // equivalent retry after token consumption and after commit returns original TaskId; changed intent -> nondisclosing 409!
        ProjectArchivePreviewResult mainPreview = await replicaA.RequestPreviewAsync(caller, "retry-scope", ProjectId, baselineHead.Version, ct);
        ProjectArchiveConfirmRequest mainConfirm = new(ProjectId, baselineHead.Version, mainPreview.PreviewDigest!, mainPreview.ConfirmationToken!);
        ProjectArchiveTaskResult[] raced = await Task.WhenAll(
            replicaA.ConfirmArchiveAsync(caller, "retry-scope", mainConfirm, ct),
            replicaB.ConfirmArchiveAsync(caller, "retry-scope", mainConfirm, ct));
        string taskId = raced[0].TaskId.ShouldNotBeNull();
        raced.Select(static r => r.TaskId).ShouldBe([taskId, taskId]);

        // Equivalent retry after token is already consumed (even if confirmation window later expires).
        clock.Advance(TimeSpan.FromMinutes(20));
        ProjectArchiveTaskResult retryBeforeCommit = await replicaB.ConfirmArchiveAsync(caller, "retry-scope", mainConfirm, ct);
        retryBeforeCommit.HttpStatusCode.ShouldBe(202);
        retryBeforeCommit.TaskId.ShouldBe(taskId);

        // Changed target/version/preview under same scope -> nondisclosing 409 omitting TaskId and Status!
        foreach (ProjectArchiveConfirmRequest different in new[]
        {
            mainConfirm with { ProjectId = ProjectIdB },
            mainConfirm with { ExpectedProjectVersion = baselineHead.Version + 1 },
            mainConfirm with { PreviewDigest = new string('e', 64) },
        })
        {
            ProjectArchiveTaskResult conflict = await replicaA.ConfirmArchiveAsync(caller, "retry-scope", different, ct);
            conflict.ShouldBe(new ProjectArchiveTaskResult(409, TaskId: null, Status: null, ReasonCode: "idempotency_conflict"));
        }

        // McpCli retry on existing valid scope is STILL refused!
        (await replicaA.ConfirmArchiveAsync(caller with { Surface = ProjectArchiveSurface.McpCliCli }, "retry-scope", mainConfirm, ct))
            .HttpStatusCode.ShouldBe(403);

        // Start irreversible step 1 -> Cancel AFTER step 1 starts returns 409 with current safe status!
        (await replicaA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        ProjectArchiveTaskResult lateCancel = await replicaB.CancelAsync(caller, taskId, ct);
        lateCancel.HttpStatusCode.ShouldBe(409);
        lateCancel.TaskId.ShouldBe(taskId);
        lateCancel.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        lateCancel.ReasonCode.ShouldBe("irreversible_step_started");

        // Finish projection & Step 3 -> Succeeded; equivalent retry AFTER commit returns 200 Succeeded with original TaskId!
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        await ProjectAsync(fixture.ReplicaBStore, projectTarget, committedEvents, "retry-after-commit", ct);
        clock.ExpireLease();
        (await replicaB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);

        ProjectArchiveTaskResult retryAfterCommit = await replicaA.ConfirmArchiveAsync(caller, "retry-scope", mainConfirm, ct);
        retryAfterCommit.HttpStatusCode.ShouldBe(200);
        retryAfterCommit.TaskId.ShouldBe(taskId);
        retryAfterCommit.Status.ShouldBe(DurableTaskStatus.Succeeded);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task PreCommitRevocationOutageVersionRaceLostReplyAndPreTakeoverLeaseExpiryPreserveZeroDuplicateEventsAndClaimSafety()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-races");

        // 1. Pre-commit revocation -> Rejected, zero ProjectArchived event, AD-35 claim NOT released!
        ProjectArchivePreviewResult p1 = await replicaA.RequestPreviewAsync(caller, "precommit-revoke", ProjectId, baselineHead.Version, ct);
        string revokedTask = (await replicaA.ConfirmArchiveAsync(caller, "precommit-revoke", new(ProjectId, baselineHead.Version, p1.PreviewDigest!, p1.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();
        authority.CanCommit = false;
        (await replicaB.RunWorkerAsync(revokedTask, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        (await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(baselineHead.Version);
        (await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, ct)).State.IsActive.ShouldBeTrue();
        authority.CanCommit = true;

        // 2. Pre-commit outage -> WaitingForDependency, zero event, claim kept; clears -> succeeds when projected? Wait, test outage then competing version race!
        ProjectArchivePreviewResult p2 = await replicaA.RequestPreviewAsync(caller, "precommit-outage", ProjectId, baselineHead.Version, ct);
        string outageTask = (await replicaA.ConfirmArchiveAsync(caller, "precommit-outage", new(ProjectId, baselineHead.Version, p2.PreviewDigest!, p2.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();
        authority.CommitUnavailable = true;
        (await replicaA.RunWorkerAsync(outageTask, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        (await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(baselineHead.Version);
        (await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, ct)).State.IsActive.ShouldBeTrue();
        authority.CommitUnavailable = false;

        // 3. Competing version race before commit -> authoritative Rejected, zero ProjectArchived event, claim NOT released!
        long racedVersion = await replicaB.CommitStore.AppendNonTaskEventsAsync(
            projectTarget,
            baselineHead.Version,
            [ToStepEvent(new ProjectSetupUpdated(tenant, ProjectId, ProjectSetup.Empty with { Goals = ["Raced update"] }, Actor, "c", "t", "k-race", "f-race", clock.GetUtcNow()), clock.GetUtcNow())],
            Actor,
            "c",
            "k-race",
            ct);
        racedVersion.ShouldBe(baselineHead.Version + 1);
        clock.ExpireLease();
        (await replicaB.RunWorkerAsync(outageTask, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        (await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct))
            .Select(DeserializeEvent).OfType<ProjectArchived>().ShouldBeEmpty();
        (await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, ct)).State.IsActive.ShouldBeTrue();

        // 4. Lease expiry BEFORE takeover blocks stalled worker at real SubmitStepAsync with ZERO ProjectArchived event,
        //    then fresh replacement takes over with lost-reply after commit, and a second fresh replica reconciles & completes!
        TaskCompletionSource stalledAtSubmit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseStalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Story72BlockingCommitStore blockingStore = new(
            CreateCommitStore(fixture.ReplicaAStore, clock),
            beforeSubmit: async token =>
            {
                stalledAtSubmit.TrySetResult();
                await releaseStalled.Task.WaitAsync(token).ConfigureAwait(false);
            });
        ProjectArchiveWorkflow stalledReplicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock, commitStore: blockingStore);
        ProjectArchivePreviewResult p3 = await stalledReplicaA.RequestPreviewAsync(caller, "expiry-and-lost-reply", ProjectId, racedVersion, ct);
        string taskId = (await stalledReplicaA.ConfirmArchiveAsync(caller, "expiry-and-lost-reply", new(ProjectId, racedVersion, p3.PreviewDigest!, p3.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();

        Task<ProjectArchiveTaskResult> stalledWorker = stalledReplicaA.RunWorkerAsync(taskId, ct);
        try
        {
            await stalledAtSubmit.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            // Expire lease BEFORE any replacement worker acquires!
            clock.ExpireLease();
            DurableTaskStepBinding expiredStep = (await replicaB.TrustedTasks.ResolveStepAsync(taskId, taskId + "/step/1", ct)).ShouldNotBeNull();
            expiredStep.AcceptsExecution(1, clock.GetUtcNow()).ShouldBeFalse();
            expiredStep.AcceptsExecution(1).ShouldBeFalse();

            releaseStalled.TrySetResult();
            _ = await stalledWorker.ConfigureAwait(true);

            // Stalled worker appended ZERO ProjectArchived events.
            (await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(racedVersion);
            (await replicaB.CommitStore.LookupStepAsync(projectTarget, new(expiredStep.Task, 1, taskId + "/step/1", 1), racedVersion, ct))
                .Outcome.ShouldBe(DurableTaskEffectLookup.Absent);
        }
        finally
        {
            releaseStalled.TrySetResult();
            _ = await stalledWorker.ConfigureAwait(true);
        }

        // Replacement worker commits Step 1 then crashes with lost reply BEFORE checkpoint 1 acknowledgement.
        ProjectArchiveWorkflow lostReplyB = Workflow(
            fixture.CreateFreshReplicaBStore(),
            authority,
            auditStoreB,
            clock,
            afterAppend: _ => Task.FromException(new IOException("Injected lost reply after ProjectArchived commit")));
        (await lostReplyB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskSnapshot afterLostReply = (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        afterLostReply.Progress.Receipts.ShouldBeEmpty();
        afterLostReply.Progress.EffectPending.ShouldBeTrue();
        (await replicaB.CommitStore.ReadHeadAsync(projectTarget, ct)).Version.ShouldBe(racedVersion + 1);

        // Fresh Replica A recovers Step 1 via Committed lookup (zero duplicate event!), runs Step 2 (releases claim), projects, and succeeds!
        clock.ExpireLease();
        DaprReadModelStore restartedA = fixture.CreateFreshReplicaAStore();
        ProjectArchiveWorkflow freshA = Workflow(restartedA, authority, new ReadModelProjectArchiveAuditStore(restartedA, StoreName), clock);
        (await freshA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        IReadOnlyList<DurableTaskStoredEvent> endEvents = await freshA.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        endEvents.Select(DeserializeEvent).OfType<ProjectArchived>().ShouldHaveSingleItem();
        await ProjectAsync(restartedA, projectTarget, endEvents, "recovered-713", ct);
        clock.ExpireLease();
        (await freshA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task PostCommitRevocationStillReleasesAd35ClaimAndDelayedStaleReleaseLeavesNewerHolderIntact()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow step1CrashA = Workflow(
            fixture.ReplicaAStore,
            authority,
            auditStoreA,
            clock,
            afterAppend: _ => Task.FromException(new IOException("Crash right after Step 1 commit")));
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-ad35");

        ProjectArchivePreviewResult preview = await step1CrashA.RequestPreviewAsync(caller, "ad35-exemption", ProjectId, baselineHead.Version, ct);
        string taskId = (await step1CrashA.ConfirmArchiveAsync(caller, "ad35-exemption", new(ProjectId, baselineHead.Version, preview.PreviewDigest!, preview.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();
        (await step1CrashA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        // Revoke actor's manage/commit authority AFTER Step 1 committed!
        // AD-35 exemption: Step 2 MUST STILL release the outgoing Folder claim so it is never stranded.
        authority.CanManage = false;
        authority.CanCommit = false;
        clock.ExpireLease();

        // Inject lost reply right after Step 2 releases (ProjectA, g=1) so we also prove Step 2 recovery AFTER Project B claims g=3!
        ProjectArchiveWorkflow step2LostReplyB = Workflow(
            fixture.CreateFreshReplicaBStore(),
            authority,
            auditStoreB,
            clock,
            afterClaimRelease: _ => Task.FromException(new IOException("Lost reply after Step 2 AD-35 release")));
        (await step2LostReplyB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        (ProjectFolderClaimState claimAfterRelease, DurableTaskStreamHead claimHeadAfterRelease, _) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(step2LostReplyB.CommitStore, claimTarget, ct);
        claimAfterRelease.IsActive.ShouldBeFalse();
        claimHeadAfterRelease.Version.ShouldBe(2);

        // Project B now acquires the released Folder at Generation == 3!
        ProjectFolderClaimAggregate claimAggregate = new(clock);
        AcquireProjectFolderClaim acquireB = new(ProjectIdB, "task-create-b", "task-create-b/step/1");
        CommandEnvelope acquireEnvelope = new(
            MessageId: "task-create-b/step/1",
            TenantId: tenant,
            Domain: ProjectFolderClaimAggregate.DomainName,
            AggregateId: FolderId,
            CommandType: nameof(AcquireProjectFolderClaim),
            Payload: JsonSerializer.SerializeToUtf8Bytes(acquireB, JsonSerializerOptions.Web),
            CorrelationId: "task-create-b",
            CausationId: null,
            UserId: ActorB,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal) { ["taskId"] = "task-create-b" });
        DomainResult acquiredBResult = claimAggregate.Handle(acquireB, claimAfterRelease, acquireEnvelope);
        acquiredBResult.IsSuccess.ShouldBeTrue();
        ProjectFolderClaimAcquired acquiredBEvent = acquiredBResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProjectFolderClaimAcquired>();
        acquiredBEvent.Generation.ShouldBe(3);
        long claimVersionWithB = await step2LostReplyB.CommitStore.AppendNonTaskEventsAsync(
            claimTarget, 2, [ToStepEvent(acquiredBEvent, acquiredBEvent.OccurredAt)], ActorB, "task-create-b", "task-create-b/step/1", ct);
        claimVersionWithB.ShouldBe(3);

        // Direct delayed/stale release naming (ProjectId, ExpectedGeneration: 1) MUST be rejected with stale_claim_generation leaving Project B untouched!
        (ProjectFolderClaimState claimWithB, _, _) = await ProjectArchiveWorkflow.ReadClaimStateAsync(step2LostReplyB.CommitStore, claimTarget, ct);
        ReleaseProjectFolderClaim delayedStaleRelease = new(ProjectId, 1, "delayed-task", "delayed-task/step/2", "project_archived");
        CommandEnvelope staleReleaseEnvelope = new(
            MessageId: "delayed-task/step/2",
            TenantId: tenant,
            Domain: ProjectFolderClaimAggregate.DomainName,
            AggregateId: FolderId,
            CommandType: nameof(ReleaseProjectFolderClaim),
            Payload: JsonSerializer.SerializeToUtf8Bytes(delayedStaleRelease, JsonSerializerOptions.Web),
            CorrelationId: "delayed-task",
            CausationId: null,
            UserId: Actor,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal) { ["taskId"] = "delayed-task" });
        DomainResult staleResult = claimAggregate.Handle(delayedStaleRelease, claimWithB, staleReleaseEnvelope);
        staleResult.IsRejection.ShouldBeTrue();
        staleResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProjectFolderClaimRejected>()
            .ReasonCode.ShouldBe("stale_claim_generation");

        // Now recover Project A's archive task on fresh Replica A AFTER Project B holds Generation 3!
        // Step 2 reconciles its own release at seq 2 without touching Project B's active claim, then Step 3 succeeds!
        DaprReadModelStore restartedA = fixture.CreateFreshReplicaAStore();
        IReadOnlyList<DurableTaskStoredEvent> archivedEvents = await step2LostReplyB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        await ProjectAsync(restartedA, projectTarget, archivedEvents, "ad35-projected", ct);
        clock.ExpireLease();
        ProjectArchiveWorkflow freshA = Workflow(restartedA, authority, new ReadModelProjectArchiveAuditStore(restartedA, StoreName), clock);
        (await freshA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);

        // Project B's Generation 3 claim remains 100% active and untouched!
        (ProjectFolderClaimState finalClaim, DurableTaskStreamHead finalClaimHead, _) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(freshA.CommitStore, claimTarget, ct);
        finalClaim.IsActive.ShouldBeTrue();
        finalClaim.ActiveClaim.ShouldNotBeNull().ProjectId.ShouldBe(ProjectIdB);
        finalClaim.ActiveClaim.Generation.ShouldBe(3);
        finalClaimHead.Version.ShouldBe(3);

        // Historical Project with FolderClaimGeneration == null archives cleanly without touching any claim stream.
        string historicalTenant = NewTenant();
        Story713ArchiveAuthority histAuthority = new(historicalTenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget histTarget = ProjectArchiveWorkflow.TargetFor(historicalTenant, ProjectId);
        DurableTaskAggregateTarget histClaimTarget = ProjectArchiveWorkflow.ClaimTargetFor(historicalTenant, FolderId);
        (DurableTaskStreamHead histHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, historicalTenant, clock, claimGeneration: null, ct);
        ProjectArchiveWorkflow histWorkflow = Workflow(fixture.ReplicaAStore, histAuthority, auditStoreA, clock);
        VerifiedProjectArchiveCaller histCaller = ProjectUserCaller(historicalTenant, Actor, ProjectArchiveSurface.InteractiveWeb, "sess-hist");
        ProjectArchivePreviewResult histPreview = await histWorkflow.RequestPreviewAsync(histCaller, "hist-archive", ProjectId, histHead.Version, ct);
        histPreview.Preview.ShouldNotBeNull().ReleasesOutgoingFolderClaim.ShouldBeFalse();
        string histTaskId = (await histWorkflow.ConfirmArchiveAsync(histCaller, "hist-archive", new(ProjectId, histHead.Version, histPreview.PreviewDigest!, histPreview.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();
        (await histWorkflow.RunWorkerAsync(histTaskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        IReadOnlyList<DurableTaskStoredEvent> histEvents = await histWorkflow.CommitStore.ReadEventsAsync(histTarget, cancellationToken: ct);
        await ProjectAsync(fixture.ReplicaAStore, histTarget, histEvents, "hist-projected", ct);
        clock.ExpireLease();
        (await histWorkflow.RunWorkerAsync(histTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
        (await histWorkflow.ReadTrustedStatusAsync(histTaskId, ct)).ShouldNotBeNull().Progress.Receipts[1]
            .ShouldBe(ProjectArchiveReleaseClaimEffect.NotApplicableReceipt);
        (await histWorkflow.CommitStore.ReadHeadAsync(histClaimTarget, ct)).Version.ShouldBe(0);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task CompletionReadLagDenialLaterVersionNotArchivedAndReferencesMismatchWithholdSucceededWithoutRejectingCommittedArchive()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);
        await ProjectAsync(fixture.ReplicaAStore, projectTarget, baselineEvents, "step3-baseline", ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, new ReadModelProjectArchiveAuditStore(fixture.ReplicaBStore, StoreName), clock);
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-step3");

        ProjectArchivePreviewResult preview = await replicaA.RequestPreviewAsync(caller, "step3-guards", ProjectId, baselineHead.Version, ct);
        string taskId = (await replicaA.ConfirmArchiveAsync(caller, "step3-guards", new(ProjectId, baselineHead.Version, preview.PreviewDigest!, preview.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();

        // 1. Lagging projection -> Stale.
        (ProjectArchiveTaskResult lagResult, ProjectArchiveReadOutcome? lagOutcome) = await replicaA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        lagResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        lagOutcome.ShouldBe(ProjectArchiveReadOutcome.Stale);

        IReadOnlyList<DurableTaskStoredEvent> archivedEvents = await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        long committedVersion = baselineHead.Version + 1;
        await ProjectAsync(fixture.ReplicaBStore, projectTarget, archivedEvents, "step3-archived", ct);
        string detailKey = ProjectReadModelKeys.Detail(tenant, ProjectId);
        ProjectReadModel exactArchivedModel = (await fixture.ReplicaBStore.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, ct)).Value.ShouldNotBeNull();

        // 2. Denied completion read -> Denied (never Rejected, checkpoint stays at 2!).
        authority.CanRead = false;
        clock.ExpireLease();
        (ProjectArchiveTaskResult deniedResult, ProjectArchiveReadOutcome? deniedOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        deniedResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        deniedOutcome.ShouldBe(ProjectArchiveReadOutcome.Denied);
        (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull().Progress.Checkpoint.ShouldBe(2);
        authority.CanRead = true;

        // 3. LaterVersion (projected sequence > expectedVersion + 1) -> LaterVersion.
        await SaveReadModelAsync(
            fixture.ReplicaBStore,
            detailKey,
            exactArchivedModel with { Sequence = committedVersion + 1, Detail = exactArchivedModel.Detail! with { Sequence = committedVersion + 1 } },
            ct);
        clock.ExpireLease();
        (ProjectArchiveTaskResult laterResult, ProjectArchiveReadOutcome? laterOutcome) = await replicaA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        laterResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        laterOutcome.ShouldBe(ProjectArchiveReadOutcome.LaterVersion);

        // 4. NotArchived (projected Lifecycle == Active at exact expectedVersion + 1) -> NotArchived.
        await SaveReadModelAsync(
            fixture.ReplicaBStore,
            detailKey,
            exactArchivedModel with { Detail = exactArchivedModel.Detail! with { Lifecycle = ProjectLifecycle.Active } },
            ct);
        clock.ExpireLease();
        (ProjectArchiveTaskResult notArchivedResult, ProjectArchiveReadOutcome? notArchivedOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        notArchivedResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        notArchivedOutcome.ShouldBe(ProjectArchiveReadOutcome.NotArchived);

        // 5. Restore exact archived model (exactVersion + 1, Archived, intact references) -> Succeeded!
        //    (Note: test uses fresh budget on the 5th attempt — dependencyFailureBudget is 5 so attempt 5 succeeds!)
        await SaveReadModelAsync(fixture.ReplicaBStore, detailKey, exactArchivedModel, ct);
        clock.ExpireLease();
        (ProjectArchiveTaskResult okResult, ProjectArchiveReadOutcome? okOutcome) = await replicaA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        okResult.Status.ShouldBe(DurableTaskStatus.Succeeded);
        okOutcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);
        (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull().Progress.Receipts.ShouldBe(
        [
            $"archive-committed:v{committedVersion}",
            $"claim-released:{ProjectId}:g1",
            $"archive-read-confirmed:v{committedVersion}:f5",
        ]);

        // 6. Phase 2 (fresh 5-attempt budget): ReferencesMismatch at exact expectedVersion + 1 withholds Succeeded
        //    without rejecting the committed archive, and succeeds once exact references are restored!
        string refTenant = NewTenant();
        Story713ArchiveAuthority refAuthority = new(refTenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget refTarget = ProjectArchiveWorkflow.TargetFor(refTenant, ProjectId);
        (DurableTaskStreamHead refBaselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, refTenant, clock, claimGeneration: 1, ct);
        ProjectArchiveWorkflow refReplicaA = Workflow(fixture.ReplicaAStore, refAuthority, auditStoreA, clock);
        ProjectArchiveWorkflow refReplicaB = Workflow(fixture.ReplicaBStore, refAuthority, new ReadModelProjectArchiveAuditStore(fixture.ReplicaBStore, StoreName), clock);
        VerifiedProjectArchiveCaller refCaller = ProjectUserCaller(refTenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-step3-refs");

        ProjectArchivePreviewResult refPreview = await refReplicaA.RequestPreviewAsync(refCaller, "step3-refs-mismatch", ProjectId, refBaselineHead.Version, ct);
        string refTaskId = (await refReplicaA.ConfirmArchiveAsync(refCaller, "step3-refs-mismatch", new(ProjectId, refBaselineHead.Version, refPreview.PreviewDigest!, refPreview.ConfirmationToken!), ct)).TaskId.ShouldNotBeNull();
        (await refReplicaA.RunWorkerAsync(refTaskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        IReadOnlyList<DurableTaskStoredEvent> refArchivedEvents = await refReplicaB.CommitStore.ReadEventsAsync(refTarget, cancellationToken: ct);
        long refCommittedVersion = refBaselineHead.Version + 1;
        await ProjectAsync(fixture.ReplicaBStore, refTarget, refArchivedEvents, "step3-refs-archived", ct);
        string refDetailKey = ProjectReadModelKeys.Detail(refTenant, ProjectId);
        ProjectReadModel exactRefModel = (await fixture.ReplicaBStore.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, refDetailKey, ct)).Value.ShouldNotBeNull();

        await SaveReadModelAsync(
            fixture.ReplicaBStore,
            refDetailKey,
            exactRefModel with { Detail = exactRefModel.Detail! with { FileReferences = [] } },
            ct);
        clock.ExpireLease();
        (ProjectArchiveTaskResult refMismatchResult, ProjectArchiveReadOutcome? refMismatchOutcome) = await refReplicaB.RunWorkerWithReadOutcomeAsync(refTaskId, ct);
        refMismatchResult.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        refMismatchOutcome.ShouldBe(ProjectArchiveReadOutcome.ReferencesMismatch);
        DurableTaskSnapshot afterRefMismatch = (await refReplicaB.ReadTrustedStatusAsync(refTaskId, ct)).ShouldNotBeNull();
        afterRefMismatch.Progress.Checkpoint.ShouldBe(2);
        afterRefMismatch.Progress.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        await SaveReadModelAsync(fixture.ReplicaBStore, refDetailKey, exactRefModel, ct);
        clock.ExpireLease();
        (ProjectArchiveTaskResult refOkResult, ProjectArchiveReadOutcome? refOkOutcome) = await refReplicaA.RunWorkerWithReadOutcomeAsync(refTaskId, ct);
        refOkResult.Status.ShouldBe(DurableTaskStatus.Succeeded);
        refOkOutcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);
        (await refReplicaB.ReadTrustedStatusAsync(refTaskId, ct)).ShouldNotBeNull().Progress.Receipts.ShouldBe(
        [
            $"archive-committed:v{refCommittedVersion}",
            $"claim-released:{ProjectId}:g1",
            $"archive-read-confirmed:v{refCommittedVersion}:f3",
        ]);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task CancelAndPoll_RefuseNonInteractiveCallersNonConfidentialTenantRolesAndRoleMismatchesWithoutTouchingActiveTask()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor, TenantOperatorActor);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);

        VerifiedProjectArchiveCaller projectUser = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-user");
        ProjectArchivePreviewResult userPreview = await replicaA.RequestPreviewAsync(projectUser, "guard-user-task", ProjectId, baselineHead.Version, ct);
        string userTaskId = (await replicaA.ConfirmArchiveAsync(
            projectUser,
            "guard-user-task",
            new(ProjectId, baselineHead.Version, userPreview.PreviewDigest!, userPreview.ConfirmationToken!),
            ct)).TaskId.ShouldNotBeNull();

        VerifiedProjectArchiveCaller tenantOperator = new(
            tenant,
            TenantOperatorActor,
            ProjectArchiveCallerRole.TenantOperator,
            ProjectArchiveSurface.ConfidentialWeb,
            "session-op",
            IsInteractive: true,
            AuthorizationEvidenceVersion: "auth-v1",
            HasDescriptiveMetadataInspectionPermission: true,
            CorrelationId: "corr-op");
        ProjectArchivePreviewResult opPreview = await replicaA.RequestPreviewAsync(tenantOperator, "guard-op-task", ProjectId, baselineHead.Version, ct);
        string opTaskId = (await replicaA.ConfirmArchiveAsync(
            tenantOperator,
            "guard-op-task",
            new(ProjectId, baselineHead.Version, opPreview.PreviewDigest!, opPreview.ConfirmationToken!),
            ct)).TaskId.ShouldNotBeNull();

        // 1. Non-interactive callers are refused fail-closed on BOTH CancelAsync and PollAsync.
        VerifiedProjectArchiveCaller[] nonInteractiveCallers =
        [
            projectUser with { Role = ProjectArchiveCallerRole.ServiceOrWorkflow },
            projectUser with { Role = ProjectArchiveCallerRole.DelegatedService },
            projectUser with { Surface = ProjectArchiveSurface.NonInteractiveApi },
            projectUser with { IsInteractive = false },
            projectUser with { SessionId = null },
        ];
        foreach (VerifiedProjectArchiveCaller nonInteractive in nonInteractiveCallers)
        {
            ProjectArchiveTaskResult cancelDenied = await replicaB.CancelAsync(nonInteractive, userTaskId, ct);
            cancelDenied.HttpStatusCode.ShouldBe(403);
            cancelDenied.ReasonCode.ShouldBe("non_interactive_refused");
            cancelDenied.TaskId.ShouldBeNull();

            ProjectArchiveTaskResult pollDenied = await replicaB.PollAsync(nonInteractive, userTaskId, ct);
            pollDenied.HttpStatusCode.ShouldBe(403);
            pollDenied.ReasonCode.ShouldBe("non_interactive_refused");
            pollDenied.TaskId.ShouldBeNull();
        }

        // 2. TenantOperator and TenantProjectAdministrator on non-confidential InteractiveWeb are refused on BOTH CancelAsync and PollAsync.
        foreach (ProjectArchiveCallerRole tenantRole in new[] { ProjectArchiveCallerRole.TenantOperator, ProjectArchiveCallerRole.TenantProjectAdministrator })
        {
            VerifiedProjectArchiveCaller nonConfidentialTenant = tenantOperator with
            {
                Role = tenantRole,
                Surface = ProjectArchiveSurface.InteractiveWeb,
            };
            ProjectArchiveTaskResult cancelDenied = await replicaB.CancelAsync(nonConfidentialTenant, opTaskId, ct);
            cancelDenied.HttpStatusCode.ShouldBe(403);
            cancelDenied.ReasonCode.ShouldBe("confidential_web_required");
            cancelDenied.TaskId.ShouldBeNull();

            ProjectArchiveTaskResult pollDenied = await replicaB.PollAsync(nonConfidentialTenant, opTaskId, ct);
            pollDenied.HttpStatusCode.ShouldBe(403);
            pollDenied.ReasonCode.ShouldBe("confidential_web_required");
            pollDenied.TaskId.ShouldBeNull();
        }

        // 3. Mismatched caller.Role against binding.CallerRole (even with matching OriginalActorId and valid surface) is refused fail-closed!
        VerifiedProjectArchiveCaller escalatedUserOnConfidentialWeb = projectUser with
        {
            Role = ProjectArchiveCallerRole.TenantOperator,
            Surface = ProjectArchiveSurface.ConfidentialWeb,
        };
        (await replicaB.CancelAsync(escalatedUserOnConfidentialWeb, userTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(403, ReasonCode: "project_unavailable"));
        (await replicaB.PollAsync(escalatedUserOnConfidentialWeb, userTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(403, ReasonCode: "project_unavailable"));

        VerifiedProjectArchiveCaller adminOnOperatorTask = tenantOperator with { Role = ProjectArchiveCallerRole.TenantProjectAdministrator };
        (await replicaB.CancelAsync(adminOnOperatorTask, opTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(403, ReasonCode: "project_unavailable"));
        (await replicaB.PollAsync(adminOnOperatorTask, opTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(403, ReasonCode: "project_unavailable"));

        VerifiedProjectArchiveCaller userRoleOnOperatorTask = tenantOperator with
        {
            Role = ProjectArchiveCallerRole.ProjectUser,
            Surface = ProjectArchiveSurface.InteractiveWeb,
        };
        (await replicaB.CancelAsync(userRoleOnOperatorTask, opTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(404, ReasonCode: "project_unavailable"));
        (await replicaB.PollAsync(userRoleOnOperatorTask, opTaskId, ct))
            .ShouldBe(new ProjectArchiveTaskResult(404, ReasonCode: "project_unavailable"));

        // Active tasks remain completely untouched (Pending) and can still be polled/cancelled by their original admitting callers.
        (await replicaB.PollAsync(projectUser, userTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Pending);
        (await replicaB.PollAsync(tenantOperator, opTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Pending);
        (await replicaB.CancelAsync(projectUser, userTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Cancelled);
        (await replicaB.CancelAsync(tenantOperator, opTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Cancelled);

        IReadOnlyList<ProjectArchiveAuditEntry> audits = await auditStoreB.ListAsync(tenant, ct);
        audits.Count(row => row.EventType == "archive.denial" && row.ReasonCode == "non_interactive_refused").ShouldBe(5);
        audits.Count(row => row.EventType == "archive.denial" && row.ReasonCode == "confidential_web_required").ShouldBe(2);
        audits.Count(row => row.EventType == "archive.denial" && row.ReasonCode == "task_unavailable").ShouldBe(3);
    }

    [Theory]
    [InlineData(ProjectArchiveCallerRole.TenantOperator)]
    [InlineData(ProjectArchiveCallerRole.TenantProjectAdministrator)]
    [Trait("Story", "7.13")]
    public async Task RequestPreview_ReturnsIdentical403ProjectUnavailableForTenantRolesOnMissingVsUnauthorizedProject(
        ProjectArchiveCallerRole role)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        string actor = role == ProjectArchiveCallerRole.TenantOperator ? TenantOperatorActor : TenantAdminActor;
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, actor) { CanManage = false };
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock);
        VerifiedProjectArchiveCaller tenantCaller = new(
            tenant,
            actor,
            role,
            ProjectArchiveSurface.ConfidentialWeb,
            "session-oracle",
            IsInteractive: true,
            AuthorizationEvidenceVersion: "auth-v1",
            HasDescriptiveMetadataInspectionPermission: true,
            CorrelationId: "corr-oracle");

        ProjectArchivePreviewResult missingResult = await replicaA.RequestPreviewAsync(
            tenantCaller, "oracle-missing", ProjectIdB, expectedProjectVersion: 1, ct);
        ProjectArchivePreviewResult unauthorizedResult = await replicaA.RequestPreviewAsync(
            tenantCaller, "oracle-unauth", ProjectId, baselineHead.Version, ct);

        missingResult.ShouldBe(new ProjectArchivePreviewResult(403, ReasonCode: "project_unavailable"));
        unauthorizedResult.ShouldBe(missingResult);
    }

    [Fact]
    [Trait("Story", "7.13")]
    public async Task Step2ClaimRelease_RetriesCleanlyAfterConcurrentClaimStreamVersionAdvanceAndReachesSucceeded()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story713Clock clock = new(Start);
        Story713ArchiveAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
        (DurableTaskStreamHead baselineHead, _) = await SeedActiveProjectAsync(fixture.ReplicaAStore, tenant, clock, claimGeneration: 1, ct);

        ReadModelProjectArchiveAuditStore auditStoreA = new(fixture.ReplicaAStore, StoreName);
        ReadModelProjectArchiveAuditStore auditStoreB = new(fixture.ReplicaBStore, StoreName);
        ProjectArchiveWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, auditStoreB, clock);

        int submitCount = 0;
        Story72BlockingCommitStore contendedCommitStore = new(
            CreateCommitStore(fixture.ReplicaAStore, clock),
            beforeSubmit: async token =>
            {
                // Submit #1 is Step 1 (ProjectArchived). Submit #2 is Step 2 (AD-35 claim release at claimHead.Version == 1).
                // Inject a competing AcquireProjectFolderClaim from ProjectIdB right before Step 2 submits, appending
                // ProjectFolderClaimRejected and advancing claimHead.Version from 1 -> 2 while ProjectId's generation 1 stays active!
                if (Interlocked.Increment(ref submitCount) != 2)
                {
                    return;
                }

                (ProjectFolderClaimState claimState, DurableTaskStreamHead claimHead, _) =
                    await ProjectArchiveWorkflow.ReadClaimStateAsync(replicaB.CommitStore, claimTarget, token).ConfigureAwait(false);
                claimHead.Version.ShouldBe(1);
                ProjectFolderClaimAggregate claimAggregate = new(clock);
                AcquireProjectFolderClaim competingAcquire = new(ProjectIdB, "competing-task", "competing-task/step/1");
                CommandEnvelope acquireEnvelope = new(
                    MessageId: "competing-task/step/1",
                    TenantId: tenant,
                    Domain: ProjectFolderClaimAggregate.DomainName,
                    AggregateId: FolderId,
                    CommandType: nameof(AcquireProjectFolderClaim),
                    Payload: JsonSerializer.SerializeToUtf8Bytes(competingAcquire, JsonSerializerOptions.Web),
                    CorrelationId: "competing-task",
                    CausationId: null,
                    UserId: ActorB,
                    Extensions: new Dictionary<string, string>(StringComparer.Ordinal) { ["taskId"] = "competing-task" });
                DomainResult competingResult = claimAggregate.Handle(competingAcquire, claimState, acquireEnvelope);
                competingResult.IsRejection.ShouldBeTrue();
                ProjectFolderClaimRejected rejectedEvent = competingResult.Events.ShouldHaveSingleItem().ShouldBeOfType<ProjectFolderClaimRejected>();
                long advancedClaimVersion = await replicaB.CommitStore.AppendNonTaskEventsAsync(
                    claimTarget,
                    claimHead.Version,
                    [ToStepEvent(rejectedEvent, clock.GetUtcNow())],
                    ActorB,
                    "competing-task",
                    "competing-task/step/1",
                    token).ConfigureAwait(false);
                advancedClaimVersion.ShouldBe(2);
            });

        ProjectArchiveWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, auditStoreA, clock, commitStore: contendedCommitStore);
        VerifiedProjectArchiveCaller caller = ProjectUserCaller(tenant, Actor, ProjectArchiveSurface.InteractiveWeb, "session-contention");
        ProjectArchivePreviewResult preview = await replicaA.RequestPreviewAsync(caller, "claim-contention", ProjectId, baselineHead.Version, ct);
        string taskId = (await replicaA.ConfirmArchiveAsync(
            caller,
            "claim-contention",
            new(ProjectId, baselineHead.Version, preview.PreviewDigest!, preview.ConfirmationToken!),
            ct)).TaskId.ShouldNotBeNull();

        // Attempt 1 commits Step 1 (ProjectArchived), hits concurrent claimHead advance (1 -> 2) on Step 2,
        // returns WaitingForDependency (NEVER NeedsAttention, NEVER Rejected!), and writes NO Rejected tombstone.
        ProjectArchiveTaskResult firstAttempt = await replicaA.RunWorkerAsync(taskId, ct);
        firstAttempt.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskSnapshot afterContention = (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        afterContention.Progress.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        afterContention.Progress.NeedsAttention.ShouldBeFalse();
        afterContention.Progress.Checkpoint.ShouldBe(1);
        afterContention.Progress.Receipts.ShouldBe([$"archive-committed:v{baselineHead.Version + 1}"]);

        // Step 2 outcome at claimHead.Version == 2 MUST still be Absent (no poisoned Rejected tombstone!).
        DurableTaskEffectStep step2Probe = new(afterContention.Task, 2, DurableTaskEffectStep.KeyFor(taskId, 2), 2);
        (await replicaB.CommitStore.LookupStepAsync(claimTarget, step2Probe, expectedVersion: 2, ct)).Outcome
            .ShouldBe(DurableTaskEffectLookup.Absent);

        // Project the committed archive onto fresh Replica B, expire lease, and retry!
        // Step 2 retries cleanly at claimHead.Version == 2 -> releases ProjectId generation 1 at seq 3 -> Step 3 -> Succeeded!
        IReadOnlyList<DurableTaskStoredEvent> archivedEvents = await replicaB.CommitStore.ReadEventsAsync(projectTarget, cancellationToken: ct);
        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        await ProjectAsync(restartedB, projectTarget, archivedEvents, "claim-contention-projected", ct);
        clock.ExpireLease();
        ProjectArchiveWorkflow freshB = Workflow(restartedB, authority, new ReadModelProjectArchiveAuditStore(restartedB, StoreName), clock);
        (ProjectArchiveTaskResult completed, ProjectArchiveReadOutcome? readOutcome) = await freshB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        completed.Status.ShouldBe(DurableTaskStatus.Succeeded);
        readOutcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);

        (ProjectFolderClaimState finalClaim, DurableTaskStreamHead finalClaimHead, IReadOnlyList<DurableTaskStoredEvent> claimEvents) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(freshB.CommitStore, claimTarget, ct);
        finalClaim.IsActive.ShouldBeFalse();
        finalClaimHead.Version.ShouldBe(3);
        DeserializeEvent(claimEvents[1]).ShouldBeOfType<ProjectFolderClaimRejected>();
        ProjectFolderClaimReleased released = DeserializeEvent(claimEvents[2]).ShouldBeOfType<ProjectFolderClaimReleased>();
        released.ProjectId.ShouldBe(ProjectId);
        released.ReleasedGeneration.ShouldBe(1);
        released.TaskId.ShouldBe(taskId);
        released.TaskStepKey.ShouldBe(taskId + "/step/2");

        (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull().Progress.Receipts.ShouldBe(
        [
            $"archive-committed:v{baselineHead.Version + 1}",
            $"claim-released:{ProjectId}:g1",
            $"archive-read-confirmed:v{baselineHead.Version + 1}:f2",
        ]);
    }

    private static string NewTenant() => "archive713-" + Guid.NewGuid().ToString("N")[..14];

    private static VerifiedProjectArchiveCaller ProjectUserCaller(
        string tenant,
        string actor,
        ProjectArchiveSurface surface,
        string sessionId,
        string? correlationId = null)
        => new(
            tenant,
            actor,
            ProjectArchiveCallerRole.ProjectUser,
            surface,
            sessionId,
            IsInteractive: true,
            AuthorizationEvidenceVersion: "auth-v1",
            HasDescriptiveMetadataInspectionPermission: false,
            CorrelationId: correlationId);

    private static string FlipHex(string hex)
        => (hex[0] == 'a' ? 'b' : 'a') + hex[1..];

    private static string AdmissionKey(DurableTaskScope scope)
        => "durable-task-admission-v1-" + Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new[] { scope.TenantId, scope.ActorId, scope.Operation, scope.IdempotencyKey })));

    private static DurableTaskStepEvent ToStepEvent(IEventPayload payload, DateTimeOffset occurredAt)
        => new(payload.GetType().FullName!, ReadModelBackedEventStore.SerializeEvent(payload), occurredAt);

    private static IEventPayload DeserializeEvent(DurableTaskStoredEvent stored)
        => ReadModelBackedEventStore.DeserializeEvent(stored.EventTypeName, stored.Payload);

    private static DurableTaskStepCommitStore CreateCommitStore(IReadModelStore store, TimeProvider clock)
    {
        DurableTaskAdmission admission = new(
            store,
            StoreName,
            new ProjectArchiveAdmissionAuthorizer((_, _, _) => ValueTask.FromResult(new DurableTaskAdmissionAuthority(false, false, null))),
            clock);
        return new DurableTaskStepCommitStore(store, StoreName, admission, clock);
    }

    private static ProjectArchiveWorkflow Workflow(
        IReadModelStore store,
        IProjectArchiveAuthority authority,
        IProjectArchiveAuditStore auditStore,
        TimeProvider clock,
        Func<CancellationToken, Task>? afterAppend = null,
        Func<CancellationToken, Task>? afterClaimRelease = null,
        Func<CancellationToken, Task>? afterReadReceipt = null,
        IDurableTaskStepCommitStore? commitStore = null)
    {
        IHostEnvironment environment = WebApplication.CreateSlimBuilder().Environment;
        HttpContextAccessor accessor = new();
        ProjectQueryEnvelopePrincipalBinding binding = new(
            accessor,
            new HttpContextProjectTenantContextAccessor(accessor),
            new ConfigurationBuilder().Build(),
            environment);
        ProjectAuthorizationGate gate = new(
            new TenantAccessAuthorizer(new InMemoryProjectTenantAccessProjectionStore(), new FixedUtcClock(clock.GetUtcNow()), new TenantAccessOptions()),
            new AllowingProjectEventStoreAuthorizationValidator(),
            new AllowingProjectDaprPolicyEvidenceProvider(),
            new InMemoryProjectDetailReadModel());
        ProjectReadQueryExecutor executor = new(
            store,
            gate,
            binding,
            new Story72ReadFolderDirectory(ProjectId, FolderId, allowsRead: false),
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "story713"),
            new ProjectReadAudit(store, clock),
            clock);
        return new ProjectArchiveWorkflow(
            store,
            StoreName,
            new ProjectSdkAggregate(clock),
            new ProjectFolderClaimAggregate(clock),
            authority,
            auditStore,
            (request, authorize, ct) =>
            {
                accessor.HttpContext.ShouldBeNull();
                return executor.GetArchiveConfirmationAsync(request, authorize, ct);
            },
            clock,
            afterAppend,
            afterClaimRelease,
            afterReadReceipt,
            commitStore);
    }

    private static async Task<(DurableTaskStreamHead Head, IReadOnlyList<DurableTaskStoredEvent> Events)> SeedActiveProjectAsync(
        DaprReadModelStore store,
        string tenant,
        TimeProvider clock,
        long? claimGeneration,
        CancellationToken ct)
    {
        DurableTaskStepCommitStore commitStore = CreateCommitStore(store, clock);
        if (claimGeneration is { } gen)
        {
            DurableTaskAggregateTarget claimTarget = ProjectArchiveWorkflow.ClaimTargetFor(tenant, FolderId);
            ProjectFolderClaimAcquired acquired = new(
                tenant,
                FolderId,
                ProjectId,
                gen,
                "seed-create-task",
                "seed-create-task/step/1",
                Actor,
                "seed-corr",
                $"claim:{tenant}:{FolderId}:g{gen.ToString(CultureInfo.InvariantCulture)}:seed-create-task/step/1",
                Start);
            _ = await commitStore.AppendNonTaskEventsAsync(
                claimTarget, 0, [ToStepEvent(acquired, Start)], Actor, "seed-corr", "seed-claim", ct).ConfigureAwait(false);
        }

        DurableTaskAggregateTarget projectTarget = ProjectArchiveWorkflow.TargetFor(tenant, ProjectId);
        ProjectCreated created = new(
            tenant,
            ProjectId,
            SensitiveProjectName,
            SensitiveDescription,
            "meta-ref-713",
            ProjectLifecycle.Active,
            Actor,
            "seed-corr",
            "seed-create-task",
            "seed-create",
            "sha256:seed-create",
            Start)
        {
            FolderId = FolderId,
            FolderDisplayName = "Archive Folder 713",
            FolderClaimGeneration = claimGeneration,
        };
        DurableTaskStepEvent[] events =
        [
            ToStepEvent(created, Start),
            ToStepEvent(new FileReferenceLinked(tenant, ProjectId, FileId, FolderId, new("Spec.md"), Actor, "seed-corr", "seed-file", "seed-file", "sha256:file", Start), Start),
            ToStepEvent(new MemoryLinked(tenant, ProjectId, MemoryId, new("Case 713"), Actor, "seed-corr", "seed-mem", "seed-mem", "sha256:mem", Start), Start),
        ];
        long version = await commitStore.AppendNonTaskEventsAsync(projectTarget, 0, events, Actor, "seed-corr", "seed-project", ct).ConfigureAwait(false);
        version.ShouldBe(3);
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(projectTarget, ct).ConfigureAwait(false);
        IReadOnlyList<DurableTaskStoredEvent> persisted = await commitStore.ReadEventsAsync(projectTarget, cancellationToken: ct).ConfigureAwait(false);
        return (head, persisted);
    }

    private static async Task ProjectAsync(
        DaprReadModelStore store,
        DurableTaskAggregateTarget target,
        IReadOnlyList<DurableTaskStoredEvent> events,
        string dispatch,
        CancellationToken ct)
    {
        ProjectionEventDto[] projected = events.Select(item => new ProjectionEventDto(
            item.EventTypeName,
            item.Payload,
            "json",
            item.SequenceNumber,
            item.OccurredAt,
            "projects",
            string.IsNullOrWhiteSpace(item.CorrelationId) ? item.TaskId : item.CorrelationId,
            item.ActorId,
            item.GlobalPosition)).ToArray();
        await new ProjectReadProjectionHandler(store, store).ProjectAsync(
            new ProjectionRequest(target.TenantId, target.Domain, target.AggregateId, projected), dispatch, ct).ConfigureAwait(false);
    }

    private static async Task SaveReadModelAsync(DaprReadModelStore store, string key, ProjectReadModel model, CancellationToken ct)
    {
        ReadModelEntry<ProjectReadModel> entry = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, key, ct).ConfigureAwait(false);
        (await store.TrySaveAsync(ProjectReadModelKeys.StoreName, key, model, entry.ETag.ShouldNotBeNull(), ct).ConfigureAwait(false)).ShouldBeTrue();
    }
}
#endif
