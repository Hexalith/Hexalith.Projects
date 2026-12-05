---
type: migration
title: BMad Method v6 to v7 side-by-side migration
status: done
approved: 2026-12-04
created: 2026-12-04
---

# BMad Method v6 to v7 side-by-side migration

## Decision to approve

Create a **non-authoritative v7 snapshot** in `_bmad-output/initiative-projects/`, in this checkout and repository. Keep v6 as the only scheduling and release authority. This adapts the Method v6 → v7 migration to Projects’ existing release gates. It is not a full cutover or a BMad module update.

The operator selected preparation of this side-by-side plan. Approval of this draft authorizes generating and verifying the snapshot only. Do not move or delete originals, activate the initiative, change Git state, change tracked configuration, or start a story. A full workflow cutover is a separate decision.

## Source inventory and baseline

- `_bmad-output/planning-artifacts/` contains 138 files, including `epics.md` and the PRD, product brief, architecture spine, UX specification, change proposals and readiness reports for one Projects initiative.
- `_bmad-output/implementation-artifacts/` contains 26,175 files, including the sprint index, build records, retrospectives, deferred ledger and qualification evidence. The index and `epics.md` agree on all 74 numbered story IDs. No story is in-progress or in-review in the index. Epics 6 and 8 are in-progress at the epic level.
- The other 49 output files cover analysis, specs, story automation and TEA. The two standalone `SPEC.md` directories have no `stories.yaml` and do not match the prerelease fold shape. Link them where relevant, without folding or assigning new ticket IDs. Leave those four areas and their contents at their original paths.
- The v6 migration matches. The v7-preview migration does not match because the output has no initiative or epic ticket directories yet. The v7 tree will use `tickets/` directories from the start.
- The verified local backup is `.v6-v7-migration-backup-20261204-2009/`. It holds all pre-plan `_bmad/` and `_bmad-output/` paths, including 192 and 26,362 regular files respectively. File contents, directory paths and symlink targets were checked against the originals. The backup ignores itself in Git and should remain local. The existing deletion of `_bmad-output/project-context.md` is outside this migration and will not be restored.
- Baseline checkout `aa1b421d4bc1`. `python3 tools/planning/validate_production_authority.py --validate-index` exited 0 with production-authority epics `[6, 7, 8]`. The production-authority guard suite passed all 69 tests. The [story and authority mapping](story-map.md) records the exact source fingerprints and destination IDs.

## Target and treatment of sources

```text
_bmad-output/
  initiative-projects/
    initiative-projects.md
    tickets/
      tickets.toml                     # eight existing epics, numbered 1–8
      epic-<title>/
        epic-<title>.md
        epic-<title>-retrospective.md   # retrospective index when evidenced
        tickets/
          tickets.toml                 # numbered story entries
          story-<v6-key-slug>-plan.md   # status snapshot when needed
  migration-v6-v7/
    migration-v6-v7.md
    story-map.md
```

- Source the initiative contract from the current PRD and reconciled epics. Link the original brief, architecture spine, UX specification, change proposals and readiness evidence from the new contracts. Keep every original document and dated revision in place. Do not produce duplicate editable PRD, architecture or UX files.
- Generate one epic envelope for each numbered epic and one entry for each actual `### Story N.M:` heading, in source order. The prerequisite-work-package headings are not story headings. Action items, deferred work, release gates and evidence remain in their current ledgers and are linked, not promoted to tickets. Preserve genuine dependencies. Distinguish entry prerequisites from acceptance or release gates, especially where treating a later acceptance gate as an entry prerequisite would create a cycle.
- Derive requirements and verification from the PRD, `epics.md` and the published evidence matrix. Distinguish historical implementation from production ownership. Preserve ledger-only coverage as an explicit reference, such as FR-18 → DW-85. Do not assign coverage to a story that the production map does not authorize.
- Preserve source story IDs and full `v6_key`s. Of 74 stories, 46 are `done`, 3 `blocked`, 1 `ready-for-dev` and 24 `backlog`. The first 50 get status plans. Backlog entries retain their criteria and evidence links without a plan. The v7 plan is a status and criteria snapshot with references to original build records, not a second editable copy of full implementation or review logs. Record competing build records and any status conflict. An unversioned build record does not outrank the authoritative index. Carry `baseline_revision` only when explicitly evidenced and list missing ones.
- Story 7.1 is `ready-for-dev` **for isolated SDK-writer entry only**. Governed Story 7.1 remains gated, including matching G-6. Preserve the three blocked stories 8.1, 8.8 and 8.11, with the original blocking conditions. A v7 status listing does not grant authorization to pick up any work.
- Keep `sprint-status.yaml`, `deferred-work.md`, the P0 record, the P1R acceptance JSON and every referenced release artifact at its original path and byte-for-byte unchanged. No rewrites in `tools/`, tests, docs, CI, hooks, `AGENTS.md` or `_bmad/custom/`. Do not create an alternate archive of the live index or redirect existing consumers. There are no scheduled syncs or new Git repositories.

