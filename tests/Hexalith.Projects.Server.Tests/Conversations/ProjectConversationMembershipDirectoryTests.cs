using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using Dapr.Client;

using Hexalith.Conversations.Client;
using Hexalith.Conversations.Contracts.Errors;
using Hexalith.Conversations.Contracts.Identifiers;
using Hexalith.Conversations.Contracts.Projections;
using Hexalith.Conversations.Contracts.Queries;
using Hexalith.Conversations.Contracts.Results;
using Hexalith.Conversations.Contracts.TrustStates;
using Hexalith.Conversations.Contracts.Versioning;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Projects.Server.Conversations;
using Hexalith.Projects.Server.Tests.Queries;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Shouldly;

using Xunit;

namespace Hexalith.Projects.Server.Tests.Conversations;

/// <summary>Verifies fail-closed active-lifecycle, scope, freshness, and cancellation behavior of <see cref="ProjectConversationMembershipDirectory"/>.</summary>
public sealed class ProjectConversationMembershipDirectoryTests
{
    private const string Tenant = "tenant-a";
    private const string Project = "project-a";
    private const string Conversation = "conversation-a";
    private const string Actor = "actor-a";
    private const string Correlation = "correlation-a";
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Direct path returns true only when identity, purpose, freshness, and exact "Open" lifecycle all match.</summary>
    [Fact]
    public async Task DirectPathReturnsTrueForExactOpenLifecycleWithValidNativeMembership()
    {
        StubMembershipConversationClient client = new((_, _) => Task.FromResult(
            ConversationClientResult<ConversationDetailResult>.Success(CreateNativeMembershipResult("Open"), HttpStatusCode.OK)));
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(client);

        bool result = await directory.IsCurrentMemberAsync(
            Tenant, Project, Conversation, Actor, Correlation, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.ShouldBeTrue();
        client.InvocationCount.ShouldBe(1);
        client.LastQuery.ShouldNotBeNull();
        client.LastQuery!.NativeMembershipOnly.ShouldBeTrue();
        client.LastQuery.AdvisoryMetadataOnly.ShouldBeFalse();
        client.LastQuery.TenantId.Value.ShouldBe(Tenant);
        client.LastQuery.ConversationId.Value.ShouldBe(Conversation);
        client.LastQuery.CallerPrincipalId.ShouldBe(Actor);
        client.LastQuery.CorrelationId.ShouldBe(Correlation);
    }

    /// <summary>Direct path returns false without throwing for every non-"Open", case-variant, empty, whitespace, or null lifecycle state.</summary>
    /// <param name="lifecycleState">The lifecycle value returned in <see cref="ConversationDetailsV1.LifecycleState"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Archived")]
    [InlineData("Closed")]
    [InlineData("Deleted")]
    [InlineData("Initializing")]
    [InlineData("open")]
    [InlineData("OPEN")]
    [InlineData("Open ")]
    public async Task DirectPathReturnsFalseForNonOpenLifecycleState(string? lifecycleState)
    {
        StubMembershipConversationClient client = new((_, _) => Task.FromResult(
            ConversationClientResult<ConversationDetailResult>.Success(CreateNativeMembershipResult(lifecycleState), HttpStatusCode.OK)));
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(client);

        bool result = await directory.IsCurrentMemberAsync(
            Tenant, Project, Conversation, Actor, Correlation, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.ShouldBeFalse();
        client.InvocationCount.ShouldBe(1);
    }

    /// <summary>Direct path fails closed when purpose, freshness, scope, payload, client availability, or transport fails.</summary>
    /// <param name="failureCase">The defect injected into the direct response or transport.</param>
    [Theory]
    [InlineData("wrong-purpose")]
    [InlineData("stale-outer")]
    [InlineData("stale-detail")]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-conversation")]
    [InlineData("wrong-project")]
    [InlineData("null-project")]
    [InlineData("null-details")]
    [InlineData("unsuccessful-client")]
    [InlineData("transport-exception")]
    [InlineData("unrelated-cancellation")]
    public async Task DirectPathFailsClosedForInvalidEvidenceOrNonCallerFailure(string failureCase)
    {
        StubMembershipConversationClient client = new((_, _) => failureCase switch
        {
            "wrong-purpose" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open") with { ReadPurpose = "conversation-detail" }, HttpStatusCode.OK)),
            "stale-outer" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", outerTrust: ProjectionTrustState.Stale), HttpStatusCode.OK)),
            "stale-detail" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", detailTrust: ProjectionTrustState.Stale), HttpStatusCode.OK)),
            "wrong-tenant" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", tenantId: "tenant-other"), HttpStatusCode.OK)),
            "wrong-conversation" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", conversationId: "conversation-other"), HttpStatusCode.OK)),
            "wrong-project" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", projectId: "project-other"), HttpStatusCode.OK)),
            "null-project" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", projectId: null), HttpStatusCode.OK)),
            "null-details" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                new ConversationDetailResult(
                    SchemaVersion.Current, ProjectionTrustState.Current, ProjectionFreshnessReasonCode.Current, null, "No details.")
                {
                    ReadPurpose = GetConversationQuery.NativeMembershipPurpose,
                }, HttpStatusCode.OK)),
            "unsuccessful-client" => Task.FromResult(ConversationClientResult<ConversationDetailResult>.Failure(
                new ConversationErrorResult(
                    [
                        new ConversationError(
                            SchemaVersion.Current,
                            ConversationErrorCode.CommandValidationFailed,
                            ConversationErrorCategory.Validation,
                            IsRetryable: false,
                            CorrelationId: Correlation),
                    ]),
                HttpStatusCode.ServiceUnavailable)),
            "transport-exception" => Task.FromException<ConversationClientResult<ConversationDetailResult>>(
                new InvalidOperationException("Simulated transport failure.")),
            "unrelated-cancellation" => Task.FromException<ConversationClientResult<ConversationDetailResult>>(
                new OperationCanceledException("Simulated internal timeout.")),
            _ => throw new InvalidOperationException($"Unknown case '{failureCase}'."),
        });
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(client);

        bool result = await directory.IsCurrentMemberAsync(
            Tenant, Project, Conversation, Actor, Correlation, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.ShouldBeFalse();
    }

    /// <summary>Direct path fails closed when no <see cref="IConversationClient"/> is registered.</summary>
    [Fact]
    public async Task DirectPathReturnsFalseWhenClientIsNull()
    {
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(null);

        bool result = await directory.IsCurrentMemberAsync(
            Tenant, Project, Conversation, Actor, Correlation, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.ShouldBeFalse();
    }

    /// <summary>Direct path fails closed when any required identity parameter is missing, even if the conversation is unassigned.</summary>
    /// <param name="tenantId">The requested tenant identifier.</param>
    /// <param name="projectId">The requested project identifier.</param>
    /// <param name="conversationId">The requested conversation identifier.</param>
    /// <param name="actorId">The requested original actor identifier.</param>
    [Theory]
    [InlineData(null, Project, Conversation, Actor)]
    [InlineData(" ", Project, Conversation, Actor)]
    [InlineData(Tenant, null, Conversation, Actor)]
    [InlineData(Tenant, " ", Conversation, Actor)]
    [InlineData(Tenant, Project, null, Actor)]
    [InlineData(Tenant, Project, Conversation, null)]
    public async Task DirectPathReturnsFalseWhenRequiredIdentityIsAbsent(
        string? tenantId, string? projectId, string? conversationId, string? actorId)
    {
        StubMembershipConversationClient client = new((_, _) => Task.FromResult(
            ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open", projectId: null), HttpStatusCode.OK)));
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(client);

        bool result = await directory.IsCurrentMemberAsync(
            tenantId!, projectId!, conversationId!, actorId!, Correlation, TestContext.Current.CancellationToken).ConfigureAwait(true);

        result.ShouldBeFalse();
        client.InvocationCount.ShouldBe(0);
    }

    /// <summary>Direct path propagates caller cancellation instead of returning false.</summary>
    [Fact]
    public async Task DirectPathPropagatesCallerCancellation()
    {
        using CancellationTokenSource cts = new();
        StubMembershipConversationClient client = new((_, token) =>
        {
            cts.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.FromResult(ConversationClientResult<ConversationDetailResult>.Success(
                CreateNativeMembershipResult("Open"), HttpStatusCode.OK));
        });
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(client);

        await Should.ThrowAsync<OperationCanceledException>(
            () => directory.IsCurrentMemberAsync(Tenant, Project, Conversation, Actor, Correlation, cts.Token)).ConfigureAwait(true);
    }

    /// <summary>Direct path propagates an already-cancelled caller token before invoking the client.</summary>
    [Fact]
    public async Task DirectPathPropagatesPreCancelledToken()
    {
        using CancellationTokenSource cts = new();
        await cts.CancelAsync().ConfigureAwait(true);
        ProjectConversationMembershipDirectory directory = CreateDirectDirectory(null);

        await Should.ThrowAsync<OperationCanceledException>(
            () => directory.IsCurrentMemberAsync(Tenant, Project, Conversation, Actor, Correlation, cts.Token)).ConfigureAwait(true);
    }

    /// <summary>Delegated path returns true only when identity, purpose, freshness, and exact "Open" lifecycle all match.</summary>
    [Fact]
    public async Task DelegatedPathReturnsTrueForExactOpenLifecycleWithValidNativeMembership()
    {
        int sends = 0;
        JsonElement responsePayload = JsonSerializer.SerializeToElement(CreateNativeMembershipResult("Open"), JsonSerializerOptions.Web);

        bool result = await ExecuteDelegatedAsync(
            async (message, token) =>
            {
                sends++;
                message.Method.ShouldBe(HttpMethod.Post);
                message.RequestUri!.AbsolutePath.ShouldBe("/v1.0/invoke/owner-gateway/method/api/v1/queries/owner-authority/workload");
                string body = await message.Content!.ReadAsStringAsync(token).ConfigureAwait(false);
                BoundOwnerQueryRequest bound = JsonSerializer.Deserialize<BoundOwnerQueryRequest>(body, JsonSerializerOptions.Web)!;
                bound.PrincipalId.ShouldBe(Actor);
                bound.Query.Tenant.ShouldBe(Tenant);
                bound.Query.Domain.ShouldBe("conversations");
                bound.Query.AggregateId.ShouldBe(Conversation);
                bound.Query.QueryType.ShouldBe(GetConversationQuery.QueryType);
                bound.Query.Payload.ShouldNotBeNull();
                bound.Query.Payload!.Value.GetProperty("conversationId").GetString().ShouldBe(Conversation);
                bound.Query.Payload.Value.GetProperty("nativeMembershipOnly").GetBoolean().ShouldBeTrue();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new SubmitQueryResponse("owner-correlation", responsePayload, true)),
                };
            }).ConfigureAwait(true);

        result.ShouldBeTrue();
        sends.ShouldBe(1);
    }

    /// <summary>Delegated path returns false without throwing for every non-"Open", case-variant, empty, whitespace, or null lifecycle state.</summary>
    /// <param name="lifecycleState">The lifecycle value serialized in the delegated Conversations payload.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Archived")]
    [InlineData("Closed")]
    [InlineData("Deleted")]
    [InlineData("Initializing")]
    [InlineData("open")]
    [InlineData("OPEN")]
    [InlineData("Open ")]
    public async Task DelegatedPathReturnsFalseForNonOpenLifecycleState(string? lifecycleState)
    {
        int sends = 0;
        JsonElement responsePayload = CreateSerializedMembershipPayload(lifecycleState);

        bool result = await ExecuteDelegatedAsync((_, _) =>
        {
            sends++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new SubmitQueryResponse("owner-correlation", responsePayload, true)),
            });
        }).ConfigureAwait(true);

