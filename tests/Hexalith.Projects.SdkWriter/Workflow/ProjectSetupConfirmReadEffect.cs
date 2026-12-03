#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Globalization;

using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.SetupCompletion;

/// <summary>Confirms the exact committed, authorized Project read under the current fenced attempt.</summary>
internal sealed class ProjectSetupConfirmReadEffect(
    ProjectSetupReadConfirmation read, ProjectSetupTaskBinding binding, ProjectSetupCommitFence fence,
    string leaseOwner, IProjectSetupAuthority authority) : IDurableTaskEffect
{
    /// <summary>Content-free diagnostic for this attempt only, never projected into the public task response.</summary>
    internal ProjectSetupReadOutcome? Outcome { get; private set; }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        ProjectSetupReadRequest request = new(ScopeFor(binding, step), binding.Setup, binding.MetadataReferenceSha256);
        int authorizations = 0;
        ProjectSetupReadResult result = await read(request, async (candidate, token) =>
        {
            if (!await fence.IsReadCurrentAsync(step, leaseOwner, candidate, token).ConfigureAwait(false))
            {
                return ProjectSetupReadOutcome.WrongScope;
            }

            ProjectSetupReadScope scope = candidate.Scope;
            ActorAuthorityStatus permission = await authority.CheckReadAsync(
                binding.Target, scope.TaskId, scope.StepKey, scope.Fence, scope.RequestSha256, token).ConfigureAwait(false);
            if (!await fence.IsReadCurrentAsync(step, leaseOwner, candidate, token).ConfigureAwait(false))
            {
                return ProjectSetupReadOutcome.WrongScope;
            }

            if (permission == ActorAuthorityStatus.Allowed)
            {
                Interlocked.Increment(ref authorizations);
                return ProjectSetupReadOutcome.Confirmed;
            }

            return permission == ActorAuthorityStatus.Denied ? ProjectSetupReadOutcome.Denied : ProjectSetupReadOutcome.Unavailable;
        }, cancellationToken).ConfigureAwait(false);
        ProjectSetupReadOutcome outcome = result.Outcome;
        if (outcome == ProjectSetupReadOutcome.Confirmed
            && (result.ConfirmedScope != request.Scope || authorizations != 2
                || !await fence.IsReadCurrentAsync(step, leaseOwner, request, cancellationToken).ConfigureAwait(false)))
        {
            outcome = ProjectSetupReadOutcome.WrongScope;
        }

        Outcome = outcome;
        if (outcome != ProjectSetupReadOutcome.Confirmed)
        {
            // The append is irreversible. No read refusal may turn it into a task rejection or a receipt.
            throw new IOException("The authorized Setup completion read did not confirm the admitted update.");
        }

        return (DurableTaskEffectLookup.Committed, Receipt(request.Scope.ExpectedProjectVersion + 1, step.Fence));
    }

    /// <inheritdoc />
    public Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
        => LookupAsync(step, cancellationToken);

    /// <summary>Validates an attempted read against the private values recovered directly from committed storage.</summary>
    internal static bool MatchesRequest(ProjectSetupReadRequest request, ProjectSetupTaskBinding stored, DurableTaskEffectStep step)
        => request.Scope == ScopeFor(stored, step)
            && ProjectCommandValidator.SetupValuesEqual(request.Setup, stored.Setup)
            && request.MetadataReferenceSha256 == stored.MetadataReferenceSha256;

    /// <summary>Recognizes only the new fenced receipt, including one persisted by a prior authorized worker.</summary>
    internal static bool IsReceipt(string receipt, long version, long currentFence)
    {
        string prefix = ReceiptPrefix(version);
        return receipt.StartsWith(prefix, StringComparison.Ordinal)
            && long.TryParse(receipt.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out long fence)
            && fence > 0 && fence <= currentFence && receipt == Receipt(version, fence);
    }

    private static ProjectSetupReadScope ScopeFor(ProjectSetupTaskBinding binding, DurableTaskEffectStep step)
        => new(step.Task.Scope.TenantId, step.Task.Scope.ActorId, binding.Target.ProjectId, binding.Target.FolderId,
            binding.Target.ExpectedProjectVersion, step.Task.TaskId, step.Key, step.Fence, step.Task.RequestSha256);

    private static string Receipt(long version, long fence)
        => ReceiptPrefix(version) + fence.ToString(CultureInfo.InvariantCulture);

    private static string ReceiptPrefix(long version)
        => string.Create(CultureInfo.InvariantCulture, $"setup-read-confirmed:v{version}:f");
}
#endif
