#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Limits the platform admission call to its exact authenticated scope and normalized intent.</summary>
internal sealed class ProjectSetupAdmissionAuthorizer(
    Func<DurableTaskScope, string, CancellationToken, ValueTask<bool>> authorize) : IDurableTaskAdmissionAuthorizer
{
    /// <inheritdoc />
    public async ValueTask<DurableTaskAdmissionAuthority> AuthorizeAsync(
        DurableTaskScope scope, string requestSha256, CancellationToken cancellationToken)
        => new(await authorize(scope, requestSha256, cancellationToken).ConfigureAwait(false), false, null);
}
#endif
