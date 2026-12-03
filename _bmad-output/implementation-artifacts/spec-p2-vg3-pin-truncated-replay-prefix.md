---
title: 'Pin truncated replay prefix reporting (P2-VG3)'
type: 'chore'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The truncated replay test could pass even if the SDK response lost the last applied sequence.

**Approach:** Assert both the conflict category and sequence of the committed prefix without relaxing the no-state assertion.

</frozen-after-approval>

## Implementation Notes

The processor regression now requires a conflict result with last applied sequence 1 and no state for a two-event history truncated after its valid first event.

The isolated CI=true Release package build passed with EventStore 5.8.0 and zero warnings or errors. All 18 ProjectsDomainProcessorTests passed with no skips.

## Review Triage Log

- The blind review found no concrete issue in the truncated replay assertion. The complete history remains the positive control.
