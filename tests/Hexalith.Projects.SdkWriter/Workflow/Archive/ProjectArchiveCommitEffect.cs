// <copyright file="ProjectArchiveCommitEffect.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.ArchiveCompletion;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Step 1 (<c>{taskId}/step/1</c>, irreversible): rechecks current original-actor authority and commits <see cref="ProjectArchived"/> via EventStore's bounded O(1) expected-version step commit store with lease-expiry fencing.</summary>
/// <param name="commitStore">EventStore's bounded O(1) step commit store.</param>
/// <param name="admission">The trusted admission coordinator enforcing lease-expiry checks.</param>
/// <param name="aggregate">The SDK Project aggregate.</param>
/// <param name="authority">The fresh original-actor authority checker.</param>
/// <param name="binding">The private archive binding recovered from committed admission.</param>
/// <param name="leaseOwner">The current worker lease owner identity.</param>
/// <param name="clock">The UTC clock.</param>
/// <param name="afterAppend">Optional fixture hook invoked immediately after step commit before acknowledgement.</param>
internal sealed class ProjectArchiveCommitEffect(
    IDurableTaskStepCommitStore commitStore,
    DurableTaskAdmission admission,
    ProjectSdkAggregate aggregate,
    IProjectArchiveAuthority authority,
    ProjectArchiveTaskBinding binding,
    string leaseOwner,
    TimeProvider clock,
    Func<CancellationToken, Task>? afterAppend) : IDurableTaskEffect
{
    private DurableTaskAggregateTarget Target => ProjectArchiveWorkflow.TargetFor(
        binding.Target.TenantId,
        binding.Target.ProjectId);

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
    {
        DurableTaskStepCommitResult result = await commitStore
            .LookupStepAsync(Target, step, binding.Target.ExpectedProjectVersion, cancellationToken)
            .ConfigureAwait(false);
        return ToEffectOutcome(result);
    }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
    {
        (DurableTaskEffectLookup outcome, string? receipt) = await LookupAsync(step, cancellationToken).ConfigureAwait(false);
        if (outcome != DurableTaskEffectLookup.Absent)
        {
            return (outcome, receipt);
        }

        DurableTaskAggregateTarget target = Target;
        long expectedVersion = binding.Target.ExpectedProjectVersion;
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(target, cancellationToken).ConfigureAwait(false);
        if (head.Version != expectedVersion)
        {
            DurableTaskStepCommitResult stale = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "stale_project_version", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(stale);
        }

        IReadOnlyList<DurableTaskStoredEvent> events = head.Version == 0
            ? []
            : await commitStore.ReadEventsAsync(target, 1, head.Version, cancellationToken).ConfigureAwait(false);
        ProjectSdkState state = ProjectArchiveWorkflow.FoldEvents(head, events);
        string currentReferencesHash = ProjectArchiveReadRequest.HashReferences(
            state.DomainState.ProjectFolder,
            state.DomainState.FileReferences.Values.ToArray(),
            state.DomainState.MemoryReferences.Values.ToArray());
        if (!string.Equals(currentReferencesHash, binding.ExpectedReferencesSha256, StringComparison.Ordinal))
        {
            DurableTaskStepCommitResult refMismatch = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "references_mismatch", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(refMismatch);
        }

        DomainResult domainResult = aggregate.CommitTaskArchive(
            binding,
            state,
            step.Task.TaskId,
            step.Key,
            step.Task.RequestSha256);
        if (!domainResult.IsSuccess || domainResult.Events.Count != 1)
        {
            DurableTaskStepCommitResult domainRejected = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "domain_rejected", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(domainRejected);
        }

        ActorAuthorityStatus permission = await authority
            .CheckCommitAsync(binding.Target, binding.CallerRole, step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        if (permission == ActorAuthorityStatus.Unavailable)
        {
            throw new IOException("Archive owner authority unavailable.");
        }

        if (permission != ActorAuthorityStatus.Allowed)
        {
            DurableTaskStepCommitResult denied = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "authority_denied", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(denied);
        }

        DurableTaskStepBinding? stepBinding = await admission
            .ResolveStepAsync(step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        if (stepBinding is null
            || stepBinding.Number != 1
            || stepBinding.Task != step.Task
            || !string.Equals(stepBinding.Key, step.Key, StringComparison.Ordinal)
            || !stepBinding.AcceptsExecution(step.Fence, clock.GetUtcNow()))
        {
            throw new IOException("Archive task lease no longer permits commit.");
        }

        IEventPayload committedEvent = domainResult.Events[0];
        DateTimeOffset occurredAt = committedEvent is ProjectArchived archived
            ? archived.OccurredAt
            : clock.GetUtcNow();
        DurableTaskStepEvent stepEvent = new(
            committedEvent.GetType().FullName!,
            ReadModelBackedEventStore.SerializeEvent(committedEvent),
            occurredAt);
        DurableTaskStepCommitRequest commitRequest = new(
            target,
            step,
            leaseOwner,
            expectedVersion,
            [stepEvent],
            ReceiptFor(expectedVersion + 1));

        DurableTaskStepCommitResult commitResult = await commitStore
            .SubmitStepAsync(commitRequest, cancellationToken)
            .ConfigureAwait(false);
        if (commitResult.Outcome == DurableTaskEffectLookup.Committed && afterAppend is not null)
        {
            await afterAppend(cancellationToken).ConfigureAwait(false);
        }

        return ToEffectOutcome(commitResult);
    }

    /// <summary>Formats the content-free step-1 receipt for the exact committed Project version.</summary>
    /// <param name="version">The committed Project stream version (<c>expectedProjectVersion + 1</c>).</param>
    /// <returns>The content-free receipt string.</returns>
    internal static string ReceiptFor(long version)
        => "archive-committed:v" + version.ToString(CultureInfo.InvariantCulture);

    private static (DurableTaskEffectLookup Outcome, string? Receipt) ToEffectOutcome(DurableTaskStepCommitResult result)
        => (result.Outcome, result.Outcome == DurableTaskEffectLookup.Committed ? result.Receipt : null);
}
#endif
