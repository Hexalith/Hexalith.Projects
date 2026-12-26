---
id: 2
type: story
title: "Update Project Setup idempotently"
parent: epic-users-complete-durable-project-decisions-and-recover-them
covers: [R2, R18]
invariants: [C1, C2, C3, C4]
context:
  - docs/adr/durable-task-commit-boundary.md
  - _bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md
  - _bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md
  - _bmad-output/implementation-artifacts/evidence/epic7/7.2-isolated-owner-decision.md
  - _bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md
  - _bmad-output/implementation-artifacts/spec-setup-completion-read.md
  - docs/payload-taxonomy.md
  - docs/event-catalog.md
after: []
refined: true
hitl: false
risk: high
---

# Update Project Setup idempotently

## Description

An authorized Project User (holding Folder manage authority) or a scoped Service/Workflow Caller updates a Project's durable Setup through an idempotent, task-only Durable Task — requiring no Preview, Confirmation Artifact, or Selection Evidence — and observes `Succeeded` only after the authorized read model confirms the exact committed version and normalized values.

**Commit boundary (AD-12):** Setup runs as a two-part forward-recovery saga with no cross-service two-phase commit: single-owner atomic admission and task-fenced expected-version commit inside `Hexalith.EventStore`, paired with fresh original-actor `Allowed | Denied | Unavailable` checks at `Hexalith.Folders` (incumbent Folder manage) and `Hexalith.Conversations` (active `Open` native membership for each named Conversation) at admission and immediately before commit.

**Current delivery state:** The isolated SDK-writer slice (`bf0b53bd`), the internal completion-read contract (`3fce28a9`), and active `Open` Conversations membership enforcement (`8181f13c`) are already landed in Projects. Governed qualification awaits `Hexalith.EventStore`'s three minimal Durable Task primitives, task-backed sibling delegation in Folders and Conversations, and Platform/Builds runner enrollment (`durable-story-7-2`) with matching G-6 closure.

## Requirements

