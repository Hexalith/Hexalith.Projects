#if SUPPORTED_PROJECT_READ_SOURCE
using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.Projects.Integration.Tests.Story72;

/// <summary>Wraps <see cref="IDurableTaskStepCommitStore"/> to inject deterministic pauses at the real EventStore step-commit and takeover boundaries.</summary>
internal sealed class Story72BlockingCommitStore(
    IDurableTaskStepCommitStore inner,
    Func<CancellationToken, Task>? beforeSubmit = null,
    Func<CancellationToken, Task>? beforeTakeoverAcquire = null) : IDurableTaskStepCommitStore
{
    /// <inheritdoc />
    public Task<DurableTaskStepCommitResult> LookupStepAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        long expectedVersion,
        CancellationToken cancellationToken = default)
        => inner.LookupStepAsync(target, step, expectedVersion, cancellationToken);

    /// <inheritdoc />
    public async Task<DurableTaskStepCommitResult> SubmitStepAsync(
        DurableTaskStepCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        if (beforeSubmit is not null)
        {
            await beforeSubmit(cancellationToken).ConfigureAwait(false);
        }

        return await inner.SubmitStepAsync(request, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<DurableTaskStepCommitResult> RecordRejectionAsync(
        DurableTaskAggregateTarget target,
        DurableTaskEffectStep step,
        string leaseOwner,
        long expectedVersion,
        string failureReason,
        CancellationToken cancellationToken = default)
        => inner.RecordRejectionAsync(target, step, leaseOwner, expectedVersion, failureReason, cancellationToken);

    /// <inheritdoc />
    public Task<DurableTaskStreamHead> ReadHeadAsync(
        DurableTaskAggregateTarget target,
        CancellationToken cancellationToken = default)
        => inner.ReadHeadAsync(target, cancellationToken);

    /// <inheritdoc />
    public Task<DurableTaskStoredEvent?> ReadEventAsync(
        DurableTaskAggregateTarget target,
        long sequenceNumber,
        CancellationToken cancellationToken = default)
        => inner.ReadEventAsync(target, sequenceNumber, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<DurableTaskStoredEvent>> ReadEventsAsync(
        DurableTaskAggregateTarget target,
        long fromSequenceInclusive = 1,
        long? toSequenceInclusive = null,
        CancellationToken cancellationToken = default)
        => inner.ReadEventsAsync(target, fromSequenceInclusive, toSequenceInclusive, cancellationToken);

    /// <inheritdoc />
    public Task<long> AppendNonTaskEventsAsync(
        DurableTaskAggregateTarget target,
        long expectedVersion,
        IReadOnlyList<DurableTaskStepEvent> events,
        string actorId,
        string correlationId,
        string messageId,
        CancellationToken cancellationToken = default)
        => inner.AppendNonTaskEventsAsync(target, expectedVersion, events, actorId, correlationId, messageId, cancellationToken);

    /// <inheritdoc />
    public Task<bool> RecoverExpiredBatchAsync(
        string taskId,
        CancellationToken cancellationToken = default)
        => inner.RecoverExpiredBatchAsync(taskId, cancellationToken);

    /// <inheritdoc />
    public async Task<DurableTaskLease?> TakeOverWithBatchRecoveryAsync(
        DurableTaskExecution execution,
        string taskId,
        CancellationToken cancellationToken = default)
    {
        if (beforeTakeoverAcquire is not null)
        {
            _ = await inner.RecoverExpiredBatchAsync(taskId, cancellationToken).ConfigureAwait(false);
            await beforeTakeoverAcquire(cancellationToken).ConfigureAwait(false);
        }

        return await inner.TakeOverWithBatchRecoveryAsync(execution, taskId, cancellationToken).ConfigureAwait(false);
    }
}
#endif
