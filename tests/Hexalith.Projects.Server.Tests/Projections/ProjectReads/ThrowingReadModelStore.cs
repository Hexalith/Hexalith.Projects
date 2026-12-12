namespace Hexalith.Projects.Server.Tests.Projections.ProjectReads;

using Hexalith.EventStore.Client.Projections;

/// <summary>Throws on read-model store lookups to verify handler failures surface as explicit Indeterminate outcomes.</summary>
internal sealed class ThrowingReadModelStore : IReadModelStore
{
    /// <inheritdoc/>
    public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
        where TValue : class
        => Task.FromException<ReadModelEntry<TValue>>(new InvalidOperationException("store-fault"));

    /// <inheritdoc/>
    public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
        where TValue : class
        => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
        where TValue : class
        => Task.FromResult(false);
}
