# ADR: Durable Task commit boundary — AD-12 forward-recovery saga without cross-service 2PC

- Status: Accepted
- Date: 2026-12-26
- Scope: Epic 7 durable workflows (Stories 7.2–7.15), `Hexalith.EventStore` capability contract, Platform `story-7-2-platform-handoff` completion-read status, and sibling-owner pre-commit authorization boundaries
- Governs: AD-4, AD-9, AD-12, AD-14, AD-15, AD-20 in [ARCHITECTURE-SPINE.md](../../_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md)
- Related ADRs: [identifier-boundary.md](identifier-boundary.md), [memories-link-target.md](memories-link-target.md)

## Context

`Hexalith.Projects` coordinates durable Project mutations across independent bounded contexts: `Hexalith.EventStore` (technical module owning persistence, aggregate streams, and Durable Tasks) and sibling business modules (`Hexalith.Folders`, `Hexalith.Conversations`, `Hexalith.Memories`, and `Hexalith.Tenants`).

The Projects Architecture Spine establishes two non-negotiable architectural boundaries:

- **AD-9** assigns generic durable execution (task admission, leases, checkpoints, receipts, cancellation, recovery, and transition integrity) to `Hexalith.EventStore` while keeping workflow meaning and domain guards in `Hexalith.Projects`.
- **AD-12** mandates that every cross-context mutation runs as an **orchestrated forward-recovery saga** with deterministic `{taskId}/step/{number}` idempotency keys, expected-version Project commands, and fresh original-actor rechecks before commit — explicitly preventing distributed-transaction assumptions.

During Story 7.2 governed qualification preflight ([7.2-governed-qualification-preflight.md](../../_bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md)) and sibling handoff notes ([projects-story-7.2-conversation-authorization.md](../../references/Hexalith.Conversations/docs/implementation/projects-story-7.2-conversation-authorization.md)), requirements drifted toward demanding a cross-service serializable compare-and-swap (2PC-equivalent) spanning `EventStore`, `Folders`, `Conversations`, and `Tenants` in one atomic append boundary. No Hexalith technical or business module provides cross-service distributed transactions, and requiring one contradicts AD-12 and blocks all of Stories 7.2–7.15 on an unattainable multi-owner commit protocol.

Separately, Platform's runner handoff ([runner-handoff.txt](../../references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/runner-handoff.txt) and [platform-owner-decision.json](../../references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/platform-owner-decision.json)) predated commit `3fce28a9` (`3fce28a9ff02c60398fa61ae18b4a4e531857d6b`), which already delivered Projects' internal `completionRead` contract, and `ProjectConversationMembershipDirectory.IsCurrentMemberAsync` did not yet enforce active `"Open"` lifecycle state on the Projects consumer side.

This ADR reconciles the Epic 7 Durable Task commit boundary back to AD-12, defines the exact minimal three-primitive `Hexalith.EventStore` contract needed across Stories 7.2–7.15, records the landed Projects `completionRead` deliverable, and specifies the binding `Allowed | Denied | Unavailable` sibling-owner authorization contract.

## Decision

### 1. Binding two-part commit boundary (AD-12 reconciliation)

Every Epic 7 durable workflow that coordinates a Projects aggregate mutation with sibling owners (`Folders`, `Conversations`, `Memories`, `Tenants`) operates across a **two-part boundary** with **no cross-service two-phase commit (2PC)** and **no cross-bounded-context serializable compare-and-swap**:

1. **Single-owner atomic boundary inside `Hexalith.EventStore`:**
   - Durable Task admission, optional Confirmation Artifact consumption (AD-5, AD-13), and bounded private workflow intent persist atomically in one `DurableTaskAdmissionState` compare-and-swap (CAS) boundary.
   - Each Project aggregate commit executes inside `Hexalith.EventStore` as a task-fenced, lease-expiry-checked, expected-version write keyed by `{taskId}/step/{number}`, with authoritative step-outcome reconciliation (`Committed | Absent | Rejected | Unresolved`).
2. **Fresh original-actor rechecks at sibling owners (no shared transaction):**
   - Projects rechecks current original-actor authority at each required sibling owner at **admission** and **immediately before** the irreversible Project commit step.
   - Sibling owners do not participate in an EventStore write transaction. Strict post-commit ACL revocation, Folder changes, or Conversation reassignment/archival are enforced by read-time authorization (AD-14, AD-20) and authorized reconciliation (AD-4).

