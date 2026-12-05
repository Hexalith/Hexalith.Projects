---
ticket: 6
type: "feature"
status: "done"
title: "Inspect Projects through an authenticated CLI read surface"
v6_key: "6-6-inspect-projects-through-an-authenticated-cli-read-surface"
baseline_revision: "ce71717a965eb21454b3e13068b9072404dac5f5"
---

# 6.6 · Inspect Projects through an authenticated CLI read surface

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. DW-55 and Story 6.8 remain the source prerequisites. The legacy module CLI/MCP surfaces are compatibility-only.

## Verification

McpCli returns one identical safe 404 error with no payload or remote detail, and exits 2.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-66-inspect-projects-through-an-authenticated-cli-read-surface)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md](../../../../implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md) — source record status done.
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-21, fr-22.
