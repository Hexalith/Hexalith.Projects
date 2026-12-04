// <copyright file="ConversationStartSetupProofFixture.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Tests.Queries;

using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Queries;

using Shouldly;

/// <summary>Persists real SDK completion evidence and models only the remote head/lifecycle observation.</summary>
internal sealed class ConversationStartSetupProofFixture(InMemoryReadModelStore store) : IConversationStartSetupCurrentProofSource
{
    private const string Catalog = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private NativeSourceProof? _publishedSource;

    internal string Scenario { get; set; } = "current";
    internal Func<Task>? OnInspection { get; set; }
    internal int Inspections { get; private set; }

    internal async Task PublishAsync(ProjectDetailItem detail, CancellationToken cancellationToken)
    {
        _publishedSource = new(1, detail.TenantId, "projects", detail.ProjectId, "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            detail.Sequence, $"head-{detail.Sequence}", new string('a', 64), 1, false);
        var publication = ConversationStartSetupProjectionRecord.Create(detail, _publishedSource, $"batch-{detail.Sequence}");
        ProjectionOwnerSelection owner = publication.Selection.ProjectionOwner;
        string name = ConversationStartSetupProjectionHandler.StoreName;
        string key = ConversationStartSetupProjectionHandler.Key(detail.TenantId, detail.ProjectId);
        string selectionKey = ConversationStartSetupProjectionHandler.SelectionKey(detail.TenantId, detail.ProjectId);
        var prior = await store.GetAsync<ProjectDetailItem>(name, key, cancellationToken).ConfigureAwait(false);
        var priorSelection = await store.GetAsync<ConversationStartSetupProjectionSelection>(name, selectionKey, cancellationToken).ConfigureAwait(false);
        var batch = new ReadModelBatch(new(name, detail.TenantId, owner.Domain, detail.ProjectId, "rebuild", owner.BatchId),
            [ReadModelBatchOperation.Write(key, publication.Detail, prior.ETag is null ? ReadModelBatchConcurrency.CreateOnly : ReadModelBatchConcurrency.Match(prior.ETag)),
             ReadModelBatchOperation.Write(selectionKey, publication.Selection, priorSelection.ETag is null
                ? ReadModelBatchConcurrency.CreateOnly : ReadModelBatchConcurrency.Match(priorSelection.ETag))])
        {
            OwnerSelections = [owner],
        };
        (await store.ExecuteAsync(batch, cancellationToken).ConfigureAwait(false)).Status.ShouldBe(ReadModelBatchStatus.Completed);
        var canonical = await store.GetCompactedAsync<JsonObject>(name, key, cancellationToken).ConfigureAwait(false);
        var persistedDetail = await store.GetAsync<ProjectDetailItem>(name, key, cancellationToken).ConfigureAwait(false);
        var persistedSelection = await store.GetCompactedAsync<ConversationStartSetupProjectionSelection>(name, selectionKey, cancellationToken).ConfigureAwait(false);
        ConversationStartSetupProjectionRecord.Read(canonical.Value!, persistedDetail.Value!, persistedSelection.Value)!.Value.Owner.ShouldBe(owner);
        var completed = await store.ReadOwnerProofAsync(new(owner.TenantId, owner.Domain, owner.AggregateId, owner.ProjectionName, Catalog),
            ConversationStartSetupProjectionHandler.OwnerBinding, cancellationToken).ConfigureAwait(false);
        completed.Proof.ShouldNotBeNull(completed.ReasonCode).Selection.ShouldBe(owner);
    }

    public async Task<ProjectionCurrentProof?> InspectAsync(ProjectionOwnerSelection owner, CancellationToken cancellationToken)
    {
        Inspections++;
        if (OnInspection is { } change) await change().ConfigureAwait(false);
        if (Scenario is "lag" or "rebuilding" or "denied") return null;
        ProjectionOwnerProofResult result = await store.ReadOwnerProofAsync(new(owner.TenantId, owner.Domain,
            owner.AggregateId, owner.ProjectionName, Catalog), ConversationStartSetupProjectionHandler.OwnerBinding,
            cancellationToken).ConfigureAwait(false);
        if (result.Proof is not { } receipt || _publishedSource is not { } source) return null;
        return Scenario switch
        {
            "receipt-mismatch" => new(source, receipt with { ReceiptIdentity = new string('d', 64) }, Catalog),
            "generation-mismatch" => new(source, receipt with { Selection = receipt.Selection with { OwnerGeneration = "other" } }, Catalog),
            "head-mismatch" => new(source with { HeadMessageId = "other" }, receipt, Catalog),
            _ => new(source, receipt, Catalog),
        };
    }
}
