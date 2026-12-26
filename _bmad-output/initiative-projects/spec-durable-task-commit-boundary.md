---
title: "Reconcile Epic 7 Durable Task commit boundary with AD-12 and harden native Conversation membership check"
source: "User selection of Track 1 (unblock shared Epic 7 spine without cross-service 2PC)"
references:
  - "_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md"
  - "_bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md"
  - "_bmad-output/implementation-artifacts/spec-setup-completion-read.md"
  - "docs/adr/identifier-boundary.md"
  - "references/Hexalith.Conversations/docs/implementation/projects-story-7.2-conversation-authorization.md"
  - "references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/platform-owner-decision.json"
  - "references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/runner-handoff.txt"
---

## Intent & Invariants

Reconcile the Epic 7 Durable Task commit boundary back to AD-12 (no distributed cross-bounded-context transactions), document that Projects' Story 7.2 `completionRead` seam already landed in commit `3fce28a9`, define the exact minimal EventStore Durable Task contract needed across Stories `7.2–7.15`, and add defense-in-depth active-lifecycle enforcement (`Open`) to Projects' native Conversation membership reader.

- **INV-1:** Projects shall keep cross-bounded-context writes as forward-recovery sagas per AD-12 and shall not require distributed transactions or cross-service serializable compare-and-swap across `EventStore`, `Folders`, `Conversations`, and `Tenants`.
- **INV-2:** Projects shall not claim governed Story 7.2 qualification, advance v7 ticket status, change deployed write routes, or alter `production-authority.yaml`, `validate_production_authority.py`, or `references/` submodule gitlinks.
- **INV-3:** Projects' native Conversation membership check shall fail closed (return `false`) whenever any required identity, purpose, freshness, or active-lifecycle condition is absent, non-matching, or throws a non-cancellation error.
- **INV-4:** Documentation added under `docs/adr/` shall contain no secrets, bearer tokens, raw environment values, or links to unverified pass claims.

**Out of scope:**
- Implementing EventStore's `DurableTaskAdmission` / `DurableTaskStepBinding` / fenced-append changes (owned by and implemented in `/home/administrator/projects/hexalith/eventstore`).
- Modifying `Hexalith.Folders`, `Hexalith.Conversations`, `Hexalith.Platform`, or `Hexalith.Builds`.
- Re-implementing `ProjectReadQueryExecutor.GetSetupConfirmationAsync` or `src/Hexalith.Projects/SetupCompletion/` (already delivered in `3fce28a9` and verified in `spec-setup-completion-read.md`).
- Changing `module/hexalith.module-manifest.v2.json` to enroll `durable-story-7-2` before EventStore and Platform owner seams exist.
- Changing any Story `7.2`, `7.16`, `7.17`, or `8.11` board status or `6.1-P0` handoff records.

**Must not change:**
- Existing `ProjectReadQueryExecutor.GetSetupConfirmationAsync`, `ProjectReadQueryExecutor.GetAsync`, and `ProjectReadQueryExecutor.ListAsync` behavior and public response contracts.
- Existing deployed `/api/v1/projects` routes, OpenAPI schema (`openapi/hexalith.projects.v1.yaml`), and `Hexalith.Projects.Contracts` public surface.
- `production-authority.yaml`, `tools/planning/validate_production_authority.py`, and all 14 root submodule pointers.

## Requirements

- **REQ-01:** WHERE a durable Epic 7 workflow coordinates Projects mutations with sibling owners (`Folders`, `Conversations`, `Memories`, `Tenants`), the Projects ADR (`docs/adr/durable-task-commit-boundary.md`) shall record the binding two-part boundary: atomic admission and task-fenced expected-version commit inside `Hexalith.EventStore`, paired with fresh original-actor rechecks at sibling owners at admission and immediately before commit (no cross-service 2PC).
- **REQ-02:** WHERE the ADR specifies the minimal `Hexalith.EventStore` capability contract unblocking Stories `7.2–7.15`, the ADR shall define exactly three reusable primitives grounded in current `DurableTaskAdmission` / `DurableTaskExecution` / `DurableTaskStepBinding` types:
  1. Atomic bounded private workflow intent persisted on the `DurableTaskAdmissionState` CAS boundary (recoverable only by trusted workers / step lookup, never returned in public status or conflict responses).
  2. Lease-expiry enforcement at step lookup/execution (`ExpiresAt > now` checked alongside `Fence == fence` so an expired lease cannot pass before takeover).
  3. Bounded step-keyed (`{taskId}/step/{number}`) expected-version command submission and authoritative outcome lookup (`Committed | Absent | Rejected | Unresolved`) that does not rewrite the full aggregate event stream as a read-model batch.
