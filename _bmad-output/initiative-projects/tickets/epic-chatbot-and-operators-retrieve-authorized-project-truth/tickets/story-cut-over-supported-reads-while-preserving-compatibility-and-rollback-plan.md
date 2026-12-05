---
ticket: 7
type: "feature"
status: "done"
title: "Cut over supported reads while preserving compatibility and rollback"
v6_key: "6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback"
baseline_revision: "c6541a305a420078b16dceaba47f36468022850b"
---

# 6.7 · Cut over supported reads while preserving compatibility and rollback

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

Read routing switches to supported models and remains reversible with legacy retained until Epic 8 release acceptance.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-67-cut-over-supported-reads-while-preserving-compatibility-and-rollback)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md](../../../../implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md) — source record status done.
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-16, fr-17, fr-19, fr-20, nfr-5, nfr-10.
