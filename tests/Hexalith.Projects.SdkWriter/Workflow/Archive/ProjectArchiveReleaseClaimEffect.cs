// <copyright file="ProjectArchiveReleaseClaimEffect.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.SdkWriter.Claims;
using Hexalith.Projects.SdkWriter.Storage;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Step 2 (<c>{taskId}/step/2</c>, AD-35): releases the outgoing exclusive Folder claim ONLY after step 1 (<c>ProjectArchived</c>) commits, naming the exact <c>(ProjectId, Generation)</c> so any delayed or stale release leaves a newer Folder holder untouched. Exempt from per-commit actor recheck per AD-35.</summary>
/// <param name="commitStore">EventStore's bounded O(1) step commit store backing the claim aggregate stream.</param>
/// <param name="admission">The trusted admission coordinator enforcing active lease and step-1 receipt fencing.</param>
/// <param name="claimAggregate">The AD-35 Folder claim aggregate.</param>
/// <param name="binding">The private archive binding recovered from committed admission.</param>
/// <param name="leaseOwner">The current worker lease owner identity.</param>
/// <param name="clock">The UTC clock.</param>
/// <param name="afterClaimRelease">Optional fixture hook invoked after claim release commit before acknowledgement.</param>
internal sealed class ProjectArchiveReleaseClaimEffect(
    IDurableTaskStepCommitStore commitStore,
    DurableTaskAdmission admission,
    ProjectFolderClaimAggregate claimAggregate,
    ProjectArchiveTaskBinding binding,
    string leaseOwner,
    TimeProvider clock,
    Func<CancellationToken, Task>? afterClaimRelease) : IDurableTaskEffect
{
    /// <summary>Content-free receipt recorded when the archived Project had no recorded AD-35 claim generation.</summary>
    internal const string NotApplicableReceipt = "claim-release-not-applicable";

    private const string ReleaseReasonCode = "project_archived";

    private DurableTaskAggregateTarget ClaimTarget => ProjectArchiveWorkflow.ClaimTargetFor(
        binding.Target.TenantId,
        binding.Target.FolderId);

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
    {
        if (!await IsStep2ActiveAsync(step, cancellationToken).ConfigureAwait(false))
        {
            throw new IOException("Archive task lease no longer permits AD-35 claim release lookup.");
        }

        if (binding.Target.FolderClaimGeneration is not { } generation)
        {
            return (DurableTaskEffectLookup.Committed, NotApplicableReceipt);
        }

        DurableTaskAggregateTarget claimTarget = ClaimTarget;
        (ProjectFolderClaimState claimState, DurableTaskStreamHead claimHead, IReadOnlyList<DurableTaskStoredEvent> claimEvents) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(commitStore, claimTarget, cancellationToken).ConfigureAwait(false);

        if (claimState.TryLookupRelease(step.Task.TaskId, step.Key, out ProjectFolderClaimReleaseRecord? priorRelease)
            && priorRelease is not null)
        {
            if (!string.Equals(priorRelease.ProjectId, binding.Target.ProjectId, StringComparison.Ordinal)
                || priorRelease.ReleasedGeneration != generation)
            {
                return (DurableTaskEffectLookup.Unresolved, null);
            }

            DurableTaskStoredEvent? matchingEvent = FindReleaseEvent(claimEvents, step.Task.TaskId, step.Key);
            if (matchingEvent is null)
            {
                return (DurableTaskEffectLookup.Unresolved, null);
            }

            DurableTaskStepCommitResult verified = await commitStore
                .LookupStepAsync(claimTarget, step, matchingEvent.SequenceNumber - 1, cancellationToken)
                .ConfigureAwait(false);
            return verified.Outcome == DurableTaskEffectLookup.Committed
                ? (DurableTaskEffectLookup.Committed, verified.Receipt)
                : (DurableTaskEffectLookup.Unresolved, null);
        }

        if (IsClaimAlreadyReleasedOrSuperseded(claimState, claimHead, generation))
        {
            return (DurableTaskEffectLookup.Committed, StaleNoOpReceiptFor(binding.Target.ProjectId, generation));
        }

        DurableTaskStepCommitResult atHead = await commitStore
            .LookupStepAsync(claimTarget, step, claimHead.Version, cancellationToken)
            .ConfigureAwait(false);
        return atHead.Outcome switch
        {
            DurableTaskEffectLookup.Committed => (DurableTaskEffectLookup.Committed, atHead.Receipt),
            DurableTaskEffectLookup.Absent => (DurableTaskEffectLookup.Absent, null),
            _ => (DurableTaskEffectLookup.Unresolved, null),
        };
    }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
    {
        (DurableTaskEffectLookup lookupOutcome, string? lookupReceipt) = await LookupAsync(step, cancellationToken).ConfigureAwait(false);
        if (lookupOutcome != DurableTaskEffectLookup.Absent)
        {
            return (lookupOutcome, lookupReceipt);
        }

        long generation = binding.Target.FolderClaimGeneration!.Value;
        DurableTaskAggregateTarget claimTarget = ClaimTarget;
        (ProjectFolderClaimState claimState, DurableTaskStreamHead claimHead, _) =
            await ProjectArchiveWorkflow.ReadClaimStateAsync(commitStore, claimTarget, cancellationToken).ConfigureAwait(false);

        ReleaseProjectFolderClaim releaseCommand = new(
            binding.Target.ProjectId,
            generation,
            step.Task.TaskId,
            step.Key,
            ReleaseReasonCode);
        CommandEnvelope envelope = BuildClaimEnvelope(claimTarget, releaseCommand, step);
        DomainResult domainResult = claimAggregate.Handle(releaseCommand, claimState, envelope);
        if (domainResult.IsNoOp)
        {
            return (DurableTaskEffectLookup.Committed, ReceiptFor(binding.Target.ProjectId, generation));
        }

        if (domainResult.IsRejection)
        {
            ProjectFolderClaimRejected? rejected = domainResult.Events.OfType<ProjectFolderClaimRejected>().FirstOrDefault();
            if (rejected is { ReasonCode: "stale_claim_generation" or "claim_not_active" }
                && !claimState.IsClosed
                && claimHead.Version >= generation)
            {
                // The archived Project's claim generation is already released or superseded by a higher generation;
                // never touch the newer holder and never turn a committed archive into task rejection.
                return (DurableTaskEffectLookup.Committed, StaleNoOpReceiptFor(binding.Target.ProjectId, generation));
            }

            return (DurableTaskEffectLookup.Unresolved, null);
        }

        if (!domainResult.IsSuccess || domainResult.Events.Count != 1 || domainResult.Events[0] is not ProjectFolderClaimReleased released)
        {
            return (DurableTaskEffectLookup.Unresolved, null);
        }

        if (!await IsStep2ActiveAsync(step, cancellationToken).ConfigureAwait(false))
        {
            throw new IOException("Archive task lease no longer permits AD-35 claim release commit.");
        }

        string receipt = ReceiptFor(binding.Target.ProjectId, generation);
        DurableTaskStepEvent stepEvent = new(
            released.GetType().FullName!,
            ReadModelBackedEventStore.SerializeEvent(released),
            released.OccurredAt);
        DurableTaskStepCommitRequest commitRequest = new(
            claimTarget,
            step,
            leaseOwner,
            claimHead.Version,
            [stepEvent],
            receipt)
        {
            RejectOnVersionMismatch = false,
        };
        DurableTaskStepCommitResult commitResult = await commitStore
            .SubmitStepAsync(commitRequest, cancellationToken)
            .ConfigureAwait(false);

        if (commitResult.Outcome == DurableTaskEffectLookup.Committed)
        {
            if (afterClaimRelease is not null)
            {
                await afterClaimRelease(cancellationToken).ConfigureAwait(false);
            }

            return (DurableTaskEffectLookup.Committed, commitResult.Receipt);
        }

        if (commitResult.Outcome is DurableTaskEffectLookup.Absent or DurableTaskEffectLookup.Rejected)
        {
            // Step 1 (ProjectArchived) is already irreversible; never turn dynamic claim-stream contention
            // into task rejection or a poisoned OutcomeKey tombstone.
            (ProjectFolderClaimState latestState, DurableTaskStreamHead latestHead, _) =
                await ProjectArchiveWorkflow.ReadClaimStateAsync(commitStore, claimTarget, cancellationToken).ConfigureAwait(false);
            if (IsClaimAlreadyReleasedOrSuperseded(latestState, latestHead, generation))
            {
                return (DurableTaskEffectLookup.Committed, StaleNoOpReceiptFor(binding.Target.ProjectId, generation));
            }

            throw new IOException("AD-35 claim release encountered concurrent claim stream modification and will retry.");
        }

        return (DurableTaskEffectLookup.Unresolved, null);
    }

    /// <summary>Formats the content-free receipt for a released AD-35 claim generation.</summary>
    /// <param name="projectId">The archived Project identifier.</param>
    /// <param name="generation">The released claim generation.</param>
    /// <returns>The content-free receipt string.</returns>
    internal static string ReceiptFor(string projectId, long generation)
        => string.Create(CultureInfo.InvariantCulture, $"claim-released:{projectId}:g{generation}");

    /// <summary>Formats the content-free receipt when the outgoing generation was already released or superseded before step 2 executed.</summary>
    /// <param name="projectId">The archived Project identifier.</param>
    /// <param name="generation">The archived Project's older claim generation.</param>
    /// <returns>The content-free receipt string.</returns>
    internal static string StaleNoOpReceiptFor(string projectId, long generation)
        => string.Create(CultureInfo.InvariantCulture, $"claim-release-stale-noop:{projectId}:g{generation}");

    /// <summary>Validates a persisted step-2 claim-release receipt against the bound Project and claim generation.</summary>
    /// <param name="receipt">The persisted step-2 receipt.</param>
    /// <param name="projectId">The bound Project identifier.</param>
    /// <param name="generation">The bound claim generation, or null when no claim was recorded.</param>
    /// <returns><see langword="true"/> when the receipt matches the bound claim release; otherwise <see langword="false"/>.</returns>
    internal static bool IsReceipt(string receipt, string projectId, long? generation)
        => generation is { } expected
            ? string.Equals(receipt, ReceiptFor(projectId, expected), StringComparison.Ordinal)
                || string.Equals(receipt, StaleNoOpReceiptFor(projectId, expected), StringComparison.Ordinal)
            : string.Equals(receipt, NotApplicableReceipt, StringComparison.Ordinal);

    private bool IsClaimAlreadyReleasedOrSuperseded(
        ProjectFolderClaimState claimState,
        DurableTaskStreamHead claimHead,
        long generation)
        => !claimState.IsClosed
            && claimHead.Version >= generation
            && (!claimState.IsActive
                || claimState.ActiveClaim is { } currentHolder
                    && (!string.Equals(currentHolder.ProjectId, binding.Target.ProjectId, StringComparison.Ordinal)
                        || currentHolder.Generation != generation));

    private async Task<bool> IsStep2ActiveAsync(DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        if (step.Number != 2
            || !string.Equals(step.Key, DurableTaskEffectStep.KeyFor(step.Task.TaskId, 2), StringComparison.Ordinal))
        {
            return false;
        }

        if (!await admission.IsStepExecutionActiveAsync(step, leaseOwner, cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        DurableTaskStepBinding? resolved = await admission
            .ResolveStepAsync(step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        if (resolved is null
            || resolved.Number != 2
            || resolved.Task != step.Task
            || !string.Equals(resolved.Key, step.Key, StringComparison.Ordinal)
            || !resolved.AcceptsExecution(step.Fence, clock.GetUtcNow()))
        {
            return false;
        }

        DurableTaskWorkerSnapshot? snapshot = await admission
            .ResolveWorkerSnapshotAsync(step.Task.TaskId, cancellationToken)
            .ConfigureAwait(false);
        return snapshot is not null
            && snapshot.Task == step.Task
            && snapshot.Progress is
                { Status: DurableTaskStatus.Running, EffectPending: true, IrreversibleStep: 1, Attempts: > 0, Checkpoint: 1 }
            && string.Equals(
                snapshot.Progress.Receipts[0],
                ProjectArchiveCommitEffect.ReceiptFor(binding.Target.ExpectedProjectVersion + 1),
                StringComparison.Ordinal);
    }

    private static DurableTaskStoredEvent? FindReleaseEvent(
        IReadOnlyList<DurableTaskStoredEvent> events,
        string taskId,
        string stepKey)
    {
        for (int index = events.Count - 1; index >= 0; index--)
        {
            DurableTaskStoredEvent item = events[index];
            if (string.Equals(item.EventTypeName, typeof(ProjectFolderClaimReleased).FullName, StringComparison.Ordinal)
                && ReadModelBackedEventStore.DeserializeEvent(item.EventTypeName, item.Payload) is ProjectFolderClaimReleased released
                && string.Equals(released.TaskId, taskId, StringComparison.Ordinal)
                && string.Equals(released.TaskStepKey, stepKey, StringComparison.Ordinal))
            {
                return item;
            }
        }

        return null;
    }

    private static CommandEnvelope BuildClaimEnvelope(
        DurableTaskAggregateTarget claimTarget,
        ReleaseProjectFolderClaim command,
        DurableTaskEffectStep step)
        => new(
            MessageId: step.Key,
            TenantId: claimTarget.TenantId,
            Domain: ProjectFolderClaimAggregate.DomainName,
            AggregateId: claimTarget.AggregateId,
            CommandType: nameof(ReleaseProjectFolderClaim),
            Payload: JsonSerializer.SerializeToUtf8Bytes(command, JsonSerializerOptions.Web),
            CorrelationId: step.Task.TaskId,
            CausationId: null,
            UserId: step.Task.Scope.ActorId,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal) { ["taskId"] = step.Task.TaskId });
}
#endif