```mermaid
flowchart LR
    Admit["1. Admission<br/>Fresh original-actor checks at sibling owners"] --> AdmissionCas["2. EventStore Admission CAS<br/>Task + bounded private intent + optional confirmation"]
    AdmissionCas --> PreCommit["3. Pre-commit rechecks<br/>Fresh original-actor Allowed / Denied / Unavailable<br/>at Folders, Conversations, Tenants"]
    PreCommit -->|Allowed| FencedCommit["4. EventStore Fenced Commit<br/>{taskId}/step/{number} + live lease + expectedVersion"]
    PreCommit -->|Denied| Rejected["Terminal Rejected<br/>No Project event committed"]
    PreCommit -->|Unavailable| Waiting["WaitingForDependency<br/>No commit; bounded retry"]
    FencedCommit --> ConfirmRead["5. Completion read<br/>Authorized exact expectedVersion + 1 read + step-2 receipt"]
    ConfirmRead --> Succeeded["Terminal Succeeded"]
```

### 2. Minimal `Hexalith.EventStore` capability contract (Stories 7.2–7.15)

To unblock Stories 7.2–7.15 without domain-local task engines or read-model stream rewrites, `Hexalith.EventStore` (implemented in the `Hexalith.EventStore` repository, never duplicated in `Hexalith.Projects`) supplies **exactly three reusable primitives** extending the existing `Hexalith.EventStore.DomainService.DurableTasks` types (`DurableTaskAdmission`, `DurableTaskAdmissionState`, `CommittedDurableTaskAdmission`, `DurableTaskExecution`, `DurableTaskExecutionState`, `DurableTaskLease`, `DurableTaskStepBinding`, `DurableTaskStepLookupExtensions`, `DurableTaskEffectStep`, `IDurableTaskEffect`, and `DurableTaskEffectLookup`):

1. **Atomic bounded private workflow intent on the `DurableTaskAdmissionState` CAS boundary**
   - Persist a bounded, serialized private workflow intent alongside `CommittedDurableTaskAdmission` (and optional `DurableTaskConfirmationState`) in the same `DurableTaskAdmissionState` CAS write performed by `DurableTaskAdmission.AdmitAsync`.
   - Enforce a concrete owner-specified byte limit before write and preserve the private intent untouched across all subsequent `DurableTaskAdmission.UpdateExecutionAsync` lease and progress transitions.
   - Expose the private intent **only** to trusted worker recovery and authenticated internal step lookup (`DurableTaskAdmission.ResolveStepAsync` / `DurableTaskStepLookupExtensions.StepLookupPath`); **never** include it in public status (`GetStatusAsync`), progress (`GetProgressAsync`), cancellation, or conflict (`DurableTaskAdmissionOutcome.Conflict`) responses.
   - Replaces the test-only `ProjectSetupTaskStore` JSON-injection workaround in `tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupTaskStore.cs`.

2. **Lease-expiry enforcement at step lookup and execution**
   - Enforce `ExpiresAt > now` alongside `Fence == fence`, `Receipt is null`, and `DurableTaskExecutionState.IsLeased(Status)` in `DurableTaskStepBinding.AcceptsExecution` (or its authoritative clock-aware equivalent evaluated during `DurableTaskAdmission.ResolveStepAsync` and `/internal/durable-tasks/v1/steps/lookup`) and at step execution.
   - An expired worker lease must fail execution checks immediately upon expiry — even **before** a replacement worker acquires a higher `Fence` generation — closing the pre-takeover acceptance gap documented on the current `DurableTaskStepBinding.AcceptsExecution(long fence)`.

