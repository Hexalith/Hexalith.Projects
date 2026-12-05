---
ticket: 5
type: "feature"
status: "done"
title: "Link/Unlink File Reference"
v6_key: "2-5-link-unlink-file-reference"
baseline_revision: "21da98fd8fd8ebc7f10ae152f232fc0f0f52f2e8"
---

# 2.5 · Link/Unlink File Reference

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

FileReferenceLinked records stable File identity + metadata, file references are optional and do not replace the Project Folder, authorization remains delegated to Hexalith.Folders, and the reference index is extended.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-25-linkunlink-file-reference)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [2-5-link-unlink-file-reference.md](../../../../implementation-artifacts/2-5-link-unlink-file-reference.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-9, fr-11.
