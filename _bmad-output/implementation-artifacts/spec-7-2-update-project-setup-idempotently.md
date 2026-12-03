---
title: '7.2: Update Project Setup idempotently'
type: 'feature'
created: '2026-12-03'
status: 'done'
route: 'dispatch'
baseline_commit: 'd01bcdccc4ccf86d2815cedd47c056bf088c28d0'
review_loop_iteration: 1
context: ['{project-root}/_bmad-output/implementation-artifacts/epic-7-context.md']
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The retained Setup endpoint submits a command directly. It does not provide authoritative task completion or support the full FR-3 reference policy.

**Approach:** Qualify a task-only Setup update that commits at the expected Project version and reports success only after authoritative read confirmation. Reuse shared FR-19 validation and retain the admitting credential kind for FR-21 audit.

## Boundaries & Constraints

**Always:** Require a Project User or scoped Service/Workflow Caller with current same-Tenant Folder manage for the original actor, checked before admission and again before commit. Use additive .NET contracts and preserve historical event replay. Setup may filter existing Context References, including required-reference marking, but creates no reference or grant.

**Never:** Require Preview or Selection Evidence. Do not let workload or Folder read grant manage. Do not change deployed routes, the sprint index, the authority guard, dependency pins, or the single-writer cutover owned by 7.17. No Setup text, credentials, or foreign payload in audit, receipts, or error responses.

**Entry decision (2026-12-03):** The user authorized isolated SDK build and persisted tests. Story 7.2 stays in backlog. Governed qualification still needs accepted owner evidence.

## I/O & Edge-Case Matrix

