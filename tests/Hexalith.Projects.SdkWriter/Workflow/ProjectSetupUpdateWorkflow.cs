#if SUPPORTED_PROJECT_READ_SOURCE
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.Projects.Aggregates.Project;
using Hexalith.Projects.Contracts.Models;
using Hexalith.Projects.Contracts.Ui;
using Hexalith.Projects.SdkWriter.Admission;
using Hexalith.Projects.SdkWriter.Aggregates;
using Hexalith.Projects.SdkWriter.Storage;
using Hexalith.Projects.Server;
using Hexalith.Projects.SetupCompletion;

namespace Hexalith.Projects.SdkWriter.Workflow;

/// <summary>Isolated SDK qualification of the task-only Setup update. It does not expose a production route.</summary>
public sealed class ProjectSetupUpdateWorkflow
{
    /// <summary>The versioned operation for Setup task idempotency.</summary>
    public const string AdmissionOperation = "projects.setup.update.v1";

    /// <summary>The explicit UTF-8 byte bound enforced on private Setup workflow intent at admission.</summary>
    internal const int MaxPrivateIntentBytes = 256 * 1024;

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
    private readonly ProjectSdkAggregate _aggregate;
    private readonly IProjectSetupAuthority _authority;
    private readonly ProjectSetupReadConfirmation _read;
    private readonly TimeProvider _clock;
    private readonly DurableTaskAdmission _trustedTasks;
    private readonly DurableTaskExecution _execution;
    private readonly IDurableTaskStepCommitStore _commitStore;
    private readonly Func<CancellationToken, Task>? _afterAppend;
    private readonly Func<CancellationToken, Task>? _afterReadReceipt;
    private readonly int _maxPrivateIntentBytes;

