#if SUPPORTED_PROJECT_READ_SOURCE
namespace Hexalith.Projects.SdkWriter.Workflow;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.SdkWriter.Admission;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;
using Hexalith.Projects.Server;
using Hexalith.Projects.SetupCompletion;

/// <summary>Isolated SDK qualification of the task-only Setup update. It does not expose a production route.</summary>
public sealed class ProjectSetupUpdateWorkflow
{
    /// <summary>The versioned operation for Setup task idempotency.</summary>
    public const string AdmissionOperation = "projects.setup.update.v1";

    internal const string AdmissionKeyPrefix = "durable-task-admission-v1-";
    internal const string IntentProperty = "projectSetupIntent";
    private const int MaxBodyBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions StrictInput = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        AllowDuplicateProperties = false,
    };

    private readonly IReadModelStore _store;
    private readonly string _storeName;
    private readonly ReadModelBackedEventStore _streams;
    private readonly ProjectSdkAggregate _aggregate;
    private readonly IProjectSetupAuthority _authority;
    private readonly ProjectSetupReadConfirmation _read;
    private readonly TimeProvider _clock;
    private readonly DurableTaskAdmission _trustedTasks;
    private readonly DurableTaskExecution _execution;
    private readonly ProjectSetupCommitFence _commitFence;
    private readonly Func<CancellationToken, Task>? _afterAppend;
    private readonly Func<CancellationToken, Task>? _afterReadReceipt;

    /// <summary>Builds the isolated writer against platform task storage and separately supplied authority and read seams.</summary>
    /// <param name="store">The shared platform store.</param>
    /// <param name="storeName">The isolated state component.</param>
    /// <param name="streams">The qualification stream store.</param>
    /// <param name="aggregate">The isolated SDK Project aggregate.</param>
    /// <param name="authority">The separate Setup-specific original-actor and owner checks.</param>
    /// <param name="read">The supported authorized Project read for completion.</param>
    /// <param name="clock">The UTC clock used for platform worker leases.</param>
    /// <param name="afterAppend">An optional fixture interruption after CAS and before acknowledgement.</param>
    /// <param name="afterReadReceipt">An optional fixture interruption after the read receipt is persisted and before success.</param>
    internal ProjectSetupUpdateWorkflow(
        IReadModelStore store, string storeName, ReadModelBackedEventStore streams, ProjectSdkAggregate aggregate,
        IProjectSetupAuthority authority, ProjectSetupReadConfirmation read, TimeProvider clock,
        Func<CancellationToken, Task>? afterAppend = null, Func<CancellationToken, Task>? afterReadReceipt = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        _storeName = storeName;
        _streams = streams ?? throw new ArgumentNullException(nameof(streams));
        _aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
        _authority = authority ?? throw new ArgumentNullException(nameof(authority));
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _afterAppend = afterAppend;
        _afterReadReceipt = afterReadReceipt;
        // Only the trusted worker sees this reader. New admissions always use a separate current-authority instance.
        _trustedTasks = new(new ProjectSetupTaskStore(store), storeName, new ProjectSetupAdmissionAuthorizer(async (scope, digest, ct) =>
            await ReadBindingAsync(scope, digest, ct).ConfigureAwait(false) is not null), clock);
        _execution = new(_trustedTasks, clock, TimeSpan.FromSeconds(30), dependencyFailureBudget: 5);
        _commitFence = new(store, storeName, clock);
    }

    /// <summary>Admits one normalized task without Preview or Selection Evidence. The worker is scheduled separately.</summary>
    /// <param name="caller">The verified original actor and credential kind supplied by trusted ingress.</param>
    /// <param name="idempotencyKey">The key supplied for this Tenant, actor and operation.</param>
    /// <param name="body">The raw JSON intent, checked before any unknown or duplicate field can be discarded.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>A pollable task or a nondisclosing safe refusal.</returns>
    public async Task<ProjectSetupTaskResult> AdmitAsync(
        VerifiedProjectSetupCaller caller, string idempotencyKey, ReadOnlyMemory<byte> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (!Enum.IsDefined(caller.CredentialKind)
            || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.TenantId)
            || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(caller.OriginalActorId))
        {
            return Denied();
        }

        if (!ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(idempotencyKey)
            || body.Length is 0 or > MaxBodyBytes || Parse(body) is not { } request)
        {
            return Invalid();
        }

        DurableTaskScope scope = new(caller.TenantId, caller.OriginalActorId, AdmissionOperation, idempotencyKey);
        try
        {
            if (await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) is { } retry)
            {
                return retry;
            }

            (ProjectSdkState state, StoredEventStream stream) = await ReadStateAsync(
                _streams, scope.TenantId, request.ProjectId, cancellationToken).ConfigureAwait(false);
            if (state.DomainState is not { IsCreated: true, Lifecycle: ProjectLifecycle.Active,
                    ProjectFolder: { ReferenceState: ReferenceState.Included, FolderId: { } folderId } }
                || state.DomainState.TenantId != scope.TenantId || state.DomainState.ProjectId != request.ProjectId)
            {
                return Denied();
            }

            ProjectSetupTaskTarget target = new(scope.TenantId, scope.ActorId, request.ProjectId, folderId, request.ExpectedProjectVersion);
            ActorAuthorityStatus permission = await _authority.CheckAdmissionAsync(caller, target, cancellationToken).ConfigureAwait(false);
            if (permission != ActorAuthorityStatus.Allowed)
            {
                return permission == ActorAuthorityStatus.Unavailable ? Unavailable() : Denied();
            }

            if (stream.Version != request.ExpectedProjectVersion)
            {
                return await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) ?? Conflict("stale_project_version");
            }

            ProjectSetupTaskBinding binding = new(target, request.Setup, caller.CredentialKind, request.MetadataClassification,
                ProjectSetupReadRequest.HashMetadataReference(state.DomainState.SetupMetadata));
            ActorAuthorityStatus references = await CheckReferencesAsync(_authority, state, binding, cancellationToken).ConfigureAwait(false);
            if (references != ActorAuthorityStatus.Allowed)
            {
                return await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false)
                    ?? (references == ActorAuthorityStatus.Unavailable ? Unavailable() : Invalid());
            }

            // The admission CAS and its private descriptive intent are one row. The separately
            // reserved platform index contains only the task ID and admission key.
            string digest = BindingDigest(binding);
            ActorAuthorityStatus lastAuthority = ActorAuthorityStatus.Denied;
            bool versionChanged = false;
            ActorAuthorityStatus lastReferences = ActorAuthorityStatus.Allowed;
            DurableTaskAdmission admission = new(new ProjectSetupTaskStore(_store, AdmissionKey(scope), binding),
                _storeName, new ProjectSetupAdmissionAuthorizer(async (candidate, hash, ct) =>
            {
                if (candidate != scope || hash != digest)
                {
                    return false;
                }

                (ProjectSdkState currentState, StoredEventStream current) = await ReadStateAsync(
                    _streams, target.TenantId, target.ProjectId, ct).ConfigureAwait(false);
                if (current.Version == target.ExpectedProjectVersion)
                {
                    lastReferences = MetadataMatches(currentState, binding)
                        ? await CheckReferencesAsync(_authority, currentState, binding, ct).ConfigureAwait(false)
                        : ActorAuthorityStatus.Denied;
                }

                lastAuthority = await _authority.CheckAdmissionAsync(caller, target, ct).ConfigureAwait(false);
                StoredEventStream latest = await _streams.ReadStreamAsync(target.TenantId, ProjectSdkAggregate.DomainName,
                    target.ProjectId, ct).ConfigureAwait(false);
                versionChanged = latest.Version != target.ExpectedProjectVersion || current.Version != target.ExpectedProjectVersion;
                return !versionChanged && lastAuthority == ActorAuthorityStatus.Allowed && lastReferences == ActorAuthorityStatus.Allowed;
            }), _clock);
            DurableTaskAdmissionResult result = await admission.AdmitAsync(scope, digest, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (result.Task is not null && result.Outcome == DurableTaskAdmissionOutcome.Admitted)
            {
                return await ResultAsync(result.Task.TaskId, cancellationToken).ConfigureAwait(false);
            }

            return await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false)
                ?? (result.Outcome == DurableTaskAdmissionOutcome.Conflict ? Conflict()
                    : lastAuthority == ActorAuthorityStatus.Unavailable ? Unavailable()
                    : lastAuthority != ActorAuthorityStatus.Allowed ? Denied()
                    : versionChanged ? Conflict("stale_project_version")
                    : lastReferences == ActorAuthorityStatus.Unavailable ? Unavailable()
                    : lastReferences == ActorAuthorityStatus.Denied ? Invalid() : Denied());
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return Unavailable();
        }
    }

    /// <summary>Advances or recovers an admitted task using only its persisted original intent.</summary>
    /// <param name="taskId">A task identity delivered by the trusted scheduler.</param>
    /// <param name="cancellationToken">The worker cancellation token.</param>
    /// <returns>The current safe result. Admission alone cannot report completion.</returns>
    public async Task<ProjectSetupTaskResult> RunWorkerAsync(string taskId, CancellationToken cancellationToken = default)
        => (await RunWorkerWithReadOutcomeAsync(taskId, cancellationToken).ConfigureAwait(false)).Result;

    /// <summary>Exposes the attempted read disposition to the isolated runner without changing public task status.</summary>
    internal async Task<(ProjectSetupTaskResult Result, ProjectSetupReadOutcome? ReadOutcome)> RunWorkerWithReadOutcomeAsync(
        string taskId, CancellationToken cancellationToken)
    {
        ProjectSetupConfirmReadEffect? confirmation = null;
        try
        {
            var retired = await _commitFence.RecoverExpiredBatchAsync(taskId, cancellationToken).ConfigureAwait(false);
            DurableTaskSnapshot? snapshot = await ReadTrustedStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
            if (snapshot is null)
            {
                return (Denied(), null);
            }

            if (snapshot.Progress.IsTerminal || snapshot.Progress.NeedsAttention)
            {
                return (Result(snapshot), null);
            }

            ProjectSetupTaskBinding? binding = await ReadBindingAsync(snapshot.Task.Scope, snapshot.Task.RequestSha256, cancellationToken).ConfigureAwait(false);
            if (binding is null)
            {
                return (Unavailable(), confirmation?.Outcome);
            }

            DurableTaskLease? lease = await _execution.TryAcquireAsync(snapshot.Task, cancellationToken).ConfigureAwait(false);
            if (lease is not null)
            {
                if (retired is { } closed)
                {
                    await _commitFence.ReleaseAfterTakeoverAsync(closed, lease, cancellationToken).ConfigureAwait(false);
                }

                ProjectSetupCommitEffect commit = new(_streams, _aggregate, _authority, binding, _commitFence, lease.Owner, _afterAppend);
                long committedVersion = binding.Target.ExpectedProjectVersion + 1;
                string? appendReceipt = await _execution.RunIrreversibleStepAsync(lease, 1, commit, cancellationToken).ConfigureAwait(false);
                if (appendReceipt is not null)
                {
                    confirmation = new(_read, binding, _commitFence, lease.Owner, _authority);
                    string? receipt = await _execution.RunStepAsync(lease, 2, confirmation, cancellationToken).ConfigureAwait(false);
                    if (receipt is not null)
                    {
                        if (appendReceipt != ProjectSetupCommitEffect.ReceiptFor(committedVersion)
                            || !ProjectSetupConfirmReadEffect.IsReceipt(receipt, committedVersion, lease.Fence))
                        {
                            return await FailInvalidReceiptAsync(lease, cancellationToken).ConfigureAwait(false);
                        }

                        // RunStepAsync has completed the fenced CAS for checkpoint 2 before this terminal CAS.
                        if (_afterReadReceipt is not null)
                        {
                            await _afterReadReceipt(cancellationToken).ConfigureAwait(false);
                        }

                        await _execution.CompleteAsync(lease, DurableTaskStatus.Succeeded, cancellationToken).ConfigureAwait(false);
                    }
                }
            }

            return (await ResultAsync(taskId, cancellationToken).ConfigureAwait(false), confirmation?.Outcome);
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            // The platform may have persisted a pending step. A later lease queries the authoritative
            // stream before resubmitting. Never pass a raw dependency exception to the scheduler.
            try
            {
                return (await ResultAsync(taskId, cancellationToken).ConfigureAwait(false), confirmation?.Outcome);
            }
            catch (Exception statusException) when (IsDependencyFailure(statusException, cancellationToken))
            {
                return (Unavailable(), confirmation?.Outcome);
            }
        }
    }

    /// <summary>Returns safe status only after reauthorizing the original actor for the persisted target.</summary>
    public async Task<ProjectSetupTaskResult> PollAsync(
        VerifiedProjectSetupCaller caller, string taskId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (!Enum.IsDefined(caller.CredentialKind)
            || !ProjectCommandValidator.IsSafePersistedEnvelopeIdentifier(taskId))
        {
            return Denied();
        }

        try
        {
            DurableTaskSnapshot? snapshot = await ReadTrustedStatusAsync(taskId, cancellationToken).ConfigureAwait(false);
            if (snapshot is null || caller.TenantId != snapshot.Task.Scope.TenantId
                || caller.OriginalActorId != snapshot.Task.Scope.ActorId
                || await ReadBindingAsync(snapshot.Task.Scope, snapshot.Task.RequestSha256, cancellationToken).ConfigureAwait(false) is not { } binding)
            {
                return Denied();
            }

            ActorAuthorityStatus authority = await _authority.CheckAdmissionAsync(caller, binding.Target, cancellationToken).ConfigureAwait(false);
            return authority switch
            {
                ActorAuthorityStatus.Allowed => Result(snapshot),
                ActorAuthorityStatus.Unavailable => Unavailable(),
                _ => Denied(),
            };
        }
        catch (Exception exception) when (IsDependencyFailure(exception, cancellationToken))
        {
            return Unavailable();
        }
    }

    /// <summary>Reads the persisted outcome and safe receipts for the isolated worker and qualification harness.</summary>
    /// <param name="taskId">The task identity.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The committed task snapshot, if present in this workflow.</returns>
    public Task<DurableTaskSnapshot?> ReadTrustedStatusAsync(string taskId, CancellationToken cancellationToken = default)
        => _trustedTasks.GetStatusAsync(taskId, cancellationToken);

    /// <summary>Rehydrates the authoritative Project stream using the same SDK fold as Story 7.1.</summary>
    internal static async Task<(ProjectSdkState State, StoredEventStream Stream)> ReadStateAsync(
        ReadModelBackedEventStore streams, string tenantId, string projectId, CancellationToken cancellationToken)
    {
        StoredEventStream stream = await streams.ReadStreamAsync(tenantId, ProjectSdkAggregate.DomainName, projectId, cancellationToken)
            .ConfigureAwait(false);
        return (FoldStream(stream), stream);
    }

    /// <summary>Folds the exact stream snapshot used for the optimistic write.</summary>
    internal static ProjectSdkState FoldStream(StoredEventStream stream)
    {
        ProjectSdkState state = new();
        foreach (StoredStreamEvent item in stream.Events)
        {
            if (item.SequenceNumber != state.Version + 1)
            {
                throw new InvalidOperationException("Setup stream event does not match its stored position.");
            }

            FolderFirstProjectCreationWorkflow.ApplyProjectSdkEvent(state, ReadModelBackedEventStore.DeserializeEvent(item));
        }

        return state.Version == stream.Version ? state : throw new InvalidOperationException("Setup stream version does not match its contents.");
    }

    /// <summary>Checks the opaque, unchanged metadata reference against the value bound at admission.</summary>
    internal static bool MetadataMatches(ProjectSdkState state, ProjectSetupTaskBinding binding)
        => state.DomainState is { } project
            && ProjectSetupReadRequest.HashMetadataReference(project.SetupMetadata) == binding.MetadataReferenceSha256;

    /// <summary>Validates existing local references and verifies native membership independently through Conversations.</summary>
    internal static async ValueTask<ActorAuthorityStatus> CheckReferencesAsync(
        IProjectSetupAuthority authority, ProjectSdkState state, ProjectSetupTaskBinding binding, CancellationToken cancellationToken)
    {
        if (!ProjectSdkAggregate.ContainsAllLocalSetupReferences(state.DomainState, binding.Setup))
        {
            return ActorAuthorityStatus.Denied;
        }

        foreach (ProjectSetupReferenceRule rule in binding.Setup.ReferencePolicy ?? [])
        {
            if (rule.Kind == ProjectContextSourceKind.Conversation)
            {
                ActorAuthorityStatus status = await authority.CheckConversationMembershipAsync(
                    binding.Target, rule.ReferenceId, cancellationToken).ConfigureAwait(false);
                if (status != ActorAuthorityStatus.Allowed)
                {
                    return status;
                }
            }
        }

        return ActorAuthorityStatus.Allowed;
    }

    private async Task<ProjectSetupTaskResult?> FindRetryAsync(
        VerifiedProjectSetupCaller caller, DurableTaskScope scope, ProjectSetupUpdateRequest input,
        CancellationToken cancellationToken)
    {
        // The platform doesn't expose a trusted lookup by scope without the original request hash.
        // Match the exact persisted scope first, then use its supported status reader.
        ReadModelEntry<JsonObject> row = await _store.GetAsync<JsonObject>(_storeName,
            AdmissionKey(scope), cancellationToken).ConfigureAwait(false);
        if (row.Value?["task"] is not JsonObject node)
        {
            return null;
        }

        CommittedDurableTaskAdmission? task = node.Deserialize<CommittedDurableTaskAdmission>(JsonSerializerOptions.Web);
        if (task is null || task.Scope != scope
            || ReadBinding(row.Value, scope, task.RequestSha256) is not { } original)
        {
            return Unavailable();
        }

        ActorAuthorityStatus authority = await _authority.CheckAdmissionAsync(caller, original.Target, cancellationToken)
            .ConfigureAwait(false);
        if (authority != ActorAuthorityStatus.Allowed)
        {
            return authority == ActorAuthorityStatus.Unavailable ? Unavailable() : Denied();
        }

        return original.Target.ProjectId == input.ProjectId && original.Target.ExpectedProjectVersion == input.ExpectedProjectVersion
            && original.MetadataClassification == input.MetadataClassification
            && ProjectCommandValidator.SetupValuesEqual(original.Setup, input.Setup)
            ? await ResultAsync(task.TaskId, cancellationToken).ConfigureAwait(false)
            : Conflict();
    }

    private async ValueTask<ProjectSetupTaskBinding?> ReadBindingAsync(
        DurableTaskScope scope, string digest, CancellationToken cancellationToken)
    {
        if (scope.Operation != AdmissionOperation)
        {
            return null;
        }

        ReadModelEntry<JsonObject> entry = await _store.GetAsync<JsonObject>(
            _storeName, AdmissionKey(scope), cancellationToken).ConfigureAwait(false);
        return ReadBinding(entry.Value, scope, digest);
    }

    /// <summary>Validates ownership and intent of the isolated Stage 1 row.</summary>
    internal static ProjectSetupTaskBinding? ReadBinding(JsonObject? row, DurableTaskScope scope, string digest)
    {
        ProjectSetupTaskBinding? binding = row?[IntentProperty]?.Deserialize<ProjectSetupTaskBinding>(JsonSerializerOptions.Web);
        return binding is { MetadataReferenceSha256.Length: 64 } && binding.Target.TenantId == scope.TenantId && binding.Target.OriginalActorId == scope.ActorId
            && BindingDigest(binding) == digest ? binding : null;
    }

    private async Task<(ProjectSetupTaskResult, ProjectSetupReadOutcome?)> FailInvalidReceiptAsync(
        DurableTaskLease lease, CancellationToken cancellationToken)
    {
        // A committed but unrecognized receipt cannot be retried by the platform and is not proof.
        await _execution.CompleteAsync(lease, DurableTaskStatus.Failed, cancellationToken).ConfigureAwait(false);
        return (await ResultAsync(lease.Task.TaskId, cancellationToken).ConfigureAwait(false), ProjectSetupReadOutcome.WrongScope);
    }

    private async Task<ProjectSetupTaskResult> ResultAsync(string taskId, CancellationToken cancellationToken)
        => await ReadTrustedStatusAsync(taskId, cancellationToken).ConfigureAwait(false) is { } snapshot
            ? Result(snapshot)
            : Unavailable();

    private static ProjectSetupTaskResult Result(DurableTaskSnapshot snapshot)
        => new(snapshot.Progress.Status == DurableTaskStatus.Succeeded ? 200 : 202, snapshot.Task.TaskId,
            snapshot.Progress.Status, snapshot.Progress.Status switch
            {
                DurableTaskStatus.Rejected => "task_rejected",
                DurableTaskStatus.WaitingForDependency => "dependency_unavailable",
                DurableTaskStatus.NeedsAttention => "needs_attention",
                _ => null,
            });

    private static ProjectSetupUpdateRequest? Parse(ReadOnlyMemory<byte> body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            ProjectSetupUpdateRequest? request = document.RootElement.Deserialize<ProjectSetupUpdateRequest>(StrictInput);
            if (request?.Setup is null
                || !ProjectCommandValidator.IsSafePersistedReferenceIdentifier(request.ProjectId)
                || request.ExpectedProjectVersion is < 1 or long.MaxValue
                || document.RootElement.TryGetProperty("metadataClassification", out _)
                    && (!SensitiveMetadataTierValidator.IsValid(request.MetadataClassification)
                        || request.MetadataClassification is "credential_sensitive" or "secret")
                || ProjectCommandValidator.NormalizeTaskSetup(request.Setup) is not { } normalized)
            {
                return null;
            }

            return request with { Setup = normalized };
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Derives the exact isolated Stage 1 row key.</summary>
    internal static string AdmissionKey(DurableTaskScope scope)
        => AdmissionKeyPrefix + Digest(new[] { scope.TenantId, scope.ActorId, scope.Operation, scope.IdempotencyKey });

    private static string BindingDigest(ProjectSetupTaskBinding binding) => Digest(binding);

    private static string Digest<T>(T value) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web)));

    private static bool IsDependencyFailure(Exception exception, CancellationToken cancellationToken)
        => exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;

    private static ProjectSetupTaskResult Invalid() => new(400, ReasonCode: "invalid_setup");

    private static ProjectSetupTaskResult Denied() => new(404, ReasonCode: "setup_unavailable");

    private static ProjectSetupTaskResult Conflict(string code = "idempotency_conflict") => new(409, ReasonCode: code);

    private static ProjectSetupTaskResult Unavailable() => new(503, ReasonCode: "dependency_unavailable");
}
#endif
