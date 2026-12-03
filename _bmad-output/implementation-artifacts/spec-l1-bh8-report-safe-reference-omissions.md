---
title: 'Report safe aggregate optional-reference omissions (L1-BH-8)'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** An `Include` rule without current owner evidence could leave the supported admission complete or retain a configured reference identity.

**Approach:** Report the existing aggregate optional-omission reason and a partial snapshot, without returning the omitted identity. Preserve required-reference failures, first-response authorization, and the retained assembler.

</frozen-after-approval>

## Implementation Notes

Supported admission omits unproven optional references and reports `Partial` with the existing `optional-omission` reason and context-refresh action. It removes the unproven identity from reference and diagnostic collections. Exact owner evidence still admits an eligible reference. This verifies the isolated SDK behavior, not production release acceptance.

The two focused CI=true Release project builds passed with EventStore 5.8.0 and zero warnings or errors. Direct xUnit execution passed 116 SDK handler tests and 41 domain tests with no skips or failures.

## Review Triage Log

- Added a mixed-kind control to guard exact identity by source kind and separate same-string opaque IDs. Covered the coexistence of aggregate and ordinary recovery advice. The mixed-kind control starts with a Pending Memory and verifies that the omission cannot survive in the exclusions or explanation even when the same opaque value is admitted for a different source kind.
