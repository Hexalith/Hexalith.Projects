#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story72;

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
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        await ProjectAsync(fixture.ReplicaAStore, baseline, "baseline", ct);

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
            replicaA.AdmitAsync(delegated, "update-race", Body(baseline.Version, equivalents[0]), ct),
            replicaB.AdmitAsync(delegated, "update-race", Body(baseline.Version, equivalents[1]), ct));
        string taskId = outcomes[0].TaskId.ShouldNotBeNull();
        outcomes.Select(static result => result.TaskId).ShouldBe([taskId, taskId]);
        outcomes.All(static result => result.Status == DurableTaskStatus.Pending).ShouldBeTrue();

        (await replicaA.RunWorkerAsync(taskId, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        DurableTaskSnapshot interrupted = (await replicaB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        interrupted.Progress.Receipts.ShouldBeEmpty();
        interrupted.Progress.EffectPending.ShouldBeTrue();

        ReadModelBackedEventStore streams = Streams(fixture.ReplicaBStore, clock);
        StoredEventStream appended = await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        appended.Version.ShouldBe(baseline.Version + 1);
        ProjectSetupUpdated update = ReadModelBackedEventStore.DeserializeEvent(appended.Events[^1]).ShouldBeOfType<ProjectSetupUpdated>();
        update.TaskStepKey.ShouldBe(taskId + "/step/1");
        update.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        update.ActorPrincipalId.ShouldBe(Actor);
        update.ExpectedProjectVersion.ShouldBe(baseline.Version);
        authority.CommitChecks.ShouldBe(1);

        // Recover the durable append, but wait for the real supported authorized read to catch up.
        clock.ExpireLease();
        DaprReadModelStore restartedB = fixture.CreateFreshReplicaBStore();
        ProjectSetupUpdateWorkflow freshB = Workflow(restartedB, authority, clock);
        (var laggingTask, var laggingRead) = await freshB.RunWorkerWithReadOutcomeAsync(taskId, ct);
        laggingTask.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        laggingRead.ShouldBe(ProjectSetupReadOutcome.Stale);
        DurableTaskSnapshot lag = (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        lag.Progress.Receipts.ShouldBe([$"setup-committed:v{appended.Version}"]);
        GetProjectResponse before = (await ReadAsync(restartedB, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baseline.Version), taskId, ct)).ShouldNotBeNull();
        before.Snapshot.ProjectVersion.ShouldBe(baseline.Version);
        before.Setup!.Goals.ShouldBe(["Prior setup"]);

        // Project exactly the committed stream, then prove a read denier cannot complete the task.
        await ProjectAsync(restartedB, appended, "setup-projection", ct);
        clock.ExpireLease();
        ProjectSetupUpdateWorkflow deniedRead = Workflow(fixture.ReplicaAStore, new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor) { CanRead = false }, clock);
        (var deniedTask, var deniedDisposition) = await deniedRead.RunWorkerWithReadOutcomeAsync(taskId, ct);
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
        (var interruptedTask, var confirmed) = await freshA.RunWorkerWithReadOutcomeAsync(taskId, ct);
        interruptedTask.Status.ShouldBe(DurableTaskStatus.Running);
        confirmed.ShouldBe(ProjectSetupReadOutcome.Confirmed);
        DurableTaskProgress checkpoint = persistedBeforeSuccess.ShouldNotBeNull().Progress;
        checkpoint.Status.ShouldBe(DurableTaskStatus.Running);
        checkpoint.EffectPending.ShouldBeFalse();
        checkpoint.Receipts.ShouldBe([$"setup-committed:v{appended.Version}", $"setup-read-confirmed:v{appended.Version}:f4"]);
        authority.ReadChecks[^1].ShouldBe((new(tenant, Actor, ProjectId, FolderId, baseline.Version),
            taskId, taskId + "/step/2", 4L, lag.Task.RequestSha256));

        clock.ExpireLease();
        (var completedTask, var repeatedRead) = await deniedRead.RunWorkerWithReadOutcomeAsync(taskId, ct);
        completedTask.Status.ShouldBe(DurableTaskStatus.Succeeded);
        repeatedRead.ShouldBeNull();
        (await freshA.AdmitAsync(delegated with { CredentialKind = ProjectSetupCredentialKind.Interactive },
            "update-race", Body(baseline.Version, equivalents[1]), ct)).TaskId.ShouldBe(taskId);
        ProjectSetupTaskResult changed = await freshA.AdmitAsync(delegated, "update-race", Body(baseline.Version, NewSetup("New intent")), ct);
        changed.ShouldBe(new ProjectSetupTaskResult(409, ReasonCode: "idempotency_conflict"));
        (await freshA.AdmitAsync(delegated, "update-race", Body(baseline.Version + 1, setup), ct)).ShouldBe(changed);
        (await freshA.AdmitAsync(delegated, "update-race", Body(baseline.Version, setup, "different-project"), ct)).ShouldBe(changed);
        (await freshA.AdmitAsync(delegated, "stale-new", Body(baseline.Version, setup), ct)).ReasonCode.ShouldBe("stale_project_version");

        StoredEventStream end = await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        end.Version.ShouldBe(baseline.Version + 1);
        end.Events.Count(item => ReadModelBackedEventStore.DeserializeEvent(item) is ProjectSetupUpdated { TaskStepKey: not null }).ShouldBe(1);
        authority.CommitChecks.ShouldBe(1);
        authority.NativeChecks.ShouldBeGreaterThanOrEqualTo(2);

        ProjectProjectionEnvelope[] envelopes = end.Events.Select(item => new ProjectProjectionEnvelope(
            tenant, item.SequenceNumber, (IProjectEvent)ReadModelBackedEventStore.DeserializeEvent(item))).ToArray();
        ProjectProjectionEnvelope duplicateAtDifferentSequence = envelopes[^1] with { Sequence = end.Version + 17 };
        ProjectAuditTimelineItem row = ProjectAuditTimelineProjection.Empty.Apply(envelopes).Apply([duplicateAtDifferentSequence])
            .List(tenant, ProjectId, null).Where(item => item.TaskId == taskId).ShouldHaveSingleItem();
        row.Sequence.ShouldBe(end.Version);
        ProjectAuditTimelineProjection.ToSupportedFact(duplicateAtDifferentSequence)!.AuditEventId
            .ShouldBe(ProjectAuditTimelineProjection.ToSupportedFact(envelopes[^1])!.AuditEventId);
        row.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        ProjectAuditFact fact = ProjectAuditTimelineProjection.ToSupportedFact(row).ShouldNotBeNull();
        fact.CredentialKind.ShouldBe(ProjectSetupCredentialKind.Delegated);
        JsonSerializer.Serialize(row).ShouldNotContain("Conduct sprint planning");
        DurableTaskSnapshot durable = (await freshB.ReadTrustedStatusAsync(taskId, ct)).ShouldNotBeNull();
        durable.Progress.Receipts.ShouldBe([$"setup-committed:v{end.Version}", $"setup-read-confirmed:v{end.Version}:f4"]);
        JsonSerializer.Serialize(durable).ShouldNotContain("Conduct sprint planning");

        GetProjectResponse ordinary = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baseline.Version), taskId, ct)).ShouldNotBeNull();
        ordinary.Snapshot.ProjectVersion.ShouldBe(end.Version);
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
        (await freshA.AdmitAsync(delegated, "update-race", Body(baseline.Version, setup), ct)).TaskId.ShouldBeNull();
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task RevokedManageAndVersionRaceWriteNoSetupEvents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);

        authority.CanManage = false;
        (await replicaA.AdmitAsync(caller, "read-only", Body(baseline.Version, NewSetup("Safe")), ct)).HttpStatusCode.ShouldBe(404);
        authority.CanManage = true;
        string revoked = (await replicaA.AdmitAsync(caller, "revoke", Body(baseline.Version, NewSetup("Safe")), ct)).TaskId.ShouldNotBeNull();
        authority.CanManage = false;
        (await replicaB.RunWorkerAsync(revoked, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        ReadModelBackedEventStore streams = Streams(fixture.ReplicaBStore, clock);
        (await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct)).Version.ShouldBe(baseline.Version);
        authority.CanManage = true;

        string stale = (await replicaA.AdmitAsync(caller, "version-race", Body(baseline.Version, NewSetup("Safe")), ct)).TaskId.ShouldNotBeNull();
        authority.BeforeCommitDecision = async token =>
        {
            StoredEventStreamAppendResult otherWrite = await streams.TryAppendAsync(
                tenant, ProjectSdkAggregate.DomainName, ProjectId, baseline.Version,
                [new ProjectFolderSet(tenant, ProjectId, FolderId, new("Changed folder label"), Actor, "legacy", "legacy", "race", "race", Start)],
                Actor, "legacy", "race", token).ConfigureAwait(false);
            otherWrite.Succeeded.ShouldBeTrue();
        };
        (await replicaB.RunWorkerAsync(stale, ct)).Status.ShouldBe(DurableTaskStatus.Rejected);
        StoredEventStream end = await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        end.Events.Select(ReadModelBackedEventStore.DeserializeEvent).OfType<ProjectSetupUpdated>().ShouldHaveSingleItem().TaskStepKey.ShouldBeNull();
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
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        TaskCompletionSource stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task PauseAsync(CancellationToken token)
        {
            stalled.TrySetResult();
            await release.Task.WaitAsync(token).ConfigureAwait(false);
        }

        IReadModelStore store = fixture.ReplicaAStore;
        if (suspendAfterOwnerCheck)
        {
            // The first worker already observed the old task ETag. Competing terminal progress
            // must still win when the actual batch tries to claim that row.
            store = new Story72BlockingBatchStore(fixture.ReplicaAStore, PauseAsync, stageBeforePause);
        }
        else
        {
            originalAuthority.BeforeCommitDecision = PauseAsync;
        }

        ProjectSetupUpdateWorkflow replicaA = new(store, StoreName, new ReadModelBackedEventStore(store, StoreName, clock),
            new ProjectSdkAggregate(clock), originalAuthority, (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)), clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, revokedAuthority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "takeover", Body(baseline.Version, NewSetup("Stalled setup")), ct)).TaskId.ShouldNotBeNull();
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
        DurableTaskSnapshot final = (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        final.Progress.Receipts.ShouldBeEmpty();
        final.Progress.IrreversibleStep.ShouldBe(1);
        StoredEventStream end = await Streams(fixture.ReplicaBStore, clock)
            .ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        end.Version.ShouldBe(baseline.Version);
        end.Events.Select(ReadModelBackedEventStore.DeserializeEvent).OfType<ProjectSetupUpdated>().ShouldHaveSingleItem()
            .TaskStepKey.ShouldBeNull();
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task RetiredScopeStaysClosedInTheGapBeforeReplacementAcquires()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        var originalAuthority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var revokedAuthority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor) { CanManage = false };
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);

        TaskCompletionSource aAtDispatch = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resumeA = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource bAfterRetirement = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource resumeB = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var aStore = new Story72BlockingBatchStore(fixture.ReplicaAStore, async token =>
        {
            aAtDispatch.TrySetResult();
            await resumeA.Task.WaitAsync(token).ConfigureAwait(false);
        }, stageBeforePause: false);
        var bStore = new Story72BlockingBatchStore(fixture.ReplicaBStore, _ => Task.CompletedTask, stageBeforePause: false,
            beforeFirstReadAfterRetire: async token =>
            {
                bAfterRetirement.TrySetResult();
                await resumeB.Task.WaitAsync(token).ConfigureAwait(false);
            });
        ProjectSetupUpdateWorkflow replicaA = new(aStore, StoreName, new ReadModelBackedEventStore(aStore, StoreName, clock),
            new ProjectSdkAggregate(clock), originalAuthority, (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)), clock);
        ProjectSetupUpdateWorkflow replicaB = new(bStore, StoreName, new ReadModelBackedEventStore(bStore, StoreName, clock),
            new ProjectSdkAggregate(clock), revokedAuthority, (_, _, _) => Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Unavailable)), clock);

        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "retirement-gap", Body(baseline.Version, NewSetup("Retirement race")), ct)).TaskId.ShouldNotBeNull();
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
            StoredEventStream persisted = await Streams(fixture.ReplicaBStore, clock)
                .ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct).ConfigureAwait(false);
            persisted.Version.ShouldBe(baseline.Version);
            persisted.Events.Select(ReadModelBackedEventStore.DeserializeEvent).OfType<ProjectSetupUpdated>()
                .ShouldHaveSingleItem().TaskStepKey.ShouldBeNull();
        }
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task UnavailableOwnerLeavesNoEventAndRetryCanSucceed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor) { CommitUnavailable = true };
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        var replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        var replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "owner-unavailable", Body(baseline.Version, NewSetup("Retry after owner outage")), ct)).TaskId.ShouldNotBeNull();

        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts.ShouldBeEmpty();
        var streams = Streams(fixture.ReplicaBStore, clock);
        (await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct)).Version.ShouldBe(baseline.Version);
        authority.CommitUnavailable = false;
        clock.ExpireLease();
        (await replicaB.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        var committed = await streams.ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        committed.Version.ShouldBe(baseline.Version + 1);
        await ProjectAsync(fixture.ReplicaBStore, committed, "owner-restored", ct);
        clock.ExpireLease();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Succeeded);
        (await replicaA.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committed.Version}", $"setup-read-confirmed:v{committed.Version}:f3"]);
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
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        byte[] body = Body(baseline.Version, NewSetup("Native scope") with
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
        StoredEventStream persisted = await Streams(fixture.ReplicaAStore, clock)
            .ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        persisted.Version.ShouldBe(baseline.Version);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task ExactProjectionVersionWithWrongSetupValuesCannotConfirm()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetup setup = NewSetup("Expected goal") with { UserInstructions = ["Expected instructions"] };
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "wrong-values", Body(baseline.Version, setup), ct)).TaskId.ShouldNotBeNull();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        StoredEventStream committed = await Streams(fixture.ReplicaBStore, clock)
            .ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        StoredStreamEvent last = committed.Events[^1];
        ProjectSetupUpdated update = ReadModelBackedEventStore.DeserializeEvent(last).ShouldBeOfType<ProjectSetupUpdated>();
        ProjectSetupUpdated wrong = update with { Setup = setup with { UserInstructions = ["Wrong projected instructions"] } };
        await ProjectAsync(fixture.ReplicaBStore, committed with
        {
            Events = [.. committed.Events.Take(committed.Events.Count - 1), last with
            { Payload = JsonSerializer.SerializeToUtf8Bytes(wrong, JsonSerializerOptions.Web) }],
        }, "exact-wrong-projection", ct);

        GetProjectResponse visible = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baseline.Version), task, ct)).ShouldNotBeNull();
        visible.Snapshot.ProjectVersion.ShouldBe(committed.Version);
        visible.Setup!.Goals.ShouldBe(setup.Goals);
        visible.Setup.UserInstructions.ShouldBe(["Wrong projected instructions"]);
        clock.ExpireLease();
        (var result, var readOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.SetupMismatch);
        (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committed.Version}"]);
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
        var authority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var worker = Workflow(fixture.ReplicaAStore, authority, clock);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetup setup = NewSetup("Expected Setup") with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "native-file", ProjectSetupReferenceDisposition.Exclude)],
        };
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "mismatch", Body(baseline.Version, setup), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        var store = fixture.CreateFreshReplicaBStore();
        StoredEventStream committed = await Streams(store, clock).ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        await ProjectAsync(store, committed, "mismatched-read", ct);
        string key = ProjectReadModelKeys.Detail(tenant, ProjectId);
        ReadModelEntry<ProjectReadModel> entry = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, key, ct);
        ProjectReadModel model = entry.Value.ShouldNotBeNull();
        var detail = model.Detail.ShouldNotBeNull();
        model = model with { Detail = mismatch switch
        {
            "metadata" => detail with { SetupMetadata = null },
            "policy" => detail with { Setup = setup with { ReferencePolicy = null } },
            "tenant" => detail with { TenantId = NewTenant() },
            "project" => detail with { ProjectId = "different-project" },
            "folder" => detail with { ProjectFolder = detail.ProjectFolder.ShouldNotBeNull() with { FolderId = "different-folder" } },
            _ => throw new ArgumentOutOfRangeException(nameof(mismatch)),
        } };
        (await store.TrySaveAsync(ProjectReadModelKeys.StoreName, key, model, entry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();
        clock.ExpireLease();

        var replacement = Workflow(store, authority, clock);
        (var result, var readOutcome) = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(mismatch switch
        {
            "metadata" => ProjectSetupReadOutcome.MetadataMismatch,
            "policy" => ProjectSetupReadOutcome.ReferencePolicyMismatch,
            _ => ProjectSetupReadOutcome.WrongScope,
        });
        (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committed.Version}"]);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task UnfencedPersistedReadReceiptCannotAuthorizeTerminalSuccess()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        var clock = new Story72Clock(Start);
        var authority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var worker = Workflow(fixture.ReplicaAStore, authority, clock,
            afterReadReceipt: _ => Task.FromException(new IOException("Interrupted before terminal CAS.")));
        var store = fixture.CreateFreshReplicaBStore();
        var replacement = Workflow(store, authority, clock);
        StoredEventStream baseline = await SeedAsync(store, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "old-receipt", Body(baseline.Version, NewSetup("Expected Setup")), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        StoredEventStream committed = await Streams(store, clock).ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        await ProjectAsync(store, committed, "receipt-format", ct);

        clock.ExpireLease();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.Running);
        DurableTaskSnapshot checkpoint = (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        checkpoint.Progress.Checkpoint.ShouldBe(2);

        string key = ProjectSetupUpdateWorkflow.AdmissionKey(checkpoint.Task.Scope);
        ReadModelEntry<JsonObject> entry = await store.GetAsync<JsonObject>(StoreName, key, ct);
        JsonObject row = entry.Value.ShouldNotBeNull();
        row["execution"]!["progress"]!["receipts"]![1] = $"setup-read-confirmed:v{committed.Version}";
        (await store.TrySaveAsync(StoreName, key, row, entry.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();

        clock.ExpireLease();
        var invalid = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
        invalid.ReadOutcome.ShouldBe(ProjectSetupReadOutcome.WrongScope);
        invalid.Result.Status.ShouldBe(DurableTaskStatus.Failed);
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
        var clock = new Story72Clock(Start);
        var originalAuthority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var replacementAuthority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var worker = Workflow(fixture.ReplicaAStore, originalAuthority, clock);
        var replacement = Workflow(fixture.CreateFreshReplicaBStore(), replacementAuthority, clock);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "read-takeover", Body(baseline.Version, NewSetup("Fenced completion")), ct)).TaskId.ShouldNotBeNull();
        (await worker.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        StoredEventStream committed = await Streams(fixture.ReplicaBStore, clock)
            .ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        await ProjectAsync(fixture.ReplicaBStore, committed, "fenced-read", ct);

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
            var winner = await replacement.RunWorkerWithReadOutcomeAsync(task, ct);
            winner.Result.Status.ShouldBe(DurableTaskStatus.Succeeded);
            winner.ReadOutcome.ShouldBe(ProjectSetupReadOutcome.Confirmed);
        }
        finally
        {
            release.TrySetResult();
            // Always join the stalled replica before the test releases its store fixture.
            await oldRead.ConfigureAwait(true);
        }

        (await oldRead.ConfigureAwait(true)).ReadOutcome.ShouldBe(
            suspendAtReceiptCas ? ProjectSetupReadOutcome.Confirmed : ProjectSetupReadOutcome.WrongScope);
        (await replacement.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull().Progress.Receipts
            .ShouldBe([$"setup-committed:v{committed.Version}", $"setup-read-confirmed:v{committed.Version}:f3"]);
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
        var authority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        var worker = Workflow(fixture.ReplicaAStore, authority, clock, transformRead: request => change switch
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
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        string task = (await worker.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "scope", Body(baseline.Version, NewSetup("Expected request")), ct)).TaskId.ShouldNotBeNull();

        (var result, var readOutcome) = await worker.RunWorkerWithReadOutcomeAsync(task, ct);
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
        var clock = new Story72Clock(Start);
        var authority = new Story72SetupAuthority(tenant, ProjectId, FolderId, Actor);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        StoredEventStream corrupt;
        if (locationMismatch)
        {
            corrupt = baseline with { AggregateId = "wrong-location" };
        }
        else
        {
            StoredStreamEvent last = baseline.Events[^1];
            ProjectSetupUpdated historical = ReadModelBackedEventStore.DeserializeEvent(last).ShouldBeOfType<ProjectSetupUpdated>();
            ProjectSetupUpdated wrong = historical with
            {
                TaskStepKey = historical.TaskId + "/step/1",
                IdempotencyKey = historical.TaskId + "/step/1",
                ExpectedProjectVersion = baseline.Version,
                IdempotencyFingerprint = "sha256:" + new string('a', 64),
                CredentialKind = ProjectSetupCredentialKind.Interactive,
            };
            corrupt = baseline with
            {
                Events = [.. baseline.Events.Take(baseline.Events.Count - 1), last with
                { Payload = JsonSerializer.SerializeToUtf8Bytes(wrong, JsonSerializerOptions.Web) }],
            };
        }

        string key = ReadModelBackedEventStore.StreamKey(tenant, ProjectSdkAggregate.DomainName, ProjectId);
        ReadModelEntry<StoredEventStream> stored = await fixture.ReplicaAStore.GetAsync<StoredEventStream>(StoreName, key, ct);
        (await fixture.ReplicaAStore.TrySaveAsync(StoreName, key, corrupt, stored.ETag.ShouldNotBeNull(), ct)).ShouldBeTrue();
        var workflow = Workflow(fixture.ReplicaBStore, authority, clock);
        (await workflow.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "corrupt", Body(baseline.Version, NewSetup("Read only genuine event stream")), ct))
            .ShouldBe(new(503, ReasonCode: "dependency_unavailable"));
        authority.AdmissionChecks.ShouldBe(0);
        (await fixture.ReplicaBStore.GetAsync<StoredEventStream>(StoreName, key, ct)).Value.ShouldNotBeNull().Version
            .ShouldBe(baseline.Version);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task LaterProjectionWithEqualSetupCannotConfirmTheCommittedVersion()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        ProjectSetupUpdateWorkflow replicaA = Workflow(fixture.ReplicaAStore, authority, clock);
        ProjectSetupUpdateWorkflow replicaB = Workflow(fixture.ReplicaBStore, authority, clock);
        string task = (await replicaA.AdmitAsync(new(tenant, Actor, ProjectSetupCredentialKind.Interactive),
            "later", Body(baseline.Version, NewSetup("Same at the later version")), ct)).TaskId.ShouldNotBeNull();
        (await replicaA.RunWorkerAsync(task, ct)).Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        ReadModelBackedEventStore streams = Streams(fixture.ReplicaBStore, clock);
        StoredEventStreamAppendResult advanced = await streams.TryAppendAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, baseline.Version + 1,
            [new ProjectFolderSet(tenant, ProjectId, FolderId, new("Later folder observation"), Actor, "legacy", "legacy", "later", "later", Start)],
            Actor, "legacy", "later", ct);
        advanced.Succeeded.ShouldBeTrue();
        await ProjectAsync(fixture.ReplicaBStore, advanced.Stream, "later-version", ct);
        GetProjectResponse read = (await ReadAsync(fixture.ReplicaBStore, clock, true,
            new(tenant, Actor, ProjectId, FolderId, baseline.Version), task, ct)).ShouldNotBeNull();
        read.Setup!.Goals.ShouldBe(["Same at the later version"]);
        read.Snapshot.ProjectVersion.ShouldBe(baseline.Version + 2);

        clock.ExpireLease();
        (var result, var readOutcome) = await replicaB.RunWorkerWithReadOutcomeAsync(task, ct);
        result.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        readOutcome.ShouldBe(ProjectSetupReadOutcome.LaterVersion);
        DurableTaskSnapshot snapshot = (await replicaB.ReadTrustedStatusAsync(task, ct)).ShouldNotBeNull();
        snapshot.Progress.Receipts.ShouldHaveSingleItem();
        ReadModelBackedEventStore.DeserializeEvent(advanced.Stream.Events[^2]).ShouldBeOfType<ProjectSetupUpdated>()
            .CredentialKind.ShouldBe(ProjectSetupCredentialKind.Interactive);
    }

    [Fact]
    [Trait("Story", "7.2")]
    public async Task AdmissionFailsClosedForUnscopedDelegationForeignTenantAndUnsafeOrUnknownInput()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = NewTenant();
        Story72Clock clock = new(Start);
        StoredEventStream baseline = await SeedAsync(fixture.ReplicaAStore, tenant, clock, ct);
        Story72SetupAuthority authority = new(tenant, ProjectId, FolderId, Actor) { CanDelegate = false, ConversationIsMember = false };
        ProjectSetupUpdateWorkflow workflow = Workflow(fixture.ReplicaAStore, authority, clock);
        VerifiedProjectSetupCaller caller = new(tenant, Actor, ProjectSetupCredentialKind.Interactive);
        byte[] valid = Body(baseline.Version, NewSetup("Safe fields"));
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
            Encoding.UTF8.GetString(Body(baseline.Version, ProjectSetup.Empty with
            { ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "foreign-file", ProjectSetupReferenceDisposition.Required)] })),
            Encoding.UTF8.GetString(Body(baseline.Version, ProjectSetup.Empty with
            { ReferencePolicy = [new(ProjectContextSourceKind.Conversation, "native-conversation", ProjectSetupReferenceDisposition.Include)] })),
        ];
        foreach (string input in invalid)
        {
            (await workflow.AdmitAsync(caller, "invalid", Encoding.UTF8.GetBytes(input), ct))
                .ShouldBe(new ProjectSetupTaskResult(400, ReasonCode: "invalid_setup"));
        }

        authority.NativeChecks.ShouldBe(1);
        StoredEventStream end = await Streams(fixture.ReplicaBStore, clock).ReadStreamAsync(tenant, ProjectSdkAggregate.DomainName, ProjectId, ct);
        end.Version.ShouldBe(baseline.Version);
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
            Body(baseline.Version, NewSetup("Replacement goal")), ct);
        fresh.Status.ShouldBe(DurableTaskStatus.Pending);
        (await workflow.AdmitAsync(caller, "invalid", valid, ct)).Status.ShouldBe(DurableTaskStatus.Pending);

        byte[] classified = Encoding.UTF8.GetBytes(json.Replace("\"setup\":",
            "\"metadataClassification\":\"tenant_sensitive\",\"setup\":", StringComparison.Ordinal));
        var acceptedClassification = await workflow.AdmitAsync(caller, "classified", classified, ct);
        acceptedClassification.Status.ShouldBe(DurableTaskStatus.Pending);
        (await workflow.AdmitAsync(caller, "classified", classified, ct)).TaskId.ShouldBe(acceptedClassification.TaskId);
        (await workflow.AdmitAsync(caller, "classified", valid, ct)).ShouldBe(new(409, ReasonCode: "idempotency_conflict"));
    }

    private static string NewTenant() => "setup-" + Guid.NewGuid().ToString("N")[..16];

    private static ProjectSetup NewSetup(string goal) => ProjectSetup.Empty with { Goals = [goal] };

    private static byte[] Body(long version, ProjectSetup setup, string projectId = ProjectId)
        => JsonSerializer.SerializeToUtf8Bytes(new { projectId, expectedProjectVersion = version, setup }, JsonSerializerOptions.Web);

    private static ReadModelBackedEventStore Streams(IReadModelStore store, TimeProvider clock) => new(store, StoreName, clock);

    private static ProjectSetupUpdateWorkflow Workflow(IReadModelStore store, IProjectSetupAuthority authority,
        TimeProvider clock, Func<CancellationToken, Task>? afterAppend = null,
        Func<CancellationToken, Task>? afterReadReceipt = null,
        Func<ProjectSetupReadRequest, ProjectSetupReadRequest>? transformRead = null, bool skipReadAuthority = false)
    {
        IHostEnvironment environment = WebApplication.CreateSlimBuilder().Environment;
        HttpContextAccessor accessor = new();
        ProjectQueryEnvelopePrincipalBinding binding = new(accessor, new HttpContextProjectTenantContextAccessor(accessor),
            new ConfigurationBuilder().Build(), environment);
        ProjectReadQueryExecutor executor = new(store, TestGate(new(), clock), binding,
            new Story72ReadFolderDirectory(ProjectId, FolderId, allowsRead: false),
            new QueryCursorCodec(new EphemeralDataProtectionProvider(), "story72"), new ProjectReadAudit(store, clock), clock);
        return new(store, StoreName, Streams(store, clock), new ProjectSdkAggregate(clock), authority,
            (request, authorize, ct) =>
            {
                accessor.HttpContext.ShouldBeNull();
                return skipReadAuthority
                    ? Task.FromResult(new ProjectSetupReadResult(ProjectSetupReadOutcome.Confirmed, request.Scope))
                    : executor.GetSetupConfirmationAsync(transformRead?.Invoke(request) ?? request, authorize, ct);
            }, clock, afterAppend, afterReadReceipt);
    }

    private static ProjectAuthorizationGate TestGate(InMemoryProjectTenantAccessProjectionStore tenants, TimeProvider clock)
        => new(new TenantAccessAuthorizer(tenants, new FixedUtcClock(clock.GetUtcNow()), new TenantAccessOptions()),
            new AllowingProjectEventStoreAuthorizationValidator(), new AllowingProjectDaprPolicyEvidenceProvider(), new InMemoryProjectDetailReadModel());

    private static async Task<StoredEventStream> SeedAsync(DaprReadModelStore store, string tenant, TimeProvider clock, CancellationToken ct)
    {
        IEventPayload[] events =
        [
            new ProjectCreated(tenant, ProjectId, "Project for setup", null, MetadataReference, ProjectLifecycle.Active,
                Actor, "legacy", "legacy", "legacy-create", "legacy-create", Start),
            new ProjectFolderSet(tenant, ProjectId, FolderId, new("Setup Folder"), Actor, "legacy", "legacy", "legacy-folder", "legacy-folder", Start),
            new FileReferenceLinked(tenant, ProjectId, "native-file", FolderId, new("A brief"), Actor,
                "legacy", "legacy", "legacy-file", "legacy-file", Start),
            new ProjectSetupUpdated(tenant, ProjectId, NewSetup("Prior setup"), Actor, "legacy", "legacy", "legacy-setup", "legacy-setup", Start),
        ];
        StoredEventStreamAppendResult result = await Streams(store, clock).TryAppendAsync(
            tenant, ProjectSdkAggregate.DomainName, ProjectId, 0, events, Actor, "legacy", "legacy", ct).ConfigureAwait(false);
        result.Succeeded.ShouldBeTrue();
        return result.Stream;
    }

    private static async Task ProjectAsync(DaprReadModelStore store, StoredEventStream stream, string dispatch, CancellationToken ct)
    {
        ProjectionEventDto[] events = stream.Events.Select(item => new ProjectionEventDto(
            item.EventTypeName, item.Payload, "json", item.SequenceNumber, item.Timestamp, "projects",
            item.CorrelationId, item.ActorId, item.GlobalPosition)).ToArray();
        await new ProjectReadProjectionHandler(store, store).ProjectAsync(
            new ProjectionRequest(stream.TenantId, ProjectSdkAggregate.DomainName, stream.AggregateId, events), dispatch, ct).ConfigureAwait(false);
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
