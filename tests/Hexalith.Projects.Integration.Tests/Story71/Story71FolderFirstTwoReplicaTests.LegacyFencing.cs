// <copyright file="Story71FolderFirstTwoReplicaTests.LegacyFencing.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story71;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Projections.TenantAccess;
using Hexalith.Projects.SdkWriter.Admission;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Claims;
using Hexalith.Projects.SdkWriter.Composition;
using Hexalith.Projects.SdkWriter.Storage;
using Hexalith.Projects.SdkWriter.Workflow;
using Hexalith.Projects.Server;
using Hexalith.Projects.Server.Authentication;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Queries;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Shouldly;

using Xunit;

public sealed partial class Story71FolderFirstTwoReplicaTests
{
    [Fact]
    [Trait("Story", "7.1")]
    public async Task LegacyReconstructionFencesIncumbentsAndAmbiguousHistoryAcrossReplicas()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        string tenant = $"tenant-legacy-{Guid.NewGuid():N}"[..27];
        const string actor = "legacy-actor";
        const string incumbent = "01HZ9K8YQ3W6V2N4R7T5P0X1A1";
        const string conflictA = "01HZ9K8YQ3W6V2N4R7T5P0X1A2";
        const string conflictB = "01HZ9K8YQ3W6V2N4R7T5P0X1A3";
        const string incomplete = "01HZ9K8YQ3W6V2N4R7T5P0X1A4";
        const string staleHolder = "01HZ9K8YQ3W6V2N4R7T5P0X1A5";
        const string occupiedFolder = "fld-legacy-incumbent";
        const string conflictingFolder = "fld-legacy-conflict";
        const string incompleteFolder = "fld-legacy-incomplete";
        const string freeFolder = "fld-legacy-free";
        const string staleFolder = "fld-legacy-stale";
        const string staleHolderFolder = "fld-legacy-stale-holder";
        string[] knownFolders = [occupiedFolder, conflictingFolder, incompleteFolder, freeFolder, staleFolder, staleHolderFolder];
        string[] quarantinedProjects = [conflictA, conflictB, incomplete, staleHolder];
        Dictionary<string, (long Version, string? IncompleteFolderId)> inventory = new(StringComparer.Ordinal)
        {
            [incumbent] = (3, null),
            [conflictA] = (2, null),
            [conflictB] = (2, null),
            [incomplete] = (2, incompleteFolder),
            [staleHolder] = (2, null),
        };

        SharedClock clock = new(BaseTime);
        MutableProjectCreationAuthorityChecker authority = new();
        DaprReadModelStore storeA = fixture.ReplicaAStore;
        DaprReadModelStore storeB = fixture.ReplicaBStore;
        ReadModelBackedEventStore eventStore = new(storeA, DockerDaprRedisTwoReplicaFixture.StoreName, clock);
        FoldersAggregateProvisioningClient foldersA = new(storeA, DockerDaprRedisTwoReplicaFixture.StoreName, clock);
        FoldersAggregateProvisioningClient foldersB = new(storeB, DockerDaprRedisTwoReplicaFixture.StoreName, clock);
        foreach (string folderId in knownFolders)
        {
            await foldersA.RegisterSuppliedFolderAsync(new SuppliedFolderRecord(tenant, folderId, "Legacy Folder", actor), ct);
        }

        FolderFirstProjectCreationWorkflow replicaA = BuildWorkflow(storeA, foldersA, authority, clock, new(), requiresLegacyReconstruction: true);
        FolderFirstProjectCreationWorkflow replicaB = BuildWorkflow(storeB, foldersB, authority, clock, new(), requiresLegacyReconstruction: true);

