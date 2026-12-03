namespace Hexalith.Projects.SetupCompletion;

/// <summary>Exact worker read scope to be checked against committed admission and current owner authority.</summary>
/// <param name="TenantId">The admitted Tenant.</param>
/// <param name="OriginalActorId">The admitted actor, never the worker identity.</param>
/// <param name="ProjectId">The admitted Project.</param>
/// <param name="FolderId">The Folder bound at admission.</param>
/// <param name="ExpectedProjectVersion">The version admitted for the update.</param>
/// <param name="TaskId">The committed task identifier.</param>
/// <param name="StepKey">The stable completion read step key.</param>
/// <param name="Fence">The current lease generation.</param>
/// <param name="RequestSha256">The committed normalized intent digest.</param>
internal sealed record ProjectSetupReadScope(
    string TenantId, string OriginalActorId, string ProjectId, string FolderId,
    long ExpectedProjectVersion, string TaskId, string StepKey, long Fence, string RequestSha256);
