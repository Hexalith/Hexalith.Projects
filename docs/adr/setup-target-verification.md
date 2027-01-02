---
title: "Trusted targets and original-actor delegation for Project Setup"
template: solution-design
version: 1.0.0
category: decisions
status: final
updated: 2027-01-01
decision: accepted
sources:
  - docs/adr/durable-task-commit-boundary.md
  - _bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#current-qualification-handoff
  - _bmad-output/initiative-projects/tickets/epic-users-complete-durable-project-decisions-and-recover-them/tickets/story-update-project-setup-idempotently.md
  - _bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md
  - docs/payload-taxonomy.md
  - _bmad-output/implementation-artifacts/spec-setup-completion-read.md
  - references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/runner-handoff.txt
  - references/Hexalith.Conversations/docs/implementation/projects-story-7.2-conversation-authorization.md
  - references/Hexalith.Folders/docs/governance/approval-policy.md
---

# Trusted targets and original-actor delegation for Project Setup

**Accepted by Projects on 2027-01-01 · Story 7.2 · binding design for upstream owner reviews.** The [AD-12 commit boundary](durable-task-commit-boundary.md) remains accepted and unchanged.

## Executive summary

**Projects alone interprets private Setup intent.** EventStore verifies live task execution. Platform issues single-use, sender-bound delegations for one target. Each owner verifies its delegation online and decides current access for the original actor. A worker can request progress by task ID. It cannot nominate an actor, add a target or authorize an append.

The contract covers admission before a task exists and recovery after all request state disappears. It adds a live dependency on Platform and the trusted Projects verifier for every authorization round. An outage stops progress. A revocation racing the last owner check can still precede the append. We accept that window under AD-12 and enforce subsequent access at read time.

For example, a request names Conversations A and B. Both must pass independently, even if B appears only in an exclusion. The same worker, task and fence cannot authorize C. Folders sees only the incumbent Folder. Conversations receives no Folder ID, rule dispositions or full policy.

