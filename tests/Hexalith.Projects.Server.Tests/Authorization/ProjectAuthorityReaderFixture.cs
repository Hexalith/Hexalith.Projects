using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.Projects.Server.Tests.Authorization;

internal sealed class ProjectAuthorityReaderFixture : IAuthoritativeEventStreamReader
{
    private readonly Func<AuthoritativeStreamReadResult> _read;

    internal ProjectAuthorityReaderFixture(AuthoritativeStreamReadResult result) : this(() => result)
    {
    }

    private ProjectAuthorityReaderFixture(Func<AuthoritativeStreamReadResult> read) => _read = read;

    internal static ProjectAuthorityReaderFixture FromReader(Func<AuthoritativeStreamReadResult> read) => new(read);

    public Task<AuthoritativeStreamReadResult> ReadAsync(AggregateIdentity identity, CancellationToken cancellationToken = default)
    {
        AuthoritativeStreamReadResult result = _read();
        return Task.FromResult(result.Stream?.Identity == identity ? result : new AuthoritativeStreamReadResult(null, "scope-mismatch"));
    }
}