        result.ShouldBeFalse();
        sends.ShouldBe(1);
    }

    /// <summary>Delegated path fails closed when lifecycleState is omitted from the JSON payload.</summary>
    [Fact]
    public async Task DelegatedPathReturnsFalseWhenLifecycleStatePropertyIsOmittedFromPayload()
    {
        JsonNode root = JsonSerializer.SerializeToNode(CreateNativeMembershipResult("Open"), JsonSerializerOptions.Web)!;
        root["details"]!.AsObject().Remove("lifecycleState");
        JsonElement payload = JsonSerializer.SerializeToElement(root, JsonSerializerOptions.Web);

        bool result = await ExecuteDelegatedAsync((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new SubmitQueryResponse("owner-correlation", payload, true)),
        })).ConfigureAwait(true);

        result.ShouldBeFalse();
    }

    /// <summary>Delegated path fails closed on mismatched caller identity, invalid evidence, HTTP errors, or non-caller cancellation.</summary>
    /// <param name="failureCase">The defect injected into the delegated request or response.</param>
    [Theory]
    [InlineData("caller-tenant-mismatch")]
    [InlineData("caller-actor-mismatch")]
    [InlineData("wrong-purpose")]
    [InlineData("stale-outer")]
    [InlineData("stale-detail")]
    [InlineData("wrong-project")]
    [InlineData("http-404")]
    [InlineData("http-503")]
    [InlineData("unrelated-cancellation")]
    public async Task DelegatedPathFailsClosedForInvalidEvidenceOrNonCallerFailure(string failureCase)
    {
        int sends = 0;
        string requestedTenant = failureCase == "caller-tenant-mismatch" ? "tenant-other" : Tenant;
        string requestedActor = failureCase == "caller-actor-mismatch" ? "actor-other" : Actor;

        bool result = await ExecuteDelegatedAsync(
            (_, _) =>
            {
                sends++;
                return failureCase switch
                {
                    "wrong-purpose" => Task.FromResult(OkGatewayResponse(
                        CreateNativeMembershipResult("Open") with { ReadPurpose = "conversation-detail" })),
                    "stale-outer" => Task.FromResult(OkGatewayResponse(
                        CreateNativeMembershipResult("Open", outerTrust: ProjectionTrustState.Stale))),
                    "stale-detail" => Task.FromResult(OkGatewayResponse(
                        CreateNativeMembershipResult("Open", detailTrust: ProjectionTrustState.Stale))),
                    "wrong-project" => Task.FromResult(OkGatewayResponse(
                        CreateNativeMembershipResult("Open", projectId: "project-other"))),
                    "http-404" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)),
                    "http-503" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)),
                    "unrelated-cancellation" => Task.FromException<HttpResponseMessage>(
                        new OperationCanceledException("Simulated internal timeout.")),
                    _ => Task.FromResult(OkGatewayResponse(CreateNativeMembershipResult("Open"))),
                };
            },
            requestedTenant: requestedTenant,
            requestedActor: requestedActor).ConfigureAwait(true);

        result.ShouldBeFalse();
        if (failureCase is "caller-tenant-mismatch" or "caller-actor-mismatch")
        {
            sends.ShouldBe(0);
        }
        else
        {
            sends.ShouldBe(1);
        }
    }

    /// <summary>Delegated path propagates caller cancellation instead of swallowing it as false.</summary>
    [Fact]
    public async Task DelegatedPathPropagatesCallerCancellation()
    {
        using CancellationTokenSource directoryCts = new();
        Exception? observed = null;

        _ = await ExecuteDelegatedAsync(
            (_, token) =>
            {
                directoryCts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.FromResult(OkGatewayResponse(CreateNativeMembershipResult("Open")));
            },
            invokeDirectory: async directory =>
            {
                observed = await Record.ExceptionAsync(
                    () => directory.IsCurrentMemberAsync(Tenant, Project, Conversation, Actor, Correlation, directoryCts.Token))
                    .ConfigureAwait(false);
                return false;
            }).ConfigureAwait(true);

        observed.ShouldNotBeNull();
        observed.ShouldBeAssignableTo<OperationCanceledException>();
    }

    /// <summary>Delegated path propagates an already-cancelled caller token before dispatching an owner query.</summary>
    [Fact]
    public async Task DelegatedPathPropagatesPreCancelledToken()
    {
        using CancellationTokenSource directoryCts = new();
        await directoryCts.CancelAsync().ConfigureAwait(true);
        int sends = 0;
        Exception? observed = null;

        _ = await ExecuteDelegatedAsync(
            (_, _) =>
            {
                sends++;
                return Task.FromResult(OkGatewayResponse(CreateNativeMembershipResult("Open")));
            },
            invokeDirectory: async directory =>
            {
                observed = await Record.ExceptionAsync(
                    () => directory.IsCurrentMemberAsync(Tenant, Project, Conversation, Actor, Correlation, directoryCts.Token))
                    .ConfigureAwait(false);
                return false;
            }).ConfigureAwait(true);

        observed.ShouldNotBeNull();
        observed.ShouldBeAssignableTo<OperationCanceledException>();
        sends.ShouldBe(0);
    }

    private static ProjectConversationMembershipDirectory CreateDirectDirectory(IConversationClient? client)
        => new(client, static () => throw new InvalidOperationException("Delegated transport should not be invoked without VerifiedQueryCaller."), new HttpContextAccessor());

    private static ConversationDetailResult CreateNativeMembershipResult(
        string? lifecycleState,
        string tenantId = Tenant,
        string conversationId = Conversation,
        string? projectId = Project,
        ProjectionTrustState? outerTrust = null,
        ProjectionTrustState? detailTrust = null)
    {
        ProjectionTrustState resolvedOuter = outerTrust ?? ProjectionTrustState.Current;
        ProjectionTrustState resolvedDetail = detailTrust ?? ProjectionTrustState.Current;
        ProjectionFreshnessV1 freshness = new(
            SchemaVersion.Current,
            "native-cursor",
            17,
            Now,
            Now,
            TimeSpan.Zero,
            resolvedDetail != ProjectionTrustState.Current,
            resolvedDetail,
            resolvedDetail == ProjectionTrustState.Current
                ? ProjectionFreshnessReasonCode.Current
                : ProjectionFreshnessReasonCode.StaleThresholdExceeded);
        ConversationDetailsV1 details = new(
            SchemaVersion.Current,
            new TenantId(tenantId),
            new ConversationId(conversationId),
            freshness,
            lifecycleState!,
            ProjectId: projectId is null ? null : new ProjectId(projectId));
        return new ConversationDetailResult(
            SchemaVersion.Current,
            resolvedOuter,
            resolvedOuter == ProjectionTrustState.Current
                ? ProjectionFreshnessReasonCode.Current
                : ProjectionFreshnessReasonCode.StaleThresholdExceeded,
            details,
            "Native membership evidence is available.")
        {
            ReadPurpose = GetConversationQuery.NativeMembershipPurpose,
        };
    }

    private static JsonElement CreateSerializedMembershipPayload(string? lifecycleState)
    {
        JsonNode root = JsonSerializer.SerializeToNode(CreateNativeMembershipResult("Open"), JsonSerializerOptions.Web)!;
        root["details"]!["lifecycleState"] = lifecycleState is null ? null : JsonValue.Create(lifecycleState);
        return JsonSerializer.SerializeToElement(root, JsonSerializerOptions.Web);
    }

    private static HttpResponseMessage OkGatewayResponse(ConversationDetailResult result)
        => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new SubmitQueryResponse(
                "owner-correlation",
                JsonSerializer.SerializeToElement(result, JsonSerializerOptions.Web),
                true)),
        };

    private static async Task<bool> ExecuteDelegatedAsync(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        string requestedTenant = Tenant,
        string requestedActor = Actor,
        Func<IProjectConversationMembershipDirectory, Task<bool>>? invokeDirectory = null)
    {
        using RSA signingKey = RSA.Create(2048);
        using OwnerQueryTestHttpHandler handler = new(send);
        OwnerQueryTestAssertionIssuer issuer = new("outbound-workload-assertion");
        QueryEnvelope original = new(
            Tenant,
            "projects",
            "projects",
            DelegatedDirectoryTestQueryHandler.Route,
            "{}"u8.ToArray(),
            Correlation,
            Actor)
        {
            OriginalActorId = Actor,
            AuthenticatedWorkloadId = "chatbot",
            IsDelegated = true,
            DelegationId = "delegation-a",
            Scopes = ["projects.read"],
            Audience = ["projects-read-audience"],
            CallerAuthority = new("authenticated-caller", ["ProjectUser"], ["projects.read"]),
        };

        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:WorkloadIssuer:Workload"] = "projects",
            ["Authentication:BoundStreamRead:PrivateKey"] = Convert.ToBase64String(signingKey.ExportPkcs8PrivateKey()),
            ["Authentication:QueryAuthority:GatewayWorkloadId"] = "owner-gateway",
        });
        builder.Services.AddProjectsServer();
        builder.Services.AddSingleton<DaprClient>(_ => new DaprClientBuilder().UseHttpEndpoint("http://127.0.0.1:1").Build());
        builder.Services.AddSingleton<TimeProvider>(new ProjectReadTestClock(Now));
        builder.Services.AddSingleton<IWorkloadAssertionIssuer>(issuer);
        builder.Services.AddHttpClient(Options.DefaultName).ConfigurePrimaryHttpMessageHandler(() => handler);
        builder.Services.RemoveAll<IDomainQueryHandler>();

        bool observed = false;
        IProjectConversationMembershipDirectory? directory = null;
        builder.Services.AddSingleton<IDomainQueryHandler>(new DelegatedDirectoryTestQueryHandler(async token =>
        {
            observed = invokeDirectory is not null
                ? await invokeDirectory(directory!).ConfigureAwait(false)
                : await directory!.IsCurrentMemberAsync(
                    requestedTenant, Project, Conversation, requestedActor, Correlation, token).ConfigureAwait(false);
            return QueryResult.FromPayload(JsonSerializer.SerializeToElement(observed, JsonSerializerOptions.Web));
        }));

        ServiceProvider provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var providerLifetime = provider.ConfigureAwait(false);
        directory = provider.GetRequiredService<IProjectConversationMembershipDirectory>();
        directory.ShouldBeOfType<ProjectConversationMembershipDirectory>();

        AsyncServiceScope scope = provider.CreateAsyncScope();
        await using var scopeLifetime = scope.ConfigureAwait(false);
        IHttpContextAccessor accessor = provider.GetRequiredService<IHttpContextAccessor>();
        List<Claim> claims =
        [
            new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "owner-gateway"),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
            .. QueryCallerAuthorityBinding.Bind(original).Select(pair => new Claim(pair.Key, pair.Value)),
        ];
        DefaultHttpContext http = new()
        {
            RequestServices = scope.ServiceProvider,
            User = new(new ClaimsIdentity(claims, "Workload")),
        };
        http.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] = "originating-gateway-assertion";
        accessor.HttpContext = http;
        try
        {
            QueryResult queryResult = await DomainQueryDispatcher.ExecuteAsync(
                scope.ServiceProvider, original, TestContext.Current.CancellationToken).ConfigureAwait(false);
            queryResult.Success.ShouldBeTrue(queryResult.ErrorMessage);
            VerifiedQueryCaller.Get(http).ShouldBeNull();
            return observed;
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }
}
