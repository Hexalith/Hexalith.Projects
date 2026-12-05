---
ticket: 7
type: "feature"
status: "done"
title: "Link/Unlink Memory"
v6_key: "2-7-link-unlink-memory"
baseline_revision: "0058ac35de777da6130803f620c7938d99979feb"
---

# 2.7 · Link/Unlink Memory

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

MemoryLinked records stable Memory identity + metadata (no payload copy), authorization remains delegated to Hexalith.Memories via the Memories ACL, and the reference index is extended.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-27-linkunlink-memory)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [2-7-link-unlink-memory.md](../../../../implementation-artifacts/2-7-link-unlink-memory.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-10, fr-11.
