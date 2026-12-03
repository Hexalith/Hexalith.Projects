---
title: 'Validate typed replay rejection identity (P2-BH9 and P2-EC5)'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Typed rejection events without their required Tenant or Project identity could advance replay as successful no-ops.

**Approach:** Enforce each rejection contract's identity shape while preserving the optional Project identity on creation rejections and the reason-only ChatBot rejection.

</frozen-after-approval>

## Implementation Notes

Replay now rejects missing, malformed, duplicate or wrong-stream identities for typed rejection events, preserving genuine optional identities. A valid rejection advances the sequence without changing the reconstructed Project.

The new replay tests failed with the original processor. The isolated CI=true Release package build passed with EventStore 5.8.0 and zero warnings or errors. The two focused processor replay classes passed 26 tests with no failures or skips.

## Review Triage Log

- Fixed case-insensitive duplicate identity rejection, including keys for optional fields, so audit readers and replay cannot disagree about the selected value.
- Distinguished malformed identity from well-formed foreign identity.
- Added a real wire-serialized rejection after a populated prefix, proving state identity and retained prefix on failure.
