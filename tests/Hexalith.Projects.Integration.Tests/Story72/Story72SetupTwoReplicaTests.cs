#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Queries;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Integration.Tests.Story71;
using Hexalith.Projects.Projections.ProjectAuditTimeline;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectList;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.SdkWriter.Admission;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;
using Hexalith.Projects.SdkWriter.Workflow;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Projections.ProjectReads;
using Hexalith.Projects.Server.Queries;
using Hexalith.Projects.SetupCompletion;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

namespace Hexalith.Projects.Integration.Tests.Story72;

public sealed class Story72SetupTwoReplicaTests(DockerDaprRedisTwoReplicaFixture fixture) : IClassFixture<DockerDaprRedisTwoReplicaFixture>
{
    private const string ProjectId = "01KAAZ831ABCDEFABCDEFABCDF";
    private const string FolderId = "folder-setup";
    private const string Actor = "setup-actor";
    private const string MetadataReference = "metadata-ref-setup";
    private const string StoreName = DockerDaprRedisTwoReplicaFixture.StoreName;
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Story", "7.2")]
    public async Task ConcurrentAdmissionAndLostAppendRecoverOnceThroughTheAuthorizedRead()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        await ProjectAsync(fixture.ReplicaAStore, target, baselineEvents, "baseline", ct);

        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock,
            afterAppend: _ => Task.FromException(new IOException("Injected lost response")));
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        VerifiedProjectSetupCaller delegated = new(tenant, Actor, ProjectSetupCredentialKind.Delegated);
        ProjectSetup setup = NewSetup("Conduct sprint planning") with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.FileReference, "native-file", ProjectSetupReferenceDisposition.Exclude),
                new(ProjectContextSourceKind.Conversation, "native-conversation", ProjectSetupReferenceDisposition.Include),
            ],
        };
        ProjectSetup[] equivalents =
        [
            setup,
            setup with { Goals = ["  Conduct sprint planning  "], ReferencePolicy = setup.ReferencePolicy.Reverse().ToArray() },
        ];
        ProjectSetupTaskResult[] outcomes = await Task.WhenAll(
            replicaA.AdmitAsync(delegated, "update-race", Body(baselineHead.Version, equivalents[0]), ct),
            replicaB.AdmitAsync(delegated, "update-race", Body(baselineHead.Version, equivalents[1]), ct));
        string taskId = outcomes[0].TaskId.ShouldNotBeNull();
        outcomes.Select(static result => result.TaskId).ShouldBe([taskId, taskId]);
        outcomes.All(static result => result.Status == DurableTaskStatus.Pending).ShouldBeTrue();

        (await replicaA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskSnapshot interrupted = (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        interrupted.Progress.Receipts.ShouldBeEmpty();
        interrupted.Progress.EffectPending.ShouldBeTrue();

        DurableTaskStreamHead appendedHead = await replicaB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> appendedEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        appendedHead.Version.ShouldBe(baselineHead.Version + 1);
        ProjectSetupUpdated update = DeserializeEvent(appendedEvents[^1]).ShouldBeOfType<ProjectSetupUpdated>();
        update.TaskStepKey.ShouldBe(taskId + "/step/1");
        update.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        update.ActorPrincipalId.ShouldBe(Actor);
        update.ExpectedProjectVersion.ShouldBe(baselineHead.Version);
        authority.CommitChecks.ShouldBe(1);

        // Recover the durable append, but wait for the real supported authorized read to catch up.
        clock.ExpireLease();
        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        ProjectSetupUpdateWorkflow freshB = Workflow(restartedB, authority, clock);
        (ProjectSetupTaskResult laggingTask, ProjectSetupReadOutcome? laggingRead) = await freshB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        laggingTask.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        laggingRead.ShouldBe(ProjectSetupReadOutcome.Stale);
        DurableTaskSnapshot lag = (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        lag.Progress.Receipts.ShouldBe([$"setup-committed:v{appendedHead.Version}"]);
        GetProjectResponse before = (await ReadAsync(restartedB, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baselineHead.Version), taskId, ct)).ShouldNotBeNull();
        before.Snapshot.ProjectVersion.ShouldBe(baselineHead.Version);
        before.Setup!.Goals.ShouldBe(["Prior setup"]);

        // Project exactly the committed stream, then prove a read denier cannot complete the task.
        await ProjectAsync(restartedB, target, appendedEvents, "setup-projection", ct);
        clock.ExpireLease();
        ProjectSetupUpdateWorkflow deniedRead = Workflow(fixture.ReplicaAStore, new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor) { CanRead = false }, clock);
        (ProjectSetupTaskResult deniedTask, ProjectSetupReadOutcome? deniedDisposition) = await deniedRead.RunWorkerWithReadOutcomeAsync(taskId, ct);
        deniedTask.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        deniedDisposition.ShouldBe(ProjectSetupReadOutcome.Denied);
        (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull().Progress.Checkpoint.ShouldBe(1);

        clock.ExpireLease();
        DurableTaskSnapshot? persistedBeforeSuccess = null;
        ProjectSetupUpdateWorkflow freshA = Workflow(fixture.CreateFreshReplicaAStore(), authority, clock, afterReadReceipt: async token =>
        {
            persistedBeforeSuccess = await freshB.ReadTrustedStatusAsync(taskId, token).ConfigureAwait(false);
            throw new IOException("Injected interruption before terminal CAS.");
        });
        (ProjectSetupTaskResult interruptedTask, ProjectSetupReadOutcome? confirmed) = await freshA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        interruptedTask.Status.ShouldBe(DurableTaskStatus.Running);
        confirmed.ShouldBe(ProjectSetupReadOutcome.Confirmed);
        DurableTaskProgress checkpoint = persistedBeforeSuccess.ShouldNotBeNull().Progress;
        checkpoint.Status.ShouldBe(DurableTaskStatus.Running);
        checkpoint.EffectPending.ShouldBeFalse();
        checkpoint.Receipts.ShouldBe([$"setup-committed:v{appendedHead.Version}", $"setup-read-confirmed:v{appendedHead.Version}:f4"]);
        authority.ReadChecks[^1].ShouldBe((new(tenant, Actor, ProjectId, FolderId, baselineHead.Version),
            taskId, taskId + "/step/2", 4L, lag.Task.RequestSha256));

        clock.ExpireLease();
        (ProjectSetupTaskResult completedTask, ProjectSetupReadOutcome? repeatedRead) = await deniedRead.RunWorkerWithReadOutcomeAsync(taskId, ct);
        completedTask.Status.ShouldBe(DurableTaskStatus.Succeeded);
        repeatedRead.ShouldBeNull();
        (await freshA.AdmitAsync(delegated with { CredentialKind = ProjectSetupCredentialKind.Interactive },
            "update-race", Body(baselineHead.Version, equivalents[1]), ct)).TaskId.ShouldBe(taskId);
        ProjectSetupTaskResult changed = await freshA.AdmitAsync(delegated, "update-race", Body(baselineHead.Version, NewSetup("New intent")), ct);
        changed.ShouldBe(new ProjectSetupTaskResult(409, ReasonCode: "idempotency_conflict"));
        (await freshA.AdmitAsync(delegated, "update-race", Body(baselineHead.Version + 1, setup), ct)).ShouldBe(changed);
        (await freshA.AdmitAsync(delegated, "update-race", Body(baselineHead.Version, setup, "different-project"), ct)).ShouldBe(changed);
        (await freshA.AdmitAsync(delegated, "stale-new", Body(baselineHead.Version, setup), ct)).ReasonCode.ShouldBe("stale_project_version");

        DurableTaskStreamHead endHead = await replicaB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> endEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        endHead.Version.ShouldBe(baselineHead.Version + 1);
        endEvents.Count(item => DeserializeEvent(item) is ProjectSetupUpdated { TaskStepKey: not null }).ShouldBe(1);
        authority.CommitChecks.ShouldBe(1);
        authority.NativeChecks.ShouldBeGreaterThanOrEqualTo(2);

        ProjectProjectionEnvelope[] envelopes = endEvents.Select(item => new ProjectProjectionEnvelope(
            tenant, item.SequenceNumber, (IProjectEvent)DeserializeEvent(item))).ToArray();
        ProjectProjectionEnvelope duplicateAtDifferentSequence = envelopes[^1] with { Sequence = endHead.Version + 17 };
        ProjectAuditTimelineItem row = ProjectAuditTimelineProjection.Empty.Apply(envelopes).Apply([duplicateAtDifferentSequence])
            .List(tenant, ProjectId, null).Where(item => item.TaskId == taskId).ShouldHaveSingleItem();
        row.Sequence.ShouldBe(endHead.Version);
        ProjectAuditTimelineProjection.ToSupportedFact(duplicateAtDifferentSequence)!.AuditEventId
            .ShouldBe(ProjectAuditTimelineProjection.ToSupportedFact(envelopes[^1])!.AuditEventId);
        row.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        ProjectAuditFact fact = ProjectAuditTimelineProjection.ToSupportedFact(row).ShouldNotBeNull();
        fact.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        JsonSerializer.Serialize(row).ShouldNotContain("Conduct sprint planning");
        DurableTaskSnapshot durable = (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        durable.Progress.Receipts.ShouldBe([$"setup-committed:v{endHead.Version}", $"setup-read-confirmed:v{endHead.Version}:f4"]);
        JsonSerializer.Serialize(durable).ShouldNotContain("Conduct sprint planning");

        GetProjectResponse ordinary = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baselineHead.Version), taskId, ct)).ShouldNotBeNull();
        ordinary.Snapshot.ProjectVersion.ShouldBe(endHead.Version);
        ordinary.Setup!.Goals.ShouldBe(setup.Goals);
        ordinary.Setup.ReferencePolicy.ShouldBeNull();
        ordinary.SetupMetadata.ShouldBe(MetadataReference);
        (await freshA.PollAsync(delegated, taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
        (await freshB.PollAsync(delegated with { OriginalActorId = "other-actor" }, taskId, ct))
            .ShouldBe(new ProjectSetupTaskResult(404, ReasonCode: "setup_unavailable"));
        (await freshB.PollAsync(delegated with { TenantId = NewTenant() }, taskId, ct))
            .ShouldBe(new ProjectSetupTaskResult(404, ReasonCode: "setup_unavailable"));
        authority.CanManage = false;
        (await freshA.PollAsync(delegated, taskId, ct)).ShouldBe(new ProjectSetupTaskResult(404, ReasonCode: "setup_unavailable"));
        (await freshA.AdmitAsync(delegated, "update-race", Body(baselineHead.Version, setup), ct)).TaskId.ShouldBeNull();
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task RevokedManageAndVersionRaceWriteNoSetupEvents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);

        authority.CanManage = false;
        (await replicaA.AdmitAsync(caller, "read-only", Body(baselineHead.Version, NewSetup("Safe")), ct)).HttpStatusCode.ShouldBe(404);
        authority.CanManage = true;
        string revoked = (await replicaA.AdmitAsync(caller, "revoke", Body(baselineHead.Version, NewSetup("Safe")), ct)).TaskId.ShouldNotBeNull();
        authority.CanManage = false;
        (await replicaB.RunWorkerAsync(revoked, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        (await replicaB.CommitStore.ReadHeadAsync(target, ct)).Version.ShouldBe(baselineHead.Version);
        authority.CanManage = true;

        string stale = (await replicaA.AdmitAsync(caller, "version-race", Body(baselineHead.Version, NewSetup("Safe")), ct)).TaskId.ShouldNotBeNull();
        authority.BeforeCommitDecision = async token =>
        {
            long advancedVersion = await replicaB.CommitStore.AppendNonTaskEventsAsync(
                target,
                baselineHead.Version,
                [ToStepEvent(new ProjectFolderSet(tenant, ProjectId, FolderId, new("Changed folder label"), Actor, "legacy", "legacy", "race", "race", Start), Start)],
                Actor,
                "legacy",
                "race",
                token).ConfigureAwait(false);
            advancedVersion.ShouldBe(baselineHead.Version + 1);
        };
        (await replicaB.RunWorkerAsync(stale, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        IReadOnlyList<DurableTaskStoredEvent> endEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        endEvents.Select(DeserializeEvent).OfType<ProjectSetupUpdated>().ShouldHaveSingleItem().TaskStepKey.ShouldBeNull();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [Trait("Story", "7.2")]
    public async Task SupersededWorkerCannotAppendAfterSecondReplicaRejects(bool suspendAfterOwnerCheck, bool stageBeforePause)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority originalAuthority = new(tenant, ProjectId, FolderId, Actor);
        Story72SetupAuthority revokedAuthority = new(tenant, ProjectId, FolderId, Actor) { CanManage = false };
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        TaskCompletionSource stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task PauseAsync(CancellationToken token)
        {
            stalled.TrySetResult();
            await release.Task.WaitAsync(token).ConfigureAwait(false);
        }

        IReadModelStore replicaAStore = fixture.ReplicaAStore;
        if (suspendAfterOwnerCheck)
        {
            // Pause inside real IReadModelBatchStore.ExecuteAsync AFTER DurableTaskStepCommitStore passed
            // EnsureLeaseUnexpired and captured the admission ETag (and when stageBeforePause is true,
            // after StageAsync installed genuine uncommitted batch envelopes in live Dapr/Redis).
            replicaAStore = new Story72BlockingDaprStore(fixture.ReplicaAStore, beforeBatch: PauseAsync, stageBeforePause: stageBeforePause);
        }
        else
        {
            originalAuthority.BeforeCommitDecision = PauseAsync;
        }

        Story72BlockingDaprStore replicaBStore = new(fixture.ReplicaBStore);
        ProjectSetupUpdateWorkflow replicaA = new(
            replicaAStore,
            StoreName,
            new ProjectSdkAggregate(clock),
            originalAuthority,
            (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)),
            clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(replicaBStore, revokedAuthority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "takeover", Body(baselineHead.Version, NewSetup("Stalled setup")), ct)).TaskId.ShouldNotBeNull();
        Task<ProjectSetupTaskResult> original = replicaA.RunWorkerAsync(task, ct);
        try
        {
            await stalled.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(true);
            clock.ExpireLease();

            (await replicaB.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        }
        finally
        {
            release.TrySetResult();
            _ = await original.ConfigureAwait(true);
        }

        (await original.ConfigureAwait(true)).Status.ShouldBe(DurableTaskStatus.Rejected);
        if (stageBeforePause)
        {
            replicaBStore.RecoveredRetirements.ShouldBeGreaterThanOrEqualTo(1);
        }

        DurableTaskSnapshot final = (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        final.Progress.Receipts.ShouldBeEmpty();
        final.Progress.IrreversibleStep.ShouldBe(1);
        DurableTaskEffectStep step1 = new(final.Task, 1, DurableTaskEffectStep.KeyFor(task, 1), 2);
        (await replicaB.CommitStore.LookupStepAsync(target, step1, baselineHead.Version, ct)).Outcome
            .ShouldBe(DurableTaskEffectLookup.Rejected);
        DurableTaskStreamHead endHead = await replicaB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> endEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        endHead.Version.ShouldBe(baselineHead.Version);
        endEvents.Select(DeserializeEvent).OfType<ProjectSetupUpdated>().ShouldHaveSingleItem()
            .TaskStepKey.ShouldBeNull();
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task RetiredScopeStaysClosedInTheGapBeforeReplacementAcquires()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority originalAuthority = new(tenant, ProjectId, FolderId, Actor);
        Story72SetupAuthority revokedAuthority = new(tenant, ProjectId, FolderId, Actor) { CanManage = false };
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        TaskCompletionSource aAtDispatch = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resumeA = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource bAfterRetirement = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resumeB = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // L1-BH-1 proof against live Dapr/Redis:
        // Worker A pauses inside IReadModelBatchStore.ExecuteAsync AFTER EnsureLeaseUnexpired already passed
        // and the Fence-1 admission ETag was captured. Worker B retires Fence 1's recovery scope and pauses
        // BEFORE TryAcquireAsync advances the task row ETag. Worker A resumes first and MUST NOT enroll or
        // commit while the retired Fence-1 scope stays closed; Worker B then acquires Fence 2 cleanly.
        Story72BlockingDaprStore aStore = new(
            fixture.ReplicaAStore,
            beforeBatch: async token =>
            {
                aAtDispatch.TrySetResult();
                await resumeA.Task.WaitAsync(token).ConfigureAwait(false);
            });
        Story72BlockingDaprStore bStore = new(
            fixture.ReplicaBStore,
            afterRetireBeforeNextRead: async token =>
            {
                bAfterRetirement.TrySetResult();
                await resumeB.Task.WaitAsync(token).ConfigureAwait(false);
            });
        ProjectSetupUpdateWorkflow replicaA = new(
            aStore,
            StoreName,
            new ProjectSdkAggregate(clock),
            originalAuthority,
            (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)),
            clock);
        ProjectSetupUpdateWorkflow replicaB = new(
            bStore,
            StoreName,
            new ProjectSdkAggregate(clock),
            revokedAuthority,
            (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)),
            clock);

        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "retirement-gap", Body(baselineHead.Version, NewSetup("Retirement race")), ct)).TaskId.ShouldNotBeNull();
        Task<ProjectSetupTaskResult> firstWorker = replicaA.RunWorkerAsync(task, ct);
        Task<ProjectSetupTaskResult>? replacement = null;
        try
        {
            await aAtDispatch.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(true);
            clock.ExpireLease();
            replacement = replicaB.RunWorkerAsync(task, ct);
            await bAfterRetirement.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(true);

            resumeA.TrySetResult();
            _ = await firstWorker.ConfigureAwait(true);
            await AssertUnchangedStreamAsync();
        }
        finally
        {
            resumeA.TrySetResult();
            resumeB.TrySetResult();
            _ = await firstWorker.ConfigureAwait(true);
            if (replacement is not null)
            {
                _ = await replacement.ConfigureAwait(true);
            }
        }

        (await replacement!.ConfigureAwait(true)).Status.ShouldBe(DurableTaskStatus.Rejected);
        await AssertUnchangedStreamAsync();

        async Task AssertUnchangedStreamAsync()
        {
            DurableTaskStreamHead persistedHead = await replicaB.CommitStore.ReadHeadAsync(target, ct).ConfigureAwait(false);
            IReadOnlyList<DurableTaskStoredEvent> persistedEvents = await replicaB.CommitStore
                .ReadEventsAsync(target, cancellationToken: ct)
                .ConfigureAwait(false);
            persistedHead.Version.ShouldBe(baselineHead.Version);
            persistedEvents.Select(DeserializeEvent).OfType<ProjectSetupUpdated>()
                .ShouldHaveSingleItem().TaskStepKey.ShouldBeNull();
        }
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task ExpiredLeaseBeforeTakeoverRefusesStepLookupAndCommitWithZeroEvents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        TaskCompletionSource stalledAtSubmit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseStalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Story72BlockingCommitStore blockingStore = new(
            CreateCommitStore(fixture.ReplicaAStore, clock),
            beforeSubmit: async token =>
            {
                stalledAtSubmit.TrySetResult();
                await releaseStalled.Task.WaitAsync(token).ConfigureAwait(false);
            });
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock, commitStore: blockingStore);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);

        string taskId = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "pre-takeover-expiry", Body(baselineHead.Version, NewSetup("Must not commit after expiry")), ct)).TaskId.ShouldNotBeNull();
        Task<ProjectSetupTaskResult> stalledWorker = replicaA.RunWorkerAsync(taskId, ct);
        try
        {
            await stalledAtSubmit.Task.WaitAsync(TimeSpan.FromSeconds(15), ct).ConfigureAwait(true);

            // Expire the lease with NO replacement worker acquiring yet.
            clock.ExpireLease();

            string step1Key = DurableTaskEffectStep.KeyFor(taskId, 1);
            DurableTaskStepBinding expiredBinding = (await replicaB.TrustedTasks.ResolveStepAsync(taskId, step1Key, ct)).ShouldNotBeNull();
            expiredBinding.Fence.ShouldBe(1);
            expiredBinding.LeaseExpiresAt.ShouldNotBeNull();
            expiredBinding.LeaseExpiresAt.Value.ShouldBeLessThanOrEqualTo(clock.GetUtcNow());
            expiredBinding.AcceptsExecution(1, clock.GetUtcNow()).ShouldBeFalse();
            expiredBinding.AcceptsExecution(1).ShouldBeFalse();

            // Release stalled worker to invoke real SubmitStepAsync with NO takeover having happened.
            releaseStalled.TrySetResult();
            _ = await stalledWorker.ConfigureAwait(true);

            // Zero ProjectSetupUpdated event appended and step outcome stays Absent for clean takeover.
            (await replicaB.CommitStore.ReadHeadAsync(target, ct)).Version.ShouldBe(baselineHead.Version);
            (await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct))
                .Select(DeserializeEvent).OfType<ProjectSetupUpdated>().ShouldHaveSingleItem().TaskStepKey.ShouldBeNull();
            DurableTaskEffectStep probeStep = new(expiredBinding.Task, 1, step1Key, 1);
            (await replicaB.CommitStore.LookupStepAsync(target, probeStep, baselineHead.Version, ct)).Outcome
                .ShouldBe(DurableTaskEffectLookup.Absent);
        }
        finally
        {
            releaseStalled.TrySetResult();
            _ = await stalledWorker.ConfigureAwait(true);
        }

        // Now a fresh replacement worker takes over on fence 2, commits once, projects, and succeeds.
        ProjectSetupUpdateWorkflow freshB = Workflow(fixture.CreateFreshReplicaBStore(), authority, clock);
        (await freshB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskStreamHead committedHead = await freshB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await freshB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        committedHead.Version.ShouldBe(baselineHead.Version + 1);
        await ProjectAsync(fixture.ReplicaBStore, target, committedEvents, "post-expiry-takeover", ct);
        clock.ExpireLease();
        (await freshB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task PrivateIntentRemainsConfidentialOnPublicTaskSurfacesAndSurvivesRestartAndTakeover()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor) { CommitUnavailable = true };
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        const string privateGoal = "Confidential quarterly roadmap objective 88421";
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);

        // Over-limit private intent maps to safe 400 without leaking intent text or admitting a task.
        ProjectSetupUpdateWorkflow tightBoundWorkflow = Workflow(fixture.ReplicaAStore, authority, clock, maxPrivateIntentBytes: 32);
        ProjectSetupTaskResult oversized = await tightBoundWorkflow.AdmitAsync(
            caller, "private-intent-oversized", Body(baselineHead.Version, NewSetup(privateGoal)), ct);
        oversized.ShouldBe(new ProjectSetupTaskResult(400, ReasonCode: "invalid_setup"));
        JsonSerializer.Serialize(oversized).ShouldNotContain(privateGoal);
        DurableTaskScope oversizedScope = new(tenant, Actor, ProjectSetupUpdateWorkflow.AdmissionOperation, "private-intent-oversized");
        (await tightBoundWorkflow.TrustedTasks.ResolveWorkerSnapshotByScopeAsync(oversizedScope, ct)).ShouldBeNull();

        ProjectSetupTaskResult admitted = await replicaA.AdmitAsync(
            caller, "private-intent-main", Body(baselineHead.Version, NewSetup(privateGoal)), ct);
        string taskId = admitted.TaskId.ShouldNotBeNull();
        admitted.Status.ShouldBe(DurableTaskStatus.Pending);

        ProjectSetupTaskResult conflict = await replicaA.AdmitAsync(
            caller, "private-intent-main", Body(baselineHead.Version, NewSetup("Different setup goal")), ct);
        conflict.ShouldBe(new ProjectSetupTaskResult(409, ReasonCode: "idempotency_conflict"));

        ProjectSetupTaskResult cancellable = await replicaA.AdmitAsync(
            caller, "private-intent-cancel", Body(baselineHead.Version, NewSetup(privateGoal)), ct);
        string cancelTaskId = cancellable.TaskId.ShouldNotBeNull();

        DurableTaskSnapshot publicStatus = (await replicaA.TrustedTasks.GetStatusAsync(taskId, ct)).ShouldNotBeNull();
        DurableTaskProgress publicProgress = (await replicaA.TrustedTasks.GetProgressAsync(
            publicStatus.Task.Scope, publicStatus.Task.RequestSha256, ct)).ShouldNotBeNull();
        DurableTaskAdmission directConflictAdmission = new(
            fixture.ReplicaAStore,
            StoreName,
            new ProjectSetupAdmissionAuthorizer((_, _, _) => ValueTask.FromResult(true)),
            clock);
        DurableTaskAdmissionResult directConflict = await directConflictAdmission.AdmitAsync(
            publicStatus.Task.Scope, new string('f', 64), cancellationToken: ct);
        directConflict.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Conflict);
        DurableTaskCancellationResult cancelResult = await replicaA.TrustedTasks.CancelAsync(cancelTaskId, ct);
        cancelResult.Outcome.ShouldBe(DurableTaskCancellationOutcome.Cancelled);
        ProjectSetupTaskResult pollResult = await replicaA.PollAsync(caller, taskId, ct);

        // Public status, progress, cancellation, conflict, and poll surfaces MUST omit private Setup text.
        JsonSerializer.Serialize(admitted).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(conflict).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(directConflict).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(publicStatus).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(publicProgress).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(cancelResult).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(pollResult).ShouldNotContain(privateGoal);

        // Leave step 1 pending due to dependency outage so ResolveStepAsync exposes the pending step binding.
        (await replicaA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        // Restart onto a fresh Replica B client and verify trusted worker/step lookups preserve PrivateIntent.
        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        ProjectSetupUpdateWorkflow freshB = Workflow(restartedB, authority, clock);
        DurableTaskWorkerSnapshot workerById = (await freshB.TrustedTasks.ResolveWorkerSnapshotAsync(taskId, ct)).ShouldNotBeNull();
        DurableTaskWorkerSnapshot workerByScope = (await freshB.TrustedTasks.ResolveWorkerSnapshotByScopeAsync(publicStatus.Task.Scope, ct)).ShouldNotBeNull();
        workerByScope.ShouldBe(workerById);
        workerById.PrivateIntent.ShouldNotBeNull().ShouldContain(privateGoal);
        workerById.ToString().ShouldNotContain(privateGoal);

        string step1Key = DurableTaskEffectStep.KeyFor(taskId, 1);
        DurableTaskStepBinding pendingStep = (await freshB.TrustedTasks.ResolveStepAsync(taskId, step1Key, ct)).ShouldNotBeNull();
        pendingStep.PrivateIntent.ShouldBe(workerById.PrivateIntent);
        pendingStep.ToString().ShouldNotContain(privateGoal);

        // Complete via lease takeover on restarted Replica B and verify PrivateIntent survives terminal completion while public reads still omit it.
        clock.ExpireLease();
        authority.CommitUnavailable = false;
        (await freshB.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await freshB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        await ProjectAsync(restartedB, target, committedEvents, "private-intent-confirmed", ct);
        clock.ExpireLease();
        ProjectSetupUpdateWorkflow freshA = Workflow(fixture.CreateFreshReplicaAStore(), authority, clock);
        (await freshA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);

        DurableTaskSnapshot finalPublicStatus = (await freshA.TrustedTasks.GetStatusAsync(taskId, ct)).ShouldNotBeNull();
        DurableTaskProgress finalPublicProgress = (await freshA.TrustedTasks.GetProgressAsync(
            finalPublicStatus.Task.Scope, finalPublicStatus.Task.RequestSha256, ct)).ShouldNotBeNull();
        JsonSerializer.Serialize(finalPublicStatus).ShouldNotContain(privateGoal);
        JsonSerializer.Serialize(finalPublicProgress).ShouldNotContain(privateGoal);

        DurableTaskWorkerSnapshot finalWorkerSnapshot = (await freshA.TrustedTasks.ResolveWorkerSnapshotAsync(taskId, ct)).ShouldNotBeNull();
        finalWorkerSnapshot.Progress.Status.ShouldBe(DurableTaskStatus.Succeeded);
        finalWorkerSnapshot.PrivateIntent.ShouldBe(workerById.PrivateIntent);
        DurableTaskStepBinding committedStep = (await freshA.TrustedTasks.ResolveStepAsync(taskId, step1Key, ct)).ShouldNotBeNull();
        committedStep.PrivateIntent.ShouldBe(workerById.PrivateIntent);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task StepCommitIsBoundedO1WithoutWholeStreamRewritesAndLookupDistinguishesAllFourStates()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        baselineHead.Version.ShouldBe(4);
        baselineEvents.Count.ShouldBe(4);

        // Prove zero legacy story71:streams: keys exist for this Setup tenant.
        (await fixture.ExecRedisCliAsync($"KEYS *story71:streams*{tenant}*", ct)).Trim().ShouldBeEmpty();

        // Snapshot exact ETags and payloads of baseline event keys 1..4 before step 1 commits.
        Dictionary<long, (string ETag, DurableTaskStoredEvent Value)> priorEntries = [];
        for (long sequence = 1; sequence <= baselineHead.Version; sequence++)
        {
            ReadModelEntry<DurableTaskStoredEvent> entry = await fixture.ReplicaBStore
                .GetAsync<DurableTaskStoredEvent>(StoreName, EventKey(target, sequence), ct);
            entry.Value.ShouldNotBeNull();
            entry.ETag.ShouldNotBeNullOrWhiteSpace();
            priorEntries[sequence] = (entry.ETag, entry.Value);
        }

        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);

        // 1. Absent lookup before step 1 runs.
        string commitTaskId = (await replicaA.AdmitAsync(
            caller, "o1-commit", Body(baselineHead.Version, NewSetup("O(1) bounded update")), ct)).TaskId.ShouldNotBeNull();
        DurableTaskSnapshot admittedSnapshot = (await replicaB.ReadTrustedStatusAsync(commitTaskId, ct)).ShouldNotBeNull();
        DurableTaskEffectStep commitStep1 = new(admittedSnapshot.Task, 1, DurableTaskEffectStep.KeyFor(commitTaskId, 1), 1);
        (await replicaB.CommitStore.LookupStepAsync(target, commitStep1, baselineHead.Version, ct)).Outcome
            .ShouldBe(DurableTaskEffectLookup.Absent);

        // 2. Committed lookup after step 1 commits, with prior event keys 1..4 completely untouched (O(1) per-event storage).
        (await replicaA.RunWorkerAsync(commitTaskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskStepCommitResult committedLookup = await replicaB.CommitStore.LookupStepAsync(target, commitStep1, baselineHead.Version, ct);
        committedLookup.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committedLookup.CommittedVersion.ShouldBe(5);
        committedLookup.EventCount.ShouldBe(1);
        committedLookup.Receipt.ShouldBe("setup-committed:v5");

        for (long sequence = 1; sequence <= baselineHead.Version; sequence++)
        {
            ReadModelEntry<DurableTaskStoredEvent> after = await fixture.ReplicaBStore
                .GetAsync<DurableTaskStoredEvent>(StoreName, EventKey(target, sequence), ct);
            after.ETag.ShouldBe(priorEntries[sequence].ETag);
            DurableTaskStoredEvent persisted = after.Value.ShouldNotBeNull();
            persisted.Payload.ShouldBe(priorEntries[sequence].Value.Payload);
            (persisted with { Payload = priorEntries[sequence].Value.Payload }).ShouldBe(priorEntries[sequence].Value);
        }

        DurableTaskStoredEvent event5 = (await replicaB.CommitStore.ReadEventAsync(target, 5, ct)).ShouldNotBeNull();
        event5.SequenceNumber.ShouldBe(5);
        event5.TaskId.ShouldBe(commitTaskId);
        event5.StepKey.ShouldBe(commitStep1.Key);
        (await fixture.ExecRedisCliAsync($"KEYS *story71:streams*{tenant}*", ct)).Trim().ShouldBeEmpty();

        // 3. Unresolved lookup: (a) binding mismatch on committed outcome, and (b) partial event slot without step outcome.
        (await replicaB.CommitStore.LookupStepAsync(target, commitStep1, baselineHead.Version + 1, ct)).Outcome
            .ShouldBe(DurableTaskEffectLookup.Unresolved);

        string partialTaskId = (await replicaA.AdmitAsync(
            caller, "o1-partial-unresolved", Body(5, NewSetup("Partial step probe")), ct)).TaskId.ShouldNotBeNull();
        DurableTaskSnapshot partialSnapshot = (await replicaB.ReadTrustedStatusAsync(partialTaskId, ct)).ShouldNotBeNull();
        string partialStepKey = DurableTaskEffectStep.KeyFor(partialTaskId, 1);
        DurableTaskEffectStep partialStep = new(partialSnapshot.Task, 1, partialStepKey, 1);
        DurableTaskStoredEvent orphanEvent = new(
            tenant,
            ProjectSdkAggregate.DomainName,
            ProjectId,
            6,
            99,
            typeof(ProjectSetupUpdated).FullName!,
            ReadModelBackedEventStore.SerializeEvent(new ProjectSetupUpdated(
                tenant, ProjectId, NewSetup("Partial step probe"), Actor, partialTaskId, partialTaskId, partialStepKey,
                "sha256:" + partialSnapshot.Task.RequestSha256, Start)
            {
                TaskStepKey = partialStepKey,
                ExpectedProjectVersion = 5,
                CredentialKind = ProjectSetupCredentialKind.Interactive,
            }),
            Start,
            Actor,
            partialTaskId,
            partialStepKey,
            partialSnapshot.Task.RequestSha256);
        (await fixture.ReplicaAStore.TrySaveAsync(StoreName, EventKey(target, 6), orphanEvent, string.Empty, ct)).ShouldBeTrue();
        DurableTaskStepCommitResult partialLookup = await replicaB.CommitStore.LookupStepAsync(target, partialStep, 5, ct);
        partialLookup.Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);
        partialLookup.FailureReason.ShouldBe("partial_step_event_without_outcome");

        // 4. Rejected lookup: authority revoked before commit records authoritative Rejected outcome with zero appended event.
        string rejectedTaskId = (await replicaA.AdmitAsync(
            caller, "o1-rejected", Body(5, NewSetup("Will be rejected before commit")), ct)).TaskId.ShouldNotBeNull();
        DurableTaskSnapshot rejectedSnapshot = (await replicaB.ReadTrustedStatusAsync(rejectedTaskId, ct)).ShouldNotBeNull();
        authority.CanManage = false;
        (await replicaB.RunWorkerAsync(rejectedTaskId, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        DurableTaskEffectStep rejectedStep = new(rejectedSnapshot.Task, 1, DurableTaskEffectStep.KeyFor(rejectedTaskId, 1), 1);
        DurableTaskStepCommitResult rejectedLookup = await replicaB.CommitStore.LookupStepAsync(target, rejectedStep, 5, ct);
        rejectedLookup.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        (await replicaB.CommitStore.ReadHeadAsync(target, ct)).Version.ShouldBe(5);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task UnavailableOwnerLeavesNoEventAndRetryCanSucceed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor) { CommitUnavailable = true };
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "owner-unavailable", Body(baselineHead.Version, NewSetup("Retry after owner outage")), ct)).TaskId.ShouldNotBeNull();

        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts.ShouldBeEmpty();
        (await replicaB.CommitStore.ReadHeadAsync(target, ct)).Version.ShouldBe(baselineHead.Version);
        authority.CommitUnavailable = false;
        clock.ExpireLease();
        (await replicaB.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskStreamHead committedHead = await replicaB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        committedHead.Version.ShouldBe(baselineHead.Version + 1);
        await ProjectAsync(fixture.ReplicaBStore, target, committedEvents, "owner-restored", ct);
        clock.ExpireLease();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
        (await replicaA.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committedHead.Version}", $"setup-read-confirmed:v{committedHead.Version}:f3"]);
        authority.CommitChecks.ShouldBe(2);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task ConversationMembershipIsCheckedAtFinalAdmissionAndAgainBeforeCommit()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        byte[] body = Body(baselineHead.Version, NewSetup("Native scope") with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.Conversation, "native-conversation", ProjectSetupReferenceDisposition.Required),
                new(ProjectContextSourceKind.Conversation, "second-native-conversation", ProjectSetupReferenceDisposition.Required),
            ],
        });

        authority.NativeOverride = count => count > 3 ? ActorAuthorityStatus.Denied : ActorAuthorityStatus.Allowed;
        (await replicaA.AdmitAsync(caller, "stale-native", body, ct)).ShouldBe(new ProjectSetupTaskResult(400, ReasonCode: "invalid_setup"));
        authority.NativeChecks.ShouldBe(4);

        authority.NativeOverride = null;
        string task = (await replicaA.AdmitAsync(caller, "commit-native", body, ct)).TaskId.ShouldNotBeNull();
        int checkedBeforeCommit = authority.NativeChecks;
        checkedBeforeCommit.ShouldBeGreaterThanOrEqualTo(8);
        authority.ConversationIsMember = false;
        (await replicaB.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        authority.NativeChecks.ShouldBe(checkedBeforeCommit + 1);
        (await replicaA.CommitStore.ReadHeadAsync(target, ct)).Version.ShouldBe(baselineHead.Version);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task ExactProjectionVersionWithWrongSetupValuesCannotConfirm()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetup setup = NewSetup("Expected goal") with { UserInstructions = ["Expected instructions"] };
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "wrong-values", Body(baselineHead.Version, setup), ct)).TaskId.ShouldNotBeNull();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        DurableTaskStreamHead committedHead = await replicaB.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        DurableTaskStoredEvent last = committedEvents[^1];
        ProjectSetupUpdated update = DeserializeEvent(last).ShouldBeOfType<ProjectSetupUpdated>();
        ProjectSetupUpdated wrong = update with { Setup = setup with { UserInstructions = ["Wrong projected instructions"] } };
        DurableTaskStoredEvent[] tamperedEvents =
        [
            .. committedEvents.Take(committedEvents.Count - 1),
            last with { Payload = ReadModelBackedEventStore.SerializeEvent(wrong) },
        ];
        await ProjectAsync(fixture.ReplicaBStore, target, tamperedEvents, "exact-wrong-projection", ct);

        GetProjectResponse visible = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baselineHead.Version), task, ct)).ShouldNotBeNull();
        visible.Snapshot.ProjectVersion.ShouldBe(committedHead.Version);
        visible.Setup!.Goals.ShouldBe(setup.Goals);
        visible.Setup.UserInstructions.ShouldBe(["Wrong projected instructions"]);
        clock.ExpireLease();
        (ProjectSetupTaskResult result, ProjectSetupReadOutcome? readOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.SetupMismatch);
        (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committedHead.Version}"]);
    }

    [Theory]
    [InlineData("metadata")]
    [InlineData("policy")]
    [InlineData("tenant")]
    [InlineData("project")]
    [InlineData("folder")]
    [Trait("Story", "7.2")]
    public async Task ExactVersionWithMismatchedProjectionDoesNotWriteAReadReceipt(string mismatch)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        ProjectSetupUpdateWorkflow worker = Workflow(fixture.ReplicaAStore, authority, clock);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetup setup = NewSetup("Expected Setup") with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "native-file", ProjectSetupReferenceDisposition.Exclude)],
        };
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "mismatch", Body(baselineHead.Version, setup), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        DaprReadModelStore store = fixture.CreateFreshReplicaBStore();
        ProjectSetupUpdateWorkflow replacement = Workflow(store, authority, clock);
        DurableTaskStreamHead committedHead = await replacement.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replacement.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        await ProjectAsync(store, target, committedEvents, "mismatched-read", ct);
        string key = ProjectReadModelKeys.Detail(tenant, ProjectId);
        ReadModelEntry<ProjectReadModel> entry = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, key, ct);
        ProjectReadModel model = entry.Value.ShouldNotBeNull();
        ProjectDetailItem detail = model.Detail.ShouldNotBeNull();
        model = model with
        {
            Detail = mismatch switch
            {
                "metadata" => detail with { SetupMetadata = null },
                "policy" => detail with { Setup = setup with { ReferencePolicy = null } },
                "tenant" => detail with { TenantId = NewTenant() },
                "project" => detail with { ProjectId = "different-project" },
                "folder" => detail with { ProjectFolder = detail.ProjectFolder.ShouldNotBeNull() with { FolderId = "different-folder" } },
                _ => throw new ArgumentOutOfRangeException(nameof(mismatch)),
            },
        };
        (await store.TrySaveAsync(ProjectReadModelKeys.StoreName, key, model, entry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();
        clock.ExpireLease();

        (ProjectSetupTaskResult result, ProjectSetupReadOutcome? readOutcome) = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(mismatch switch
        {
            "metadata" => ProjectSetupReadOutcome.MetadataMismatch,
            "policy" => ProjectSetupReadOutcome.ReferencePolicyMismatch,
            _ => ProjectSetupReadOutcome.WrongScope,
        });
        (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committedHead.Version}"]);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task UnfencedPersistedReadReceiptCannotAuthorizeTerminalSuccess()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        ProjectSetupUpdateWorkflow worker = Workflow(fixture.ReplicaAStore, authority, clock,
            afterReadReceipt: _ => Task.FromException(new IOException("Interrupted before terminal CAS.")));
        DaprReadModelStore store = fixture.CreateFreshReplicaBStore();
        ProjectSetupUpdateWorkflow replacement = Workflow(store, authority, clock);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(store, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "old-receipt", Body(baselineHead.Version, NewSetup("Expected Setup")), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskStreamHead committedHead = await replacement.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replacement.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        await ProjectAsync(store, target, committedEvents, "receipt-format", ct);

        clock.ExpireLease();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Running);
        DurableTaskSnapshot checkpoint = (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        checkpoint.Progress.Checkpoint.ShouldBe(2);

        string key = AdmissionKey(checkpoint.Task.Scope);
        ReadModelEntry<JsonObject> entry = await store.GetAsync<JsonObject>(StoreName, key, ct);
        JsonObject row = entry.Value.ShouldNotBeNull();
        row["execution"]!["progress"]!["receipts"]![1] = $"setup-read-confirmed:v{committedHead.Version}";
        (await store.TrySaveAsync(StoreName, key, row, entry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();

        clock.ExpireLease();
        (ProjectSetupTaskResult result, ProjectSetupReadOutcome? readOutcome) = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.WrongScope);
        result.Status.ShouldBe(DurableTaskStatus.Failed);
        (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Status.ShouldBe(DurableTaskStatus.Failed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Story", "7.2")]
    public async Task ReadReturningAfterLeaseTakeoverCannotWriteTheReceipt(bool suspendAtReceiptCas)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority originalAuthority = new(tenant, ProjectId, FolderId, Actor);
        Story72SetupAuthority replacementAuthority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        ProjectSetupUpdateWorkflow worker = Workflow(fixture.ReplicaAStore, originalAuthority, clock);
        ProjectSetupUpdateWorkflow replacement = Workflow(fixture.CreateFreshReplicaBStore(), replacementAuthority, clock);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "read-takeover", Body(baselineHead.Version, NewSetup("Fenced completion")), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        DurableTaskStreamHead committedHead = await replacement.CommitStore.ReadHeadAsync(target, ct);
        IReadOnlyList<DurableTaskStoredEvent> committedEvents = await replacement.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        await ProjectAsync(fixture.ReplicaBStore, target, committedEvents, "fenced-read", ct);

        TaskCompletionSource suspended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task PauseAsync(CancellationToken token)
        {
            suspended.TrySetResult();
            await release.Task.WaitAsync(token).ConfigureAwait(false);
        }

        if (suspendAtReceiptCas)
        {
            worker = Workflow(new Story72BlockingReadReceiptStore(fixture.ReplicaAStore, PauseAsync), originalAuthority, clock);
        }
        else
        {
            originalAuthority.BeforeReadDecision = PauseAsync;
        }

        clock.ExpireLease();
        Task<(ProjectSetupTaskResult Result, ProjectSetupReadOutcome? ReadOutcome)> oldRead = worker.RunWorkerWithReadOutcomeAsync(task, ct);
        try
        {
            await suspended.Task.WaitAsync(TimeSpan.FromSeconds(15), ct);
            (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Checkpoint.ShouldBe(1);
            clock.ExpireLease();
            (ProjectSetupTaskResult winnerResult, ProjectSetupReadOutcome? winnerOutcome) = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
            winnerResult.Status.ShouldBe(DurableTaskStatus.Succeeded);
            winnerOutcome.ShouldBe(ProjectSetupReadOutcome.Confirmed);
        }
        finally
        {
            release.TrySetResult();
            // Always join the stalled replica before the test releases its store fixture.
            _ = await oldRead.ConfigureAwait(true);
        }

        (await oldRead.ConfigureAwait(true)).ReadOutcome.ShouldBe(
            suspendAtReceiptCas ? ProjectSetupReadOutcome.Confirmed : ProjectSetupReadOutcome.WrongScope);
        (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committedHead.Version}", $"setup-read-confirmed:v{committedHead.Version}:f3"]);
    }

    [Theory]
    [InlineData("actor")]
    [InlineData("task")]
    [InlineData("step")]
    [InlineData("fence")]
    [InlineData("digest")]
    [InlineData("version")]
    [InlineData("setup")]
    [InlineData("metadata-digest")]
    [InlineData("unverified-proof")]
    [Trait("Story", "7.2")]
    public async Task ChangedAttemptBindingIsRefusedBeforeConsultingTheOwner(string change)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        ProjectSetupUpdateWorkflow worker = Workflow(fixture.ReplicaAStore, authority, clock, transformRead: request => change switch
        {
            "actor" => request with { Scope = request.Scope with { OriginalActorId = "other-actor" } },
            "task" => request with { Scope = request.Scope with { TaskId = "other-task", StepKey = "other-task/step/2" } },
            "step" => request with { Scope = request.Scope with { StepKey = request.Scope.TaskId + "/step/1" } },
            "fence" => request with { Scope = request.Scope with { Fence = request.Scope.Fence + 1 } },
            "digest" => request with { Scope = request.Scope with { RequestSha256 = new('0', 64) } },
            "version" => request with { Scope = request.Scope with { ExpectedProjectVersion = request.Scope.ExpectedProjectVersion + 1 } },
            "setup" => request with { Setup = NewSetup("Different request") },
            "metadata-digest" => request with { MetadataReferenceSha256 = ProjectSetupReadRequest.HashMetadataReference(null) },
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        }, skipReadAuthority: change == "unverified-proof");
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "scope", Body(baselineHead.Version, NewSetup("Expected request")), ct)).TaskId.ShouldNotBeNull();

        (ProjectSetupTaskResult result, ProjectSetupReadOutcome? readOutcome) = await worker.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.WrongScope);
        authority.ReadChecks.ShouldBeEmpty();
        (await worker.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Checkpoint.ShouldBe(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Story", "7.2")]
    public async Task CorruptStoredLocationOrTaskVersionCannotBeFoldedForSetup(bool locationMismatch)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, IReadOnlyList<DurableTaskStoredEvent> baselineEvents) =
            await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        if (locationMismatch)
        {
            string headKey = HeadKey(target);
            ReadModelEntry<JsonObject> headEntry = await fixture.ReplicaAStore.GetAsync<JsonObject>(StoreName, headKey, ct);
            JsonObject headRow = headEntry.Value.ShouldNotBeNull();
            headRow["aggregateId"] = "wrong-location";
            (await fixture.ReplicaAStore.TrySaveAsync(StoreName, headKey, headRow, headEntry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();
        }
        else
        {
            DurableTaskStoredEvent last = baselineEvents[^1];
            ProjectSetupUpdated historical = DeserializeEvent(last).ShouldBeOfType<ProjectSetupUpdated>();
            ProjectSetupUpdated wrong = historical with
            {
                TaskStepKey = historical.TaskId + "/step/1",
                IdempotencyKey = historical.TaskId + "/step/1",
                ExpectedProjectVersion = baselineHead.Version,
                IdempotencyFingerprint = "sha256:" + new string('a', 64),
                CredentialKind = ProjectSetupCredentialKind.Interactive,
            };
            string eventKey = EventKey(target, baselineHead.Version);
            ReadModelEntry<DurableTaskStoredEvent> eventEntry = await fixture.ReplicaAStore.GetAsync<DurableTaskStoredEvent>(StoreName, eventKey, ct);
            DurableTaskStoredEvent corruptEvent = eventEntry.Value.ShouldNotBeNull() with
            {
                Payload = ReadModelBackedEventStore.SerializeEvent(wrong),
            };
            (await fixture.ReplicaAStore.TrySaveAsync(StoreName, eventKey, corruptEvent, eventEntry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();
        }

        ProjectSetupUpdateWorkflow workflow = Workflow(fixture.ReplicaBStore, authority, clock);
        (await workflow.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "corrupt", Body(baselineHead.Version, NewSetup("Read only genuine event stream")), ct))
            .ShouldBe(new(503, ReasonCode: "dependency_unavailable"));
        authority.AdmissionChecks.ShouldBe(0);
        ReadModelEntry<JsonObject> persistedHead = await fixture.ReplicaBStore.GetAsync<JsonObject>(StoreName, HeadKey(target), ct);
        persistedHead.Value.ShouldNotBeNull()["version"]!.GetValue<long>().ShouldBe(baselineHead.Version);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task LaterProjectionWithEqualSetupCannotConfirmTheCommittedVersion()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "later", Body(baselineHead.Version, NewSetup("Same at the later version")), ct)).TaskId.ShouldNotBeNull();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        long advancedVersion = await replicaB.CommitStore.AppendNonTaskEventsAsync(
            target,
            baselineHead.Version + 1,
            [ToStepEvent(new ProjectFolderSet(tenant, ProjectId, FolderId, new("Later folder observation"), Actor, "legacy", "legacy", "later", "later", Start), Start)],
            Actor,
            "legacy",
            "later",
            ct);
        advancedVersion.ShouldBe(baselineHead.Version + 2);
        IReadOnlyList<DurableTaskStoredEvent> advancedEvents = await replicaB.CommitStore.ReadEventsAsync(target, cancellationToken: ct);
        await ProjectAsync(fixture.ReplicaBStore, target, advancedEvents, "later-version", ct);
        GetProjectResponse read = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baselineHead.Version), task, ct)).ShouldNotBeNull();
        read.Setup!.Goals.ShouldBe(["Same at the later version"]);
        read.Snapshot.ProjectVersion.ShouldBe(baselineHead.Version + 2);

        clock.ExpireLease();
        (ProjectSetupTaskResult result, ProjectSetupReadOutcome? readOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.LaterVersion);
        DurableTaskSnapshot snapshot = (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        snapshot.Progress.Receipts.ShouldHaveSingleItem();
        DeserializeEvent(advancedEvents[^2]).ShouldBeOfType<ProjectSetupUpdated>()
            .CredentialKind.ShouldBe(ProjectSetupCredentialKind.Interactive);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task AdmissionFailsClosedForUnscopedDelegationForeignTenantAndUnsafeOrUnknownInput()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        DurableTaskAggregateTarget target = TargetFor(tenant);
        (DurableTaskStreamHead baselineHead, _) = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor) { CanDelegate = false, ConversationIsMember = false };
        ProjectSetupUpdateWorkflow workflow = Workflow(fixture.ReplicaAStore, authority, clock);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        byte[] valid = Body(baselineHead.Version, NewSetup("Safe fields"));
        (await workflow.AdmitAsync(caller with { TenantId = NewTenant() }, "cross", valid, ct)).TaskId.ShouldBeNull();
        (await workflow.AdmitAsync(caller with { CredentialKind = ProjectSetupCredentialKind.Delegated }, "unscoped", valid, ct))
            .HttpStatusCode.ShouldBe(404);

        string json = Encoding.UTF8.GetString(valid);
        string[] invalid =
        [
            json.Replace("\"setup\":", "\"foreignPayload\":{},\"setup\":", StringComparison.Ordinal),
            json.Replace("\"goals\":", "\"goals\":[],\"goals\":", StringComparison.Ordinal),
            json.Replace("\"setup\":", "\"metadataClassification\":\"invalid\",\"setup\":", StringComparison.Ordinal),
            json.Replace("\"setup\":", "\"metadataClassification\":null,\"setup\":", StringComparison.Ordinal),
            json.Replace("\"setup\":", "\"metadataClassification\":\"secret\",\"setup\":", StringComparison.Ordinal),
            json.Replace("\"setup\":", "\"metadataClassification\":\"credential_sensitive\",\"setup\":", StringComparison.Ordinal),
            json.Replace("Safe fields", "secret token", StringComparison.Ordinal),
            json.Replace("Safe fields", "/etc/private", StringComparison.Ordinal),
            json.Replace("\"goals\":", "\"referencePolicy\":[{\"referenceId\":\"native-conversation\",\"disposition\":\"include\"}],\"goals\":", StringComparison.Ordinal),
            json.Replace("\"goals\":", "\"referencePolicy\":[{\"kind\":\"conversation\",\"referenceId\":\"native-conversation\",\"disposition\":1}],\"goals\":", StringComparison.Ordinal),
            Encoding.UTF8.GetString(Body(baselineHead.Version, ProjectSetup.Empty with
            { ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "foreign-file", ProjectSetupReferenceDisposition.Required)] })),
            Encoding.UTF8.GetString(Body(baselineHead.Version, ProjectSetup.Empty with
            { ReferencePolicy = [new(ProjectContextSourceKind.Conversation, "native-conversation", ProjectSetupReferenceDisposition.Include)] })),
        ];
        foreach (string input in invalid)
        {
            (await workflow.AdmitAsync(caller, "invalid", Encoding.UTF8.GetBytes(input), ct))
                .ShouldBe(new ProjectSetupTaskResult(400, ReasonCode: "invalid_setup"));
        }

        authority.NativeChecks.ShouldBe(1);
        (await CreateCommitStore(fixture.ReplicaBStore, clock).ReadHeadAsync(target, ct)).Version.ShouldBe(baselineHead.Version);
        int previouslyChecked = authority.AdmissionChecks;
        authority.AdmissionOverride = calls => calls == previouslyChecked + 1
            ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied;
        ProjectSetupTaskResult revokedBeforeAdmission = await workflow.AdmitAsync(caller, "in-flight-admission", valid, ct);
        revokedBeforeAdmission.HttpStatusCode.ShouldBe(404);
        revokedBeforeAdmission.TaskId.ShouldBeNull();
        string scopeHash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new[] { tenant, Actor, ProjectSetupUpdateWorkflow.AdmissionOperation, "in-flight-admission" })));
        (await fixture.ReplicaBStore.GetAsync<JsonObject>(StoreName, "durable-task-admission-v1-" + scopeHash, ct)).Value.ShouldBeNull();
        (await fixture.ExecRedisCliAsync($"KEYS *{scopeHash}*", ct)).Trim().ShouldBeEmpty();
        authority.AdmissionOverride = null;
        // A subsequent different intent on this scope can be admitted, because the refused call
        // never wrote either a task or the initial descriptive intent.
        ProjectSetupTaskResult fresh = await workflow.AdmitAsync(caller, "in-flight-admission",
            Body(baselineHead.Version, NewSetup("Replacement goal")), ct);
        fresh.Status.ShouldBe(DurableTaskStatus.Pending);
        (await workflow.AdmitAsync(caller, "invalid", valid, ct)).Status.ShouldBe(DurableTaskStatus.Pending);

        byte[] classified = Encoding.UTF8.GetBytes(json.Replace("\"setup\":",
            "\"metadataClassification\":\"tenant_sensitive\",\"setup\":", StringComparison.Ordinal));
        ProjectSetupTaskResult acceptedClassification = await workflow.AdmitAsync(caller, "classified", classified, ct);
        acceptedClassification.Status.ShouldBe(DurableTaskStatus.Pending);
        (await workflow.AdmitAsync(caller, "classified", classified, ct)).TaskId.ShouldBe(acceptedClassification.TaskId);
        (await workflow.AdmitAsync(caller, "classified", valid, ct)).ShouldBe(new(409, ReasonCode: "idempotency_conflict"));
    }

    private static string NewTenant() => "setup-" + Guid.NewGuid().ToString("N")[..16];

    private static DurableTaskAggregateTarget TargetFor(string tenant, string projectId = ProjectId)
        => ProjectSetupUpdateWorkflow.TargetFor(tenant, projectId);

    private static ProjectSetup NewSetup(string goal) => ProjectSetup.Empty with { Goals = [goal] };

    private static byte[] Body(long version, ProjectSetup setup, string projectId = ProjectId)
        => JsonSerializer.SerializeToUtf8Bytes(new { projectId, expectedProjectVersion = version, setup }, JsonSerializerOptions.Web);

    private static DurableTaskStepEvent ToStepEvent(IEventPayload payload, DateTimeOffset occurredAt)
        => new(payload.GetType().FullName!, ReadModelBackedEventStore.SerializeEvent(payload), occurredAt);

    private static IEventPayload DeserializeEvent(DurableTaskStoredEvent stored)
        => ReadModelBackedEventStore.DeserializeEvent(stored.EventTypeName, stored.Payload);

    private static DurableTaskStepCommitStore CreateCommitStore(IReadModelStore store, TimeProvider clock)
    {
        DurableTaskAdmission admission = new(
            store,
            StoreName,
            new ProjectSetupAdmissionAuthorizer((_, _, _) => ValueTask.FromResult(false)),
            clock);
        return new DurableTaskStepCommitStore(store, StoreName, admission, clock);
    }

    private static string AdmissionKey(DurableTaskScope scope)
        => "durable-task-admission-v1-" + Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new[] { scope.TenantId, scope.ActorId, scope.Operation, scope.IdempotencyKey })));

    private static string TargetHash(DurableTaskAggregateTarget target)
        => Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new[] { target.TenantId, target.Domain, target.AggregateId })));

    private static string HeadKey(DurableTaskAggregateTarget target)
        => "durable-task-stream-head-v1-" + TargetHash(target);

    private static string EventKey(DurableTaskAggregateTarget target, long sequence)
        => string.Create(CultureInfo.InvariantCulture, $"durable-task-stream-event-v1-{TargetHash(target)}-{sequence}");

    private static ProjectSetupUpdateWorkflow Workflow(
        IReadModelStore store,
        IProjectSetupAuthority authority,
        TimeProvider clock,
        Func<CancellationToken, Task>? afterAppend = null,
        Func<CancellationToken, Task>? afterReadReceipt = null,
        Func<ProjectSetupReadRequest, ProjectSetupReadRequest>? transformRead = null,
        bool skipReadAuthority = false,
        IDurableTaskStepCommitStore? commitStore = null,
        int maxPrivateIntentBytes = ProjectSetupUpdateWorkflow.MaxPrivateIntentBytes)
    {
        IHostEnvironment environment = WebApplication.CreateSlimBuilder().Environment;
        HttpContextAccessor accessor = new();
        ProjectQueryEnvelopePrincipalBinding binding = new(accessor, new HttpContextProjectTenantContextAccessor(accessor),
            new ConfigurationBuilder().Build(), environment);
        ProjectReadQueryExecutor executor = new(store, TestGate(new(), clock), binding,
            new Story72ReadFolderDirectory(ProjectId, FolderId, allowsRead: false),
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "story72"), new ProjectReadAudit(store, clock), clock);
        return new(store, StoreName, new ProjectSdkAggregate(clock), authority,
            (request, authorize, ct) =>
            {
                accessor.HttpContext.ShouldBeNull();
                return skipReadAuthority
                    ? Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Confirmed, request.Scope))
                    : executor.GetSetupConfirmationAsync(transformRead?.Invoke(request) ?? request, authorize, ct);
            }, clock, afterAppend, afterReadReceipt, commitStore, maxPrivateIntentBytes);
    }

    private static ProjectAuthorizationGate TestGate(InMemoryProjectTenantAccessProjectionStore tenants, TimeProvider clock)
        => new(new TenantAccessAuthorizer(tenants, new FixedUtcClock(clock.GetUtcNow()), new TenantAccessOptions()),
            new AllowingProjectEventStoreAuthorizationValidator(), new AllowingProjectDaprPolicyEvidenceProvider(), new InMemoryProjectDetailReadModel());

    private static async Task<(DurableTaskStreamHead Head, IReadOnlyList<DurableTaskStoredEvent> Events)> SeedAsync(
        DaprReadModelStore store, string tenant, TimeProvider clock, CancellationToken ct)
    {
        DurableTaskAggregateTarget target = TargetFor(tenant);
        DurableTaskStepEvent[] events =
        [
            ToStepEvent(new ProjectCreated(tenant, ProjectId, "Project for setup", null, MetadataReference, ProjectLifecycle.Active,
                Actor, "legacy", "legacy", "legacy-create", "legacy-create", Start), Start),
            ToStepEvent(new ProjectFolderSet(tenant, ProjectId, FolderId, new("Setup Folder"), Actor, "legacy", "legacy", "legacy-folder", "legacy-folder", Start), Start),
            ToStepEvent(new FileReferenceLinked(tenant, ProjectId, "native-file", FolderId, new("A brief"), Actor,
                "legacy", "legacy", "legacy-file", "legacy-file", Start), Start),
            ToStepEvent(new ProjectSetupUpdated(tenant, ProjectId, NewSetup("Prior setup"), Actor, "legacy", "legacy", "legacy-setup", "legacy-setup", Start), Start),
        ];
        DurableTaskStepCommitStore commitStore = CreateCommitStore(store, clock);
        long version = await commitStore.AppendNonTaskEventsAsync(
            target, 0, events, Actor, "legacy", "legacy", ct).ConfigureAwait(false);
        version.ShouldBe(4);
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(target, ct).ConfigureAwait(false);
        IReadOnlyList<DurableTaskStoredEvent> persisted = await commitStore.ReadEventsAsync(target, cancellationToken: ct).ConfigureAwait(false);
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

    private static async Task<GetProjectResponse?> ReadAsync(
        DaprReadModelStore store, TimeProvider clock, bool allowRead, ProjectSetupTaskTarget target, string task, CancellationToken ct)
    {
        const string audience = "configured-read-audience";
        const string workload = "chatbot";
        ClaimsIdentity claims = new(
        [
            new("sub", target.OriginalActorId), new("tenantId", target.TenantId), new("azp", workload),
            new("client_id", "issuing-client"), new("act", "{\"sub\":\"delegation\"}"),
            new("scope", "projects.read"), new("aud", audience), new("projects:role", "ProjectUser"),
            new("eventstore:permission", ProjectAuthorizationGate.ReadProjectAction),
        ], "authenticated-setup-fixture");
        DefaultHttpContext http = new() { User = new(claims) };
        HttpContextAccessor accessor = new() { HttpContext = http };
        try
        {
            IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Audience"] = audience,
            }).Build();
            IHostEnvironment environment = WebApplication.CreateSlimBuilder(new WebApplicationOptions
            {
                EnvironmentName = Environments.Production,
            }).Environment;
            ProjectQueryEnvelopePrincipalBinding binding = new(accessor, new HttpContextProjectTenantContextAccessor(accessor), config, environment);
            InMemoryProjectTenantAccessProjectionStore tenants = new();
            ProjectTenantAccessProjection tenant = new()
            {
                TenantId = target.TenantId, Enabled = true, Watermark = 1,
                ProjectionWatermark = target.TenantId + ":1", LastEventTimestamp = clock.GetUtcNow(),
            };
            tenant.Principals[target.OriginalActorId] = new(target.OriginalActorId, "TenantOwner");
            await tenants.SaveAsync(tenant, ct).ConfigureAwait(false);
            ProjectAuthorizationGate gate = TestGate(tenants, clock);
            ProjectReadQueryExecutor executor = new(store, gate, binding, new Story72ReadFolderDirectory(target.ProjectId, target.FolderId, allowRead),
                new QueryCursorCodec(new EphemeralDataProtectionProvider(), "story72"), new ProjectReadAudit(store, clock), clock);
            QueryEnvelope query = new(target.TenantId, "projects", target.ProjectId, GetProjectQuery.QueryType,
                JsonSerializer.SerializeToUtf8Bytes(new GetProjectQuery(), JsonSerializerOptions.Web), task, target.OriginalActorId)
            {
                OriginalActorId = target.OriginalActorId, AuthenticatedWorkloadId = workload, IsDelegated = true, DelegationId = "delegation",
                Scopes = ["projects.read"], Audience = [audience],
            };
            QueryResult result = await executor.GetAsync(query, ct).ConfigureAwait(false);
            return result.Success ? JsonSerializer.Deserialize<GetProjectResponse>(result.PayloadBytes!, JsonSerializerOptions.Web) : null;
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }
}
#endif
