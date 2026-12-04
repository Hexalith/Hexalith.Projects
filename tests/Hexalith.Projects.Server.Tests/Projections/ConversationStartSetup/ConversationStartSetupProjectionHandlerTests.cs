// <copyright file="ConversationStartSetupProjectionHandlerTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Projections.ConversationStartSetup;

using System;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Discovery;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Identity;

using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Projections.ProjectReads;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Shouldly;

using Xunit;

/// <summary>Tests the named persisted Conversation-start projection handler.</summary>
public sealed class ConversationStartSetupProjectionHandlerTests
{
    private const string TenantId = "tenant-a";
    private const string ProjectId = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";
    private static readonly DateTimeOffset CreatedAt = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset UpdatedAt = new(2026, 9, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ProjectAsync_IncrementalSliceOverPriorPersistedState_FoldsOntoExistingItem()
    {
        InMemoryReadModelStore store = new();
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        ProjectDetailItem seed = new(
            TenantId,
            ProjectId,
            "Project",
            null,
            null,
            null,
            null,
            [],
            [],
            ProjectLifecycle.Active,
            CreatedAt,
            CreatedAt,
            1);
        await store.SaveAsync(ConversationStartSetupProjectionHandler.StoreName, key, seed, TestContext.Current.CancellationToken).ConfigureAwait(true);
        ConversationStartSetupProjectionHandler handler = new(store);

        ProjectSetup setup = new(["goal"], ["instruction"], [], [], null);
        var setupUpdated = new ProjectSetupUpdated(TenantId, ProjectId, setup, "actor-1", "corr-1", "task-1", "idem-1", "fp-1", UpdatedAt);
        ProjectionRequest request = new(
            TenantId,
            "projects",
            ProjectId,
            [EventDto(setupUpdated, sequenceNumber: 2)]);

        DomainProjectionHandlerResult result = await handler.ProjectAsync(request, "dispatch-1", TestContext.Current.CancellationToken);

        result.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        ProjectDetailItem? persisted = store.Snapshot<ProjectDetailItem>(ConversationStartSetupProjectionHandler.StoreName, key);
        persisted.ShouldNotBeNull();
        persisted.Name.ShouldBe("Project");
        persisted.CreatedAt.ShouldBe(CreatedAt);
        persisted.Setup.ShouldNotBeNull();
        persisted.Setup!.Goals.ShouldBe(["goal"]);
        persisted.Sequence.ShouldBe(2);
    }

    [Fact]
    public async Task ProjectAsync_MalformedEventPayload_ReturnsFailedInsteadOfThrowing()
    {
        InMemoryReadModelStore store = new();
        ConversationStartSetupProjectionHandler handler = new(store);
        ProjectionEventDto malformed = new(
            typeof(ProjectCreated).FullName!,
            [0x7B],
            "json",
            1,
            UpdatedAt,
            "corr-1");
        ProjectionRequest request = new(TenantId, "projects", ProjectId, [malformed]);

        DomainProjectionHandlerResult result = await handler.ProjectAsync(request, "dispatch-1", TestContext.Current.CancellationToken);

        result.Status.ShouldBe(ProjectionDispatchStatus.Failed);
        result.ReasonCode.ShouldBe("invalid-event-payload");
    }

    [Fact]
    [Trait("Story", "7.1")]
    public async Task ProjectAsync_PreCreationAbandonmentFencesSubsequentIncrementalProjectCreated()
    {
        InMemoryReadModelStore store = new();
        ConversationStartSetupProjectionHandler handler = new(store);
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);

        ProjectCreationAbandoned abandoned = new(
            TenantId,
            ProjectId,
            "fld-1",
            1,
            "caller_abandoned",
            "actor-1",
            "corr-1",
            "task-1",
            "idem-abn",
            "fp-abn",
            CreatedAt);
        DomainProjectionHandlerResult first = await handler.ProjectAsync(
            new ProjectionRequest(TenantId, "projects", ProjectId, [EventDto(abandoned, sequenceNumber: 1)]),
            "dispatch-abn",
            TestContext.Current.CancellationToken);
        first.Status.ShouldBe(ProjectionDispatchStatus.Completed);

        ProjectCreated lateCreated = new(
            TenantId,
            ProjectId,
            "Late Project",
            null,
            null,
            ProjectLifecycle.Active,
            "actor-1",
            "corr-2",
            "task-2",
            "idem-late",
            "fp-late",
            UpdatedAt);
        DomainProjectionHandlerResult second = await handler.ProjectAsync(
            new ProjectionRequest(TenantId, "projects", ProjectId, [EventDto(lateCreated, sequenceNumber: 2)]),
            "dispatch-late",
            TestContext.Current.CancellationToken);
        second.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        store.Snapshot<ProjectDetailItem>(ConversationStartSetupProjectionHandler.StoreName, key).ShouldBeNull();
    }