**Approval covers this contract and the residual race only.** It grants no upstream implementation permission, scheduling, enrollment, execution, pin change or deployment. [Repository prompts](#repository-prompts) are for later, separate owner decisions.

## Table of contents

[Problem and constraints](#problem-and-constraints) · [Options](#options-considered) · [Contract](#proposed-solution) · [Admission, commit and read](#integration-and-data-flows) · [Failure and privacy rules](#operational-and-security-posture) · [Approval gates](#rollout-and-risks) · [Cost](#cost-and-effort) · [Open questions](#open-questions) · [Repository prompts](#repository-prompts)

## Problem and constraints

The [current qualification handoff](../../_bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#current-qualification-handoff) and [Setup ticket](../../_bmad-output/initiative-projects/tickets/epic-users-complete-durable-project-decisions-and-recover-them/tickets/story-update-project-setup-idempotently.md) govern this decision. Preserve Tenant and actor isolation (C1), one Folder and confirmed completion (C2), privacy and compatibility (C3), and scheduling controls (C4). The [architecture spine](../../_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md) assigns workflow policy to Projects, durable execution to EventStore (AD-9), and delegated identity to Platform (AD-20).

- [EventStore step lookup](../../references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepLookupExtensions.cs) derives one ID per registered workload, operation, step and domain. Its response can include private intent even when execution is disallowed. **Never register Setup siblings on that response path.**
- The [Projects authority interface](../../tests/Hexalith.Projects.SdkWriter/Workflow/IProjectSetupAuthority.cs) lacks phase and live step binding on Conversation checks. The [existing delegated query client](../../references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DelegatedOwnerQueryClient.cs) needs originating request context. Neither supplies restart authorization.
- The [isolated workflow](../../tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupUpdateWorkflow.cs) reads the head separately from [admission persistence](../../references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskAdmission.cs). A writer can win between those operations. Stale admission and post-admission conflicts need separate proofs.

## Options considered

| Option | Benefit | Limitation |
| --- | --- | --- |
| Keep the current lookup and originating query | Reuses existing transports | Cannot safely verify a second Conversation or recover delegated identity after restart. |
| Persist a separate target index at admission and issue offline grants | Reduces repeated parsing and live calls | Duplicates private relationships. An offline grant can outlive takeover, cancellation or loss of authority. Online checks would still be needed. |
| **Derive membership privately and redeem each grant online** | One authoritative binding, independent owner checks and immediate lease validation | Adds round trips and requires a trusted resolver isolated from worker input. |

## Proposed solution

Use one logical Projects verifier inside the trusted Projects host. EventStore supplies generic execution validation and a host callback. Platform supplies identity, authenticated transport and redemption. Each owner must still confirm and deliver its part of the contract. No new public API or task engine is required.

```mermaid
flowchart LR
    I[Verified ingress] --> P
    W[Worker A or B] -->|Task ID only| P
    subgraph H[Trusted Projects host]
        P[Setup workflow and target verifier] <--> E[EventStore SDK and task guards]
    end
    E <--> S[(Private admission and Project stream)]
    P -->|One verified target| G[Platform delegation issuer]
    P -->|One handle and exact request| O[Tenants, Folders or Conversations]
    O -->|Authenticated redemption| G
    G -->|Revalidate this one binding| P
    O -->|Current actor decision| P
```

### Trusted inputs

1. **Projects** constructs and interprets [ProjectSetupTaskBinding](../../tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupTaskBinding.cs) only in trusted admission, scoped retry, recovery, commit and completion code. Run the verifier and write path behind a service identity isolated from the two worker processes. Workers authenticate to that host to advance a scheduled task. They have no direct store, grant-issuance or append privileges. EventStore persists opaque bounded bytes and supplies them only to the trusted host. Platform, siblings, generic worker clients and diagnostics cannot read them.
2. **EventStore** binds the committed task to Tenant, actor, `projects.setup.update.v1`, scoped idempotency key and `RequestSha256`. Keep the existing digest over the complete canonical binding, using Web JSON UTF-8 bytes and lowercase SHA-256. It includes the target, normalized Setup, original credential kind, classification and prior metadata-reference digest. Recompute it and check the scope on recovery. A digest alone proves no authority.
3. **Platform** verifies the caller and workload at ingress. Preserve a versioned, non-bearer record of the original issuer, actor, Tenant, caller, session mode, delegation ID where applicable, scope and audience ceiling, and versioned Tenant-role evidence. Have Platform attest this provenance for the exact scope and digest. Store the attestation alongside the unchanged binding in a versioned private envelope in the same admission write. Verify its issuer, integrity and binding on every recovery. EventStore associates it with the assigned task. The attestation records origin only. It cannot be redeemed alone. Never forward or persist an access or refresh token. Missing or inconsistent provenance blocks renewal. Never reconstruct it from credential kind.
4. **Projects** takes the sole included Folder from the active Project stream at expected version `v` in the verified Tenant. Validate local Folder, File and Memory references against [Project state](../../tests/Hexalith.Projects.SdkWriter/Aggregates/ProjectSdkAggregate.cs). Apply [normalization](../../src/Hexalith.Projects/Aggregates/Project/ProjectCommandValidator.cs) before deriving the distinct ordinal set of typed Conversation IDs from **Include, Exclude and Required**. Reject invalid or duplicate typed rules. Preserve the ordered policy for equality. No named Conversations means zero Conversation grants. A source kind, advisory link or other resource with the same ID adds no member.

### One target per authorization

| Contract | Fields and checks |
| --- | --- |
| Private binding at the verifier | Tenant, original actor, delegation provenance, operation, Project, incumbent Folder, `v`, request digest, phase, authenticated Projects sender, owner audience, exact action, typed target ID, attempt and deadline. Admission adds a fresh request nonce. Execution adds task ID, canonical step key, worker identity, lease owner, positive fence and exclusive expiry. Step 2 also binds the before or after pass. |
| Platform issuance | Only the trusted verifier can request issuance. Check the original delegation ceiling and current revocation state. Bind a fresh opaque handle to the exact verified request, sender identity and owner. Keep the mapping transient and return a unique call ID to Projects. On issuer restart, refuse unknown handles. Expire each handle by the earliest applicable request, authority, phase or lease deadline. |
| Owner redemption | The owner authenticates the sender and presents the handle, observed sender, action and actual request coordinates to Platform over its own authenticated channel. Platform verifies audience, sender and exact match, consumes the handle once atomically, and calls the verifier online. A failed or lost exchange requires a new handle. No positive cache, offline fallback, wildcard, listing or arbitrary membership probe. |
| Minimal verified view | Return only Tenant, original actor, effective delegated identity and scope, session mode, Tenant evidence, operation, phase, owner action, its own typed target, expiry and unique call ID. Include Project for native membership. Bind Project, version, digest and execution coordinates through that call ID server-side. No raw digest, lease secret, policy, other target or receipt goes to a sibling. |
| Reply | The authenticated owner returns the same call ID, `Allowed`, `Denied` or `Unavailable`, observation time and opaque authority revision when known. Projects accepts one matching, current reply per required call in the same attempt. An owner revision documents the observation and never participates in the Project write. |

Platform accepts only the registered verifier for this operation. Route redemption back to the verifier instance that holds the live attempt. On instance loss invalidate outstanding calls and restart the entire round. Use mutually authenticated channels and verify the presenting workload independently of the handle. Bind one call ID to one audience, action and target. A sibling cannot supply a new candidate to explore the set.

The verifier checks the immutable admission candidate or reloads committed state via the EventStore SDK at redemption. Its callback performs local validation only, with no recursive owner calls. Derive action and audience from a closed phase table. A matching step grants no general lookup right. Follow the [sender and audience restrictions in RFC 9700](https://www.rfc-editor.org/rfc/rfc9700.html#section-2.3) and [introspection privacy guidance in RFC 7662](https://www.rfc-editor.org/rfc/rfc7662.html#section-5). Single use is an additional design choice here.

| Phase | Authority source | Folders | Conversations |
| --- | --- | --- | --- |
| Admission | Verified live request, no task, step, fence or lease | `manage_folder_access` on incumbent at `v` | Native read for every named ID |
| Pre-commit | Pending `{taskId}/step/1`, checkpoint 0 | Same manage action and Folder at `v` | Fresh native read for every named ID |
| Completion before and after read | Pending `{taskId}/step/2`, checkpoint 1, exact append receipt | Current `read_metadata` on the same Folder at `v+1` | Fresh native read for every named ID in each pass |

For every row, run these checks in order.

1. Platform checks the original identity and any service delegation for revocation. Keep the session mode fixed. Limit renewal to the admitted operation and its approved dependent checks. An interactive login need not survive restart.
2. Issue a membership-only call to Tenants for the authenticated Tenant and original actor. Check current active membership and Projects action policy. Apply [strict mutation freshness](../../src/Hexalith.Projects/Authorization/TenantAccessAuthorizer.cs) to writes. A JWT or local projection alone cannot authorize. For reads require current Project access.
3. Issue the Folder and Conversation checks only after the Tenant check passes. Each owner verifies current Tenant evidence independently. Preserve the admission evidence as provenance, never as proof of continuing membership.

## Integration and data flows

```mermaid
sequenceDiagram
    participant P as Trusted Projects host
    participant E as EventStore
    participant G as Platform
    participant O as One resource owner
    loop Each required target in each phase
        P->>G: Request one grant for verified scope
        G-->>P: Single-use handle
        P->>O: Exact check with handle
        O->>G: Redeem against actual call and sender
        G->>P: Verify bound target and phase
        alt Admission
            P->>P: Check live ingress instance and candidate
        else Execution
            P->>E: Resolve authoritative active step and lease
            E-->>P: Trusted state for private membership check
        end
        P-->>G: Exact match or refusal
        G-->>O: Minimal verified actor scope or refusal
        O-->>P: Bound current decision
    end
    P->>E: Only after all allow, apply phase-specific guarded write
```

### Admission and retries

1. Accept a verified Project User or precisely scoped Service/Workflow Caller for the original actor. Reject Tenant-role sessions, workload-only requests and cross-Tenant substitution. No Preview, Confirmation Artifact or Selection Evidence. Build the candidate from authenticated context and verified Project state. Keep it private to the live request. A disconnect or restart invalidates pending grants.
2. Look up `(Tenant, actor, operation, key)` privately first. Before disclosing a retry, recheck current admission authority against the original targets under the new authenticated request. Compare normalized inputs with the retained binding before applying any new-key version rule. An equivalent retry returns 202 and the original task even after its commit advances the head. Changed Project, version, classification or intent returns a safe conflict. Never replace the original provenance. Repeat this lookup on a concurrent loss or ambiguous reply.
3. For a new key, verify the expected head, derive the binding and obtain all decisions. **EventStore must condition the single admission write on that exact Project head and unused scope**, or prove equivalent serialization with every Project writer. Persist one task, bounded private intent and provenance atomically. An earlier head read alone is insufficient. A competing write before admission leaves no task. A later one is a step-1 conflict. No sibling participates in this condition. Return 202 only after durable admission. On a contested write, repeat the complete authorization round before attempting another new admission.

### Restart and irreversible step

1. Deliver only the task ID. Require an authenticated worker authorized for that scheduled task and Tenant. EventStore acquires a monotonic lease and binds its generated owner to the authenticated worker instance during acquisition. Persist that association under the lease CAS. Never equate a client-supplied owner string with identity. Resolve the committed scope and private binding through the trusted host. No originating HTTP session is required.
2. Resolve `{taskId}/step/1` against the derived Project and version before any submission. **Committed** restores the exact `setup-committed:v<version>` receipt and skips submission. **Rejected** is final. **Unresolved** goes to `NeedsAttention`. Only authoritative **Absent** permits a fresh attempt. No new mutation checks can turn an already committed result into a rejection.
3. On absence, renew authority from the protected provenance. Verify the stream still matches `v`, active Project, incumbent Folder, local references and metadata digest. Rebuild the command privately. Run the entire pre-commit round immediately before submission. Never carry admission permissions, a previous worker's decision or an earlier attempt's partial results forward.
4. At issue, redemption and before using responses, verify committed scope and digest, pending step, matching checkpoint, no step receipt or unresolved preparation, current lease owner and worker, exact fence and `ExpiresAt > now` on the authoritative clock. Require a running attempt. On resume from waiting, start a fresh round. Reject expiry even before takeover. On takeover, invalidate all prior calls and reacquire grants under the new fence. Recheck all applicable guards at each durable transition.
5. [EventStore's step store](../../references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DurableTasks/DurableTaskStepCommitStore.cs) must enforce live ownership, fence, deadline and expected version at the actual append. Commit one `ProjectSetupUpdated` at `v+1` and its recoverable outcome, or record a stable refusal with zero events. Keep step lookup and append bounded. No sequential fallback or whole-stream rewrite. Never accept arbitrary event bytes or a target from the scheduler.

### Authorized completion

Reuse [ProjectSetupConfirmReadEffect](../../tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupConfirmReadEffect.cs) and [GetSetupConfirmationAsync](../../src/Hexalith.Projects.Server/Queries/ProjectReadQueryExecutor.cs). Construct the private request only from the committed binding. Verify the step-1 receipt and irreversible checkpoint. Bind both callbacks to the same task, digest, actor, Tenant, Project, Folder, `v`, step 2 and live fence. Use distinct before/after grants. Each pass renews authority independently, including after restart. A step-1 grant cannot authorize a read.

Require current, valid, stable observation and ETag, exact active Tenant/Project/Folder, both model and detail sequence equal to `v+1`, matching normalized Setup, ordered typed policy and [unchanged metadata-reference digest](../../src/Hexalith.Projects/SetupCompletion/ProjectSetupReadRequest.cs), including the distinct null encoding. Require EventStore to guard the new receipt against a head beyond `v+1` so a lagging projection cannot hide a later event. No historical fallback.

Only `Confirmed` under the live fence writes `setup-read-confirmed:v<version>:f<fence>` by task CAS before a separate `Succeeded` transition. A replacement can finalize from a verified checkpoint-2 receipt already stored for this task and version under a valid earlier fence. It cannot create a receipt using that fence. Public reads still reauthorize independently.

## Operational and security posture

**Owner decisions.** Folders evaluates the exact action through its current permission stack. [Metadata read](../../references/Hexalith.Folders/src/Hexalith.Folders.Server/Queries/FolderOwnerReadQueryHandler.cs), coarse `Administer`, historical provisioning and roles cannot substitute for manage. Conversations requires current original-actor read, `NativeMembershipOnly`, purpose `native-project-membership`, both freshness values `Current`, exact Tenant, Conversation and native Project, and ordinal `Open`. Evaluate this before the owner maps failures to hidden results. Preserve the [Projects lifecycle check](../../src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs). A Boolean or hidden response cannot establish a definite refusal.

**Decision precedence.** Discard calls with invalid identity, wrong binding, replay, stale lease or superseded attempt. Such a caller cannot change task state, including causing rejection. For a valid attempt, a confirmed current denial is decisive even if another check times out. Otherwise missing, stale, rebuilding, malformed, ambiguous or unreachable evidence, including renewal failure, is `Unavailable`. Require all applicable decisions to be `Allowed`. Never count unverified responses as denials.

| Condition | Admission | Step 1, authoritative absence | Step 2 after append |
| --- | --- | --- | --- |
| Confirmed denial | Safe 404 for authority failure. Safe 400 for invalid references after access checks. No task. | Persist fenced rejection, terminal `Rejected`, zero append. | No receipt or success. Preserve the event. |
| Unavailable | 503 with bounded retry guidance, no task | `WaitingForDependency`, no append, fresh retry then `NeedsAttention` at budget | Withhold receipt. Retry transient failures within budget, then `NeedsAttention`. |
| Conflict or mismatch | Safe 409 for stale head or changed intent, no task identity or status | Durable version rejection, no automatic retry | Wrong scope, stale read, value, policy or metadata mismatch, or advanced head even with equal values withholds success. |

Collect the bounded round before classifying mixed results. A definitive access denial can stop it early. If access remains unknown, withhold target-specific errors. Never return validation or version detail to an unauthorized caller.

Any non-confirmation after append preserves the event, never triggers a second append and never converts the task to `Rejected`. Route persistent denial or mismatch to authorized reconciliation under Story 7.15. A newly observed revocation after the final check can race the append. Check again on every protected read, context use and reconciliation. Never retroactively undo a committed event or mutate already admitted snapshots. Apply new policy on the next authorized start or refresh.

**Confidentiality.** Keep Setup text and policy in the protected Projects data path. `MetadataClassification` stays in validation and private digest input only. Exclude private intent, target lists, raw hashes of private values, credentials, handles, owner payloads and idempotency keys from status, progress, cancellation, conflicts, receipts, logs, traces and exported evidence. Emit one metadata-only mutation audit fact with the original `interactive` or `delegated` kind. Use [allowlisted telemetry](../payload-taxonomy.md) for phase, latency, refusals, expiry and recovery. Alert on replay, binding mismatches and exhausted retries. Platform protects transport, storage and signing material. Disable response caching and body capture.

## Rollout and risks

| Decision owner | Required before proceeding | Status |
| --- | --- | --- |
| Projects architecture owner | Trust split, mixed-result rule, two read passes and residual race | Accepted 2027-01-01 |
| EventStore and Platform | Agree the callback, provenance, provider, worker binding, deadline and replay controls before integration | Pending proof |
| Jerome for Folders | [Separate decision](../../references/Hexalith.Folders/docs/governance/approval-policy.md) for incumbent manage and read checks, their risks and rollback. [Creation scope](../../references/Hexalith.Folders/docs/governance/g2-folder-provisioning-scope-decision.md) remains unchanged | Pending |
| Conversations and Tenants | Accept native tri-state semantics and confirm current membership evidence for all phases | Pending |
| Builds, Platform and Projects | Reconcile actual dependencies, native suite evidence and exact-source approvals before governed execution | Blocked before enrollment |

Review the generic contract with EventStore and Platform first. Owner reviews can proceed in parallel. Require accepted immutable owner returns before Projects scheduling review. Keep all work in non-shipped composition. On disclosure, replay, stale writes or incomplete proof, disable grant issuance and stop dispatch. Preserve tasks, keys, receipts and streams for authorized forward recovery. Never fall back to the legacy lookup, a workload-only check or a second writer.

**Proof required.** With two legitimate Conversations A and B, redeem a separate grant for B and show both succeed. Substitute C on the same valid step, swap A and B handles, replay B, omit B or use a different Folder. Each must prevent the unauthorized effect without disclosing membership. Repeat across phases, workers and lease boundaries. Prove a revocation before recheck prevents append and a revocation visible only after append withholds completion. Observe persisted outcomes independently from the worker. Retain active tasks and keys without expiry, terminal results and keys for at least 30 days or the result lifetime, whichever is longer.

## Cost and effort

For `N` named Conversations, a successful path needs four authorization rounds, each with a Tenant check, a Folder check and `N` native decisions, plus local Projects checks. Bound concurrency and reuse the normalized set within an attempt. Never truncate the set. Measure at the largest valid intent, including provenance under the isolated 256 KiB UTF-8 limit and the smaller effective provider or transport limit. Reject oversize before writing. Do not silently narrow accepted input.

The spine's admission and recovery budgets (AD-27 and AD-28) remain gates. Measure admission p95 below 500 ms with dependencies available, two-second interactive dependency timeout, ten-second durable step, at most three idempotent retries within 30 seconds, and accepted-task recovery or truthful `NeedsAttention` within five minutes. Keep Folder evidence within the interactive freshness limit. Discard a round that exceeds its earliest evidence deadline. The added online calls put admission latency at risk. Do not fold the Project stream once per target. Each redemption can reuse the attempt's immutable target set only after matching the authoritative task and digest and validating the live lease again.

## Open questions

These evidence gates remain open after design approval.

- **Tenants, before integration.** Can the [current read authority path](../../references/Hexalith.Tenants/src/Hexalith.Tenants/Queries/Handlers/TenantReadAuthorityQueryHandler.cs) verify an actor without originating HTTP context in every phase? The pinned handler expects a delegated query. A missing path needs a separate owner decision.
- **EventStore and Platform, before qualification.** Which provider, partition, clock, skew allowance, lease duration and transport limits satisfy the write predicates and measured budgets? The [runner handoff](../../references/Hexalith.Platform/docs/implementation/story-7-2-platform-handoff/runner-handoff.txt) describes a candidate. Its historical gaps do not supersede the current handoff.

## Repository prompts

Copy the **common instruction** and one repository block into a fresh session in that standalone repository. Attach this decision, the [commit boundary](durable-task-commit-boundary.md), the [current handoff](../../_bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#current-qualification-handoff) and applicable decisions. Each block specifies future work only.

```text
Review first. Verify architecture acceptance and separate authorization from this repository's
owner before implementing anything. If missing, return the gap and stop. Limit work to the named
scope. Preserve pins, production authority, story states, deployed routes and writer ownership.
No cross-owner CAS, 2PC, enrollment, governed execution, dispatch, publication or credentials in
evidence. Return the contract, immutable source/package identities, actual checks with exit codes,
redacted persisted observations, cleanup, unrun cases and explicit acceptance or pending decisions.
```

### Hexalith.EventStore

```text
Start at 7f5f4b8b and compare 2ecaf16c. Reuse DurableTaskAdmission, DurableTaskStepBinding and
DurableTaskStepCommitStore. Extend the existing primitives only where proof is missing. Supply an
opt-in, owner-neutral verifier for a single candidate with a trusted host membership callback.
Validate the committed scope, digest, canonical pending step, authenticated worker-to-lease
association, checkpoint, receipt absence, fence and exclusive deadline from authoritative state.
Return a narrow match result to Platform. Never serialize private intent on this path, even on refusal.
Keep Setup semantics in Projects. Prove A and B independently, C refused, wrong scope, replay,
expired-before-takeover and stale worker. Guard new admission against a concurrent stream advance
while preserving authorized retry. Prove atomic bounded private admission and fenced v+1 append
with durable Committed, Absent, Rejected and Unresolved lookup on the selected retained provider.
Guard new step-2 receipt persistence against a changed head, stale fence or expired lease.
Reject late writes and non-atomic fallback. Verify IDurableTaskStepFenceVerifier registration if
using AggregateActor. Return provider limits and the exact boundary enforced with Platform.
```

### Hexalith.Platform

```text
Review 39bd1513 and docs/implementation/story-7-2-platform-handoff. Credit 2ecaf16c primitives,
3fce28a9 completion read and b27394c7 ordinary callbacks within their actual scopes. Deliver
qualification-only ingress provenance, single-use sender- and audience-bound grants, authenticated
online redemption with the trusted Projects verifier and renewal after restart. Test revocation,
wrong sender, actor, Tenant, owner, phase, Project, version, digest, step, fence, target, replay,
issuer loss and worker substitution. No HTTP session
or actor token on B. Supply two independent processes and sidecars, durable discovery by task ID,
live owners, retained provider restart without reseeding and HEXALITH_TEST_ENVIRONMENT_PATH
validation. Prove A's lost reply, zero B append requests after Committed, expiry before takeover,
stale progress refusal, oversize and atomicity. Agree numeric limits with EventStore. Measure
timeouts and cleanup. Return the runner digest, fixed MTP inventory and proposed source command.
Keep enrollment blocked. Do not assume PostgreSQL or 300/90 seconds are accepted.
```

### Hexalith.Folders

```text
Review 8f3f1481, docs/governance/approval-policy.md and g2-folder-provisioning-scope-decision.md
in that directory. Present Jerome the separate incumbent-Folder scope, disclosure and privilege
risks, test gates and rollback by disabling this check. Stop without explicit acceptance.
Within approval, redeem one exact grant and reauthorize the original actor in the same Tenant
for manage_folder_access at admission and pre-commit, and read_metadata before and after the
step-2 read. Return a bound content-free Allowed, Denied or Unavailable. Test read-only vs manage,
coarse Administer, provisioning receipt, wrong incumbent, wrong binding, revocation, stale evidence,
outage and takeover. Preserve provisioning scope. Return current permission and freshness proof.
```

### Hexalith.Conversations

```text
Review 745a67b2 and docs/implementation/projects-story-7.2-conversation-authorization.md.
Supersede PrepareSetupMembershipAsync and owner compares with fresh per-target decisions.
Redeem one grant per named Include, Exclude or Required ID at admission, pre-commit and both
read passes. Check current actor read, NativeMembershipOnly, native-project-membership purpose,
Current outer and detail freshness, exact Tenant, Conversation and native Project, ordinal Open.
Return bound Allowed, Denied or Unavailable before hidden-result mapping. Expose no content.
Prove a second target works and an unrelated target on the same step fails. Cover moved,
unlinked, unassigned, advisory, revoked, non-Open, stale, outage, replay and restart. Leave
first-link eligibility and assignment changes outside scope.
```

### Hexalith.Tenants — supporting review only

```text
Review d1bb6180 and TenantReadAuthorityQueryHandler. Show whether existing authenticated
evidence covers the original actor's current active Tenant membership for Projects, Folders
and Conversations at admission, after restart before append and during both read passes.
Distinguish current removal or disablement from stale, rebuilding and unavailable evidence.
Return the supported caller binding, revisions, freshness bounds and persisted controls.
If originating projects.read context is required and cannot be renewed, report the gap for a
separate decision. Do not introduce a grant, API or implementation.
```

### Hexalith.Builds — supporting evidence review

```text
Compare 7aba23eb with Platform's 2d3665a6. Reconcile actual catalog and package provenance,
packaged Conversations, Module CLI 6.25.0 vs 6.25.1, Evidence CLI 6.23.2, HXW009 and HXW011.
Resolve HXC002 versus ReadinessEvidenceValidator's filter requirement for fr-3, fr-4 and fr-6.
Prove unfiltered named-suite selection, fixed inventory, native TRX, same-run validation,
drift/replay/skip refusal and cleanup. Request separate approval for any Builds fix. Return
the candidate Setup G-6 inputs with Platform. No synthetic filter or inherited 7.1 waiver.
```

### Hexalith.Projects — last, after separate scheduling approval

```text
Reconcile immutable owner returns against the current handoff and all 21 Setup requirements.
Stop without separate scheduling and preparation approval. Do not change the board or guard.
Run python3 tools/planning/validate_production_authority.py --story-id 7.2 and then
python3 tools/planning/validate_production_authority.py --start-story 7.2. Stop on either failure.
Only in the authorized isolated writer, implement the trusted resolver, protected provenance,
phase-specific IProjectSetupAuthority, strict Tenant checks, complete per-target decision set
and guarded admission. Reuse the fenced commit, ProjectSetupConfirmReadEffect and
GetSetupConfirmationAsync. Test mixed outcomes, tamper, concurrent retry, both version races,
lost replies, revocation between read callbacks, later equal head, crash after receipt, retention,
audit privacy and snapshot stability. Prepare non-shipped tests under tests/Hexalith.Projects.Story72.Qualification.Tests and
propose the durable-story-7-2 profile and dedicated G-6 materials. Stop before enrollment, freeze
or execution. Keep reconciliation with 7.15 and deployed writer cutover with 7.17.
```