- **R2-01 (R2) — Task-only admission with private intent:** WHEN a Project User or scoped Service/Workflow Caller with current same-Tenant Folder manage submits a valid Setup update without Preview or Confirmation Artifact, Projects admission shall atomically persist one Durable Task binding the bounded private Setup intent, target Project/Folder, expected version, and admitting credential kind (`interactive` or `delegated`).
- **R2-02 (R2) — Shared Setup and policy validation:** IF a Setup request contains unknown or duplicate fields, secret-shaped content, unrestricted paths, foreign payloads, invalid supplied `MetadataClassification`, or references outside the Project's existing Context References (including non-`Open` or non-native Conversations), THEN Projects admission shall refuse the request with a safe `400` validation code without admitting a task.
- **R2-03 (R2) — Role and Folder manage enforcement at admission:** IF the original actor holds Folder read without manage, acts in a Tenant Operator or Tenant Project Administrator role, acts across Tenants, or presents workload-only identity, THEN Projects admission shall return a nondisclosing `404` denial without admitting a task.
- **R2-04 (R2, R18) — Scoped idempotent retry:** WHEN an authorized caller retries an equivalent normalized Setup update under the same `(Tenant, actor, operation, key)` scope (including after the commit advances `projectVersion`), Projects admission shall return the original task identity without creating a second task.
- **R2-05 (R2, R18) — Changed-intent conflict:** IF a caller reuses an existing `(Tenant, actor, operation, key)` scope with a different target Project, expected version, `MetadataClassification`, or normalized Setup intent, THEN Projects admission shall return a nondisclosing `409` conflict omitting the original task identity and status.
- **R2-06 (R2) — Stale version refusal at admission:** IF a new Setup request names an `expectedProjectVersion` that differs from the current Project stream version, THEN Projects admission shall return a safe `409` conflict without admitting a task.
- **R2-07 (R2) — Private intent confidentiality on public task reads:** WHEN a caller reads public task status, progress, or cancellation responses, EventStore shall omit the private Setup intent from the response.
- **R2-08 (R2) — Pre-commit sibling denial:** IF a fresh original-actor check immediately before the irreversible Project commit returns `Denied` from Folders (incumbent Folder manage), Conversations (active `Open` native membership for any named Conversation), or Tenants (current Tenant membership), THEN the Setup workflow shall transition the task to terminal `Rejected` without appending a Project event.
- **R2-09 (R2) — Admission dependency unavailability:** IF Folders, Conversations, or Tenants authority returns `Unavailable` at admission, THEN Projects admission shall return `503` with bounded retry guidance without creating a task.
- **R2-10 (R2) — Pre-commit dependency unavailability:** IF Folders, Conversations, or Tenants authority returns `Unavailable` immediately before commit during worker execution, THEN the Setup workflow shall transition the task to `WaitingForDependency` without appending a Project event.
- **R2-11 (R2) — Fenced single-effect commit:** WHEN an active worker executes step 1 under an unexpired lease (`ExpiresAt > now`) and current fence, EventStore shall commit at most one additive, serialization-tolerant `ProjectSetupUpdated` event at `expectedProjectVersion + 1` keyed by `{taskId}/step/1`.
- **R2-12 (R2) — Post-admission competing version refusal:** IF the Project stream version has advanced past `expectedProjectVersion` when step 1 executes, THEN EventStore shall record an authoritative `Rejected` step outcome without appending a Setup event so the Setup workflow terminates `Rejected` with a retryable conflict code and no automatic retry.
- **R2-13 (R2) — Lost-reply and takeover reconciliation:** WHEN a replacement worker recovers step 1 after a lost reply or host/store restart, EventStore step lookup shall reconcile `{taskId}/step/1` through authoritative outcome states (`Committed | Absent | Rejected | Unresolved`) before any resubmission.
- **R2-14 (R2) — Lease-expiry and stale-fence refusal:** IF a stalled worker resumes after lease expiry (before or after takeover) or presents a superseded fence, THEN EventStore step lookup and fenced commit shall refuse execution without appending an event or advancing task state.
- **R2-15 (R2) — Exact-version authorized read confirmation:** WHEN step 1 is committed and the internal completion read confirms current original-actor authority, exact `expectedProjectVersion + 1`, matching normalized `ProjectSetup` and ordered typed `ReferencePolicy`, and unchanged `SetupMetadata` digest, the Setup workflow shall persist a content-free fenced step-2 receipt prior to transitioning the task to terminal `Succeeded`.
- **R2-16 (R2) — Withhold success on lag, mismatch, or advanced head:** IF the internal completion read returns `Unavailable`, `Denied`, `Stale`, `WrongScope`, `LaterVersion` (including identical Setup values), `SetupMismatch`, `ReferencePolicyMismatch`, or `MetadataMismatch`, THEN the Setup workflow shall withhold the step-2 receipt without reporting `Succeeded` or converting the committed append into `Rejected`.
- **R2-17 (R2) — Admitted snapshot immutability:** WHEN a Setup update commits a new `projectVersion`, Projects context assembly shall leave already-admitted Conversation-start and context snapshots unchanged.
- **R2-18 (R2) — Deferred policy application on next start or refresh:** WHEN an authorized caller next starts a Conversation or invokes read-only context refresh after a Setup update commits, Projects context assembly shall apply the updated policy with a safe reason code.
- **R2-19 (R2) — Safe-metadata mutation audit:** WHEN a Setup update commits, Projects audit projection shall record one metadata-only mutation audit fact carrying the original admitting credential kind (`interactive` or `delegated`) with zero Setup text, `MetadataClassification`, credentials, or foreign payloads.
- **R2-20 (R18) — Nonterminal task and idempotency retention:** WHILE a Setup Durable Task is nonterminal, EventStore shall retain the task and its scoped idempotency record without expiration.
- **R2-21 (R18) — Terminal task and idempotency retention:** WHEN a Setup Durable Task reaches a terminal state, EventStore shall retain the terminal result and its scoped idempotency record for at least 30 days or the result's lifetime, whichever is longer.

