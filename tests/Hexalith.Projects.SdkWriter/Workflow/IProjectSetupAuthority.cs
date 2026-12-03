#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using Hexalith.Projects.SdkWriter.Admission;

/// <summary>Story 7.2 test-composition boundary for verified ingress and current owner evidence.</summary>
public interface IProjectSetupAuthority
{
    /// <summary>Checks verified Project User or exact delegated scope, plus current same-Tenant Folder manage for the original actor.</summary>
    ValueTask<ActorAuthorityStatus> CheckAdmissionAsync(
        VerifiedProjectSetupCaller caller, ProjectSetupTaskTarget target, CancellationToken cancellationToken);

    /// <summary>Checks current same-Tenant Folder manage for the original actor through the task-bounded commit credential.</summary>
    ValueTask<ActorAuthorityStatus> CheckCommitAsync(
        ProjectSetupTaskTarget target, string taskId, string stepKey, CancellationToken cancellationToken);

    /// <summary>Checks current Tenant, Project and Folder read authority for the committed original actor, without an HTTP identity.</summary>
    ValueTask<ActorAuthorityStatus> CheckReadAsync(
        ProjectSetupTaskTarget target, string taskId, string stepKey, long fence, string requestSha256,
        CancellationToken cancellationToken);

    /// <summary>Checks current native membership with Conversations, scoped to the same Tenant, Project, and original actor.</summary>
    ValueTask<ActorAuthorityStatus> CheckConversationMembershipAsync(
        ProjectSetupTaskTarget target, string conversationId, CancellationToken cancellationToken);
}
#endif
