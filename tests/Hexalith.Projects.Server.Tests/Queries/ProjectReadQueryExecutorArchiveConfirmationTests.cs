// <copyright file="ProjectReadQueryExecutorArchiveConfirmationTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Queries;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.ArchiveCompletion;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Queries;

using Shouldly;

using Xunit;

namespace Hexalith.Projects.Server.Tests.Queries;

/// <summary>
/// Unit tests for <see cref="ProjectReadQueryExecutor.GetArchiveConfirmationAsync"/> covering every
/// <see cref="ProjectArchiveReadOutcome"/> branch, dual before/after authorization, ETag stability,
/// exact version matching, and Descriptive-Metadata-free reference hashing.
/// </summary>
public sealed class ProjectReadQueryExecutorArchiveConfirmationTests
{
    private const string Tenant = "tenant-a";
    private const string Actor = "actor-1";
    private const string ProjectId = "01KAAZ831ABCDEFABCDEFAB713";
    private const string FolderId = "folder-713";
    private const string FileId = "file-713";
    private const string MemoryId = "01HZMEMORY0000000000000713";
    private const string TaskId = "task-archive-713";
    private const string Step3Key = TaskId + "/step/3";
    private static readonly string RequestHash = new('a', 64);
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Confirmed_WhenExactArchivedVersionFreshStableReferencesMatchAndAuthorizedTwice()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem detail = ArchivedDetail(sequence: 5);
        await SaveModelAsync(fixture.Store, CurrentModel(detail), ct);

