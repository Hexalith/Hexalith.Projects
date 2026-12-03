namespace Hexalith.Projects.Server.Tests.Queries;

using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Folders;
using Hexalith.Projects.Server.Queries;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

/// <summary>Exercises the SDK's bound query receiver with the actual Projects advisory handler in both build modes.</summary>
public sealed class BoundProjectAdvisoryQueryTests
{
    /// <summary>Refuses the original administrator flag even after the SDK clears it.</summary>
    /// <param name="originalAdmin">The administrator flag bound to the wire envelope.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdvisoryQueryUsesTheOriginalBoundAdministratorFlag(bool originalAdmin)
    {
        const string tenant = "tenant-a";
        const string project = "project-a";
        const string conversation = "conversation-a";
        const string gateway = "eventstore";
        SupportedProjectReadFixture fixture = await SupportedProjectReadFixture.CreateAsync(chatbot: true);
        await fixture.SeedAsync(project);
        AdvisoryGuardedReadStore store = new(fixture.Store);
        AdvisoryTestConversationDirectory owner = new();
        string indexKey = ProjectReadModelKeys.Index(tenant);
        string detailKey = ProjectReadModelKeys.Detail(tenant, project);
        int keyCount = fixture.Store.Count;
        byte[] indexBefore = fixture.Store.SnapshotRaw(ProjectReadModelKeys.StoreName, indexKey).ShouldNotBeNull();
        byte[] detailBefore = fixture.Store.SnapshotRaw(ProjectReadModelKeys.StoreName, detailKey).ShouldNotBeNull();

        QueryEnvelope original = fixture.Query(new ResolveProjectFromConversationQuery(conversation)) with
        {
            QueryType = ResolveProjectFromConversationQuery.QueryType,
            CallerAuthority = new("authenticated-caller", ["ProjectUser"], [ProjectAuthorizationGate.ReadProjectAction]),
            IsGlobalAdmin = originalAdmin,
        };
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration["Authentication:JwtBearer:Audience"] = original.Audience!.Single();
        builder.Configuration["Authentication:JwtBearer:Issuer"] = "https://projects-advisory.test";
        builder.Configuration["Authentication:QueryAuthority:GatewayWorkloadId"] = gateway;
        builder.AddProjectsDomainService();
        GatewayFixtureCatalogComposition.AddProjectsReceiver(builder, tenant, includeAdvisoryQueries: true);
        builder.Services.AddSingleton(fixture.Gate);
        builder.Services.AddSingleton(fixture.DataProtection);
        builder.Services.AddSingleton<TimeProvider>(fixture.Clock);
        builder.Services.AddSingleton<IReadModelStore>(store);
        builder.Services.AddSingleton<IProjectFolderDirectory>(fixture.Folders);
        builder.Services.AddSingleton<IProjectAdvisoryConversationDirectory>(owner);
        WebApplication app = builder.Build();
        await using var appLifetime = app.ConfigureAwait(true);
        app.MapEventStoreDomainService();

        // Begin at the receiver with the claims supplied by workload authentication. The source-only
        // transport test separately covers issuing and authenticating those claims over HTTP.
        List<Claim> claims =
        [
            new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, gateway),
            new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
            new(RouteCatalogSurfacePolicy.ClaimType, "service"),
            .. QueryCallerAuthorityBinding.Bind(original).Select(pair => new Claim(pair.Key, pair.Value)),
        ];
        AsyncServiceScope scope = app.Services.CreateAsyncScope();
        await using var scopeLifetime = scope.ConfigureAwait(true);
        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Single(route => route.RoutePattern.RawText == "/query");
        CancellationToken token = TestContext.Current.CancellationToken;
        var catalog = await scope.ServiceProvider.GetRequiredService<IRouteCatalogAuthority>().ReadbackAsync(token);
        DefaultHttpContext http = new()
        {
            RequestServices = scope.ServiceProvider,
            User = new(new ClaimsIdentity(claims, "Workload")),
            RequestAborted = token,
        };
        http.SetEndpoint(endpoint);
        http.Features.Set<IHttpRequestBodyDetectionFeature>(new ProjectQueryTestRequestBodyFeature());
        using MemoryStream requestBody = new(JsonSerializer.SerializeToUtf8Bytes(original, SupportedProjectReadFixture.Json));
        using MemoryStream responseBody = new();
        http.Request.Method = HttpMethods.Post;
        http.Request.Path = "/query";
        http.Request.ContentType = "application/json";
        http.Request.ContentLength = requestBody.Length;
        http.Request.Body = requestBody;
        http.Request.Headers[RouteCatalogInvocationHandler.RootHeader] = catalog.RootDigest;
        http.Request.Headers[RouteCatalogInvocationHandler.EpochHeader] = catalog.Epoch.ToString(CultureInfo.InvariantCulture);
        http.Response.Body = responseBody;

        List<(bool? Original, bool? Normalized)> scopeChecks = [];
        fixture.Authorization.Decision = request =>
        {
            if (request.ProjectId is null)
            {
                VerifiedQueryCaller? caller = VerifiedQueryCaller.Get(http);
                scopeChecks.Add((caller?.OriginalQuery.IsGlobalAdmin, caller?.Query.IsGlobalAdmin));
            }

            return EventStoreAuthorizationValidationResult.Allowed(fixture.Authorization.Watermark);
        };
        IHttpContextAccessor accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = http;
        try
        {
            await endpoint.RequestDelegate.ShouldNotBeNull()(http);
            VerifiedQueryCaller.Get(http).ShouldBeNull();
        }
        finally
        {
            accessor.HttpContext = null;
        }

        QueryResult result = JsonSerializer.Deserialize<QueryResult>(responseBody.ToArray(), SupportedProjectReadFixture.Json).ShouldNotBeNull();
        if (originalAdmin)
        {
            http.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
            scopeChecks.ShouldBe([(true, false)]);
            result.ShouldBe(QueryResult.Failure(QueryAdapterFailureReason.InvalidEnvelope));
            owner.Calls.ShouldBe(0);
            fixture.Folders.Reads.ShouldBe(0);
            store.Reads.ShouldBeEmpty();
        }
        else
        {
            scopeChecks.ShouldBe([(false, false), (false, false)]);
            http.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
            result.Success.ShouldBeTrue(result.ErrorMessage);
            var advisory = SupportedProjectReadFixture.Payload<ProjectAdvisoryResolutionResponse>(result);
            advisory.Result.ShouldBe(ResolutionResult.SingleCandidate);
            advisory.Incomplete.ShouldBeFalse();
            advisory.Candidates.ShouldHaveSingleItem().ProjectId.ShouldBe(project);
            owner.Calls.ShouldBeGreaterThan(0);
            fixture.Folders.Reads.ShouldBeGreaterThan(0);
            store.Reads.ShouldContain(indexKey);
            store.Reads.ShouldContain(detailKey);
        }

        store.Writes.ShouldBeEmpty();
        fixture.Store.Count.ShouldBe(keyCount);
        fixture.Store.SnapshotRaw(ProjectReadModelKeys.StoreName, indexKey).ShouldBe(indexBefore);
        fixture.Store.SnapshotRaw(ProjectReadModelKeys.StoreName, detailKey).ShouldBe(detailBefore);
    }
}
