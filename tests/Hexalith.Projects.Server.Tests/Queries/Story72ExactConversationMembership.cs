namespace Hexalith.Projects.Server.Tests.Queries;

using System.Collections.Concurrent;

using Hexalith.Projects.Server.Conversations;

using Shouldly;

/// <summary>Returns scoped owner evidence only for explicit native memberships.</summary>
internal sealed class Story72ExactConversationMembership(string tenant, string project, string actor, params string[] currentIds)
    : IProjectConversationMembershipDirectory
{
    internal ConcurrentQueue<string> CheckedIds { get; } = new();
    internal Func<string, bool>? IsCurrentOverride { get; init; }

    public Task<bool> IsCurrentMemberAsync(string tenantId, string projectId, string conversationId, string originalActorId,
        string correlationId, CancellationToken cancellationToken)
    {
        tenantId.ShouldBe(tenant);
        projectId.ShouldBe(project);
        originalActorId.ShouldBe(actor);
        correlationId.ShouldNotBeNullOrWhiteSpace();
        cancellationToken.ThrowIfCancellationRequested();
        CheckedIds.Enqueue(conversationId);
        return Task.FromResult(IsCurrentOverride?.Invoke(conversationId) ?? currentIds.Contains(conversationId, StringComparer.Ordinal));
    }
}
