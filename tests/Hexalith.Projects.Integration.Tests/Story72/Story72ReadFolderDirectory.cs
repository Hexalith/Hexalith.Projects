#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story72;

using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Server.Folders;

internal sealed class Story72ReadFolderDirectory(string project, string folder, bool allowsRead) : IProjectFolderDirectory
{
    public Task<ProjectFolderValidationResult> ValidateSetProjectFolderAsync(
        ProjectId projectId, string folderId, string correlationId, CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("The read path must not use a mutation authority check.");

    public Task<ProjectFolderValidationResult> RefreshFolderReferenceAsync(
        ProjectId projectId, string folderId, string correlationId, CancellationToken cancellationToken = default)
        => Task.FromResult(new ProjectFolderValidationResult(
            allowsRead && projectId.Value == project && folderId == folder
                ? ProjectFolderValidationOutcome.Accepted : ProjectFolderValidationOutcome.Denied, correlationId));
}
#endif
