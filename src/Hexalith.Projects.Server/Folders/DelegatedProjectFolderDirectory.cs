namespace Hexalith.Projects.Server.Folders;

using System.Text.Json;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.Folders.Contracts;
using Hexalith.Projects.Contracts.Identifiers;
using Hexalith.Projects.Contracts.Queries;
using Microsoft.AspNetCore.Http;

/// <summary>Uses verified delegated owner authorization on workload queries, preserving the existing direct-caller adapter.</summary>
public sealed class DelegatedProjectFolderDirectory : IProjectFolderDirectory
{
    private readonly Func<DelegatedOwnerQueryClient> _client;
    private readonly IHttpContextAccessor _accessor;
    private readonly Lazy<IProjectFolderDirectory> _directCaller;

    /// <summary>Creates the directory with an existing direct-caller adapter.</summary>
    /// <param name="client">The SDK owner query client factory.</param>
    /// <param name="accessor">The accessor for the SDK-verified request context.</param>
    /// <param name="directCaller">The adapter for existing direct callers.</param>
    public DelegatedProjectFolderDirectory(Func<DelegatedOwnerQueryClient> client, IHttpContextAccessor accessor,
        IProjectFolderDirectory directCaller) : this(client, accessor, new Lazy<IProjectFolderDirectory>(() => directCaller))
    {
    }

    /// <summary>Creates the directory without resolving the direct-caller adapter on delegated paths.</summary>
    /// <param name="client">The SDK owner query client factory.</param>
    /// <param name="accessor">The accessor for the SDK-verified request context.</param>
    /// <param name="directCaller">The lazily resolved adapter for existing direct callers.</param>
    internal DelegatedProjectFolderDirectory(Func<DelegatedOwnerQueryClient> client, IHttpContextAccessor accessor,
        Lazy<IProjectFolderDirectory> directCaller)
    {
        _client = client;
        _accessor = accessor;
        _directCaller = directCaller;
    }

    public Task<ProjectFolderValidationResult> ValidateSetProjectFolderAsync(ProjectId projectId, string folderId, string correlationId, CancellationToken cancellationToken = default)
        => _directCaller.Value.ValidateSetProjectFolderAsync(projectId, folderId, correlationId, cancellationToken);

    public async Task<ProjectFolderValidationResult> RefreshFolderReferenceAsync(ProjectId projectId, string folderId, string correlationId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(projectId);
        VerifiedQueryCaller? caller = VerifiedQueryCaller.Get(_accessor.HttpContext);
        if (caller is null)
            return await _directCaller.Value.RefreshFolderReferenceAsync(projectId, folderId, correlationId, cancellationToken).ConfigureAwait(false);
        return await ReadDelegatedFolderAsync(caller.Query.TenantId, folderId, correlationId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Checks that the SDK verified this exact delegated ChatBot authority request.</summary>
    internal bool HasVerifiedChatBotQuery(QueryEnvelope query)
    {
        VerifiedQueryCaller? caller = VerifiedQueryCaller.Get(_accessor.HttpContext);
        if (caller is null || !ReferenceEquals(caller.Query, query) ||
            caller.OriginalQuery is not
            {
                Domain: ProjectsServerModule.DomainName,
                AuthenticatedWorkloadId: "chatbot",
                IsDelegated: true,
                CallerAuthority.Origin: "authenticated-caller" or "delegated-owner-query",
            } original ||
            original.QueryType != ResolveProjectChatBotAuthority.QueryType ||
            original.TenantId != query.TenantId || original.AggregateId != query.AggregateId ||
            original.UserId != query.UserId || original.OriginalActorId != query.UserId)
        {
            return false;
        }

        // An owner hop sets IsDelegated on its outer envelope even for a non-delegated origin.
        return original.CallerAuthority.Origin == "authenticated-caller" ||
            caller.OriginatingContext is { IsDelegated: true } origin &&
            origin.OriginalActorId == query.UserId && !string.IsNullOrWhiteSpace(origin.DelegationId);
    }

    /// <summary>Rechecks the bound Folder with native revision evidence, without direct fallback.</summary>
    internal async Task<bool> HasCurrentChatBotFolderReadAsync(QueryEnvelope query, string folderId, CancellationToken cancellationToken)
    {
        if (!HasVerifiedChatBotQuery(query))
        {
            return false;
        }

        ProjectFolderValidationResult result = await ReadDelegatedFolderAsync(
            query.TenantId, folderId, query.CorrelationId, cancellationToken, requireNativeEvidence: true).ConfigureAwait(false);
        return result.Outcome == ProjectFolderValidationOutcome.Accepted;
    }

    private async Task<ProjectFolderValidationResult> ReadDelegatedFolderAsync(
        string tenantId, string folderId, string correlationId, CancellationToken cancellationToken, bool requireNativeEvidence = false)
    {
        try
        {
            var query = new SubmitQueryRequest(tenantId, "folders", folderId, FolderOwnerReadQuery.QueryType,
                Payload: JsonSerializer.SerializeToElement(new FolderOwnerReadQuery()));
            QueryResult result = await _client().InvokeAsync(query, cancellationToken).ConfigureAwait(false);
            if (!result.Success) return new(result.ErrorMessage == "safe-denial" ? ProjectFolderValidationOutcome.Denied : ProjectFolderValidationOutcome.Unavailable, correlationId);
            JsonElement payload = result.GetPayload();
            if (payload.ValueKind != JsonValueKind.Object) return new(ProjectFolderValidationOutcome.Unavailable, correlationId);
            JsonProperty[] outcomes = payload.EnumerateObject().Where(static property => property.Name.Equals("outcome", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (outcomes.Length != 1 || outcomes[0].Value.ValueKind != JsonValueKind.Number
                || !outcomes[0].Value.TryGetInt32(out int outcome) || !Enum.IsDefined((FolderOwnerReadOutcome)outcome))
                return new(ProjectFolderValidationOutcome.Unavailable, correlationId);
            return new((FolderOwnerReadOutcome)outcome switch
            {
                FolderOwnerReadOutcome.Allowed when !requireNativeEvidence || HasNativeEvidence(payload) => ProjectFolderValidationOutcome.Accepted,
                FolderOwnerReadOutcome.Stale => ProjectFolderValidationOutcome.Stale,
                _ => ProjectFolderValidationOutcome.Unavailable,
            }, correlationId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { return new(ProjectFolderValidationOutcome.Unavailable, correlationId); }
    }

    private static bool HasNativeEvidence(JsonElement payload)
    {
        JsonProperty[] evidence = payload.EnumerateObject().Where(static property => property.Name.Equals("evidence", StringComparison.OrdinalIgnoreCase)).ToArray();
        return evidence.Length == 1 && evidence[0].Value.ValueKind == JsonValueKind.Object &&
            evidence[0].Value.Deserialize<FolderOwnerReadEvidence>(JsonSerializerOptions.Web) is { } native &&
            !string.IsNullOrWhiteSpace(native.PermissionVersion) && !string.IsNullOrWhiteSpace(native.ResourceVersion) &&
            !string.IsNullOrWhiteSpace(native.ResourceWatermark) && native.LastVerifiedAt != default &&
            native.AuthorizedAt != default && native.LastVerifiedAt <= native.AuthorizedAt;
    }
}
