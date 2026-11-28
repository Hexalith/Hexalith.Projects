---
title: 'DW-63 Fix distributed Folders freshness and timeout blockers and refresh qualification evidence'
type: 'bugfix'
created: '2026-11-28'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: 'aacb60f028548f768db15c6821cdd80a5ae8e588'
context: ['{project-root}/_bmad-output/implementation-artifacts/evidence/epic7/dw-63-acceptance-2026-11-27.md', '{project-root}/_bmad-output/implementation-artifacts/evidence/epic7/dw-63-owner-decision-2026-11-28.md', '{project-root}/docs/read-cutover.md']
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `DW-63` stays `open` on `e2490842` because all three distributed scenarios (`duplicate`, `full-replay`, `main --regressions`) failed on both attempts. `SupportedProjectReadFixtureProfile` omits `Folders__TenantAccess__MutationFreshnessBudget` and `DiagnosticStalenessBudget` (leaving `folders` on its 5-minute default while `Program.cs` sets `7.00:00:00` on `projects` and `PackageActualOwnerComposition` sets `01:00:00` on `folders`), causing `FolderOwnerReadQueryHandler` to return `Stale` (HTTP 404 on open) past 5 minutes; under load, healthy `eventstore -> folders` calls (1.6–2.27s) also hit `supportedReadsOwnerTimeout` (`2s`), causing `TaskCanceledException` / `FolderUnavailable` and HTTP 500 seeding failures.

**Approach:** Add `01:00:00` Folders tenant-access freshness budgets and widen fixture owner timeouts (`2s` -> `3s`, `00:00:03` -> `00:00:04`) in `SupportedProjectReadFixtureProfile`, add topology unit tests, run the full single-revision DW-63 technical qualification on the updated candidate, and refresh DW-63 acceptance evidence and ledger entries while keeping `DW-63` `open` for fresh dated 4-role sign-offs.

## Boundaries & Constraints

**Always:** Keep `tenant-access-recovery` narrowing on `projects` (`00:01:30`). Keep `resiliency.yaml` unchanged (`projectsServiceInvocationTimeout: 10s`), `maxRetries: 0`, and `0 < ownerSeconds < OperationTimeout` with `OperationTimeout * 2 < 10s`. Keep `Story 7.1` `blocked`, `epic-7` `backlog`, `NOT_READY`, writer pin `540f3f65ecbd43b561e429fbb48ec6aac5d35833`, and `ProjectsDomainProcessor` as deployed writer. Record full Git SHAs, all 14 gitlinks, labeled source-manifest hashes, native XML SHA-256 digests, verified owned cleanup, and `preexistingResourcesPreserved: true`. Store raw receipts under `~/.local/state/hexalith-projects/`.

**Never:** Do not weaken production `Folders` `TenantAccessOptions` defaults (5m/30m) or strip the 4 additive Story 7.1 fields from `ProjectState`. Do not skip assertions or preservation checks, alter `sprint-status.yaml` Story 7.1/Epic 7/historical statuses, or auto-carry prior `e2490842` sign-offs / mark `DW-63` `done` without fresh dated approval bound to the new candidate.

**Timeout & freshness fix (human decision 1A, 2026-11-28):** Set `Folders__TenantAccess__MutationFreshnessBudget` and `DiagnosticStalenessBudget` to `01:00:00` (`OrdinaryTenantAccessFreshnessBudget`, matching `PackageActualOwnerComposition`) and widen `supportedReadsOwnerTimeout` to `3s` and `EventStore__OwnerQueries__OperationTimeout` to `00:00:04` in `SupportedProjectReadFixtureProfile`.

