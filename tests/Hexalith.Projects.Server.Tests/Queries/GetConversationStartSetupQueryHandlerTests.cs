// <copyright file="GetConversationStartSetupQueryHandlerTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Queries;

using System;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Conversations;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Queries;

using Shouldly;

using Xunit;

/// <summary>Tests the supported Conversation-start DomainService query handler.</summary>
public sealed class GetConversationStartSetupQueryHandlerTests
{
    private const string TenantId = "tenant-a";
    private const string ProjectId = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";
    private static readonly DateTimeOffset ObservedAt = new(2026, 9, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ExecuteAsync_ActiveProject_ReturnsBoundedSetupAndCompleteSnapshot()
    {
        ProjectSetup setup = new(
            ["goal"],
            ["instruction"],
            [ProjectContextSourceKind.Conversation],
            [ProjectContextSourceKind.FileReference],
            new ConversationStartDefaults(LinkedSourcePolicy.AuthorizedReferences));
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, setup, hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeTrue();
        result.ProjectionType.ShouldBeNull();
        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(result.PayloadBytes!, JsonOptions)!;
        response.Setup!.Goals.ShouldBe(["goal"]);
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Complete);
        response.Snapshot.ProjectVersion.ShouldBe(4);
        response.Snapshot.AsOf.ShouldBe(ProjectContextQueryTestFactory.ComputationTime);
        response.Setup.ObservedAt.ShouldBe(response.Snapshot.AsOf);
        response.Setup.Freshness.ShouldBe(ProjectContextFreshness.Fresh);
        response.Snapshot.Components.Select(static component => component.Name).ShouldBe(
            ["Project", "Folder", "Setup", "FirstResponseAuthorization"]);
        response.Snapshot.RecoveryActions.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_OptionalContextOmission_PreservesPartialAdmission()
    {
        ProjectSetup setup = new(
            ["retain the current Project goal"],
            ["follow the current Project instruction"],
            [],
            [ProjectContextSourceKind.Memory],
            null);
        ProjectDetailItem detail = Detail(ProjectLifecycle.Active, setup, hasFolder: true) with
        {
            MemoryReferences =
            [
                new ProjectMemoryReference("memory-1", "Memory", ReferenceState.Included, null, ObservedAt),
            ],
        };
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(
            (await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken)).PayloadBytes!,
            JsonOptions)!;

        response.Setup.ShouldNotBeNull();
        response.Setup.Goals.ShouldBe(setup.Goals);
        response.Setup.UserInstructions.ShouldBe(setup.UserInstructions);
        response.Setup.ExcludedSourceKinds.ShouldBe([ProjectContextSourceKind.Memory]);
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Partial);
        response.Snapshot.Components.Select(static component => component.Name).ShouldBe(
            ["Project", "Folder", "Setup", "FirstResponseAuthorization", "References"]);
        response.Snapshot.Components[^1].ShouldBe(
            new ConversationStartComponent("References", true, EvidenceFreshnessState.Current, "setup-policy-filtered"));
        response.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.None]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TypedStartPolicyRequiresEachExactOwnerMembership(bool secondIsCurrent)
    {
        const string first = "first-native";
        const string second = "second-native";
        Story72ExactConversationMembership owner = new(TenantId, ProjectId, "actor-1",
            secondIsCurrent ? ["bound-conversation", first, second] : ["bound-conversation", first]);
        ProjectSetup setup = ProjectSetup.Empty with
        {
            Goals = ["Ready after checking required references"],
            ReferencePolicy =
            [
                new(ProjectContextSourceKind.Conversation, first, ProjectSetupReferenceDisposition.Required),
                new(ProjectContextSourceKind.Conversation, second, ProjectSetupReferenceDisposition.Required),
            ],
        };
        var handler = await CreateHandlerAsync(Detail(ProjectLifecycle.Active, setup, hasFolder: true), membership: owner);
        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);
        result.Success.ShouldBeTrue();
        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(result.PayloadBytes!, JsonOptions)!;
        response.Snapshot.ResponseState.ShouldBe(secondIsCurrent
            ? ConversationStartResponseState.Complete : ConversationStartResponseState.Unavailable);
        if (secondIsCurrent)
        {
            response.Setup.ShouldNotBeNull().Goals.ShouldBe(setup.Goals);
            response.Snapshot.Components[^1].Reason.ShouldBe("setup-policy-applied");
        }
        else
        {
            response.Setup.ShouldBeNull();
        }

        owner.CheckedIds.ShouldBe(["bound-conversation", "bound-conversation", first, second, "bound-conversation", "bound-conversation"]);
        string body = System.Text.Encoding.UTF8.GetString(result.PayloadBytes!);
        body.ShouldNotContain(first);
        body.ShouldNotContain(second);
        body.ShouldNotContain("referencePolicy");
    }

    [Fact]
    public async Task OptionalConfiguredConversationIsReportedOnlyAsAnAggregateOmission()
    {
        const string configuredId = "configured-optional-conversation";
        Story72ExactConversationMembership owner = new(TenantId, ProjectId, "actor-1", "bound-conversation");
        ProjectSetup setup = ProjectSetup.Empty with
        {
            ReferencePolicy = [new(ProjectContextSourceKind.Conversation, configuredId, ProjectSetupReferenceDisposition.Include)],
        };
        var handler = await CreateHandlerAsync(Detail(ProjectLifecycle.Active, setup, hasFolder: true), membership: owner);
        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);
        result.Success.ShouldBeTrue();
        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(result.PayloadBytes!, JsonOptions)!;
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Partial);
        response.Snapshot.Components.Single(component => component.Name == "References").Reason.ShouldBe("optional-omission");
        response.Snapshot.RecoveryActions.ShouldBe([AdmissionRecoveryAction.RefreshContext]);
        response.Setup.ShouldNotBeNull();
        System.Text.Encoding.UTF8.GetString(result.PayloadBytes!).ShouldNotContain(configuredId);
    }

    [Fact]
    public async Task ExecuteAsync_ArchivedProject_ReturnsSafeDenial()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Archived, ProjectSetup.Empty, hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_MissingFolder_ReturnsUnavailableWithoutSetup()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: false)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(result.PayloadBytes!, JsonOptions)!;
        response.Setup.ShouldBeNull();
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        response.Snapshot.RecoveryActions.ShouldContain("RefreshContext");
    }

    [Fact]
    public async Task ExecuteAsync_UnknownTenant_ReturnsSafeDenialWithoutReadingProjection()
    {
        InMemoryReadModelStore store = new();
        await store.SaveAsync(
            ConversationStartSetupProjectionHandler.StoreName,
            ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true),
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        TenantAccessAuthorizer tenantAccess = new(
            new InMemoryProjectTenantAccessProjectionStore(),
            new FixedUtcClock(ObservedAt.AddMinutes(1)),
            new TenantAccessOptions());
        var handler = new GetConversationStartSetupQueryHandler(
            ProjectContextQueryTestFactory.Create(store, tenantAccess));

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
    }

    [Fact]
    public async Task ExecuteAsync_MismatchedCallbackPrincipal_ReturnsSafeDenial()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(
            Query() with
            {
                OriginalActorId = "other-actor"
            },
            TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_ContradictoryAggregateAndEntityTargets_ReturnsSafeDenial()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true)).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(
            Query() with
            {
                EntityId = "other-project"
            },
            TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_MismatchedPersistedIdentity_ReturnsSafeDenial()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true) with
            {
                ProjectId = "other-project"
            }).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
    }

    [Fact]
    public async Task ExecuteAsync_InvalidPersistedDetail_ReturnsMinimalUnavailable()
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true) with
            {
                Sequence = 0
            }, publish: false).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeTrue();
        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(result.PayloadBytes!, JsonOptions)!;
        response.Setup.ShouldBeNull();
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        response.Snapshot.ProjectVersion.ShouldBe(0);
    }

    [Theory]
    [InlineData("actor")]
    [InlineData("user")]
    [InlineData("tenant")]
    [InlineData("workload")]
    [InlineData("delegated")]
    [InlineData("delegation")]
    [InlineData("scope")]
    [InlineData("audience")]
    public async Task ExecuteAsync_ChangedImmutableAuthorityReturnsSafeDenial(string field)
    {
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true)).ConfigureAwait(true);
        QueryEnvelope query = field switch
        {
            "actor" => Query() with { OriginalActorId = "foreign" },
            "user" => Query() with { UserId = "foreign" },
            "tenant" => Query() with { TenantId = "foreign" },
            "workload" => Query() with { AuthenticatedWorkloadId = "foreign" },
            "delegated" => Query() with { IsDelegated = false },
            "delegation" => Query() with { DelegationId = "foreign" },
            "scope" => Query() with { Scopes = ["projects.list"] },
            _ => Query() with { Audience = ["foreign"] },
        };

        QueryResult denied = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);
        QueryResult allowed = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        allowed.Success.ShouldBeTrue();
        denied.Success.ShouldBeFalse();
        denied.ErrorMessage.ShouldBe("safe-denial");
        denied.PayloadBytes.ShouldBeNull();
    }

    [Theory]
    [InlineData(ReferenceState.Pending, "PollTask")]
    [InlineData(ReferenceState.Stale, "RefreshContext")]
    [InlineData(ReferenceState.Unavailable, "RefreshContext")]
    [InlineData(ReferenceState.Archived, "SelectAlternative")]
    [InlineData(ReferenceState.Ambiguous, "SelectAlternative")]
    [InlineData(ReferenceState.Excluded, "ContactAdministrator")]
    [InlineData(ReferenceState.Unauthorized, "ContactAdministrator")]
    [InlineData(ReferenceState.TenantMismatch, "ContactAdministrator")]
    [InlineData(ReferenceState.Conflict, "ContactAdministrator")]
    [InlineData(ReferenceState.InvalidReference, "ContactAdministrator")]
    public async Task ExecuteAsync_FolderStateHasSpecificSafeRecovery(ReferenceState state, string recovery)
    {
        ProjectDetailItem detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true);
        detail = detail with
        {
            ProjectFolder = detail.ProjectFolder! with
            {
                ReferenceState = state,
                DisplayName = "Protected Folder Canary",
                ReasonCode = "protected_folder_reason_canary",
            },
        };
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(detail).ConfigureAwait(true);

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);
        result.Success.ShouldBeTrue();
        ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(
            result.PayloadBytes!, JsonOptions)!;

        response.Setup.ShouldBeNull();
        response.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        response.Snapshot.RecoveryActions.ShouldBe([recovery]);
        response.Snapshot.Components.Select(static component => component.Name).ShouldBe(
            ["Project", "Folder", "Setup", "FirstResponseAuthorization"]);
        response.Snapshot.Components.Single(static component => component.Name == "Folder").ShouldBe(
            new ConversationStartComponent("Folder", false, EvidenceFreshnessState.Unavailable, "missing"));
        string body = System.Text.Encoding.UTF8.GetString(result.PayloadBytes!);
        body.ShouldNotContain("folder-1");
        body.ShouldNotContain("Protected Folder Canary");
        body.ShouldNotContain("protected_folder_reason_canary");
    }

    [Theory]
    [InlineData("complete")]
    [InlineData("unavailable")]
    [InlineData("archived")]
    [InlineData("foreign-tenant")]
    [InlineData("wrong-workload")]
    public async Task ExecuteAsync_PreservesPersistedBytesETagsAndKeyCount(string outcome)
    {
        InMemoryReadModelStore store = new();
        InMemoryProjectTenantAccessProjectionStore tenants = await SeedTenantAccessStoreAsync().ConfigureAwait(true);
        ProjectDetailItem detail = Detail(
            outcome == "archived" ? ProjectLifecycle.Archived : ProjectLifecycle.Active,
            ProjectSetup.Empty,
            hasFolder: outcome != "unavailable");
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(detail, store, tenants: tenants).ConfigureAwait(true);
        const string StoreName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        string sentinelKey = ConversationStartSetupProjectionHandler.Key("foreign-tenant", ProjectId);
        await store.SaveAsync(StoreName, sentinelKey, detail with
        {
            TenantId = "foreign-tenant"
        },
            TestContext.Current.CancellationToken).ConfigureAwait(true);
        byte[] before = store.SnapshotRaw(StoreName, key)!;
        byte[] sentinelBefore = store.SnapshotRaw(StoreName, sentinelKey)!;
        string? etag = (await store.GetAsync<ProjectDetailItem>(StoreName, key,
            TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag;
        string? sentinelETag = (await store.GetAsync<ProjectDetailItem>(StoreName, sentinelKey,
            TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag;
        int count = store.Count;
        string tenantBefore = JsonSerializer.Serialize(
            await tenants.GetAsync(TenantId, TestContext.Current.CancellationToken).ConfigureAwait(true), JsonOptions);
        QueryEnvelope query = outcome switch
        {
            "foreign-tenant" => Query() with { TenantId = "foreign-tenant" },
            "wrong-workload" => Query() with { AuthenticatedWorkloadId = "foreign-workload" },
            _ => Query(),
        };

        for (int attempt = 0; attempt < 2; attempt++)
        {
            QueryResult result = await handler.ExecuteAsync(query, TestContext.Current.CancellationToken);
            if (outcome is "complete" or "unavailable")
            {
                result.Success.ShouldBeTrue();
                ConversationStartSetupResponse response = JsonSerializer.Deserialize<ConversationStartSetupResponse>(
                    result.PayloadBytes!, JsonOptions)!;
                response.Snapshot.ResponseState.ShouldBe(outcome == "complete"
                    ? ConversationStartResponseState.Complete : ConversationStartResponseState.Unavailable);
            }
            else
            {
                result.Success.ShouldBeFalse();
                result.ErrorMessage.ShouldBe("safe-denial");
                result.PayloadBytes.ShouldBeNull();
            }

            store.Count.ShouldBe(count);
            JsonSerializer.Serialize(await tenants.GetAsync(TenantId,
                TestContext.Current.CancellationToken).ConfigureAwait(true), JsonOptions).ShouldBe(tenantBefore);
            store.SnapshotRaw(StoreName, key).ShouldBe(before);
            store.SnapshotRaw(StoreName, sentinelKey).ShouldBe(sentinelBefore);
            (await store.GetAsync<ProjectDetailItem>(StoreName, key,
                TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag.ShouldBe(etag);
            (await store.GetAsync<ProjectDetailItem>(StoreName, sentinelKey,
                TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag.ShouldBe(sentinelETag);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_MissingPrimaryReadPermissionCannotBeFilledBySupplementaryIdentity(bool supplementary)
    {
        InMemoryReadModelStore store = new();
        AdvisoryGuardedReadStore guarded = new(store);
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true), store,
            readModelStore: guarded,
            configurePrincipal: principal =>
            {
                ClaimsIdentity primary = (ClaimsIdentity)principal.Identity!;
                foreach (Claim claim in primary.FindAll("eventstore:permission").ToArray())
                    primary.RemoveClaim(claim);
                if (supplementary)
                    principal.AddIdentity(new ClaimsIdentity([new Claim("eventstore:permission", "projects:read")]));
            }).ConfigureAwait(true);
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        byte[] before = store.SnapshotRaw(ConversationStartSetupProjectionHandler.StoreName, key)!;

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
        guarded.Reads.ShouldBeEmpty();
        store.SnapshotRaw(ConversationStartSetupProjectionHandler.StoreName, key).ShouldBe(before);
    }

    [Fact]
    public async Task ExecuteAsync_FinalAuthorityRevocationDeniesWithoutPersisting()
    {
        int calls = 0;
        ProjectReadTestAuthorization validator = new()
        {
            Decision = request =>
            {
                request.ActionToken.ShouldBe("projects:read");
                request.ProjectId.ShouldBe(ProjectId);
                request.TenantId.ShouldBe(TenantId);
                request.PrincipalId.ShouldBe("actor-1");
                return ++calls == 1
                    ? EventStoreAuthorizationValidationResult.Allowed("stable")
                    : EventStoreAuthorizationValidationResult.Denied();
            },
        };
        InMemoryReadModelStore store = new();
        GetConversationStartSetupQueryHandler handler = await CreateHandlerAsync(
            Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true), store,
            validator: validator).ConfigureAwait(true);
        const string StoreName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        byte[] before = store.SnapshotRaw(StoreName, key)!;
        string? etag = (await store.GetAsync<ProjectDetailItem>(StoreName, key,
            TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag;
        int count = store.Count;

        QueryResult result = await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken);

        calls.ShouldBe(2);
        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe("safe-denial");
        result.PayloadBytes.ShouldBeNull();
        store.Count.ShouldBe(count);
        store.SnapshotRaw(StoreName, key).ShouldBe(before);
        (await store.GetAsync<ProjectDetailItem>(StoreName, key,
            TestContext.Current.CancellationToken).ConfigureAwait(true)).ETag.ShouldBe(etag);
    }

    [Theory]
    [InlineData("legacy-row")]
    [InlineData("lag")]
    [InlineData("rebuilding")]
    [InlineData("denied")]
    [InlineData("receipt-mismatch")]
    [InlineData("generation-mismatch")]
    [InlineData("head-mismatch")]
    public async Task FreshTenantDoesNotAdmitUnprovenSetupAndRecoveryIsReadOnly(string scenario)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store) { Scenario = scenario };
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["protected setup"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, proofs: proof, publish: scenario != "legacy-row");
        const string storeName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        byte[] before = store.SnapshotRaw(storeName, key)!;
        string? etag = (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag;
        int count = store.Count;

        QueryResult result = await handler.ExecuteAsync(Query(), token);
        result.Success.ShouldBeTrue();
        var unavailable = result.GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        unavailable.Setup.ShouldBeNull();
        unavailable.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        unavailable.Snapshot.Components.Single(item => item.Name == "Setup").Included.ShouldBeFalse();
        result.GetPayload().GetRawText().ShouldNotContain("protected setup");
        store.SnapshotRaw(storeName, key).ShouldBe(before);
        (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag.ShouldBe(etag);
        store.Count.ShouldBe(count);

        if (scenario == "legacy-row")
        {
            proof.Inspections.ShouldBe(0);
            await proof.PublishAsync(detail, token);
        }
        proof.Scenario = "current";
        byte[] recovered = store.SnapshotRaw(storeName, key)!;
        string? recoveredETag = (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag;
        count = store.Count;
        var read = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        read.Setup.ShouldNotBeNull().Goals.ShouldBe(["protected setup"]);
        read.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Complete);
        store.SnapshotRaw(storeName, key).ShouldBe(recovered);
        (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag.ShouldBe(recoveredETag);
        store.Count.ShouldBe(count);
    }

    [Fact]
    public async Task RewrittenIdenticalRowDuringOwnerObservationIsNotTheAuthorizedRow()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store);
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["protected setup"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, proofs: proof);
        const string storeName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        var row = await store.GetAsync<System.Text.Json.Nodes.JsonObject>(storeName, key, token);
        proof.OnInspection = () => store.SaveAsync(storeName, key, row.Value!, token);
        var result = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag.ShouldNotBe(row.ETag);
    }

    [Theory]
    [InlineData("detail-content")]
    [InlineData("detail-batch")]
    [InlineData("selection-etag")]
    public async Task SameSequenceCannotSubstituteEitherMemberOfTheSelectedPublication(string changed)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store);
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["original"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, proofs: proof);
        const string storeName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        string selectionKey = ConversationStartSetupProjectionHandler.SelectionKey(TenantId, ProjectId);
        if (changed == "selection-etag")
        {
            var selection = await store.GetCompactedAsync<ConversationStartSetupProjectionSelection>(storeName, selectionKey, token);
            proof.OnInspection = () => store.SaveAsync(storeName, selectionKey, selection.Value!, token);
        }
        else
        {
            var row = await store.GetCompactedAsync<System.Text.Json.Nodes.JsonObject>(storeName, key, token);
            if (changed == "detail-content") row.Value!["setup"]!["goals"]![0] = "replacement";
            else row.Value![ConversationStartSetupProjectionRecord.PublicationBatch] = "different-batch";
            await store.SaveAsync(storeName, key, row.Value!, token);
        }

        var result = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        proof.Inspections.ShouldBe(changed == "selection-etag" ? 1 : 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MembershipAndSourceMustBothRemainCurrentAcrossOwnerInspection(bool revokeMembership)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store);
        bool member = true;
        int checks = 0;
        var membership = new CurrentProjectConversationMembership(asyncDecision: () =>
        {
            checks++;
            if (checks == 2 && !revokeMembership) proof.Scenario = "lag";
            return Task.FromResult(member);
        });
        proof.OnInspection = () =>
        {
            if (revokeMembership) member = false;
            return Task.CompletedTask;
        };
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["protected setup"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, membership: membership, proofs: proof);
        var result = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        checks.ShouldBe(2);
        proof.Inspections.ShouldBe(revokeMembership ? 1 : 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HeadAdvanceDuringFinalProjectAuthOrRevocationDuringSecondProofWithholdsSetup(bool advanceHead)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store);
        int authorizations = 0;
        bool member = true;
        var membership = new CurrentProjectConversationMembership(asyncDecision: () => Task.FromResult(member));
        var validator = new ProjectReadTestAuthorization
        {
            Decision = _ =>
            {
                if (++authorizations == 3 && advanceHead) proof.Scenario = "lag";
                return EventStoreAuthorizationValidationResult.Allowed("current-project-authority");
            },
        };
        proof.OnInspection = () =>
        {
            if (proof.Inspections == 2 && !advanceHead) member = false;
            return Task.CompletedTask;
        };
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["protected setup"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, validator: validator, membership: membership, proofs: proof);
        const string name = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        var before = store.SnapshotRaw(name, key);
        var row = await store.GetAsync<ProjectDetailItem>(name, key, token);
        var result = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        result.Setup.ShouldBeNull();
        authorizations.ShouldBe(3);
        proof.Inspections.ShouldBe(2);
        store.SnapshotRaw(name, key).ShouldBe(before);
        (await store.GetAsync<ProjectDetailItem>(name, key, token)).ETag.ShouldBe(row.ETag);
    }

    [Fact]
    public async Task CurrentEmptyRowStillAdmitsConversationStart()
    {
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty, hasFolder: true) with { Setup = null };
        var handler = await CreateHandlerAsync(detail);
        var result = (await handler.ExecuteAsync(Query(), TestContext.Current.CancellationToken)).GetPayload()
            .Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Complete);
        var currentEmpty = result.Setup.ShouldNotBeNull();
        currentEmpty.Freshness.ShouldBe(ProjectContextFreshness.Fresh);
        currentEmpty.Goals.ShouldBeEmpty();
        currentEmpty.UserInstructions.ShouldBeEmpty();
    }

    [Fact]
    public async Task LegalSetupLargerThanProofBudgetUsesItsCompactSelection()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string[] goals = Enumerable.Range(0, 16).Select(index => $"Goal {index:D2} " + new string('a', 500)).ToArray();
        string[] instructions = Enumerable.Range(0, 16).Select(index => $"Rule {index:D2} " + new string('b', 500)).ToArray();
        InMemoryReadModelStore store = new();
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = goals, UserInstructions = instructions }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store);
        const string storeName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        string selectionKey = ConversationStartSetupProjectionHandler.SelectionKey(TenantId, ProjectId);
        store.SnapshotRaw(storeName, key)!.Length.ShouldBeGreaterThan(16_384);
        store.SnapshotRaw(storeName, selectionKey)!.Length.ShouldBeLessThan(2_048);
        var result = (await handler.ExecuteAsync(Query(), token)).GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Complete);
        result.Setup.ShouldNotBeNull().Goals.ShouldBe(goals);
    }

    [Fact]
    public async Task TerminalProjectEvidenceDoesNotOverrideStaleTenantAuthority()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        var proof = new ConversationStartSetupProofFixture(store);
        var tenants = await SeedTenantAccessStoreAsync();
        var tenant = (await tenants.GetAsync(TenantId, token)).ShouldNotBeNull();
        tenant.LastEventTimestamp = ObservedAt.AddMinutes(-10);
        await tenants.SaveAsync(tenant, token);
        var detail = Detail(ProjectLifecycle.Active, ProjectSetup.Empty with { Goals = ["current Project"] }, hasFolder: true);
        var handler = await CreateHandlerAsync(detail, store, tenants: tenants, proofs: proof);
        var response = await handler.ExecuteAsync(Query(), token);
        response.Success.ShouldBeTrue();
        var unavailable = response.GetPayload().Deserialize<ConversationStartSetupResponse>(JsonOptions).ShouldNotBeNull();
        unavailable.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
        unavailable.Setup.ShouldBeNull();
        proof.Inspections.ShouldBe(0);
    }

    private static async Task<GetConversationStartSetupQueryHandler> CreateHandlerAsync(
        ProjectDetailItem detail,
        InMemoryReadModelStore? store = null,
        InMemoryProjectTenantAccessProjectionStore? tenants = null,
        IProjectEventStoreAuthorizationValidator? validator = null,
        Action<ClaimsPrincipal>? configurePrincipal = null,
        IReadModelStore? readModelStore = null,
        IProjectConversationMembershipDirectory? membership = null,
        ConversationStartSetupProofFixture? proofs = null,
        bool publish = true)
    {
        store ??= new();
        proofs ??= new(store);
        if (publish)
        {
            await proofs.PublishAsync(detail, TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        else
        {
            await store.SaveAsync(
                ConversationStartSetupProjectionHandler.StoreName,
                ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId),
                detail,
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        }
        TenantAccessAuthorizer tenantAccess = new(
            tenants ?? await SeedTenantAccessStoreAsync().ConfigureAwait(true),
            new FixedUtcClock(ObservedAt.AddMinutes(1)),
            new TenantAccessOptions());
        return new GetConversationStartSetupQueryHandler(
            ProjectContextQueryTestFactory.Create(readModelStore ?? store, tenantAccess,
                eventStoreAuthorizationValidator: validator, configurePrincipal: configurePrincipal, membership: membership, setupProofs: proofs));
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

    private static QueryEnvelope Query()
        => new(TenantId, ProjectsServerModule.DomainName, ProjectId, ProjectsServerModule.GetConversationStartSetupQueryType, "{\"conversationId\":\"bound-conversation\"}"u8.ToArray(), "corr-1", "actor-1")
        {
            OriginalActorId = "actor-1",
            AuthenticatedWorkloadId = "projects-callback",
            IsDelegated = true,
            DelegationId = "delegation-1",
            Scopes = ["projects.read", "projects.list"],
            Audience = ["hexalith-projects", "hexalith-eventstore"],
        };

    private static ProjectDetailItem Detail(ProjectLifecycle lifecycle, ProjectSetup setup, bool hasFolder)
        => new(
            TenantId,
            ProjectId,
            "Project",
            null,
            null,
            setup,
            hasFolder ? new ProjectFolderReference("folder-1", "Folder", ReferenceState.Included, null, ObservedAt) : null,
            [],
            [],
            lifecycle,
            ObservedAt,
            ObservedAt,
            4);
}