| Input or state | Expected behavior |
| --- | --- |
| Authorized update | Admit one Durable Task. Commit one Setup change and record the original interactive/delegated credential kind once. |
| Same idempotency scope | Equivalent normalized input returns the same task, even after its commit advances the version. Changed target, expected version, or intent gets a nondisclosing conflict. |
| Read-only Folder, cross-Tenant, stale new request, or invalid policy/metadata | Fail closed. Reject unknown refs, invalid supplied classifications, secrets, unrestricted paths, and foreign payloads using safe codes. |
| Append committed, receipt lost or read model lagging | Resolve by task step, not delivery ID. Require exact-version proof and value equality. A later projection version alone is not proof. |
| New policy after snapshot admission | Leave the admitted snapshot unchanged. Apply the filter on the next authorized start or FR-18 refresh with a safe reason. |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.Projects.SdkWriter/Workflow/FolderFirstProjectCreationWorkflow.cs` — reuse `DurableTaskAdmission`/`DurableTaskExecution`, leases and receipts, not creation authority or completion checks.
- `src/Hexalith.Projects.Server/ProjectsDomainServiceEndpoints.cs` and `Authorization/ProjectAuthorizationGate.cs` — preserve legacy dispatch. Neither Folder read nor coarse `Administer` proves manage.
- `src/Hexalith.Projects/Aggregates/Project/ProjectCommandValidator.cs` and `ProjectAggregate.cs` — reuse validation and fold. Keep legacy `UpdateProjectSetup` dispatch and fingerprints.
- `src/Hexalith.Projects/Context/ProjectContextAdmissionAssembler.cs` and `ProjectContextInclusionPolicy.cs` — share reference filtering on new snapshots. `src/Hexalith.Projects.Server/Queries/ProjectReadQueryExecutor.cs` is the supported authorized read seam.

## Tasks & Acceptance

**Execution:**

- [x] `src/Hexalith.Projects.Contracts/{Models/ProjectSetup,Events/ProjectSetupUpdated}.cs` and `src/Hexalith.Projects/Aggregates/Project/ProjectCommandValidator.cs` — add optional typed policy and commit/audit metadata. Reject unknown or duplicate admission fields before discarding them. Validate named refs under the expected version, using Conversations owner evidence for native membership.
- [x] `tests/Hexalith.Projects.SdkWriter/Workflow/ProjectSetupUpdateWorkflow.cs` and `tests/Hexalith.Projects.SdkWriter/Aggregates/ProjectSdkAggregate.cs` — bind verified actor, Tenant, Folder manage and request at admission. Use CAS with a stable task-step key, reconcile unknown appends, and confirm exact Setup values via the authorized read before success.
- [x] `src/Hexalith.Projects/Context/{ProjectContextAdmissionAssembler,ProjectContextInclusionPolicy}.cs` and `src/Hexalith.Projects/Projections/ProjectAuditTimeline/ProjectAuditTimelineProjection.cs` — filter new snapshots. Return `Unavailable` for unverified required refs. Carry credential kind through to committed audit and preserve its absence on legacy events.
- [x] `tests/Hexalith.Projects.Tests/Story72/` and `tests/Hexalith.Projects.Integration.Tests/Story72/` — cover the matrix, historical replay, and durable two-instance recovery on the isolated SDK writer. Reuse the 7.1 fixture with distinct Setup authority and read checks.

**Acceptance Criteria:**

- Given concurrent retries or an interrupted append, when another replica resumes, then persisted evidence shows one task, one Setup update, a new Project version and no duplicate mutation audit.
- Given revoked manage or a version race, when the worker would commit, then it writes no Setup event.

## Implementation Notes

- The SDK-only workflow uses one atomic admission CAS for private Setup intent, then a stable task-step key for the Project append and exact version/value confirmation through the authorized Project read. The store adapter is fixture-only. Governed qualification still needs owner-approved task intent storage and Folder/Conversations authority evidence.
- Debug source unit suite: 728 passed, zero skipped. Focused persisted Redis/Dapr suite: 9 passed, including all 4 Story 7.2 cases and 5 Story 7.1 regressions. The disposable focused graph links unchanged test sources and excludes unrelated AppHost edges. Authority is injected by the fixture. The committed Setup, audit fact, durable receipts and read-model version are checked independently.
- `CI=true dotnet build Hexalith.Projects.CI.slnx -c Release -m:1 -p:HexalithEventStoreVersion=5.8.0` passed with zero warnings/errors. The package-mode Server suite passed 1,755 with one pre-existing Story 6.1 Dapr-lane skip. Without the invocation-only override, the default package catalog selects EventStore 5.6.0 and fails restore with NU1109 against Folders 2.4.0. No dependency pins changed.
- The ordinary mapped Aspire startup failed before resource composition at `Hexalith.Memories/Directory.Build.props(116,5)`. The unmodified broad Debug integration graph also fails with CS1704 mixed EventStore/Commons binaries. The focused run is evidence for the isolated scope, not governed runtime acceptance. No deployed writer or sprint status changed.

## Spec Change Log

- Loop 1 found a stale-worker append, Setup-created Conversation evidence, and wire/test gaps. Amend the isolated commit to bind both task fence and Project stream ETag in one EventStore read-model batch CAS, with a stale-worker takeover test. Recheck native membership at final admission and commit. Assemble Conversation evidence independently of policy and resolve named members in scope through the original-actor owner seam; leave retained rollback wire shape unchanged and never emit unverified source IDs. Add verified negative tests, metadata equality proof, repeat-audit different-sequence test and consumer schema/vocabulary checks. KEEP additive event markers, historical fingerprints, one admission and private intent CAS, authorized exact version/value confirmation, safe audit, and the isolated-only deployment/sprint boundary. No owner/pin changes. The implementation candidate is available from the saved Story 7.2 review diff outside the checkout for surgical re-derivation.

## Review Triage Log

| ID | Lens | Verdict | Evidence | Route |
| --- | --- | --- | --- | --- |
| BH-1 | Blind | high | Executor resolves at most the request Conversation; commit accepts more than one required member. | bad_spec |
| BH-2 | Blind | medium | Retained start passes empty evidence, so it currently cannot substantiate a required rule. | bad_spec |
| BH-3 | Blind | false | FR-20 and ConversationStartSetup explicitly return defaults and snapshot metadata, not a reference inventory. | reject |
| BH-4 | Blind | medium | Retained refresh first-page enumeration can omit a valid named member; that path must use exact evidence or keep its replay-only contract. | bad_spec |
| BH-5 | Blind | medium | RelocateByKind does not mark a policy diagnostic, so kind-level exclusions are mislabeled. | patch |
| BH-6 | Blind | high | Platform checks the fence before and after the callback, not after the awaited owner check inside the effect. | bad_spec |
| BH-7 | Blind | high | Admission callback rechecks version and manage but not externally mutable native membership. | bad_spec |
| BH-8 | Blind | medium | A later head cannot prove exact-version success. Authoritative historical reconciliation is not part of this non-shipped writer slice. | defer |
| BH-9 | Blind | medium | Only trusted fixture polling is wired. Isolated caller status should reauthorize; governed task control belongs to the platform lane. | bad_spec |
| BH-10 | Blind | medium | Mutation facts carry credential kind but generic task/denial facts are not projected here; the isolated FR-3 decision does not enroll FR-21/8.1 owner audit. | defer |
| BH-11 | Blind | low | The test uses persisted stream events and the actual mapper but does not exercise the separately governed audit query lane. | defer |
| BH-12 | Blind | high | Typed policy without all task envelope markers can currently pass as a historical event. | patch |
| BH-13 | Blind | high | Shared result shapes can append new properties/enums to retained closed response contracts. Do not review that as an authorized wire expansion. | bad_spec |
| EC-1 | Edge | medium | Retained start deliberately has no per-reference evidence, making any required rule unavailable. | bad_spec |
| EC-2 | Edge | high | Executor promotes the request Conversation based on a Setup rule rather than independently assembled candidates. | bad_spec |
| EC-3 | Edge | high | Only one source membership is verified; multiple valid required members cannot succeed. | bad_spec |
| EC-4 | Edge | medium | The early unavailable branch hardcodes current authority even when stale Tenant evidence caused the required check to fail. | patch |
| EC-5 | Edge | high | The new check can appear in the closed retained failedCheck wire enum. | bad_spec |
| EC-6 | Edge | high | The UI vocabulary maps are exhaustive and currently omit both added values. | patch |
| EC-7 | Edge | medium | A platform admission racing between the first lookup and reference refusal can make an already-admitted retry return a validation/status failure. | patch |
| EC-8 | Edge | high | The stream write only compares Project version, so a superseded lease can append after another worker rejects. | bad_spec |
| EC-9 | Edge | medium | Receipt reconciliation overlooks IdempotencyKey equality, while the supported fold checks it. | patch |
| VG-1 | Verification | medium | Retained command tests do not exercise rejection of task-only typed policy. | patch |
| VG-2 | Verification | medium | Supported start tests omit the policy-carrying verified/unverified Conversation branch. | patch |
| VG-3 | Verification | medium | Retained Refresh tests do not cover the new required-evidence behavior. | patch |
| VG-4 | Verification | medium | Usable Get Context serializer tests do not prove configured but unauthorized policy IDs are suppressed. | patch |
| VG-5 | Verification | medium | Tests do not revoke Conversations membership after task admission and before commit. | patch |
| VG-6 | Verification | medium | No test independently supplies the correct version with wrong projected values. | patch |
| VG-7 | Verification | medium | Audit duplicate test repeats the original envelope sequence and does not isolate task-step keying. | patch |
| VG-8 | Verification | medium | Retained start with a required, currently linked Folder still lacks any matching evidence. | bad_spec |
| L1-BH-1 | Blind | high | An old guard can register after recovery releases the scope but before the task ETag changes. | patch |
| L1-BH-2 | Blind | medium | A version race in the platform index/admission interval may admit a task that then rejects at append. Coupling admission to an external authoritative stream requires the governed owner primitive. | defer |
| L1-BH-3 | Blind | medium | Two independently sampled owner checks cannot ensure cross-owner revocation fencing. No signed owner proof spans this isolated commit. | defer |
| L1-BH-4 | Blind | high | The shared free-text scan has no credential-shape checks, allowing opaque keys without blocklisted terms. | patch |
| L1-BH-5 | Blind | medium | An unrelated typed rule makes a verified request Conversation appear despite no previously configured reference rule. | patch |
| L1-BH-6 | Blind | high | Requested membership is used before the later owner lookups and is not rechecked before disclosure. | patch |
| L1-BH-7 | Blind | high | Persisted File/Memory links alone cannot prove current required-owner evidence. Preserve fail-closed behavior on callers without current owner checking. | patch |
| L1-BH-8 | Blind | medium | An unverified optional Include does not create an omission component. Exact owner evidence or aggregate diagnostics can follow the governed assembly lane. | defer |
| L1-BH-9 | Blind | medium | Combined mandatory Folder/Conversation candidate bounds need to be enforced before serial native lookups. | patch |
| L1-BH-10 | Blind | medium | Complete start responses remove References and lose the applied-policy reason. | patch |
| L1-BH-11 | Blind | false | No deployed retained writer can receive task-owned events in the approved slice. The single-writer cutover does not enable legacy mutation rollback. | reject |
| L1-BH-12 | Blind | medium | Malformed event audit derives a fact before validating authoritative stream position. Full audit proof is owned by the separately governed audit lane. | defer |
| L1-EC-1 | Edge | high | Current requested membership may change during named Conversation owner lookups. | patch |
| L1-EC-2 | Edge | medium | Candidate budget currently runs after native membership calls. | patch |
| L1-EC-3 | Edge | medium | The isolated stream fixture batches a complete stream and can exceed the EventStore size limit. Actual governed append must use bounded platform participants. | defer |
| L1-EC-4 | Edge | medium | Dispatch can cross the lease deadline without a replacement ETag. Recheck before dispatch. End-to-end owner enforcement needs platform support. | patch |
| L1-EC-5 | Edge | medium | SDK task-event state records a malformed expected version that the read fold rejects. | patch |
| L1-EC-6 | Edge | medium | Shared stream append can reconstruct a stored row with an identity different from its scoped key. | patch |
| L1-EC-7 | Edge | medium | A Folder revocation beyond its decision boundary cannot be atomically observed by an isolated task/Project batch. Requires owner-supported proof. | defer |
| L1-EC-8 | Edge | medium | No atomic platform hook binds an external authoritative version to a task admission CAS. Local checks and commit CAS refuse stale domain effects. | defer |
| L1-VG-1 | Verification | medium | Persisted worker tests have no temporary owner outage before append followed by successful retry. | patch |
| L1-VG-2 | Verification | medium | Retained Explain comparison shares its expected mapper and cannot distinguish a bad diagnostic round trip. | patch |
| L1-VG-3 | Verification | medium | Retained Open and diagnostics tests do not independently assert redaction with governed Setup. | patch |
| L1-VG-4 | Verification | medium | Retained request now recognizes `referencePolicy: null` even though old closed wire rejects that field. | patch |

## Design Notes

- Re-derive just Story 7.2 source/tests from candidate `/home/administrator/.local/state/hexalith/story-7-2/story72-scope-dnp1kaw_.diff` via `git apply --include='src/**' --include='tests/**'` after checking. Preserve any concurrent revisions and submodule changes. Do not edit Git metadata, dependency pins, owner repositories, or any unrelated artifact.
- The isolated irreversible append needs an atomic ETag guard on both the Stage 1 task row and Project stream. Validate the worker's still-current fence, expiration, expected step and nonterminal state after awaited owner checks. Use the EventStore read-model batch interface in the isolated store for any guarded update and fail closed where unavailable. Do not substitute an in-process lock or just another check followed by an unguarded write. Test a stalled worker resuming after another replica rejects.
- Canonical read evidence must not be manufactured by Setup. Resolve current native membership for each named Conversation using the existing delegated owner seam. Keep retained routes and closed wire unchanged. Preserve complete private policy in the isolated authorized read proof without returning configured-but-unauthorized IDs in an ordinary response. Match exact version and values. The test-specific re-derivation scope must not change shipped route registrations.
- Use the verified triage table to add discriminating tests and safe boundary fixes. Owner-only historical reconciliation and generic 8.1 audit are outside isolated acceptance. If any candidate requires a missing atomic capability or outside owner change to fulfill the frozen spec, keep status open and report exact evidence rather than weakening checks or claiming completion.

## Verification

- Final reviewed isolated candidate patch SHA-256 `919f41b6a47810c00dfeb2d527a3439a0d3fa5b4e932b949b421dd5e2fddad73`. Build and tests ran from a directly pinned disposable clone of the original source cohort. The Release CI solution built with zero warnings and errors, using invocation-only `-p:HexalithEventStoreVersion=5.8.0` to avoid the baseline catalog downgrade. No dependency pins were edited by this story.
- Final totals: Debug unit 738 passed. Real Redis/Dapr isolated run 18 passed (13 Story 7.2 and 5 Story 7.1). Package Server 1,770 passed, one pre-existing skip for the isolated Story 6.1 Dapr lane. Package UI 312 and Contracts 208 passed. `git diff --check` and the production-authority index passed. Exact commands and XML are retained outside disposable output at `/home/administrator/.local/state/hexalith/story-7-2`.
- The final patch keeps the recovery scope closed until a replacement lease is durable, rechecks required reference and caller evidence, rejects credential-shaped inputs, and preserves closed retained wire contracts and historical event replay. The ledger records external authority, historical exact-version recovery, safe optional-omission evidence, and governed audit follow-ups. Done here means the authorized non-shipped implementation and its isolated verification. Story 7.2 remains in sprint backlog and has no production acceptance.

- Loop 1 evidence uses a disposable checkout of baseline `d01bcdccc4ccf86d2815cedd47c056bf088c28d0` and the approved working source pins, because the external pin-only commit `a92b594ff116d35968c28877de7008c4320d0152` left its staged gitlinks and checked-out sources mismatched (HXW004/HXW008/HXW009). The live checkout's four gitlink differences were neither staged nor changed by this story.
- Revised verification exercised all 9 Story 7.2 persisted cases plus 5 Story 7.1 regressions, including a task batch staged before lease takeover. The new worker retired the prepared old fence, rejected after revocation, and the stream did not advance. Source core suite passed all 730 cases.


- Use `run-with-temp` for jobs with disposable build or test workspaces. For mapped Debug builds, reuse the `prepare-build --mode source` and root declarations in `tools/qualification/run_live_project_fixtures.py`.
- `python3 tools/planning/validate_production_authority.py --validate-index` — unchanged production scheduling boundary.
- Run `Hexalith.Projects.Tests`, `Hexalith.Projects.Server.Tests`, and the focused Story 7.2 persisted integration class in local Debug source mode. Verify stored task, stream, audit and authorized read independently, including projection lag and a second replica. Preserve package-mode CI compatibility and record reproducible results.