        int authCalls = 0;
        ProjectArchiveReadRequest request = ValidRequest(detail, expectedVersion: 4);
        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            request,
            _ =>
            {
                authCalls++;
                return ValueTask.FromResult<ProjectArchiveReadOutcome?>(null);
            },
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);
        result.ObservedVersion.ShouldBe(5);
        result.ConfirmedScope.ShouldBe(request.Scope);
        authCalls.ShouldBe(2);
    }

    [Theory]
    [InlineData(1, nameof(ProjectArchiveReadOutcome.Denied))]
    [InlineData(2, nameof(ProjectArchiveReadOutcome.Denied))]
    [InlineData(1, nameof(ProjectArchiveReadOutcome.Unavailable))]
    [InlineData(2, nameof(ProjectArchiveReadOutcome.Unavailable))]
    public async Task AuthorizationFailure_BeforeOrAfterRead_FailsClosed(int failOnCall, string refusalName)
    {
        ProjectArchiveReadOutcome refusal = Enum.Parse<ProjectArchiveReadOutcome>(refusalName);
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem detail = ArchivedDetail(sequence: 5);
        await SaveModelAsync(fixture.Store, CurrentModel(detail), ct);

        int authCalls = 0;
        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            ValidRequest(detail, expectedVersion: 4),
            _ =>
            {
                authCalls++;
                return ValueTask.FromResult<ProjectArchiveReadOutcome?>(
                    authCalls == failOnCall ? refusal : ProjectArchiveReadOutcome.Confirmed);
            },
            ct);

        result.Outcome.ShouldBe(refusal);
        authCalls.ShouldBe(failOnCall);
    }

    [Fact]
    public async Task Unavailable_WhenStateStoreThrows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectArchiveThrowingReadModelStore throwingStore = new();
        ProjectReadQueryExecutor executor = new(
            throwingStore,
            fixture.Gate,
            fixture.Binding,
            fixture.Folders,
            new QueryCursorCodec(fixture.DataProtection, "archive-tests"),
            new ProjectReadAudit(fixture.AuditStore, fixture.Clock),
            fixture.Clock);

        ProjectArchiveReadResult result = await executor.GetArchiveConfirmationAsync(
            ValidRequest(ArchivedDetail(sequence: 5), expectedVersion: 4),
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.Unavailable);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("stale-freshness")]
    [InlineData("lagging-model-sequence")]
    [InlineData("lagging-detail-sequence")]
    [InlineData("abandoned")]
    [InlineData("etag-changed")]
    public async Task Stale_WhenProjectionMissingLaggingDegradedOrUnstable(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem detail = ArchivedDetail(sequence: 5);

        switch (scenario)
        {
            case "missing":
                break;
            case "stale-freshness":
                await SaveModelAsync(fixture.Store, CurrentModel(detail) with { Freshness = EvidenceFreshnessState.Stale }, ct);
                break;
            case "lagging-model-sequence":
                await SaveModelAsync(fixture.Store, CurrentModel(ArchivedDetail(sequence: 4)), ct);
                break;
            case "lagging-detail-sequence":
                await SaveModelAsync(fixture.Store, CurrentModel(detail) with { Detail = detail with { Sequence = 4 } }, ct);
                break;
            case "abandoned":
                await SaveModelAsync(fixture.Store, CurrentModel(detail) with { IsCreationAbandoned = true }, ct);
                break;
            case "etag-changed":
                await SaveModelAsync(fixture.Store, CurrentModel(detail), ct);
                break;
        }

        int authCalls = 0;
        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            ValidRequest(detail, expectedVersion: 4),
            async token =>
            {
                authCalls++;
                if (scenario == "etag-changed" && authCalls == 2)
                {
                    await SaveModelAsync(
                        fixture.Store,
                        CurrentModel(detail with { UpdatedAt = BaseTime.AddMinutes(9) }),
                        token).ConfigureAwait(false);
                }

                return null;
            },
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.Stale);
    }

    [Theory]
    [InlineData("bad-step-key")]
    [InlineData("zero-fence")]
    [InlineData("bad-version")]
    [InlineData("bad-request-hash")]
    [InlineData("bad-ref-hash")]
    [InlineData("model-tenant")]
    [InlineData("model-project")]
    [InlineData("detail-tenant")]
    [InlineData("detail-project")]
    [InlineData("folder-mismatch")]
    public async Task WrongScope_WhenScopeOrPersistedIdentityDiffers(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem detail = ArchivedDetail(sequence: 5);
        ProjectReadModel model = CurrentModel(detail);
        ProjectArchiveReadRequest request = ValidRequest(detail, expectedVersion: 4);

        switch (scenario)
        {
            case "bad-step-key":
                request = request with { Scope = request.Scope with { StepKey = TaskId + "/step/2" } };
                break;
            case "zero-fence":
                request = request with { Scope = request.Scope with { Fence = 0 } };
                break;
            case "bad-version":
                request = request with { Scope = request.Scope with { ExpectedProjectVersion = 0 } };
                break;
            case "bad-request-hash":
                request = request with { Scope = request.Scope with { RequestSha256 = "not-sha256" } };
                break;
            case "bad-ref-hash":
                request = request with { ExpectedReferencesSha256 = "not-sha256" };
                break;
            case "model-tenant":
                model = model with { TenantId = "tenant-b" };
                break;
            case "model-project":
                model = model with { ProjectId = "01KAAZ831ABCDEFABCDEFAB999" };
                break;
            case "detail-tenant":
                model = model with { Detail = detail with { TenantId = "tenant-b" } };
                break;
            case "detail-project":
                model = model with { Detail = detail with { ProjectId = "01KAAZ831ABCDEFABCDEFAB999" } };
                break;
            case "folder-mismatch":
                model = model with { Detail = detail with { ProjectFolder = detail.ProjectFolder! with { FolderId = "other-folder" } } };
                break;
        }

        await SaveModelAsync(fixture.Store, model, ct);
        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            request,
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.WrongScope);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LaterVersion_WhenModelOrDetailSequenceExceedsExpectedPlusOne(bool detailOnly)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem detail = ArchivedDetail(sequence: 6);
        ProjectReadModel model = detailOnly
            ? CurrentModel(ArchivedDetail(sequence: 5)) with { Detail = detail }
            : CurrentModel(detail);
        await SaveModelAsync(fixture.Store, model, ct);

        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            ValidRequest(ArchivedDetail(sequence: 5), expectedVersion: 4),
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.LaterVersion);
        result.ObservedVersion.ShouldBe(6);
    }

    [Fact]
    public async Task NotArchived_WhenProjectedLifecycleIsStillActiveAtExpectedVersionPlusOne()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem activeDetail = ArchivedDetail(sequence: 5) with { Lifecycle = ProjectLifecycle.Active };
        await SaveModelAsync(fixture.Store, CurrentModel(activeDetail), ct);

        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            ValidRequest(activeDetail, expectedVersion: 4),
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.NotArchived);
        result.ObservedVersion.ShouldBe(5);
    }

    [Fact]
    public async Task ReferencesMismatch_DetectsStructuralDriftWhileIgnoringDescriptiveDisplayNames()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        ProjectDetailItem expectedDetail = ArchivedDetail(sequence: 5);
        ProjectArchiveReadRequest request = ValidRequest(expectedDetail, expectedVersion: 4);

        // Changing ONLY DisplayName (Descriptive Metadata) MUST still match structural HashReferences.
        ProjectDetailItem relabeled = expectedDetail with
        {
            ProjectFolder = expectedDetail.ProjectFolder! with { DisplayName = "Renamed Folder Label" },
            FileReferences = [expectedDetail.FileReferences[0] with { DisplayName = "Renamed File Label" }],
            MemoryReferences = [expectedDetail.MemoryReferences[0] with { DisplayName = "Renamed Memory Label" }],
        };
        await SaveModelAsync(fixture.Store, CurrentModel(relabeled), ct);
        ProjectArchiveReadResult relabeledResult = await fixture.Executor.GetArchiveConfirmationAsync(
            request,
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);
        relabeledResult.Outcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);

        // Dropping a linked FileReference MUST return ReferencesMismatch.
        ProjectDetailItem missingFile = expectedDetail with { FileReferences = [] };
        await SaveModelAsync(fixture.Store, CurrentModel(missingFile), ct);
        ProjectArchiveReadResult mismatchResult = await fixture.Executor.GetArchiveConfirmationAsync(
            request,
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);
        mismatchResult.Outcome.ShouldBe(ProjectArchiveReadOutcome.ReferencesMismatch);
        mismatchResult.ObservedVersion.ShouldBe(5);
    }

    [Fact]
    public async Task Confirmed_WhenArchivedProjectHasCrossFolderFileReference()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync();
        const string otherFolderId = "other-folder-713";
        ProjectDetailItem crossFolderDetail = ArchivedDetail(sequence: 5) with
        {
            FileReferences =
            [
                new ProjectFileReference(FileId, otherFolderId, "Cross-folder File", ReferenceState.Included, null, BaseTime),
            ],
        };
        await SaveModelAsync(fixture.Store, CurrentModel(crossFolderDetail), ct);

        ProjectArchiveReadRequest request = ValidRequest(crossFolderDetail, expectedVersion: 4);
        ProjectArchiveReadResult result = await fixture.Executor.GetArchiveConfirmationAsync(
            request,
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);

        result.Outcome.ShouldBe(ProjectArchiveReadOutcome.Confirmed);
        result.ObservedVersion.ShouldBe(5);
        result.ConfirmedScope.ShouldBe(request.Scope);

        // Corrupt reference timestamp still fails closed with Stale.
        ProjectDetailItem outOfRangeFile = crossFolderDetail with
        {
            FileReferences =
            [
                new ProjectFileReference(FileId, otherFolderId, "Out-of-range File", ReferenceState.Included, null, BaseTime.AddMinutes(-10)),
            ],
        };
        await SaveModelAsync(fixture.Store, CurrentModel(outOfRangeFile), ct);
        ProjectArchiveReadResult staleResult = await fixture.Executor.GetArchiveConfirmationAsync(
            ValidRequest(outOfRangeFile, expectedVersion: 4),
            _ => ValueTask.FromResult<ProjectArchiveReadOutcome?>(null),
            ct);
        staleResult.Outcome.ShouldBe(ProjectArchiveReadOutcome.Stale);
    }

    private static ProjectDetailItem ArchivedDetail(long sequence)
        => new(
            Tenant,
            ProjectId,
            "Archive Target",
            "Safe description",
            "meta-713",
            ProjectSetup.Empty,
            new ProjectFolderReference(FolderId, "Folder Label", ReferenceState.Included, null, BaseTime),
            [new ProjectFileReference(FileId, FolderId, "File Label", ReferenceState.Included, null, BaseTime)],
            [new ProjectMemoryReference(MemoryId, "Memory Label", ReferenceState.Included, null, BaseTime)],
            ProjectLifecycle.Archived,
            BaseTime,
            BaseTime.AddMinutes(1),
            sequence);

    private static ProjectReadModel CurrentModel(ProjectDetailItem detail)
        => new(
            Tenant,
            ProjectId,
            detail,
            detail.Sequence,
            GlobalPosition: 100 + detail.Sequence,
            LastVerifiedAt: BaseTime.AddMinutes(1),
            Freshness: EvidenceFreshnessState.Current);

    private static ProjectArchiveReadRequest ValidRequest(ProjectDetailItem detail, long expectedVersion)
        => new(
            new ProjectArchiveReadScope(Tenant, Actor, ProjectId, FolderId, expectedVersion, TaskId, Step3Key, Fence: 1, RequestHash),
            ProjectArchiveReadRequest.HashReferences(detail.ProjectFolder, detail.FileReferences, detail.MemoryReferences));

    private static async Task SaveModelAsync(InMemoryReadModelStore store, ProjectReadModel model, CancellationToken ct)
    {
        string key = ProjectReadModelKeys.Detail(Tenant, ProjectId);
        ReadModelEntry<ProjectReadModel> existing = await store
            .GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, key, ct)
            .ConfigureAwait(false);
        string etag = existing.Value is null ? string.Empty : (existing.ETag ?? string.Empty);
        bool saved = await store.TrySaveAsync(ProjectReadModelKeys.StoreName, key, model, etag, ct).ConfigureAwait(false);
        saved.ShouldBeTrue();
    }
}
