#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story72;

using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.SdkWriter.Admission;
using Hexalith.Projects.SdkWriter.Workflow;

internal sealed class Story72SetupAuthority(string tenant, string project, string folder, string actor) : IProjectSetupAuthority
{
    public bool CanRead { get; set; } = true;
    public List<(ProjectSetupTaskTarget Target, string TaskId, string StepKey, long Fence, string Hash)> ReadChecks { get; } = [];
    public bool CanManage { get; set; } = true;
    public bool CommitUnavailable { get; set; }
    public bool CanDelegate { get; set; } = true;
    public bool ConversationIsMember { get; set; } = true;
    public Func<int, ActorAuthorityStatus>? NativeOverride { get; set; }
    public Func<int, ActorAuthorityStatus>? AdmissionOverride { get; set; }
    public Func<CancellationToken, Task>? BeforeCommitDecision { get; set; }
    public Func<CancellationToken, Task>? BeforeReadDecision { get; set; }
    public int NativeChecks;
    public int AdmissionChecks;
    public int CommitChecks;

    public ValueTask<ActorAuthorityStatus> CheckAdmissionAsync(
        VerifiedProjectSetupCaller caller, ProjectSetupTaskTarget target, CancellationToken cancellationToken)
    {
        int checks = Interlocked.Increment(ref AdmissionChecks);
        if (AdmissionOverride is not null)
        {
            return ValueTask.FromResult(AdmissionOverride(checks));
        }

        return ValueTask.FromResult(CanManage && Matches(target) && caller.TenantId == tenant && caller.OriginalActorId == actor
            && (caller.CredentialKind == ProjectSetupCredentialKind.Interactive
                || CanDelegate && caller.CredentialKind == ProjectSetupCredentialKind.Delegated)
            ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied);
    }

    public async ValueTask<ActorAuthorityStatus> CheckCommitAsync(
        ProjectSetupTaskTarget target, string taskId, string stepKey, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref CommitChecks);
        if (BeforeCommitDecision is not null)
        {
            await BeforeCommitDecision(cancellationToken).ConfigureAwait(false);
        }

        if (CommitUnavailable)
        {
            return ActorAuthorityStatus.Unavailable;
        }

        return CanManage && Matches(target) && stepKey == taskId + "/step/1"
            ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied;
    }

    public async ValueTask<ActorAuthorityStatus> CheckReadAsync(
        ProjectSetupTaskTarget target, string taskId, string stepKey, long fence, string requestSha256,
        CancellationToken cancellationToken)
    {
        ReadChecks.Add((target, taskId, stepKey, fence, requestSha256));
        if (BeforeReadDecision is not null)
        {
            await BeforeReadDecision(cancellationToken).ConfigureAwait(false);
        }

        return CanRead && Matches(target) && stepKey == taskId + "/step/2"
            && fence > 0 && requestSha256.Length == 64 ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied;
    }

    public ValueTask<ActorAuthorityStatus> CheckConversationMembershipAsync(
        ProjectSetupTaskTarget target, string conversationId, CancellationToken cancellationToken)
    {
        int checks = Interlocked.Increment(ref NativeChecks);
        if (NativeOverride is not null)
        {
            return ValueTask.FromResult(NativeOverride(checks));
        }

        return ValueTask.FromResult(Matches(target) && ConversationIsMember && conversationId is "native-conversation" or "second-native-conversation"
            ? ActorAuthorityStatus.Allowed : ActorAuthorityStatus.Denied);
    }

    private bool Matches(ProjectSetupTaskTarget target)
        => target.TenantId == tenant && target.ProjectId == project && target.FolderId == folder && target.OriginalActorId == actor;
}
#endif
