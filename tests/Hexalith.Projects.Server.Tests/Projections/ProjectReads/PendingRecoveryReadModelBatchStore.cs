namespace Hexalith.Projects.Server.Tests.Projections.ProjectReads;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

/// <summary>Wraps <see cref="InMemoryReadModelStore"/> to observe and control pending-batch recovery outcomes in tests.</summary>
/// <param name="inner">The backing in-memory store.</param>
/// <param name="recoveryResult">The outcome returned by <see cref="RecoverPendingAsync"/>.</param>
internal sealed class PendingRecoveryReadModelBatchStore(
    InMemoryReadModelStore inner,
    ReadModelPendingBatchRecoveryResult recoveryResult)
    : IReadModelBatchStore, IReadModelPendingBatchRecoveryStore
{
    private readonly List<string> _recoveredKeys = [];

    /// <summary>Gets the keys inspected during pending-batch recovery.</summary>
    internal IReadOnlyList<string> RecoveredKeys => _recoveredKeys;

    /// <inheritdoc/>
    public void ValidateBatch(ReadModelBatch batch) => inner.ValidateBatch(batch);

    /// <inheritdoc/>
    public Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
        => inner.ExecuteAsync(batch, cancellationToken);

    /// <inheritdoc/>
    public Task<ReadModelPendingBatchRecoveryResult> RecoverPendingAsync(
        ReadModelBatchScope scope,
        string key,
        CancellationToken cancellationToken = default)
    {
        _recoveredKeys.Add(key);
        return Task.FromResult(recoveryResult);
    }
}
