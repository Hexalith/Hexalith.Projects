---
title: 'Verify the Story 7.1 G-6 policy against the accepted Builds catalog'
type: 'bugfix'
created: '2026-12-01'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: ['{project-root}/_bmad-output/specs/spec-6-1-p1r-revalidation-owner-acceptance/qualification-contract.md']
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The successor G-6 policy test fails when the root Builds checkout advances because it hashes that checkout against the fixed P1R release record. Validate the policy against the catalog at the immutable revision named in the P1R record. The governed runtime preflight still requires the live execution catalog and source mapping to match the accepted result.

</frozen-after-approval>

## Implementation Notes

- The policy fixture reads `selected.builds_revision` from the fixed P1R record and checks the catalog at that Git revision. A fresh Builds clone contains both the pinned commit and the current Projects gitlink. The pinned catalog hashes to `d25b71e2f55c3bf2afd5e78424516831d933b2f3f550c4120597d9b56ca91519`.
- At Projects revision `438258d8a5c8ea8c1d871f2afba807779c1b70dc`, `run-with-temp python3 -m unittest tests/tools/test_current_g6_policy.py` reported one failure in six tests. The Builds checkout catalog hashed to `e167d8f9783c99d782eb05507f2f88122aa45c54e329c3171619fc0fa9a09550`. CI run `46602237027` reported the same failure.
- `run-with-temp python3 -m unittest tests/tools/test_run_g6_ci_gate.py tests/tools/test_current_g6_policy.py tests/tools/test_install_g6_current_tools.py tests/tools/test_run_g6_current.py tests/tools/test_production_authority_guard.py` passed 105 tests, including the live-runner preflight controls for a mismatched execution catalog and source mapping. `run-with-temp python3 tools/planning/validate_production_authority.py --validate-index` also passed.
- The user approved proceeding with G-6. The current workflow still selects Dapr `1.19.1`, the direct EventStore gitlink differs from the accepted release, and the current Platform source lacks the matching Builds catalog and EventStore intake. These inputs leave the governed source and execution approval pending.

## Review Triage Log

- Low, patched. Recorded the original failure and the commands that verified the fix.
- Low, rejected. A checkout without the pinned Git object reports the full Git command and revision. The CI submodule checkout fetches Builds history, and a fresh clone from its origin verified the object and catalog digest.
