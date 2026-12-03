#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story72;

using Hexalith.EventStore.Client.Projections;

using Shouldly;

/// <summary>Pauses just before the persisted batch, after both optimistic ETags have been obtained.</summary>
internal sealed class Story72BlockingBatchStore(DaprReadModelStore store, Func<CancellationToken, Task> beforeBatch,
    bool stageBeforePause, Func<CancellationToken, Task>? beforeFirstReadAfterRetire = null)
    : IReadModelStore, IReadModelBatchStore, IReadModelRecoveryScopeStore
{
    private int _pauseRead;

    public async Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
        where TValue : class
    {
        if (Interlocked.Exchange(ref _pauseRead, 0) != 0 && beforeFirstReadAfterRetire is not null)
        {
            await beforeFirstReadAfterRetire(cancellationToken).ConfigureAwait(false);
        }

        return await store.GetAsync<TValue>(storeName, key, cancellationToken).ConfigureAwait(false);
    }

    public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
        where TValue : class
        => store.SaveAsync(storeName, key, value, cancellationToken);

    public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag,
        CancellationToken cancellationToken = default) where TValue : class
        => store.TrySaveAsync(storeName, key, value, etag, cancellationToken);

    public async Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
    {
        if (stageBeforePause)
        {
            (await store.StageAsync(batch, cancellationToken).ConfigureAwait(false)).Status.ShouldBe(ReadModelBatchStagingStatus.Prepared);
        }

        await beforeBatch(cancellationToken).ConfigureAwait(false);
        return await store.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
    }

    public Task<ReadModelBatchStagingResult> PrepareRecoveryManifestAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
        => store.PrepareRecoveryManifestAsync(batch, cancellationToken);

    public Task<ReadModelBatch?> ReadPreparedRecoveryBatchAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
        => store.ReadPreparedRecoveryBatchAsync(scope, cancellationToken);

    public Task<ReadModelBatchStagingResult> ReadRecoveryDecisionAsync(ReadModelBatchScope scope, string fingerprint, CancellationToken cancellationToken = default)
        => store.ReadRecoveryDecisionAsync(scope, fingerprint, cancellationToken);

    public Task<ReadModelPendingBatchRecoveryResult> SettleRecoveryScopeAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
        => store.SettleRecoveryScopeAsync(scope, cancellationToken);

    public async Task<ReadModelPendingBatchRecoveryResult> RetireRecoveryScopeAsync(
        ReadModelBatchScope scope, CancellationToken cancellationToken = default)
    {
        ReadModelPendingBatchRecoveryResult result = await store.RetireRecoveryScopeAsync(scope, cancellationToken).ConfigureAwait(false);
        if (result.IsResolved && beforeFirstReadAfterRetire is not null)
        {
            Volatile.Write(ref _pauseRead, 1);
        }

        return result;
    }

    public Task ReleaseRecoveryScopeAsync(ReadModelBatchScope scope, CancellationToken cancellationToken = default)
        => store.ReleaseRecoveryScopeAsync(scope, cancellationToken);
}
#endif
