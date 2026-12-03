#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.Projects.Contracts.Queries;

/// <summary>Executes the supported authorized Project read under the original task binding.</summary>
/// <param name="target">The authorized original actor and target.</param>
/// <param name="taskId">The task whose read is being confirmed.</param>
/// <param name="cancellationToken">The cancellation token.</param>
/// <returns>The authorized result, or null when no authorized proof could be read.</returns>
public delegate Task<GetProjectResponse?> ProjectSetupReadConfirmation(
    ProjectSetupTaskTarget target, string taskId, CancellationToken cancellationToken);
#endif
