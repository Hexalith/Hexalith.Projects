namespace Hexalith.Projects.Tests.Story72;

using System.Text.Json;

using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Commands;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectAuditTimeline;
using Hexalith.Projects.Projections.ProjectList;

using Shouldly;
using Xunit;

using static Hexalith.Projects.Testing.Context.ProjectContextEvidenceBuilder;

public sealed class Story72SetupPolicyTests
{
    [Fact]
    public void NextSnapshotFiltersExistingReferencesWithoutChangingTheAdmittedSnapshot()
    {
        ProjectContextReferenceEvidence evidence = new(
            WithFolder().ProjectFolder,
            [.. WithFile(fileId: "file-a").FileReferences, .. WithFile(fileId: "file-b").FileReferences],
            WithMemory(memoryId: "memory-a").MemoryReferences, [])
        {
            OwnerVerifiedFileIds = new HashSet<string>(StringComparer.Ordinal) { "file-a" },
        };
        ProjectContextInclusionPolicy policy = new();
        ProjectContextAdmission admitted = policy.AssembleAdmission(Context(), Project(), TenantAccess(), evidence, 10, DefaultNow);
        admitted.FileReferences.Count.ShouldBe(2);

        ProjectSetup changed = ProjectSetup.Empty with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.FileReference, "file-a", ProjectSetupReferenceDisposition.Required),
                new(ProjectContextSourceKind.Memory, "memory-a", ProjectSetupReferenceDisposition.Exclude),
            ],
        };
        ProjectContextProjectEvidence detail = Project();
        detail = new(detail.Detail! with { Setup = changed });
        foreach (ProjectContextOperationKind operation in new[]
        {
            ProjectContextOperationKind.GetConversationStartSetup, ProjectContextOperationKind.Refresh,
        })
        {
            ProjectContextAdmission next = policy.AssembleAdmission(
                Context(operationKind: operation), detail, TenantAccess(), evidence, 11, DefaultNow);
            next.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
            next.ProjectFolder.ShouldNotBeNull();
            next.FileReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe("file-a");
            next.MemoryReferences.ShouldBeEmpty();
            next.Excluded.Select(item => item.Diagnostic).ShouldBe(
                [ProjectContextInclusionDiagnostic.SetupPolicyFiltered, ProjectContextInclusionDiagnostic.SetupPolicyFiltered]);
            next.Snapshot.Components.ShouldContain(component => component.Reason == "setup-policy-filtered");
        }

        admitted.FileReferences.Count.ShouldBe(2);
        admitted.MemoryReferences.ShouldHaveSingleItem();
        admitted.Snapshot.ProjectVersion.ShouldBe(10);
    }

    [Theory]
    [InlineData(ReferenceState.Stale)]
    [InlineData(ReferenceState.Unauthorized)]
    [InlineData(ReferenceState.Unavailable)]
    public void UnverifiedRequiredReferenceDoesNotDiscloseSetupOrTheReference(ReferenceState state)
    {
        ProjectContextProjectEvidence project = Project();
        ProjectSetup setup = ProjectSetup.Empty with
        {
            Goals = ["bounded descriptive goal"],
            ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "private-ref", ProjectSetupReferenceDisposition.Required)],
        };
        ProjectContextAdmission result = new ProjectContextInclusionPolicy().AssembleAdmission(
            Context(), new(project.Detail! with { Setup = setup }), TenantAccess(),
            new(WithFolder().ProjectFolder, WithFile(state, "private-ref").FileReferences, [], []), 12, DefaultNow);
        result.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        result.FileReferences.ShouldBeEmpty();
        result.Excluded.ShouldBeEmpty();
        result.Snapshot.Components.ShouldContain(component => component.Reason == "required-evidence-unavailable");
        JsonSerializer.Serialize(result).ShouldNotContain("private-ref");
    }

    [Theory]
    [InlineData(ProjectContextSourceKind.FileReference)]
    [InlineData(ProjectContextSourceKind.Memory)]
    public void PersistedIncludedReferenceIsNotFreshOwnerProof(ProjectContextSourceKind kind)
    {
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy = [new(kind, "project-item", ProjectSetupReferenceDisposition.Required)],
        };
        ProjectContextReferenceEvidence projected = new(WithFolder().ProjectFolder, WithFile(fileId: "project-item").FileReferences,
            WithMemory(memoryId: "project-item").MemoryReferences, []);
        var detail = Project().Detail! with { Setup = setup };
        var policy = new ProjectContextInclusionPolicy();
        ProjectContextAdmission result = policy.AssembleAdmission(Context(), new(detail), TenantAccess(), projected, 11, DefaultNow);
        result.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        var ids = new HashSet<string>(StringComparer.Ordinal) { "project-item" };
        ProjectContextReferenceEvidence verified = kind == ProjectContextSourceKind.FileReference
            ? projected with { OwnerVerifiedFileIds = ids }
            : projected with { OwnerVerifiedMemoryIds = ids };
        policy.AssembleAdmission(Context(), new(detail), TenantAccess(), verified, 11, DefaultNow).Setup.ShouldNotBeNull();
    }

    [Fact]
    public void OptionalConfiguredFileAndMemoryAreOmittedWithoutCurrentOwnerProof()
    {
        const string fileId = "configured-file-no-proof";
        const string memoryId = "configured-memory-no-proof";
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.FileReference, fileId, ProjectSetupReferenceDisposition.Include),
                new(ProjectContextSourceKind.Memory, memoryId, ProjectSetupReferenceDisposition.Include),
            ],
        };
        ProjectContextProjectEvidence project = new(Project().Detail! with { Setup = setup });
        ProjectContextReferenceEvidence projected = new(WithFolder().ProjectFolder, WithFile(fileId: fileId).FileReferences,
            WithMemory(memoryId: memoryId).MemoryReferences, []);
        ProjectContextInclusionPolicy policy = new();
        ProjectContextAdmission partial = policy.AssembleAdmission(Context(), project, TenantAccess(), projected, 11, DefaultNow);
        partial.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        partial.Snapshot.Components.Single(component => component.Name == "References").Reason.ShouldBe("optional-omission");
        partial.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.RefreshContext]);
        partial.Snapshot.ProjectVersion.ShouldBe(11);
        partial.FileReferences.ShouldBeEmpty();
        partial.MemoryReferences.ShouldBeEmpty();
        partial.Excluded.ShouldBeEmpty();
        string payload = JsonSerializer.Serialize(partial.ToExplanation(), JsonSerializerOptions.Web);
        payload.ShouldNotContain(fileId);
        payload.ShouldNotContain(memoryId);

        ProjectContextReferenceEvidence verified = projected with
        {
            OwnerVerifiedFileIds = new HashSet<string>(StringComparer.Ordinal) { fileId },
            OwnerVerifiedMemoryIds = new HashSet<string>(StringComparer.Ordinal) { memoryId },
        };
        ProjectContextAdmission complete = policy.AssembleAdmission(Context(), project, TenantAccess(), verified, 11, DefaultNow);
        complete.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        complete.Snapshot.Components.Single(component => component.Name == "References").Reason.ShouldBe("setup-policy-applied");
        complete.FileReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe(fileId);
        complete.MemoryReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe(memoryId);

        ProjectContext retained = policy.Assemble(Context(), project, TenantAccess(), projected).Context;
        retained.FileReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe(fileId);
        retained.MemoryReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe(memoryId);
    }

    [Fact]
    public void OptionalOmissionsAreKindScopedAndPreserveUnrelatedRecoveryAdvice()
    {
        const string sharedId = "shared-reference";
        const string pendingId = "pending-memory";
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.FileReference, sharedId, ProjectSetupReferenceDisposition.Include),
                new(ProjectContextSourceKind.Memory, sharedId, ProjectSetupReferenceDisposition.Include),
            ],
        };
        ProjectContextReferenceEvidence evidence = new(
            WithFolder().ProjectFolder, WithFile(fileId: sharedId).FileReferences,
            [.. WithMemory(ReferenceState.Pending, sharedId).MemoryReferences, .. WithMemory(ReferenceState.Pending, pendingId).MemoryReferences], [])
        {
            OwnerVerifiedFileIds = new HashSet<string>(StringComparer.Ordinal) { sharedId },
        };
        ProjectContextAdmission result = new ProjectContextInclusionPolicy().AssembleAdmission(
            Context(), new(Project().Detail! with { Setup = setup }), TenantAccess(), evidence, 11, DefaultNow);
        result.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        result.Snapshot.Components.Single(component => component.Name == "References").Reason.ShouldBe("optional-omission");
        result.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.RefreshContext, AdmissionRecoveryAction.PollTask]);
        result.FileReferences.ShouldHaveSingleItem().ReferenceId.ShouldBe(sharedId);
        result.MemoryReferences.ShouldBeEmpty();
        result.Evaluations.Where(item => item.ReferenceId == sharedId).ShouldHaveSingleItem().ReferenceKind.ShouldBe("file");
        result.Excluded.ShouldHaveSingleItem().ReferenceId.ShouldBe(pendingId);
    }

    [Theory]
    [InlineData("sk-proj-syntheticCredentialOnly12345")]
    [InlineData("ghp_syntheticCredentialOnly12345")]
    [InlineData("Bearer abcdefghijklmnopqrstuv")]
    [InlineData("BEGIN OPENSSH PRIVATE KEY")]
    [InlineData("Server=db;User Id=fixture;Pwd=ignored")]
    public void TaskOnlyMetadataRejectsPlainCredentialShapes(string syntheticValue)
    {
        ProjectCommandValidator.NormalizeTaskSetup(ProjectSetup.Empty with { Goals = [syntheticValue] }).ShouldBeNull();
        ProjectCommandValidator.NormalizeTaskSetup(ProjectSetup.Empty with { UserInstructions = [syntheticValue] }).ShouldBeNull();
        ProjectCommandValidator.NormalizeTaskSetup(ProjectSetup.Empty with { Goals = ["Report on bearer instruments"] }).ShouldNotBeNull();
    }

    [Fact]
    public void TaskPolicyBudgetReservesACandidateForTheMandatoryFolder()
    {
        ProjectSetupReferenceRule[] rules = Enumerable.Range(1, ProjectContextReadLimits.MaxReferences)
            .Select(index => new ProjectSetupReferenceRule(ProjectContextSourceKind.Conversation,
                "reference-" + index.ToString(System.Globalization.CultureInfo.InvariantCulture), ProjectSetupReferenceDisposition.Include)).ToArray();
        ProjectCommandValidator.NormalizeTaskSetup(ProjectSetup.Empty with { ReferencePolicy = rules[..^1] }).ShouldNotBeNull();
        ProjectCommandValidator.NormalizeTaskSetup(ProjectSetup.Empty with { ReferencePolicy = rules }).ShouldBeNull();
    }

    [Fact]
    public void TaskPolicyNormalizationRejectsDuplicateRulesConflictsAndProtectedInputs()
    {
        ProjectSetupReferenceRule first = new(ProjectContextSourceKind.Memory, "memory-b", ProjectSetupReferenceDisposition.Include);
        ProjectSetupReferenceRule second = new(ProjectContextSourceKind.Memory, "memory-a", ProjectSetupReferenceDisposition.Required);
        ProjectSetup request = ProjectSetup.Empty with { ReferencePolicy = [first, second] };
        ProjectSetup normalized = ProjectCommandValidator.NormalizeTaskSetup(request).ShouldNotBeNull();
        normalized.ReferencePolicy!.ShouldBe([second, first]);

        ProjectCommandValidator.NormalizeTaskSetup(request with { ReferencePolicy = [first, first with { ReferenceId = " memory-b " }] })
            .ShouldBeNull();
        ProjectCommandValidator.NormalizeTaskSetup(request with { ExcludedSourceKinds = [ProjectContextSourceKind.Memory] }).ShouldBeNull();
        ProjectCommandValidator.NormalizeTaskSetup(request with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.ProjectFolder, "folder", ProjectSetupReferenceDisposition.Exclude)],
        }).ShouldBeNull();

        foreach (string forbidden in new[] { "password ABC", "/home/user", "transcript full text" })
        {
            ProjectCommandValidator.NormalizeTaskSetup(request with { Goals = [forbidden] }).ShouldBeNull();
        }
    }

    [Fact]
    public void TaskOnlyPolicyIsRejectedByRetainedCommandAndRequiresAllEventMarkers()
    {
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.Memory, "memory-a", ProjectSetupReferenceDisposition.Required)],
        };
        ProjectId identity = new(DefaultProjectId);
        ProjectCommandValidator.Validate(new UpdateProjectSetup(DefaultTenant, identity, setup,
            "actor", "correlation", "task", "command-key")).IsAccepted.ShouldBeFalse();

        ProjectCreated created = new(DefaultTenant, DefaultProjectId, "Project", null, null, ProjectLifecycle.Active,
            "actor", "correlation", "task", "create", "create-fingerprint", DefaultNow);
        ProjectSetupUpdated update = new(DefaultTenant, DefaultProjectId, setup,
            "actor", "task-setup", "task-setup", "task-setup/step/1", "sha256:" + new string('a', 64), DefaultNow)
        {
            TaskStepKey = "task-setup/step/1",
            ExpectedProjectVersion = 1,
            CredentialKind = ProjectSetupCredentialKind.Interactive,
        };
        ProjectState state = ProjectState.Empty.Apply([created, update], new(DefaultTenant, identity));
        state.Setup!.ReferencePolicy.ShouldBe(setup.ReferencePolicy);
        foreach (ProjectSetupUpdated invalid in new[]
        {
            update with { TaskStepKey = null },
            update with { ExpectedProjectVersion = null },
            update with { CredentialKind = null },
            update with { TaskStepKey = null, ExpectedProjectVersion = null, CredentialKind = null },
            update with { IdempotencyKey = "other-delivery" },
        })
        {
            _ = Should.Throw<InvalidOperationException>(() => ProjectState.Empty.Apply([created, invalid], new(DefaultTenant, identity)));
            ProjectAuditTimelineProjection.ToSupportedFact(new ProjectProjectionEnvelope(DefaultTenant, 2, invalid)).ShouldBeNull();
        }
    }

    [Fact]
    public void StaleTenantRequiredPolicyReportsStaleAuthority()
    {
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.FileReference, "file-a", ProjectSetupReferenceDisposition.Required)],
        };
        var detail = Project().Detail! with { Setup = setup };
        ProjectContextAdmission result = new ProjectContextInclusionPolicy().AssembleAdmission(
            Context(), new(detail), TenantAccess(Hexalith.Projects.Authorization.TenantAccessOutcome.StaleProjection),
            new(WithFolder().ProjectFolder, WithFile(fileId: "file-a").FileReferences, [], []), 11, DefaultNow);
        result.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        result.Snapshot.Components.ShouldContain(component => component.Name == "FirstResponseAuthorization" && !component.Included);
    }

    [Fact]
    public void HistoricalEventReplaysWithoutCredentialAndUnchangedLegacyFingerprint()
    {
        ProjectCreated created = new(DefaultTenant, DefaultProjectId, "Project", null, null, ProjectLifecycle.Active,
            "actor", "correlation", "task", "create", "create-fingerprint", DefaultNow);
        const string oldJson = """
            {"tenantId":"tenant-01","projectId":"project-01","setup":{"goals":["Legacy goal"],"userInstructions":[],
            "preferredSourceKinds":[],"excludedSourceKinds":[],"conversationStartDefaults":null},
            "actorPrincipalId":"actor","correlationId":"correlation","taskId":"old-task","idempotencyKey":"legacy-setup",
            "idempotencyFingerprint":"sha256:historical","occurredAt":"2026-05-28T12:00:00+00:00"}
            """;
        ProjectSetupUpdated old = JsonSerializer.Deserialize<ProjectSetupUpdated>(oldJson, JsonSerializerOptions.Web).ShouldNotBeNull()
            with { TenantId = DefaultTenant, ProjectId = DefaultProjectId };
        ProjectState state = ProjectState.Empty.Apply([created, old], new(DefaultTenant, new ProjectId(DefaultProjectId)));
        state.Setup!.Goals.ShouldBe(["Legacy goal"]);
        state.IdempotencyFingerprints["legacy-setup"].ShouldBe("sha256:historical");
        JsonSerializer.Serialize(old, JsonSerializerOptions.Web).ShouldNotContain("credentialKind");
        JsonSerializer.Serialize(old, JsonSerializerOptions.Web).ShouldNotContain("taskStepKey");
        JsonSerializer.Serialize(old, JsonSerializerOptions.Web).ShouldNotContain("referencePolicy");
        ProjectAuditFact audit = ProjectAuditTimelineProjection.ToSupportedFact(new ProjectProjectionEnvelope(DefaultTenant, 2, old)).ShouldNotBeNull();
        audit.CredentialKind.ShouldBeNull();
        JsonSerializer.Serialize(audit).ShouldNotContain("Legacy goal");
    }
}