- **REQ-03:** WHERE the ADR addresses Platform's `story-7-2-platform-handoff` (`runner-handoff.txt` / `platform-owner-decision.json`), the ADR shall record that Projects' `completionRead` deliverable is already landed at commit `3fce28a9` (`ProjectReadQueryExecutor.GetSetupConfirmationAsync`, `src/Hexalith.Projects/SetupCompletion/`), including exact `expectedVersion + 1`, normalized `ProjectSetup` + typed `ReferencePolicy`, `SetupMetadata` SHA-256 digest matching, and the ruling that `MetadataClassification` is admission/digest-only and not a projected or receipt field.
- **REQ-04:** WHERE the ADR specifies sibling-owner authorization boundaries for Story 7.2 and later Epic 7 writes, the ADR shall define the exact `Allowed | Denied | Unavailable` pre-commit contract for Folders (`manage_folder_access` on the incumbent Folder) and Conversations (`NativeMembershipOnly` active `Open` membership per named Conversation), stating that confirmed denial terminates the task `Rejected`, unavailability transitions to `WaitingForDependency` with no commit, and strictly post-commit ACL revocation is enforced by read-time authorization (AD-14/AD-20) and reconciliation (AD-4).
- **REQ-05:** WHEN `IProjectConversationMembershipDirectory.IsCurrentMemberAsync` evaluates a Conversations native membership response (via either the delegated EventStore query path or the direct `IConversationClient` path), the directory shall return `true` only if `Details.LifecycleState` equals `"Open"` (ordinal exact match) in addition to existing `ReadPurpose`, `FreshnessState`, `TenantId`, `ConversationId`, and `ProjectId` checks.
- **REQ-06:** WHEN `IProjectConversationMembershipDirectory.IsCurrentMemberAsync` receives a Conversations response whose `Details.LifecycleState` is null, empty, whitespace, `"Archived"`, `"Closed"`, `"Deleted"`, or non-exact casing (e.g., `"open"`), the directory shall return `false` without throwing.
- **REQ-07:** IF `IProjectConversationMembershipDirectory.IsCurrentMemberAsync` encounters caller cancellation (`OperationCanceledException` when `cancellationToken.IsCancellationRequested`), THEN the directory shall propagate cancellation rather than swallowing it as `false`.

### Edge-Case Matrix (`IsCurrentMemberAsync`)

| Transport path | `ReadPurpose` / Freshness / IDs | `Details.LifecycleState` | Expected result |
| --- | --- | --- | --- |
| Delegated query (`VerifiedQueryCaller` present) | Valid (`native-project-membership`, both `Current`, matching IDs) | `"Open"` | `true` |
| Delegated query | Valid | `"Archived"`, `"Closed"`, `"open"`, `""`, `null` | `false` |
| Direct `IConversationClient` (no `VerifiedQueryCaller`) | Valid | `"Open"` | `true` |
| Direct `IConversationClient` | Valid | `"Archived"`, `"Closed"`, `"open"`, `""`, `null` | `false` |
| Either path | Valid | Cancellation requested | Propagates `OperationCanceledException` |

## Verification

- **REQ-01 through REQ-04, INV-1, INV-2, INV-4:** Review `docs/adr/durable-task-commit-boundary.md` against `ARCHITECTURE-SPINE.md` (AD-4, AD-9, AD-12, AD-14, AD-15, AD-20), `spec-setup-completion-read.md`, `7.2-governed-qualification-preflight.md`, `projects-story-7.2-conversation-authorization.md`, and `runner-handoff.txt`; confirm every referenced symbol, commit, and file path exists verbatim and no planning-guard or submodule boundary is modified.
- **REQ-05 through REQ-07, INV-3:** Add focused unit tests in `tests/Hexalith.Projects.Server.Tests/Conversations/` (alongside existing transport coverage in `tests/Hexalith.Projects.Server.Tests/Queries/NativeConversationMembershipTransportTests.cs`) exercising both the delegated `DelegatedOwnerQueryClient` path and the direct `IConversationClient` path for `"Open"` (`true`), non-`"Open"` / case-variant / null / empty lifecycle states (`false`), and caller cancellation propagation; confirm the new non-`"Open"` tests fail against the pre-change code before applying the fix.
- **Repository checks (fresh after final edit):**
  - `python3 tools/planning/validate_production_authority.py --validate-index` → exits `0` (`PASS: production-authority index is [6, 7, 8]`).
  - `git diff --check` and `git status --short` → clean formatting, zero unexpected file or submodule pointer edits.
  - Build and execute `tests/Hexalith.Projects.Server.Tests` (Release package mode with `-p:HexalithEventStoreVersion=7.6.0` matching the pinned Builds catalog, and Debug source mode if mapped) via the built assembly (`dotnet ...Hexalith.Projects.Server.Tests.dll`) with `-failSkips` on the focused conversation membership test class and full Server suite check (recording any pre-existing environmental skip explicitly).
  - Live runtime boundary: `NOT VERIFIED` (no deployed route, host composition, or live Conversations/EventStore runtime is changed by this slice; real transport coverage already lives in `NativeConversationMembershipTransportTests`).
