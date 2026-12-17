#if HEXALITH_SOURCE_FIXTURE
namespace Hexalith.Projects.Server.Tests.Queries;

using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Infrastructure;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Projections.ProjectReads;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Shouldly;
using Xunit;

public sealed partial class SupportedProjectGatewayHttpTests
{
    private const string SetupRoute = ConversationStartSetupProjectionHandler.Route;
    private const string Sibling = "project-reads";

    // A native matrix cell owns its sidecar and its store-global writer marker. The parent
    // theory reports success only after this exact row passed in the same test assembly.
    private static async Task RunIsolatedSetupCellAsync(string root, string scenario)
    {
        string observations = Environment.GetEnvironmentVariable("PROJECTS_CUTOVER_OBSERVATIONS")!;
        string directory = Path.Combine(observations, "dw48-" + scenario);
        var start = new ProcessStartInfo("bash")
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            ArgumentList = { "tools/qualification/run_dw48_owner.sh", directory,
                typeof(SupportedProjectGatewayHttpTests).Assembly.Location, scenario },
        };
        start.Environment.Remove("DW48_MATRIX_ROOT");
        using var child = Process.Start(start)!;
        await child.WaitForExitAsync(CancellationToken.None).ConfigureAwait(true);
        child.ExitCode.ShouldBe(0);
        string file = "comparison-conversation-start-" + scenario + ".json";
        File.Copy(Path.Combine(directory, "observations", file), Path.Combine(observations, file));
    }

    private static async Task VerifyOwnedStoresAsync(string http, string grpc)
    {
        string run = Environment.GetEnvironmentVariable("DW48_RUN")!;
        string nonce = Environment.GetEnvironmentVariable("DW48_STORE_NONCE")!;
        if (string.IsNullOrEmpty(run) || string.IsNullOrEmpty(nonce)
            || http != Environment.GetEnvironmentVariable("DAPR_HTTP_ENDPOINT")
            || grpc != Environment.GetEnvironmentVariable("DAPR_GRPC_ENDPOINT")
            || new Uri(http).Host != "127.0.0.1" || new Uri(grpc).Host != "127.0.0.1")
            throw new InvalidOperationException("Missing owned Dapr coordinates.");
        var token = TestContext.Current.CancellationToken;
        using var client = new DaprClientBuilder().UseHttpEndpoint(http).UseGrpcEndpoint(grpc).Build();
        using var rest = new HttpClient { BaseAddress = new Uri(http) };
        string key = "dw48-owner-" + run;
        foreach (string store in new[] { "statestore", ConversationStartSetupProjectionHandler.StoreName })
        {
            string? observed = await client.GetStateAsync<string>(store, key, cancellationToken: token).ConfigureAwait(true);
            string? other = await rest.GetFromJsonAsync<string>($"v1.0/state/{store}/{key}", token).ConfigureAwait(true);
            if (observed != nonce + store || other != observed)
                throw new InvalidOperationException("Dapr endpoints do not serve the owned Redis databases.");
        }
    }

    private static void EnrollSetupOwner(WebApplicationBuilder builder, string[] tenants)
    {
        DomainProjectionOwnerProofRegistration setup = ConversationStartSetupProjectionHandler.CreateOwnerProofRegistration();
        builder.Services.AddSingleton(setup with
        {
            LegacyCoexistence = setup.LegacyCoexistence! with
            {
                NamedSiblings = new Dictionary<string, Type> { [Sibling] = typeof(ProjectReadProjectionHandler) },
            },
        });
        ProjectHostAuthorizationFixture.Add(builder.Services, tenants, ProjectAuthorizationGate.ReadProjectAction,
            ProjectAuthorizationGate.ListProjectsAction, ProjectAuthorizationGate.CreateProjectAction,
            ProjectAuthorizationGate.SetProjectFolderAction, ProjectAuthorizationGate.UpdateProjectSetupAction,
            ProjectAuthorizationGate.LinkMemoryAction);
    }

    private static async Task<string> ObserveStoresAsync(string action, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using Process process = Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable(action)!)
        {
            RedirectStandardOutput = true, UseShellExecute = false,
        })!;
        string digest = (await process.StandardOutput.ReadToEndAsync(CancellationToken.None).ConfigureAwait(true)).Trim();
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(true);
        process.ExitCode.ShouldBe(0);
        digest.ShouldNotBeNullOrWhiteSpace();
        return digest;
    }

    private static string WriterCommit => typeof(ProjectionDeliveryCutover).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[1];

    private static async Task<WebApplication> StartNativeGatewayAsync(WebApplicationBuilder builder, GatewayFixtureLocalRoutes routes)
    {
        var token = TestContext.Current.CancellationToken;
        builder.Configuration["urls"] = "http://127.0.0.1:" + Environment.GetEnvironmentVariable("DW48_APP_PORT");
        builder.Configuration["Authentication:BoundStreamRead:AllowedDomains:projects"] = "projects";
        builder.Configuration["Authentication:DaprInternal:Audience"] = "eventstore";
        builder.Configuration["Authentication:DaprInternal:AllowedCallers:0"] = "projects";
        builder.Configuration["EventStore:Projections:WorkersEnabled"] = "false";
        builder.Configuration["EventStore:ProjectionChanges:Transport"] = "Direct";
        builder.Configuration["EventStore:DataProtection:PersistToStateStore"] = "false";
        builder.Logging.ClearProviders();
        builder.Services.AddEventStore();
        builder.Services.AddEventStoreServer(builder.Configuration);
        builder.Services.AddEventStoreDomainQueryRouting();
        builder.Services.AddControllers().AddApplicationPart(typeof(QueriesController).Assembly);
        builder.Services.AddSingleton<IDomainServiceResolver, GatewayFixtureRoutesResolver>();
        builder.Services.AddSingleton<IRouteCatalogAuthority>(routes.ProjectCatalog!);
        builder.Services.Configure<RouteCatalogHostOptions>(options =>
            options.InvocationTransportFactory = _ => new GatewayFixtureLoopbackHandler(routes));
        var app = builder.Build();
        try
        {
            app.UseRouting();
            app.UseMiddleware<Hexalith.EventStore.Middleware.CorrelationIdMiddleware>();
            app.UseExceptionHandler();
            app.Use(async (context, next) =>
            {
                try { await next(context).ConfigureAwait(false); }
                catch (Exception exception)
                {
                    routes.CutoverGatewayFailure = exception.GetType().Name + "/" + exception.InnerException?.GetType().Name;
                    throw;
                }
            });
            app.UseEventStoreHttpHostSecurity();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            app.MapActorsHandlers().WithMetadata(EventStoreActorCallbackEndpointMetadata.Instance).RequireEventStoreChannel();
            var delivery = app.Services.GetRequiredService<IProjectionDeliveryStateStore>();
            (await delivery.ReadWriterProtocolAsync(token).ConfigureAwait(true)).ShouldBeNull();
            var cutover = app.Services.GetRequiredService<IProjectionDeliveryCutover>();
            (await cutover.ActivateAsync(new(WriterCommit, await ObserveStoresAsync("DW48_BACKUP", token).ConfigureAwait(true), true, true, true), token).ConfigureAwait(true))
                .ShouldBe(ProjectionDeliveryCutoverStatus.Activated);
            await app.StartAsync(token).ConfigureAwait(true);
            return app;
        }
        catch
        {
            await app.DisposeAsync().ConfigureAwait(true);
            throw;
        }
    }

    /// <summary>Proves an authenticated first publication starting with ordinary native command delivery.</summary>
    [Fact]
    public Task NativeFirstSetupOwner() => RunNativeFirstSetupOwnerAsync(null);

    private static async Task RunNativeFirstSetupOwnerAsync(string? scenario)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("DW48_APP_PORT") is not null, "Requires the owned native sidecar fixture.");
        await WithCutoverFixtureAsync(async (gateway, projects, folders, conversations, routes, heads, tenant, replayTenant, now, _, http) =>
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            string project = UniqueIdHelper.GenerateSortableUniqueStringId();
            const string domain = "projects";
            var identity = new AggregateIdentity(tenant, domain, project);
            var services = gateway.Services;
            var delivery = services.GetRequiredService<IProjectionDeliveryStateStore>();
            var lifecycle = services.GetRequiredService<IProjectionLifecycleGateway>();
            var actor = services.GetRequiredService<IActorProxyFactory>().CreateActorProxy<IAggregateActor>(new ActorId(identity.ActorId), nameof(AggregateActor));
            var refresher = services.GetRequiredService<INamedProjectionCatalogRefresher>();
            (await refresher.RefreshAsync(new(domain, "process", tenant, domain, "v1"), token).ConfigureAwait(true)).ShouldBeTrue();
            var catalog = services.GetRequiredService<INamedProjectionRouteCatalog>().Current.Entries.Single(entry => entry.Domain == domain);
            catalog.SourceGuardCapabilities.Keys.ShouldBe([SetupRoute]);
            catalog.OrdinaryProjectionTypes.Order().ShouldBe([SetupRoute, Sibling]);
            await SeedCutoverConversationAsync(conversations, tenant, "bound-conversation", project, now).ConfigureAwait(true);
            await SeedCutoverFoldersAsync(folders, heads, tenant, now, [project]).ConfigureAwait(true);
            using var admin = new HttpClient { BaseAddress = new Uri(gateway.Urls.Single()) };
            admin.DefaultRequestHeaders.Authorization = new("Bearer", HumanToken(tenant, false, nativeOperator: true));
            using var reader = new HttpClient { BaseAddress = admin.BaseAddress };
            reader.DefaultRequestHeaders.Authorization = new("Bearer", HumanToken(tenant, false));
            string Diagnostics() => routes.CutoverGatewayFailure + " " + string.Join(" ", routes.TransportResponses
                .Where(route => route.StartsWith("projects:", StringComparison.Ordinal) || route.StartsWith("eventstore:", StringComparison.Ordinal)));
            async Task SubmitAsync(string operation, object payload, int sequence)
            {
                string message = UniqueIdHelper.GenerateSortableUniqueStringId();
                var command = new SubmitCommandRequest(message, tenant, domain, project, operation,
                    JsonSerializer.SerializeToElement(payload, JsonSerializerOptions.Web));
                using var response = await admin.PostAsJsonAsync("/api/v1/commands", command, token).ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.Accepted, Diagnostics());
                for (int attempt = 0; attempt < 150; attempt++)
                {
                    if ((await delivery.ReadAsync(identity, SetupRoute, token).ConfigureAwait(true)).State?.LastDeliveredSequence == sequence
                        && (await delivery.ReadAsync(identity, Sibling, token).ConfigureAwait(true)).State?.LastDeliveredSequence == sequence)
                        return;
                    await Task.Delay(100, token).ConfigureAwait(true);
                }
                Assert.Fail($"No ordinary completion at {sequence}. Native sequence {await actor.GetCurrentSequenceAsync().ConfigureAwait(true)}. {Diagnostics()}");
            }
            await SubmitAsync(ProjectsServerModule.CreateProjectCommandType, new { name = "Fixture" }, 2).ConfigureAwait(true);
            bool pending = scenario == "historical-pending-folderless";
            bool partial = scenario == "partial";
            int expected = pending ? 2 : partial ? 5 : 4;
            if (!pending)
            {
                await SubmitAsync(ProjectsServerModule.SetProjectFolderCommandType, new { requestSchemaVersion = "v1", operation = "set",
                    projectId = project, folderId = "folder-" + project, folderMetadata = new ProjectFolderMetadata("Folder") }, 3).ConfigureAwait(true);
                if (partial)
                    await SubmitAsync(ProjectsServerModule.LinkMemoryCommandType, new { requestSchemaVersion = "v1", operation = "link",
                        projectId = project, memoryReferenceId = UniqueIdHelper.GenerateSortableUniqueStringId(),
                        memoryMetadata = new ProjectMemoryReferenceMetadata("Reference") }, 4).ConfigureAwait(true);
                await SubmitAsync(ProjectsServerModule.UpdateProjectSetupCommandType, new { requestSchemaVersion = "v1",
                    setup = ProjectSetup.Empty with { Goals = ["fixture"], ExcludedSourceKinds = partial ? [ProjectContextSourceKind.Memory] : [] } },
                    expected).ConfigureAwait(true);
            }

            var source = await actor.InspectSourceProofAsync().ConfigureAwait(true);
            var head = source.Proof.ShouldNotBeNull();
            head.HeadSequence.ShouldBe(expected);
            var events = new List<ProjectionEventDto>();
            if (scenario is not null)
            {
                // Populate only the retained journal from the admitted native events. Both SDK rows already exist.
                var journal = projects.Services.GetRequiredService<IProjectProjectionStore>();
                var history = services.GetRequiredService<ProjectionSourceGuardHistoryReader>();
                await foreach (var page in history.ReadPagesAsync(identity, SourceProofCodec.CreateSeed(identity, head.SourceIncarnation),
                    head, 256, token).ConfigureAwait(true))
                {
                    for (int i = 0; i < page.Readable.Length; i++)
                    {
                        var stored = page.Stored[i];
                        events.Add(page.Readable[i]);
                        var metadata = new EventMetadata(stored.MessageId, stored.AggregateId, stored.AggregateType, stored.TenantId,
                            stored.Domain, stored.SequenceNumber, stored.GlobalPosition, stored.Timestamp, stored.CorrelationId,
                            stored.CausationId, stored.UserId, stored.DomainServiceVersion, stored.EventTypeName, stored.MetadataVersion,
                            stored.SerializationFormat);
                        await journal.AppendAsync(new(metadata, page.Readable[i].Payload, null), token).ConfigureAwait(true);
                    }
                }
                events.Count.ShouldBe(expected);
            }
            var baseline = await delivery.ReadAsync(identity, SetupRoute, token).ConfigureAwait(true);
            baseline.State.ShouldNotBeNull().SchemaVersion.ShouldBe(1);
            baseline.WriterProtocolV2Active.ShouldBeTrue();
            baseline.SourceGuard.ShouldBeNull();
            baseline.State.LastCompletedMessageId.ShouldBe(head.HeadMessageId);
            using var sidecar = new HttpClient { BaseAddress = new Uri(http) };
            async Task<string> FingerprintAsync(string store, string key)
            {
                using var response = await sidecar.GetAsync("v1.0/state/" + store + "/" + Uri.EscapeDataString(key), token).ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.OK, Diagnostics());
                var digest = SHA256.HashData(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(true));
                string etag = response.Headers.GetValues("ETag").Single();
                etag.ShouldNotBeNullOrWhiteSpace();
                return Convert.ToHexStringLower(digest) + "-" + etag;
            }
            async Task<string[]> SiblingAsync() =>
            [
                await FingerprintAsync("statestore", ProjectReadModelKeys.Detail(tenant, project)).ConfigureAwait(true),
                await FingerprintAsync("statestore", ProjectReadModelKeys.Index(tenant)).ConfigureAwait(true),
                await FingerprintAsync("statestore", ProjectionDeliveryStateKeys.GetStateKey(identity, Sibling)).ConfigureAwait(true),
            ];
            string[] sibling = await SiblingAsync().ConfigureAwait(true);
            var siblingLifecycle = await lifecycle.ReadSnapshotAsync(identity, Sibling, token).ConfigureAwait(true);
            var query = new SubmitQueryRequest(tenant, domain, project, ProjectsServerModule.GetConversationStartSetupQueryType,
                Payload: JsonSerializer.SerializeToElement(new GetConversationStartSetupQuery(project) { ConversationId = "bound-conversation" }, JsonSerializerOptions.Web));
            var observations = new List<object>();
            async Task CheckQueryAsync(bool current, bool selected = true)
            {
                int bearers = routes.BearerCount;
                int prior = routes.SignedSetupProofs.Count;
                int inspections = routes.SignedSetupInspections.Count;
                string snapshot = await ObserveStoresAsync("DW48_SNAPSHOT", token).ConfigureAwait(true);
                using var response = await reader.PostAsJsonAsync("/api/v1/queries", query, token).ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.OK, Diagnostics());
                var result = (await response.Content.ReadFromJsonAsync<SubmitQueryResponse>(token).ConfigureAwait(true))!.Payload
                    .Deserialize<ConversationStartSetupResponse>(JsonSerializerOptions.Web)!;
                string after = await ObserveStoresAsync("DW48_SNAPSHOT", token).ConfigureAwait(true);
                after.ShouldBe(snapshot);
                routes.BearerCount.ShouldBe(bearers);
                var phase = await lifecycle.ReadSnapshotAsync(identity, SetupRoute, token).ConfigureAwait(true);
                var signedInspections = routes.SignedSetupInspections.Skip(inspections).ToArray();
                signedInspections.Any().ShouldBe(selected, Diagnostics());
                signedInspections.All(status => status == HttpStatusCode.OK).ShouldBeTrue(Diagnostics());
                observations.Add(new { before = snapshot, signedInspections, after, phase = phase.Phase.ToString(), phase.Revision,
                    response = result.Snapshot.ResponseState.ToString(), freshness = result.Setup?.Freshness.ToString(),
                    signedProofCount = routes.SignedSetupProofs.Count - prior });
                (await actor.InspectSourceProofAsync().ConfigureAwait(true)).ShouldBe(source);
                if (!current)
                {
                    result.Snapshot.ResponseState.ShouldBe(ConversationStartResponseState.Unavailable);
                    result.Setup.ShouldBeNull();
                    routes.SignedSetupProofs.Count.ShouldBe(prior);
                    return;
                }
                result.Snapshot.ResponseState.ShouldBe(pending ? ConversationStartResponseState.Unavailable
                    : partial ? ConversationStartResponseState.Partial : ConversationStartResponseState.Complete,
                    $"Inspections {signedInspections.Length} signed results {routes.SignedSetupProofs.Count - prior} " + Diagnostics());
                result.Snapshot.ProjectVersion.ShouldBe(head.HeadSequence);
                if (pending)
                {
                    result.Setup.ShouldBeNull();
                    result.Snapshot.RecoveryActions.ShouldBe(["PollTask"]);
                }
                else
                {
                    var setup = result.Setup.ShouldNotBeNull();
                    setup.ProjectId.ShouldBe(project);
                    setup.Freshness.ShouldBe(ProjectContextFreshness.Fresh);
                    setup.Goals.SequenceEqual(["fixture"]).ShouldBeTrue();
                }
                var signed = routes.SignedSetupProofs.Skip(prior).ToArray();
                signed.Length.ShouldBeGreaterThanOrEqualTo(2);
                var active = await delivery.ReadAsync(identity, SetupRoute, token).ConfigureAwait(true);
                var owner = active.State!.GuardEvidence!.OwnerProof;
                owner.Selection.MessageId.ShouldBe(head.HeadMessageId);
                string selectionKey = ConversationStartSetupProjectionHandler.SelectionKey(tenant, project);
                var persisted = await sidecar.GetFromJsonAsync<ConversationStartSetupProjectionSelection>(
                    "v1.0/state/" + ConversationStartSetupProjectionHandler.StoreName + "/" + Uri.EscapeDataString(selectionKey), token)
                    .ConfigureAwait(true);
                persisted.ShouldNotBeNull().ProjectionOwner.ShouldBe(owner.Selection);
                foreach (ProjectionCurrentProof proof in signed)
                {
                    proof.Source.ShouldBe(SourceProofCodec.ToNative(head));
                    proof.Owner.ShouldBe(owner);
                    proof.CatalogFingerprint.ShouldBe(catalog.CatalogFingerprint);
                }
            }

            await CheckQueryAsync(false, selected: false).ConfigureAwait(true);
            string backup = await ObserveStoresAsync("DW48_BACKUP", token).ConfigureAwait(true);
            string binary = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(typeof(ProjectionDeliveryCutover).Assembly.Location, token).ConfigureAwait(true)));
            string[] roles = ["append", "immediate", "poller", "retry", "reconciliation", "rebuild", "erasure"];
            var request = new ProjectionSourceGuardQualificationRequestBody(head.HeadSequence, head.SourceIncarnation, null,
                WriterCommit, backup, ProjectionSourceGuard.ApprovedSpecSha256, true, true, true,
                roles.Select(role => new ProjectionSourceGuardWriterInventory(role, WriterCommit, binary, true)).ToArray());
            string prefix = $"/api/v1/admin/projections/{tenant}/source-guard/projects/{project}/{SetupRoute}/";
            async Task MaintainAsync(string operation)
            {
                using var response = await admin.PostAsJsonAsync(prefix + operation, request, token).ConfigureAwait(true);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    var problem = await response.Content.ReadFromJsonAsync<JsonElement>(token).ConfigureAwait(true);
                    string? reason = problem.TryGetProperty("reasonCode", out var value) ? value.GetString() : null;
                    Assert.Fail($"{operation} returned {(int)response.StatusCode} {reason} {Diagnostics()}");
                }
                var result = (await response.Content.ReadFromJsonAsync<ProjectionSourceGuardQualificationResponse>(token).ConfigureAwait(true))!;
                result.PreservedSequence.ShouldBe(head.HeadSequence);
                result.Qualified.ShouldBe(operation != "publish-first-owner");
                result.Activated.ShouldBe(operation == "activate");
                (await SiblingAsync().ConfigureAwait(true)).ShouldBe(sibling);
                (await lifecycle.ReadSnapshotAsync(identity, Sibling, token).ConfigureAwait(true)).ShouldBe(siblingLifecycle);
                (await delivery.ReadAsync(identity, Sibling, token).ConfigureAwait(true)).SourceGuard.ShouldBeNull();
                (await actor.InspectSourceProofAsync().ConfigureAwait(true)).ShouldBe(source);
            }
            using (var denied = await reader.PostAsJsonAsync(prefix + "publish-first-owner", request, token).ConfigureAwait(true))
                denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            await MaintainAsync("publish-first-owner").ConfigureAwait(true);
            (await delivery.ReadAsync(identity, SetupRoute, token).ConfigureAwait(true)).Etag.ShouldBe(baseline.Etag);
            await CheckQueryAsync(false).ConfigureAwait(true);
            await MaintainAsync("qualify").ConfigureAwait(true);
            await MaintainAsync("activate").ConfigureAwait(true);
            await CheckQueryAsync(true).ConfigureAwait(true);
            if (scenario is not null)
            {
                routes.SignedSetupProofs.Clear();
                string snapshot = await ObserveStoresAsync("DW48_SNAPSHOT", token).ConfigureAwait(true);
                await ObserveCutoverCellAsync(gateway, projects, folders, conversations, routes, heads, tenant, replayTenant, now,
                    new ProjectionRequest(tenant, domain, project, [.. events]), http, "conversation-start", scenario).ConfigureAwait(true);
                (await ObserveStoresAsync("DW48_SNAPSHOT", token).ConfigureAwait(true)).ShouldBe(snapshot);
            }
            string rebuild = UniqueIdHelper.GenerateSortableUniqueStringId();
            (await lifecycle.BeginRebuildAsync(identity, SetupRoute, rebuild, token).ConfigureAwait(true)).ShouldBeTrue();
            try { await CheckQueryAsync(false).ConfigureAwait(true); }
            finally { (await lifecycle.CompleteRebuildAsync(identity, SetupRoute, rebuild, token).ConfigureAwait(true)).ShouldBeTrue(); }
            (await SiblingAsync().ConfigureAwait(true)).ShouldBe(sibling);
            if (scenario is null) routes.HumanBearerForwarded.ShouldBeFalse();
            var evidence = new
            {
                writer = WriterCommit, binary, head.HeadSequence, catalog.CatalogFingerprint, observations,
                ordinarySetupSequence = baseline.State.LastDeliveredSequence,
                siblingSequence = (await delivery.ReadAsync(identity, Sibling, token).ConfigureAwait(true)).State!.LastDeliveredSequence,
                siblingLifecycle.Revision, siblingBefore = sibling, siblingAfter = await SiblingAsync().ConfigureAwait(true),
                signedProofCount = routes.SignedSetupProofs.Count, receipt = routes.SignedSetupProofs.First().Owner.ReceiptFingerprint,
                ordinary = "Unavailable", publishedBeforeActivation = "Unavailable", activated = pending ? "PollTask" : "Fresh", rebuilding = "Unavailable",
                noDomainWrites = true, siblingCheckpointsAndRowsUnchanged = true,
            };
            await File.WriteAllTextAsync(Path.Combine(Environment.GetEnvironmentVariable("DW48_EVIDENCE")!, "owner.json"),
                JsonSerializer.Serialize(evidence, JsonSerializerOptions.Web), token).ConfigureAwait(true);
        }, nativeOwner: true).ConfigureAwait(true);
    }
}
#endif
