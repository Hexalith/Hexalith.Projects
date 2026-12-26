// <copyright file="ProjectArchiveConfirmReadEffect.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
using System.Globalization;

using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.ArchiveCompletion;

namespace Hexalith.Projects.SdkWriter.Workflow.Archive;

/// <summary>Step 3 (<c>{taskId}/step/3</c>): confirms the exact committed, authorized Archived Project read under EventStore's active step-execution and lease-expiry guards before terminal <see cref="DurableTaskStatus.Succeeded"/>.</summary>
/// <param name="read">The internal authorized archive completion read delegate.</param>
/// <param name="binding">The private archive binding recovered from committed admission.</param>
/// <param name="admission">The trusted admission coordinator enforcing active lease checks.</param>
/// <param name="leaseOwner">The current worker lease owner identity.</param>
/// <param name="authority">The original-actor read authority checker.</param>
/// <param name="clock">The UTC clock.</param>
internal sealed class ProjectArchiveConfirmReadEffect(
    ProjectArchiveReadConfirmation read,
    ProjectArchiveTaskBinding binding,
    DurableTaskAdmission admission,
    string leaseOwner,
    IProjectArchiveAuthority authority,
    TimeProvider clock) : IDurableTaskEffect
{
    /// <summary>Gets the content-free diagnostic outcome for this attempt only, never projected into public task status.</summary>
    internal ProjectArchiveReadOutcome? Outcome { get; private set; }

    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
    {
        ProjectArchiveReadRequest request = new(ScopeFor(binding, step), binding.ExpectedReferencesSha256);
        int authorizations = 0;
        ProjectArchiveReadResult result = await read(request, async token =>
        {
            if (!await IsReadCurrentAsync(step, request, token).ConfigureAwait(false))
            {
                return ProjectArchiveReadOutcome.WrongScope;
            }

            ProjectArchiveReadScope scope = request.Scope;
            ActorAuthorityStatus permission = await authority
                .CheckReadAsync(binding.Target, binding.CallerRole, scope.TaskId, scope.StepKey, scope.Fence, scope.RequestSha256, token)
                .ConfigureAwait(false);
            if (!await IsReadCurrentAsync(step, request, token).ConfigureAwait(false))
            {
                return ProjectArchiveReadOutcome.WrongScope;
            }

            if (permission == ActorAuthorityStatus.Allowed)
            {
                Interlocked.Increment(ref authorizations);
                return ProjectArchiveReadOutcome.Confirmed;
            }

            return permission == ActorAuthorityStatus.Denied
                ? ProjectArchiveReadOutcome.Denied
                : ProjectArchiveReadOutcome.Unavailable;
        }, cancellationToken).ConfigureAwait(false);

        ProjectArchiveReadOutcome outcome = result.Outcome;
        long expectedVersion = request.Scope.ExpectedProjectVersion + 1;
        if (outcome == ProjectArchiveReadOutcome.Confirmed
            && (result.ObservedVersion != expectedVersion
                || result.ConfirmedScope != request.Scope
                || authorizations != 2
                || !await IsReadCurrentAsync(step, request, cancellationToken).ConfigureAwait(false)))
        {
            outcome = ProjectArchiveReadOutcome.WrongScope;
        }

        Outcome = outcome;
        if (outcome != ProjectArchiveReadOutcome.Confirmed)
        {
            // Step 1 (ProjectArchived) is irreversible. No read refusal or lag may reject the committed archive or write a receipt.
            throw new IOException("The authorized Archive completion read did not confirm the committed archive.");
        }

        return (DurableTaskEffectLookup.Committed, Receipt(expectedVersion, step.Fence));
    }

    /// <inheritdoc />
    public Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step,
        CancellationToken cancellationToken)
        => LookupAsync(step, cancellationToken);

    /// <summary>Recognizes only the fenced step-3 archive completion receipt, including one persisted by a prior authorized worker.</summary>
    /// <param name="receipt">The persisted step-3 receipt.</param>
    /// <param name="version">The committed Project stream version (<c>expectedProjectVersion + 1</c>).</param>
    /// <param name="currentFence">The current worker lease fence.</param>
    /// <returns><see langword="true"/> when the receipt is valid and fenced; otherwise <see langword="false"/>.</returns>
    internal static bool IsReceipt(string receipt, long version, long currentFence)
    {
        string prefix = ReceiptPrefix(version);
        return receipt.StartsWith(prefix, StringComparison.Ordinal)
            && long.TryParse(receipt.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out long fence)
            && fence > 0
            && fence <= currentFence
            && string.Equals(receipt, Receipt(version, fence), StringComparison.Ordinal);
    }

    private async Task<bool> IsReadCurrentAsync(
        DurableTaskEffectStep step,
        ProjectArchiveReadRequest candidate,
        CancellationToken cancellationToken)
    {
        if (step.Number != 3
            || !string.Equals(step.Key, DurableTaskEffectStep.KeyFor(step.Task.TaskId, 3), StringComparison.Ordinal))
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
            || resolved.Number != 3
            || resolved.Task != step.Task
            || !string.Equals(resolved.Key, step.Key, StringComparison.Ordinal)
            || !resolved.AcceptsExecution(step.Fence, clock.GetUtcNow()))
        {
            return false;
        }

        DurableTaskWorkerSnapshot? snapshot = await admission
            .ResolveWorkerSnapshotAsync(step.Task.TaskId, cancellationToken)
            .ConfigureAwait(false);
        if (snapshot is null
            || snapshot.Task != step.Task
            || !string.Equals(resolved.PrivateIntent, snapshot.PrivateIntent, StringComparison.Ordinal)
            || snapshot.Progress is not
                { Status: DurableTaskStatus.Running, EffectPending: true, IrreversibleStep: 1, Attempts: > 0, Checkpoint: 2 })
        {
            return false;
        }

        ProjectArchiveTaskBinding? storedBinding = ProjectArchiveWorkflow.DeserializeBinding(
            resolved.PrivateIntent,
            step.Task.Scope,
            step.Task.RequestSha256);
        return storedBinding is not null
            && string.Equals(
                snapshot.Progress.Receipts[0],
                ProjectArchiveCommitEffect.ReceiptFor(storedBinding.Target.ExpectedProjectVersion + 1),
                StringComparison.Ordinal)
            && ProjectArchiveReleaseClaimEffect.IsReceipt(
                snapshot.Progress.Receipts[1],
                storedBinding.Target.ProjectId,
                storedBinding.Target.FolderClaimGeneration)
            && candidate.Scope == ScopeFor(storedBinding, step)
            && string.Equals(candidate.ExpectedReferencesSha256, storedBinding.ExpectedReferencesSha256, StringComparison.Ordinal);
    }

    private static ProjectArchiveReadScope ScopeFor(ProjectArchiveTaskBinding binding, DurableTaskEffectStep step)
        => new(
            step.Task.Scope.TenantId,
            step.Task.Scope.ActorId,
            binding.Target.ProjectId,
            binding.Target.FolderId,
            binding.Target.ExpectedProjectVersion,
            step.Task.TaskId,
            step.Key,
            step.Fence,
            step.Task.RequestSha256);

    private static string Receipt(long version, long fence)
        => ReceiptPrefix(version) + fence.ToString(CultureInfo.InvariantCulture);

    private static string ReceiptPrefix(long version)
        => string.Create(CultureInfo.InvariantCulture, $"archive-read-confirmed:v{version}:f");
}
#endif