## Execution and verification after approval

1. Recheck the authority index and compare source fingerprints to the approved plan. If inputs changed, report the changed records and reconcile the proposed mapping before publishing it. Confirm the snapshot target is absent.
2. Generate the tree in a disposable workspace. Validate all 8 epics, 74 IDs, source keys and status totals against the index. Check specific guard cases for Stories 7.1, 8.1, 8.8 and 8.11. Verify that every mapped requirement cites its real parent and original owner, and check original evidence and companion paths. Report pre-existing stale paths separately from regressions.
3. Use BMad’s `tickets.py` to load the staged tree, then publish only the additive snapshot after the candidate passes. From the project root, run `uv run _bmad/method/scripts/tickets.py --project-root "$PWD" status _bmad-output/initiative-projects` and verify the exact per-epic counts. Resolve the 50 plans by ID and record any missing baselines. Do not activate BMad v7 scheduling or build workflows.
4. Compare the authority files to their recorded fingerprints and rerun `python3 tools/planning/validate_production_authority.py --validate-index` and `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_production_authority_guard.py -q`. Check the working tree for unrelated changes. Record results here and leave the plan in draft until approved and executed.

Rollback, if needed, consists of removing only the newly added snapshot after the operator chooses to do so. The original authority, planning paths and existing work remain untouched. Replacing the authority later requires a separately approved tooling cutover that demonstrates equivalent fail-closed scheduling, immutable Epics 1–5, and preserved work-package, evidence and release gates.

## Execution record — 2026-12-04

The side-by-side plan was approved in chat and the snapshot was published. It was not activated for scheduling. The v6 index and all production and release gates still control work.

- The staged and published trees both parsed with BMad. They contain 8 epics and 74 entries (9 / 7 / 5 / 5 / 12 / 8 / 17 / 11 per epic). All 50 plans resolved by ticket ID. All statuses, v6 keys, dependency IDs and requirement links were checked against their sources. The published BMad status rows equal the staged rows.
- The snapshot retained the six historical retrospective reports via indexes, including the rejected Epic 6 verdict. The 46 done, 24 backlog, three blocked and one isolated ready-for-dev story states match the live index.
- The five recorded authority fingerprints matched before and after publication. Production authority validation passed for Epics 6–8 and the guard suite passed 69 tests. The existing working-tree changes and configuration were left untouched. No staging, commit or push.
- The full Method cutover checks for moved-file history, archive creation, config activation and v6 cleanup do not apply. This snapshot moved no originals and changed no configuration.

### Baseline provenance (33 carried, 17 not carried)

The snapshot only carries an explicitly recorded, locally resolvable baseline from a matching source record. A new baseline was not inferred from the migration checkout.

- 1.1 — no unambiguous recorded baseline verified in the repository.
- 1.2 — no unambiguous recorded baseline verified in the repository.
- 1.3 — no unambiguous recorded baseline verified in the repository.
- 1.4 — no unambiguous recorded baseline verified in the repository.
- 1.5 — no unambiguous recorded baseline verified in the repository.
- 1.6 — no unambiguous recorded baseline verified in the repository.
- 1.7 — no unambiguous recorded baseline verified in the repository.
- 1.8 — no unambiguous recorded baseline verified in the repository.
- 1.9 — no unambiguous recorded baseline verified in the repository.
- 2.1 — no unambiguous recorded baseline verified in the repository.
- 2.2 — no unambiguous recorded baseline verified in the repository.
- 2.3 — no unambiguous recorded baseline verified in the repository.
- 2.4 — no unambiguous recorded baseline verified in the repository.
- 6.1 — competing explicitly recorded baselines.
- 7.1 — competing explicitly recorded baselines.
- 8.8 — no unambiguous recorded baseline verified in the repository.
- 8.11 — no unambiguous recorded baseline verified in the repository.

### Alternate records and pre-existing evidence paths

Multiple numbered originals remain linked from their entries and plans. Some are narrower prerequisite packages, not alternative whole-story status sources. Counts per affected ID are 6.1 (52), 6.2 (2), 6.4 (30), 7.1 (5).

The following matching v6 records have a locally recorded status different from the index. The index controls the migrated status.

