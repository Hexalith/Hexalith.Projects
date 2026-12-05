---
ticket: 8
type: "refactor"
status: "done"
title: "Split Hexalith.Projects.UI.Contracts from the packable Contracts package"
v6_key: "6-8-split-hexalith-projects-ui-contracts-from-contracts"
baseline_revision: "6bea95a379b6ab38d6ad71792da743072164ce3e"
---

# 6.8 · Split Hexalith.Projects.UI.Contracts from the packable Contracts package

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

Those references, the FrontComposer projection/descriptor types and the badge mapping move to a new non-packable Hexalith.Projects.UI.Contracts project that depends inward on Hexalith.Projects.Contracts only.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-68-split-hexalithprojectsuicontracts-from-the-packable-contracts-package)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [spec-6-8-split-hexalith-projects-ui-contracts-from-contracts.md](../../../../implementation-artifacts/spec-6-8-split-hexalith-projects-ui-contracts-from-contracts.md) — source record status done.
