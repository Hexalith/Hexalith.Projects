---
ticket: 1
type: "feature"
status: "done"
title: "Context-assembly policy & allowlist"
v6_key: "3-1-context-assembly-policy-allowlist"
baseline_revision: "70f2ebe467053af8de2ef4efe77f5c4349709a9d"
---

# 3.1 · Context-assembly policy & allowlist

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

It is computed as an assembled read result (never a persisted aggregate), and a reference is included only when tenant + project + lifecycle + authorization + freshness all pass (allowlist inclusion).

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-31-context-assembly-policy--allowlist)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [3-1-context-assembly-policy-allowlist.md](../../../../implementation-artifacts/3-1-context-assembly-policy-allowlist.md)
