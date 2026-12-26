---
title: "Story 7.13: Archive an Active Project (Isolated SDK-Writer Slice)"
source: "_bmad-output/planning-artifacts/epics.md#story-713-archive-an-active-project"
references:
  - docs/adr/durable-task-commit-boundary.md
  - _bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md
  - _bmad-output/planning-artifacts/epics.md
  - _bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md
  - _bmad-output/implementation-artifacts/spec-setup-completion-read.md
  - docs/payload-taxonomy.md
  - docs/event-catalog.md
---

# Story 7.13: Archive an Active Project

## Intent & Invariants

Implement the isolated SDK-writer durable archive workflow for Active Projects on top of `Hexalith.EventStore`'s three AD-12 Durable Task primitives: server Preview, 15-minute single-use opaque Confirmation Artifact, idempotent Durable Task admission with bounded private intent, pre-commit original-actor authority recheck, O(1) fenced expected-version `ProjectArchived` commit, post-commit fenced AD-35 outgoing Folder claim release, and exact-version read-model-confirmed completion.

### Binding Invariants

- **INV-1 (Same-Tenant & fail-closed authorization — AD-11, AD-14, AD-20, AD-33):** Projects shall evaluate Tenant scope before authorization on every Preview, Confirmation Artifact, Durable Task, archive commit, completion read, and audit record, denying cross-Tenant, read-only Folder, workload-only, and non-interactive requests without disclosing protected state.
- **INV-2 (Confirmation-required interactive boundary — AD-5, AD-13, AD-29):** Projects shall require a fresh server Preview and single-use 15-minute opaque Confirmation Artifact bound to Tenant, original actor, interactive session, surface, authorization-evidence version, action (`project.archive`), target (`ProjectId`, bound `FolderId`, claim generation), normalized request hash, Preview digest, and `expectedProjectVersion`, and shall never allow Service/Workflow Callers, delegated-service claims, or public McpCli CLI/MCP heads to issue or consume archive confirmations.
- **INV-3 (AD-12 two-part commit & O(1) fencing — `docs/adr/durable-task-commit-boundary.md`):** Projects shall execute archive as an orchestrated forward-recovery saga using `Hexalith.EventStore`'s atomic private intent CAS, `ExpiresAt > now` lease-expiry enforcement, and O(1) `{taskId}/step/{number}` expected-version commit/lookup with zero full-stream batch rewrites and zero cross-service 2PC.
- **INV-4 (Post-commit fenced AD-35 claim release — AD-35):** Projects shall release an outgoing AD-35 Folder claim only after the authoritative `ProjectArchived` event commits and stale writers are fenced, naming the exact `ProjectId` and claim `Generation` so any delayed or stale release leaves a later Folder holder untouched.
- **INV-5 (Read-model-confirmed completion — AD-4, FR-4):** Projects shall transition an archive task to terminal `Succeeded` only after step 1 (`ProjectArchived`), step 2 (outgoing AD-35 Folder claim release), and step 3 (internal authorized read confirming `Lifecycle == Archived`, exact `expectedProjectVersion + 1`, `EvidenceFreshnessState.Current`, and intact auditable references) persist their content-free fenced receipts.
- **INV-6 (Additive schema & Safe Metadata audit — AD-22, AD-26):** Any additions to `ProjectArchived` shall be optional, nullable, and deserialization-tolerant (preserving `Golden/ProjectArchived.v1.json` round-trips), and every audit/receipt/conflict/log output shall contain Safe Metadata only (zero Project names, Preview body text, Confirmation tokens, credentials, or foreign payloads).
- **INV-7 (Isolated governance boundary — AD-24):** This slice shall keep deployed `/api/v1/projects/{projectId}/archive`, `openapi/hexalith.projects.v1.yaml`, `_bmad-output/initiative-projects/production-authority.yaml`, `tools/planning/validate_production_authority.py`, v7 ticket statuses, and all `references/` submodule gitlinks unchanged.

### Out of Scope

- Restoring an Archived Project (Story 7.14).
- Deployed `/api/v1/projects` single-writer cutover or retiring the legacy Boolean route in production (Story 7.17).
- Governed Platform/Builds G-4/G-6 manifest enrollment and v7 board status transitions.

