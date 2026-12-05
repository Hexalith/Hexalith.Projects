---
ticket: 1
type: "feature"
status: "done"
title: "Resolution engine (compute-on-demand)"
v6_key: "4-1-resolution-engine-compute-on-demand"
baseline_revision: "9727968a754a2682e40261a45a4544cde44f60a7"
---

# 4.1 · Resolution engine (compute-on-demand)

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

It returns a Resolution Result of NoMatch, SingleCandidate, or MultipleCandidates, and each candidate carries one or more reason codes from the shared vocabulary (ConversationLinked, ProjectFolderMatched, FileReferenceMatched, MemoryMatched, MetadataMatched).

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-41-resolution-engine-compute-on-demand)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [4-1-resolution-engine-compute-on-demand.md](../../../../implementation-artifacts/4-1-resolution-engine-compute-on-demand.md)
