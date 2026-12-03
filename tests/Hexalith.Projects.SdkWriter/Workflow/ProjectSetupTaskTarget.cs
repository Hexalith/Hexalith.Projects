#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

/// <summary>Owner-authority scope bound to the task. This value contains no credential or descriptive metadata.</summary>
/// <param name="TenantId">The authoritative Tenant.</param>
/// <param name="OriginalActorId">The original Project User.</param>
/// <param name="ProjectId">The target Project.</param>
/// <param name="FolderId">The bound Folder in that Project version.</param>
/// <param name="ExpectedProjectVersion">The Project stream version against which the request was admitted.</param>
public sealed record ProjectSetupTaskTarget(
    string TenantId, string OriginalActorId, string ProjectId, string FolderId, long ExpectedProjectVersion);
#endif
