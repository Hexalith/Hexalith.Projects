// <copyright file="LegacyFencedProjectContextQueryHandler.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.Integration.Tests.Story71;

using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.SdkWriter.Workflow;
using Hexalith.Projects.Server.Queries;

/// <summary>Applies the persisted legacy fence to authorized Context results in the isolated writer host.</summary>
/// <param name="handler">The normal authorized Context handler.</param>
/// <param name="workflow">The writer that owns the persisted fence.</param>
internal sealed class LegacyFencedProjectContextQueryHandler(
    GetProjectContextQueryHandler handler, FolderFirstProjectCreationWorkflow workflow) : IDomainQueryHandler
{
    /// <inheritdoc/>
    public string Domain => handler.Domain;

    /// <inheritdoc/>
    public string QueryType => handler.QueryType;

    /// <inheritdoc/>
    public async Task<QueryResult> ExecuteAsync(QueryEnvelope query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        QueryResult result = await handler.ExecuteAsync(query, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return result;
        }

        ProjectContextReadResponse? quarantined = await workflow.ReadLegacyQuarantineAsync(
            query.TenantId, query.AggregateId, cancellationToken).ConfigureAwait(false);
        return quarantined is null ? result : QueryResult.FromPayload(JsonSerializer.SerializeToElement(quarantined, JsonSerializerOptions.Web));
    }
}
#endif
