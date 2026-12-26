namespace Hexalith.Projects.Server.Queries;

using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Queries;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.ArchiveCompletion;
using Hexalith.Projects.Authorization;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Context;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Queries;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.Projections.ProjectDetail;
using Hexalith.Projects.Projections.ProjectReads;
using Hexalith.Projects.Server.Folders;
using Hexalith.Projects.SetupCompletion;

/// <summary>Read-only, authorization-first list/open assembly over supported persisted models.</summary>
public sealed class ProjectReadQueryExecutor(
    IReadModelStore store,
    ProjectAuthorizationGate gate,
    ProjectQueryEnvelopePrincipalBinding binding,
    IProjectFolderDirectory folders,
    IQueryCursorCodec cursors,
    ProjectReadAudit audit,
    TimeProvider clock)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>The separate per-tenant descriptive inspection permission.</summary>
    public const string InspectionPermission = "projects:inspect_descriptive_metadata";

    /// <summary>Executes an authenticated list, filtering Folder authority before pagination.</summary>
    public Task<QueryResult> ListAsync(QueryEnvelope query, CancellationToken cancellationToken)
        => ListCoreAsync(query, ListProjectsQuery.QueryType, cancellationToken);

    /// <summary>Executes the same authorized list with pagination in the EventStore envelope.</summary>
    internal Task<QueryResult> ListV2Async(QueryEnvelope query, CancellationToken cancellationToken)
        => ListCoreAsync(query, ListProjectsV2Query.QueryType, cancellationToken);

    private async Task<QueryResult> ListCoreAsync(QueryEnvelope query, string queryType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ProjectAuthorizationResult? scope = await AuthorizeScopeAsync(query, queryType, true, cancellationToken).ConfigureAwait(false);
        if (scope is null) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        bool envelopePaging = queryType == ListProjectsV2Query.QueryType;
        ListProjectsQuery? input = ParseListInput(query, envelopePaging);
        if (input is null || input.PageSize is < 1 or > ListProjectsQuery.MaximumPageSize
            || input.LifecycleState is not (null or "Active" or "Archived")
            || query.EntityId is not null && query.EntityId != query.AggregateId || query.AggregateId != "projects"
            || input.Cursor is { Length: > QueryPolicyLimits.MaxCursorLength } || input.Cursor is not null && string.IsNullOrWhiteSpace(input.Cursor))
        {
            return Invalid();
        }

        QueryResult ListResult(ProjectListPage page)
        {
            if (!envelopePaging)
            {
                return Success(page);
            }

            QueryResponseMetadata metadata = new(Paging: new QueryPagingMetadata(input.PageSize,
                NextCursor: page.Cursor,
                HasMore: page.Snapshot.ResponseState == AdmissionResponseState.Complete ? page.HasMore : null));
            return QueryResult.FromPayload(JsonSerializer.SerializeToElement(new ProjectListDocument(page.Items, page.Snapshot), JsonOptions),
                projectionType: null, metadata: metadata);
        }

        bool chatbot = IsChatbot(query);
        bool descriptive = chatbot || input.InspectDescriptiveMetadata || input.IncludeQuarantined;
        if (!MayInspect(input.InspectDescriptiveMetadata, chatbot)
            || input.IncludeQuarantined && !MayInspectQuarantined(chatbot))
        {
            return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            ReadModelEntry<ProjectReadIndex> indexEntry = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName,
                ProjectReadModelKeys.Index(query.TenantId), cancellationToken).ConfigureAwait(false);
            ProjectReadIndex? index = indexEntry.Value;
            if (index is null || string.IsNullOrWhiteSpace(indexEntry.ETag) || index.TenantId != query.TenantId || index.GlobalPosition <= 0
                || index.LastVerifiedAt == default || index.UnavailableProjectIds.Count > 0
                || !index.ProjectIds.SequenceEqual(index.ProjectIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)))
            {
                return ListResult(new([], null, false, Unavailable(index?.LastVerifiedAt ?? default)));
            }

            // Observe the whole filtered view before decoding a continuation, including identities before its boundary.
            // Owner revisions are unavailable, so each page pays for a complete current authorization sweep.
            List<ProjectListRow> visible = [];
            Dictionary<string, (ProjectReadModel Model, ProjectAuthorizationResult Authorization, ReferenceState Folder)> observations = new(StringComparer.Ordinal);
            QueryCursorScope visibility = QueryCursorScope.Create();
            foreach (string projectId in index.ProjectIds)
            {
                if (!SafeIdentity(query.TenantId, projectId)) { return ListResult(new([], null, false, Unavailable(index.LastVerifiedAt))); }
                ProjectReadModel? model = await ReadAsync(query.TenantId, projectId, cancellationToken).ConfigureAwait(false);
                if (model?.Detail is not { } detail || model.IsCreationAbandoned || model.TenantId != query.TenantId || model.ProjectId != projectId
                    || detail.TenantId != query.TenantId || detail.ProjectId != projectId || !Enum.IsDefined(detail.Lifecycle)
                    || !ValidObservation(model))
                {
                    return ListResult(new([], null, false, Unavailable(index.LastVerifiedAt)));
                }

                if (input.LifecycleState is not null && detail.Lifecycle.ToString() != input.LifecycleState) { continue; }
                ProjectAuthorizationResult? projectAuthorization = await AuthorizeProjectAsync(query, model, cancellationToken).ConfigureAwait(false);
                if (projectAuthorization is { IsAllowed: false } denied && (denied.Retryable || denied.Reason is ReferenceState.Stale or ReferenceState.Unavailable))
                {
                    return ListResult(new([], null, false, Unavailable(index.LastVerifiedAt, "Authorization")));
                }
                visibility.Add("project", projectId).Add("allowed", (projectAuthorization?.IsAllowed == true).ToString())
                    .Add("authorization", projectAuthorization?.EventStoreValidationResult?.FreshnessWatermark);
                if (projectAuthorization?.IsAllowed != true) { continue; }
                ReferenceState folderState = await FolderStateAsync(detail, cancellationToken, query.CorrelationId).ConfigureAwait(false);
                visibility.Add("folder", folderState.ToString());
                bool quarantined = IsQuarantined(detail);
                visibility.Add("quarantined", quarantined.ToString());
                if (chatbot && folderState is ReferenceState.Stale or ReferenceState.Unavailable)
                {
                    return ListResult(new([], null, false, Unavailable(index.LastVerifiedAt, "FolderVisibility",
                        folderState == ReferenceState.Stale ? EvidenceFreshnessState.Stale : EvidenceFreshnessState.Unavailable)));
                }
                if (chatbot && folderState != ReferenceState.Included) { continue; }
                if (quarantined != input.IncludeQuarantined) { continue; }
                bool valid = ProjectPersistedDetailValidator.IsHeaderValid(detail);
                visible.Add(new(projectId, descriptive && valid ? detail.Name : null, detail.Lifecycle,
                    folderState, Snapshot(model, folderState)));
                observations.Add(projectId, (model, projectAuthorization, folderState));
            }

            string visibilityFingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(visibility.Build())));
            string cursorScope = Scope(query, input, indexEntry, scope, visibilityFingerprint);
            if (!cursors.TryDecode(input.Cursor, query.QueryType, cursorScope, out string? position, out _)) { return InvalidCursor(); }
            ProjectReadCursorPosition? continuation = null;
            if (position is not null)
            {
                try { continuation = JsonSerializer.Deserialize<ProjectReadCursorPosition>(position, JsonOptions); }
                catch (JsonException) { return InvalidCursor(); }
                if (continuation is null || !SafeIdentity(query.TenantId, continuation.ProjectId) || continuation.ExpiresAt <= clock.GetUtcNow()
                    || !visible.Any(row => row.ProjectId == continuation.ProjectId))
                {
                    return InvalidCursor();
                }
            }

            // The SDK ETag changes for every index update, including delayed positions below the tenant maximum.
            ReadModelEntry<ProjectReadIndex> after = await store.GetAsync<ProjectReadIndex>(ProjectReadModelKeys.StoreName,
                ProjectReadModelKeys.Index(query.TenantId), cancellationToken).ConfigureAwait(false);
            ProjectAuthorizationResult? finalScope = await AuthorizeScopeAsync(query, queryType, true, cancellationToken).ConfigureAwait(false);
            if (!StableScope(scope, finalScope)) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
            if (!SameIndex(indexEntry, after)) { return ListResult(new([], null, false, Unavailable(index.LastVerifiedAt))); }

            ProjectListRow[] remaining = visible.Where(row => continuation is null || string.CompareOrdinal(row.ProjectId, continuation.ProjectId) > 0)
                .Take(input.PageSize + 1).ToArray();
            bool hasMore = remaining.Length > input.PageSize;
            ProjectListRow[] rows = remaining.Take(input.PageSize).ToArray();
            string? next = hasMore ? cursors.Encode(query.QueryType, cursorScope,
                JsonSerializer.Serialize(new ProjectReadCursorPosition(rows[^1].ProjectId,
                    continuation?.ExpiresAt ?? clock.GetUtcNow().AddMinutes(15)), JsonOptions)) : null;
            if (input.IncludeQuarantined)
            {
                foreach (ProjectListRow row in rows)
                {
                    (ProjectReadModel inspected, ProjectAuthorizationResult authority, ReferenceState folder) = observations[row.ProjectId];
                    if (!await audit.RecordAsync(query, true, 1,
                        OpenObservation(inspected, scope, authority, folder), true, cancellationToken, [row.ProjectId]).ConfigureAwait(false))
                    {
                        return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            else if (descriptive && !await audit.RecordAsync(query, true, rows.Length, cursorScope, false, cancellationToken, rows.Select(row => row.ProjectId).ToArray()).ConfigureAwait(false))
            {
                return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
            }

            return ListResult(new(rows, next, hasMore, PageSnapshot(index)));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return ListResult(new([], null, false, Unavailable(default)));
        }
    }

    private static ListProjectsQuery? ParseListInput(QueryEnvelope query, bool envelopePaging)
    {
        if (!envelopePaging)
        {
            return query.Paging is null
                && TryPayload(query, ["lifecycleState", "cursor", "pageSize", "inspectDescriptiveMetadata", "includeQuarantined"], out ListProjectsQuery? input)
                ? input : null;
        }

        if (query.Paging?.Offset is not null
            || !TryPayload(query, ["lifecycleState", "inspectDescriptiveMetadata", "includeQuarantined"], out ListProjectsV2Query? filters)
            || filters is null)
        {
            return null;
        }

        return new(filters.LifecycleState, query.Paging?.Cursor, query.Paging?.PageSize ?? QueryPolicyLimits.DefaultPageSize,
            filters.InspectDescriptiveMetadata, filters.IncludeQuarantined);
    }

    /// <summary>Executes an authenticated singleton read without context resolution or domain writes.</summary>
    public Task<QueryResult> GetAsync(QueryEnvelope query, CancellationToken cancellationToken)
        => GetCoreAsync(query, cancellationToken);

    /// <summary>Confirms persisted Setup for an authorized, fenced task without an HTTP identity or public payload.</summary>
    internal async Task<ProjectSetupReadResult> GetSetupConfirmationAsync(
        ProjectSetupReadRequest request,
        Func<ProjectSetupReadRequest, CancellationToken, ValueTask<ProjectSetupReadOutcome>> authorize,
        CancellationToken cancellationToken)
    {
        ProjectSetupReadScope scope = request.Scope;
        if (!SafeIdentity(scope.TenantId, scope.ProjectId)
            || scope.ExpectedProjectVersion is < 1 or long.MaxValue || scope.Fence <= 0
            || scope.StepKey != scope.TaskId + "/step/2")
        {
            return new(ProjectSetupReadOutcome.WrongScope);
        }

        try
        {
            ProjectSetupReadOutcome authority = await authorize(request, cancellationToken).ConfigureAwait(false);
            if (authority != ProjectSetupReadOutcome.Confirmed)
            {
                return new(authority);
            }

            ReadModelEntry<ProjectReadModel> entry = await EntryAsync(scope.TenantId, scope.ProjectId, cancellationToken).ConfigureAwait(false);
            if (entry.Value is not { } model || string.IsNullOrEmpty(entry.ETag))
            {
                return new(ProjectSetupReadOutcome.Stale);
            }

            if (model.TenantId != scope.TenantId || model.ProjectId != scope.ProjectId
                || model.Detail is { } scopedDetail
                    && (scopedDetail.TenantId != scope.TenantId || scopedDetail.ProjectId != scope.ProjectId))
            {
                return new(ProjectSetupReadOutcome.WrongScope);
            }

            long version = scope.ExpectedProjectVersion + 1;
            if (model.Freshness != EvidenceFreshnessState.Current || !ValidObservation(model)
                || model.GlobalPosition <= 0 || model.Sequence < version)
            {
                return new(ProjectSetupReadOutcome.Stale);
            }

            if (model.Sequence > version)
            {
                return new(ProjectSetupReadOutcome.LaterVersion);
            }

            if (model.IsCreationAbandoned || model.Detail is not { Lifecycle: ProjectLifecycle.Active } detail
                || detail.ProjectFolder is not { ReferenceState: ReferenceState.Included, FolderId: not null })
            {
                return new(ProjectSetupReadOutcome.Denied);
            }

            if (detail.ProjectFolder.FolderId != scope.FolderId)
            {
                return new(ProjectSetupReadOutcome.WrongScope);
            }

            if (detail.Sequence != version)
            {
                return new(ProjectSetupReadOutcome.Stale);
            }

            authority = await authorize(request, cancellationToken).ConfigureAwait(false);
            if (authority != ProjectSetupReadOutcome.Confirmed)
            {
                return new(authority);
            }

            ReadModelEntry<ProjectReadModel> after = await EntryAsync(scope.TenantId, scope.ProjectId, cancellationToken).ConfigureAwait(false);
            if (entry.ETag != after.ETag || !SameModel(model, after.Value))
            {
                return new(ProjectSetupReadOutcome.Stale);
            }

            if (!ProjectCommandValidator.SetupValuesEqual(
                detail.Setup is { } setup ? setup with { ReferencePolicy = null } : null,
                request.Setup with { ReferencePolicy = null }))
            {
                return new(ProjectSetupReadOutcome.SetupMismatch);
            }

            if (!ProjectCommandValidator.SetupValuesEqual(detail.Setup, request.Setup))
            {
                return new(ProjectSetupReadOutcome.ReferencePolicyMismatch);
            }

            if (ProjectSetupReadRequest.HashMetadataReference(detail.SetupMetadata) != request.MetadataReferenceSha256)
            {
                return new(ProjectSetupReadOutcome.MetadataMismatch);
            }

            return ProjectPersistedDetailValidator.IsHeaderValid(detail)
                ? new(ProjectSetupReadOutcome.Confirmed, scope)
                : new(ProjectSetupReadOutcome.Stale);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(ProjectSetupReadOutcome.Unavailable);
        }
    }

    /// <summary>Confirms persisted Archive completion for an authorized, fenced task without an HTTP identity or public payload.</summary>
    /// <param name="request">The private expected archive scope and structural reference digest recovered from committed admission.</param>
    /// <param name="authorize">Rechecks active lease, scope, and current original-actor authority before and after reading persisted state; returns <see langword="null"/> or <see cref="ProjectArchiveReadOutcome.Confirmed"/> when allowed.</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The content-free confirmation outcome and observed version.</returns>
    internal async Task<ProjectArchiveReadResult> GetArchiveConfirmationAsync(
        ProjectArchiveReadRequest request,
        Func<CancellationToken, ValueTask<ProjectArchiveReadOutcome?>> authorize,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(authorize);

        ProjectArchiveReadScope scope = request.Scope;
        if (!SafeIdentity(scope.TenantId, scope.ProjectId)
            || string.IsNullOrWhiteSpace(scope.OriginalActorId)
            || string.IsNullOrWhiteSpace(scope.FolderId)
            || string.IsNullOrWhiteSpace(scope.TaskId)
            || scope.ExpectedProjectVersion is < 1 or long.MaxValue
            || scope.Fence <= 0
            || scope.StepKey != scope.TaskId + "/step/3"
            || !IsLowerSha256(scope.RequestSha256)
            || !IsLowerSha256(request.ExpectedReferencesSha256))
        {
            return new(ProjectArchiveReadOutcome.WrongScope);
        }

        try
        {
            ProjectArchiveReadOutcome? firstAuthority = await authorize(cancellationToken).ConfigureAwait(false);
            if (firstAuthority is { } firstRefusal && firstRefusal != ProjectArchiveReadOutcome.Confirmed)
            {
                return new(Enum.IsDefined(firstRefusal) ? firstRefusal : ProjectArchiveReadOutcome.Denied);
            }

            ReadModelEntry<ProjectReadModel> entry = await EntryAsync(scope.TenantId, scope.ProjectId, cancellationToken).ConfigureAwait(false);
            if (entry.Value is not { } model || string.IsNullOrEmpty(entry.ETag))
            {
                return new(ProjectArchiveReadOutcome.Stale);
            }

            if (model.TenantId != scope.TenantId || model.ProjectId != scope.ProjectId
                || model.Detail is { } scopedDetail
                    && (scopedDetail.TenantId != scope.TenantId || scopedDetail.ProjectId != scope.ProjectId))
            {
                return new(ProjectArchiveReadOutcome.WrongScope, model.Sequence);
            }

            long version = scope.ExpectedProjectVersion + 1;
            if (model.Freshness != EvidenceFreshnessState.Current || !ValidObservation(model)
                || model.GlobalPosition <= 0 || model.Sequence < version)
            {
                return new(ProjectArchiveReadOutcome.Stale, model.Sequence);
            }

            if (model.Sequence > version)
            {
                return new(ProjectArchiveReadOutcome.LaterVersion, model.Sequence);
            }

            if (model.IsCreationAbandoned || model.Detail is not { } detail)
            {
                return new(ProjectArchiveReadOutcome.Stale, model.Sequence);
            }

            if (detail.Sequence > version)
            {
                return new(ProjectArchiveReadOutcome.LaterVersion, detail.Sequence);
            }

            if (detail.Sequence < version)
            {
                return new(ProjectArchiveReadOutcome.Stale, detail.Sequence);
            }

            if (detail.ProjectFolder is not { FolderId: { } folderId }
                || !string.Equals(folderId, scope.FolderId, StringComparison.Ordinal))
            {
                return new(ProjectArchiveReadOutcome.WrongScope, model.Sequence);
            }

            ProjectArchiveReadOutcome? secondAuthority = await authorize(cancellationToken).ConfigureAwait(false);
            if (secondAuthority is { } secondRefusal && secondRefusal != ProjectArchiveReadOutcome.Confirmed)
            {
                return new(Enum.IsDefined(secondRefusal) ? secondRefusal : ProjectArchiveReadOutcome.Denied);
            }

            ReadModelEntry<ProjectReadModel> after = await EntryAsync(scope.TenantId, scope.ProjectId, cancellationToken).ConfigureAwait(false);
            if (entry.ETag != after.ETag || !SameModel(model, after.Value))
            {
                return new(ProjectArchiveReadOutcome.Stale, after.Value?.Sequence);
            }

            if (detail.Lifecycle != ProjectLifecycle.Archived)
            {
                return new(ProjectArchiveReadOutcome.NotArchived, model.Sequence);
            }

            if (!string.Equals(
                ProjectArchiveReadRequest.HashReferences(detail.ProjectFolder, detail.FileReferences, detail.MemoryReferences),
                request.ExpectedReferencesSha256,
                StringComparison.Ordinal))
            {
                return new(ProjectArchiveReadOutcome.ReferencesMismatch, model.Sequence);
            }

            return ProjectPersistedDetailValidator.IsHeaderValid(detail) && AreArchiveReferencesValid(detail)
                ? new(ProjectArchiveReadOutcome.Confirmed, version, scope)
                : new(ProjectArchiveReadOutcome.Stale, model.Sequence);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(ProjectArchiveReadOutcome.Unavailable);
        }
    }

    private static bool AreArchiveReferencesValid(ProjectDetailItem detail)
    {
        foreach (ProjectFileReference? file in detail.FileReferences)
        {
            if (file is null
                || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(file.FileReferenceId)
                || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(file.FolderId)
                || !ProjectCommandValidator.IsSafePersistedMetadata(file.DisplayName, ProjectCommandValidator.MaxNameLength)
                || !ProjectCommandValidator.IsSafePersistedMetadata(file.ReasonCode, ProjectCommandValidator.MaxNameLength)
                || !Enum.IsDefined(file.ReferenceState)
                || file.ObservedAt < detail.CreatedAt
                || file.ObservedAt > detail.UpdatedAt)
            {
                return false;
            }
        }

        foreach (ProjectMemoryReference? memory in detail.MemoryReferences)
        {
            if (memory is null
                || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(memory.MemoryReferenceId)
                || !ProjectCommandValidator.IsSafePersistedMetadata(memory.DisplayName, ProjectCommandValidator.MaxNameLength)
                || !ProjectCommandValidator.IsSafePersistedMetadata(memory.ReasonCode, ProjectCommandValidator.MaxNameLength)
                || !Enum.IsDefined(memory.ReferenceState)
                || memory.ObservedAt < detail.CreatedAt
                || memory.ObservedAt > detail.UpdatedAt)
            {
                return false;
            }
        }

        return true;
    }

    private async Task<QueryResult> GetCoreAsync(QueryEnvelope query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ProjectAuthorizationResult? scope = await AuthorizeScopeAsync(query, GetProjectQuery.QueryType, false, cancellationToken).ConfigureAwait(false);
        if (scope is null) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        if (!TryPayload(query, ["inspectDescriptiveMetadata", "inspectQuarantined"], out GetProjectQuery? input) || input is null
            || !SafeIdentity(query.TenantId, query.AggregateId) || query.EntityId is not null && query.EntityId != query.AggregateId
            || query.Paging is not null)
        {
            return Invalid();
        }

        bool chatbot = IsChatbot(query);
        bool descriptive = chatbot || input.InspectDescriptiveMetadata || input.InspectQuarantined;
        if (!MayInspect(input.InspectDescriptiveMetadata, chatbot)
            || input.InspectQuarantined && !MayInspectQuarantined(chatbot))
        {
            return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
        }
        ProjectReadModel? model;
        try { model = await ReadAsync(query.TenantId, query.AggregateId, cancellationToken).ConfigureAwait(false); }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        if (model?.Detail is not { } detail || model.IsCreationAbandoned || model.TenantId != query.TenantId || model.ProjectId != query.AggregateId
            || detail.TenantId != query.TenantId || detail.ProjectId != query.AggregateId
            || !Enum.IsDefined(detail.Lifecycle))
        {
            return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
        }

        ProjectAuthorizationResult? projectAuthorization = await AuthorizeProjectAsync(query, model, cancellationToken).ConfigureAwait(false);
        if (projectAuthorization?.IsAllowed != true) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        bool quarantined = IsQuarantined(detail);
        if (quarantined != input.InspectQuarantined) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        ReferenceState folderState = await FolderStateAsync(detail, cancellationToken, query.CorrelationId).ConfigureAwait(false);
        if (chatbot && folderState != ReferenceState.Included) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }
        try
        {
            ProjectReadModel? after = await ReadAsync(query.TenantId, query.AggregateId, cancellationToken).ConfigureAwait(false);
            if (!SameModel(model, after)
                || !StableScope(scope, await AuthorizeScopeAsync(query, GetProjectQuery.QueryType, false, cancellationToken).ConfigureAwait(false)))
            {
                return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return await DenyAsync(query, cancellationToken).ConfigureAwait(false); }

        bool valid = ProjectPersistedDetailValidator.IsHeaderValid(detail);
        bool referencesValid = valid && ProjectPersistedDetailValidator.IsValid(detail);
        GetProjectResponse response = new(detail.ProjectId, descriptive && valid ? detail.Name : null,
            descriptive && valid && !quarantined ? detail.Description : null,
            detail.Lifecycle,
            valid ? detail.CreatedAt : default, valid ? detail.UpdatedAt : default,
            descriptive && valid && !quarantined
                ? ProjectContextSafeMetadata.WithoutPrivatePolicy(detail.Setup) ?? ProjectSetup.Empty
                : null,
            descriptive && valid && !quarantined ? detail.SetupMetadata : null,
            !valid ? [] : quarantined ? QuarantineReferences(detail, folderState) : References(detail, descriptive, folderState, referencesValid),
            Snapshot(model, folderState));
        if (descriptive && !await audit.RecordAsync(query, true, 1,
            OpenObservation(model, scope, projectAuthorization, folderState), quarantined, cancellationToken, [model.ProjectId]).ConfigureAwait(false))
        {
            return await DenyAsync(query, cancellationToken).ConfigureAwait(false);
        }

        return Success(response);
    }

    private async Task<ProjectAuthorizationResult?> AuthorizeScopeAsync(QueryEnvelope query, string queryType, bool list, CancellationToken cancellationToken)
    {
        ProjectAuthorizationResult? result = await ProjectReadQueryAdmission.AuthorizeAsync(query, queryType,
            list, gate, binding, cancellationToken).ConfigureAwait(false);
        return result?.IsAllowed == true ? result : null;
    }

    private bool IsChatbot(QueryEnvelope query) => ProjectReadQueryAdmission.IsChatbot(query, binding);

    private bool MayInspect(bool requested, bool chatbot)
        => !requested || chatbot || binding.HttpContext?.User.HasClaim("eventstore:permission", InspectionPermission) == true;

    private bool MayInspectQuarantined(bool chatbot)
        => !chatbot && ProjectReadQueryAdmission.IsTenantProjectAdministrator(binding)
            && binding.HttpContext?.User.HasClaim("eventstore:permission", InspectionPermission) == true;

    internal static bool IsQuarantined(ProjectDetailItem detail)
        => detail.Lifecycle == ProjectLifecycle.Active
            && detail.ProjectFolder is not { ReferenceState: ReferenceState.Included, FolderId: not null };

    private async Task<ProjectAuthorizationResult?> AuthorizeProjectAsync(QueryEnvelope query, ProjectReadModel model, CancellationToken cancellationToken)
    {
        if (!binding.TryBind(query, out IProjectTenantContextAccessor tenantContext) || binding.HttpContext is not { } http) { return null; }
        ProjectAuthorizationResult result = await gate.AuthorizeSupportedReadAsync(model.ProjectId, tenantContext,
            http, query.CorrelationId, null, async (tenant, project, token) =>
                (await ReadAsync(tenant, project, token).ConfigureAwait(false))?.Detail, cancellationToken).ConfigureAwait(false);
        if (!result.IsAllowed) { return result; }
        if (result.TenantAccessResult is not { FreshnessStatus: TenantProjectionFreshnessStatus.Fresh })
        {
            return result with { IsAllowed = false, Retryable = true, Reason = ReferenceState.Stale };
        }
        return result.ProjectDetail is { } detail && detail.TenantId == query.TenantId && detail.ProjectId == model.ProjectId
            && detail.Sequence == model.Sequence ? result : null;
    }

    private Task<ReferenceState> FolderStateAsync(ProjectDetailItem detail, CancellationToken cancellationToken, string correlationId)
        => ReadFolderStateAsync(detail, folders, cancellationToken, correlationId);

    /// <summary>Applies the same current owner Folder rule to supported and retained disclosures.</summary>
    internal static async Task<ReferenceState> ReadFolderStateAsync(ProjectDetailItem detail, IProjectFolderDirectory folders,
        CancellationToken cancellationToken, string correlationId)
    {
        if (detail.ProjectFolder is null) { return ReferenceState.Pending; }
        if (detail.ProjectFolder is not { ReferenceState: ReferenceState.Included, FolderId: { } folderId })
        {
            return Enum.IsDefined(detail.ProjectFolder.ReferenceState) ? detail.ProjectFolder.ReferenceState : ReferenceState.Unavailable;
        }
        try
        {
            ProjectFolderValidationResult result = await folders.RefreshFolderReferenceAsync(new ProjectId(detail.ProjectId),
                folderId, correlationId, cancellationToken).ConfigureAwait(false);
            return result.Outcome switch
            {
                ProjectFolderValidationOutcome.Accepted => ReferenceState.Included,
                ProjectFolderValidationOutcome.Denied => ReferenceState.Unauthorized,
                ProjectFolderValidationOutcome.Archived => ReferenceState.Archived,
                ProjectFolderValidationOutcome.Stale => ReferenceState.Stale,
                _ => ReferenceState.Unavailable,
            };
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested) { return ReferenceState.Unavailable; }
    }

    private Task<ReadModelEntry<ProjectReadModel>> EntryAsync(string tenant, string project, CancellationToken token)
        => store.GetAsync<ProjectReadModel>(ProjectReadModelKeys.StoreName, ProjectReadModelKeys.Detail(tenant, project), token);

    private async Task<ProjectReadModel?> ReadAsync(string tenant, string project, CancellationToken token)
        => (await EntryAsync(tenant, project, token).ConfigureAwait(false)).Value;

    private AdmissionSnapshot Snapshot(ProjectReadModel model, ReferenceState folderState)
    {
        bool folderCurrent = folderState == ReferenceState.Included;
        ProjectDetailItem detail = model.Detail!;
        bool header = ProjectPersistedDetailValidator.IsHeaderValid(detail);
        bool observation = ValidObservation(model);
        bool project = header && observation && model.Freshness == EvidenceFreshnessState.Current && model.GlobalPosition > 0;
        bool references = header && ProjectPersistedDetailValidator.IsValid(detail)
            && detail.FileReferences.Count == 0 && detail.MemoryReferences.Count == 0;
        EvidenceFreshnessState freshness = project ? EvidenceFreshnessState.Current : !observation || model.Freshness == EvidenceFreshnessState.Current ? EvidenceFreshnessState.Unavailable : model.Freshness;
        DateTimeOffset? verifiedAt = observation && model.LastVerifiedAt != default ? model.LastVerifiedAt : null;
        AdmissionResponseState state = !project || !folderCurrent ? AdmissionResponseState.Unavailable
            : references ? AdmissionResponseState.Complete : AdmissionResponseState.Partial;
        string recovery = (project, IsQuarantined(detail), folderState) switch
        {
            (false, _, _) or (_, _, ReferenceState.Stale or ReferenceState.Unavailable) => AdmissionRecoveryAction.Retry,
            (_, true, ReferenceState.Pending) when detail.ProjectFolder is { FolderId: null, ReasonCode: "folder_create_external_unavailable" }
                => AdmissionRecoveryAction.Retry,
            (_, true, _) => AdmissionRecoveryAction.ResolveNeedsAttention,
            (_, _, ReferenceState.Included) => AdmissionRecoveryAction.None,
            (_, _, ReferenceState.Unauthorized) => AdmissionRecoveryAction.ContactAdministrator,
            (_, _, ReferenceState.Archived or ReferenceState.Pending) => AdmissionRecoveryAction.SelectAlternative,
            _ => AdmissionRecoveryAction.Retry,
        };
        DateTimeOffset observedAt = clock.GetUtcNow();
        return new(state, observedAt, header ? model.Sequence : 0,
        [
            Component("Project", header && observation, freshness, project ? "Current" : "ProjectionUnavailable", verifiedAt),
            Component("Folder", folderCurrent, folderCurrent ? EvidenceFreshnessState.Current : folderState == ReferenceState.Stale ? EvidenceFreshnessState.Stale : EvidenceFreshnessState.Unavailable,
                folderCurrent ? "Current" : "FolderUnavailable", folderCurrent ? observedAt : null),
            Component("Setup", project, freshness, project ? "Current" : "SetupUnavailable", verifiedAt),
            Component("Authorization", true, EvidenceFreshnessState.Current, "Current", observedAt),
            Component("References", references, references ? EvidenceFreshnessState.Current : EvidenceFreshnessState.Unavailable,
                references ? "Current" : "OptionalReferencesOmitted", references ? verifiedAt : null),
        ], [recovery]);
    }

    private static IReadOnlyList<ProjectReadReference> References(ProjectDetailItem detail, bool descriptive, ReferenceState folderState, bool linksValid)
    {
        bool folderCurrent = folderState == ReferenceState.Included;
        List<ProjectReadReference> result = [];
        if (detail.ProjectFolder is { } folder)
        {
            result.Add(new("ProjectFolder", folder.FolderId, null, null, descriptive && folderCurrent ? folder.DisplayName : null,
                folderState, SafeReason(folderState), folder.ObservedAt));
        }

        // The header check already validated the Project Folder. Invalid links are omitted
        // together and declared through the References snapshot component.
        if (!linksValid) { return result; }

        result.AddRange(detail.FileReferences.OrderBy(item => item.FileReferenceId, StringComparer.Ordinal).Select(item =>
            new ProjectReadReference("FileReference", item.FolderId, item.FileReferenceId, null, null,
                ReferenceState.Unavailable, "OwnerReadUnverified", item.ObservedAt)));
        result.AddRange(detail.MemoryReferences.OrderBy(item => item.MemoryReferenceId, StringComparer.Ordinal).Select(item =>
            new ProjectReadReference("MemoryReference", null, null, item.MemoryReferenceId, null,
                ReferenceState.Unavailable, "OwnerReadUnverified", item.ObservedAt)));
        return result;
    }

    private static IReadOnlyList<ProjectReadReference> QuarantineReferences(ProjectDetailItem detail, ReferenceState folderState)
        => detail.ProjectFolder is { } folder
            ? [new ProjectReadReference("ProjectFolder", folder.FolderId, null, null, null,
                folderState, SafeReason(folderState), folder.ObservedAt)]
            : [];

    private static string? SafeReason(ReferenceState state) => state == ReferenceState.Included ? null : "ReferenceUnavailable";

    internal static bool TryPayload<T>(QueryEnvelope query, IReadOnlyList<string> fields, out T? input)
    {
        input = default;
        if (query.Payload.Length > 8192) { return false; }
        try
        {
            ReadOnlyMemory<byte> bytes = query.Payload.Length == 0 ? "{}"u8.ToArray() : query.Payload;
            using JsonDocument document = JsonDocument.Parse(bytes);
            if (document.RootElement.ValueKind != JsonValueKind.Object) { return false; }
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (!fields.Contains(property.Name, StringComparer.Ordinal) || !seen.Add(property.Name)) { return false; }
            }

            input = document.RootElement.Deserialize<T>(JsonOptions);
            return input is not null;
        }
        catch (JsonException) { return false; }
    }

    private static string Scope(QueryEnvelope query, ListProjectsQuery input, ReadModelEntry<ProjectReadIndex> index, ProjectAuthorizationResult authorization, string visibilityFingerprint)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(QueryCursorScope.Create().Add("tenant", query.TenantId).Add("actor", query.OriginalActorId)
            .Add("workload", query.AuthenticatedWorkloadId).Add("delegation", query.DelegationId)
            .Add("delegated", query.IsDelegated.ToString()).Add("scopes", JsonSerializer.Serialize(query.Scopes))
            .Add("audience", JsonSerializer.Serialize(query.Audience)).Add("action", ProjectAuthorizationGate.ListProjectsAction)
            .Add("lifecycle", input.LifecycleState).Add("pageSize", input.PageSize.ToString(CultureInfo.InvariantCulture))
            .Add("inspect", input.InspectDescriptiveMetadata.ToString()).Add("quarantine", input.IncludeQuarantined.ToString())
            .Add("policy", "project-list-v1-50-200-15m")
            .Add("authority", authorization.TenantAccessResult?.ProjectionWatermark)
            .Add("eventStoreAuthority", authorization.EventStoreValidationResult?.FreshnessWatermark)
            .Add("eventStoreFreshness", authorization.EventStoreValidationResult?.FreshnessClass)
            .Add("indexETag", index.ETag).Add("visibility", visibilityFingerprint)
            .AddProjectionWatermark(index.Value!.GlobalPosition).Build())));

    private static bool ValidObservation(ProjectReadModel model)
        => Enum.IsDefined(model.Freshness) && (model.Freshness != EvidenceFreshnessState.Current || model.LastVerifiedAt != default);

    internal static string OpenObservation(ProjectReadModel model, ProjectAuthorizationResult authorization, ProjectAuthorizationResult projectAuthorization, ReferenceState folderState)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Model = model, TenantAuthority = authorization.TenantAccessResult?.ProjectionWatermark,
            EventStoreAuthority = authorization.EventStoreValidationResult?.FreshnessWatermark,
            EventStoreFreshness = authorization.EventStoreValidationResult?.FreshnessClass, Folder = folderState,
            ProjectAuthority = projectAuthorization.EventStoreValidationResult?.FreshnessWatermark,
            ProjectAuthorityFreshness = projectAuthorization.EventStoreValidationResult?.FreshnessClass,
        }, JsonOptions)));

    private static bool StableScope(ProjectAuthorizationResult initial, ProjectAuthorizationResult? final)
        => final is not null && initial.TenantAccessResult?.ProjectionWatermark == final.TenantAccessResult?.ProjectionWatermark
            && initial.EventStoreValidationResult?.FreshnessWatermark == final.EventStoreValidationResult?.FreshnessWatermark;

    private static bool SameIndex(ReadModelEntry<ProjectReadIndex> left, ReadModelEntry<ProjectReadIndex> right)
        => right.Value is not null && left.ETag == right.ETag && JsonSerializer.Serialize(left.Value, JsonOptions) == JsonSerializer.Serialize(right.Value, JsonOptions);

    private static bool SameModel(ProjectReadModel left, ProjectReadModel? right)
        => right is not null && JsonSerializer.Serialize(left, JsonOptions) == JsonSerializer.Serialize(right, JsonOptions);

    internal static bool SafeIdentity(string tenant, string value)
    {
        try { _ = new AggregateIdentity(tenant, ProjectsServerModule.DomainName, value); return true; }
        catch (ArgumentException) { return false; }
    }

    private static bool IsLowerSha256(string? value)
        => value is { Length: 64 } && value.All(static c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private AdmissionSnapshot PageSnapshot(ProjectReadIndex index)
        => new(AdmissionResponseState.Complete, clock.GetUtcNow(), 0,
            [Component("Enumeration", true, EvidenceFreshnessState.Current, "Current", index.LastVerifiedAt)],
            [AdmissionRecoveryAction.None]);

    private static AdmissionComponent Component(string name, bool included, EvidenceFreshnessState freshness, string reason, DateTimeOffset? verified)
        => new(name, included, freshness, reason) { LastVerifiedAt = verified };

    private AdmissionSnapshot Unavailable(DateTimeOffset lastVerifiedAt, string component = "Enumeration", EvidenceFreshnessState freshness = EvidenceFreshnessState.Unavailable)
        => new(AdmissionResponseState.Unavailable, clock.GetUtcNow(), 0,
            [Component(component, false, freshness, component == "Enumeration" ? "ProjectionUnavailable" : component == "Authorization" ? "AuthorizationUnavailable" : "FolderUnavailable", lastVerifiedAt == default ? null : lastVerifiedAt)], [AdmissionRecoveryAction.Retry]);

    private async Task<QueryResult> DenyAsync(QueryEnvelope query, CancellationToken cancellationToken)
    {
        string[] targets = query.QueryType == GetProjectQuery.QueryType && binding.TryBind(query, out _)
            && SafeIdentity(query.TenantId, query.AggregateId) ? [query.AggregateId] : [];
        _ = await audit.RecordAsync(query, false, 0, null, false, cancellationToken, targets).ConfigureAwait(false);
        return QueryResult.Failure("safe-denial");
    }

    private static QueryResult Success<T>(T value) => QueryResult.FromPayload(JsonSerializer.SerializeToElement(value, JsonOptions));
    private static QueryResult Invalid() => QueryResult.Failure(QueryAdapterFailureReason.InvalidEnvelope);
    private static QueryResult InvalidCursor() => QueryResult.Failure(QueryAdapterFailureReason.InvalidCursor);
}
