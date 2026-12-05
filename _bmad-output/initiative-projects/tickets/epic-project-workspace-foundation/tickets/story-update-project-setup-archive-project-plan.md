---
ticket: 8
type: "feature"
status: "done"
title: "Update Project Setup & Archive Project"
v6_key: "1-8-update-project-setup-archive-project"
---

# 1.8 · Update Project Setup & Archive Project

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

ProjectSetupUpdated is emitted; setup may include project goals, user-facing instructions, preferred/excluded context sources, and conversation-start defaults; updates are durable and additive/serialization-tolerant.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-18-update-project-setup--archive-project)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [1-8-update-project-setup-archive-project.md](../../../../implementation-artifacts/1-8-update-project-setup-archive-project.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-3, fr-4, fr-19.

## Provenance

- Baseline not carried — no unambiguous recorded baseline verified in the repository. See the original build evidence.
