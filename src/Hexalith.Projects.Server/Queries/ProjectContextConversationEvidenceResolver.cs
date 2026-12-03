namespace Hexalith.Projects.Server.Queries;

using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Server.Conversations;

/// <summary>Obtains exact native memberships for a new snapshot without treating configuration as evidence.</summary>
internal static class ProjectContextConversationEvidenceResolver
{
    /// <summary>Checks the full candidate budget before doing native owner lookups, reserving room for the Folder.</summary>
    internal static bool FitsBudget(ProjectSetup? setup, long otherCandidates, int historicalConversations = 0)
        => setup?.ReferencePolicy is not { Count: > 0 } rules
            || rules.Count < ProjectContextReadLimits.MaxReferences
                && 1 + otherCandidates + historicalConversations
                    + rules.Count(static rule => rule is { Kind: ProjectContextSourceKind.Conversation })
                    <= ProjectContextReadLimits.MaxReferences;

    /// <summary>Combines the independently proven request member and native owner results for current snapshot candidates.</summary>
    internal static async Task<IReadOnlyList<ProjectContextConversationEvidence>> ResolveAsync(
        ProjectSetup? setup, IReadOnlyList<ProjectContextConversationEvidence> historicalCandidates, string? verifiedRequestMember,
        IProjectConversationMembershipDirectory? owner, string tenant, string project, string actor, string correlationId,
        DateTimeOffset observedAt, CancellationToken cancellationToken)
    {
        if (setup?.ReferencePolicy is not { Count: > 0 } rules)
        {
            // Historical adapters retain their prior candidate inventory. The requesting member
            // was still verified independently as the admission boundary.
            return historicalCandidates;
        }

        HashSet<string> candidates = historicalCandidates
            .Where(item => item.TrustSignal == ProjectConversationTrustSignal.Current)
            .Select(item => item.ConversationId).ToHashSet(StringComparer.Ordinal);
        HashSet<string> verified = new(StringComparer.Ordinal);
        // Rule names nominate lookups only. No disposition can grant membership, and failed or
        // missing owner proof produces neither a reference nor an ID-bearing omission.
        foreach (ProjectSetupReferenceRule rule in rules)
        {
            if (rule is not null && rule.Kind == ProjectContextSourceKind.Conversation)
            {
                candidates.Add(rule.ReferenceId);
            }
        }

        if (owner is not null)
        {
            foreach (string id in candidates.Order(StringComparer.Ordinal))
            {
                if (ProjectCommandValidator.IsSafePersistedReferenceIdentifier(id)
                    && (id == verifiedRequestMember
                        || await owner.IsCurrentMemberAsync(tenant, project, id, actor, correlationId, cancellationToken).ConfigureAwait(false)))
                {
                    verified.Add(id);
                }
            }
        }

        return verified.Order(StringComparer.Ordinal)
            .Select(id => new ProjectContextConversationEvidence(id, null, ProjectConversationTrustSignal.Current, observedAt))
            .ToArray();
    }
}
