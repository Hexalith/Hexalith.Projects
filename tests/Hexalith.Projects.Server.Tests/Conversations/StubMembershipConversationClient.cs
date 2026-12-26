using Hexalith.Conversations.Client;
using Hexalith.Conversations.Contracts.Commands;
using Hexalith.Conversations.Contracts.Queries;
using Hexalith.Conversations.Contracts.Results;

namespace Hexalith.Projects.Server.Tests.Conversations;

/// <summary>Controlled <see cref="IConversationClient"/> stub for native membership unit tests.</summary>
/// <param name="getConversation">Delegate invoked for <see cref="GetConversationAsync"/>.</param>
internal sealed class StubMembershipConversationClient(
    Func<GetConversationQuery, CancellationToken, Task<ConversationClientResult<ConversationDetailResult>>> getConversation)
    : IConversationClient
{
    /// <summary>Gets the number of <see cref="GetConversationAsync"/> invocations observed.</summary>
    public int InvocationCount { get; private set; }

    /// <summary>Gets the most recent <see cref="GetConversationQuery"/> received.</summary>
    public GetConversationQuery? LastQuery { get; private set; }

    /// <inheritdoc/>
    public Task<ConversationClientResult<ConversationDetailResult>> GetConversationAsync(
        GetConversationQuery query,
        CancellationToken cancellationToken = default)
    {
        InvocationCount++;
        LastQuery = query;
        return getConversation(query, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<ConversationClientResult<ConversationCreatedResult>> CreateConversationAsync(
        CreateConversationCommand command,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<ConversationClientResult<ConversationCommandAcceptedResult>> AppendMessageAsync(
        AppendMessageCommand command,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<ConversationClientResult<ConversationCommandAcceptedResult>> ReassignConversationProjectAsync(
        ReassignConversationProjectCommand command,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    /// <inheritdoc/>
    public Task<ConversationClientResult<ConversationListResult>> ListConversationsAsync(
        ListConversationsQuery query,
        CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}
