// <copyright file="GetProjectContextQueryHandlerTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Queries;

using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Conversations;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Queries;
using Hexalith.Projects.Testing.Leakage;

using Shouldly;

using Xunit;

/// <summary>Tests the supported Get Project Context DomainService query handler.</summary>
public sealed class GetProjectContextQueryHandlerTests
{
    private const string TenantId = "tenant-a";
    private const string ProjectId = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";
    private static readonly DateTimeOffset ObservedAt = new(2026, 9, 6, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ExecuteAsync_ActiveProjectWithFolder_ReturnsCompleteCurrentEmptySetup()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeTrue();
        result.ProjectionType.ShouldBeNull();
        ProjectContextReadResponse response = Deserialize(result);
        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        response.Setup.ShouldNotBeNull();
        response.Setup!.Goals.ShouldBeEmpty();
        response.Setup.UserInstructions.ShouldBeEmpty();
        response.Setup.PreferredSourceKinds.ShouldBeEmpty();
        response.Setup.ExcludedSourceKinds.ShouldBeEmpty();
        response.ProjectFolder.ShouldNotBeNull();
        response.Snapshot.AsOf.ShouldBe(ProjectContextQueryTestFactory.ComputationTime);
        response.Snapshot.ProjectVersion.ShouldBe(4);
        response.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.None]);
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(response));
    }

    [Fact]
    public async Task ExecuteAsync_PopulatedPersistedSetup_SurvivesSerialization()
    {
        ProjectSetup setup = new(
            ["Deliver the release"],
            ["Prefer concise summaries"],
            [ProjectContextSourceKind.Memory, ProjectContextSourceKind.FileReference],
            [ProjectContextSourceKind.Conversation],
            new ConversationStartDefaults(LinkedSourcePolicy.AuthorizedReferences));
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(
            Detail(hasFolder: true) with { Setup = setup }).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        response.Setup.ShouldNotBeNull();
        response.Setup!.Goals.ShouldBe(setup.Goals);
        response.Setup.UserInstructions.ShouldBe(setup.UserInstructions);
        response.Setup.PreferredSourceKinds.ShouldBe(setup.PreferredSourceKinds);
        response.Setup.ExcludedSourceKinds.ShouldBe(setup.ExcludedSourceKinds);
        response.Setup.ConversationStartDefaults.ShouldBe(setup.ConversationStartDefaults);
    }

    [Fact]
    public async Task UsableContextNeverSerializesConfiguredButUnverifiedReferences()
    {
        Story72ExactConversationMembership owner = new(TenantId, ProjectId, "actor-1", "bound-conversation");
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.Conversation, "not-authorized-conversation", ProjectSetupReferenceDisposition.Exclude),
                new(ProjectContextSourceKind.Memory, "not-current-memory", ProjectSetupReferenceDisposition.Exclude),
            ],
        };
        var handler = await CreateHandlerAsync(Detail(hasFolder: true) with
        {
            Setup = setup,
            MemoryReferences = [new("not-current-memory", null, ReferenceState.Stale, null, ObservedAt)],
        }, membership: owner);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);
        ProjectContextReadResponse response = Deserialize(result);
        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        response.Conversations.ShouldBeEmpty();
        response.Excluded.ShouldBeEmpty();
        string body = System.Text.Encoding.UTF8.GetString(result.PayloadBytes!);
        body.ShouldNotContain("not-authorized-conversation");
        body.ShouldNotContain("not-current-memory");
        body.ShouldNotContain("referencePolicy");
        owner.CheckedIds.ShouldBe(["bound-conversation", "not-authorized-conversation", "bound-conversation"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptionalConfiguredConversationRequiresExactOwnerProof(bool confirmed)
    {
        const string configuredId = "configured-optional-conversation";
        Story72ExactConversationMembership owner = new(TenantId, ProjectId, "actor-1",
            confirmed ? ["bound-conversation", configuredId] : ["bound-conversation"]);
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.Conversation, configuredId, ProjectSetupReferenceDisposition.Include)],
        };
        var handler = await CreateHandlerAsync(Detail(hasFolder: true) with { Setup = setup }, membership: owner);
        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);
        ProjectContextReadResponse response = Deserialize(result);
        response.Snapshot.ResponseState.ShouldBe(confirmed ? AdmissionResponseState.Complete : AdmissionResponseState.Partial);
        response.Snapshot.Components.Single(component => component.Name == "References").Reason.ShouldBe(
            confirmed ? "setup-policy-applied" : "optional-omission");
        response.Snapshot.RecoveryActions.ShouldBe([confirmed ? AdmissionRecoveryAction.None : AdmissionRecoveryAction.RefreshContext]);
        response.Snapshot.ProjectVersion.ShouldBe(4);
        response.ProjectFolder.ShouldNotBeNull();
        response.Setup.ShouldNotBeNull();
        response.Excluded.ShouldBeEmpty();
        string payload = System.Text.Encoding.UTF8.GetString(result.PayloadBytes!);
        payload.ShouldNotContain("referencePolicy");
        if (confirmed)
        {
            response.Conversations.ShouldHaveSingleItem().ReferenceId.ShouldBe(configuredId);
        }
        else
        {
            response.Conversations.ShouldBeEmpty();
            payload.ShouldNotContain(configuredId);
        }

        owner.CheckedIds.ShouldBe(["bound-conversation", configuredId, "bound-conversation"]);
    }

    [Fact]
    public async Task RequestedMemberRevokedDuringNamedLookupsWithholdsAllContext()
    {
        bool namedLookupRan = false;
        Story72ExactConversationMembership owner = new(TenantId, ProjectId, "actor-1")
        {
            IsCurrentOverride = id =>
            {
                if (id == "independent-member")
                {
                    namedLookupRan = true;
                    return true;
                }

                return !namedLookupRan;
            },
        };
        ProjectSetup setup = ProjectSetup.Empty with
        {
            Goals = ["Never disclose revoked context"],
            ReferencePolicy = [new(ProjectContextSourceKind.Conversation, "independent-member", ProjectSetupReferenceDisposition.Required)],
        };
        var handler = await CreateHandlerAsync(Detail(hasFolder: true) with { Setup = setup }, membership: owner);
        var response = Deserialize(await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));
        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Setup.ShouldBeNull();
        response.Conversations.ShouldBeEmpty();
        owner.CheckedIds.ShouldBe(["bound-conversation", "independent-member", "bound-conversation"]);
    }

    [Theory]
    [InlineData("unsafe token value")]
    [InlineData("../../foreign-path")]
    [InlineData(" padded ")]
    public async Task ExecuteAsync_CorruptPersistedSetup_ReturnsMinimalUnavailable(string setupText)
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            Setup = new ProjectSetup([setupText], [], [], [], null),
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Setup.ShouldBeNull();
        response.ProjectFolder.ShouldBeNull();
        response.FileReferences.ShouldBeEmpty();
        response.Snapshot.ProjectVersion.ShouldBe(0);
    }

    [Theory]
    [InlineData("folder")]
    [InlineData("file")]
    [InlineData("memory")]
    public async Task ExecuteAsync_UnsafePersistedReferenceLabel_ReturnsMinimalUnavailable(string referenceKind)
    {
        const string UnsafeLabel = "../../foreign-path";
        ProjectDetailItem valid = Detail(hasFolder: true);
        ProjectDetailItem detail = referenceKind switch
        {
            "folder" => valid with
            {
                ProjectFolder = valid.ProjectFolder! with { DisplayName = UnsafeLabel },
            },
            "file" => valid with
            {
                FileReferences =
                [
                    new ProjectFileReference(
                        "file-1",
                        "folder-1",
                        UnsafeLabel,
                        ReferenceState.Included,
                        null,
                        ObservedAt),
                ],
            },
            "memory" => valid with
            {
                MemoryReferences =
                [
                    new ProjectMemoryReference(
                        "memory-1",
                        UnsafeLabel,
                        ReferenceState.Included,
                        null,
                        ObservedAt),
                ],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(referenceKind)),
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.ProjectFolder.ShouldBeNull();
        response.FileReferences.ShouldBeEmpty();
        response.MemoryReferences.ShouldBeEmpty();
        response.Excluded.ShouldBeEmpty();
        Should.NotThrow(() => NoPayloadLeakageAssertions.AssertNoLeakage(response));
    }

    [Fact]
    public async Task ExecuteAsync_ReferenceOverflow_IsRejectedBeforePerItemValidation()
    {
        ProjectFileReference[] files = Enumerable.Range(0, ProjectContextReadLimits.MaxReferences)
            .Select(index => new ProjectFileReference(
                $"file-{index:D4}",
                "folder-1",
                index == 0 ? "../../foreign-path" : "File",
                ReferenceState.Included,
                null,
                ObservedAt))
            .ToArray();
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            FileReferences = files,
            Lifecycle = (ProjectLifecycle)999,
            UpdatedAt = ObservedAt.AddMinutes(-1),
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail, serializeDetail: false).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Lifecycle.ShouldBe(ProjectLifecycle.Active);
        response.Snapshot.AsOf.ShouldBe(ProjectContextQueryTestFactory.ComputationTime);
        response.Snapshot.ProjectVersion.ShouldBe(0);
        response.FileReferences.ShouldBeEmpty();
        response.Snapshot.Components.ShouldContain(component =>
            component.Name == "FirstResponseAuthorization" && component.Included);
        response.Snapshot.Components.ShouldContain(component =>
            component.Name == "References"
            && !component.Included
            && component.Reason == "corruption-or-authorization-uncertain");
    }

    [Fact]
    public async Task ExecuteAsync_InvalidLinkedSourcePolicy_ReturnsMinimalUnavailableWithoutSerializationFailure()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            Setup = new ProjectSetup(
                [],
                [],
                [],
                [],
                new ConversationStartDefaults((LinkedSourcePolicy)999)),
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail, serializeDetail: false).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Setup.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_PreCreationReferenceTimestamp_ReturnsMinimalUnavailable()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            MemoryReferences =
            [
                new ProjectMemoryReference(
                    "memory-1",
                    "Memory",
                    ReferenceState.Included,
                    null,
                    ObservedAt.AddTicks(-1)),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.MemoryReferences.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_FileOutsideCurrentFolder_ReturnsMinimalUnavailable()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            FileReferences =
            [
                new ProjectFileReference(
                    "file-1",
                    "other-folder",
                    "File",
                    ReferenceState.Included,
                    null,
                    ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.FileReferences.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("sequence")]
    [InlineData("lifecycle")]
    [InlineData("timestamps")]
    [InlineData("included-folder-id")]
    public async Task ExecuteAsync_CorruptPersistedStructure_ReturnsMinimalUnavailable(string corruption)
    {
        ProjectDetailItem valid = Detail(hasFolder: true);
        ProjectDetailItem detail = corruption switch
        {
            "sequence" => valid with { Sequence = 0 },
            "lifecycle" => valid with { Lifecycle = (ProjectLifecycle)999 },
            "timestamps" => valid with { CreatedAt = ObservedAt.AddMinutes(1) },
            "included-folder-id" => valid with
            {
                ProjectFolder = new ProjectFolderReference(null, "Folder", ReferenceState.Included, null, ObservedAt),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Snapshot.ProjectVersion.ShouldBe(0);
        response.ProjectFolder.ShouldBeNull();
        response.Excluded.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_UnauthorizedFile_ReturnsMinimalUnavailable()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            FileReferences =
            [
                new ProjectFileReference("file-1", "folder-1", "contract", ReferenceState.Unauthorized, null, ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.FileReferences.ShouldBeEmpty();
        response.Excluded.ShouldBeEmpty();
        response.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.ContactAdministrator]);
    }

    [Fact]
    public async Task ExecuteAsync_PersistedMemory_IsIncluded()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            MemoryReferences =
            [
                new ProjectMemoryReference("memory-1", "Memory", ReferenceState.Included, null, ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        response.MemoryReferences.ShouldContain(item => item.ReferenceId == "memory-1" && item.ReferenceState == ReferenceState.Included);
    }

    [Fact]
    public async Task ExecuteAsync_DisclosureSafeOptionalOmission_ReturnsPartial()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            Setup = new ProjectSetup([], [], [], [ProjectContextSourceKind.Memory], null),
            MemoryReferences =
            [
                new ProjectMemoryReference("memory-1", "Memory", ReferenceState.Included, null, ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        response.MemoryReferences.ShouldBeEmpty();
        response.Excluded.ShouldContain(item =>
            item.ReferenceKind == "memory"
            && item.ReferenceId == "memory-1"
            && item.ReferenceState == ReferenceState.Excluded);
    }

    [Theory]
    [InlineData(ReferenceState.Pending, AdmissionRecoveryAction.PollTask)]
    [InlineData(ReferenceState.Stale, AdmissionRecoveryAction.RefreshContext)]
    [InlineData(ReferenceState.Unavailable, AdmissionRecoveryAction.RefreshContext)]
    [InlineData(ReferenceState.Archived, AdmissionRecoveryAction.SelectAlternative)]
    [InlineData(ReferenceState.Ambiguous, AdmissionRecoveryAction.SelectAlternative)]
    [InlineData(ReferenceState.Conflict, AdmissionRecoveryAction.ResolveNeedsAttention)]
    [InlineData(ReferenceState.InvalidReference, AdmissionRecoveryAction.ResolveNeedsAttention)]
    public async Task ExecuteAsync_DisclosureSafeOptionalOmission_MapsRecoveryAction(
        ReferenceState state,
        string expectedAction)
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            MemoryReferences =
            [
                new ProjectMemoryReference("memory-1", "Memory", state, null, ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        response.Snapshot.RecoveryActions.ShouldBe([expectedAction]);
    }

    [Fact]
    public async Task ExecuteAsync_MultipleOptionalOmissions_OrderAndDeduplicateRecoveryActions()
    {
        ProjectDetailItem detail = Detail(hasFolder: true) with
        {
            MemoryReferences =
            [
                new ProjectMemoryReference("memory-pending", "Pending", ReferenceState.Pending, null, ObservedAt),
                new ProjectMemoryReference("memory-stale", "Stale", ReferenceState.Stale, null, ObservedAt),
                new ProjectMemoryReference("memory-unavailable", "Unavailable", ReferenceState.Unavailable, null, ObservedAt),
                new ProjectMemoryReference("memory-archived", "Archived", ReferenceState.Archived, null, ObservedAt),
                new ProjectMemoryReference("memory-ambiguous", "Ambiguous", ReferenceState.Ambiguous, null, ObservedAt),
                new ProjectMemoryReference("memory-conflict", "Conflict", ReferenceState.Conflict, null, ObservedAt),
                new ProjectMemoryReference("memory-invalid", "Invalid", ReferenceState.InvalidReference, null, ObservedAt),
            ],
        };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Partial);
        response.Snapshot.RecoveryActions.ShouldBe(
        [
            AdmissionRecoveryAction.RefreshContext,
            AdmissionRecoveryAction.PollTask,
            AdmissionRecoveryAction.ResolveNeedsAttention,
            AdmissionRecoveryAction.SelectAlternative,
        ]);
    }

    [Fact]
    public async Task ExecuteAsync_ExactlyMaximumCandidates_ReturnsCompleteWithoutTruncation()
    {
        ProjectFileReference[] files = Enumerable.Range(0, ProjectContextReadLimits.MaxReferences - 1)
            .Select(index => new ProjectFileReference(
                $"file-{index:D4}",
                "folder-1",
                "File",
                ReferenceState.Included,
                null,
                ObservedAt))
            .ToArray();
        ProjectDetailItem detail = Detail(hasFolder: true) with { FileReferences = files };
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(detail, serializeDetail: false).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        response.FileReferences.Count.ShouldBe(ProjectContextReadLimits.MaxReferences - 1);
        response.Excluded.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ProductionDualPrincipalClaims_ReturnsComplete()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with
        {
            Scopes = ["projects.read", "projects.list"],
            Audience = ["hexalith-projects", "hexalith-eventstore"],
        };

        ProjectContextReadResponse response = Deserialize(await handler.ExecuteAsync(query, TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
    }

    [Fact]
    public async Task ExecuteAsync_AppHostRealmAudience_ReturnsComplete()
    {
        string audience = ReadProjectsUiRealmAudience();
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(
            Detail(hasFolder: true),
            callbackAudience: [audience]).ConfigureAwait(true);
        QueryEnvelope query = Query() with
        {
            Scopes = ["projects.read", "projects.list"],
            Audience = [audience],
        };

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(query, TestContext.Current.CancellationToken));

        audience.ShouldBe("hexalith-eventstore");
        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
    }

    [Fact]
    public async Task ExecuteAsync_MismatchedAudience_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with { Audience = ["other-audience"] };

        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_MalformedPayload_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with { Payload = "{not-json"u8.ToArray() };

        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_PostReadWatermarkMismatch_ReturnsSafeDenial()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                new AlternatingWatermarkTenantAccessStore(tenantStore),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_SameWatermarkOlderTenantTimestampWithNonRegressingAge_ReturnsSafeDenial()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                new OlderTimestampTenantAccessStore(tenantStore),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ExecuteAsync_EventStoreValidatorEvidenceChangesAcrossPasses_ReturnsSafeDenial(
        bool changeWatermark)
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions()),
            eventStoreAuthorizationValidator: new ChangingEventStoreAuthorizationValidator(changeWatermark)));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_PostReadReauthorizationDenied_ReturnsSafeDenial()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                new RevokingAfterReadTenantAccessStore(tenantStore),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_PostAuthorityStoreFault_ReturnsIdentityFreeUnavailableWithRetry()
    {
        ProjectDetailItem detail = Detail(hasFolder: true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new DetailThenThrowingReadModelStore(detail),
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Snapshot.ProjectVersion.ShouldBe(0);
        response.Setup.ShouldBeNull();
        response.ProjectFolder.ShouldBeNull();
        response.FileReferences.ShouldBeEmpty();
        response.MemoryReferences.ShouldBeEmpty();
        response.Excluded.ShouldBeEmpty();
        response.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.Retry]);
    }

    [Theory]
    [InlineData("sequence")]
    [InlineData("project-id")]
    [InlineData("lifecycle")]
    [InlineData("folder-payload")]
    [InlineData("setup-payload")]
    [InlineData("file-reference-payload")]
    [InlineData("reference-payload")]
    public async Task ExecuteAsync_ProjectAuthorityChangesDuringRead_ReturnsSafeDenial(string change)
    {
        ProjectDetailItem initial = Detail(hasFolder: true);
        ProjectDetailItem final = change switch
        {
            "sequence" => initial with { Sequence = initial.Sequence + 1 },
            "project-id" => initial with { ProjectId = "other-project" },
            "lifecycle" => initial with { Lifecycle = ProjectLifecycle.Archived },
            "folder-payload" => initial with
            {
                ProjectFolder = initial.ProjectFolder! with { DisplayName = "Changed folder" },
            },
            "setup-payload" => initial with
            {
                Setup = new ProjectSetup(["Changed goal"], [], [], [], null),
            },
            "file-reference-payload" => initial with
            {
                FileReferences =
                [
                    new ProjectFileReference(
                        "file-1",
                        "folder-1",
                        "File",
                        ReferenceState.Included,
                        null,
                        ObservedAt),
                ],
            },
            "reference-payload" => initial with
            {
                MemoryReferences =
                [
                    new ProjectMemoryReference(
                        "memory-1",
                        "Memory",
                        ReferenceState.Included,
                        null,
                        ObservedAt),
                ],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new SequencedProjectDetailReadModelStore(initial, final),
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_FinalPersistedHeaderIsCorrupt_ReturnsMinimalUnavailable()
    {
        ProjectDetailItem initial = Detail(hasFolder: true);
        ProjectDetailItem final = initial with
        {
            Setup = new ProjectSetup(
                Enumerable.Repeat("Goal", 17).ToArray(),
                [],
                [],
                [],
                null),
        };
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new SequencedProjectDetailReadModelStore(initial, final),
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        ProjectContextReadResponse response = Deserialize(
            await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Snapshot.AsOf.ShouldBe(ProjectContextQueryTestFactory.ComputationTime);
        response.Snapshot.ProjectVersion.ShouldBe(0);
        response.Setup.ShouldBeNull();
        response.ProjectFolder.ShouldBeNull();
        response.Excluded.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_MissingFolder_ReturnsUnavailable()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: false)).ConfigureAwait(true);

        ProjectContextReadResponse response = Deserialize(await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        response.Setup.ShouldBeNull();
        response.ProjectFolder.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_ArchivedProject_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(
            Detail(hasFolder: true) with { Lifecycle = ProjectLifecycle.Archived }).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_UnknownTenant_ReturnsSafeDenialWithoutReadingProjection()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                new InMemoryProjectTenantAccessProjectionStore(),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_TargetMismatch_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(
            Query(projectId: "other-project"),
            TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_ContradictoryAggregateAndEntityTargets_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with { EntityId = "other-project" };

        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_StaleTenant_ReturnsUnavailable()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        ProjectTenantAccessProjection projection = await tenantStore.GetAsync(TenantId, TestContext.Current.CancellationToken).ConfigureAwait(true)
            ?? throw new InvalidOperationException("tenant access");
        projection.LastEventTimestamp = ObservedAt;
        await tenantStore.SaveAsync(projection, TestContext.Current.CancellationToken).ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(tenantStore, new FixedUtcClock(ObservedAt.AddMinutes(10)), new TenantAccessOptions())));

        ProjectContextReadResponse response = Deserialize(await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken));

        response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
    }

    [Fact]
    public async Task ExecuteAsync_BlankAuthorizedProjectionWatermark_ReturnsSafeDenial()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        ProjectTenantAccessProjection projection = await tenantStore
            .GetAsync(TenantId, TestContext.Current.CancellationToken)
            .ConfigureAwait(true)
            ?? throw new InvalidOperationException("tenant access");
        projection.ProjectionWatermark = " ";
        await tenantStore.SaveAsync(projection, TestContext.Current.CancellationToken).ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                tenantStore,
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_ZeroWrite_DoesNotSaveReadModel()
    {
        InMemoryReadModelStore inner = new();
        await inner.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        CountingReadModelStore store = new(inner);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        _ = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        store.Saves.ShouldBe(0);
        store.TrySaves.ShouldBe(0);
    }

    [Fact]
    public async Task ExecuteAsync_StoreFaultBeforeProjectAuthority_ReturnsSafeDenial()
    {
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new ThrowingReadModelStore(),
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_StoreFaultAfterReauthorizationDenied_ReturnsSafeDenial()
    {
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new ThrowingReadModelStore(),
            new TenantAccessAuthorizer(
                new RevokingAfterReadTenantAccessStore(tenantStore),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_PostAuthorityStoreFaultAfterTenantWatermarkChanges_ReturnsSafeDenial()
    {
        InMemoryProjectTenantAccessProjectionStore tenantStore = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        var handler = new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            new DetailThenThrowingReadModelStore(Detail(hasFolder: true)),
            new TenantAccessAuthorizer(
                new AlternatingWatermarkTenantAccessStore(tenantStore),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions())));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_Cancellation_Propagates()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        using CancellationTokenSource cts = new();
        await cts.CancelAsync().ConfigureAwait(true);

        await Should.ThrowAsync<OperationCanceledException>(
            () => handler.ExecuteAsync(Query(), cts.Token));
    }

    [Fact]
    public async Task ExecuteAsync_MismatchedScopes_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with { Scopes = ["other.scope"] };

        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_ScopeAndAudienceCasingMismatch_ReturnsSafeDenial()
    {
        GetProjectContextQueryHandler handler = await CreateHandlerAsync(Detail(hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = Query() with
        {
            Scopes = ["Projects.Read"],
            Audience = ["Hexalith-Projects"],
        };

        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Theory]
    [InlineData("missing-scopes")]
    [InlineData("missing-audience")]
    [InlineData("missing-configured-audience")]
    [InlineData("custom-audience")]
    public async Task ExecuteAsync_RequiresReadScopeAndDeploymentAudience(string scenario)
    {
        string? expected = scenario == "missing-configured-audience" ? null : scenario == "custom-audience" ? "custom-projects" : "hexalith-eventstore";
        string[] audience = scenario == "custom-audience" ? ["hexalith-projects", "custom-projects"] : ["hexalith-projects", "hexalith-eventstore"];
        var handler = await CreateHandlerAsync(Detail(true), expectedAudience: expected, callbackAudience: audience,
            configurePrincipal: principal =>
            {
                if (scenario is "missing-scopes" or "missing-audience")
                {
                    var identity = (System.Security.Claims.ClaimsIdentity)principal.Identity!;
                    foreach (var claim in identity.FindAll(scenario == "missing-scopes" ? "scope" : "aud").ToArray()) identity.RemoveClaim(claim);
                }
            });
        QueryEnvelope query = Query() with { Scopes = scenario == "missing-scopes" ? null : Query().Scopes,
            Audience = scenario == "missing-audience" ? null : audience };
        QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);
        result.Success.ShouldBe(scenario == "custom-audience");
        if (!result.Success) { result.ErrorMessage.ShouldBe("safe-denial"); result.PayloadBytes.ShouldBeNull(); }
    }

    [Fact]
    public async Task ExecuteAsync_ContextPagingRefusesAnOtherwiseAuthorizedRead()
    {
        var handler = await CreateHandlerAsync(Detail(true));
        QueryResult result = await handler.ExecuteAsync(Query() with { Paging = new QueryPagingOptions(PageSize: 10, Cursor: "cursor") }, TestContext.Current.CancellationToken);
        result.Success.ShouldBeFalse(); result.ErrorMessage.ShouldBe(QueryAdapterFailureReason.InvalidEnvelope);
    }

    private static async Task<GetProjectContextQueryHandler> CreateHandlerAsync(
        ProjectDetailItem detail,
        bool serializeDetail = true,
        IReadOnlyList<string>? callbackAudience = null,
        Action<System.Security.Claims.ClaimsPrincipal>? configurePrincipal = null,
        string? expectedAudience = "hexalith-eventstore",
        IProjectConversationMembershipDirectory? membership = null)
    {
        IReadModelStore store;
        if (serializeDetail)
        {
            InMemoryReadModelStore serializingStore = new();
            await serializingStore.SaveAsync(
                ConversationStartSetupProjectionHandler.StoreName,
                ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
                detail,
                TestContext.Current.CancellationToken).ConfigureAwait(true);
            store = serializingStore;
        }
        else
        {
            store = new DirectProjectDetailReadModelStore(detail);
        }

        return new GetProjectContextQueryHandler(ProjectContextQueryTestFactory.Create(
            store,
            new TenantAccessAuthorizer(
                await SeedTenantAccessStoreAsync().ConfigureAwait(true),
                new FixedUtcClock(ObservedAt.AddMinutes(1)),
                new TenantAccessOptions()),
            callbackAudience, configurePrincipal: configurePrincipal, expectedAudience: expectedAudience, membership: membership));
    }

    private static string ReadProjectsUiRealmAudience()
    {
        string realmPath = Path.Combine(
            ProjectRoot(),
            "src",
            "Hexalith.Projects.AppHost",
            "KeycloakRealms",
            "hexalith-realm.json");
        using JsonDocument realm = JsonDocument.Parse(File.ReadAllText(realmPath));
        JsonElement projectsClient = realm.RootElement
            .GetProperty("clients")
            .EnumerateArray()
            .Single(static client => string.Equals(
                client.GetProperty("clientId").GetString(),
                "hexalith-projects-ui",
                StringComparison.Ordinal));
        return projectsClient
            .GetProperty("protocolMappers")
            .EnumerateArray()
            .Where(static mapper => string.Equals(
                mapper.GetProperty("protocolMapper").GetString(),
                "oidc-audience-mapper",
                StringComparison.Ordinal))
            .Select(static mapper => mapper
                .GetProperty("config")
                .GetProperty("included.client.audience")
                .GetString())
            .Single(static value => !string.IsNullOrWhiteSpace(value))!;
    }

    private static string ProjectRoot([System.Runtime.CompilerServices.CallerFilePath] string sourcePath = "")
    {
        foreach (string candidate in new[] { Path.GetDirectoryName(sourcePath)!, Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (DirectoryInfo? directory = new(candidate); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Hexalith.Projects.slnx")))
                {
                    return directory.FullName;
                }
            }
        }
        throw new DirectoryNotFoundException("Projects repository root was not found for the realm fixture.");
    }

    private static async Task<InMemoryProjectTenantAccessProjectionStore> SeedTenantAccessStoreAsync()
    {
        InMemoryProjectTenantAccessProjectionStore store = new();
        ProjectTenantAccessProjection projection = new()
        {
            TenantId = TenantId,
            Enabled = true,
            Watermark = 1,
            ProjectionWatermark = $"{TenantId}:1",
            LastEventTimestamp = ObservedAt,
        };
        projection.Principals["actor-1"] = new ProjectTenantPrincipalEvidence("actor-1", "TenantOwner");
        await store.SaveAsync(projection, TestContext.Current.CancellationToken).ConfigureAwait(true);
        return store;
    }

    private static QueryEnvelope Query(string projectId = ProjectId)
        => new(
            TenantId,
            ProjectsServerModule.DomainName,
            ProjectId,
            ProjectsServerModule.GetProjectContextQueryType,
            JsonSerializer.SerializeToUtf8Bytes(new GetProjectContextQuery(projectId) { ConversationId = "bound-conversation" }, JsonOptions),
            "corr-1",
            "actor-1")
        {
            OriginalActorId = "actor-1",
            AuthenticatedWorkloadId = "projects-callback",
            IsDelegated = true,
            DelegationId = "delegation-1",
            Scopes = ["projects.read", "projects.list"],
            Audience = ["hexalith-projects", "hexalith-eventstore"],
        };

    private static ProjectDetailItem Detail(bool hasFolder)
        => new(
            TenantId,
            ProjectId,
            "Project",
            null,
            null,
            Setup: null,
            hasFolder ? new ProjectFolderReference("folder-1", "Folder", ReferenceState.Included, null, ObservedAt) : null,
            [],
            [],
            ProjectLifecycle.Active,
            ObservedAt,
            ObservedAt,
            4);

    private static ProjectContextReadResponse Deserialize(QueryResult result)
    {
        result.Success.ShouldBeTrue();
        return JsonSerializer.Deserialize<ProjectContextReadResponse>(result.PayloadBytes!, JsonOptions)!;
    }

    private sealed class CountingReadModelStore(IReadModelStore inner) : IReadModelStore
    {
        public int Saves { get; private set; }

        public int TrySaves { get; private set; }

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
            where TValue : class
            => inner.GetAsync<TValue>(storeName, key, cancellationToken);

        public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
            where TValue : class
        {
            Saves++;
            return inner.SaveAsync(storeName, key, value, cancellationToken);
        }

        public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
            where TValue : class
        {
            TrySaves++;
            return inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
        }
    }

    private sealed class ThrowingReadModelStore : IReadModelStore
    {
        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
            where TValue : class
            => Task.FromException<ReadModelEntry<TValue>>(new InvalidOperationException("store-fault"));

        public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
            where TValue : class
            => Task.CompletedTask;

        public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
            where TValue : class
            => Task.FromResult(false);
    }

    private sealed class DirectProjectDetailReadModelStore(ProjectDetailItem detail) : IReadModelStore
    {
        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
            string storeName,
            string key,
            CancellationToken cancellationToken = default)
            where TValue : class
            => Task.FromResult(new ReadModelEntry<TValue>(detail as TValue, "direct"));

        public Task SaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");

        public Task<bool> TrySaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            string etag,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");
    }

    private sealed class DetailThenThrowingReadModelStore(ProjectDetailItem detail) : IReadModelStore
    {
        private int _reads;

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
            string storeName,
            string key,
            CancellationToken cancellationToken = default)
            where TValue : class
            => Interlocked.Increment(ref _reads) == 1
                ? Task.FromResult(new ReadModelEntry<TValue>(detail as TValue, "initial"))
                : Task.FromException<ReadModelEntry<TValue>>(new InvalidOperationException("store-fault"));

        public Task SaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");

        public Task<bool> TrySaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            string etag,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");
    }

    private sealed class SequencedProjectDetailReadModelStore(
        ProjectDetailItem initial,
        ProjectDetailItem final) : IReadModelStore
    {
        private int _reads;

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
            string storeName,
            string key,
            CancellationToken cancellationToken = default)
            where TValue : class
        {
            ProjectDetailItem detail = Interlocked.Increment(ref _reads) == 1 ? initial : final;
            return Task.FromResult(new ReadModelEntry<TValue>(detail as TValue, $"read-{_reads}"));
        }

        public Task SaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");

        public Task<bool> TrySaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            string etag,
            CancellationToken cancellationToken = default)
            where TValue : class
            => throw new InvalidOperationException("read-only test store");
    }

    private sealed class AlternatingWatermarkTenantAccessStore(InMemoryProjectTenantAccessProjectionStore inner)
        : IProjectTenantAccessProjectionStore
    {
        private int _reads;

        public async Task<ProjectTenantAccessProjection?> GetAsync(string tenantId, CancellationToken cancellationToken = default)
        {
            ProjectTenantAccessProjection? projection = await inner.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
            if (projection is null)
            {
                return null;
            }

            int read = Interlocked.Increment(ref _reads);
            projection.ProjectionWatermark = $"{projection.TenantId}:{read}";
            return projection;
        }

        public Task SaveAsync(ProjectTenantAccessProjection projection, CancellationToken cancellationToken = default)
            => inner.SaveAsync(projection, cancellationToken);
    }

    private sealed class OlderTimestampTenantAccessStore(InMemoryProjectTenantAccessProjectionStore inner)
        : IProjectTenantAccessProjectionStore
    {
        private int _reads;

        public async Task<ProjectTenantAccessProjection?> GetAsync(string tenantId, CancellationToken cancellationToken = default)
        {
            ProjectTenantAccessProjection? projection = await inner.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
            if (projection is null)
            {
                return null;
            }

            if (Interlocked.Increment(ref _reads) > 1)
            {
                projection.LastEventTimestamp = projection.LastEventTimestamp?.AddTicks(-1);
            }

            return projection;
        }

        public Task SaveAsync(ProjectTenantAccessProjection projection, CancellationToken cancellationToken = default)
            => inner.SaveAsync(projection, cancellationToken);
    }

    private sealed class ChangingEventStoreAuthorizationValidator(bool changeWatermark)
        : IProjectEventStoreAuthorizationValidator
    {
        private int _validations;

        public Task<EventStoreAuthorizationValidationResult> ValidateAsync(
            EventStoreAuthorizationValidationRequest request,
            CancellationToken cancellationToken)
        {
            int validation = Interlocked.Increment(ref _validations);
            string watermark = changeWatermark && validation > 1 ? "eventstore:2" : "eventstore:1";
            string freshnessClass = !changeWatermark && validation > 1 ? "bounded-stale" : "fresh";
            return Task.FromResult(new EventStoreAuthorizationValidationResult(
                EventStoreAuthorizationValidationStatus.Allowed,
                "allowed",
                watermark,
                freshnessClass,
                Retryable: false));
        }
    }

    private sealed class RevokingAfterReadTenantAccessStore(InMemoryProjectTenantAccessProjectionStore inner)
        : IProjectTenantAccessProjectionStore
    {
        private int _reads;

        public async Task<ProjectTenantAccessProjection?> GetAsync(string tenantId, CancellationToken cancellationToken = default)
        {
            ProjectTenantAccessProjection? projection = await inner.GetAsync(tenantId, cancellationToken).ConfigureAwait(false);
            if (projection is null)
            {
                return null;
            }

            if (Interlocked.Increment(ref _reads) > 1)
            {
                projection.Principals.Clear();
            }

            return projection;
        }

        public Task SaveAsync(ProjectTenantAccessProjection projection, CancellationToken cancellationToken = default)
            => inner.SaveAsync(projection, cancellationToken);
    }
}
