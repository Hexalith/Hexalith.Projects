#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Globalization;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;

/// <summary>Commits or reconciles one Setup mutation using the authoritative CAS stream and stable task-step identity.</summary>
internal sealed class ProjectSetupCommitEffect(
    ReadModelBackedEventStore streams, ProjectSdkAggregate aggregate, IProjectSetupAuthority authority,
    ProjectSetupTaskBinding binding, ProjectSetupCommitFence fence, string leaseOwner, Func<CancellationToken, Task>? afterAppend) : IDurableTaskEffect
{
    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        StoredEventStream stream = await streams.ReadStreamAsync(binding.Target.TenantId, ProjectSdkAggregate.DomainName,
            binding.Target.ProjectId, cancellationToken).ConfigureAwait(false);
        return Verify(step, stream);
    }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        ProjectSetupTaskTarget target = binding.Target;
        ReadModelEntry<StoredEventStream> stored = await streams.ReadSetupStreamAsync(
            target.TenantId, ProjectSdkAggregate.DomainName, target.ProjectId, cancellationToken).ConfigureAwait(false);
        if (stored.Value is not { } stream)
        {
            return (DurableTaskEffectLookup.Rejected, null);
        }

        (DurableTaskEffectLookup outcome, string? receipt) = Verify(step, stream);
        if (outcome != DurableTaskEffectLookup.Absent)
        {
            return (outcome, receipt);
        }

        ProjectSdkState state = ProjectSetupUpdateWorkflow.FoldStream(stream);
        if (!ProjectSetupUpdateWorkflow.MetadataMatches(state, binding))
        {
            return (DurableTaskEffectLookup.Rejected, null);
        }

        DomainResult result = aggregate.CommitTaskSetup(binding, state, step.Task.TaskId, step.Key, step.Task.RequestSha256);
        if (!result.IsSuccess || result.Events.Count != 1)
        {
            return (DurableTaskEffectLookup.Rejected, null);
        }

        if (string.IsNullOrEmpty(stored.ETag))
        {
            throw new IOException("Setup stream ETag is unavailable.");
        }

        ReadModelBatchOperation append = await streams.PrepareSetupAppendAsync(
            stream, stored.ETag, result.Events, target.OriginalActorId, step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        ActorAuthorityStatus references = await ProjectSetupUpdateWorkflow.CheckReferencesAsync(authority, state, binding, cancellationToken)
            .ConfigureAwait(false);
        ActorAuthorityStatus permission = await authority.CheckCommitAsync(target, step.Task.TaskId, step.Key, cancellationToken)
            .ConfigureAwait(false);
        if (references == ActorAuthorityStatus.Unavailable || permission == ActorAuthorityStatus.Unavailable)
        {
            throw new IOException("Setup owner evidence unavailable.");
        }

        if (references != ActorAuthorityStatus.Allowed || permission != ActorAuthorityStatus.Allowed)
        {
            return (DurableTaskEffectLookup.Rejected, null);
        }

        ReadModelBatchOperation? guard = await fence.ReadGuardAsync(step, leaseOwner, cancellationToken).ConfigureAwait(false);
        if (guard is null)
        {
            throw new IOException("Setup task lease no longer permits an append.");
        }

        if (await fence.TryCommitAsync(step, leaseOwner, guard, append, cancellationToken).ConfigureAwait(false) && afterAppend is not null)
        {
            await afterAppend(cancellationToken).ConfigureAwait(false);
        }

        (outcome, receipt) = await LookupAsync(step, cancellationToken).ConfigureAwait(false);
        return outcome == DurableTaskEffectLookup.Absent
            ? throw new IOException("Setup append not yet confirmed.")
            : (outcome, receipt);
    }

    /// <summary>Formats the content-free append receipt for the exact committed version.</summary>
    internal static string ReceiptFor(long version)
        => "setup-committed:v" + version.ToString(CultureInfo.InvariantCulture);

    private (DurableTaskEffectLookup, string?) Verify(DurableTaskEffectStep step, StoredEventStream stream)
    {
        ProjectSetupTaskTarget target = binding.Target;
        StoredStreamEvent[] matching = stream.Events.Where(item =>
            item.EventTypeName == typeof(ProjectSetupUpdated).FullName
            && ReadModelBackedEventStore.DeserializeEvent(item) is ProjectSetupUpdated update
            && update.TaskStepKey == step.Key).ToArray();
        if (matching.Length == 0)
        {
            return stream.Version == target.ExpectedProjectVersion
                ? (DurableTaskEffectLookup.Absent, null)
                : (DurableTaskEffectLookup.Rejected, null);
        }

        return matching is [{ } item] && ReadModelBackedEventStore.DeserializeEvent(item) is ProjectSetupUpdated committed
            && item.SequenceNumber == target.ExpectedProjectVersion + 1
            && committed.TenantId == target.TenantId && committed.ProjectId == target.ProjectId
            && committed.ActorPrincipalId == target.OriginalActorId && committed.TaskId == step.Task.TaskId
            && committed.ExpectedProjectVersion == target.ExpectedProjectVersion && committed.CredentialKind == binding.CredentialKind
            && committed.IdempotencyKey == step.Key && committed.IdempotencyFingerprint == "sha256:" + step.Task.RequestSha256
            && ProjectCommandValidator.SetupValuesEqual(committed.Setup, binding.Setup)
            ? (DurableTaskEffectLookup.Committed, ReceiptFor(item.SequenceNumber))
            : (DurableTaskEffectLookup.Unresolved, null);
    }
}
#endif
