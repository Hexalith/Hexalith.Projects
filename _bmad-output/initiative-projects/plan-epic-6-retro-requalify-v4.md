---
title: 'Requalify Epic 6 reversible reads under v4'
type: chore
ticket: ''
created: '2026-12-06'
status: blocked
blocked_reason: 'The exact first candidate executed 77 cells twice, with 73 passing and four failing each time. The gate refused activation and no v4 qualification packet or retained rollback reads exist. Freeze a buildable successor with the corrected fixture before rerunning.'
baseline_revision: '079ac4c4c3a213c58904a6ff2e2a4002d1694ba6'
route: oneshot
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-22.md
  - _bmad-output/initiative-projects/production-authority.yaml
  - docs/read-cutover.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Story 6.7's historical v3 receipts cannot activate the v4 selector. Matrix execution alone does not prove that retained HTTP rollback ran.

**Approach:** Qualify the proposal's first candidate, Projects `d5f8417be88bd6696c9bf17ac5eebd06c78d8d33` and its committed direct gitlinks, in one disposable Debug source-mode checkout. The separate Web authentication action does not change this candidate. Success requires 77 distinct passing v4 cells backed by native XML and persisted read-only checks, positive Supported startup and stale/incomplete refusal, and seven executed authenticated retained GETs after hash-bound explicit LegacyRollback. An incomplete legacy security receipt must select Unavailable. Record the measured outcome against Story 6.7 / NFR-10 without changing the historical story status, v3 receipts, or deployment configuration.

</frozen-after-approval>

## Implementation Notes

- Use `run-with-temp` and exact local Git objects for the candidate and 13 direct dependencies. Do not initialize nested submodules. Record actual pins, tooling, source mapping, commands, and contract fingerprint.
- Enable the Server `HEXALITH_SOURCE_FIXTURE` and run the authenticated matrix through a job-owned Dapr sidecar, with the two fixture state stores. Bind receipt rows to the native Server XML and gather the typed host, Client contract fingerprint/compatibility, historical identity and ULID native controls. Adapt the historical assembler only in scratch and retain allowlisted evidence separately from raw diagnostics.
- Use the actual packet and independently hashed stale/incomplete controls with the production selector. Supply the `.routing-proof.json` fixture input and rerun the native test to exercise all seven retained HTTP reads. Check exact packet hash, authority, Safe Metadata, nondisclosure, unchanged persisted hashes/ETags and zero unexpected writes. Missing prerequisites or failed checks leave the action open and the affected reads Unavailable.
- Link a new evidence record from the `nfr-10` trace row and the Story 6.7 handoff. If changing the authority ledger, validate a staged copy of the proposed artifacts plus fixed P0/P1R and deferred-work evidence, then publish locally and validate again. Do not change unrelated planning gates.
- Two isolated native runs reproduced 73/77 with no writes. Context and Explain returned the approved `required-evidence-unavailable`/`RefreshContext`; the pinned matrix expected the old reason in the unavailable and Conversation-binding scenarios. The later fixture correction is `28a3ed0a03d9eed8959e58b6d68f416f57c7d1be`. No substitute source or approval was inferred.
- The exact candidate's Web host refused the failed v4 matrix, the historical v3 packet at both coordinate sets, and a 76-cell v4 control. Explicit rollback with six legacy security slices also refused. No accepted packet exists, so the positive route and retained rollback exercise remain unexecuted. [Story 6.7 / NFR-10 evidence](../implementation-artifacts/evidence/epic6/6.7/v4-d5f8417b-20261206/README.md).

## Plan Change Log

## Review Triage Log

- Quick review found four evidence-handoff gaps. Patched the Story 6.7 backlink without changing its historical completion and retained the first run's 73/77 summary with the runner's native counts. The first raw failure XML was removed at cleanup, so only the second run has the original failure XML digest.
- Recorded the exact source-mapping commands, owned sidecar settings and omitted entries in the negative controls. Removed runner identifiers and paths from the compatibility XML while retaining separate hashes for the original and the sanitized diagnostics.
- The matrix remains blocked. Action status stays open. The separate candidate and published working tree both passed `validate_production_authority.py --validate-index`. V3 and the final v6 status are unchanged.

## Verification

- Run `SupportedProjectGatewayHttpTests.NativeConversationMembershipUsesTheRealGatewayOwnerAndPersistedNativeSource` twice where the matrix qualifies, once for the 77-cell packet and once with routing-proof input. Check status and actual execution counts against each native XML report.
- Verify selector outcomes with the built candidate and exact evidence hashes. Check source/receipt digests and historical v3 integrity independently.
- Run `python3 tools/planning/validate_production_authority.py --validate-index --workspace-root <dir>` before any authority update, `python3 tools/planning/validate_production_authority.py --validate-index` after publishing and `git diff --check`.