## Invariants & Boundaries

- Binding invariants: `C1` (Tenant/actor/owner-authority binding), `C2` (one authorized Folder, Durable Task and read-model-confirmed completion truth), `C3` (additive events, metadata-only observability, preserved approval boundaries), `C4` (production-authority Epics 6–8 and v7/authority-guard separation)
- Must not change:
  - Do not require Preview, Confirmation Artifact, or Selection Evidence for Setup updates.
  - Do not project `MetadataClassification` onto `ProjectDetailItem`, `GetProjectResponse`, or step receipts (admission-validation and private request-digest input only).
  - Do not add public routes, query flags, or `GetProjectResponse` expansions for the internal completion read.
  - Do not demand cross-service 2PC or cross-owner serializable CAS across `EventStore`, `Folders`, `Conversations`, and `Tenants`.
  - Do not enable deployed `/api/v1/projects` SDK-writer routing or change single-writer cutover ownership (Story 7.17), `production-authority.yaml`, `validate_production_authority.py`, or `references/` submodule gitlinks.

## Verification

| Case / ID | Input / Condition | Expected Observable Output | Check Method |
| --- | --- | --- | --- |
| R2-01, R2-07, R2-11, R2-15, R2-19 | Authorized Project User or scoped Service/Workflow Caller submits valid Setup + typed `ReferencePolicy` | One Durable Task admitted (`202`), private intent absent from public status/progress/cancel, one `ProjectSetupUpdated` at `expectedProjectVersion + 1`, one Safe Metadata audit fact with original credential kind, step-2 receipt persisted before `Succeeded` | Persisted two-worker qualification suite (`durable-story-7-2` once enrolled; isolated `Story72SetupTwoReplicaTests` in interim) |
| R2-02, R2-03, R2-06 | Secret/path/invalid classification, unknown or non-`Open` Conversation reference, read-only Folder, Tenant-role caller, cross-Tenant caller, or stale version | Safe `400` / `404` / `409`, zero tasks admitted, zero events appended, zero rejected-value echo | Unit + persisted negative-control tests |
| R2-04, R2-05, R2-20, R2-21 | Concurrent same-key equivalent retry (before and after commit) vs. changed target/version/intent retry; active and terminal retention window | Equivalent retry returns original task identity; changed intent returns nondisclosing `409` without task ID or status; active task never expires and terminal record retained ≥ 30 days | Two-replica persisted idempotency, restart, and retention tests |
| R2-08, R2-09, R2-10 | Live Folder manage revocation, Conversation move/unlink/non-`Open`, Tenant membership removal, or temporary owner outage at admission or before commit | Admission outage returns `503` with zero task; pre-commit denial ends `Rejected` with zero append; pre-commit outage enters `WaitingForDependency` with zero append and recovers when current evidence returns | Two-replica pre-commit revocation and dependency-outage tests |
| R2-11, R2-12, R2-13, R2-14 | Independent competing Project version before step 1; lost append reply + worker/store restart; stalled worker resuming after lease expiry (before and after takeover) | Competing version refuses append and ends `Rejected` without retry; replacement worker reconciles via `{taskId}/step/1` with zero duplicate appends; expired or stale-fence worker cannot append or advance task | Two-replica version-race, lost-reply, lease-expiry, and takeover fencing tests |
| R2-15, R2-16 | Completion read lagging, denied, wrong scope, value/policy/metadata mismatch, or `expectedProjectVersion + 2` with identical values | Step-2 receipt withheld and `Succeeded` withheld; committed event remains intact; `Succeeded` only on exact `expectedProjectVersion + 1` match | Completion-read unit + two-replica persisted confirmation tests |
| R2-17, R2-18 | New Setup policy committed after an active Conversation-start/context snapshot was admitted | Admitted snapshot unchanged; next authorized start or refresh applies updated policy with safe reason code and suppresses unverified optional IDs | Context assembly + Conversation-start unit/integration tests |

