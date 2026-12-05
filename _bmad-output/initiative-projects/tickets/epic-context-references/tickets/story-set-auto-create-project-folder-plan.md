---
ticket: 4
type: "feature"
status: "done"
title: "Set & auto-create Project Folder"
v6_key: "2-4-set-auto-create-project-folder"
---

# 2.4 · Set & auto-create Project Folder

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

ProjectFolderSet records stable Folder identity + metadata (no file contents/unrestricted paths), the Project has exactly one Project Folder, replacing it happens only via an explicit update, and folder authorization remains delegated to Hexalith.Folders via the Folders ACL.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-24-set--auto-create-project-folder)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [2-4-set-auto-create-project-folder.md](../../../../implementation-artifacts/2-4-set-auto-create-project-folder.md)
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-8.

## Provenance

- Baseline not carried — no unambiguous recorded baseline verified in the repository. See the original build evidence.