    [Fact]
    [Trait("Story", "7.1")]
    public async Task ProjectAsync_PostCreationAbandonmentFailsClosed()
    {
        InMemoryReadModelStore store = new();
        ConversationStartSetupProjectionHandler handler = new(store);
        ProjectCreated created = new(
            TenantId,
            ProjectId,
            "Created Project",
            null,
            null,
            ProjectLifecycle.Active,
            "actor-1",
            "corr-1",
            "task-1",
            "idem-1",
            "fp-1",
            CreatedAt);
        DomainProjectionHandlerResult createdRes = await handler.ProjectAsync(
            new ProjectionRequest(TenantId, "projects", ProjectId, [EventDto(created, sequenceNumber: 1)]),
            "dispatch-created",
            TestContext.Current.CancellationToken);
        createdRes.Status.ShouldBe(ProjectionDispatchStatus.Completed);

        ProjectCreationAbandoned postAbandoned = new(
            TenantId,
            ProjectId,
            "fld-1",
            1,
            "corrupt_post_create",
            "actor-1",
            "corr-2",
            "task-2",
            "idem-abn",
            "fp-abn",
            UpdatedAt);
        DomainProjectionHandlerResult failed = await handler.ProjectAsync(
            new ProjectionRequest(TenantId, "projects", ProjectId, [EventDto(postAbandoned, sequenceNumber: 2)]),
            "dispatch-abn",
            TestContext.Current.CancellationToken);
        failed.Status.ShouldBe(ProjectionDispatchStatus.Failed);
        failed.ReasonCode.ShouldBe("invalid-projection-state");
    }

    [Fact]
    public async Task OrdinaryProjectsMetadataKeepsOnlyProjectReadsInTheFullReplayInventory()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddProjectsServer().AddProjectsServerRuntimeInfrastructure();
        var store = new InMemoryReadModelStore();
        builder.Services.RemoveAll<IReadModelStore>();
        builder.Services.RemoveAll<IReadModelBatchStore>();
        builder.Services.AddSingleton<IReadModelStore>(store).AddSingleton<IReadModelBatchStore>(store);
        await using var provider = builder.Services.BuildServiceProvider();
        var installed = provider.GetServices<IAsyncDomainProjectionHandler>();
        var legacy = provider.GetServices<IDomainProjectionHandler>();
        var metadata = AdminOperationalIndexMetadata.Create(new DiscoveryResult([], []), ["projects"], [], installed,
            "projects", "v1", new(), ["projects"], legacy).Domains.Single();
        metadata.NamedProjectionTypes.ShouldBe(["conversation-start-setup", "project-reads"]);
        metadata.OrdinaryProjectionTypes.ShouldBe(["conversation-start-setup", "project-reads"]);
        metadata.FullReplayProjectionTypes.ShouldBe(["project-reads"]);
        metadata.SourceGuardCapabilities.ShouldBeNull();
        legacy.Single().ShouldBeOfType<ProjectProjectionHandler>();
    }

    [Fact]
    public async Task VerifiedSdkReplayPublishesTheExactSetupRowAndItsTerminalReceipt()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        AggregateIdentity identity = new(TenantId, "projects", ProjectId);
        var source = new ConversationStartSetupReplaySource(identity);
        const string route = ConversationStartSetupProjectionHandler.Route;
        const string storeName = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(TenantId, ProjectId);
        var enrollment = ConversationStartSetupProjectionHandler.CreateOwnerProofRegistration();
        ProjectionSourceGuardCapability capability = enrollment.Capability;
