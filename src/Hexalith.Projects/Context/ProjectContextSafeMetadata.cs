namespace Hexalith.Projects.Context;

using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;

/// <summary>Withholds descriptive labels on ordinary context reads without changing identities or array order.</summary>
public static class ProjectContextSafeMetadata
{
    /// <summary>Applies the ordinary context disclosure policy to supported admission.</summary>
    public static ProjectContextAdmission Sanitize(ProjectContextAdmission value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value with
        {
            Setup = WithoutPrivatePolicy(value.Setup),
            ProjectFolder = Safe(value.ProjectFolder),
            Conversations = value.Conversations.Select(SafeRequired).ToArray(),
            FileReferences = value.FileReferences.Select(SafeRequired).ToArray(),
            MemoryReferences = value.MemoryReferences.Select(SafeRequired).ToArray(),
            Excluded = value.Excluded.Where(item => IsVerifiedOrNotConfigured(value.Setup, item.ReferenceKind,
                item.ReferenceId, item.FailedCheck)).ToArray(),
            Evaluations = value.Evaluations.Where(item => IsVerifiedOrNotConfigured(value.Setup, item.ReferenceKind,
                item.ReferenceId, item.FailedCheck)).ToArray(),
        };
    }

    /// <summary>Applies ordinary disclosure and maps new diagnostics onto the retained closed wire vocabulary.</summary>
    public static ProjectContext Sanitize(ProjectContext value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value with
        {
            Setup = WithoutPrivatePolicy(value.Setup),
            ProjectFolder = Safe(value.ProjectFolder),
            Conversations = value.Conversations.Select(SafeRequired).ToArray(),
            FileReferences = value.FileReferences.Select(SafeRequired).ToArray(),
            MemoryReferences = value.MemoryReferences.Select(SafeRequired).ToArray(),
            Excluded = value.Excluded.Where(item => IsVerifiedOrNotConfigured(value.Setup, item.ReferenceKind,
                item.ReferenceId, item.FailedCheck)).Select(item => item.FailedCheck == ProjectContextInclusionCheck.SetupReferencePolicy
                ? new ProjectContextExclusion(item.ReferenceKind, item.ReferenceId, item.ReferenceState, item.ReasonCode,
                    ProjectContextInclusionCheck.ReferenceKindAllowlist, null)
                : item).ToArray(),
        };
    }

    /// <summary>Withholds unverified configured IDs and maps diagnostics onto the retained explanation vocabulary.</summary>
    public static IReadOnlyList<ProjectContextEvaluation> RetainedEvaluations(
        ProjectSetup? setup, IReadOnlyList<ProjectContextEvaluation> evaluations)
    {
        ArgumentNullException.ThrowIfNull(evaluations);
        return evaluations.Where(item => IsVerifiedOrNotConfigured(setup, item.ReferenceKind, item.ReferenceId, item.FailedCheck))
            .Select(item => item.FailedCheck == ProjectContextInclusionCheck.SetupReferencePolicy
                ? new ProjectContextEvaluation(item.ReferenceKind, item.ReferenceId, item.ResultState,
                    ProjectContextInclusionCheck.ReferenceKindAllowlist, item.ReasonCode, null, item.ObservedAt)
                : item).ToArray();
    }

    private static bool IsVerifiedOrNotConfigured(
        ProjectSetup? setup, string kind, string id, ProjectContextInclusionCheck? failedCheck)
        => failedCheck is null or ProjectContextInclusionCheck.SetupReferencePolicy
            || setup?.ReferencePolicy?.Any(rule => rule is not null && rule.ReferenceId == id && kind == (rule.Kind switch
            {
                ProjectContextSourceKind.ProjectFolder => "folder",
                ProjectContextSourceKind.FileReference => "file",
                ProjectContextSourceKind.Memory => "memory",
                ProjectContextSourceKind.Conversation => "conversation",
                _ => null,
            })) != true;

    /// <summary>Withholds private configured IDs from an ordinary or retained Setup read.</summary>
    public static ProjectSetup? WithoutPrivatePolicy(ProjectSetup? setup)
        => setup?.ReferencePolicy is null ? setup : setup with { ReferencePolicy = null };

    private static ProjectContextReference? Safe(ProjectContextReference? value) => value is null ? null : SafeRequired(value);
    private static ProjectContextReference SafeRequired(ProjectContextReference value)
        => new(value.ReferenceKind, value.ReferenceId, null, value.ReferenceState, value.ReasonCode, value.ObservedAt);
}
