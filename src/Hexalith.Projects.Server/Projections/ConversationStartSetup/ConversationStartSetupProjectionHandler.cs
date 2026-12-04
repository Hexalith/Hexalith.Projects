// <copyright file="ConversationStartSetupProjectionHandler.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Projections.ConversationStartSetup;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectList;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Contracts.Models;

/// <summary>Projects the bounded Conversation-start source from the durable Project event stream.</summary>
[EventStoreDomain(ProjectsServerModule.DomainName)]
public sealed class ConversationStartSetupProjectionHandler(IReadModelStore readModelStore,
    IEnumerable<DomainProjectionOwnerProofRegistration> enrollments) :
    IAsyncDomainProjectionRebuildHandler, IAsyncDomainProjectionReconciliationHandler
{
    /// <summary>The named persisted read-model store backing this projection.</summary>
    internal const string StoreName = "projects-conversation-start-setup";
    /// <summary>The exact SDK projection route.</summary>
    internal const string Route = "conversation-start-setup";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly IReadOnlyDictionary<string, Type> EventTypes = typeof(IProjectEvent).Assembly
        .GetTypes()
        .Where(static type => !type.IsAbstract && !type.IsInterface && typeof(IProjectEvent).IsAssignableFrom(type))
        .ToDictionary(static type => type.FullName!, StringComparer.Ordinal);

    /// <summary>Preserves the ordinary projection constructor with no source-guard enrollment.</summary>
    public ConversationStartSetupProjectionHandler(IReadModelStore readModelStore) : this(readModelStore, []) { }

    private readonly bool _publishesOwnerProof = enrollments.Count(item => item.Domain == ProjectsServerModule.DomainName
        && item.ProjectionType == Route && item.Binding == OwnerBinding && item.Capability.IsSupported
        && item.Capability.HandlerSemantics == "full-replay-v1") == 1;
    private readonly IReadModelStore _readModelStore = readModelStore ?? throw new ArgumentNullException(nameof(readModelStore));

    /// <inheritdoc/>
    public string Domain => "projects";

    /// <inheritdoc/>
    public string ProjectionType => Route;

    /// <inheritdoc/>
    public DomainProjectionRebuildSemantics RebuildSemantics => _publishesOwnerProof
        ? DomainProjectionRebuildSemantics.FullReplay : DomainProjectionRebuildSemantics.Incremental;

    /// <summary>Points SDK receipt inspection to the content-free selection in the same atomic setup publication.</summary>
    internal static ReadModelOwnerProofBinding OwnerBinding { get; } = new(StoreName, Route)
    {
        SelectionKey = request => SelectionKey(request.TenantId, request.AggregateId),
    };

    /// <summary>Creates the exact setup owner declaration for an independently enrolled host.</summary>
    /// <remarks>The enrolling host must also declare the installed <c>project-reads</c> sibling using a
    /// compatible EventStore SDK. Creating the declaration alone does not enroll or activate a route.</remarks>
    public static DomainProjectionOwnerProofRegistration CreateOwnerProofRegistration()
        => new(ProjectsServerModule.DomainName, Route,
            new(1, 1, 1, "full-replay-v1", "projection-owner-proof/v1", null, null), OwnerBinding)
        {
            LegacyCoexistence = new(typeof(ConversationStartSetupProjectionHandler), typeof(ProjectProjectionHandler)),
        };

    /// <summary>Derives the persisted read-model key for a tenant-scoped project.</summary>
    /// <param name="tenantId">The managed tenant identifier.</param>
    /// <param name="projectId">The project identifier.</param>
    /// <returns>The store key.</returns>
    internal static string Key(string tenantId, string projectId) => $"{tenantId}:projects:{projectId}";

    /// <summary>Gets the SDK selection key in this projection's existing store.</summary>
    internal static string SelectionKey(string tenantId, string projectId) => Key(tenantId, projectId) + ":owner";

    /// <inheritdoc/>
    public async Task<DomainProjectionHandlerResult> ProjectAsync(
        ProjectionRequest request,
        string dispatchId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(dispatchId);
        if (!string.Equals(request.Domain, Domain, StringComparison.Ordinal)
            || request.Events is null)
        {
            return DomainProjectionHandlerResult.Failed("invalid-request");
        }

        if (Decode(request, out var envelopes) is { } invalid)
        {
            return DomainProjectionHandlerResult.Failed(invalid);
        }

        string key = Key(request.TenantId, request.AggregateId);
        string abandonedKey = key + ":abandoned";

        // Fold this slice onto whatever is already persisted (Seed), not from Empty (Rebuild) --
        // request.Events is an incremental slice, and folding from Empty would discard every field
        // established by earlier events that this slice does not repeat.
        ReadModelEntry<JsonObject> existing = await _readModelStore
            .GetAsync<JsonObject>(StoreName, key, cancellationToken)
            .ConfigureAwait(false);
        ReadModelEntry<string> abandonedMarker = await _readModelStore
            .GetAsync<string>(StoreName, abandonedKey, cancellationToken)
            .ConfigureAwait(false);
        if (abandonedMarker.Value is not null)
        {
            return existing.Value is not null
                ? DomainProjectionHandlerResult.Failed("invalid-projection-state")
                : DomainProjectionHandlerResult.Completed();
        }

        if (existing.Value?[ConversationStartSetupProjectionRecord.PublicationBatch] is not null)
        {
            return DomainProjectionHandlerResult.Retryable(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
        }

        ProjectDetailProjection seeded = existing.Value is null
            ? ProjectDetailProjection.Empty
            : ProjectDetailProjection.Seed(existing.Value.Deserialize<ProjectDetailItem>(JsonOptions)!);
        ProjectDetailItem? detail;
        try
        {
            detail = seeded.Apply(envelopes).Get(request.TenantId, request.AggregateId);
        }
        catch (InvalidOperationException)
        {
            return DomainProjectionHandlerResult.Failed("invalid-projection-state");
        }

        bool sawAbandonment = envelopes.Any(static e => e.Event is ProjectCreationAbandoned);
        if (sawAbandonment)
        {
            await _readModelStore
                .SaveAsync(StoreName, abandonedKey, "abandoned", cancellationToken)
                .ConfigureAwait(false);
            return DomainProjectionHandlerResult.Completed();
        }

        if (detail is null)
        {
            return DomainProjectionHandlerResult.Completed();
        }

        try
        {
            await ReadModelWritePolicy.UpdateAsync<JsonObject>(
                _readModelStore,
                StoreName,
                key,
                current =>
                {
                    if (current is null)
                    {
                        return JsonSerializer.SerializeToNode(detail, JsonOptions)!.AsObject();
                    }

                    if (current[ConversationStartSetupProjectionRecord.PublicationBatch] is not null)
                    {
                        throw new DomainProjectionRebuildRejectedException(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
                    }

                    ProjectDetailItem prior = current.Deserialize<ProjectDetailItem>(JsonOptions)!;
                    ProjectDetailItem? refolded = ProjectDetailProjection.Seed(prior).Apply(envelopes).Get(request.TenantId, request.AggregateId);
                    return refolded is null || prior.Sequence >= refolded.Sequence
                        ? current : JsonSerializer.SerializeToNode(refolded, JsonOptions)!.AsObject();
                },
                new ReadModelWriteContext("projection", ProjectionType, dispatchId),
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (DomainProjectionRebuildRejectedException exception)
        {
            return DomainProjectionHandlerResult.Retryable(exception.ReasonCode);
        }
        catch (InvalidOperationException)
        {
            return DomainProjectionHandlerResult.Failed("invalid-projection-state");
        }

        return DomainProjectionHandlerResult.Completed();
    }

    /// <inheritdoc/>
    public async Task<DomainProjectionRebuildPlan> PrepareRebuildAsync(
        ProjectionRequest request, string operationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        if (!_publishesOwnerProof || request.Domain != Domain || request.Events is not { Length: > 0 } events
            || events.Where((item, index) => item.SequenceNumber != index + 1L).Any()
            || request.RebuildSourceHeadSequence is { } head && head != events.LongLength)
        {
            throw new DomainProjectionRebuildRejectedException("invalid-replay");
        }

        // Use the existing exact, finite Project fold. Grant/revoke and rejection events advance
        // the native head without masquerading as changes to the setup's last event timestamp.
        ProjectReadModel rebuilt = ProjectReadModelFolder.Fold(request, null);
        if (rebuilt.Freshness != EvidenceFreshnessState.Current || rebuilt.IsCreationAbandoned
            || rebuilt.Sequence != events.LongLength || rebuilt.Detail is not { } rebuiltDetail)
        {
            throw new DomainProjectionRebuildRejectedException("invalid-projection-state");
        }

        ProjectDetailItem detail = rebuiltDetail with { Sequence = rebuilt.Sequence };
        string key = Key(request.TenantId, request.AggregateId);
        ReadModelEntry<JsonObject> prior = await _readModelStore.GetAsync<JsonObject>(StoreName, key, cancellationToken).ConfigureAwait(false);
        ReadModelEntry<string> abandoned = await _readModelStore.GetAsync<string>(StoreName, key + ":abandoned", cancellationToken).ConfigureAwait(false);
        if (abandoned.Value is not null || prior.Value?["sequence"]?.GetValue<long>() > detail.Sequence
            || prior.Value is not null && string.IsNullOrEmpty(prior.ETag))
        {
            throw new DomainProjectionRebuildRejectedException("invalid-projection-state");
        }

        NativeSourceProof? source = request.VerifiedNativeSourceProof;
        if (source is null && prior.Value?[ConversationStartSetupProjectionRecord.PublicationBatch] is not null)
        {
            throw new DomainProjectionRebuildRejectedException(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
        }

        ReadModelBatchConcurrency detailWrite = prior.Value is null
            ? ReadModelBatchConcurrency.CreateOnly : ReadModelBatchConcurrency.Match(prior.ETag!);
        if (source is null)
        {
            return new DomainProjectionRebuildPlan(StoreName, [ReadModelBatchOperation.Write(key, detail, detailWrite)]);
        }

        string selectionKey = SelectionKey(request.TenantId, request.AggregateId);
        var priorSelection = await _readModelStore.GetAsync<ConversationStartSetupProjectionSelection>(StoreName, selectionKey,
            cancellationToken).ConfigureAwait(false);
        if (priorSelection.Value is not null && string.IsNullOrEmpty(priorSelection.ETag))
        {
            throw new DomainProjectionRebuildRejectedException("invalid-projection-state");
        }

        var publication = ConversationStartSetupProjectionRecord.Create(detail, source, operationId);
        return new DomainProjectionRebuildPlan(StoreName,
            [ReadModelBatchOperation.Write(key, publication.Detail, detailWrite),
             ReadModelBatchOperation.Write(selectionKey, publication.Selection, priorSelection.Value is null
                ? ReadModelBatchConcurrency.CreateOnly : ReadModelBatchConcurrency.Match(priorSelection.ETag!))]);
    }

    /// <inheritdoc/>
    public async Task<DomainProjectionHandlerResult> ReconcileAsync(
        ProjectionRequest request, string dispatchId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(dispatchId);
        if (!_publishesOwnerProof)
        {
            return DomainProjectionHandlerResult.Failed(ProjectionDispatchReasonCodes.UnsupportedCapability);
        }

        // Ordinary delivery has no pending multi-key manifest. A guarded replay's immutable
        // receipt and any incomplete SDK batch are reconciled by the owning SDK, not here.
        try
        {
            _ = await _readModelStore.GetCompactedAsync<JsonObject>(StoreName,
                Key(request.TenantId, request.AggregateId), cancellationToken).ConfigureAwait(false);
            return DomainProjectionHandlerResult.Completed();
        }
        catch (Exception exception) when (exception is InvalidOperationException or NotSupportedException)
        {
            return DomainProjectionHandlerResult.Retryable(ProjectionDispatchReasonCodes.DeliveryReconciliationRequired);
        }
    }

    private static string? Decode(ProjectionRequest request, out List<ProjectProjectionEnvelope> envelopes)
    {
        envelopes = new(request.Events.Length);
        foreach (ProjectionEventDto eventDto in request.Events)
        {
            if (!string.Equals(eventDto.SerializationFormat, "json", StringComparison.OrdinalIgnoreCase)
                || !EventTypes.TryGetValue(eventDto.EventTypeName, out Type? eventType))
            {
                return "unsupported-event";
            }

            IProjectEvent? projectEvent;
            try
            {
                projectEvent = JsonSerializer.Deserialize(eventDto.Payload, eventType, JsonOptions) as IProjectEvent;
            }
            catch (JsonException)
            {
                return "invalid-event-payload";
            }

            if (projectEvent is null)
            {
                return "invalid-event-payload";
            }

            envelopes.Add(new ProjectProjectionEnvelope(request.TenantId, eventDto.SequenceNumber, projectEvent));
        }

        return null;
    }
}