## Requirements

- **REQ-01 (Folder manage for Project User):** WHEN a Project User requests an archive Preview or confirms archive for an Active Project, Projects shall require current same-Tenant `manage_folder_access` authority on the incumbent Project Folder; IF the Project User holds only Folder read or lacks manage authority, THEN Projects shall return a nondisclosing `404` without issuing a Preview, Confirmation Artifact, or Durable Task.
- **REQ-02 (Tenant-role confidential Web & Descriptive Metadata Preview):** WHEN a Tenant Operator or Tenant Project Administrator requests an archive Preview or confirms archive, Projects shall permit execution only on the authorized confidential Web surface; WHEN issuing a Preview for a Tenant-role caller, Projects shall require current per-Tenant descriptive-metadata inspection authorization (`projects:inspect_descriptive_metadata`) and record a durable AD-26 inspection audit entry before disclosing Descriptive Metadata in the Preview body.
- **REQ-03 (Public McpCli & non-interactive refusal):** IF an archive Preview or confirmation request originates from either public McpCli head (CLI or MCP — regardless of interactive claim) or from a non-interactive / Service/Workflow / delegated-service credential, THEN Projects shall refuse the request fail-closed without issuing a Confirmation Artifact or admitting a Durable Task and shall record an AD-26 denial audit entry.
- **REQ-04 (Server Preview & 15-minute bound Confirmation Artifact):** WHEN an authorized interactive caller requests an archive Preview for an Active Project at `expectedProjectVersion`, Projects shall return a Preview digest and issue one opaque high-entropy 15-minute Confirmation Artifact persisted only as its SHA-256 hash in `DurableTaskAdmission` bound to Tenant, actor, session, surface, authorization-evidence version, action, target (`ProjectId`, `FolderId`, claim generation), normalized request hash, Preview digest, and `expectedProjectVersion`.
- **REQ-05 (Cross-session, cross-surface, stale, replayed, or tampered confirmation refusal):** IF a caller presents a Confirmation Artifact from another session, another surface, a non-interactive credential, a different actor/Tenant, an expired window, a stale `projectVersion` or changed `authorizationEvidenceVersion`, or an already-consumed/tampered token (without matching an equivalent scoped retry), THEN Projects admission shall return `409` with `RenewPreview`, admit zero Durable Tasks, emit zero Project events, and record one AD-26 denial audit entry.
- **REQ-06 (Atomic single-use consumption + scoped idempotent retry):** WHEN an authorized caller confirms archive with a valid Confirmation Artifact and scoped idempotency key `(Tenant, actor, operation, key)`, Projects shall atomically consume the Confirmation Artifact and persist the Durable Task with its bounded private archive intent in one EventStore CAS; WHEN an equivalent retry arrives under the same `(Tenant, actor, operation, key)` (including after token consumption or commit), Projects shall return the original task identity before re-validating the spent Confirmation Artifact; IF the same scope is reused with a different target or intent, THEN Projects shall return a nondisclosing `409` omitting the original task identity and status.
- **REQ-07 (Retained v1 Boolean confirmation flag refusal in SDK writer test composition):** WHEN a retained v1 archive request (including one carrying a Boolean confirmation flag such as `confirmed: true`) reaches the SDK writer adapter in test composition, Projects shall return `409 RequestPreview` in the v1 `SafeProblem` shape, ignore the Boolean flag, admit zero Durable Tasks, send zero commands to the aggregate, and write one AD-26 Safe Metadata denial audit row.
- **REQ-08 (Pre-commit authority recheck & lease-fenced O(1) commit):** WHEN an active worker executes step 1 (`{taskId}/step/1`) under an unexpired lease (`ExpiresAt > now`) and current fence, Projects shall recheck current original-actor Tenant membership and archive authority (`Allowed | Denied | Unavailable`):
  - IF `Denied`, THEN the workflow shall record an authoritative `Rejected` step outcome with zero `ProjectArchived` events appended and terminate the task `Rejected`.
  - IF `Unavailable`, THEN the workflow shall transition to `WaitingForDependency` with zero events appended and retry within the dependency budget.
  - IF `Allowed`, THEN the workflow shall submit `ProjectArchived` (carrying additive `TaskStepKey` and `ExpectedProjectVersion`) at `expectedProjectVersion + 1` via EventStore's O(1) expected-version step commit primitive.
