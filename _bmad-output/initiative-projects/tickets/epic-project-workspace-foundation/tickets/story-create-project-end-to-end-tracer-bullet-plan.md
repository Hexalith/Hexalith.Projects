---
ticket: 4
type: "feature"
status: "done"
title: "Create Project (end-to-end tracer bullet)"
v6_key: "1-4-create-project-end-to-end-tracer-bullet"
---

# 1.4 · Create Project (end-to-end tracer bullet)

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

ProjectAggregate.Handle emits ProjectCreated (pure, persist-then-publish), Apply sets lifecycle Active, and ProjectListProjection/ProjectDetailProjection reflect it after projection update.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-14-create-project-end-to-end-tracer-bullet)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [1-4-create-project-end-to-end-tracer-bullet.md](../../../../implementation-artifacts/1-4-create-project-end-to-end-tracer-bullet.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-1, fr-19.

## Provenance

- Baseline not carried — no unambiguous recorded baseline verified in the repository. See the original build evidence.
