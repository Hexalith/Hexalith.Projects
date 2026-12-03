---
title: 'Bind package declaration validation to the source commit (P2-BH10)'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Source-pinned candidate checks could read the working declaration while publication checked committed bytes.

**Approach:** Read the declaration from the same exact Git source object in both paths and fail closed when it is unavailable.

</frozen-after-approval>

## Implementation Notes

Candidate validation now reads the declaration from its explicit source SHA or resolved HEAD, using the same immutable Git object lookup as publication. Tests cover dirty declarations, replaced objects, and missing committed declarations.

The release tooling and workflow suites passed all 64 tests. The 13 focused candidate and publication tests also passed with inherited Git signing enabled.

## Review Triage Log

- Fixed exact-object resolution by disabling replacement refs. The real Git regression failed before that fix.
- Added a no-fallback control for a missing committed declaration and prevented inherited Git signing from breaking synthetic commits.