3. **Bounded step-keyed expected-version command submission and authoritative outcome lookup**
   - Provide an EventStore-owned command submission and lookup seam keyed by canonical `{taskId}/step/{number}` (`DurableTaskEffectStep.KeyFor`) that binds the active task fence, lease expiry, and aggregate expected version directly at the authoritative EventStore aggregate append boundary (extending beyond `FencedCommandEnvelope`'s current command-idempotency-only `IdempotencyExecutionContext`, without misusing `IReadModelBatchStore`).
   - Authoritative lookup for `{taskId}/step/{number}` must distinguish all four `DurableTaskEffectLookup` states:
     - `Committed` — the step committed at the expected version and returns its durable receipt/version metadata.
     - `Absent` — no event or refusal exists for `{taskId}/step/{number}`, so execution may proceed once.
     - `Rejected` — the step was authoritatively refused without applying an aggregate event (for example, expected-version mismatch or domain rejection), and subsequent late calls for that step key cannot commit.
     - `Unresolved` — ambiguous or partial state that fences automatic execution into `NeedsAttention` for reconciliation.
   - Commit and lookup must remain O(1) / bounded per step and must **never** rewrite the full aggregate event stream as a single read-model batch (replacing the isolated `ProjectSetupCommitFence` / `ProjectSetupCommitEffect` read-model stream-rewrite fixture in `tests/Hexalith.Projects.SdkWriter/Workflow/`).

### 3. Projects `completionRead` deliverable status for Platform handoff

Platform's `story-7-2-platform-handoff` ([platform-owner-decision.json](../../references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/platform-owner-decision.json) and [runner-handoff.txt](../../references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/runner-handoff.txt)) requested Projects' `completionRead` contract (`verifiedTaskPrincipal`, `tenantBinding`, `expectedSetupMetadata`, `metadataClassificationDisposition`, `exactVersionAndValues`, and `durableReceipt`).

**That Projects deliverable is already landed at commit `3fce28a9`** (`3fce28a9ff02c60398fa61ae18b4a4e531857d6b`, recorded in [spec-setup-completion-read.md](../../_bmad-output/implementation-artifacts/spec-setup-completion-read.md)):

- **Internal read seam:** `ProjectReadQueryExecutor.GetSetupConfirmationAsync` in [ProjectReadQueryExecutor.cs](../../src/Hexalith.Projects.Server/Queries/ProjectReadQueryExecutor.cs) and its private contract types in `src/Hexalith.Projects/SetupCompletion/` (`ProjectSetupReadScope`, `ProjectSetupReadRequest`, `ProjectSetupReadResult`, and `ProjectSetupReadOutcome`). It is internal-only and does not add a public route, query flag, or `GetProjectResponse` expansion.
- **Task-scoped original-actor authorization without HTTP identity:** `GetSetupConfirmationAsync` takes a `ProjectSetupReadRequest` carrying `ProjectSetupReadScope(TenantId, OriginalActorId, ProjectId, FolderId, ExpectedProjectVersion, TaskId, StepKey, Fence, RequestSha256)` and invokes the supplied `authorize` callback before and after reading persisted state — without constructing an HTTP `ClaimsPrincipal` or accepting caller bearer tokens.
- **Exact `expectedVersion + 1` and stability checks:** Requires `EvidenceFreshnessState.Current`, valid observation, exact `TenantId`, `ProjectId`, and incumbent `FolderId`, `StepKey == "{taskId}/step/2"`, `Fence > 0`, ETag stability across the read, and exact `expectedVersion + 1` on both `ProjectReadModel.Sequence` and `ProjectDetailItem.Sequence`. Any head greater than `expectedVersion + 1` returns `ProjectSetupReadOutcome.LaterVersion` (even when Setup values are identical).
- **Normalized Setup, typed `ReferencePolicy`, and `SetupMetadata` digest matching:** Compares normalized `ProjectSetup` fields (`SetupMismatch`) and ordered typed `ReferencePolicy` (`ReferencePolicyMismatch`) via `ProjectCommandValidator.SetupValuesEqual`, and compares `ProjectSetupReadRequest.HashMetadataReference(detail.SetupMetadata)` against `request.MetadataReferenceSha256` (`MetadataMismatch`), using a distinct JSON-encoded SHA-256 hash for `null`.
- **`MetadataClassification` disposition ruling:** `MetadataClassification` is **admission-validation and private request-digest input only**. It is **not** projected onto `ProjectDetailItem` or `GetProjectResponse` and is **not** a receipt field.
- **Content-free fenced step-2 receipt:** `ProjectSetupConfirmReadEffect` persists the content-free receipt `setup-read-confirmed:v<version>:f<fence>` under task CAS before any terminal `Succeeded` write; every non-`Confirmed` outcome (`Unavailable`, `Denied`, `Stale`, `WrongScope`, `LaterVersion`, `SetupMismatch`, `ReferencePolicyMismatch`, `MetadataMismatch`) withholds the receipt and never turns an irreversible append into a task rejection.

### 4. Sibling-owner pre-commit authorization boundary (`Allowed | Denied | Unavailable`)

For Story 7.2 and later Epic 7 writes that depend on sibling-owned resources, every sibling pre-commit recheck evaluates the **committed original actor** (rehydrated from committed task admission / step lookup — never workload-only identity or cached interactive bearer tokens) at **admission** and **immediately before the irreversible Project commit step**, returning a strict tri-state outcome:

| Outcome | Required workflow behavior |
| --- | --- |
| `Allowed` | Current owner authorization succeeded for the exact Tenant, original actor, and target resource. Proceed to admission or the EventStore fenced commit step. |
| `Denied` | Confirmed owner refusal (missing/revoked permission, moved/unlinked/inactive target, cross-Tenant mismatch, or advisory-only evidence). At admission, create no visible task. Before the irreversible Project commit step, apply no Project event and terminate the task as **`Rejected`** (following AD-4/AD-8 release or `NeedsAttention` if an uncommitted AD-35 claim or pre-activation Folder already exists). |
| `Unavailable` | Owner service unreachable, timeout, stale/rebuilding projection, or unavailable delegated credentials. Never commit and never treat unavailability as denial. At admission, refuse without creating a task (`503` per AD-19). During execution, transition the task to **`WaitingForDependency`** with no commit and retry within the bounded dependency budget (entering `NeedsAttention` only when the budget is exhausted per AD-4). |

#### Owner-specific contracts

- **Folders (`manage_folder_access` on the incumbent Folder):**
  - Requires current same-Tenant `manage_folder_access` authorization for the original actor on the exact incumbent Project Folder bound at `expectedProjectVersion`.
  - Folder read/metadata permission, coarse role inference, workload-only credentials, or a historical creation/provisioning receipt never satisfy this check.
- **Conversations (`NativeMembershipOnly` active `Open` membership per named Conversation):**
  - Required for every distinct named Conversation referenced in the normalized Setup policy (`Include`, `Exclude`, `Required`) or targeted by a Conversation-bound write.
  - Uses the owner's bounded `NativeMembershipOnly` read (`ReadPurpose == "native-project-membership"`) requiring `Current` outer and detail freshness, exact `TenantId`, `ConversationId`, and native `ProjectId` match, and exact ordinal `Details.LifecycleState == "Open"`.
  - Advisory pointers, hydration labels, stale/rebuilding projections, unassigned Conversations, and non-`Open` lifecycle states (`null`, empty, whitespace, `"Initializing"`, `"Archived"`, `"Closed"`, `"Deleted"`, or non-exact casing) fail closed. Projects enforces this fail-closed rule directly on both transport paths in `ProjectConversationMembershipDirectory.IsCurrentMemberAsync`.

#### Strictly post-commit revocation

If a Folder `manage_folder_access` grant is revoked or a named Conversation is moved, unlinked, archived, or closed **after** the Project event linearizes in `Hexalith.EventStore`, the committed Project event is **not** retroactively rolled back:

- **Read-time authorization (AD-14, AD-20):** Subsequent reads, context assembly, Conversation-start Setup, and completion reads re-verify current Folder and Conversation authority and immediately deny or withhold unauthorized access.
- **Reconciliation (AD-4):** Any task that pauses in `NeedsAttention` rechecks the original actor's current authority before resuming; confirmed denial transitions the task directly to terminal `Rejected` with no further owner mutation.

## Non-goals and governance boundaries

This ADR records the architectural boundary and capability contract only. It explicitly does **not**:

- Claim governed Story 7.2 qualification or enroll `durable-story-7-2` in `module/hexalith.module-manifest.v2.json`.
- Advance any v7 board or ticket status (`7.2`, `7.16`, `7.17`, `8.11`) or modify `6.1-P0` handoff records.
- Modify deployed `/api/v1/projects` routes, `openapi/hexalith.projects.v1.yaml`, `Hexalith.Projects.Contracts`, `production-authority.yaml`, `tools/planning/validate_production_authority.py`, or any root `references/` submodule gitlink.
- Implement `Hexalith.EventStore`, `Hexalith.Folders`, `Hexalith.Conversations`, `Hexalith.Platform`, or `Hexalith.Builds` changes; each upstream change follows AD-6 repository-local ownership and verification.

## Consequences

- **Unblocks Epic 7 without impossible 2PC requirements:** `Hexalith.EventStore` has a bounded, reusable three-primitive specification (`DurableTaskAdmissionState` private intent, lease-expiry check on step binding/lookup, and bounded `{taskId}/step/{number}` expected-version submit/lookup) that serves Stories 7.2–7.15 uniformly.
- **Eliminates duplicate work on Projects' completion read:** Platform and qualification owners can consume the landed `ProjectReadQueryExecutor.GetSetupConfirmationAsync` seam and `MetadataClassification` ruling from commit `3fce28a9` directly rather than re-specifying it.
- **Defense-in-depth on Conversations membership:** Hardening `ProjectConversationMembershipDirectory.IsCurrentMemberAsync` to require exact ordinal `Details.LifecycleState == "Open"` prevents stale or non-active Conversation responses from being accepted as active native membership across both delegated and direct transports.
- **Explicit residual race window accepted per AD-12:** A sibling ACL revocation that commits strictly concurrently with or after the EventStore append is bounded by the immediate pre-commit recheck and enforced thereafter by read-time authorization (AD-14, AD-20) and reconciliation (AD-4).
