namespace Hexalith.Projects.Server.Tests.Queries;

using System.Net;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.Projects.Server.Folders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

/// <summary>Verifies the comparison fixture's faultable client registrations without an external sidecar.</summary>
public sealed class GatewayFixtureOwnerHttpClientsTests
{
    /// <summary>Each owner fault is sent once, and the next request is not affected by it.</summary>
    /// <param name="clientName">The fixture client whose resilience is disabled.</param>
    [Theory]
    [InlineData(nameof(Hexalith.Conversations.Client.IConversationClient))]
    [InlineData(FoldersV1ProjectReadDirectory.ClientName)]
    [InlineData(nameof(Hexalith.Folders.Client.Generated.IClient))]
    [InlineData("")] // The factory default client used by delegated queries.
    public async Task OwnerFaultUsesOneAttemptAndDoesNotAffectTheNextRequest(string clientName)
    {
        var services = new ServiceCollection();
        services.ConfigureHttpClientDefaults(static client => client.AddStandardResilienceHandler(options =>
        {
            options.Retry.Delay = TimeSpan.Zero;
            options.Retry.MaxRetryAttempts = 1;
        }));
        int attempts = 0;
        bool injectFault = true;
        OwnerQueryTestHttpHandler CreateLoopback() => new((_, _) =>
        {
            attempts++;
            return Task.FromResult(new HttpResponseMessage(injectFault ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK));
        });

        const string unaffectedClientName = nameof(IEventStoreGatewayClient);
        services.AddHttpClient(Options.DefaultName).ConfigurePrimaryHttpMessageHandler(CreateLoopback);
        services.AddHttpClient(unaffectedClientName).ConfigurePrimaryHttpMessageHandler(CreateLoopback);
        GatewayFixtureOwnerHttpClients.Configure(services, CreateLoopback);

        await using ServiceProvider provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using HttpClient owner = factory.CreateClient(clientName);
        using HttpClient unaffected = factory.CreateClient(unaffectedClientName);
        Uri requestUri = new("http://fixture-owner/query");
        CancellationToken token = TestContext.Current.CancellationToken;

        using HttpResponseMessage injected = await owner.GetAsync(requestUri, token);
        injected.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        attempts.ShouldBe(1);

        injectFault = false;
        using HttpResponseMessage recovered = await owner.GetAsync(requestUri, token);
        recovered.StatusCode.ShouldBe(HttpStatusCode.OK);
        attempts.ShouldBe(2);

        injectFault = true;
        using HttpResponseMessage control = await unaffected.GetAsync(requestUri, token);
        control.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        attempts.ShouldBe(4);
    }
}
