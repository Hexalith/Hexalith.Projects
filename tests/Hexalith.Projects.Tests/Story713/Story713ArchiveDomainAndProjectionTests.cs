// <copyright file="Story713ArchiveDomainAndProjectionTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

using System.Text.Json;

using Hexalith.EventStore.Contracts.Projections;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectAuditTimeline;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectList;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Projections.ProjectReferenceIndex;
using Hexalith.Projects.Resolution;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.Testing.Leakage;

using Shouldly;

using Xunit;

namespace Hexalith.Projects.Tests.Story713;

/// <summary>
/// Tier-1 unit tests for Story 7.13 additive <see cref="ProjectArchived"/> evolution, projection
/// validation/deduplication, resolution exclusion, reference auditability, and Safe Metadata boundaries.
/// </summary>
public sealed class Story713ArchiveDomainAndProjectionTests
{
    private const string Tenant = "tenant-713";
    private const string ProjectIdValue = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";
    private const string FolderIdValue = "folder-713-alpha";
    private const string FileRefId = "file-ref-713-a";
    private const string MemoryRefId = "01HZMEMORY0000000000000713";
    private const string SensitiveName = "Confidential Acquisition Roadmap 713";
    private static readonly DateTimeOffset BaseTime = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public void ProjectArchived_GoldenLegacyAndAdditivePayloads_RoundTripAndPassNoPayloadLeakage()
    {
        string goldenPath = Path.Combine(AppContext.BaseDirectory, "SchemaEvolution", "Golden", "ProjectArchived.v1.json");
        string frozen = File.ReadAllText(goldenPath);

        ProjectArchived legacy = JsonSerializer.Deserialize<ProjectArchived>(frozen, WebJson).ShouldNotBeNull();
        legacy.TaskStepKey.ShouldBeNull();
        legacy.ExpectedProjectVersion.ShouldBeNull();
        string reserializedLegacy = JsonSerializer.Serialize(legacy, WebJson);
        reserializedLegacy.ShouldNotContain("taskStepKey");
        reserializedLegacy.ShouldNotContain("expectedProjectVersion");
        JsonSerializer.Deserialize<ProjectArchived>(reserializedLegacy, WebJson).ShouldBe(legacy);
        ProjectCommandValidator.HasValidArchiveEventBinding(legacy).ShouldBeTrue();
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(legacy));

        string taskId = "task-archive-001";
        string stepKey = taskId + "/step/1";
        string fingerprint = "sha256:" + new string('a', 64);
        ProjectArchived additive = new(
            Tenant,
            ProjectIdValue,
            ProjectLifecycle.Archived,
            "actor-713",
            taskId,
            taskId,
            stepKey,
            fingerprint,
            BaseTime.AddMinutes(5))
        {
            TaskStepKey = stepKey,
            ExpectedProjectVersion = 4,
        };

