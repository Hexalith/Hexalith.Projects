#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;

using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;

namespace Hexalith.Projects.SdkWriter.Workflow;

/// <summary>Commits or reconciles one Setup mutation using EventStore's bounded O(1) step commit store and lease-expiry fencing.</summary>
internal sealed class ProjectSetupCommitEffect(
    IDurableTaskStepCommitStore commitStore,
    DurableTaskAdmission admission,
    ProjectSdkAggregate aggregate,
    IProjectSetupAuthority authority,
    ProjectSetupTaskBinding binding,
    string leaseOwner,
    TimeProvider clock,
    Func<CancellationToken, Task>? afterAppend) : IDurableTaskEffect
{
    private DurableTaskAggregateTarget Target => ProjectSetupUpdateWorkflow.TargetFor(
        binding.Target.TenantId,
        binding.Target.ProjectId);

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        DurableTaskStepCommitResult result = await commitStore
            .LookupStepAsync(Target, step, binding.Target.ExpectedProjectVersion, cancellationToken)
            .ConfigureAwait(false);
        return ToEffectOutcome(result);
    }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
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
        ProjectSdkState state = ProjectSetupUpdateWorkflow.FoldEvents(head, events);
        if (!ProjectSetupUpdateWorkflow.MetadataMatches(state, binding))
        {
            DurableTaskStepCommitResult metadataRejected = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "metadata_mismatch", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(metadataRejected);
        }

        DomainResult result = aggregate.CommitTaskSetup(binding, state, step.Task.TaskId, step.Key, step.Task.RequestSha256);
        if (!result.IsSuccess || result.Events.Count != 1)
        {
            DurableTaskStepCommitResult domainRejected = await commitStore
                .RecordRejectionAsync(target, step, leaseOwner, expectedVersion, "domain_rejected", cancellationToken)
                .ConfigureAwait(false);
            return ToEffectOutcome(domainRejected);
        }

        ActorAuthorityStatus references = await ProjectSetupUpdateWorkflow
            .CheckReferencesAsync(authority, state, binding, cancellationToken)
            .ConfigureAwait(false);
        ActorAuthorityStatus permission = await authority
            .CheckCommitAsync(binding.Target, step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        if (references == ActorAuthorityStatus.Unavailable || permission == ActorAuthorityStatus.Unavailable)
        {
            throw new IOException("Setup owner evidence unavailable.");
        }

        if (references != ActorAuthorityStatus.Allowed || permission != ActorAuthorityStatus.Allowed)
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
            throw new IOException("Setup task lease no longer permits an append.");
        }

        IEventPayload committedEvent = result.Events[0];
        DateTimeOffset occurredAt = committedEvent is ProjectSetupUpdated updated
            ? updated.OccurredAt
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

    /// <summary>Formats the content-free append receipt for the exact committed version.</summary>
    internal static string ReceiptFor(long version)
        => "setup-committed:v" + version.ToString(CultureInfo.InvariantCulture);

    private static (DurableTaskEffectLookup Outcome, string? Receipt) ToEffectOutcome(DurableTaskStepCommitResult result)
        => (result.Outcome, result.Outcome == DurableTaskEffectLookup.Committed ? result.Receipt : null);
}
#endif