#if HEXALITH_SOURCE_FIXTURE
        enrollment = enrollment with
        {
            LegacyCoexistence = enrollment.LegacyCoexistence! with
            {
                NamedSiblings = new Dictionary<string, Type>(StringComparer.Ordinal) { ["project-reads"] = typeof(ProjectReadProjectionHandler) },
            },
        };
#else
        // The pinned SDK can prove publication in isolation, but cannot enroll the installed topology.
        enrollment = enrollment with { LegacyCoexistence = null };
#endif
        var handler = new ConversationStartSetupProjectionHandler(store, [enrollment]);
        var sibling = new ProjectReadProjectionHandler(store, store);
        var options = new DomainProjectionIdentityOptions { AppId = "projects", ServiceVersion = "v1" };
        var services = new ServiceCollection()
            .AddSingleton(Options.Create(options))
            .AddSingleton<IReadModelStore>(store)
            .AddSingleton<IReadModelBatchStore>(store)
            .AddSingleton<IReadModelOwnerProofStore>(store)
            .AddSingleton<IEventStoreGatewayClient>(source)
            .AddSingleton(enrollment)
            .AddSingleton<IAsyncDomainProjectionHandler>(handler)
            .AddSingleton<IAsyncDomainProjectionHandler>(sibling);
#if HEXALITH_SOURCE_FIXTURE
        services.AddSingleton<IDomainProjectionHandler, ProjectProjectionHandler>();
#endif
        await using var provider = services.BuildServiceProvider();
        ProjectionDispatchRoute[] routes = [new("projects", route) { SourceGuard = capability }, new("projects", "project-reads")];
        string fingerprint = ProjectionRouteCatalogFingerprint.Compute(options.AppId, options.ServiceVersion, routes);
        var catalog = new DomainProjectionCatalogRegistry();
        catalog.Register(fingerprint, routes);
        ProjectionEventDto created = EventDto(new ProjectCreated(TenantId, ProjectId, "Created Project", null, null,
            ProjectLifecycle.Active, "actor-1", "corr-1", "task-1", "idem-1", "fp-1", CreatedAt), 1)
            with { MessageId = "head-1", UserId = "actor-1", GlobalPosition = 101 };
        ProjectionEventDto updated = EventDto(new ProjectSetupUpdated(TenantId, ProjectId,
            new(["persisted goal"], [], [], [], null), "actor-1", "corr-2", "task-2", "idem-2", "fp-2", UpdatedAt), 2)
            with { MessageId = "head-2", UserId = "actor-1", GlobalPosition = 803 };
        source.Append(created);
        var initial = new ProjectionRequest(TenantId, "projects", ProjectId, [created]);
        (await handler.ProjectAsync(initial, "head-1", token)).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        var ownerRequest = new ProjectionOwnerProofRequest(TenantId, "projects", ProjectId, route, fingerprint);
        (await DomainProjectionOwnerProof.ReadAsync(provider, ownerRequest, catalog, token)).Proof.ShouldBeNull();
        string selectionKey = ConversationStartSetupProjectionHandler.SelectionKey(TenantId, ProjectId);
#if HEXALITH_SOURCE_FIXTURE
        // The SDK verifies this native cut, but the historical catalog did not select the owner capability.
        string compatibleFingerprint = ProjectionRouteCatalogFingerprint.Compute(options.AppId, options.ServiceVersion,
            [new("projects", route), new("projects", "project-reads")]);
        var compatibleReplay = new ProjectionRequest(TenantId, "projects", ProjectId, [created])
        {
            NativeSourceProof = source.Head,
            RebuildSourceHeadSequence = 1,
        };
        int readsBefore = source.Reads;
        var compatible = await DomainProjectionDispatcher.RebuildAsync(provider,
            new(compatibleReplay, [route], "legacy-rebuild-head-1", compatibleFingerprint), new(), options, token);
        compatible.Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Completed);
        source.Reads.ShouldBeGreaterThan(readsBefore);
        store.Snapshot<JsonObject>(storeName, key)![ConversationStartSetupProjectionRecord.PublicationBatch].ShouldBeNull();
        store.SnapshotRaw(storeName, selectionKey).ShouldBeNull();
