namespace Hexalith.Projects.Server.Tests.Queries;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Server.Folders;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Shouldly;
using Xunit;

public sealed partial class SupportedProjectReadHttpTests
{
    /// <summary>The shared issuer fallback never grants a human direct advisory callback access.</summary>
    [Fact]
    public async Task AdvisoryCallbackRequiresTheEventStoreWorkloadAndOriginalCallerBinding()
    {
        using RSA rsa = RSA.Create(2048);
        RsaSecurityKey key = new(rsa) { KeyId = "projects-advisory-callback-fixture" };
        AdvisoryTestConversationDirectory conversations = new();
        ProjectReadTestFolders folders = new();
        AdvisoryGuardedReadStore store = new(new InMemoryReadModelStore());
        WebApplication app = await StartAsync(null, null, key, workload: true, conversations: conversations,
            configure: services =>
            {
                services.AddSingleton<IProjectFolderDirectory>(folders);
                services.AddSingleton<IReadModelStore>(store);
            }, includeAdvisoryQueries: true).ConfigureAwait(true);
        await using var lifetime = app.ConfigureAwait(true);
        app.Configuration.GetSection(EventStoreWorkloadAuthenticationDefaults.DedicatedJwtContractSection).Exists().ShouldBeFalse();
        CancellationToken token = TestContext.Current.CancellationToken;
        using HttpClient client = new() { BaseAddress = new Uri(app.Urls.Single()) };
        const string humanRoute = "/api/v1/projects/project-absent";
        using HttpResponseMessage anonymous = await client.GetAsync(humanRoute, token).ConfigureAwait(true);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(key));
        using HttpResponseMessage humanRead = await client.GetAsync(humanRoute, token).ConfigureAwait(true);
        // The bare fixture has no persisted Project to serve. Pin successful human policy admission,
        // without using the retained route's domain outcome as part of the callback control.
        humanRead.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        humanRead.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden);
        store.Reads.Clear();
        store.Writes.Clear();

        var catalog = await app.Services.GetRequiredService<IRouteCatalogAuthority>().ReadbackAsync(token).ConfigureAwait(true);
        client.DefaultRequestHeaders.Add(DaprAppChannelToken.HeaderName, app.Configuration[DaprAppChannelToken.ConfigurationKey].ShouldNotBeNull());
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.RootHeader, catalog.RootDigest);
        client.DefaultRequestHeaders.Add(RouteCatalogInvocationHandler.EpochHeader, catalog.Epoch.ToString(CultureInfo.InvariantCulture));
        QueryEnvelope query = new("tenant-a", "projects", "projects", ResolveProjectFromConversationQuery.QueryType,
            JsonSerializer.SerializeToUtf8Bytes(new ResolveProjectFromConversationQuery("conversation-a"), JsonSerializerOptions.Web),
            "advisory-boundary", "actor-1")
        {
            OriginalActorId = "actor-1", AuthenticatedWorkloadId = "operator-web", IsDelegated = true,
            DelegationId = "delegation-1", Scopes = ["projects.read", "projects.list"], Audience = [Audience],
        };
        using HttpResponseMessage direct = await client.PostAsJsonAsync("/query", query, token).ConfigureAwait(true);
        direct.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Authorization = null;
        client.DefaultRequestHeaders.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName,
            WorkloadToken(key, EventStoreWorkloadOperations.DomainServiceQuery));
        QueryCallerAuthority unverified = new("authenticated-caller", ["TenantOperator"], [ProjectAuthorizationGate.ReadProjectAction]);
        foreach (QueryCallerAuthority? authority in new QueryCallerAuthority?[] { null, unverified })
        {
            using HttpResponseMessage unbound = await client.PostAsJsonAsync("/query", query with { CallerAuthority = authority }, token).ConfigureAwait(true);
            unbound.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            QueryResult refusal = (await unbound.Content.ReadFromJsonAsync<QueryResult>(token).ConfigureAwait(true)).ShouldNotBeNull();
            refusal.ShouldBe(QueryResult.Failure("safe-denial"));
            conversations.Calls.ShouldBe(0);
            folders.Reads.ShouldBe(0);
            store.Reads.ShouldBeEmpty();
            store.Writes.ShouldBeEmpty();
        }
    }
}