        async Task SeedLegacyHistoryAsync(string projectId, string? folderId)
        {
            ProjectCreated created = new(tenant, projectId, "Legacy Project", "Private legacy details", null,
                ProjectLifecycle.Active, actor, "legacy-seed", "legacy-task", "legacy-create", "legacy-sha", BaseTime);
            List<IEventPayload> legacyEvents = [created];
            if (folderId is not null)
            {
                legacyEvents.Add(new ProjectFolderSet(tenant, projectId, folderId, new("Legacy Folder"), actor, "legacy-seed",
                    "legacy-task", "legacy-set-folder", "legacy-sha", BaseTime));
            }

            if (projectId == incumbent)
            {
                legacyEvents.Add(new ProjectCreationRejected(tenant, ReferenceState.Conflict, ProjectId: new(projectId)));
            }

            (await eventStore.TryAppendAsync(tenant, ProjectSdkAggregate.DomainName, projectId, 0,
                legacyEvents, actor, "legacy-seed", "legacy-seed", ct).ConfigureAwait(false)).Succeeded.ShouldBeTrue();
        }

        await SeedLegacyHistoryAsync(incumbent, occupiedFolder);
        await SeedLegacyHistoryAsync(conflictA, conflictingFolder);
        await SeedLegacyHistoryAsync(conflictB, conflictingFolder);
        await SeedLegacyHistoryAsync(incomplete, null);
        await SeedLegacyHistoryAsync(staleHolder, staleHolderFolder);
        (await eventStore.TryAppendAsync(tenant, ProjectFolderClaimAggregate.DomainName, staleFolder, 0,
            [new ProjectFolderClaimAcquired(tenant, staleFolder, staleHolder, 1, "stale-task", "stale-task/step/2",
                actor, "legacy-seed", "stale-receipt", BaseTime)],
            actor, "legacy-seed", "stale-claim", ct)).Succeeded.ShouldBeTrue();
        Dictionary<string, string> historyEtags = new(StringComparer.Ordinal);
        foreach (string projectId in inventory.Keys)
        {
            (await replicaA.ProjectToSupportedReadModelAsync(tenant, projectId, "legacy-seed", ct)).ShouldBeTrue();
            ProjectReadModel readModel = (await storeA.GetAsync<ProjectReadModel>(DockerDaprRedisTwoReplicaFixture.StoreName,
                ProjectReadModelKeys.Detail(tenant, projectId), ct)).Value.ShouldNotBeNull();
            // The normal Context query reads an independent projection that remains readable beneath the test-host fence.
            await storeA.SaveAsync(DockerDaprRedisTwoReplicaFixture.StoreName,
                ConversationStartSetupProjectionHandler.Key(tenant, projectId), readModel.Detail.ShouldNotBeNull(), ct);
            historyEtags[projectId] = (await storeA.GetAsync<StoredEventStream>(DockerDaprRedisTwoReplicaFixture.StoreName,
                ReadModelBackedEventStore.StreamKey(tenant, ProjectSdkAggregate.DomainName, projectId), ct)).ETag.ShouldNotBeNull();
        }