#endif
        source.Append(updated);
#if HEXALITH_SOURCE_FIXTURE
        (await handler.ProjectAsync(new(TenantId, "projects", ProjectId, [updated]), "legacy-delivery", token))
            .Status.ShouldBe(ProjectionDispatchStatus.Completed);
        var advanced = store.Snapshot<ProjectDetailItem>(storeName, key).ShouldNotBeNull();
        advanced.Sequence.ShouldBe(2);
        advanced.Setup.ShouldNotBeNull().Goals.ShouldBe(["persisted goal"]);
#endif
        var grant = EventDto(new ProjectChatBotAuthorityGranted(TenantId, ProjectId, "actor-1", "project:open", "human", "test",
            "grant-1", UpdatedAt.AddMinutes(10), "actor-1", "corr-1", "task-1", "idem-3", "fp-3", UpdatedAt), 3)
            with { MessageId = "head-3", UserId = "actor-1", GlobalPosition = 905 };
        source.Append(grant);
        var replay = new ProjectionRequest(TenantId, "projects", ProjectId, [created, updated, grant])
        {
            NativeSourceProof = source.Head,
            RebuildSourceHeadSequence = 3,
        };

        // The ordinary producer already calculated its value and ETag when the guarded promotion wins.
        ProjectionDispatchResponse? published = null;
        store.ConcurrentWriteBeforeTrySave = () =>
        {
            store.ConcurrentWriteBeforeTrySave = null;
            published = DomainProjectionDispatcher.RebuildAsync(provider,
                new(replay, [route], "head-3", fingerprint), new(), options, token).GetAwaiter().GetResult();
        };
        (await handler.ProjectAsync(new(TenantId, "projects", ProjectId, [updated]), "in-flight-ordinary", token))
            .Status.ShouldBe(ProjectionDispatchStatus.Retryable);
        published.ShouldNotBeNull().Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Completed);
        var persisted = await store.GetCompactedAsync<JsonObject>(storeName, key, token);
        var detail = persisted.Value.ShouldNotBeNull().Deserialize<ProjectDetailItem>(JsonOptions).ShouldNotBeNull();
        detail.Setup.ShouldNotBeNull().Goals.ShouldBe(["persisted goal"]);
        detail.Sequence.ShouldBe(3);
        var persistedSelection = await store.GetCompactedAsync<ConversationStartSetupProjectionSelection>(storeName, selectionKey, token);
        var selected = ConversationStartSetupProjectionRecord.Read(persisted.Value, detail, persistedSelection.Value)!.Value;
        selected.Source.ShouldBe(source.Head);
        (await DomainProjectionOwnerProof.ReadAsync(provider, ownerRequest, catalog, token)).Proof.ShouldNotBeNull()
            .Selection.ShouldBe(selected.Owner);
        (await DomainProjectionOwnerProof.ReadAsync(provider, ownerRequest with { ProjectionName = "project-reads" }, catalog, token)).Proof.ShouldBeNull();
        byte[] before = store.SnapshotRaw(storeName, key)!;
        // A delayed ordinary delivery cannot replace the guarded owner selection or its ETag.
        (await handler.ProjectAsync(initial, "head-1", token)).Status.ShouldBe(ProjectionDispatchStatus.Retryable);
        store.SnapshotRaw(storeName, key).ShouldBe(before);
        (await store.GetAsync<ProjectDetailItem>(storeName, key, token)).ETag.ShouldBe(persisted.ETag);
    }

    private static ProjectionEventDto EventDto(IProjectEvent projectEvent, long sequenceNumber)
        => new(
            projectEvent.GetType().FullName!,
            JsonSerializer.SerializeToUtf8Bytes(projectEvent, projectEvent.GetType(), JsonOptions),
            "json",
            sequenceNumber,
            UpdatedAt,
            "corr-1");
}