- 6.1 (done) — `spec-6-1-list-and-open-projects-through-supported-authenticated-paths-12.md` (in-progress), `spec-6-1-list-and-open-projects-through-supported-authenticated-paths-5.md` (blocked), `spec-6-1-list-and-open-projects-through-supported-authenticated-paths-6.md` (ready-for-dev).
- 6.2 (done) — `spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md` (awaiting-operator).
- 7.1 (ready-for-dev) — `spec-7-1-activate-a-project-with-exactly-one-authorized-folder-2.md` (done), `spec-7-1-activate-a-project-with-exactly-one-authorized-folder.md` (done).
- 7.2 (backlog) — `spec-7-2-update-project-setup-idempotently.md` (done).
- 8.1 (blocked) — `spec-8-1-inspect-task-audit-and-reconciliation-truth.md` (in-progress).

These pre-existing evidence paths were not present in the checkout. Matrix entries may identify expected outputs, not evidence already collected. The snapshot links to the source matrix instead, without treating those entries as passes.

- FR-1 — _bmad-output/implementation-artifacts/evidence/epic7/7.1-create.trx
- FR-10 — _bmad-output/implementation-artifacts/evidence/epic7/7.9-link-memory.trx
- FR-11 — _bmad-output/implementation-artifacts/evidence/epic7/unlink-suite.trx
- FR-14 — _bmad-output/implementation-artifacts/evidence/epic7/7.11-confirm-ambiguous.trx
- FR-15 — _bmad-output/implementation-artifacts/evidence/epic7/7.12-confirm-proposed.trx
- FR-16 — _bmad-output/implementation-artifacts/evidence/epic6/6.3-project-context.trx
- FR-17 — _bmad-output/implementation-artifacts/evidence/epic6/6.3-project-context.trx
- FR-19 — _bmad-output/implementation-artifacts/evidence/epic7/7.1-metadata-classification.trx
- FR-2 — _bmad-output/implementation-artifacts/evidence/epic6/6.1-authorized-reads.xml
- FR-20 — _bmad-output/implementation-artifacts/evidence/epic6/6.2-conversation-start-setup.trx
- FR-21 — _bmad-output/implementation-artifacts/evidence/epic8/8.1-task-audit.trx
- FR-22 — _bmad-output/implementation-artifacts/evidence/epic6/read-surfaces.trx
- FR-23 — _bmad-output/implementation-artifacts/evidence/epic7/7.14-restore.trx
- FR-24 — _bmad-output/implementation-artifacts/evidence/epic8/8.2-safe-export.trx
- FR-25 — _bmad-output/implementation-artifacts/evidence/epic7/7.16-selection.trx
- FR-26 — _bmad-output/implementation-artifacts/evidence/epic8/8.8-P1-security.trx
- FR-3 — _bmad-output/implementation-artifacts/evidence/epic7/7.2-setup-update.trx
- FR-4 — _bmad-output/implementation-artifacts/evidence/epic7/7.13-archive.trx
- FR-5 — _bmad-output/implementation-artifacts/evidence/epic6/6.1-authorized-reads.xml
- FR-6 — _bmad-output/implementation-artifacts/evidence/epic7/7.3-link-conversation.trx
- FR-7 — _bmad-output/implementation-artifacts/evidence/epic7/7.4-move-conversation.trx
- FR-8 — _bmad-output/implementation-artifacts/evidence/epic7/7.6-replace-folder.trx
- FR-9 — _bmad-output/implementation-artifacts/evidence/epic7/7.7-link-file.trx
- NFR-1 — _bmad-output/implementation-artifacts/evidence/epic8/8.8-P1-security.trx
- NFR-11 — _bmad-output/implementation-artifacts/evidence/epic8/8.11-release-evidence.json
- NFR-2 — _bmad-output/implementation-artifacts/evidence/epic8/8.11-P2-encryption-kms.json
- NFR-3 — _bmad-output/implementation-artifacts/evidence/epic8/8.10-availability.trx
- NFR-4 — _bmad-output/implementation-artifacts/evidence/epic8/8.10-durability.trx
- NFR-5 — _bmad-output/implementation-artifacts/evidence/epic8/8.9-performance.json
- NFR-6 — _bmad-output/implementation-artifacts/evidence/epic8/8.9-paging.trx
- NFR-7 — _bmad-output/implementation-artifacts/evidence/epic8/8.9-backpressure.trx
- NFR-8 — _bmad-output/implementation-artifacts/evidence/epic8/8.1-retention.trx
- NFR-9 — _bmad-output/implementation-artifacts/evidence/epic8/8.8-accessibility-manifest.json
