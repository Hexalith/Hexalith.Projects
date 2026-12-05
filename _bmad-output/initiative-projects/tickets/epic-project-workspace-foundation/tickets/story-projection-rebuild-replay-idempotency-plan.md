---
ticket: 5
type: "feature"
status: "done"
title: "Projection rebuild/replay & idempotency"
v6_key: "1-5-projection-rebuild-replay-idempotency"
---

# 1.5 · Projection rebuild/replay & idempotency

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

The rebuilt state is identical to the incrementally-applied state (same events → same state) and rebuild is a tested, repeatable operation.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-15-projection-rebuildreplay--idempotency)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [1-5-projection-rebuild-replay-idempotency.md](../../../../implementation-artifacts/1-5-projection-rebuild-replay-idempotency.md)

## Provenance

- Baseline not carried — no unambiguous recorded baseline verified in the repository. See the original build evidence.
