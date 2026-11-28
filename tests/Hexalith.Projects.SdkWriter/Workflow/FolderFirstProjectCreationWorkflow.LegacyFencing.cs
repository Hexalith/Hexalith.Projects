// <copyright file="FolderFirstProjectCreationWorkflow.LegacyFencing.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Events;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Claims;
using Hexalith.Projects.SdkWriter.Reconstruction;
using Hexalith.Projects.SdkWriter.Storage;

public sealed partial class FolderFirstProjectCreationWorkflow
{
    private const string ReconstructionActor = "legacy-claim-reconstruction";

    /// <summary>Applies the frozen legacy inventory while test-host admission and reads are fenced.</summary>
    /// <param name="tenantId">The single Tenant in the inventory.</param>
    /// <param name="projectHeads">The test host's trusted, complete legacy Project inventory, with expected stream versions
    /// and the independently inventoried binding for each partial history.</param>
    /// <param name="folderIds">Inventory of current and referenced Folder identities in scope.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the test host can open admission and reads.</returns>
    public async Task ReconstructLegacyFolderClaimsAsync(
        string tenantId,
        IReadOnlyDictionary<string, (long Version, string? IncompleteFolderId)> projectHeads,
        IReadOnlyCollection<string> folderIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentNullException.ThrowIfNull(projectHeads);
        ArgumentNullException.ThrowIfNull(folderIds);
        if (!_requiresLegacyReconstruction)
        {
            throw new InvalidOperationException("Legacy claim reconstruction requires a fenced test host.");
        }

        string[] folders = folderIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var heads = projectHeads.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        string inventoryHash = Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new
            {
                Heads = heads.Select(pair => new { ProjectId = pair.Key, pair.Value.Version, pair.Value.IncompleteFolderId }),
                Folders = folders,
            }, JsonOptions)));
        string completionKey = LegacyReconstructionKey(tenantId);
        string? completed = (await _store.GetAsync<string>(_storeName, completionKey, cancellationToken).ConfigureAwait(false)).Value;
        if (completed is not null)
        {
            if (!string.Equals(completed, inventoryHash, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Legacy claim reconstruction already completed for a different inventory.");
            }

            return;
        }

        string planKey = completionKey + ":plan";
        PersistedLegacyFolderClaimPlan? plan = (await _store.GetAsync<PersistedLegacyFolderClaimPlan>(
            _storeName, planKey, cancellationToken).ConfigureAwait(false)).Value;
        if (plan is null)
        {
            PersistedLegacyFolderClaimPlan candidate = await PlanLegacyClaimsAsync(
                tenantId, heads, folders, inventoryHash, cancellationToken).ConfigureAwait(false);
            if (await _store.TrySaveAsync(_storeName, planKey, candidate, string.Empty, cancellationToken).ConfigureAwait(false))
            {
                plan = candidate;
            }
            else
            {
                plan = (await _store.GetAsync<PersistedLegacyFolderClaimPlan>(
                    _storeName, planKey, cancellationToken).ConfigureAwait(false)).Value;
            }
        }

        if (plan is null || plan.InventoryHash != inventoryHash)
        {
            throw new InvalidOperationException("Legacy claim reconstruction cannot confirm the frozen inventory.");
        }

        // Preserve the original decisions across the close commands, which erase the prior active holder.
        foreach (string folderId in plan.ClosedFolderIds)
        {
            (ProjectFolderClaimState state, StoredEventStream stream) = await ReadLegacyClaimAsync(tenantId, folderId, cancellationToken).ConfigureAwait(false);
            await ApplyLegacyClaimCommandAsync(state, stream,
                new CloseProjectFolderClaim("legacy_history_unavailable"), cancellationToken).ConfigureAwait(false);
        }

        foreach ((string folderId, string projectId) in plan.IncumbentClaims)
        {
            (ProjectFolderClaimState state, StoredEventStream stream) = await ReadLegacyClaimAsync(tenantId, folderId, cancellationToken).ConfigureAwait(false);
            if (state.IsActive && state.ActiveClaim?.ProjectId == projectId)
            {
                continue;
            }

            await ApplyLegacyClaimCommandAsync(state, stream,
                new AcquireProjectFolderClaim(projectId, ReconstructionActor, $"legacy/{projectId}/1"),
                cancellationToken).ConfigureAwait(false);
        }

        foreach (string projectId in plan.QuarantinedProjectIds)
        {
            await PersistLegacyQuarantineAsync(tenantId, projectId, cancellationToken).ConfigureAwait(false);
        }

        await RecordLegacyInventoryAsync(completionKey, inventoryHash, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PersistedLegacyFolderClaimPlan> PlanLegacyClaimsAsync(
        string tenantId,
        IReadOnlyDictionary<string, (long Version, string? IncompleteFolderId)> projectHeads,
        string[] folders,
        string inventoryHash,
        CancellationToken cancellationToken)
    {
        Dictionary<string, ProjectFolderClaimState> claims = new(StringComparer.Ordinal);
        foreach (string folderId in folders)
        {
            var claim = await ReadLegacyClaimAsync(tenantId, folderId, cancellationToken).ConfigureAwait(false);
            claims.Add(LegacyProjectFolderClaimReconstructor.FolderKey(tenantId, folderId), claim.State);
        }

        List<LegacyProjectHistorySnapshot> snapshots = [];
        foreach ((string projectId, (long expectedVersion, string? incompleteFolderId)) in projectHeads)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedVersion);
            StoredEventStream stream = await _eventStore.ReadStreamAsync(
                tenantId, ProjectSdkAggregate.DomainName, projectId, cancellationToken).ConfigureAwait(false);
            if (!MatchesStream(stream, tenantId, ProjectSdkAggregate.DomainName, projectId) || stream.Version > expectedVersion)
            {
                throw new InvalidOperationException("The persisted Project stream does not match the frozen legacy inventory.");
            }

            IEventPayload[] payloads = stream.Events.Select(ReadModelBackedEventStore.DeserializeEvent).ToArray();
            if (payloads.Any(payload => payload is not IProjectEvent and not IRejectionEvent || payload is ProjectFolderClaimRejected))
            {
                throw new InvalidOperationException("Unexpected event in the legacy Project stream.");
            }

            // Rejections that do not implement IProjectEvent have no binding effect.
            IProjectEvent[] events = payloads.OfType<IProjectEvent>().ToArray();
            bool incomplete = stream.Version != expectedVersion || stream.Version != payloads.Length
                || stream.Events.Where((stored, index) => stored.SequenceNumber != index + 1L).Any();
            if ((incomplete && (incompleteFolderId is null
                    || !claims.ContainsKey(LegacyProjectFolderClaimReconstructor.FolderKey(tenantId, incompleteFolderId))))
                || LegacyProjectFolderClaimReconstructor.ExtractReferencedFolderIds(events)
                    .Any(folder => !claims.ContainsKey(LegacyProjectFolderClaimReconstructor.FolderKey(tenantId, folder))))
            {
                throw new InvalidOperationException("The legacy inventory does not establish the affected Folder identities.");
            }

            snapshots.Add(new LegacyProjectHistorySnapshot(tenantId, projectId, events, incomplete)
            {
                IncompleteFolderId = incomplete ? incompleteFolderId : null,
            });
        }

        LegacyProjectFolderClaimPlan plan = LegacyProjectFolderClaimReconstructor.Reconstruct(
            snapshots, folders.Select(folder => (tenantId, folder)), claims);
        Dictionary<string, string> incumbents = new(StringComparer.Ordinal);
        List<string> closed = [];
        foreach (string folderId in folders)
        {
            string key = LegacyProjectFolderClaimReconstructor.FolderKey(tenantId, folderId);
            if (plan.IncumbentClaims.TryGetValue(key, out string? incumbent))
            {
                incumbents.Add(folderId, incumbent);
            }
            else if (plan.ClosedFolderKeys.Contains(key))
            {
                closed.Add(folderId);
            }
        }

        return new PersistedLegacyFolderClaimPlan(
            inventoryHash, incumbents, closed.ToArray(),
            snapshots.Where(snapshot => plan.QuarantinedProjectKeys.Contains(
                LegacyProjectFolderClaimReconstructor.ProjectKey(tenantId, snapshot.ProjectId)))
                .Select(snapshot => snapshot.ProjectId).ToArray());
    }

    /// <summary>Reads the quarantine disposition for an already-authorized Project target in the isolated host.</summary>
    /// <param name="tenantId">The authenticated Tenant.</param>
    /// <param name="projectId">The authorized Project target.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A payload-free unavailable response for a quarantined Project, or null to proceed with the normal read.</returns>
    public async Task<ProjectContextReadResponse?> ReadLegacyQuarantineAsync(
        string tenantId, string projectId, CancellationToken cancellationToken = default)
    {
        bool unavailable = !await IsLegacyAdmissionOpenAsync(tenantId, cancellationToken).ConfigureAwait(false)
            || await IsLegacyQuarantinedAsync(tenantId, projectId, cancellationToken).ConfigureAwait(false);
        return unavailable
            ? ProjectContextAdmissionAssembler.Unavailable(projectId, ProjectLifecycle.Active, _timeProvider.GetUtcNow(),
                projectVersion: 0, projectCurrent: false, folderIncluded: false, setupCurrent: false, authorizationCurrent: true,
                ProjectContextUnavailableCause.CorruptionOrAuthorizationUncertainty).ToReadResponse()
            : null;
    }

    /// <summary>Reads a reservation identity for trusted test assertions, including hidden or rejected tasks.</summary>
    /// <param name="taskId">The admitted Durable Task identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The reserved Project identifier, or null when absent.</returns>
    public async Task<string?> GetTrustedReservedProjectIdAsync(string taskId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(taskId);
        return (await ReadTaskMetadataAsync(taskId, cancellationToken).ConfigureAwait(false))?.ProjectId;
    }

    private static string LegacyQuarantineKey(string tenantId, string projectId)
        => "story71:legacy-quarantine:v1:" + LegacyProjectFolderClaimReconstructor.ProjectKey(tenantId, projectId);

    private static string LegacyReconstructionKey(string tenantId)
        => $"story71:legacy-claim-reconstruction:v1:{tenantId.Length}:{tenantId}";

    private static bool MatchesStream(StoredEventStream stream, string tenantId, string domain, string aggregateId)
        => stream.TenantId == tenantId && stream.Domain == domain && stream.AggregateId == aggregateId;

    private async Task RecordLegacyInventoryAsync(string key, string inventoryHash, CancellationToken cancellationToken)
    {
        if (!await _store.TrySaveAsync(_storeName, key, inventoryHash, string.Empty, cancellationToken).ConfigureAwait(false)
            && !string.Equals(inventoryHash, (await _store.GetAsync<string>(
                _storeName, key, cancellationToken).ConfigureAwait(false)).Value, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Legacy claim reconstruction cannot confirm the frozen inventory.");
        }
    }

    private async Task<bool> IsLegacyAdmissionOpenAsync(string tenantId, CancellationToken cancellationToken)
        => !_requiresLegacyReconstruction || (await _store.GetAsync<string>(
            _storeName, LegacyReconstructionKey(tenantId), cancellationToken).ConfigureAwait(false)).Value is not null;

    private async Task<bool> IsLegacyQuarantinedAsync(string tenantId, string projectId, CancellationToken cancellationToken)
        => (await _store.GetAsync<string>(
            _storeName, LegacyQuarantineKey(tenantId, projectId), cancellationToken).ConfigureAwait(false)).Value is not null;

    private async Task<(ProjectFolderClaimState State, StoredEventStream Stream)> ReadLegacyClaimAsync(
        string tenantId, string folderId, CancellationToken cancellationToken)
    {
        var claim = await RehydrateClaimStateAsync(tenantId, folderId, cancellationToken).ConfigureAwait(false);
        if (!MatchesStream(claim.Stream, tenantId, ProjectFolderClaimAggregate.DomainName, folderId)
            || claim.State.Version != claim.Stream.Version
            || (claim.Stream.Version > 0 && (claim.State.TenantId != tenantId || claim.State.FolderId != folderId)))
        {
            throw new InvalidOperationException("The persisted Folder claim history could not be verified.");
        }

        return claim;
    }

    private async Task ApplyLegacyClaimCommandAsync<TCommand>(
        ProjectFolderClaimState state,
        StoredEventStream stream,
        TCommand command,
        CancellationToken cancellationToken)
    {
        CommandEnvelope envelope = BuildEnvelope(
            stream.TenantId, ProjectFolderClaimAggregate.DomainName, stream.AggregateId, typeof(TCommand).Name,
            command, ReconstructionActor, ReconstructionActor, ReconstructionActor, ReconstructionActor);
        DomainResult result = await ((IDomainProcessor)_claimAggregate).ProcessAsync(envelope, state).ConfigureAwait(false);
        if (result.IsNoOp)
        {
            return;
        }

        if (!result.IsSuccess || !(await _eventStore.TryAppendAsync(
            stream.TenantId, stream.Domain, stream.AggregateId, stream.Version, result.Events,
            ReconstructionActor, envelope.CorrelationId, envelope.MessageId, cancellationToken).ConfigureAwait(false)).Succeeded)
        {
            throw new InvalidOperationException("Legacy claim reconstruction could not confirm a claim stream update.");
        }
    }

    private async Task PersistLegacyQuarantineAsync(string tenantId, string projectId, CancellationToken cancellationToken)
    {
        string key = LegacyQuarantineKey(tenantId, projectId);
        if (!await _store.TrySaveAsync(_storeName, key, "unavailable", string.Empty, cancellationToken).ConfigureAwait(false)
            && !await IsLegacyQuarantinedAsync(tenantId, projectId, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Legacy Project quarantine could not be confirmed.");
        }

        _ = await ProjectToSupportedReadModelAsync(tenantId, projectId, ReconstructionActor, cancellationToken).ConfigureAwait(false);
        ProjectReadModel? detail = (await _store.GetAsync<ProjectReadModel>(
            _storeName, ProjectReadModelKeys.Detail(tenantId, projectId), cancellationToken).ConfigureAwait(false)).Value;
        ProjectReadIndex? index = (await _store.GetAsync<ProjectReadIndex>(
            _storeName, ProjectReadModelKeys.Index(tenantId), cancellationToken).ConfigureAwait(false)).Value;
        if (detail is not { Freshness: EvidenceFreshnessState.Unavailable, Detail: null }
            || index is null || index.ProjectIds.Contains(projectId, StringComparer.Ordinal)
            || !index.UnavailableProjectIds.Contains(projectId, StringComparer.Ordinal))
        {
            throw new InvalidOperationException("Legacy Project quarantine projection could not be confirmed.");
        }
    }
}
#endif
