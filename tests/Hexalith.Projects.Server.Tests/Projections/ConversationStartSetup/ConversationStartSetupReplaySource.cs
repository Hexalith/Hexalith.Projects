// <copyright file="ConversationStartSetupReplaySource.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Projections.ConversationStartSetup;

using System.Security.Cryptography;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Streams;

/// <summary>Feeds the SDK verified replay code through its existing stream transport contract.</summary>
internal sealed class ConversationStartSetupReplaySource(AggregateIdentity identity) : IEventStoreGatewayClient
{
    private readonly List<StreamReadEvent> _events = [];

    internal int Reads { get; private set; }

    internal NativeSourceProof Head { get; private set; } = NativeSourceProofCodec.CreateSeed(identity, "01ARZ3NDEKTSV4RRFFQ69G5FAV");

    internal void Append(ProjectionEventDto item)
    {
        string digest = Convert.ToHexStringLower(SHA256.HashData(item.Payload));
        _events.Add(new(item.SequenceNumber, item.EventTypeName, item.Payload, item.SerializationFormat, 1, item.MessageId!,
            item.CorrelationId, null, item.Timestamp, item.UserId)
        {
            NativeEventDigest = digest,
            GlobalPosition = item.GlobalPosition,
        });
        Head = NativeSourceProofCodec.ExtendDigest(Head, identity, item.SequenceNumber, item.MessageId!, digest);
    }

    public Task<StreamReadPage> ReadStreamAsync(StreamReadRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Reads++;
        if (request.Tenant != identity.TenantId || request.Domain != identity.Domain || request.AggregateId != identity.AggregateId
            || !request.RequireNativeProof)
            throw new InvalidOperationException("The fixture received an unexpected source request.");
        StreamReadEvent[] page = _events.Where(item => item.SequenceNumber > request.FromSequence
            && item.SequenceNumber <= (request.ToSequence ?? Head.HeadSequence)).Take(request.PageSize).ToArray();
        return Task.FromResult(new StreamReadPage(identity.TenantId, identity.Domain, identity.AggregateId, page,
            new(request.FromSequence, request.ToSequence, page.LastOrDefault()?.SequenceNumber, Head.HeadSequence,
                page.Length, false, null) { NativeProof = Head }));
    }

    public Task<SubmitCommandResponse> SubmitCommandAsync(SubmitCommandRequest request, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<EventStoreQueryResult> SubmitQueryAsync(SubmitQueryRequest request, string? ifNoneMatch = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<EventStoreQueryResult<T>> SubmitQueryAsync<T>(SubmitQueryRequest request, string? ifNoneMatch = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
