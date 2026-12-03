#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Pollable task identity and safe outcome. Contains no Project details or descriptive metadata.</summary>
/// <param name="HttpStatusCode">The disposition of the operation.</param>
/// <param name="TaskId">The admitted task identifier when disclosure is permitted.</param>
/// <param name="Status">The persisted task outcome, if admitted.</param>
/// <param name="ReasonCode">A safe reason code with no request or owner payload.</param>
public sealed record ProjectSetupTaskResult(
    int HttpStatusCode, string? TaskId = null, DurableTaskStatus? Status = null, string? ReasonCode = null);
#endif
