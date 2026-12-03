#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SetupCompletion;

/// <summary>Isolated adapter for the platform admission row and its published read-model batch protocol.</summary>
internal sealed class ProjectSetupCommitFence(IReadModelStore store, string storeName, TimeProvider clock)
{
    private const string BatchType = "isolated-project-setup-append-v1";
    private const string IndexKeyPrefix = "durable-task-id-v1-";

    /// <summary>Captures the exact lease after awaited authority checks and later compares its ETag with the stream ETag.</summary>
    internal async Task<ReadModelBatchOperation?> ReadGuardAsync(
        DurableTaskEffectStep step, string leaseOwner, CancellationToken cancellationToken)
        => await ReadGuardCoreAsync(step, leaseOwner, null, cancellationToken).ConfigureAwait(false);

    /// <summary>Verifies the read attempt against the committed intent and the active step-two fence.</summary>
    internal async Task<bool> IsReadCurrentAsync(
        DurableTaskEffectStep step, string leaseOwner, ProjectSetupReadRequest request, CancellationToken cancellationToken)
        => await ReadGuardCoreAsync(step, leaseOwner, request, cancellationToken).ConfigureAwait(false) is not null;

    private async Task<ReadModelBatchOperation?> ReadGuardCoreAsync(
        DurableTaskEffectStep step, string leaseOwner, ProjectSetupReadRequest? request, CancellationToken cancellationToken)
    {
        string key = ProjectSetupUpdateWorkflow.AdmissionKey(step.Task.Scope);
        ReadModelEntry<JsonObject> entry = await store.GetAsync<JsonObject>(storeName, key, cancellationToken)
            .ConfigureAwait(false);
        if (entry.Value?["task"]?.Deserialize<CommittedDurableTaskAdmission>(JsonSerializerOptions.Web) != step.Task
            || ProjectSetupUpdateWorkflow.ReadBinding(entry.Value, step.Task.Scope, step.Task.RequestSha256) is not { } binding
            || entry.Value?["execution"] is not JsonObject execution
            || execution["fence"]?.GetValue<long>() != step.Fence
            || execution["owner"]?.GetValue<string>() != leaseOwner
            || execution["expiresAt"]?.GetValue<DateTimeOffset>() is not { } expiration || expiration <= clock.GetUtcNow()
            || execution["progress"]?.Deserialize<DurableTaskProgress>(JsonSerializerOptions.Web) is not
                { Status: DurableTaskStatus.Running, EffectPending: true, IrreversibleStep: 1, Attempts: > 0 } progress
            || progress.Checkpoint != (request is null ? 0 : 1)
            || (request is null
                ? step.Number != 1 || step.Key != step.Task.TaskId + "/step/1"
                : step.Number != 2 || step.Key != step.Task.TaskId + "/step/2"
                    || progress.Receipts[0] != ProjectSetupCommitEffect.ReceiptFor(binding.Target.ExpectedProjectVersion + 1)
                    || !ProjectSetupConfirmReadEffect.MatchesRequest(request, binding, step))
            || string.IsNullOrEmpty(entry.ETag))
        {
            return null;
        }

        // Rewrite the exact row, including its private intent. Neither the fence nor platform progress is advanced here.
        return ReadModelBatchOperation.Write(key, entry.Value, ReadModelBatchConcurrency.Match(entry.ETag));
    }

