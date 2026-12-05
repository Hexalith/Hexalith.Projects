---
ticket: 2
type: "feature"
status: "done"
title: "Retrieve Conversation-start setup with admission truth"
v6_key: "6-2-retrieve-conversation-start-setup-with-admission-truth"
baseline_revision: "5fe125ee62fe5b88e8149e79d7a1c24a4835cefb"
---

# 6.2 · Retrieve Conversation-start setup with admission truth

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

Conversations must return current native membership for the named Conversation in the requested Project and Tenant under the original actor and any delegation.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-62-retrieve-conversation-start-setup-with-admission-truth)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md](../../../../implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md) — source record status done.
- [spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md](../../../../implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md) — source record status awaiting-operator.
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-20.

## Provenance

- Local build records can report earlier or narrower status than the authoritative index. The migration carried the index status into this plan.