- **REQ-09 (Version race, lost-reply takeover & lease-expiry fencing):** IF the Project stream version has advanced past `expectedProjectVersion` (or the Project is already `Archived`) when step 1 executes, THEN EventStore shall record an authoritative `Rejected` step outcome with zero events appended and terminate the task `Rejected` without automatic retry; WHEN a worker's lease expires (before or after takeover) or a reply is lost after commit, EventStore step lookup and commit fencing shall block the expired/stale worker and reconcile `{taskId}/step/1` through `Committed | Absent | Rejected | Unresolved` with at most one `ProjectArchived` event.
- **REQ-10 (Post-commit fenced AD-35 outgoing Folder claim release):** ONLY after step 1 (`ProjectArchived`) is authoritatively committed and stale writers are fenced, step 2 (`{taskId}/step/2`) shall release the outgoing AD-35 Folder claim using `ReleaseProjectFolderClaim` naming the exact `ProjectId` and claim `Generation` (exempt from per-commit actor recheck per AD-35 so post-commit revocation cannot strand the claim); IF another Project later acquires the Folder with a higher generation, THEN any delayed or replayed release naming the archived Project's older generation shall leave the newer holder intact.
- **REQ-11 (Exact-version authorized read confirmation & post-archive discoverability):** WHEN steps 1 and 2 are committed, step 3 (`{taskId}/step/3`) shall execute an internal authorized completion read (`ProjectReadQueryExecutor.GetArchiveConfirmationAsync`) verifying `EvidenceFreshnessState.Current`, exact `TenantId`/`ProjectId`/`FolderId`, `expectedProjectVersion + 1`, `Lifecycle == Archived`, and intact auditable references, persisting content-free fenced receipt `archive-read-confirmed:v<version>:f<fence>` prior to terminal `Succeeded`; IF the completion read is lagging, denied, wrong scope, mismatched, or at `LaterVersion`, THEN step 3 shall withhold the receipt and never report `Succeeded` or reject the committed archive.
- **REQ-12 (Resolution exclusion, reference auditability & Safe Metadata audit):** WHEN a Project is `Archived`, automatic resolution (`ProjectResolutionEngine`) shall exclude it unless `IncludeArchived == true`, existing references (`ProjectFolder`, `FileReferences`, `MemoryReferences`) shall remain intact and auditable in detail and reference-index projections, and `ProjectAuditTimelineProjection` shall record one deduplicated Safe Metadata `project.archived` fact with zero Descriptive Metadata, Preview bodies, tokens, or credentials.

### Edge-Case & Outcome Matrix

| Condition | Expected Observable Result |
| --- | --- |
| Project User with Folder read only | `404` nondisclosing denial; no Preview, artifact, or task |
| Tenant Operator / Tenant Project Admin on non-Web surface | `403`/`404` fail-closed denial; no Preview, artifact, or task; AD-26 denial audit |
| Tenant-role Preview without `projects:inspect_descriptive_metadata` | Fail-closed denial; no Descriptive Metadata disclosed; no artifact; AD-26 denial audit |
| Public McpCli CLI or MCP (even with interactive claim) | Refused fail-closed; no artifact or task; AD-26 denial audit |
| Service/Workflow / non-interactive credential | `409 RenewPreview` / refused; no artifact or task; AD-26 denial audit |
| Artifact replayed from different session or surface | `409 RenewPreview`; zero task; zero lifecycle change; AD-26 denial audit |
| Artifact expired (> 15 min) or `expectedProjectVersion` stale | `409 RenewPreview`; zero task; zero lifecycle change; AD-26 denial audit |
| Equivalent scoped retry after token consumed / commit | Converges to original `TaskId` (`202` or `200`/`Succeeded`) without re-checking spent token |
| Changed target/version under same idempotency scope | Nondisclosing `409` omitting original `TaskId` and status |
| Retained v1 archive request with `confirmed: true` (SDK writer test adapter) | `409 RequestPreview` in v1 `SafeProblem` shape; ignores flag; zero task/command; 1 AD-26 denial audit row |
| Cancel before step 1 vs. after step 1 starts | Before step 1: `Cancelled` (zero event, claim intact); after irreversible step 1: `409` with current status |
| Competing Project version or pre-commit authority revocation | Authoritative `Rejected`; zero `ProjectArchived` event; outgoing AD-35 claim NOT released |
| Lease expiry before or after takeover during step 1 | Expired/superseded worker blocked; zero duplicate `ProjectArchived` event |
| Delayed/replayed AD-35 claim release after another Project claims Folder | Stale `(ProjectId, Generation)` release refused/no-op; newer Project's claim untouched |
| Completion read lagging / denied / `LaterVersion` / active | Step-3 receipt and `Succeeded` withheld; committed `ProjectArchived` remains intact |