    /// <summary>Closes this task’s recovery scope and retires its expired batch without replaying it.</summary>
    internal async Task<(ReadModelBatchScope Scope, long Fence)?> RecoverExpiredBatchAsync(string taskId, CancellationToken cancellationToken)
    {
        if (store is not IReadModelRecoveryScopeStore recovery)
        {
            return null;
        }

        // A staged batch exposes the old row without a CAS ETag. Platform's typed status
        // reader correctly refuses that row, so the trusted scheduler settles it by its exact
        // index and validates the original binding before invoking the platform reader.
        string indexKey = IndexKeyPrefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(taskId)));
        ReadModelEntry<JsonObject> index = await store.GetAsync<JsonObject>(storeName, indexKey, cancellationToken).ConfigureAwait(false);
        if (index.Value?["taskId"]?.GetValue<string>() != taskId
            || index.Value?["admissionKey"]?.GetValue<string>() is not { } key
            || !key.StartsWith(ProjectSetupUpdateWorkflow.AdmissionKeyPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        ReadModelEntry<JsonObject> entry = await store.GetAsync<JsonObject>(storeName, key, cancellationToken).ConfigureAwait(false);
        if (entry.Value?["task"]?.Deserialize<CommittedDurableTaskAdmission>(JsonSerializerOptions.Web) is not { } task
            || task.TaskId != taskId || task.Scope.Operation != ProjectSetupUpdateWorkflow.AdmissionOperation
            || key != ProjectSetupUpdateWorkflow.AdmissionKey(task.Scope)
            || ProjectSetupUpdateWorkflow.ReadBinding(entry.Value, task.Scope, task.RequestSha256) is null
            || !IsExpiredCommit(entry, out long fence))
        {
            return null;
        }

        ReadModelBatchScope scope = BatchScope(task, fence);
        // This scope is keyed by task ID, not Project ID. Unpublished preparation from the expired
        // lease is retired before platform takeover. A racing commit remains recoverable by step key.
        if (!(await recovery.RetireRecoveryScopeAsync(scope, cancellationToken).ConfigureAwait(false)).IsResolved)
        {
            throw new IOException("Expired Setup batch could not be retired.");
        }

        return (scope, fence);
    }

    /// <summary>Reopens the isolated scope only after platform acquisition has durably advanced the task ETag.</summary>
    internal Task ReleaseAfterTakeoverAsync(
        (ReadModelBatchScope Scope, long Fence) retired, DurableTaskLease replacement, CancellationToken cancellationToken)
    {
        if (replacement.Fence <= retired.Fence || replacement.Task.TaskId != retired.Scope.AggregateId
            || store is not IReadModelRecoveryScopeStore recovery)
        {
            throw new IOException("Setup recovery scope has no replacement fence.");
        }

        return recovery.ReleaseRecoveryScopeAsync(retired.Scope, cancellationToken);
    }

    /// <summary>Submits the task-row and stream ETags in the same logical atomic batch.</summary>
    internal async Task<bool> TryCommitAsync(DurableTaskEffectStep step, string leaseOwner, ReadModelBatchOperation guard,
        ReadModelBatchOperation append, CancellationToken cancellationToken)
    {
        // Redis uses the EventStore resumable profile. An installed participant cannot be
        // overwritten by an ordinary platform CAS, and both become visible at its commit marker.
        if (store is not IReadModelBatchStore batches)
        {
            throw new IOException("Setup guarded append is unavailable.");
        }

        ReadModelBatchScope scope = BatchScope(step.Task, step.Fence);
        bool recoverable = store is IReadModelRecoveryScopeStore;
        ReadModelBatch batch = new(scope, [guard, append])
        {
            DiscoverableRecovery = recoverable,
            RetainManifestForRecovery = recoverable,
            RecoveryRequestDigest = recoverable ? step.Task.RequestSha256 : null,
        };
        // Perform the last lease/deadline read at dispatch. The unchanged ETag is also a batch
        // participant, so a takeover during dispatch cannot lend the expired worker its fence.
        ReadModelBatchOperation? current = await ReadGuardAsync(step, leaseOwner, cancellationToken).ConfigureAwait(false);
        if (current?.Concurrency != guard.Concurrency)
        {
            return false;
        }

        ReadModelBatchResult result = await batches.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false);
        return result.IsSuccess;
    }

    private bool IsExpiredCommit(ReadModelEntry<JsonObject> entry, out long fence)
    {
        fence = 0;
        if (entry.Value?["execution"] is not JsonObject execution
            || execution["expiresAt"]?.GetValue<DateTimeOffset>() is not { } expiration || expiration > clock.GetUtcNow()
            || execution["fence"]?.GetValue<long>() is not > 0
            || execution["progress"]?.Deserialize<DurableTaskProgress>(JsonSerializerOptions.Web) is not
                { Status: DurableTaskStatus.Running or DurableTaskStatus.WaitingForDependency, EffectPending: true, IrreversibleStep: 1 } progress
            || progress.Checkpoint != 0)
        {
            return false;
        }

        fence = execution["fence"]!.GetValue<long>();
        return true;
    }

    private ReadModelBatchScope BatchScope(CommittedDurableTaskAdmission task, long fence)
        => new(storeName, task.Scope.TenantId, ProjectSdkAggregate.DomainName, task.TaskId, BatchType,
            fence.ToString(CultureInfo.InvariantCulture));
}
#endif
