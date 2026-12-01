using System.Net;

using Shouldly;

using StackExchange.Redis;

namespace Hexalith.Projects.Platform.IntegrationTests;

/// <summary>
/// Story 7.1 native Platform qualification tests that consume <c>HEXALITH_TEST_ENVIRONMENT_PATH</c>
/// and emit a native TRX report through Microsoft.Testing.Platform.
/// </summary>
/// <param name="fixture">The runner-owned Platform environment handoff.</param>
/// <param name="output">The native TRX diagnostic output channel.</param>
public sealed class Story71PlatformBindingsTests(PlatformEnvironmentFixture fixture, ITestOutputHelper output) : IClassFixture<PlatformEnvironmentFixture>
{
    /// <summary>
    /// Verifies that the composed <c>projects/domain</c> executable and EventStore gateway report ready
    /// and that the runner-supplied isolated Redis store persists and reads back run-scoped state.
    /// </summary>
    /// <returns>A task representing the asynchronous qualification check.</returns>
    [Fact]
    public async Task ProjectsDomainAndEventStoreBindingsAreReadyWithOwnedPersistenceAsync()
    {
        using CancellationTokenSource bound = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken,
            fixture.Descriptor.RequestCancellation);
        bound.CancelAfter(TimeSpan.FromSeconds(30));

        fixture.Descriptor.RunId.ShouldNotBeNullOrWhiteSpace();
        fixture.Descriptor.SyntheticTenantId.ShouldNotBeNullOrWhiteSpace();
        fixture.Descriptor.DataIsolationId.ShouldNotBeNullOrWhiteSpace();

        using HttpResponseMessage projectsReady = await fixture.ProjectsDomain.GetAsync("/ready", bound.Token).ConfigureAwait(true);
        projectsReady.StatusCode.ShouldBe(HttpStatusCode.OK);

        using HttpResponseMessage gatewayReady = await fixture.Gateway.GetAsync("/ready", bound.Token).ConfigureAwait(true);
        gatewayReady.StatusCode.ShouldBe(HttpStatusCode.OK);

        Uri redisEndpoint = fixture.Descriptor.GetEndpoint("redis", "projects", "tcp");
        ConfigurationOptions options = new()
        {
            EndPoints = { { redisEndpoint.Host, redisEndpoint.Port } },
            ConnectTimeout = 5000,
            SyncTimeout = 5000,
            AsyncTimeout = 5000,
            AbortOnConnectFail = true,
            AllowAdmin = false,
        };

        using ConnectionMultiplexer redis = await ConnectionMultiplexer.ConnectAsync(options).WaitAsync(bound.Token).ConfigureAwait(true);
        IDatabase store = redis.GetDatabase();
        string key = fixture.Descriptor.DataIsolationId + ":story-7-1-binding:" + fixture.Descriptor.SyntheticTenantId;
        string expectedValue = fixture.Descriptor.RunId + ":" + fixture.Descriptor.SyntheticTenantId;

        (await store.StringSetAsync(key, expectedValue, TimeSpan.FromMinutes(10), When.NotExists).WaitAsync(bound.Token).ConfigureAwait(true)).ShouldBeTrue();
        (await store.StringGetAsync(key).WaitAsync(bound.Token).ConfigureAwait(true)).ToString().ShouldBe(expectedValue);

        output.WriteLine($"story-7-1-native-suite: runId={fixture.Descriptor.RunId} tenant={fixture.Descriptor.SyntheticTenantId} isolation={fixture.Descriptor.DataIsolationId}");
    }

    /// <summary>
    /// Verifies that the composed EventStore gateway rejects anonymous command-status requests.
    /// </summary>
    /// <returns>A task representing the asynchronous authorization check.</returns>
    [Fact]
    public async Task EventStoreGatewayRefusesAnonymousCommandStatusAsync()
    {
        using CancellationTokenSource bound = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken,
            fixture.Descriptor.RequestCancellation);
        bound.CancelAfter(TimeSpan.FromSeconds(30));

        Uri gatewayEndpoint = fixture.Descriptor.GetEndpoint("eventstore", "eventstore", "http");
        using HttpClient anonymous = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false })
        {
            BaseAddress = gatewayEndpoint,
        };

        using HttpResponseMessage response = await anonymous.GetAsync(
            "/api/v1/commands/status/01J00000000000000000000000",
            bound.Token).ConfigureAwait(true);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
