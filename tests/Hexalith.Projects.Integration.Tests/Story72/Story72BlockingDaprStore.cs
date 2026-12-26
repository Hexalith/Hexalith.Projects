// <copyright file="Story72BlockingDaprStore.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.EventStore.Client.Projections;

using Shouldly;

namespace Hexalith.Projects.Integration.Tests.Story72;

/// <summary>Wraps <see cref="DaprReadModelStore"/> across <see cref="IReadModelStore"/>, <see cref="IReadModelBatchStore"/>, and <see cref="IReadModelRecoveryScopeStore"/> to inject deterministic pauses around real coordinated batch execution, staging, and recovery-scope retirement.</summary>
internal sealed class Story72BlockingDaprStore(
    DaprReadModelStore store,
    Func<CancellationToken, Task>? beforeBatch = null,
    bool stageBeforePause = false,
    Func<CancellationToken, Task>? afterRetireBeforeNextRead = null)
    : IReadModelStore, IReadModelBatchStore, IReadModelRecoveryScopeStore
{
    private int _pauseNextRead;
    private int _recoveredRetirements;

    /// <summary>Gets the count of <see cref="RetireRecoveryScopeAsync"/> calls that resolved and recovered an uncommitted staged batch.</summary>
    public int RecoveredRetirements => Volatile.Read(ref _recoveredRetirements);

    /// <inheritdoc />
    public async Task<ReadModelEntry<TValue>> GetAsync<TValue>(
        string storeName,
        string key,
        CancellationToken cancellationToken = default)
        where TValue : class
    {
        if (Interlocked.Exchange(ref _pauseNextRead, 0) != 0 && afterRetireBeforeNextRead is not null)
        {
            await afterRetireBeforeNextRead(cancellationToken).ConfigureAwait(false);
        }

        return await store.GetAsync<TValue>(storeName, key, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task SaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        CancellationToken cancellationToken = default)
        where TValue : class
        => store.SaveAsync(storeName, key, value, cancellationToken);

    /// <inheritdoc />
    public Task<bool> TrySaveAsync<TValue>(
        string storeName,
        string key,
        TValue value,
        string etag,
        CancellationToken cancellationToken = default)
        where TValue : class
        => store.TrySaveAsync(storeName, key, value, etag, cancellationToken);

    /// <inheritdoc />
    public void ValidateBatch(ReadModelBatch batch)
        => store.ValidateBatch(batch);

    /// <inheritdoc />
    public async Task<ReadModelBatchResult> ExecuteAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
    {
        if (stageBeforePause)
        {
            ReadModelBatchStagingResult staged = await store.StageAsync(batch, cancellationToken).ConfigureAwait(false);
            staged.Status.ShouldBe(ReadModelBatchStagingStatus.Prepared);
        }

        if (beforeBatch is not null)
        {
            await beforeBatch(cancellationToken).ConfigureAwait(false);
        }

        return await store.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<ReadModelBatchStagingResult> PrepareRecoveryManifestAsync(
        ReadModelBatch batch,
        CancellationToken cancellationToken = default)
        => store.PrepareRecoveryManifestAsync(batch, cancellationToken);

    /// <inheritdoc />
    public Task<ReadModelBatch?> ReadPreparedRecoveryBatchAsync(
        ReadModelBatchScope scope,
        CancellationToken cancellationToken = default)
        => store.ReadPreparedRecoveryBatchAsync(scope, cancellationToken);

    /// <inheritdoc />
    public Task<ReadModelBatchStagingResult> ReadRecoveryDecisionAsync(
        ReadModelBatchScope scope,
        string fingerprint,
        CancellationToken cancellationToken = default)
        => store.ReadRecoveryDecisionAsync(scope, fingerprint, cancellationToken);

    /// <inheritdoc />
    public Task<ReadModelPendingBatchRecoveryResult> SettleRecoveryScopeAsync(
        ReadModelBatchScope scope,
        CancellationToken cancellationToken = default)
        => store.SettleRecoveryScopeAsync(scope, cancellationToken);

    /// <inheritdoc />
    public async Task<ReadModelPendingBatchRecoveryResult> RetireRecoveryScopeAsync(
        ReadModelBatchScope scope,
        CancellationToken cancellationToken = default)
    {
        ReadModelPendingBatchRecoveryResult result = await store.RetireRecoveryScopeAsync(scope, cancellationToken).ConfigureAwait(false);
        if (result.IsResolved)
        {
            if (result.WasRecovered)
            {
                Interlocked.Increment(ref _recoveredRetirements);
            }

            if (afterRetireBeforeNextRead is not null)
            {
                Volatile.Write(ref _pauseNextRead, 1);
            }
        }

        return result;
    }

    /// <inheritdoc />
    public Task ReleaseRecoveryScopeAsync(
        ReadModelBatchScope scope,
        CancellationToken cancellationToken = default)
        => store.ReleaseRecoveryScopeAsync(scope, cancellationToken);
}
#endif
