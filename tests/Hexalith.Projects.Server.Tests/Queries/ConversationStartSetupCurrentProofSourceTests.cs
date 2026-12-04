// <copyright file="ConversationStartSetupCurrentProofSourceTests.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Queries;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.Projects.Server.Queries;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Shouldly;

using Xunit;

/// <summary>Exercises the actual signed setup owner client with the host's request-scoped SDK lifetime.</summary>
public sealed class ConversationStartSetupCurrentProofSourceTests
{
    [Fact]
    public async Task ResolvedSingletonUsesEachRequestsScopedSdkClientAndSendsOnlySignedExactOwnerQuery()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using RSA rsa = RSA.Create(2048);
        DateTimeOffset now = SupportedProjectReadFixture.EventTime;
        string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        var owner = new ProjectionOwnerSelection(1, "tenant-a", "projects", "project-a", "conversation-start-setup",
            "owner", "generation", 2, "head-2", "batch-2", "freshness");
        var proof = new ProjectionCurrentProof(new NativeSourceProof(1, owner.TenantId, owner.Domain, owner.AggregateId,
            "01ARZ3NDEKTSV4RRFFQ69G5FAV", 2, "head-2", new string('a', 64), 1, false),
            new(owner, "receipt", "fingerprint"), new string('b', 64));
        var captured = new System.Collections.Concurrent.ConcurrentQueue<BoundOwnerQueryRequest>();
        var loop = WebApplication.CreateSlimBuilder();
        loop.WebHost.UseUrls("http://127.0.0.1:0");
        await using var receiver = loop.Build();
        receiver.MapPost("/v1.0/invoke/eventstore/method/api/v1/queries/owner-authority/workload", (BoundOwnerQueryRequest query, HttpContext context) =>
        {
            if (context.Request.Headers.Authorization.Count != 0
                || context.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] != "next-hop-assertion"
                || !BoundOwnerQueryProof.Verify(query, context.Request.Headers[BoundOwnerQueryProof.HeaderName].Single(),
                    "projects", publicKey, now)) return Results.Forbid();
            captured.Enqueue(query);
            return Results.Json(new SubmitQueryResponse("owner-correlation", JsonSerializer.SerializeToElement(proof, JsonSerializerOptions.Web)));
        });
        await receiver.StartAsync(token);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:WorkloadIssuer:Workload"] = "projects",
            ["Authentication:BoundStreamRead:PrivateKey"] = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey()),
        });
        builder.Services.AddProjectsServer().AddProjectsServerRuntimeInfrastructure();
        builder.Services.RemoveAll<DaprClient>();
        builder.Services.AddSingleton<DaprClient>(_ => new DaprClientBuilder().UseHttpEndpoint(receiver.Urls.Single()).Build());
        builder.Services.RemoveAll<IWorkloadAssertionIssuer>();
        builder.Services.AddSingleton<IWorkloadAssertionIssuer>(new OwnerQueryTestAssertionIssuer("next-hop-assertion"));
        builder.Services.AddSingleton<TimeProvider>(new ProjectReadTestClock(now));
        int clientsCreated = 0;
        builder.Services.RemoveAll<DelegatedOwnerQueryClient>();
        builder.Services.AddScoped(provider =>
        {
            clientsCreated++;
            return ActivatorUtilities.CreateInstance<DelegatedOwnerQueryClient>(provider);
        });
        builder.Services.RemoveAll<IDomainQueryHandler>();
        builder.Services.AddSingleton<IDomainQueryHandler>(provider => new DelegatedDirectoryTestQueryHandler(async ct =>
        {
            var received = await provider.GetRequiredService<IConversationStartSetupCurrentProofSource>()
                .InspectAsync(owner, ct).ConfigureAwait(false);
            return QueryResult.FromPayload(JsonSerializer.SerializeToElement(received, JsonSerializerOptions.Web));
        }));
        await using var root = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        root.GetRequiredService<IConversationStartSetupCurrentProofSource>().ShouldBeOfType<ConversationStartSetupCurrentProofSource>();
        clientsCreated.ShouldBe(0);
        IHttpContextAccessor accessor = root.GetRequiredService<IHttpContextAccessor>();
        foreach (string actor in new[] { "actor-a", "actor-b" })
        {
            await using var scope = root.CreateAsyncScope();
            var original = new QueryEnvelope(owner.TenantId, owner.Domain, owner.AggregateId, DelegatedDirectoryTestQueryHandler.Route,
                "{}"u8.ToArray(), "request-correlation", actor)
            {
                OriginalActorId = actor, AuthenticatedWorkloadId = "chatbot", IsDelegated = true,
                DelegationId = "delegation", Scopes = ["projects.read"], Audience = ["projects-read-audience"],
                CallerAuthority = new("authenticated-caller", ["ProjectUser"], ["projects.read"]),
            };
            var http = new DefaultHttpContext
            {
                RequestServices = scope.ServiceProvider,
                User = new(new ClaimsIdentity([
                    new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "eventstore"),
                    new(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery),
                    .. QueryCallerAuthorityBinding.Bind(original).Select(pair => new Claim(pair.Key, pair.Value)),
                ], "Workload")),
            };
            http.Request.Headers[EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName] = "originating-gateway-assertion";
            http.Request.Headers.Authorization = "Bearer must-not-forward";
            accessor.HttpContext = http;
            try
            {
                QueryResult result = await DomainQueryDispatcher.ExecuteAsync(scope.ServiceProvider, original, token);
                result.Success.ShouldBeTrue(result.ErrorMessage);
                result.GetPayload().Deserialize<ProjectionCurrentProof>(JsonSerializerOptions.Web).ShouldBe(proof);
                captured.TryDequeue(out var sent).ShouldBeTrue();
                sent!.PrincipalId.ShouldBe(actor);
                sent.OriginatingQuery!.OriginalActorId.ShouldBe(actor);
                sent.OriginatingAssertion.ShouldBe("originating-gateway-assertion");
                sent.Query.QueryType.ShouldBe(InspectProjectionCurrentQuery.QueryType);
                sent.Query.Tenant.ShouldBe(owner.TenantId);
                sent.Query.Domain.ShouldBe(owner.Domain);
                sent.Query.AggregateId.ShouldBe(owner.AggregateId);
                sent.Query.Payload!.Value.Deserialize<InspectProjectionCurrentQuery>(JsonSerializerOptions.Web)!.Selection.ShouldBe(owner);
            }
            finally { accessor.HttpContext = null; }
        }
        clientsCreated.ShouldBe(2);
        captured.ShouldBeEmpty();
        await receiver.StopAsync(token);
    }
}