Verify: Run the non-shipped `durable-story-7-2` G-4 qualification suite (once EventStore's three primitives, Folders/Conversations task-backed checks, and Platform/Builds enrollment land) — and in the interim verify the isolated Setup test lanes (`Story72SetupPolicyTests`, `ProjectConversationMembershipDirectoryTests`, and `Story72SetupTwoReplicaTests`) against two Dapr/Redis replicas with zero skipped cases and zero leaked containers.

## References

- parent — _bmad-output/initiative-projects/tickets/epic-users-complete-durable-project-decisions-and-recover-them/epic-users-complete-durable-project-decisions-and-recover-them.md, section Requirements
- architecture — docs/adr/durable-task-commit-boundary.md, sections 1–4
- architecture — _bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md, AD-4, AD-5, AD-9, AD-12, AD-14, AD-15, AD-16, AD-19, AD-20, AD-26, AD-31, AD-32, AD-33
- handoff — _bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md, section Reconciled Story 7.2 owner-handoff plan (2026-12-26)
- evidence — _bmad-output/implementation-artifacts/evidence/epic7/7.2-isolated-owner-decision.md
- evidence — _bmad-output/implementation-artifacts/spec-setup-completion-read.md
- evidence — _bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md
- contract — docs/payload-taxonomy.md, section Safe / reference-only fields (ALLOWED on the wire)
- contract — docs/event-catalog.md, section ProjectSetupUpdated
- traceability — _bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml, row fr-3

## Notes

- Risk (`high`): Setup updates mutate cross-Conversation context policy and rely on original-actor Folder/Conversations authorization plus exact-version read confirmation; a defect risks unauthorized policy writes, stale-worker double appends, or premature `Succeeded` status.
- Extra high-risk check beyond criteria: Independently inspect the persisted Project event stream, task admission/receipt records, audit timeline, and completion-read output after restart and takeover to confirm zero private Setup text, `MetadataClassification`, credentials, or foreign payloads appear in any receipt, log, or conflict response.
- Landed Projects deliverables: Isolated SDK writer signed off at `bf0b53bd`; internal completion read (`ProjectReadQueryExecutor.GetSetupConfirmationAsync` and `src/Hexalith.Projects/SetupCompletion/`) landed at `3fce28a9`; active ordinal `"Open"` Conversations lifecycle enforcement (`ProjectConversationMembershipDirectory.IsCurrentMemberAsync`) landed at `8181f13c`.
- Remaining Projects replacement scope once upstream seams land: Replace fixture-only `tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupTaskStore.cs`, `ProjectSetupCommitFence.cs`, and `ProjectSetupCommitEffect.cs` with `Hexalith.EventStore`'s three minimal Durable Task primitives, and add the non-shipped `tests/Hexalith.Projects.Story72.Qualification.Tests` suite for Platform's `durable-story-7-2` enrollment.
- Upstream governed prerequisites (tracked in the reconciled owner-handoff plan): (1) `Hexalith.EventStore` three minimal Durable Task primitives (critical path for Stories 7.2–7.15); (2) `Hexalith.Folders` task-backed original-actor `manage_folder_access` check on incumbent Folder; (3) `Hexalith.Conversations` task-backed original-actor delegation for `NativeMembershipOnly` active `"Open"` read; (4) `Hexalith.Platform` + `Hexalith.Builds` two-worker Setup composition, provider/deadline/size limits, and matching exact-source G-6 closure.
- Governance boundary: Story 7.2 remains in `backlog` under `tools/planning/validate_production_authority.py` until upstream seams land and an explicit owner scheduling decision authorizes entry (`--start-story 7.2`).
- Deferred follow-ups retained outside Story 7.2: Authorized advanced-head reconciliation (`BH-8`) routes to Story 7.15; governed task/denial/audit-history query qualification (`BH-10`, `BH-11`, `L1-BH-12`) routes to Story 8.1.
