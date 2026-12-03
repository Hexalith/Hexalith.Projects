#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Globalization;

using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Contracts.Queries;

/// <summary>Requires the supported authorized read to confirm the exact committed version and values.</summary>
internal sealed class ProjectSetupConfirmReadEffect(
    ProjectSetupReadConfirmation read, ProjectSetupTaskBinding binding) : IDurableTaskEffect
{
    /// <inheritdoc />
    public async Task<(DurableTaskEffectLookup Outcome, string? Receipt)> LookupAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
    {
        long version = binding.Target.ExpectedProjectVersion + 1;
        GetProjectResponse? result = await read(binding.Target, step.Task.TaskId, cancellationToken).ConfigureAwait(false);
        if (result is not { LifecycleState: ProjectLifecycle.Active,
                Snapshot.ResponseState: AdmissionResponseState.Complete or AdmissionResponseState.Partial }
            || result.ProjectId != binding.Target.ProjectId || result.Snapshot.ProjectVersion != version
            || !ProjectCommandValidator.SetupValuesEqual(result.Setup, binding.Setup))
        {
            throw new IOException("The authorized read has not confirmed the Setup at its committed version.");
        }

        return (DurableTaskEffectLookup.Committed, "setup-read-confirmed:v" + version.ToString(CultureInfo.InvariantCulture));
    }

    /// <inheritdoc />
    public Task<(DurableTaskEffectLookup Outcome, string? Receipt)> ExecuteAsync(
        DurableTaskEffectStep step, CancellationToken cancellationToken)
        => LookupAsync(step, cancellationToken);
}
#endif
