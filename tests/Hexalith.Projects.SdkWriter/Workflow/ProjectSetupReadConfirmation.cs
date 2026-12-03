#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.Projects.SetupCompletion;

/// <summary>Executes the internal authorized read with an exact committed-intent and lease check.</summary>
/// <param name="request">The expected values and read attempt recovered from committed admission.</param>
/// <param name="authorize">Verifies persisted binding, active fence and current original-actor authority.</param>
/// <param name="cancellationToken">The worker cancellation token.</param>
/// <returns>Content-free proof or the internal refusal reason.</returns>
internal delegate Task<ProjectSetupReadResult> ProjectSetupReadConfirmation(
    ProjectSetupReadRequest request,
    Func<ProjectSetupReadRequest, CancellationToken, ValueTask<ProjectSetupReadOutcome>> authorize,
    CancellationToken cancellationToken);
#endif
