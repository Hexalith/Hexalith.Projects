---
type: migration
title: Activate BMad Method v7 for Hexalith.Projects
status: done
approved: 2026-12-04
created: 2026-12-04
---

# Activate BMad Method v7 for Hexalith.Projects

## Decision

Make `_bmad-output/initiative-projects/` the active Projects initiative and its ticket tree the sole source of epic and story statuses. Keep the approved release and work-package evidence under their current ownership. This supersedes the read-only snapshot boundary after the checks below pass. It does not schedule any story, grant an acceptance, or enable unattended execution.

## Why activation alone is insufficient

- The read-only rehearsal mapped all 82 epic/story statuses from v7 back to their original keys, with no differences, and the existing explicit-input authority validator accepted the result. Retrospective dispositions are not story statuses.
- Native `tickets.py next` lists 24 candidates as ready to start, including backlog work and Story 7.1. The repository has approved no general start. The `ready-for-dev` state on 7.1 is limited to accepted, isolated SDK-writer entry. The current `--story-id` check validates membership, not readiness. For example, it accepts 8.1 as a production-authority story even while 8.1 is blocked.
- The v6 index also carries non-ticket data including immutable history, retrospective dispositions, work packages, G-6/P1R qualification and dated release evidence. Those records must remain separate from mutable story plans and must still be validated on the live path.

## Target and change order

1. **Keep the existing sources.** Preserve `planning-artifacts/` and `implementation-artifacts/` paths used by code, runbooks and signed or hash-bound evidence. Keep `sprint-status.yaml` byte-for-byte unchanged as the final v6 record and rollback input, not a second board or a generated mirror. Keep `deferred-work.md`, P0 and the P1R acceptance JSON at their current coordinates. No cross-repository move or dependency update.
2. **Separate gate metadata from status.** Create `_bmad-output/initiative-projects/production-authority.yaml` from the exact non-story authority records in the v6 index. Preserve retrospective dispositions separately from BMad epic status, and validate their relationship to the existing reports and action package inventory. No evidence status, acceptance or immutable-history fingerprint changes. The authority ledger will not contain a mutable `development_status` map.
3. **Switch the validator’s normal inputs.** Extend `tools/planning/validate_production_authority.py` to read v7 entry IDs, `v6_key`s and joined plan statuses when running against the active checkout. Feed those into the existing policy checks alongside the authority ledger and the fixed evidence inputs. Preserve the explicit `--sprint-status` interface for legacy fixtures and rollback comparisons. Missing or malformed v7 inputs must fail closed after cutover, with no silent fallback to YAML. Reject duplicate IDs/keys/plans, stale or orphaned plans, unsupported status transitions and altered Epic 1–5 inventory. Use BMad’s existing parser where possible, without editing installed `_bmad/` or skill code.
4. **Preserve the distinction between membership and dispatch.** Keep `--story-id` for membership and add a start check for guarded scheduling/build workflows. It must reject backlog, blocked and completed entries as starts and reject governed 7.1 while matching G-6 is pending. Explicitly scoped isolated 7.1 entry may be recognized only from the same existing evidence. The cutover does not authorize changing its current plan state or running the work. On the v7 board, unapproved backlog entries are shown as needing refinement and approved entry, not as executable work. Use supported BMad customization or documented repository entry points to apply the Projects guard before work starts. Raw `tickets.py next` remains a generic board view, not an authority check.
5. **Replace active callers, keep historical evidence references.** Update repository-owned validators, live planning guidance in `AGENTS.md` and the relevant runbook, and the tests already invoked by CI. Move current planning/status instructions to the v7 path and stop treating `bmad-sprint-planning` as a writer. Preserve the user’s existing diffs and installed tooling. Do not edit CI ownership files or product source. Check the installed BMad Loop 0.13.2 in ticket-mode preflight without running a ticket. If its dispatch cannot consume the guard, leave unattended dispatch off and document the limitation.
6. **Activate last.** Publish the validated authority input and migration changes before setting `core.active_initiative = "initiative-projects"` in the existing `_bmad/custom/config.user.toml`. Preserve other personal settings. Remove the snapshot-only label from the active initiative and clarify the unchanged authority limits on the v7 tree. Do not stage, commit, push or change branches.

## Acceptance and rollback

- In a `run-with-temp` candidate workspace, compare all 8 epics, 74 stories, 50 plans and stable IDs with their original results. Verify the unchanged history digest and all guarded evidence through the legacy explicit-input command and new v7 default path. Retain the immutable historical 38-story set and all release evidence, including the rejected Epic 6 retrospective. The replay uses the same workspace evidence paths and real P1R acceptance JSON.
- Extend the existing guard suite with absence, mismatch, duplicate, orphan, unsupported transition, blocked start and scoped 7.1 cases. Require the current 69 guard tests and the neighboring P1R evidence tests to pass, plus the new tests. Exercise refused starts without changing any story. Demonstrate that changing an allowed v7 fixture status is observed by the validator and that altering the old YAML after activation cannot schedule anything.
- Verify BMad `status`, `trace`, and the default active-initiative lookup. Verify evidence references and record BMad Loop preflight results. Rerun `python3 tools/planning/validate_production_authority.py --validate-index` against the published checkout, and confirm legacy artifact hashes and pre-existing user changes are preserved. No workflow activation before the candidate passes.
- If a mandatory check fails, keep the current v6 authority and do not activate the initiative. If publication has started, restore only the cutover edits from the pre-change copies and restore the previous local initiative selection. The unchanged v6 index makes this possible without reconstructing status from plans.

## Backups and approval boundary

- `.v6-v7-migration-backup-20261204-2009/` holds the verified pre-snapshot planning and implementation sources.
- `.v7-cutover-backup-20261204-2057/` holds verified copies of the v7 tree, current BMad overrides, migration record, guard, key tests, and current `AGENTS.md`. Both folders are ignored by Git. Capture any additional files in scope before editing them.
- This draft authorizes nothing by itself. Approval covers the guarded cutover and its verification. It does not authorize scheduling, release acceptance, changing repository pins, or starting BMad Loop.


## Execution record — 2026-12-04

- The guarded cutover was approved and activated locally with core.active_initiative set to initiative-projects. V7 ticket and plan statuses are now the only normal input to the Projects authority guard. Explicit v6 replay remains available. The final v6 sprint index and the other four authority fingerprints matched before and after the cutover.
- All 8 epics, 74 stories, 50 plans and 8 retrospective dispositions matched at cutover. The migrated non-story authority records matched the original values exactly. BMad status and trace passed and the generic board reported no ready-to-start tickets. No status or gate was advanced.
- The production-authority validator accepted staged and live v7 inputs and their explicit v6 replay. Refused starts were confirmed for immutable, completed, backlog and blocked stories and for governed 7.1. The isolated 7.1 scope check passed without dispatching a story. All 102 guard and P1R evidence tests passed, including the 17 new v7 regressions.
- BMad Loop 0.13.2 was checked with ticket-mode dry preflight in the staged workspace. It recognized Method 7.2.0 and the v7 tree but exited 1 on untracked-tree, Git cleanliness and relay/trust prerequisites. The local Loop policy, hook settings and paused legacy run were left untouched. No runs were started or resumed, and no unattended dispatch path was enabled.
- Previous changes to unrelated files, the existing project-context deletion and user configuration were preserved. No files were staged or committed. Rollback inputs remain in the verified local backups; the before-cutover runbook is also unchanged in HEAD.