## Verification

- **Domain, contract & projection unit tests (`tests/Hexalith.Projects.Tests/` & `tests/Hexalith.Projects.Contracts.Tests/` & `tests/Hexalith.Projects.Server.Tests/`):**
  - Golden schema round-trip for `ProjectArchived.v1.json` (both legacy payload without optional fields and additive payload with `TaskStepKey` + `ExpectedProjectVersion`).
  - `ProjectAuditTimelineProjection` deduplication on `ProjectArchived.TaskStepKey` and zero private/descriptive data in audit rows.
  - `ProjectResolutionEngine` excludes archived Project unless `IncludeArchived == true`, while `ProjectDetailProjection` and `ProjectReferenceIndexProjection` keep all references intact and auditable.
  - `ProjectReadQueryExecutor.GetArchiveConfirmationAsync` unit tests covering `Confirmed`, `Unavailable`, `Denied`, `Stale`, `WrongScope`, `LaterVersion`, `NotArchived`, `ReferencesMismatch`.
  - `ProjectMcpCliDecorationTests` confirms zero McpCli command enrollment for `ArchiveProject`.
- **Two-replica persisted integration tests (`tests/Hexalith.Projects.Integration.Tests/Story713/Story713ArchiveTwoReplicaTests.cs` against `DockerDaprRedisTwoReplicaFixture`):**
  - Full happy path (Project User with Folder manage + Tenant-role confidential Web with descriptive-metadata inspection + durable inspection audit): Preview -> single-use Confirmation Artifact -> atomic admission with private intent -> step 1 `ProjectArchived` -> step 2 AD-35 Folder claim release naming exact `(ProjectId, Generation)` -> step 3 authorized completion read -> `Succeeded`, verifying persisted stream, claim stream, read model, audit timeline, resolution exclusion, and reference auditability across two live Dapr/Redis replicas and restart.
  - Confirmation security matrix: cross-session, cross-surface, non-interactive, McpCli CLI/MCP, expired, stale version, replayed/tampered artifact -> `409 RenewPreview`, zero task, zero lifecycle change, AD-26 denial audit.
  - Retained v1 Boolean flag (`confirmed: true`) test adapter -> `409 RequestPreview` in v1 `SafeProblem` shape, ignores flag, zero task, zero command, 1 AD-26 denial audit row.
  - Idempotent equivalent retry (before and after commit / after token consumption) vs. changed-intent `409` conflict.
  - Pre-commit revocation (`Denied -> Rejected`, zero event, claim kept), outage (`Unavailable -> WaitingForDependency`), competing version race (`Rejected`, zero event), lost reply after commit + takeover, lease expiry before takeover, delayed stale AD-35 claim release after a new Project claims the released Folder (newer holder intact), and completion-read lag/denial/`LaterVersion`.
- **Governance & package-mode gates:**
  - `python3 tools/planning/validate_production_authority.py --validate-index` exits 0.
  - `CI=true dotnet build Hexalith.Projects.CI.slnx -c Release -m:1` exits 0 with zero warnings/errors.
