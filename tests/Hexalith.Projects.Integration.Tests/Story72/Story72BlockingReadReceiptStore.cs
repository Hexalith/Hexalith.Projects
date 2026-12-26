#if SUPPORTED_PROJECT_READ_SOURCE
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;

namespace Hexalith.Projects.Integration.Tests.Story72;

/// <summary>Pauses an already confirmed read before its EventStore task-row CAS reaches the store.</summary>
internal sealed class Story72BlockingReadReceiptStore(IReadModelStore store, Func<CancellationToken, Task> beforeReceipt) : IReadModelStore
{
    private const string AdmissionKeyPrefix = "durable-task-admission-v1-";

    /// <inheritdoc />
    public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
        where TValue : class
        => store.GetAsync<TValue>(storeName, key, cancellationToken);

    /// <inheritdoc />
    public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
        where TValue : class
        => store.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> TrySaveAsync<TValue>(
        string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
        where TValue : class
    {
        if (key.StartsWith(AdmissionKeyPrefix, StringComparison.Ordinal)
            && JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web) is JsonObject row
            && row["execution"]?["progress"]?["receipts"] is JsonArray { Count: 2 }
            && row["execution"]?["progress"]?["status"]?.GetValue<string>() == "Running")
        {
            await beforeReceipt(cancellationToken).ConfigureAwait(false);
        }

        return await store.TrySaveAsync(storeName, key, value, etag, cancellationToken).ConfigureAwait(false);
    }
}
#endif
