---
ticket: 12
type: "chore"
status: "done"
title: "Live AppHost operational-console verification"
v6_key: "5-12-live-apphost-operational-console-verification"
baseline_revision: "f03a8d6deb28dbc60062e176ab5813114d5a0ca3"
---

# 5.12 · Live AppHost operational-console verification

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

It uses root-declared submodules only, aligns its AppHost SDK with the shared Aspire hosting version, and never requires nested submodule initialization.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-512-live-apphost-operational-console-verification)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [spec-5-12-live-apphost-operational-console-verification.md](../../../../implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md) — source record status done.
