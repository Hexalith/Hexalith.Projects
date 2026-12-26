---
ticket: 1
type: "feature"
status: "done"
title: "Activate a Project with exactly one authorized Folder"
v6_key: "7-1-activate-a-project-with-exactly-one-authorized-folder"
baseline_revision: "4ff81cd349336304bfd438cb5fd2a918f3affbc3"
---

# 7.1 · Activate a Project with exactly one authorized Folder

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

Closed on **2026-12-26** for the **bounded non-shipped SDK-writer source slice** only ([7.1-source-closure-receipt.json](../../../../implementation-artifacts/evidence/epic7/7.1-source-closure-receipt.json)), covering the accepted isolated capability (`540f3f65`), governed Folder-first hardening merge (`ea27e0ac`, G-6 run `50646958446` + source-only P1R), Q-4/Q-6 fixes (`50ce40b0`), and fresh verification on `4ff81cd3` (`736/736` Release, `751/751` Debug source, `6/6` two-replica Docker Dapr `1.19.3` + Redis). Preserves exact-SHA governed-entry records (`ea27e0ac`, `d29c3433`, `5a42aabc`) without extending exact-SHA G-6 qualification to later commits. G-4 persisted durable TRX rows (`fr-1`, `fr-19` via `6.1-P0`/Epic 8), live positive supplied-Folder FR-25 selection integration (Story 7.16 / `8.8-P3-H`), deployed writer cutover (Story 7.17), overall readiness (`NOT_READY`), and production release acceptance (Story 8.11) remain separate open gates.

## Requirement trace

The existing entry maps to R1, R6, R11, R12, R14, R16, R17 in the [epic requirements](../epic-users-complete-durable-project-decisions-and-recover-them.md#requirements). These links record scope, not acceptance.

## Verification

Verify Folder-first activation on the scoped SDK writer with restart/retry, authorization denial, and fencing evidence. Do not infer governed entry or release acceptance.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Bounded source-closure receipt](../../../../implementation-artifacts/evidence/epic7/7.1-source-closure-receipt.json) — accepted 2026-12-26 (`bounded-sdk-writer-source-slice`).
- [Governed hardening plan](../../../plan-7-1-governed-folder-first-activation.md) — `built` on `d29c3433`, merged in `ea27e0ac`; deferred Q-4/Q-6 closed in `50ce40b0`.
- [Hosted G-6 sign-off for ea27e0ac](../../../../implementation-artifacts/evidence/epic7/7.1-g6-sign-off-50646958446.json) · [Source-only P1R for ea27e0ac](../../../../implementation-artifacts/evidence/epic7/7.1-p1r-source-only-ea27e0ac.json)
- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-71-activate-a-project-with-exactly-one-authorized-folder)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [7-1-p2-owner-scope-proposals.md](../../../../implementation-artifacts/7-1-p2-owner-scope-proposals.md)
- [spec-7-1-activate-a-project-with-exactly-one-authorized-folder-2.md](../../../../implementation-artifacts/spec-7-1-activate-a-project-with-exactly-one-authorized-folder-2.md) — source record status done.
- [spec-7-1-activate-a-project-with-exactly-one-authorized-folder.md](../../../../implementation-artifacts/spec-7-1-activate-a-project-with-exactly-one-authorized-folder.md) — source record status done.
- [spec-7-1-p1-qualify-projects-creation-contracts.md](../../../../implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md) — source record status done.
- [spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md](../../../../implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md) — source record status done.
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-1, fr-8, fr-15, fr-19, fr-25, nfr-1, nfr-4.

## Provenance

- Local build records can report earlier or narrower status than the authoritative index. The migration carried the index status into this plan.
- Baseline not carried — competing explicitly recorded baselines. See the original build evidence.