        HttpContextAccessor accessor = LegacyContextAccessor(tenant, actor);
        using ServiceProvider hostB = await BuildLegacyContextHostAsync(
            storeB, replicaB, clock, accessor, tenant, actor, inventory.Keys.ToHashSet(StringComparer.Ordinal), ct);
        GetProjectContextQueryHandler normalContext = hostB.GetRequiredService<GetProjectContextQueryHandler>();
        IDomainQueryHandler fencedContext = hostB.GetRequiredService<IDomainQueryHandler>();
        (await ReadContextAsync(normalContext, tenant, actor, conflictA, ct)).Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);

        ProjectCreationRequest CreateFor(string folderId)
            => new(tenant, actor, ProjectCreationCallerClass.ProjectUser, "ui", $"request-{folderId}", "New Project",
                SuppliedFolderId: folderId,
                SelectionEvidence: new($"selection-{folderId}", tenant, actor, "ui", folderId, BaseTime, BaseTime.AddMinutes(5)));

        ProjectCreationRequest freeRequest = CreateFor(freeFolder);
        ProjectCreationWorkflowResult fenced = await replicaB.CreateProjectAsync(freeRequest, ct);
        fenced.HttpStatusCode.ShouldBe(503);
        fenced.TaskId.ShouldBeNull();
        (await replicaB.CreateProjectAsync(CreateFor(occupiedFolder), ct)).TaskId.ShouldBeNull();

        inventory[incomplete] = (2, null);
        await Should.ThrowAsync<InvalidOperationException>(() => replicaA.ReconstructLegacyFolderClaimsAsync(tenant, inventory, knownFolders, ct));
        (await replicaB.RehydrateClaimStateAsync(tenant, occupiedFolder, ct)).Stream.Version.ShouldBe(0);
        inventory[incomplete] = (2, incompleteFolder);

        // Stop after persisting claims but before all quarantine projections and the completion marker.
        replicaA.FaultOptions.FailProjectionOnce = true;
        await Should.ThrowAsync<InvalidOperationException>(() => replicaA.ReconstructLegacyFolderClaimsAsync(tenant, inventory, knownFolders, ct));
        (await replicaB.RehydrateClaimStateAsync(tenant, occupiedFolder, ct)).Stream.Version.ShouldBe(1);
        (await replicaB.CreateProjectAsync(freeRequest, ct)).HttpStatusCode.ShouldBe(503);
        (await ReadContextAsync(fencedContext, tenant, actor, conflictA, ct)).Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
        await replicaB.ReconstructLegacyFolderClaimsAsync(tenant, inventory, knownFolders, ct);

        (ProjectFolderClaimState incumbentClaim, StoredEventStream incumbentClaimHistory) =
            await replicaB.RehydrateClaimStateAsync(tenant, occupiedFolder, ct);
        incumbentClaim.ActiveClaim.ShouldNotBeNull().ProjectId.ShouldBe(incumbent);
        incumbentClaim.ActiveClaim!.Generation.ShouldBe(1);
        ReadModelBackedEventStore.DeserializeEvent(incumbentClaimHistory.Events.ShouldHaveSingleItem())
            .ShouldBeOfType<ProjectFolderClaimAcquired>();
        (await ReadContextAsync(fencedContext, tenant, actor, incumbent, ct)).Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Complete);
        (await replicaB.RehydrateClaimStateAsync(tenant, freeFolder, ct)).Stream.Version.ShouldBe(0);

        string[] closedFolders = [conflictingFolder, incompleteFolder, staleFolder, staleHolderFolder];
        foreach (string folderId in closedFolders)
        {
            (ProjectFolderClaimState closed, StoredEventStream history) = await replicaB.RehydrateClaimStateAsync(tenant, folderId, ct);
            closed.IsClosed.ShouldBeTrue();
            history.Version.ShouldBe(folderId == staleFolder ? 2 : 1);
            ReadModelBackedEventStore.DeserializeEvent(history.Events.Last()).ShouldBeOfType<ProjectFolderClaimClosed>();
        }

        foreach (string folderId in closedFolders.Prepend(occupiedFolder))
        {
            ProjectCreationWorkflowResult refusal = await replicaB.CreateProjectAsync(CreateFor(folderId), ct);
            refusal.HttpStatusCode.ShouldBe(404);
            refusal.ProjectId.ShouldBeNull();
            refusal.FolderClaimGeneration.ShouldBeNull();
            string refusedProject = (await replicaB.GetTrustedReservedProjectIdAsync(refusal.TaskId.ShouldNotBeNull(), ct)).ShouldNotBeNull();
            (await replicaB.RehydrateProjectStateAsync(tenant, refusedProject, ct)).Stream.Events.ShouldBeEmpty();
        }

        DaprReadModelStore restartedStore = fixture.CreateFreshReplicaBStore();
        FolderFirstProjectCreationWorkflow restarted = BuildWorkflow(restartedStore, foldersB, authority, clock, new(), requiresLegacyReconstruction: true);
        using ServiceProvider restartedHost = await BuildLegacyContextHostAsync(
            restartedStore, restarted, clock, accessor, tenant, actor, inventory.Keys.ToHashSet(StringComparer.Ordinal), ct);
        IDomainQueryHandler restartedContext = restartedHost.GetRequiredService<IDomainQueryHandler>();
        foreach (string projectId in quarantinedProjects)
        {
            (await restarted.ProjectToSupportedReadModelAsync(tenant, projectId, "replay-legacy", ct)).ShouldBeFalse();
            ProjectReadModel model = (await restartedStore.GetAsync<ProjectReadModel>(DockerDaprRedisTwoReplicaFixture.StoreName,
                ProjectReadModelKeys.Detail(tenant, projectId), ct)).Value.ShouldNotBeNull();
            model.Freshness.ShouldBe(EvidenceFreshnessState.Unavailable);
            model.Detail.ShouldBeNull();
            ProjectContextReadResponse response = await ReadContextAsync(restartedContext, tenant, actor, projectId, ct);
            response.Snapshot.ResponseState.ShouldBe(AdmissionResponseState.Unavailable);
            response.Setup.ShouldBeNull();
            response.ProjectFolder.ShouldBeNull();
            response.Conversations.ShouldBeEmpty();
            response.FileReferences.ShouldBeEmpty();
            response.MemoryReferences.ShouldBeEmpty();
        }

        QueryResult denied = await restartedContext.ExecuteAsync(ContextQuery(tenant, "foreign-actor", conflictA), ct);
        denied.Success.ShouldBeFalse();
        denied.PayloadBytes.ShouldBeNull();

        ProjectCreationWorkflowResult activated = await restarted.CreateProjectAsync(freeRequest, ct);
        activated.Status.ShouldBe(ProjectCreationWorkflowStatus.Succeeded);
        activated.FolderClaimGeneration.ShouldBe(1);
        await replicaA.ReconstructLegacyFolderClaimsAsync(tenant, inventory, knownFolders, ct);
        (ProjectFolderClaimState freeClaim, StoredEventStream freeHistory) = await replicaA.RehydrateClaimStateAsync(tenant, freeFolder, ct);
        freeClaim.ActiveClaim.ShouldNotBeNull().ProjectId.ShouldBe(activated.ProjectId);
        freeHistory.Version.ShouldBe(1);
        (await replicaA.RehydrateClaimStateAsync(tenant, occupiedFolder, ct)).Stream.Version.ShouldBe(incumbentClaimHistory.Version);

        ProjectReadIndex index = (await restartedStore.GetAsync<ProjectReadIndex>(DockerDaprRedisTwoReplicaFixture.StoreName,
            ProjectReadModelKeys.Index(tenant), ct)).Value.ShouldNotBeNull();
        index.ProjectIds.ShouldBe([incumbent, activated.ProjectId.ShouldNotBeNull()], ignoreOrder: true);
        index.UnavailableProjectIds.ShouldBe(quarantinedProjects, ignoreOrder: true);
        foreach (string projectId in inventory.Keys)
        {
            long originalVersion = projectId == incomplete ? 1 : inventory[projectId].Version;
            (await replicaB.RehydrateProjectStateAsync(tenant, projectId, ct)).Stream.Version.ShouldBe(originalVersion);
            (await storeB.GetAsync<StoredEventStream>(DockerDaprRedisTwoReplicaFixture.StoreName,
                ReadModelBackedEventStore.StreamKey(tenant, ProjectSdkAggregate.DomainName, projectId), ct)).ETag.ShouldBe(historyEtags[projectId]);
        }
    }

    private static HttpContextAccessor LegacyContextAccessor(string tenant, string actor)
        => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("sub", actor),
                    new Claim("tenantId", tenant),
                    new Claim("eventstore:permission", ProjectAuthorizationGate.ReadProjectAction),
                    new Claim("azp", "projects-callback"),
                    new Claim("client_id", "eventstore-gateway"),
                    new Claim("scope", "projects.read projects.list"),
                    new Claim("act", "{\"sub\":\"delegation-1\"}"),
                    new Claim("aud", "hexalith-projects"),
                    new Claim("aud", "hexalith-eventstore"),
                ], "story71-fixture")),
            },
        };

    private static async Task<ServiceProvider> BuildLegacyContextHostAsync(
        DaprReadModelStore store, FolderFirstProjectCreationWorkflow workflow, SharedClock clock, HttpContextAccessor accessor,
        string tenant, string actor, IReadOnlySet<string> projectIds, CancellationToken cancellationToken)
    {
        const string audience = "hexalith-eventstore";
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [$"{ProjectsAuthenticationOptions.SectionName}:Audience"] = audience }).Build();
        IHostEnvironment environment = WebApplication.CreateSlimBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Production }).Environment;
        ProjectQueryEnvelopePrincipalBinding binding = new(accessor, new HttpContextProjectTenantContextAccessor(accessor), configuration, environment);
        InMemoryProjectTenantAccessProjectionStore tenantStore = new();
        DateTimeOffset now = clock.GetUtcNow();
        ProjectTenantAccessProjection projection = new()
        {
            TenantId = tenant,
            Enabled = true,
            Watermark = 1,
            ProjectionWatermark = $"{tenant}:1",
            LastEventTimestamp = now,
        };
        projection.Principals[actor] = new ProjectTenantPrincipalEvidence(actor, "TenantOwner");
        await tenantStore.SaveAsync(projection, cancellationToken).ConfigureAwait(false);
        ProjectAuthorizationGate authorization = new(new TenantAccessAuthorizer(tenantStore, new FixedUtcClock(now), new()),
            new AllowingProjectEventStoreAuthorizationValidator(), new AllowingProjectDaprPolicyEvidenceProvider(),
            new InMemoryProjectDetailReadModel());
        GetProjectContextQueryHandler contextHandler = new(new ProjectContextQueryExecutor(
            new Story71ContextProjectionStore(store), authorization, binding, new ProjectContextInclusionPolicy(),
            new Story71ContextMembership(tenant, actor, projectIds), clock));
        ServiceCollection services = new();
        services.AddProjectsSdkWriterTestComposition();
        services.AddSingleton(contextHandler);
        services.AddSingleton<IDomainQueryHandler>(new LegacyFencedProjectContextQueryHandler(contextHandler, workflow));
        return services.BuildServiceProvider();
    }

    private static async Task<ProjectContextReadResponse> ReadContextAsync(
        IDomainQueryHandler handler, string tenant, string actor, string projectId, CancellationToken cancellationToken)
    {
        QueryResult result = await handler.ExecuteAsync(ContextQuery(tenant, actor, projectId), cancellationToken).ConfigureAwait(false);
        result.Success.ShouldBeTrue();
        return JsonSerializer.Deserialize<ProjectContextReadResponse>(result.PayloadBytes.ShouldNotBeNull(), JsonOptions).ShouldNotBeNull();
    }

    private static QueryEnvelope ContextQuery(string tenant, string actor, string projectId)
        => new(tenant, ProjectsServerModule.DomainName, projectId, ProjectsServerModule.GetProjectContextQueryType,
            JsonSerializer.SerializeToUtf8Bytes(new GetProjectContextQuery(projectId) { ConversationId = $"conversation-{projectId}" }, JsonOptions),
            "legacy-context", actor)
        {
            OriginalActorId = actor,
            AuthenticatedWorkloadId = "projects-callback",
            IsDelegated = true,
            DelegationId = "delegation-1",
            Scopes = ["projects.read", "projects.list"],
            Audience = ["hexalith-projects", "hexalith-eventstore"],
        };
}
#endif