**Qualification scope & ledger disposition (human decision 2A, 2026-11-28):** Refresh the full single-revision DW-63 technical qualification on the new candidate (launcher unit tests, mapped Debug focused Server/Domain/Client, `CI=true` Release package build/tests + isolated restart, fresh 77-cell v4 packet + `Supported` selector + separate 7-read `LegacyRollback` proof, and clean `duplicate`, `full-replay`, `main --regressions`). Carry forward untouched DW-100 / ListProjects v2, DW-114 ordinary Debug AppHost, Story 7.1 writer pin, and the immutable legacy wire baseline (`5f1d955b`) + 4-field diagnostic diff (`wire-diff.json`). Update `dw-63-acceptance-2026-11-27.md` and `deferred-work.md` while keeping `DW-63` `open` pending fresh dated 4-role sign-offs.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ordinary distributed profile | `main`, `duplicate`, or `full-replay` | `folders` gets `Folders__TenantAccess__MutationFreshnessBudget` & `DiagnosticStalenessBudget` = `01:00:00`; `projects` keeps `7.00:00:00` | Invalid fixture config throws before composition |
| Recovery profile | `Scenario = tenant-access-recovery` | `projects` narrows to `00:01:30`; `folders` keeps `01:00:00` | `projects` still becomes stale after 90s |
| Owner resiliency | `AddQualificationResiliency` (`eventstore`) | `owner-resiliency.yaml` sets `folders` timeout = `3s` + `maxRetries: 0`; `projects` gets `EventStore__OwnerQueries__OperationTimeout` = `00:00:04` (`0 < 3 < 4`, `4 * 2 < 10s`) | Throws if baseline `resiliency.yaml` is invalid |
| Distributed lanes past 5 min | Frozen candidate; `duplicate`, `full-replay`, `main --regressions` | Folder authority stays `Current`; all 3 lanes exit 0 (0 fails/skips, owned `projects` restart, full Integration & Server regressions, cleanup, `preexistingResourcesPreserved: true`) | Non-zero exit on failure, skip, or churn |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Projects.AppHost/SupportedProjectReadFixtureProfile.cs:24-35,247-258,391-398` — add `internal const string OrdinaryTenantAccessFreshnessBudget = "01:00:00";`, wire `Folders__TenantAccess__MutationFreshnessBudget` and `DiagnosticStalenessBudget` onto `folders`, widen `EventStore__OwnerQueries__OperationTimeout` (`:253`) to `"00:00:04"`, and widen `supportedReadsOwnerTimeout` (`:393`) to `"3s"`.
- `tests/Hexalith.Projects.PackageFixtures.AppHost/PackageActualOwnerComposition.cs:33-35,226-235` — reference pattern already setting `OrdinaryTenantAccessFreshnessBudget = "01:00:00"` on `folders`. Do not change.
- `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadTopologyTests.cs:113-135,198-205,274-321` — assert `folders` receives `01:00:00` freshness env vars in `RecoveryFreshnessIsScopedToItsExistingPrivateProfile` and `EnabledProfileComposesRealOwnersAndDistinctTrustAsync`, while preserving `projects` recovery narrowing and resiliency invariants (`:318-320`).
- `references/Hexalith.Folders/src/Hexalith.Folders/Authorization/TenantAccessOptions.cs:3-10` & `src/Hexalith.Projects.AppHost/DaprComponents/resiliency.yaml:26` — production defaults (5m/30m) and `10s` enclosing timeout. Do not modify.
- `tools/qualification/run_supported_project_reads.py` & `/home/administrator/.local/state/hexalith-projects/dw-63-qualification-e2490842-2026-11-28/verify-v4.py` — distributed runner and v4/rollback harness (write new raw receipts under `~/.local/state/hexalith-projects/`).
- `_bmad-output/implementation-artifacts/evidence/epic7/dw-63-acceptance-2026-11-27.md` & `_bmad-output/implementation-artifacts/deferred-work.md:539-563` — acceptance record and open DW-63 ledger entry.

## Tasks & Acceptance

**Execution:**
- [x] `src/Hexalith.Projects.AppHost/SupportedProjectReadFixtureProfile.cs` — add `OrdinaryTenantAccessFreshnessBudget = "01:00:00"` and wire `Folders__TenantAccess__MutationFreshnessBudget` / `DiagnosticStalenessBudget` onto `folders`, and widen `supportedReadsOwnerTimeout` to `"3s"` and `EventStore__OwnerQueries__OperationTimeout` to `"00:00:04"` — eliminates 5-minute Folder staleness and loaded `2s` timeout cancellations.
- [x] `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadTopologyTests.cs` — assert `folders` freshness budgets (`01:00:00`) across `main`, `full-replay`, and `tenant-access-recovery` plus exact `3s`/`00:00:04` timeout wiring while preserving `projects` recovery narrowing and `:318-320` invariants — locks the I/O matrix.
- [x] `tools/qualification/run_supported_project_reads.py` & `/home/administrator/.local/state/hexalith-projects/dw-63-qualification-e2490842-2026-11-28/verify-v4.py` — run launcher unit tests, mapped Debug focused Server/Domain/Client, `CI=true` Release package build/tests + isolated restart, fresh 77-cell v4 packet + `Supported` selector + separate 7-read `LegacyRollback` proof, and clean `duplicate`, `full-replay`, and `main --regressions` on the frozen candidate (raw receipts under `~/.local/state/hexalith-projects/`) — produces single-revision passing technical receipts.
- [x] `_bmad-output/implementation-artifacts/evidence/epic7/dw-63-acceptance-2026-11-27.md` & `_bmad-output/implementation-artifacts/deferred-work.md` — record candidate SHA, 14 gitlinks, labeled source-manifest hashes, verified native XML / packet / rollback / distributed SHA-256 digests, carried-forward DW-100/DW-114/legacy-wire proofs, and guard validation while keeping `DW-63` `open` for fresh 4-role sign-offs — keeps governance auditable.

**Acceptance Criteria:**
- Given `SupportedProjectReadFixtureProfile.AddResources`, when `SupportedProjectReadTopologyTests` runs across `main`, `full-replay`, and `tenant-access-recovery`, then `folders` gets `01:00:00` budgets, `projects` keeps `7.00:00:00` (or `00:01:30` for recovery), `supportedReadsOwnerTimeout` is `3s`, `EventStore__OwnerQueries__OperationTimeout` is `00:00:04`, and all resiliency invariants pass.
- Given the frozen candidate revision, when mapped Debug, `CI=true` Release package (+ isolated restart), 77-cell v4 + `Supported` selector + 7-read `LegacyRollback`, and distributed `duplicate`/`full-replay`/`main --regressions` lanes run, then every lane exits 0 with 0 failures/skips, owned cleanup, and `preexistingResourcesPreserved: true`.
- Given updated evidence/ledger files, when `validate_production_authority.py --validate-index` runs, then recorded digests match receipts, `DW-63` stays `open`, `Story 7.1` stays `blocked`, and the guard exits 0.

## Implementation Notes

- The isolated AppHost gives Folders one hour for both tenant-access freshness budgets. The 3-second Folder invocation and 4-second Projects owner-query deadline fit within the existing 10-second limit with zero retries.
- The qualified candidate is Projects `aacb60f028548f768db15c6821cdd80a5ae8e588` plus a two-file source overlay. Mapped Debug, package Release and the distributed runs used the same 24,242 source-manifest entries and 14 root gitlinks. The acceptance record binds the source and raw test digests. [Qualification and receipt index](evidence/epic7/dw-63-acceptance-2026-11-27.md#qualification-refresh-for-the-folder-fixture)

## Spec Change Log

## Review Triage Log

| Lens | Finding | Verdict | Route and evidence |
| --- | --- | --- | --- |
| Blind Hunter | The distributed results leave the five-minute runtime boundary unmeasured. | medium | Patch. The three native lanes ended within 251.2 seconds and the clock-based test supplies options directly. Exercise an aged persisted authority through the running AppHost in a disposable qualification test. |
| Blind Hunter | The tests do not force calls into the newly allowed two-to-three-second window or past three seconds. | low | Reject. The agreed check covers exact fixture budgets, zero retries, deadline ordering, and full live scenarios. A delay injection would add fixture behavior beyond that matrix. |
| Blind Hunter | The distributed overview implies the failed duplicate attempt preserved preexisting resources. | low | Patch. Limit the overview to the passing runs. The first duplicate receipt records `preexistingResourcesPreserved: false`. |
| Blind Hunter | Six-minute-old authority cannot distinguish the former 30-minute diagnostic budget from the one-hour diagnostic budget. | low | Reject. The matrix requires both emitted settings and the five-minute runtime boundary. The topology tests independently assert the diagnostic environment variable and its exact value. |
| Blind Hunter | The spec attributes receipt checksum agreement to the production-authority guard. | low | Reject the spec-only edit. The separate receipt checker verifies the digests. Identify its role and command separately in the acceptance record. |
| Blind Hunter | The current sign-off section omits explicit owner disposition of the historical wire diff. | medium | Patch. The historical entry requires this disposition. Carry the condition and its four-field diff digest into the current Projects Owner decision. |
| Blind Hunter | The invalid policy test exercises a mismatched baseline kind and cannot establish rejection of every malformed body shape. | low | Patch the evidence wording. The existing baseline parsing still fails on invalid bodies, and the new test covers the mismatched kind. |
| Blind Hunter | The pre-implementation commands refer to the earlier harness and use an argument placeholder. | low | Reject the spec-only edit. The acceptance record and retained job scripts identify the actual candidate harness and scenario invocations. |
| Edge Case Hunter | An alternate baseline deadline at or below eight seconds would violate the timeout relationship. | false | The qualification profile takes the committed 10-second policy, and the topology test asserts its exact value and relationship to both owner deadlines. An alternate committed timeout is outside the approved fixture input. |
| Edge Case Hunter | The invalid policy test could match an unrelated exception before adding the Folders resource. | false | The test uses the valid fixture inputs from the successful composition cases and a private policy whose `kind` is explicitly wrong. `AddQualificationResiliency` checks that header before composing Folder resources. |
| Edge Case Hunter | Current role decisions can appear sufficient without the required historical projection disposition. | medium | Patch. Name the explicit four-field comparison disposition and bind it to the retained wire-diff digest. |
| Edge Case Hunter | The authority guard passes with a changed DW-63 receipt digest in a disposable ledger copy. | low | Reject the spec-only edit. The guard validates scheduling and prerequisite state. Cite the separate receipt checker in the acceptance record. |
| Verification Gap Reviewer | None of the live runs proves that an aged Folder authority read honors the options bound by the running host. | medium | Patch. The reported durations and option-binding trace establish the gap. Use a live authenticated Project read after observing the persisted authority age. |
| Verification Gap Reviewer | The guard does not verify receipt digests. | low | Reject the spec-only edit. The negative control confirms the guard boundary. Independent receipt verification and the authority guard both pass in their own lanes. |

## Verification

**Commands:**
- `dotnet build tests/Hexalith.Projects.Integration.Tests/Hexalith.Projects.Integration.Tests.csproj -c Debug` + built DLL `-class Hexalith.Projects.Integration.Tests.SupportedProjectReadTopologyTests` -- expected: 0 warnings/errors, all pass.
- `python3 -m unittest discover -s tests/tools -p test_supported_project_reads_launcher.py` -- expected: all pass (0 failures/skips).
- Mapped Debug focused Server/Domain/Client + `CI=true` Release package build/tests (`AppHost`, `Integration.Tests`, `Server.Tests` + isolated restart) + 77-cell v4 / `Supported` / 7-read `LegacyRollback` -- expected: 0 warnings/errors, 0 failures/skips, verified cleanup.
- `run-with-temp python3 tools/qualification/run_supported_project_reads.py --scenario <duplicate|full-replay|main --regressions> --timeout 600 --evidence <state-dir>` -- expected: exit 0, 0 failures/skips, verified owned cleanup, `preexistingResourcesPreserved: true`.
- `python3 tools/planning/validate_production_authority.py --validate-index` -- expected: exit 0, `PASS: production-authority index is [6, 7, 8]`.

**Results**

- Passed 169 launcher controls, 38 mapped Debug topology tests, 271 focused Server tests, 2 Domain tests and 3 Client tests. The native topology results cover the ordinary and recovery profiles, exact timeout ordering, and invalid configuration rejection.
- Release package builds completed with zero warnings or errors. Passed 219 Integration tests, 1,712 Server tests and the separate isolated restart proof. All 77 v4 cells and seven retained rollback reads passed, and the v4 selector chose `Supported`.
- The successful `duplicate`, `full-replay`, and `main --regressions` runs exited 0. Main passed all nine live cases, the owned Projects restart, 375 Integration tests, and 1,783 Server tests. The passing runs verified owned cleanup and preexisting resource preservation. The initial duplicate and full-replay seed failures are recorded with their same-input retries.
- To cover the old five-minute freshness boundary, a separate fixed-clock test in a disposable checkout ran the pinned Folders handler with six-minute-old persisted Tenant authority. The default returned `Stale` and the one-hour fixture settings returned `Allowed`. All 32 handler tests passed. The distributed results report elapsed fixture time. [Freshness boundary and distributed results](evidence/epic7/dw-63-acceptance-2026-11-27.md#distributed-lanes)
- A disposable live duplicate qualification added a test-only assertion block on the same product source. At 305.35 seconds of persisted Folder Tenant authority age, authenticated open and list returned HTTP 200 and `Complete`. Open reported Folder evidence `Current`, and the compared domain keys, bytes and ETags matched. The launcher exited 0, verified owned cleanup and preserved preexisting resources. [Live freshness supplement](evidence/epic7/dw-63-acceptance-2026-11-27.md#supplemental-live-age-proof)
- The production-authority guard passed with `[6, 7, 8]`. DW-63 remains `open` for fresh role decisions. Story 7.1 remains `blocked` and `NOT_READY`.
