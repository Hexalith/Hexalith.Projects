---
ticket: 1
type: "feature"
status: "ready-for-dev"
title: "Activate a Project with exactly one authorized Folder"
v6_key: "7-1-activate-a-project-with-exactly-one-authorized-folder"
---

# 7.1 · Activate a Project with exactly one authorized Folder

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **ready-for-dev**. Ready for isolated SDK-writer entry only. Governed entry remains gated by matching G-6. Preserve the exact accepted P1R scope, 7.1-P1/P2 and DW-63 evidence, and separate G-4 and 7.16 closure gates. Do not turn 7.16 into an entry dependency on the whole story.

## Requirement trace

The existing entry maps to R1, R6, R11, R12, R14, R16, R17 in the [epic requirements](../epic-users-complete-durable-project-decisions-and-recover-them.md#requirements). These links record scope, not acceptance.

## Verification

Verify Folder-first activation on the scoped SDK writer with restart/retry, authorization denial, and fencing evidence. Do not infer governed entry or release acceptance.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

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
