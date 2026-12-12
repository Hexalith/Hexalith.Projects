namespace Hexalith.Projects.Server.Tests.Projections.ProjectReads;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Projections.ProjectReads;
using Hexalith.Projects.Server.Tests.Queries;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

using Xunit;

/// <summary>Exercises multi-part rebuild upload, persisted rebuild, and terminal reconciliation through a restricted <see cref="ProjectsDevelopmentCatalogExtensions.AddProjectsDevelopmentCatalog"/> receiver.</summary>
public sealed class RestrictedRebuildAndReconcileHttpTests
{
    private const string Issuer = "https://story61.example/identity";
    private const string Audience = "configured-read-audience";
    private const string ChannelToken = "restricted-rebuild-reconcile-channel";
    private static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web);

    /// <summary>Admits multi-part rebuild upload, rebuild, and reconcile on the restricted receiver, persists updated rows, and refuses ungranted callbacks and invalid replays.</summary>
    [Fact]
    public async Task RestrictedReceiverAdmitsMultiPartRebuildUploadRebuildAndReconcileWithPersistedState()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        RouteCatalogDeclaredInvocation[] grants = LoadManifestGrants();
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("projects-dw97-admitted-");
        try
        {
            using RSA rsa = RSA.Create(2048);
            RsaSecurityKey key = new(rsa) { KeyId = "projects-dw97-admitted" };
            WebApplication app = await StartRestrictedHostAsync(workspace, grants, key, token);
            await using (app.ConfigureAwait(true))
            {
                using HttpClient client = await CreateAuthorizedClientAsync(app, key, EventStoreWorkloadOperations.DomainServiceMetadata, token);
                InMemoryReadModelStore store = app.Services.GetRequiredService<InMemoryReadModelStore>();

                using HttpResponseMessage metadata = await client.PostAsJsonAsync(
                    "/admin/operational-index-metadata",
                    new AdminOperationalIndexMetadata.Request(["projects"]) { AppId = "projects", ServiceVersion = "v1" },
                    token);
                metadata.EnsureSuccessStatusCode();
                string fingerprint = (await metadata.Content.ReadFromJsonAsync<AdminOperationalIndexMetadata.Response>(token))!.CatalogFingerprint!;
                fingerprint.ShouldNotBeNullOrWhiteSpace();

                SetWorkloadOperation(client, key, EventStoreWorkloadOperations.DomainServiceProject);

                const string projectId = "proj-dw97-1";
                ProjectionEventDto created = CreateCreatedEvent(projectId, sequence: 1, globalPosition: 5001);
                ProjectionEventDto updated = CreateSetupUpdatedEvent(projectId, sequence: 2, globalPosition: 5002, goal: "Rebuilt setup goal");
                ProjectionEventDto[] fullEvents = [created, updated];

                // 1. Multi-part POST /project/rebuild/part/v1 upload with persistence and conflict checks.
                byte[] serializedEvents = JsonSerializer.SerializeToUtf8Bytes(fullEvents, WireJson);
                int split = serializedEvents.Length / 2;
                byte[] part0 = serializedEvents[..split];
                byte[] part1 = serializedEvents[split..];
                string digest = Convert.ToHexString(SHA256.HashData(serializedEvents));

                ProjectionDispatchRequest transportHeader = new(
                    new ProjectionRequest("tenant-a", "projects", projectId, []) { RebuildSourceHeadSequence = 2 },
                    ["project-reads"],
                    "dw97-multipart-" + projectId,
                    fingerprint)
                {
                    RebuildTransport = new ProjectionRebuildTransportReference(2, digest),
                };

                using HttpResponseMessage upload0 = await client.PostAsJsonAsync(
                    "/project/rebuild/part/v1",
                    new ProjectionRebuildTransportPartRequest(transportHeader, 0, part0),
                    token);
                upload0.StatusCode.ShouldBe(HttpStatusCode.OK);

                using HttpResponseMessage upload1 = await client.PostAsJsonAsync(
                    "/project/rebuild/part/v1",
                    new ProjectionRebuildTransportPartRequest(transportHeader, 1, part1),
                    token);
                upload1.StatusCode.ShouldBe(HttpStatusCode.OK);

                // Verify both uploaded transport parts persisted in the handler's rebuild transport store.
                store.Count.ShouldBeGreaterThanOrEqualTo(2);

                // Idempotent duplicate part upload succeeds; conflicting bytes for same ordinal fail closed (400).
                using HttpResponseMessage duplicatePart = await client.PostAsJsonAsync(
                    "/project/rebuild/part/v1",
                    new ProjectionRebuildTransportPartRequest(transportHeader, 0, part0),
                    token);
                duplicatePart.StatusCode.ShouldBe(HttpStatusCode.OK);

                byte[] tampered = (byte[])part0.Clone();
                tampered[0] ^= 0xFF;
                using HttpResponseMessage conflictPart = await client.PostAsJsonAsync(
                    "/project/rebuild/part/v1",
                    new ProjectionRebuildTransportPartRequest(transportHeader, 0, tampered),
                    token);
                conflictPart.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

                // Verify the current upstream EventStore SDK boundary: DomainProjectionDispatcher.RebuildAsync
                // (/project/rebuild/v1) does not invoke DomainProjectionRebuildTransport.ResolveAsync, so
                // posting transportHeader (Events = []) to /project/rebuild/v1 is rejected with HTTP 400
                // while leaving persisted transport parts untouched (staged callbacks remain ungranted).
                int storeCountBeforeTransportRebuild = store.Count;
                using HttpResponseMessage transportOnlyRebuild = await client.PostAsJsonAsync(
                    "/project/rebuild/v1",
                    transportHeader,
                    token);
                transportOnlyRebuild.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
                store.Count.ShouldBe(storeCountBeforeTransportRebuild);

                // 2. Persisted inline full-prefix rebuild via POST /project/rebuild/v1 updates detail and index rows.
                ProjectionRequest rebuildRequest = new("tenant-a", "projects", projectId, fullEvents) { RebuildSourceHeadSequence = 2 };
                using HttpResponseMessage rebuilt = await client.PostAsJsonAsync(
                    "/project/rebuild/v1",
                    new ProjectionDispatchRequest(rebuildRequest, ["project-reads"], "dw97-rebuild-" + projectId, fingerprint),
                    token);
                rebuilt.StatusCode.ShouldBe(HttpStatusCode.OK);
                ProjectionDispatchResponse rebuildOutcome = (await rebuilt.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!;
                rebuildOutcome.Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Completed);

                string detailKey = ProjectReadModelKeys.Detail("tenant-a", projectId);
                string indexKey = ProjectReadModelKeys.Index("tenant-a");
                ReadModelEntry<ProjectReadModel> persistedDetail = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token);
                ReadModelEntry<ProjectReadIndex> persistedIndex = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
                persistedDetail.Value.ShouldNotBeNull();
                persistedDetail.Value.Sequence.ShouldBe(2);
                persistedDetail.Value.GlobalPosition.ShouldBe(5002);
                persistedDetail.Value.Freshness.ShouldBe(EvidenceFreshnessState.Current);
                persistedDetail.Value.Detail.ShouldNotBeNull().Setup.ShouldNotBeNull().Goals.ShouldBe(["Rebuilt setup goal"]);
                persistedIndex.Value.ShouldNotBeNull().ProjectIds.ShouldContain(projectId);
                persistedIndex.Value.GlobalPosition.ShouldBe(5002);
                persistedIndex.Value.UnavailableProjectIds.ShouldBeEmpty();

                // Stale replay on /project/rebuild/v1 is rejected without corrupting persisted rows.
                using HttpResponseMessage staleRebuild = await client.PostAsJsonAsync(
                    "/project/rebuild/v1",
                    new ProjectionDispatchRequest(
                        new ProjectionRequest("tenant-a", "projects", projectId, [created]) { RebuildSourceHeadSequence = 1 },
                        ["project-reads"],
                        "dw97-stale-rebuild",
                        fingerprint),
                    token);
                staleRebuild.StatusCode.ShouldBe(HttpStatusCode.OK);
                ProjectionDispatchOutcome staleOutcome = (await staleRebuild.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!.Outcomes.Single();
                staleOutcome.Status.ShouldBe(ProjectionDispatchStatus.Failed);
                staleOutcome.ReasonCode.ShouldBe("stale-replay");
                (await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token)).ETag.ShouldBe(persistedDetail.ETag);

                // 3. Terminal reconciliation via POST /project/v2/reconcile heals degraded rows and persists updates.
                // Induce degraded state via a sequence gap (sequence 4 without sequence 3) on /project/v2.
                ProjectionEventDto gapped = CreateSetupUpdatedEvent(projectId, sequence: 4, globalPosition: 5004, goal: "Gapped");
                using HttpResponseMessage degradedDispatch = await client.PostAsJsonAsync(
                    "/project/v2",
                    new ProjectionDispatchRequest(
                        new ProjectionRequest("tenant-a", "projects", projectId, [gapped]),
                        ["project-reads"],
                        "dw97-degrade",
                        fingerprint),
                    token);
                degradedDispatch.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await degradedDispatch.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!
                    .Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Failed);

                ReadModelEntry<ProjectReadModel> degradedDetail = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token);
                ReadModelEntry<ProjectReadIndex> degradedIndex = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
                degradedDetail.Value.ShouldNotBeNull().Freshness.ShouldBe(EvidenceFreshnessState.Unavailable);
                degradedIndex.Value.ShouldNotBeNull().UnavailableProjectIds.ShouldContain(projectId);

                // Reconcile with the authoritative contiguous prefix [1, 2, 3, 4].
                ProjectionEventDto step3 = CreateSetupUpdatedEvent(projectId, sequence: 3, globalPosition: 5003, goal: "Step 3");
                ProjectionEventDto step4 = CreateSetupUpdatedEvent(projectId, sequence: 4, globalPosition: 5004, goal: "Reconciled goal");
                ProjectionDispatchRequest reconcileDispatch = new(
                    new ProjectionRequest("tenant-a", "projects", projectId, [created, updated, step3, step4]),
                    ["project-reads"],
                    "dw97-reconcile-" + projectId,
                    fingerprint);
                using HttpResponseMessage reconciled = await client.PostAsJsonAsync("/project/v2/reconcile", reconcileDispatch, token);
                reconciled.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await reconciled.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!
                    .Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Completed);

                ReadModelEntry<ProjectReadModel> healedDetail = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token);
                ReadModelEntry<ProjectReadIndex> healedIndex = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
                healedDetail.Value.ShouldNotBeNull().Sequence.ShouldBe(4);
                healedDetail.Value.GlobalPosition.ShouldBe(5004);
                healedDetail.Value.Freshness.ShouldBe(EvidenceFreshnessState.Current);
                healedDetail.Value.Detail.ShouldNotBeNull().Setup.ShouldNotBeNull().Goals.ShouldBe(["Reconciled goal"]);
                healedIndex.Value.ShouldNotBeNull().UnavailableProjectIds.ShouldBeEmpty();
                healedIndex.Value.GlobalPosition.ShouldBe(5004);

                // Re-running reconcile on already converged rows is idempotent (AlreadyCompleted) and keeps ETag intact.
                using HttpResponseMessage repeatReconcile = await client.PostAsJsonAsync("/project/v2/reconcile", reconcileDispatch, token);
                repeatReconcile.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await repeatReconcile.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!
                    .Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
                (await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token)).ETag.ShouldBe(healedDetail.ETag);

                // Invalid replay (sequence gap) on /project/v2/reconcile fails without corrupting persisted healthy state.
                ProjectionEventDto invalidGap = CreateSetupUpdatedEvent(projectId, sequence: 9, globalPosition: 5009, goal: "Corrupt gap");
                using HttpResponseMessage invalidReconcile = await client.PostAsJsonAsync(
                    "/project/v2/reconcile",
                    new ProjectionDispatchRequest(
                        new ProjectionRequest("tenant-a", "projects", projectId, [invalidGap]),
                        ["project-reads"],
                        "dw97-invalid-reconcile",
                        fingerprint),
                    token);
                invalidReconcile.StatusCode.ShouldBe(HttpStatusCode.OK);
                ProjectionDispatchOutcome invalidOutcome = (await invalidReconcile.Content.ReadFromJsonAsync<ProjectionDispatchResponse>(token))!.Outcomes.Single();
                invalidOutcome.Status.ShouldBe(ProjectionDispatchStatus.Failed);
                invalidOutcome.ReasonCode.ShouldBe("projection-unavailable");

                ReadModelEntry<ProjectReadModel> afterInvalidDetail = await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token);
                ReadModelEntry<ProjectReadIndex> afterInvalidIndex = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
                afterInvalidDetail.ETag.ShouldBe(healedDetail.ETag);
                afterInvalidDetail.Value.ShouldNotBeNull().Freshness.ShouldBe(EvidenceFreshnessState.Current);
                afterInvalidIndex.ETag.ShouldBe(healedIndex.ETag);
                afterInvalidIndex.Value.ShouldNotBeNull().UnavailableProjectIds.ShouldBeEmpty();

                // 4. Negative ungranted callback refusal: /project/rebuild/stage/v1 is not granted in the restricted catalog.
                using HttpResponseMessage ungranted = await client.PostAsJsonAsync(
                    "/project/rebuild/stage/v1",
                    transportHeader,
                    token);
                ungranted.StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable);
                (await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, detailKey, token)).ETag.ShouldBe(healedDetail.ETag);

                await app.StopAsync(token);
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    /// <summary>Refuses rebuild-part and reconcile calls when a restricted receiver omits their grants.</summary>
    [Fact]
    public async Task RestrictedReceiverRefusesRebuildPartAndReconcileWhenGrantsAreOmitted()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        RouteCatalogDeclaredInvocation[] narrowedGrants = LoadManifestGrants()
            .Where(grant => grant.Method is not ("project/rebuild/part/v1" or "project/v2/reconcile"))
            .ToArray();
        DirectoryInfo workspace = Directory.CreateTempSubdirectory("projects-dw97-refused-");
        try
        {
            using RSA rsa = RSA.Create(2048);
            RsaSecurityKey key = new(rsa) { KeyId = "projects-dw97-refused" };
            WebApplication app = await StartRestrictedHostAsync(workspace, narrowedGrants, key, token);
            await using (app.ConfigureAwait(true))
            {
                using HttpClient client = await CreateAuthorizedClientAsync(app, key, EventStoreWorkloadOperations.DomainServiceMetadata, token);
                InMemoryReadModelStore store = app.Services.GetRequiredService<InMemoryReadModelStore>();

                using HttpResponseMessage metadata = await client.PostAsJsonAsync(
                    "/admin/operational-index-metadata",
                    new AdminOperationalIndexMetadata.Request(["projects"]) { AppId = "projects", ServiceVersion = "v1" },
                    token);
                metadata.EnsureSuccessStatusCode();
                string fingerprint = (await metadata.Content.ReadFromJsonAsync<AdminOperationalIndexMetadata.Response>(token))!.CatalogFingerprint!;

                SetWorkloadOperation(client, key, EventStoreWorkloadOperations.DomainServiceProject);

                ProjectionEventDto created = CreateCreatedEvent("proj-refused", sequence: 1, globalPosition: 6001);
                byte[] serialized = JsonSerializer.SerializeToUtf8Bytes(new[] { created }, WireJson);
                ProjectionDispatchRequest transportHeader = new(
                    new ProjectionRequest("tenant-a", "projects", "proj-refused", []) { RebuildSourceHeadSequence = 1 },
                    ["project-reads"],
                    "dw97-refused-part",
                    fingerprint)
                {
                    RebuildTransport = new ProjectionRebuildTransportReference(1, Convert.ToHexString(SHA256.HashData(serialized))),
                };

                using HttpResponseMessage partResponse = await client.PostAsJsonAsync(
                    "/project/rebuild/part/v1",
                    new ProjectionRebuildTransportPartRequest(transportHeader, 0, serialized),
                    token);
                partResponse.StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable);

                using HttpResponseMessage reconcileResponse = await client.PostAsJsonAsync(
                    "/project/v2/reconcile",
                    new ProjectionDispatchRequest(
                        new ProjectionRequest("tenant-a", "projects", "proj-refused", [created]),
                        ["project-reads"],
                        "dw97-refused-reconcile",
                        fingerprint),
                    token);
                reconcileResponse.StatusCode.ShouldBeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.ServiceUnavailable);

                store.Count.ShouldBe(0);
                await app.StopAsync(token);
            }
        }
        finally
        {
            workspace.Delete(recursive: true);
        }
    }

    /// <summary>Verifies <see cref="ProjectReadProjectionHandler.ReconcileAsync"/> runs pending-batch recovery on both keys before persisting or returning retryable.</summary>
    [Fact]
    public async Task ReconcileAsyncRecoversPendingBatchManifestsAndHandlesUnresolvedRecovery()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        const string projectId = "proj-recovery";
        ProjectionEventDto created = CreateCreatedEvent(projectId, sequence: 1, globalPosition: 7001);
        ProjectionRequest request = new("tenant-a", "projects", projectId, [created]);

        // Unresolved pending manifest must return Retryable without writing.
        PendingRecoveryReadModelBatchStore unresolvedBatches = new(store, new ReadModelPendingBatchRecoveryResult(IsResolved: false, Reason: "pending-manifest-unresolved"));
        ProjectReadProjectionHandler unresolvedHandler = new(store, unresolvedBatches);
        DomainProjectionHandlerResult retryable = await unresolvedHandler.ReconcileAsync(request, "dispatch-recovery", token);
        retryable.Status.ShouldBe(ProjectionDispatchStatus.Retryable);
        retryable.ReasonCode.ShouldBe("projection-unavailable");
        store.Count.ShouldBe(0);

        // Resolved pending manifest recovers both detail and index keys and persists converged state.
        PendingRecoveryReadModelBatchStore recoveredBatches = new(store, new ReadModelPendingBatchRecoveryResult(IsResolved: true, WasRecovered: true));
        ProjectReadProjectionHandler recoveredHandler = new(store, recoveredBatches);
        DomainProjectionHandlerResult completed = await recoveredHandler.ReconcileAsync(request, "dispatch-recovery", token);
        completed.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        recoveredBatches.RecoveredKeys.ShouldBe(
        [
            ProjectReadModelKeys.Detail("tenant-a", projectId),
            ProjectReadModelKeys.Index("tenant-a"),
        ]);
        (await store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Detail("tenant-a", projectId), token))
            .Value.ShouldNotBeNull().Sequence.ShouldBe(1);
        (await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Index("tenant-a"), token))
            .Value.ShouldNotBeNull().ProjectIds.ShouldContain(projectId);
    }

    /// <summary>Verifies <see cref="ProjectReadProjectionHandler.ReconcileAsync"/> converges a missing, stale, or degraded <see cref="ProjectReadIndex"/> even when the detail record is already <see cref="EvidenceFreshnessState.Current"/>.</summary>
    [Fact]
    public async Task ReconcileAsyncHealsMissingOrDegradedIndexWhenDetailIsAlreadyCurrent()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        const string tenantId = "tenant-a";
        const string projectId = "proj-index-drift";
        ProjectionEventDto created = CreateCreatedEvent(projectId, sequence: 1, globalPosition: 8001);
        ProjectionEventDto updated = CreateSetupUpdatedEvent(projectId, sequence: 2, globalPosition: 8002, goal: "Converged");
        ProjectionRequest request = new(tenantId, "projects", projectId, [created, updated]);
        ProjectReadModel currentDetail = ProjectReadModelFolder.Fold(request, null);
        currentDetail.Freshness.ShouldBe(EvidenceFreshnessState.Current);

        string detailKey = ProjectReadModelKeys.Detail(tenantId, projectId);
        string indexKey = ProjectReadModelKeys.Index(tenantId);

        // Case 1: detail is Current, but index is completely absent (null).
        InMemoryReadModelStore missingIndexStore = new();
        await missingIndexStore.SaveAsync(
            ProjectReadModelKeys.StoreName,
            detailKey,
            currentDetail,
            token);
        ProjectReadProjectionHandler missingIndexHandler = new(missingIndexStore, missingIndexStore);

        DomainProjectionHandlerResult healedMissing = await missingIndexHandler.ReconcileAsync(request, "dispatch-missing-index", token);
        healedMissing.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        ReadModelEntry<ProjectReadIndex> createdIndex = await missingIndexStore.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
        createdIndex.Value.ShouldNotBeNull();
        createdIndex.Value.ProjectIds.ShouldBe([projectId]);
        createdIndex.Value.GlobalPosition.ShouldBe(8002);
        createdIndex.Value.UnavailableProjectIds.ShouldBeEmpty();

        // Repeat reconcile once both detail and index are converged returns AlreadyCompleted without rewriting index.
        DomainProjectionHandlerResult repeatAfterMissing = await missingIndexHandler.ReconcileAsync(request, "dispatch-missing-index", token);
        repeatAfterMissing.Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        (await missingIndexStore.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token)).ETag.ShouldBe(createdIndex.ETag);

        // Case 2: detail is Current, but index omits projectId, lags behind GlobalPosition, and still lists projectId as unavailable.
        InMemoryReadModelStore degradedIndexStore = new();
        await degradedIndexStore.SaveAsync(
            ProjectReadModelKeys.StoreName,
            detailKey,
            currentDetail,
            token);
        await degradedIndexStore.SaveAsync(
            ProjectReadModelKeys.StoreName,
            indexKey,
            new ProjectReadIndex(tenantId, [], 8001, created.Timestamp)
            {
                UnavailableProjectIds = [projectId],
            },
            token);
        ProjectReadProjectionHandler degradedIndexHandler = new(degradedIndexStore, degradedIndexStore);

        DomainProjectionHandlerResult healedDegraded = await degradedIndexHandler.ReconcileAsync(request, "dispatch-degraded-index", token);
        healedDegraded.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        ReadModelEntry<ProjectReadIndex> convergedIndex = await degradedIndexStore.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token);
        convergedIndex.Value.ShouldNotBeNull();
        convergedIndex.Value.ProjectIds.ShouldBe([projectId]);
        convergedIndex.Value.GlobalPosition.ShouldBe(8002);
        convergedIndex.Value.LastVerifiedAt.ShouldBe(updated.Timestamp);
        convergedIndex.Value.UnavailableProjectIds.ShouldBeEmpty();

        DomainProjectionHandlerResult repeatAfterDegraded = await degradedIndexHandler.ReconcileAsync(request, "dispatch-degraded-index", token);
        repeatAfterDegraded.Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        (await degradedIndexStore.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName, indexKey, token)).ETag.ShouldBe(convergedIndex.ETag);
    }

    private static RouteCatalogDeclaredInvocation[] LoadManifestGrants()
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "hexalith.module-manifest.v2.json")));
        JsonElement domain = manifest.RootElement.GetProperty("modules").EnumerateArray().Single()
            .GetProperty("surfaces").GetProperty("interfaces").EnumerateArray()
            .Single(item => item.GetProperty("name").GetString() == "projects-domain");
        return domain.GetProperty("invocationRules").EnumerateArray()
            .Select(rule => new RouteCatalogDeclaredInvocation(
                rule.GetProperty("caller").GetString()!,
                rule.GetProperty("path").GetString()!.TrimStart('/'),
                rule.GetProperty("verbs").EnumerateArray().Select(verb => verb.GetString()!).ToArray()))
            .ToArray();
    }

    private static async Task<WebApplication> StartRestrictedHostAsync(
        DirectoryInfo workspace,
        RouteCatalogDeclaredInvocation[] grants,
        SecurityKey key,
        CancellationToken cancellationToken)
    {
        string accessControlPath = Path.Combine(workspace.FullName, "access-control.json");
        await File.WriteAllTextAsync(accessControlPath, JsonSerializer.Serialize(new
        {
            spec = new
            {
                accessControl = new
                {
                    policies = new[]
                    {
                        new { operations = grants.Select(grant => new { name = grant.Method, httpVerb = grant.HttpMethods, action = "allow" }) },
                    },
                },
            },
        }), cancellationToken).ConfigureAwait(false);

        const string section = "EventStore:RouteCatalog:DevelopmentBootstrap:";
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["urls"] = "http://127.0.0.1:0",
            ["Projects:DevelopmentRouteCatalog:Enabled"] = "true",
            ["Authentication:JwtBearer:Authority"] = Issuer,
            ["Authentication:JwtBearer:Issuer"] = Issuer,
            ["Authentication:JwtBearer:Audience"] = Audience,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "RS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
            [section + "Directory"] = workspace.FullName,
            [section + "AccessControlPath"] = accessControlPath,
            [section + "HostId"] = "projects",
            [section + "CoordinatorHostId"] = "eventstore",
            [section + "AttemptId"] = "projects-dw97-restricted",
            [section + "RequiredHostIds:0"] = "projects",
            [section + "RequiredHostIds:1"] = "eventstore",
            [section + "DeclaredInvocations"] = JsonSerializer.Serialize(grants, WireJson),
        });

        builder.AddProjectsDomainService();

        // Remove only the cross-process Development bootstrap coordinator service; keep the real FiniteRouteCatalogReceiver fence.
        ServiceDescriptor? bootstrapHosted = builder.Services.LastOrDefault(service => service.ServiceType == typeof(IHostedService));
        if (bootstrapHosted is not null)
        {
            builder.Services.Remove(bootstrapHosted);
        }

        string[] postMethods = grants
            .Where(grant => grant.HttpMethods.Contains("POST", StringComparer.Ordinal))
            .Select(grant => grant.Method)
            .ToArray();
        builder.Services.RemoveAll<IRouteCatalogAuthority>();
        builder.Services.AddSingleton<IRouteCatalogAuthority>(provider => new RestrictedCatalogFixtureAuthority(
            postMethods,
            () => RouteCatalogDomainObservation.Capabilities(provider)));
        builder.Services.Configure<RouteCatalogHostOptions>(options =>
        {
            string digest = Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("projects-dw97-restricted")));
            options.Identity = new RouteCatalogHostIdentity("projects", "projects", digest, digest, digest);
        });

        builder.Services.RemoveAll<IReadModelStore>();
        builder.Services.RemoveAll<IReadModelBatchStore>();
        builder.Services.AddSingleton<InMemoryReadModelStore>();
        builder.Services.AddSingleton<IReadModelStore>(provider => provider.GetRequiredService<InMemoryReadModelStore>());
        builder.Services.AddSingleton<IReadModelBatchStore>(provider => provider.GetRequiredService<InMemoryReadModelStore>());
        builder.Services.PostConfigureAll<JwtBearerOptions>(options =>
        {
            OpenIdConnectConfiguration oidc = new() { Issuer = Issuer };
            oidc.SigningKeys.Add(key);
            options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(oidc);
        });

        WebApplication app = builder.Build();
        app.UseEventStoreDomainService();
        app.MapProjectsHumanEndpoints();
        await app.StartAsync(cancellationToken).ConfigureAwait(false);
        return app;
    }

    private static async Task<HttpClient> CreateAuthorizedClientAsync(
        WebApplication app,
        SecurityKey key,
        string operation,
        CancellationToken cancellationToken)
    {
        HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        client.DefaultRequestHeaders.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        RouteCatalogGenerationReadback readback = await app.Services
            .GetRequiredService<IRouteCatalogAuthority>()
            .ReadbackAsync(cancellationToken)
            .ConfigureAwait(false);
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.RootHeader, readback.RootDigest);
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.EpochHeader, readback.Epoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
        SetWorkloadOperation(client, key, operation);
        return client;
    }

    private static void SetWorkloadOperation(HttpClient client, SecurityKey key, string operation)
    {
        client.DefaultRequestHeaders.Remove(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName);
        client.DefaultRequestHeaders.Add(
            EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
            SupportedProjectReadHttpTests.WorkloadToken(key, operation));
    }

    private static ProjectionEventDto CreateCreatedEvent(string projectId, long sequence, long globalPosition)
    {
        DateTimeOffset timestamp = SupportedProjectReadFixture.EventTime.AddSeconds(sequence);
        ProjectCreated payload = new(
            "tenant-a",
            projectId,
            "Project " + projectId,
            "Description",
            null,
            ProjectLifecycle.Active,
            "actor-1",
            "corr-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "task-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "idem-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "fp-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            timestamp);
        return new ProjectionEventDto(
            typeof(ProjectCreated).FullName!,
            JsonSerializer.SerializeToUtf8Bytes(payload, WireJson),
            "json",
            sequence,
            timestamp,
            payload.CorrelationId)
        {
            GlobalPosition = globalPosition,
        };
    }

    private static ProjectionEventDto CreateSetupUpdatedEvent(string projectId, long sequence, long globalPosition, string goal)
    {
        DateTimeOffset timestamp = SupportedProjectReadFixture.EventTime.AddSeconds(sequence);
        ProjectSetupUpdated payload = new(
            "tenant-a",
            projectId,
            new ProjectSetup([goal], [], [], [], null),
            "actor-1",
            "corr-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "task-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "idem-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "fp-" + sequence.ToString(System.Globalization.CultureInfo.InvariantCulture),
            timestamp);
        return new ProjectionEventDto(
            typeof(ProjectSetupUpdated).FullName!,
            JsonSerializer.SerializeToUtf8Bytes(payload, WireJson),
            "json",
            sequence,
            timestamp,
            payload.CorrelationId)
        {
            GlobalPosition = globalPosition,
        };
    }
}
