#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;

/// <summary>
/// Isolated admission-store adapter that adds private intent to the same CAS as the platform admission.
/// The pinned platform has no atomic custom admission payload. Its typed reader ignores this additive
/// member. Every subsequent Setup progress CAS through this adapter preserves the member verbatim.
/// </summary>
internal sealed class ProjectSetupTaskStore(
    IReadModelStore store, string? newAdmissionKey = null, ProjectSetupTaskBinding? newIntent = null) : IReadModelStore
{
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
        if (!key.StartsWith(ProjectSetupUpdateWorkflow.AdmissionKeyPrefix, StringComparison.Ordinal))
        {
            return await store.TrySaveAsync(storeName, key, value, etag, cancellationToken).ConfigureAwait(false);
        }

        ReadModelEntry<JsonObject> current = await store.GetAsync<JsonObject>(storeName, key, cancellationToken).ConfigureAwait(false);
        if ((current.ETag ?? string.Empty) != etag)
        {
            return false;
        }

        JsonNode? intent = current.Value?[ProjectSetupUpdateWorkflow.IntentProperty]?.DeepClone()
            ?? (key == newAdmissionKey && newIntent is not null
                ? JsonSerializer.SerializeToNode(newIntent, JsonSerializerOptions.Web)
                : null);
        if (intent is null || JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web) is not JsonObject row)
        {
            throw new InvalidOperationException("The private Setup task intent is unavailable.");
        }

        row[ProjectSetupUpdateWorkflow.IntentProperty] = intent;
        return await store.TrySaveAsync(storeName, key, row, etag, cancellationToken).ConfigureAwait(false);
    }
}
#endif
