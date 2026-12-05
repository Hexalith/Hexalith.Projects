---
ticket: 2
type: "feature"
status: "done"
title: "Get Project Context"
v6_key: "3-2-get-project-context"
baseline_revision: "67beac6d2bee4db968608babc4cf84b540e44f43"
---

# 3.2 · Get Project Context

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

It returns Project Setup plus authorized references to conversations, the Project Folder, file references, and memories — tenant-scoped, authorization-filtered, references+metadata only.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-32-get-project-context)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [3-2-get-project-context.md](../../../../implementation-artifacts/3-2-get-project-context.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-16.