    /// <summary>Builds the isolated writer against EventStore Durable Task primitives and separately supplied authority and read seams.</summary>
    /// <param name="store">The shared EventStore conditional store.</param>
    /// <param name="storeName">The isolated state component.</param>
    /// <param name="aggregate">The isolated SDK Project aggregate.</param>
    /// <param name="authority">The separate Setup-specific original-actor and owner checks.</param>
    /// <param name="read">The supported authorized Project read for completion.</param>
    /// <param name="clock">The UTC clock used for platform worker leases.</param>
    /// <param name="afterAppend">An optional fixture interruption after step commit and before acknowledgement.</param>
    /// <param name="afterReadReceipt">An optional fixture interruption after the read receipt is persisted and before success.</param>
    /// <param name="commitStore">An optional injected bounded step commit store for deterministic race tests.</param>
    /// <param name="maxPrivateIntentBytes">The explicit UTF-8 byte limit enforced on private workflow intent.</param>
    internal ProjectSetupUpdateWorkflow(
        IReadModelStore store,
        string storeName,
        ProjectSdkAggregate aggregate,
        IProjectSetupAuthority authority,
        ProjectSetupReadConfirmation read,
        TimeProvider clock,
        Func<CancellationToken, Task>? afterAppend = null,
        Func<CancellationToken, Task>? afterReadReceipt = null,
        IDurableTaskStepCommitStore? commitStore = null,
        int maxPrivateIntentBytes = MaxPrivateIntentBytes)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentException.ThrowIfNullOrWhiteSpace(storeName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPrivateIntentBytes);
        _storeName = storeName;
        _aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
        _authority = authority ?? throw new ArgumentNullException(nameof(authority));
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _afterAppend = afterAppend;
        _afterReadReceipt = afterReadReceipt;
        _maxPrivateIntentBytes = maxPrivateIntentBytes;
        // Only the trusted worker sees this reader. New admissions always use a separate current-authority instance.
        _trustedTasks = new(
            store,
            storeName,
            new ProjectSetupAdmissionAuthorizer(async (scope, digest, ct) =>
                await ReadBindingAsync(scope, digest, ct).ConfigureAwait(false) is not null),
            clock);
        _execution = new(_trustedTasks, clock, TimeSpan.FromSeconds(30), dependencyFailureBudget: 5);
        _commitStore = commitStore ?? new DurableTaskStepCommitStore(store, storeName, _trustedTasks, clock);
    }

    /// <summary>Gets the trusted admission instance backed by EventStore's Durable Task primitives.</summary>
    internal DurableTaskAdmission TrustedTasks => _trustedTasks;

    /// <summary>Gets the bounded O(1) step commit store backing Project streams for this workflow.</summary>
    internal IDurableTaskStepCommitStore CommitStore => _commitStore;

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

            (ProjectSdkState state, DurableTaskStreamHead head) = await ReadStateAsync(
                _commitStore, scope.TenantId, request.ProjectId, cancellationToken).ConfigureAwait(false);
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

            if (head.Version != request.ExpectedProjectVersion)
            {
                return await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false) ?? Conflict("stale_project_version");
            }

            ProjectSetupTaskBinding binding = new(target, request.Setup, caller.CredentialKind, request.MetadataClassification,
                ProjectSetupReadRequest.HashMetadataReference(state.DomainState.SetupMetadata));
            DurableTaskPrivateIntent privateIntent = new(
                JsonSerializer.Serialize(binding, JsonSerializerOptions.Web),
                _maxPrivateIntentBytes);
            try
            {
                privateIntent.Validate();
            }
            catch (ArgumentException)
            {
                return Invalid();
            }

            ActorAuthorityStatus references = await CheckReferencesAsync(_authority, state, binding, cancellationToken).ConfigureAwait(false);
            if (references != ActorAuthorityStatus.Allowed)
            {
                return await FindRetryAsync(caller, scope, request, cancellationToken).ConfigureAwait(false)
                    ?? (references == ActorAuthorityStatus.Unavailable ? Unavailable() : Invalid());
            }

            // EventStore persists the admission CAS and bounded private workflow intent atomically in one row.
            string digest = BindingDigest(binding);
            ActorAuthorityStatus lastAuthority = ActorAuthorityStatus.Denied;
            bool versionChanged = false;
            ActorAuthorityStatus lastReferences = ActorAuthorityStatus.Allowed;
            DurableTaskAdmission admission = new(
                _store,
                _storeName,
                new ProjectSetupAdmissionAuthorizer(async (candidate, hash, ct) =>
                {
                    if (candidate != scope || hash != digest)
                    {
                        return false;
                    }

                    (ProjectSdkState currentState, DurableTaskStreamHead currentHead) = await ReadStateAsync(
                        _commitStore, target.TenantId, target.ProjectId, ct).ConfigureAwait(false);
                    if (currentHead.Version == target.ExpectedProjectVersion)
                    {
                        lastReferences = MetadataMatches(currentState, binding)
                            ? await CheckReferencesAsync(_authority, currentState, binding, ct).ConfigureAwait(false)
                            : ActorAuthorityStatus.Denied;
                    }

                    lastAuthority = await _authority.CheckAdmissionAsync(caller, target, ct).ConfigureAwait(false);
                    DurableTaskStreamHead latestHead = await _commitStore
                        .ReadHeadAsync(TargetFor(target.TenantId, target.ProjectId), ct)
                        .ConfigureAwait(false);
                    versionChanged = latestHead.Version != target.ExpectedProjectVersion
                        || currentHead.Version != target.ExpectedProjectVersion;
                    return !versionChanged
                        && lastAuthority == ActorAuthorityStatus.Allowed
                        && lastReferences == ActorAuthorityStatus.Allowed;
                }),
                _clock);
            DurableTaskAdmissionResult result = await admission
                .AdmitAsync(scope, digest, privateIntent, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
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
            DurableTaskLease? lease = await _commitStore
                .TakeOverWithBatchRecoveryAsync(_execution, taskId, cancellationToken)
                .ConfigureAwait(false);
            DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
                .ResolveWorkerSnapshotAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is null)
            {
                return (Denied(), null);
            }

            if (snapshot.Progress.IsTerminal || snapshot.Progress.NeedsAttention)
            {
                return (Result(snapshot), null);
            }

            ProjectSetupTaskBinding? binding = DeserializeBinding(
                snapshot.PrivateIntent,
                snapshot.Task.Scope,
                snapshot.Task.RequestSha256);
            if (binding is null)
            {
                return (Unavailable(), confirmation?.Outcome);
            }

            if (lease is not null)
            {
                ProjectSetupCommitEffect commit = new(
                    _commitStore,
                    _trustedTasks,
                    _aggregate,
                    _authority,
                    binding,
                    lease.Owner,
                    _clock,
                    _afterAppend);
                long committedVersion = binding.Target.ExpectedProjectVersion + 1;
                string? appendReceipt = await _execution
                    .RunIrreversibleStepAsync(lease, 1, commit, cancellationToken)
                    .ConfigureAwait(false);
                if (appendReceipt is not null)
                {
                    confirmation = new(_read, binding, _trustedTasks, lease.Owner, _authority, _clock);
                    string? receipt = await _execution
                        .RunStepAsync(lease, 2, confirmation, cancellationToken)
                        .ConfigureAwait(false);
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
            // step outcome before resubmitting. Never pass a raw dependency exception to the scheduler.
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
    /// <param name="caller">The verified original actor polling task status.</param>
    /// <param name="taskId">The committed task identifier.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The safe task status result, omitting all private Setup intent.</returns>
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
            DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
                .ResolveWorkerSnapshotAsync(taskId, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is null
                || caller.TenantId != snapshot.Task.Scope.TenantId
                || caller.OriginalActorId != snapshot.Task.Scope.ActorId
                || DeserializeBinding(snapshot.PrivateIntent, snapshot.Task.Scope, snapshot.Task.RequestSha256) is not { } binding)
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

    /// <summary>Reads the persisted public outcome and safe receipts for the isolated worker and qualification harness.</summary>
    /// <param name="taskId">The task identity.</param>
    /// <param name="cancellationToken">The caller cancellation token.</param>
    /// <returns>The committed public task snapshot (omitting private intent), if present in this workflow.</returns>
    public Task<DurableTaskSnapshot?> ReadTrustedStatusAsync(string taskId, CancellationToken cancellationToken = default)
        => _trustedTasks.GetStatusAsync(taskId, cancellationToken);

    /// <summary>Builds the canonical EventStore aggregate target for a Project stream.</summary>
    internal static DurableTaskAggregateTarget TargetFor(string tenantId, string projectId)
        => new(tenantId, ProjectSdkAggregate.DomainName, projectId);

    /// <summary>Rehydrates the authoritative Project stream from EventStore's bounded O(1) step commit store.</summary>
    internal static async Task<(ProjectSdkState State, DurableTaskStreamHead Head)> ReadStateAsync(
        IDurableTaskStepCommitStore commitStore, string tenantId, string projectId, CancellationToken cancellationToken)
    {
        DurableTaskAggregateTarget target = TargetFor(tenantId, projectId);
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(target, cancellationToken).ConfigureAwait(false);
        if (head.Version == 0)
        {
            return (new ProjectSdkState(), head);
        }

        IReadOnlyList<DurableTaskStoredEvent> events = await commitStore
            .ReadEventsAsync(target, 1, head.Version, cancellationToken)
            .ConfigureAwait(false);
        return (FoldEvents(head, events), head);
    }

    /// <summary>Folds the exact persisted event range used for optimistic Setup validation and commit.</summary>
    internal static ProjectSdkState FoldEvents(DurableTaskStreamHead head, IReadOnlyList<DurableTaskStoredEvent> events)
    {
        ProjectSdkState state = new();
        foreach (DurableTaskStoredEvent item in events)
        {
            if (item.SequenceNumber != state.Version + 1
                || !string.Equals(item.TenantId, head.TenantId, StringComparison.Ordinal)
                || !string.Equals(item.Domain, head.Domain, StringComparison.Ordinal)
                || !string.Equals(item.AggregateId, head.AggregateId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Setup stream event does not match its stored position.");
            }

            IEventPayload payload = ReadModelBackedEventStore.DeserializeEvent(item.EventTypeName, item.Payload);
            FolderFirstProjectCreationWorkflow.ApplyProjectSdkEvent(state, payload);
        }

        return state.Version == head.Version
            ? state
            : throw new InvalidOperationException("Setup stream version does not match its contents.");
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

    /// <summary>Deserializes and validates the committed private Setup intent bound to a Durable Task scope and digest.</summary>
    internal static ProjectSetupTaskBinding? DeserializeBinding(string? privateIntent, DurableTaskScope scope, string digest)
    {
        if (string.IsNullOrWhiteSpace(privateIntent))
        {
            return null;
        }

        try
        {
            ProjectSetupTaskBinding? binding = JsonSerializer.Deserialize<ProjectSetupTaskBinding>(privateIntent, JsonSerializerOptions.Web);
            return binding is { MetadataReferenceSha256.Length: 64 }
                && binding.Target.TenantId == scope.TenantId
                && binding.Target.OriginalActorId == scope.ActorId
                && BindingDigest(binding) == digest
                    ? binding
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<ProjectSetupTaskResult?> FindRetryAsync(
        VerifiedProjectSetupCaller caller, DurableTaskScope scope, ProjectSetupUpdateRequest input,
        CancellationToken cancellationToken)
    {
        DurableTaskWorkerSnapshot? existing = await _trustedTasks
            .ResolveWorkerSnapshotByScopeAsync(scope, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return null;
        }

        if (existing.Task.Scope != scope
            || DeserializeBinding(existing.PrivateIntent, scope, existing.Task.RequestSha256) is not { } original)
        {
            return Unavailable();
        }

        ActorAuthorityStatus authority = await _authority.CheckAdmissionAsync(caller, original.Target, cancellationToken)
            .ConfigureAwait(false);
        if (authority != ActorAuthorityStatus.Allowed)
        {
            return authority == ActorAuthorityStatus.Unavailable ? Unavailable() : Denied();
        }

        return original.Target.ProjectId == input.ProjectId
            && original.Target.ExpectedProjectVersion == input.ExpectedProjectVersion
            && original.MetadataClassification == input.MetadataClassification
            && ProjectCommandValidator.SetupValuesEqual(original.Setup, input.Setup)
                ? await ResultAsync(existing.Task.TaskId, cancellationToken).ConfigureAwait(false)
                : Conflict();
    }

    private async ValueTask<ProjectSetupTaskBinding?> ReadBindingAsync(
        DurableTaskScope scope, string digest, CancellationToken cancellationToken)
    {
        if (scope.Operation != AdmissionOperation)
        {
            return null;
        }

        DurableTaskWorkerSnapshot? snapshot = await _trustedTasks
            .ResolveWorkerSnapshotByScopeAsync(scope, cancellationToken)
            .ConfigureAwait(false);
        return snapshot is not null
            && snapshot.Task.Scope == scope
            && snapshot.Task.RequestSha256 == digest
                ? DeserializeBinding(snapshot.PrivateIntent, scope, digest)
                : null;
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
            ? Result(snapshot.Task, snapshot.Progress)
            : Unavailable();

    private static ProjectSetupTaskResult Result(DurableTaskWorkerSnapshot snapshot)
        => Result(snapshot.Task, snapshot.Progress);

    private static ProjectSetupTaskResult Result(CommittedDurableTaskAdmission task, DurableTaskProgress progress)
        => new(progress.Status == DurableTaskStatus.Succeeded ? 200 : 202, task.TaskId,
            progress.Status, progress.Status switch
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

    private static string BindingDigest(ProjectSetupTaskBinding binding) => Digest(binding);

    private static string Digest<T>(T value)
        => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web)));

    private static bool IsDependencyFailure(Exception exception, CancellationToken cancellationToken)
        => exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;

    private static ProjectSetupTaskResult Invalid() => new(400, ReasonCode: "invalid_setup");

    private static ProjectSetupTaskResult Denied() => new(404, ReasonCode: "setup_unavailable");

    private static ProjectSetupTaskResult Conflict(string code = "idempotency_conflict") => new(409, ReasonCode: code);

    private static ProjectSetupTaskResult Unavailable() => new(503, ReasonCode: "dependency_unavailable");
}
#endif
