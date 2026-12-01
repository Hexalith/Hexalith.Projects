using Hexalith.EventStore.Testing.Integration;

namespace Hexalith.Projects.Platform.IntegrationTests;

/// <summary>
/// Consumes the runner-owned Platform topology handoff from <c>HEXALITH_TEST_ENVIRONMENT_PATH</c>
/// for Story 7.1 native qualification without starting or stopping infrastructure.
/// </summary>
public sealed class PlatformEnvironmentFixture : AspireTopologyFixtureBase
{
    /// <inheritdoc />
    protected override IReadOnlyList<TestEnvironmentEndpoint> Resources =>
    [
        new("eventstore", "eventstore", "http", TimeSpan.FromSeconds(30)),
        new("projects", "projects", "http", TimeSpan.FromSeconds(30)),
        new("redis", "projects", "tcp", TimeSpan.FromSeconds(30), Authenticated: false),
    ];

    /// <summary>Gets the bounded authenticated EventStore gateway client supplied by the descriptor.</summary>
    public HttpClient Gateway => Client("eventstore");

    /// <summary>Gets the bounded authenticated Projects domain executable client supplied by the descriptor.</summary>
    public HttpClient ProjectsDomain => Client("projects");
}
