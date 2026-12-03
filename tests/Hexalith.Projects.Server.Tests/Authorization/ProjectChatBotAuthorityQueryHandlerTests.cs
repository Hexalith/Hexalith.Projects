using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Folders.Contracts;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Server.Queries;
using Hexalith.Projects.Server.Tests.Queries;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

using FoldersClient = Hexalith.Folders.Client.Generated.IClient;
using FoldersGeneratedClient = Hexalith.Folders.Client.Generated.Client;

namespace Hexalith.Projects.Server.Tests.Authorization;

/// <summary>Exercises the current Project stream, verified caller, SDK owner hop, and receiver mapping.</summary>
public sealed class ProjectChatBotAuthorityQueryHandlerTests
{
    private static readonly DateTimeOffset EventTime = new(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Expiry = EventTime.AddHours(1);
    private static readonly AggregateIdentity Project = new("tenant-alpha", "projects", "project-a");
    private static readonly string AllowedEvidence = JsonSerializer.Serialize(new FolderOwnerReadResult(FolderOwnerReadOutcome.Allowed)
    {
        Evidence = new("native-permission-revisions", "3", "3", EventTime, EventTime),
    }, JsonSerializerOptions.Web);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CurrentExactGrantAndVerifiedFolderReadAllowUntilFolderRevocation(bool delegatedOwnerOrigin)
    {
        QueryEnvelope query = Envelope();
        if (delegatedOwnerOrigin)
        {
            query = query with
            {
                CallerAuthority = InheritedAuthority(true, "delegation-a"),
            };
        }

        using RSA signingKey = RSA.Create(2048);
        var clock = new ProjectReadTestClock(EventTime);
        int sends = 0;
        var issuer = new OwnerQueryTestAssertionIssuer("projects-owner-assertion");
        // Assertions inside the HTTP stub would be converted to denial by the adapter. Capture
        // the actual request instead and assert it after both the allow and deny reach the receiver.
        List<(string Route, BoundOwnerQueryRequest Request, string Proof, string Assertion, bool HasBearer)> requests = [];
        using var owner = new OwnerQueryTestHttpHandler(async (message, token) =>
        {
            sends++;
            var request = await message.Content!.ReadFromJsonAsync<BoundOwnerQueryRequest>(token).ConfigureAwait(false);
            requests.Add((message.RequestUri!.AbsolutePath, request!,
                message.Headers.GetValues(BoundOwnerQueryProof.HeaderName).Single(),
                message.Headers.GetValues(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName).Single(),
                message.Headers.Authorization is not null));
            return sends == 1
                ? OwnerReply(HttpStatusCode.OK, AllowedEvidence)
                : OwnerReply(HttpStatusCode.NotFound, """{"reason":"private-owner-detail"}""");
        });

        IReadOnlyList<(int Status, QueryResult Result)> responses = await DispatchAsync(
            [query, query], Read(), clock, owner, signingKey, issuer);

        responses[0].Status.ShouldBe(StatusCodes.Status200OK);
        QueryResult allowed = responses[0].Result;
        allowed.Success.ShouldBeTrue();
        allowed.Metadata!.Provenance.ShouldBe(QueryResponseProvenance.HandlerComputed);
        allowed.GetPayload().Deserialize<ProjectChatBotAuthorityResult>(JsonSerializerOptions.Web).ShouldBe(
            new("tenant-alpha", "actor-alpha", "project-a", "RecordGovernedNote", "human", "Ui", true,
                "grant-a", 2, "observation-1", EventTime, Expiry));
        ShouldBeSafeDenial(responses[1]);

        requests.Count.ShouldBe(2);
        foreach (var sent in requests)
        {
            sent.Route.ShouldBe("/v1.0/invoke/owner-gateway/method/api/v1/queries/owner-authority/workload");
            sent.Assertion.ShouldBe("projects-owner-assertion");
            sent.HasBearer.ShouldBeFalse();
            sent.Request.PrincipalId.ShouldBe("actor-alpha");
            sent.Request.Query.Tenant.ShouldBe("tenant-alpha");
            sent.Request.Query.Domain.ShouldBe("folders");
            sent.Request.Query.AggregateId.ShouldBe("folder-a");
            sent.Request.Query.QueryType.ShouldBe(FolderOwnerReadQuery.QueryType);
            sent.Request.Query.Payload!.Value.GetRawText().ShouldBe("{}");
            sent.Request.OriginatingAssertion.ShouldBe("original-gateway-assertion");
            JsonSerializer.Serialize(sent.Request.OriginatingQuery, JsonSerializerOptions.Web)
                .ShouldBe(JsonSerializer.Serialize(query, JsonSerializerOptions.Web));
            string publicKey = Convert.ToBase64String(signingKey.ExportSubjectPublicKeyInfo());
            BoundOwnerQueryProof.Verify(sent.Request, sent.Proof, "projects", publicKey, EventTime).ShouldBeTrue();
            BoundOwnerQueryProof.Verify(sent.Request with { PrincipalId = "other-actor" }, sent.Proof,
                "projects", publicKey, EventTime).ShouldBeFalse();
        }

        issuer.Requests.Count.ShouldBe(2);
        issuer.Requests.ShouldAllBe(request => request.Audience == "owner-gateway" &&
            request.Operation == EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery);
    }

    [Theory]
    [InlineData("absent-project")]
    [InlineData("absent-grant")]
    [InlineData("revoked-grant")]
    [InlineData("expired-grant")]
    [InlineData("archived-project")]
    [InlineData("absent-folder")]
    [InlineData("pending-folder")]
    [InlineData("invalid-folder")]
    [InlineData("actor-mismatch")]
    [InlineData("operation-mismatch")]
    [InlineData("actor-class-mismatch")]
    [InlineData("origin-mismatch")]
    [InlineData("unverified-caller")]
    [InlineData("unusable-caller-origin")]
    [InlineData("missing-inherited-context")]
    [InlineData("inherited-not-delegated")]
    [InlineData("inherited-missing-delegation-id")]
    [InlineData("missing-original-assertion")]
    public async Task MissingGrantFolderOrVerifiedDelegationHasTheSameSafe404(string denial)
    {
        QueryEnvelope query = denial switch
        {
            "actor-mismatch" => Envelope(actor: "actor-beta"),
            "operation-mismatch" => Envelope(operation: "project-conversation"),
            "actor-class-mismatch" => Envelope(actorClass: "ai"),
            "origin-mismatch" => Envelope(origin: "Mcp"),
            "unverified-caller" => Envelope() with { CallerAuthority = null },
            "unusable-caller-origin" => Envelope() with { CallerAuthority = new("bound-owner-query", [], []) },
            "missing-inherited-context" => Envelope() with { CallerAuthority = new("delegated-owner-query", [], ["projects.read"]) },
            "inherited-not-delegated" => Envelope() with { CallerAuthority = InheritedAuthority(false, null) },
            "inherited-missing-delegation-id" => Envelope() with { CallerAuthority = InheritedAuthority(true, null) },
            _ => Envelope(),
        };
        var clock = new ProjectReadTestClock(denial == "expired-grant" ? Expiry : EventTime);
        int sends = 0;
        var issuer = new OwnerQueryTestAssertionIssuer("projects-owner-assertion");
        int reads = 0;
        using var owner = new OwnerQueryTestHttpHandler((_, _) =>
        {
            sends++;
            return Task.FromResult(OwnerReply(HttpStatusCode.OK, AllowedEvidence));
        });

        ShouldBeSafeDenial((await DispatchAsync([query], () => { reads++; return Read(denial); }, clock, owner, issuer: issuer,
            hasOriginalAssertion: denial != "missing-original-assertion")).Single());
        sends.ShouldBe(0);
        issuer.Requests.ShouldBeEmpty();
        if (denial is "unverified-caller" or "unusable-caller-origin" or "missing-inherited-context"
            or "inherited-not-delegated" or "inherited-missing-delegation-id")
        {
            reads.ShouldBe(0);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"outcome":1}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":2}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":"allowed"}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":0,"Outcome":1}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":99}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":0}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":0,"evidence":{}}""")]
    [InlineData(HttpStatusCode.OK, """{"outcome":0,"evidence":{"permissionVersion":"r1","resourceVersion":"1","resourceWatermark":"1","lastVerifiedAt":"2026-12-03T10:00:01Z","authorizedAt":"2026-12-03T10:00:00Z"}}""")]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"outcome":0}""")]
    public async Task NoncurrentOrMalformedOwnerEvidenceHasTheSameSafe404(HttpStatusCode status, string payload)
    {
        int sends = 0;
        using var owner = new OwnerQueryTestHttpHandler((_, _) =>
        {
            sends++;
            return Task.FromResult(OwnerReply(status, payload));
        });

        ShouldBeSafeDenial((await DispatchAsync([Envelope()], Read(), new(EventTime), owner)).Single());
        sends.ShouldBe(1);
    }

    [Fact]
    public async Task GrantExpiringDuringAnAllowedFolderReadHasTheSameSafe404()
    {
        var clock = new ProjectReadTestClock(EventTime);
        int sends = 0;
        using var owner = new OwnerQueryTestHttpHandler((_, _) =>
        {
            sends++;
            clock.Now = Expiry;
            return Task.FromResult(OwnerReply(HttpStatusCode.OK, AllowedEvidence));
        });

        ShouldBeSafeDenial((await DispatchAsync([Envelope()], Read(), clock, owner)).Single());
        sends.ShouldBe(1);
    }

    [Theory]
    [InlineData("revoked-grant")]
    [InlineData("archived-in-flight")]
    [InlineData("replacement-folder")]
    [InlineData("absent-project")]
    public async Task ChangedOrUnavailableProjectHeadDuringFolderReadHasTheSameSafe404(string changed)
    {
        AuthoritativeStreamReadResult source = Read();
        List<string> steps = [];
        using var owner = new OwnerQueryTestHttpHandler(async (_, _) =>
        {
            steps.Add("folder-start");
            await Task.Yield();
            source = Read(changed);
            steps.Add("folder-finish");
            return OwnerReply(HttpStatusCode.OK, AllowedEvidence);
        });

        ShouldBeSafeDenial((await DispatchAsync([Envelope()], () => { steps.Add("project-read"); return source; },
            new(EventTime), owner)).Single());
        steps.ShouldBe(["project-read", "folder-start", "folder-finish", "project-read"]);
    }

    [Fact]
    public async Task PriorFolderReplacementUsesTheNewBindingEvenIfTheOldFolderWouldAllow()
    {
        List<string> targets = [];
        using var owner = new OwnerQueryTestHttpHandler(async (message, token) =>
        {
            BoundOwnerQueryRequest? request = await message.Content!.ReadFromJsonAsync<BoundOwnerQueryRequest>(token).ConfigureAwait(false);
            string target = request!.Query.AggregateId;
            targets.Add(target);
            return target == "folder-a"
                ? OwnerReply(HttpStatusCode.OK, AllowedEvidence)
                : OwnerReply(HttpStatusCode.NotFound, """{"reason":"private-owner-detail"}""");
        });

        ShouldBeSafeDenial((await DispatchAsync([Envelope()], Read("replacement-folder"), new(EventTime), owner)).Single());
        targets.ShouldBe(["folder-b"]);
    }

    private static Task<IReadOnlyList<(int Status, QueryResult Result)>> DispatchAsync(
        IReadOnlyList<QueryEnvelope> queries, AuthoritativeStreamReadResult source, ProjectReadTestClock clock,
        OwnerQueryTestHttpHandler owner, RSA? key = null, OwnerQueryTestAssertionIssuer? issuer = null)
        => DispatchAsync(queries, () => source, clock, owner, key, issuer);

    private static async Task<IReadOnlyList<(int Status, QueryResult Result)>> DispatchAsync(
        IReadOnlyList<QueryEnvelope> queries, Func<AuthoritativeStreamReadResult> read, ProjectReadTestClock clock,
        OwnerQueryTestHttpHandler owner, RSA? key = null, OwnerQueryTestAssertionIssuer? issuer = null,
        bool hasOriginalAssertion = true)
    {
        using RSA? generatedKey = key is null ? RSA.Create(2048) : null;
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:WorkloadIssuer:Workload"] = "projects",
            ["Authentication:BoundStreamRead:PrivateKey"] = Convert.ToBase64String((key ?? generatedKey!).ExportPkcs8PrivateKey()),
            ["Authentication:QueryAuthority:GatewayWorkloadId"] = "owner-gateway",
        });
        using var direct = new ProjectFolderDirectoryResponseHandler([]);
        using var directHttp = new HttpClient(direct) { BaseAddress = new Uri("http://folders.test/") };
        int directResolutions = 0;
        builder.Services.AddProjectsServer();
        builder.Services.AddSingleton<FoldersClient>(_ =>
        {
            directResolutions++;
            return new FoldersGeneratedClient(directHttp);
        });
        builder.Services.AddSingleton<DaprClient>(_ => new DaprClientBuilder().UseHttpEndpoint("http://127.0.0.1:1").Build());
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddSingleton<IWorkloadAssertionIssuer>(issuer ?? new OwnerQueryTestAssertionIssuer("projects-owner-assertion"));
        builder.Services.AddHttpClient(Options.DefaultName).ConfigurePrimaryHttpMessageHandler(() => owner);
        builder.Services.RemoveAll<IDomainQueryHandler>();
        builder.Services.AddTransient<IDomainQueryHandler, ProjectChatBotAuthorityQueryHandler>();
        builder.Services.AddSingleton<IAuthoritativeEventStreamReader>(ProjectAuthorityReaderFixture.FromReader(read));
        ServiceProvider provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var lifetime = provider.ConfigureAwait(false);
        var policy = new ProjectsQueryResponsePolicy();
        var results = new List<(int, QueryResult)>();
        IHttpContextAccessor accessor = provider.GetRequiredService<IHttpContextAccessor>();
        CancellationToken token = TestContext.Current.CancellationToken;
        foreach (QueryEnvelope query in queries)
        {
            AsyncServiceScope scope = provider.CreateAsyncScope();
            await using var scopeLifetime = scope.ConfigureAwait(false);
            List<Claim> claims =
            [
                new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "owner-gateway"),
                new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
            ];
            if (query.CallerAuthority is not null)
                claims.AddRange(QueryCallerAuthorityBinding.Bind(query).Select(pair => new Claim(pair.Key, pair.Value)));
            var http = new DefaultHttpContext
            {
                RequestServices = scope.ServiceProvider,
                User = new(new ClaimsIdentity(claims, "Workload")),
            };
            http.Request.Headers.Authorization = "Bearer direct-caller-sentinel";
            if (hasOriginalAssertion)
                http.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] = "original-gateway-assertion";

            accessor.HttpContext = http;
            try
            {
                QueryResult result = await DomainQueryDispatcher.ExecuteAsync(scope.ServiceProvider, query, token).ConfigureAwait(false);
                VerifiedQueryCaller.Get(http).ShouldBeNull();
                IResult response = policy.CreateResponse(query, result);
                results.Add((response.ShouldBeAssignableTo<IStatusCodeHttpResult>().StatusCode!.Value,
                    response.ShouldBeAssignableTo<IValueHttpResult>().Value.ShouldBeOfType<QueryResult>()));
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }

        direct.RequestPaths.ShouldBeEmpty();
        directResolutions.ShouldBe(0);
        return results;
    }

    private static void ShouldBeSafeDenial((int Status, QueryResult Result) response)
    {
        response.Status.ShouldBe(StatusCodes.Status404NotFound);
        response.Result.ShouldBe(QueryResult.Failure("Forbidden"));
    }

    private static HttpResponseMessage OwnerReply(HttpStatusCode status, string payload)
        => new(status) { Content = JsonContent.Create(new SubmitQueryResponse("owner-correlation", JsonSerializer.Deserialize<JsonElement>(payload))) };

    private static AuthoritativeStreamReadResult Read(string? scenario = null)
    {
        if (scenario == "absent-project")
            return new(null, "unobserved");

        string? folder = scenario switch
        {
            "absent-folder" or "pending-folder" => null,
            "invalid-folder" => "unsafe/folder-id",
            _ => "folder-a",
        };
        List<StreamReadEvent> events = [];
        Add(new ProjectCreated("tenant-alpha", "project-a", "Project", null, null,
            scenario == "archived-project" ? ProjectLifecycle.Archived : ProjectLifecycle.Active,
            "issuer", "corr-create", "task-create", "message-create", "fingerprint-create", EventTime) { FolderId = folder });
        if (scenario == "pending-folder")
        {
            Add(new ProjectFolderCreationPending("tenant-alpha", "project-a", "Project",
                "folder_create_external_unavailable", true, "issuer", "corr-create", "task-create",
                "message-pending", "fingerprint-pending", EventTime));
        }

        if (scenario != "absent-grant")
        {
            Add(new ProjectChatBotAuthorityGranted("tenant-alpha", "project-a", "actor-alpha",
                "RecordGovernedNote", "human", "Ui", "grant-a", Expiry, "issuer",
                "corr-grant", "task-grant", "message-grant", "fingerprint-grant", EventTime));
        }

        if (scenario == "revoked-grant")
        {
            Add(new ProjectChatBotAuthorityRevoked("tenant-alpha", "project-a", "actor-alpha",
                "RecordGovernedNote", "human", "Ui", "grant-a", "issuer", "corr-revoke", "task-revoke",
                "message-revoke", "fingerprint-revoke", EventTime));
        }

        if (scenario == "replacement-folder")
        {
            Add(new ProjectFolderSet("tenant-alpha", "project-a", "folder-b", new("Replacement"), "issuer",
                "corr-replace", "task-replace", "message-replace", "fingerprint-replace", EventTime));
        }

        if (scenario == "archived-in-flight")
        {
            Add(new ProjectArchived("tenant-alpha", "project-a", ProjectLifecycle.Archived, "issuer",
                "corr-archive", "task-archive", "message-archive", "fingerprint-archive", EventTime));
        }

        return new(new(Project, events.Count, EventTime, events, "observation-1"), null);

        void Add(object payload) => events.Add(new(events.Count + 1, payload.GetType().FullName!,
            JsonSerializer.SerializeToUtf8Bytes(payload, JsonSerializerOptions.Web), "json", 1, $"message-{events.Count + 1}",
            null, null, EventTime, "issuer"));
    }

    private static QueryEnvelope Envelope(string actor = "actor-alpha", string operation = "RecordGovernedNote",
        string actorClass = "human", string origin = "Ui")
        => new("tenant-alpha", "projects", "project-a", ResolveProjectChatBotAuthority.QueryType,
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                TenantId = "tenant-alpha", PrincipalId = actor, ProjectId = "project-a", Operation = operation,
                ActorClass = actorClass, Origin = origin, FolderId = "not-the-project-folder",
            }, JsonSerializerOptions.Web), "corr-query", actor)
        {
            AuthenticatedWorkloadId = "chatbot", IsDelegated = true, OriginalActorId = actor, DelegationId = "delegation-a",
            Scopes = ["projects.read"], Audience = ["hexalith-eventstore"], CallerAuthority = new("authenticated-caller", [], ["projects.read"]),
        };

    private static QueryCallerAuthority InheritedAuthority(bool delegated, string? delegationId)
        => new("delegated-owner-query", [], ["projects.read"])
        {
            OriginatingContext = new("actor-alpha", "chatbot", delegated, delegationId, ["projects.read"], ["hexalith-eventstore"]),
        };
}
