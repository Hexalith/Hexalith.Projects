// <copyright file="ConversationStartSetupCurrentProofSource.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Queries;

using System.Text.Json;

using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

/// <summary>Uses the existing signed EventStore owner-query transport with its verified originating assertion.</summary>
internal sealed class ConversationStartSetupCurrentProofSource(IHttpContextAccessor accessor) : IConversationStartSetupCurrentProofSource
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <inheritdoc/>
    public async Task<ProjectionCurrentProof?> InspectAsync(ProjectionOwnerSelection owner, CancellationToken cancellationToken)
    {
        DelegatedOwnerQueryClient? client = accessor.HttpContext?.RequestServices.GetService<DelegatedOwnerQueryClient>();
        if (client is null) return null;
        QueryResult result = await client.InvokeAsync(new(owner.TenantId, owner.Domain, owner.AggregateId,
            InspectProjectionCurrentQuery.QueryType,
            Payload: JsonSerializer.SerializeToElement(new InspectProjectionCurrentQuery(owner), JsonOptions)),
            cancellationToken).ConfigureAwait(false);
        return result.Success ? result.GetPayload().Deserialize<ProjectionCurrentProof>(JsonOptions) : null;
    }
}