        string additiveJson = JsonSerializer.Serialize(additive, WebJson);
        additiveJson.ShouldContain("\"taskStepKey\":\"task-archive-001/step/1\"");
        additiveJson.ShouldContain("\"expectedProjectVersion\":4");
        ProjectArchived roundTrip = JsonSerializer.Deserialize<ProjectArchived>(additiveJson, WebJson).ShouldNotBeNull();
        roundTrip.ShouldBe(additive);
        ProjectCommandValidator.HasValidArchiveEventBinding(roundTrip).ShouldBeTrue();
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(roundTrip));
    }

    [Fact]
    public void ProjectArchived_InvalidPartialTaskBinding_FailsClosedAcrossAggregateAndProjections()
    {
        ProjectCreated created = CreatedEvent();
        ProjectArchived valid = AdditiveArchivedEvent(expectedVersion: 1);

        ProjectArchived[] invalidCases =
        [
            valid with { TaskStepKey = null },
            valid with { ExpectedProjectVersion = null },
            valid with { TaskStepKey = valid.TaskId + "/step/2", IdempotencyKey = valid.TaskId + "/step/2" },
            valid with { IdempotencyKey = "mismatched-key" },
            valid with { IdempotencyFingerprint = "sha256:short" },
            valid with { ExpectedProjectVersion = 0 },
        ];

        ProjectIdentity identity = new(Tenant, new ProjectId(ProjectIdValue));
        foreach (ProjectArchived invalid in invalidCases)
        {
            ProjectCommandValidator.HasValidArchiveEventBinding(invalid).ShouldBeFalse();
            _ = Should.Throw<InvalidOperationException>(() => ProjectState.Empty.Apply([created, invalid], identity));
            ProjectAuditTimelineProjection.ToSupportedFact(new ProjectProjectionEnvelope(Tenant, 2, invalid)).ShouldBeNull();
            ProjectAuditTimelineProjection.Empty.Apply([new ProjectProjectionEnvelope(Tenant, 2, invalid)])
                .List(Tenant, ProjectIdValue, null).ShouldBeEmpty();
        }
    }

    [Fact]
    public void ProjectReadModelFolder_EnforcesExpectedProjectVersionOnAdditiveProjectArchived()
    {
        ProjectCreated created = CreatedEvent();
        ProjectArchived wrongVersion = AdditiveArchivedEvent(expectedVersion: 99);
        ProjectArchived exactVersion = AdditiveArchivedEvent(expectedVersion: 1);

        ProjectionRequest mismatched = new(
            Tenant,
            "projects",
            ProjectIdValue,
            [ToDto(created, 1, 10), ToDto(wrongVersion, 2, 11)]);
        ProjectReadModel failed = ProjectReadModelFolder.Fold(mismatched, previous: null);
        failed.Freshness.ShouldBe(EvidenceFreshnessState.Unavailable);

        ProjectionRequest matched = new(
            Tenant,
            "projects",
            ProjectIdValue,
            [ToDto(created, 1, 10), ToDto(exactVersion, 2, 11)]);
        ProjectReadModel succeeded = ProjectReadModelFolder.Fold(matched, previous: null);
        succeeded.Freshness.ShouldBe(EvidenceFreshnessState.Current);
        succeeded.Sequence.ShouldBe(2);
        succeeded.Detail.ShouldNotBeNull().Lifecycle.ShouldBe(ProjectLifecycle.Archived);
    }

    [Fact]
    public void ProjectAuditTimelineProjection_DeduplicatesArchiveByTaskStepKeyAndEmitsZeroDescriptiveMetadata()
    {
        ProjectCreated created = CreatedEvent();
        ProjectArchived archived = AdditiveArchivedEvent(expectedVersion: 1);
        ProjectProjectionEnvelope first = new(Tenant, 2, archived);
        ProjectProjectionEnvelope replayedAtLaterSequence = first with { Sequence = 19 };

        ProjectAuditTimelineProjection projection = ProjectAuditTimelineProjection.Empty
            .Apply([new ProjectProjectionEnvelope(Tenant, 1, created), first])
            .Apply([replayedAtLaterSequence]);

        ProjectAuditTimelineItem archivedRow = projection
            .List(Tenant, ProjectIdValue, null)
            .Where(item => item.OperationType == "project.archived")
            .ShouldHaveSingleItem();
        archivedRow.Sequence.ShouldBe(2);
        archivedRow.PreviousState.ShouldBe("Active");
        archivedRow.NewState.ShouldBe("Archived");
        archivedRow.TaskId.ShouldBe(archived.TaskId);

        ProjectAuditFact firstFact = ProjectAuditTimelineProjection.ToSupportedFact(first).ShouldNotBeNull();
        ProjectAuditFact replayedFact = ProjectAuditTimelineProjection.ToSupportedFact(replayedAtLaterSequence).ShouldNotBeNull();
        replayedFact.AuditEventId.ShouldBe(firstFact.AuditEventId);
        firstFact.Operation.ShouldBe("project.archived");
        firstFact.Outcome.ShouldBe("Archived");

        string serializedRow = JsonSerializer.Serialize(archivedRow, WebJson);
        string serializedFact = JsonSerializer.Serialize(firstFact, WebJson);
        serializedRow.ShouldNotContain(SensitiveName);
        serializedFact.ShouldNotContain(SensitiveName);
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(archivedRow));
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(firstFact));
    }

    [Fact]
    public void ProjectResolutionEngine_ExcludesArchivedUnlessIncludeArchivedIsTrue()
    {
        ProjectResolutionEngine engine = new();
        ProjectResolutionCandidateEvidence archivedCandidate = new(
            ProjectIdValue,
            SensitiveName,
            ProjectLifecycle.Archived,
            [new ProjectResolutionMatchSignal("folder", FolderIdValue, ProjectReasonCode.ProjectFolderMatched, ReferenceState.Included, BaseTime)]);

        ProjectResolution defaultResolution = engine.Resolve(
            new ProjectResolutionContext(Tenant, Tenant, IncludeArchived: false, Now: BaseTime, CorrelationId: "corr-1", TaskId: "task-1"),
            [archivedCandidate]);
        defaultResolution.Result.ShouldBe(ResolutionResult.NoMatch);
        defaultResolution.Candidates.ShouldBeEmpty();
        ResolutionExclusion exclusion = defaultResolution.Excluded.ShouldHaveSingleItem();
        exclusion.ProjectId.ShouldBe(ProjectIdValue);
        exclusion.ReferenceState.ShouldBe(ReferenceState.Archived);
        exclusion.Diagnostic.ShouldBe(ProjectContextInclusionDiagnostic.ProjectArchived);

        ProjectResolution explicitResolution = engine.Resolve(
            new ProjectResolutionContext(Tenant, Tenant, IncludeArchived: true, Now: BaseTime, CorrelationId: "corr-2", TaskId: "task-2"),
            [archivedCandidate]);
        explicitResolution.Result.ShouldBe(ResolutionResult.SingleCandidate);
        explicitResolution.Candidates.ShouldHaveSingleItem().ProjectId.ShouldBe(ProjectIdValue);
        explicitResolution.Excluded.ShouldBeEmpty();
    }

    [Fact]
    public void ProjectDetailAndReferenceIndex_RetainAllReferencesAuditableAfterProjectArchived()
    {
        ProjectProjectionEnvelope[] stream =
        [
            new(Tenant, 1, CreatedEvent()),
            new(Tenant, 2, new FileReferenceLinked(
                Tenant, ProjectIdValue, FileRefId, FolderIdValue, new ProjectFileReferenceMetadata("Spec.md"),
                "actor-713", "corr-2", "task-2", "idem-file", "sha256:file", BaseTime.AddMinutes(1))),
            new(Tenant, 3, new MemoryLinked(
                Tenant, ProjectIdValue, MemoryRefId, new ProjectMemoryReferenceMetadata("Decision log"),
                "actor-713", "corr-3", "task-3", "idem-mem", "sha256:mem", BaseTime.AddMinutes(2))),
            new(Tenant, 4, AdditiveArchivedEvent(expectedVersion: 3)),
        ];

        ProjectDetailItem detail = ProjectDetailProjection.Empty.Apply(stream).Get(Tenant, ProjectIdValue).ShouldNotBeNull();
        detail.Lifecycle.ShouldBe(ProjectLifecycle.Archived);
        detail.Sequence.ShouldBe(4);
        detail.ProjectFolder.ShouldNotBeNull().FolderId.ShouldBe(FolderIdValue);
        detail.FileReferences.ShouldHaveSingleItem().FileReferenceId.ShouldBe(FileRefId);
        detail.MemoryReferences.ShouldHaveSingleItem().MemoryReferenceId.ShouldBe(MemoryRefId);

        IReadOnlyList<ProjectReferenceIndexItem> indexed = ProjectReferenceIndexProjection.Empty
            .Apply(stream)
            .List(Tenant, ProjectIdValue);
        indexed.Count.ShouldBe(3);
        indexed.ShouldContain(row => row.ReferenceKind == "folder" && row.ReferenceId == FolderIdValue && row.ReferenceState == ReferenceState.Included);
        indexed.ShouldContain(row => row.ReferenceKind == "file" && row.ReferenceId == FileRefId && row.ReferenceState == ReferenceState.Included);
        indexed.ShouldContain(row => row.ReferenceKind == "memory" && row.ReferenceId == MemoryRefId && row.ReferenceState == ReferenceState.Included);
    }

    [Fact]
    public void ProjectSdkState_EnforcesExpectedProjectVersionAndTracksAppliedTaskStepOnProjectArchived()
    {
        ProjectSdkState state = new();
        state.Apply(CreatedEvent());
        state.Version.ShouldBe(1);

        _ = Should.Throw<InvalidOperationException>(() => state.Apply(AdditiveArchivedEvent(expectedVersion: 5)));
        state.Version.ShouldBe(1);
        state.DomainState.Lifecycle.ShouldBe(ProjectLifecycle.Active);

        ProjectArchived valid = AdditiveArchivedEvent(expectedVersion: 1);
        state.Apply(valid);
        state.Version.ShouldBe(2);
        state.DomainState.Lifecycle.ShouldBe(ProjectLifecycle.Archived);
        state.AppliedTaskSteps.ShouldContainKey(valid.TaskStepKey!);
        state.AppliedTaskSteps[valid.TaskStepKey!].ShouldBe(valid.IdempotencyFingerprint);
    }

    private static ProjectCreated CreatedEvent()
        => new(
            Tenant,
            ProjectIdValue,
            SensitiveName,
            "Safe description for Story 7.13",
            "meta-ref-713",
            ProjectLifecycle.Active,
            "actor-713",
            "corr-create",
            "task-create",
            "idem-create",
            "sha256:create",
            BaseTime)
        {
            FolderId = FolderIdValue,
            FolderDisplayName = "Folder 713",
            FolderClaimGeneration = 1,
        };

    private static ProjectArchived AdditiveArchivedEvent(long expectedVersion)
    {
        const string taskId = "task-archive-713";
        string stepKey = taskId + "/step/1";
        return new ProjectArchived(
            Tenant,
            ProjectIdValue,
            ProjectLifecycle.Archived,
            "actor-713",
            taskId,
            taskId,
            stepKey,
            "sha256:" + new string('b', 64),
            BaseTime.AddMinutes(3))
        {
            TaskStepKey = stepKey,
            ExpectedProjectVersion = expectedVersion,
        };
    }

    private static ProjectionEventDto ToDto(IProjectEvent payload, long sequence, long globalPosition)
        => new(
            payload.GetType().FullName!,
            JsonSerializer.SerializeToUtf8Bytes(payload, payload.GetType(), WebJson),
            "json",
            sequence,
            payload.OccurredAt,
            "projects",
            payload.CorrelationId,
            "actor-713",
            globalPosition);
}
