---
ticket: 1
type: "feature"
status: "done"
title: "Conversation Reference Read ACL (Projects → Conversations)"
v6_key: "2-1-conversation-reference-read-acl"
---

# 2.1 · Conversation Reference Read ACL (Projects → Conversations)

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

It returns a Projects-shaped ProjectConversationsPage (not Conversations' ConversationListResult), and Hexalith.Conversations.* types appear only inside the ACL — never in Projects domain/projection/UI/contract code.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-21-conversation-reference-read-acl-projects--conversations)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [2-1-conversation-reference-read-acl.md](../../../../implementation-artifacts/2-1-conversation-reference-read-acl.md)

## Provenance

- Baseline not carried — no unambiguous recorded baseline verified in the repository. See the original build evidence.
