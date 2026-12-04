// <copyright file="ProjectContextQueryExecutor.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Queries;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Server.Projections.ConversationStartSetup;
using Hexalith.Projects.Server.Conversations;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hexalith.EventStore.Contracts.Projections;

/// <summary>
/// Shared zero-write Get/Explain assembly over persisted Project detail and the pure allowlist.
/// </summary>
public sealed class ProjectContextQueryExecutor(
    IReadModelStore readModelStore,
    ProjectAuthorizationGate authorizationGate,
    ProjectQueryEnvelopePrincipalBinding principalBinding,
    ProjectContextInclusionPolicy inclusionPolicy,
    IProjectConversationMembershipDirectory? membership = null,
    TimeProvider? timeProvider = null,
    IConversationStartSetupCurrentProofSource? setupProofs = null)
{
    /// <summary>Preserves the original constructor; callers without native evidence remain unavailable.</summary>
    public ProjectContextQueryExecutor(IReadModelStore readModelStore, ProjectAuthorizationGate authorizationGate,
        ProjectQueryEnvelopePrincipalBinding principalBinding, ProjectContextInclusionPolicy inclusionPolicy)
        : this(readModelStore, authorizationGate, principalBinding, inclusionPolicy, null) { }

    /// <summary>Preserves the additive native membership constructor.</summary>
    public ProjectContextQueryExecutor(IReadModelStore readModelStore, ProjectAuthorizationGate authorizationGate,
        ProjectQueryEnvelopePrincipalBinding principalBinding, ProjectContextInclusionPolicy inclusionPolicy,
        IProjectConversationMembershipDirectory? membership)
        : this(readModelStore, authorizationGate, principalBinding, inclusionPolicy, membership, null) { }

    /// <summary>Preserves the clock-aware constructor for existing Context and Explain callers.</summary>
    public ProjectContextQueryExecutor(IReadModelStore readModelStore, ProjectAuthorizationGate authorizationGate,
        ProjectQueryEnvelopePrincipalBinding principalBinding, ProjectContextInclusionPolicy inclusionPolicy,
        IProjectConversationMembershipDirectory? membership, TimeProvider? timeProvider)
        : this(readModelStore, authorizationGate, principalBinding, inclusionPolicy, membership, timeProvider, null) { }

    private readonly IReadModelStore _readModelStore = readModelStore ?? throw new ArgumentNullException(nameof(readModelStore));
    private readonly ProjectAuthorizationGate _authorizationGate = authorizationGate ?? throw new ArgumentNullException(nameof(authorizationGate));
    private readonly ProjectQueryEnvelopePrincipalBinding _principalBinding = principalBinding ?? throw new ArgumentNullException(nameof(principalBinding));
    private readonly ProjectContextInclusionPolicy _inclusionPolicy = inclusionPolicy ?? throw new ArgumentNullException(nameof(inclusionPolicy));

    /// <summary>Assembles supported Project Context from envelope identity and persisted detail.</summary>
    /// <param name="query">The authenticated query envelope.</param>
    /// <param name="projectId">The canonically parsed query Project identity.</param>
    /// <param name="operationKind">The Get or Explain operation.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The AD-32 admission, including canonical safe denial.</returns>
    public async Task<ProjectContextAdmission> ExecuteAsync(
        QueryEnvelope query,
        string projectId,
        ProjectContextOperationKind operationKind,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset asOf = (timeProvider ?? TimeProvider.System).GetUtcNow();

        if (string.IsNullOrWhiteSpace(query.TenantId)
            || string.IsNullOrWhiteSpace(query.UserId)
            || string.IsNullOrWhiteSpace(projectId)
            || !TargetsMatch(query, projectId)
            || (!_principalBinding.AllowsAnonymousDevelopment
                && (query.Scopes?.Contains("projects.read", StringComparer.Ordinal) != true
                    || string.IsNullOrWhiteSpace(_principalBinding.ExpectedAudience)
                    || query.Audience?.Contains(_principalBinding.ExpectedAudience, StringComparer.Ordinal) != true))
            || !_principalBinding.TryBind(query, out IProjectTenantContextAccessor tenantContext)
            || _principalBinding.HttpContext is not { } httpContext)
        {
            return ProjectContextAdmission.SafeDenial(projectId);
        }

        bool setupRead = operationKind == ProjectContextOperationKind.GetConversationStartSetup;
        string? rowETag = null;
        async Task<ProjectDetailItem?> LoadDetailAsync(string tenantId, string target, CancellationToken token)
        {
            ReadModelEntry<ProjectDetailItem> read = await _readModelStore.GetAsync<ProjectDetailItem>(
                ConversationStartSetupProjectionHandler.StoreName,
                ConversationStartSetupProjectionHandler.Key(tenantId, target), token).ConfigureAwait(false);
            rowETag = read.ETag;
            return read.Value;
        }

        ProjectContextAdmission SetupUnavailable(bool authorizationCurrent)
            => ProjectContextAdmissionAssembler.Unavailable(projectId, ProjectLifecycle.Active,
                (timeProvider ?? TimeProvider.System).GetUtcNow(), projectVersion: 0, projectCurrent: false,
                folderIncluded: false, setupCurrent: false, authorizationCurrent,
                ProjectContextUnavailableCause.MissingOrStaleRequiredContext);

        ProjectAuthorizationResult initialAuthorization = await _authorizationGate
            .AuthorizeSupportedReadAsync(
                projectId,
                tenantContext,
                httpContext,
                query.CorrelationId,
                taskId: null,
                LoadDetailAsync,
                cancellationToken)
            .ConfigureAwait(false);
        ProjectDetailItem? detail = initialAuthorization.ProjectDetail;
        TenantAccessAuthorizationResult? initialTenantAccess = initialAuthorization.TenantAccessResult;
        if (!initialAuthorization.IsAllowed
            || detail is null
            || initialTenantAccess is not { IsAllowed: true }
            || string.IsNullOrWhiteSpace(initialTenantAccess.ProjectionWatermark)
            || !string.Equals(initialTenantAccess.TenantId, query.TenantId, StringComparison.Ordinal)
            || detail.Lifecycle == ProjectLifecycle.Archived
            || !string.Equals(detail.TenantId, query.TenantId, StringComparison.Ordinal)
            || !string.Equals(detail.ProjectId, projectId, StringComparison.Ordinal))
        {
            return ProjectContextAdmission.SafeDenial(projectId);
        }

        string? initialETag = rowETag;
        ProjectAuthorizationResult finalAuthorization = await _authorizationGate
            .AuthorizeSupportedReadAsync(
                projectId,
                tenantContext,
                httpContext,
                query.CorrelationId,
                taskId: null,
                LoadDetailAsync,
                cancellationToken)
            .ConfigureAwait(false);
        ProjectDetailItem? finalDetail = finalAuthorization.ProjectDetail;
        TenantAccessAuthorizationResult? finalTenantAccess = finalAuthorization.TenantAccessResult;
        if (finalTenantAccess is not { IsAllowed: true }
            || string.IsNullOrWhiteSpace(finalTenantAccess.ProjectionWatermark)
            || !string.Equals(finalTenantAccess.TenantId, query.TenantId, StringComparison.Ordinal)
            || !HasStableTenantAuthorizationEvidence(initialTenantAccess, finalTenantAccess))
        {
            return ProjectContextAdmission.SafeDenial(projectId);
        }

        if (IsSupportedDetailStoreFault(finalAuthorization))
        {
            return ProjectContextAdmissionAssembler.Unavailable(
                projectId,
                ProjectLifecycle.Active,
                asOf,
                projectVersion: 0,
                projectCurrent: false,
                folderIncluded: false,
                setupCurrent: false,
                authorizationCurrent: false,
                ProjectContextUnavailableCause.StoreFault);
        }

        if (!finalAuthorization.IsAllowed
            || finalDetail is null
            || !HasStableEventStoreAuthorizationEvidence(
                initialAuthorization.EventStoreValidationResult,
                finalAuthorization.EventStoreValidationResult))
        {
            return ProjectContextAdmission.SafeDenial(projectId);
        }

        if (!ProjectPersistedDetailValidator.IsHeaderValid(detail)
            || !ProjectPersistedDetailValidator.IsHeaderValid(finalDetail))
        {
            return ProjectContextAdmissionAssembler.Unavailable(
                projectId,
                ProjectLifecycle.Active,
                asOf,
                projectVersion: 0,
                projectCurrent: false,
                folderIncluded: false,
                setupCurrent: false,
                authorizationCurrent: true,
                ProjectContextUnavailableCause.CorruptionOrAuthorizationUncertainty);
        }

        if (finalDetail.Lifecycle == ProjectLifecycle.Archived || finalDetail.TenantId != query.TenantId || finalDetail.ProjectId != projectId)
        {
            return ProjectContextAdmission.SafeDenial(projectId);
        }

        if (!HasStableProjectAuthorityMetadata(detail, finalDetail) || setupRead && initialETag != rowETag)
        {
            return setupRead ? SetupUnavailable(authorizationCurrent: true) : ProjectContextAdmission.SafeDenial(projectId);
        }

        if (HasTooManyCandidates(detail) || HasTooManyCandidates(finalDetail)
            || !ProjectContextConversationEvidenceResolver.FitsBudget(finalDetail.Setup,
                (long)(finalDetail.FileReferences?.Count ?? 0) + (finalDetail.MemoryReferences?.Count ?? 0)))
        {
            return ProjectContextAdmissionAssembler.Unavailable(
                projectId,
                detail.Lifecycle,
                asOf,
                projectVersion: 0,
                projectCurrent: !setupRead,
                folderIncluded: false,
                setupCurrent: false,
                authorizationCurrent: true,
                ProjectContextUnavailableCause.CorruptionOrAuthorizationUncertainty);
        }

        if (!HasStableProjectAuthorityReferences(detail, finalDetail))
        {
            return setupRead ? SetupUnavailable(authorizationCurrent: true) : ProjectContextAdmission.SafeDenial(projectId);
        }

        detail = finalDetail;
        if (!ProjectPersistedDetailValidator.IsValid(detail))
        {
            return ProjectContextAdmissionAssembler.Unavailable(
                projectId,
                detail.Lifecycle,
                asOf,
                projectVersion: 0,
                projectCurrent: false,
                folderIncluded: false,
                setupCurrent: false,
                authorizationCurrent: true,
                ProjectContextUnavailableCause.CorruptionOrAuthorizationUncertainty);
        }

        if (finalTenantAccess.FreshnessStatus != TenantProjectionFreshnessStatus.Fresh)
            return setupRead ? SetupUnavailable(authorizationCurrent: false) : ProjectContextAdmissionAssembler.Unavailable(projectId, detail.Lifecycle, asOf,
                detail.Sequence, projectCurrent: true, folderIncluded: false, setupCurrent: false,
                authorizationCurrent: false, ProjectContextUnavailableCause.MissingOrStaleRequiredContext);

        string? conversationId = null;
        try
        {
            using JsonDocument payload = JsonDocument.Parse(query.Payload);
            JsonProperty[] properties = payload.RootElement.EnumerateObject().Where(p => p.NameEquals("conversationId")).ToArray();
            if (properties is [{ Value.ValueKind: JsonValueKind.String }]) conversationId = properties[0].Value.GetString();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException) { }
        string disclosureDetail = JsonSerializer.Serialize(detail, JsonSerializerOptions.Web);
        bool currentMembership = !string.IsNullOrWhiteSpace(conversationId) && membership is not null
            && await membership.IsCurrentMemberAsync(query.TenantId, projectId, conversationId,
                query.OriginalActorId ?? query.UserId, query.CorrelationId, cancellationToken).ConfigureAwait(false);
        string? selectedETag = rowETag;
        var setupBefore = setupRead && currentMembership
            ? await ReadCurrentSetupAsync(detail, selectedETag, cancellationToken).ConfigureAwait(false) : null;
        if (setupBefore is not null)
        {
            currentMembership = await membership!.IsCurrentMemberAsync(query.TenantId, projectId, conversationId!,
                query.OriginalActorId ?? query.UserId, query.CorrelationId, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<ProjectContextConversationEvidence> conversations = currentMembership && (!setupRead || setupBefore is not null)
            ? await ProjectContextConversationEvidenceResolver.ResolveAsync(detail.Setup, [], conversationId, membership,
                query.TenantId, projectId, query.OriginalActorId ?? query.UserId, query.CorrelationId, asOf, cancellationToken)
                .ConfigureAwait(false)
            : [];
        if (currentMembership && (!setupRead || setupBefore is not null)
            && detail.Setup?.ReferencePolicy?.Any(static rule => rule.Kind == ProjectContextSourceKind.Conversation) == true)
        {
            currentMembership = await membership!.IsCurrentMemberAsync(query.TenantId, projectId, conversationId!,
                query.OriginalActorId ?? query.UserId, query.CorrelationId, cancellationToken).ConfigureAwait(false);
        }

        if (!_principalBinding.TryBind(query, out _)) return ProjectContextAdmission.SafeDenial(projectId);
        ProjectAuthorizationResult disclosure = await _authorizationGate.AuthorizeSupportedReadAsync(projectId,
            tenantContext, httpContext, query.CorrelationId, taskId: null, LoadDetailAsync, cancellationToken).ConfigureAwait(false);
        if (disclosure.Retryable || disclosure.IsAllowed && disclosure.TenantAccessResult is { FreshnessStatus: not TenantProjectionFreshnessStatus.Fresh })
            return setupRead ? SetupUnavailable(authorizationCurrent: false) : ProjectContextAdmissionAssembler.Unavailable(projectId, detail.Lifecycle, asOf, detail.Sequence,
                projectCurrent: true, folderIncluded: false, setupCurrent: false, authorizationCurrent: false,
                ProjectContextUnavailableCause.MissingOrStaleRequiredContext);
        if (!disclosure.IsAllowed || disclosure.ProjectDetail is not { } currentDetail
            || disclosure.TenantAccessResult is not { IsAllowed: true } currentTenant
            || !HasStableTenantAuthorizationEvidence(finalTenantAccess, currentTenant)
            || !HasStableEventStoreAuthorizationEvidence(finalAuthorization.EventStoreValidationResult, disclosure.EventStoreValidationResult)
            || currentDetail.TenantId != query.TenantId || currentDetail.ProjectId != projectId || currentDetail.Lifecycle == ProjectLifecycle.Archived)
            return ProjectContextAdmission.SafeDenial(projectId);
        if (disclosureDetail != JsonSerializer.Serialize(currentDetail, JsonSerializerOptions.Web) || setupRead && rowETag != selectedETag)
            return setupRead ? SetupUnavailable(authorizationCurrent: true) : ProjectContextAdmission.SafeDenial(projectId);
        if (setupRead)
        {
            // Bracket final Project authority with stable owner evidence. The second proof is
            // also an awaited dependency, so recheck exact membership and both persisted ETags afterwards.
            if (!currentMembership || setupBefore is null)
                return SetupUnavailable(authorizationCurrent: currentMembership);
            var setupAfter = await ReadCurrentSetupAsync(currentDetail, selectedETag, cancellationToken).ConfigureAwait(false);
            if (setupAfter != setupBefore)
                return SetupUnavailable(authorizationCurrent: true);
            currentMembership = await membership!.IsCurrentMemberAsync(query.TenantId, projectId, conversationId!,
                query.OriginalActorId ?? query.UserId, query.CorrelationId, cancellationToken).ConfigureAwait(false);
            if (!currentMembership)
                return SetupUnavailable(authorizationCurrent: false);
            bool stablePublication = await ReadSelectedSetupAsync(currentDetail, selectedETag, cancellationToken).ConfigureAwait(false)
                is { } confirmation && confirmation.SelectionETag == setupBefore.Value.SelectionETag
                && confirmation.Owner == setupBefore.Value.Proof.Owner.Selection && confirmation.Source == setupBefore.Value.Proof.Source;
            if (!_principalBinding.TryBind(query, out _)) return ProjectContextAdmission.SafeDenial(projectId);
            if (!stablePublication)
                return SetupUnavailable(authorizationCurrent: true);
        }
        detail = currentDetail;
        finalTenantAccess = currentTenant;
        if (!currentMembership)
        {
            return ProjectContextAdmissionAssembler.Unavailable(projectId, detail.Lifecycle, asOf,
                detail.Sequence, projectCurrent: true, folderIncluded: false, setupCurrent: false,
                authorizationCurrent: false, ProjectContextUnavailableCause.MissingOrStaleRequiredContext);
        }

        asOf = (timeProvider ?? TimeProvider.System).GetUtcNow();
        ProjectContextReferenceEvidence references = new(detail.ProjectFolder, detail.FileReferences, detail.MemoryReferences, conversations)
        {
            OwnerVerifiedConversationIds = conversations.Select(item => item.ConversationId).ToHashSet(StringComparer.Ordinal),
        };
        return ProjectContextSafeMetadata.Sanitize(_inclusionPolicy.AssembleAdmission(
            new ProjectContextAssemblyContext(
                query.TenantId,
                query.TenantId,
                projectId,
                operationKind,
                query.CorrelationId,
                TaskId: null,
                asOf),
            new ProjectContextProjectEvidence(detail),
            new ProjectContextTenantAccess(finalTenantAccess),
            references,
            detail.Sequence,
            asOf,
            ownerBackedTrustAvailable: false));
    }

    private async Task<(ProjectionCurrentProof Proof, string SelectionETag)?> ReadCurrentSetupAsync(ProjectDetailItem detail, string? authorizedETag, CancellationToken cancellationToken)
    {
        if (setupProofs is null) return null;
        try
        {
            if (await ReadSelectedSetupAsync(detail, authorizedETag, cancellationToken).ConfigureAwait(false) is not { } exact) return null;

            ProjectionCurrentProof? current = await setupProofs.InspectAsync(exact.Owner, cancellationToken).ConfigureAwait(false);
            var receipt = new ReadModelBatchScope(ConversationStartSetupProjectionHandler.StoreName, exact.Owner.TenantId,
                exact.Owner.Domain, exact.Owner.AggregateId, "rebuild", exact.Owner.BatchId);
            if (current is not { Owner: { } owner } || current.Source != exact.Source || owner.Selection != exact.Owner
                || owner.ReceiptIdentity != receipt.ComputeScopeHash() || string.IsNullOrWhiteSpace(owner.ReceiptFingerprint)
                || !IsCanonicalDigest(current.CatalogFingerprint))
                return null;

            return await ReadSelectedSetupAsync(detail, authorizedETag, cancellationToken).ConfigureAwait(false) == exact
                ? (current, exact.SelectionETag) : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException
            or NotSupportedException or HttpRequestException or OperationCanceledException or Dapr.DaprException
            or System.IO.IOException or System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private async Task<(ProjectionOwnerSelection Owner, Hexalith.EventStore.Contracts.Streams.NativeSourceProof Source, string SelectionETag)?>
        ReadSelectedSetupAsync(ProjectDetailItem detail, string? authorizedETag, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(authorizedETag)) return null;
        try
        {
            ReadModelEntry<JsonObject> row = await _readModelStore.GetCompactedAsync<JsonObject>(
                ConversationStartSetupProjectionHandler.StoreName,
                ConversationStartSetupProjectionHandler.Key(detail.TenantId, detail.ProjectId), cancellationToken).ConfigureAwait(false);
            if (row.ETag != authorizedETag || row.Value is null) return null;

            var selection = await _readModelStore.GetCompactedAsync<ConversationStartSetupProjectionSelection>(
                ConversationStartSetupProjectionHandler.StoreName,
                ConversationStartSetupProjectionHandler.SelectionKey(detail.TenantId, detail.ProjectId), cancellationToken).ConfigureAwait(false);
            return !string.IsNullOrEmpty(selection.ETag)
                && ConversationStartSetupProjectionRecord.Read(row.Value, detail, selection.Value) is { } exact
                ? (exact.Owner, exact.Source, selection.ETag) : null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException
            or NotSupportedException or HttpRequestException or OperationCanceledException or Dapr.DaprException or System.IO.IOException)
        {
            return null;
        }
    }

    private static bool IsCanonicalDigest(string? digest)
        => digest is { Length: 64 } && digest.All(Uri.IsHexDigit);

    private static bool TargetsMatch(QueryEnvelope query, string projectId)
    {
        if (!string.IsNullOrWhiteSpace(query.EntityId)
            && !string.Equals(query.EntityId, query.AggregateId, StringComparison.Ordinal))
        {
            return false;
        }

        string envelopeTarget = query.EntityId ?? query.AggregateId;
        return string.Equals(envelopeTarget, projectId, StringComparison.Ordinal);
    }

    private static bool HasStableProjectAuthorityMetadata(ProjectDetailItem initial, ProjectDetailItem final)
        => string.Equals(initial.TenantId, final.TenantId, StringComparison.Ordinal)
            && string.Equals(initial.ProjectId, final.ProjectId, StringComparison.Ordinal)
            && string.Equals(initial.Name, final.Name, StringComparison.Ordinal)
            && string.Equals(initial.Description, final.Description, StringComparison.Ordinal)
            && string.Equals(initial.SetupMetadata, final.SetupMetadata, StringComparison.Ordinal)
            && SetupsEqual(initial.Setup, final.Setup)
            && EqualityComparer<ProjectFolderReference?>.Default.Equals(initial.ProjectFolder, final.ProjectFolder)
            && initial.Lifecycle == final.Lifecycle
            && initial.Sequence == final.Sequence
            && initial.CreatedAt == final.CreatedAt
            && initial.UpdatedAt == final.UpdatedAt;

    /// <summary>Compares the same Tenant authority generation across awaited read dependencies.</summary>
    internal static bool HasStableTenantAuthorizationEvidence(
        TenantAccessAuthorizationResult initial,
        TenantAccessAuthorizationResult final)
        => initial.Outcome == final.Outcome
            && string.Equals(initial.Code, final.Code, StringComparison.Ordinal)
            && string.Equals(initial.TenantId, final.TenantId, StringComparison.Ordinal)
            && string.Equals(initial.ProjectionWatermark, final.ProjectionWatermark, StringComparison.Ordinal)
            && initial.LastEventTimestamp == final.LastEventTimestamp
            && HasNonRegressingProjectionAge(initial.ProjectionAge, final.ProjectionAge)
            && initial.FreshnessStatus == final.FreshnessStatus
            && string.Equals(initial.Source, final.Source, StringComparison.Ordinal);

    private static bool HasNonRegressingProjectionAge(TimeSpan? initial, TimeSpan? final)
        => (initial, final) switch
        {
            (null, null) => true,
            ({ } initialAge, { } finalAge) => finalAge >= initialAge,
            _ => false,
        };

    /// <summary>Compares allowed EventStore authority and freshness generations across awaited dependencies.</summary>
    internal static bool HasStableEventStoreAuthorizationEvidence(
        EventStoreAuthorizationValidationResult? initial,
        EventStoreAuthorizationValidationResult? final)
        => initial is { Status: EventStoreAuthorizationValidationStatus.Allowed }
            && final is { Status: EventStoreAuthorizationValidationStatus.Allowed }
            && string.Equals(initial.FreshnessWatermark, final.FreshnessWatermark, StringComparison.Ordinal)
            && string.Equals(initial.FreshnessClass, final.FreshnessClass, StringComparison.Ordinal);

    private static bool HasStableProjectAuthorityReferences(ProjectDetailItem initial, ProjectDetailItem final)
        => SequencesEqual(initial.FileReferences, final.FileReferences)
            && SequencesEqual(initial.MemoryReferences, final.MemoryReferences);

    private static bool IsSupportedDetailStoreFault(ProjectAuthorizationResult authorization)
        => !authorization.IsAllowed
            && authorization.TerminalLayer == AuthorizationLayer.ProjectAcl
            && authorization.Reason == ReferenceState.Unavailable
            && authorization.Retryable;

    private static bool SetupsEqual(ProjectSetup? initial, ProjectSetup? final)
    {
        if (ReferenceEquals(initial, final))
        {
            return true;
        }

        return initial is not null
            && final is not null
            && SequencesEqual(initial.Goals, final.Goals)
            && SequencesEqual(initial.UserInstructions, final.UserInstructions)
            && SequencesEqual(initial.PreferredSourceKinds, final.PreferredSourceKinds)
            && SequencesEqual(initial.ExcludedSourceKinds, final.ExcludedSourceKinds)
            && SequencesEqual(initial.ReferencePolicy, final.ReferencePolicy)
            && EqualityComparer<ConversationStartDefaults?>.Default.Equals(
                initial.ConversationStartDefaults,
                final.ConversationStartDefaults);
    }

    private static bool SequencesEqual<T>(IReadOnlyList<T>? initial, IReadOnlyList<T>? final)
    {
        if (ReferenceEquals(initial, final))
        {
            return true;
        }

        if (initial is null || final is null || initial.Count != final.Count)
        {
            return false;
        }

        EqualityComparer<T> comparer = EqualityComparer<T>.Default;
        for (int index = 0; index < initial.Count; index++)
        {
            if (!comparer.Equals(initial[index], final[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasTooManyCandidates(ProjectDetailItem detail)
        => (long)(detail.ProjectFolder is null ? 0 : 1)
            + (detail.FileReferences?.Count ?? 0)
            + (detail.MemoryReferences?.Count ?? 0)
            > ProjectContextReadLimits.MaxReferences;
}
