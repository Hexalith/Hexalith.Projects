---
title: 'Repair the release-package gate on Projects main'
type: bugfix
ticket: ''
created: '2026-12-13'
status: built
baseline_revision: 'd5266b652dd5cef2582ecdea0d2e8ae70b234dc0'
route: oneshot
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem.** The release-package fixtures in [CI run 49134299687](https://github.com/Hexalith/Hexalith.Projects/actions/runs/49134299687) fail when targeting an obsolete mTLS importer and when verifying the PackageMode EventStore revision.

**Approach.** Retain direct checkout, explicit mapping, sibling-only refusal, and missing-mapping refusal for each importing AppHost. Align the PackageMode gitlink, central package selection, and release manifest with the published [EventStore 7.0.0 release](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v7.0.0). Open a draft PR from a fresh origin/main worktree. Preserve the original planning edits and governed Story 7.1 entry.

**Success signal.** All release-package fixtures pass under `run-with-temp` on the patch candidate. The production-authority index passes and the governed Story 7.1 entry continues to refuse the unqualified checkout.

</frozen-after-approval>

## Implementation Notes

The oneshot route covers one fixture edit and one gitlink. Risk is medium because the PackageMode checkout supplies source for the package-mode gateway. The fixed acceptance record, upstream release tag, and previous Projects alignment (`9dade3284acc5895fd244565e16434500bd20580`) independently agree on the revision.

- Reproduced both CI failures on the baseline. `git grep` found direct imports in `src/Hexalith.Projects.AppHost/Hexalith.Projects.AppHost.csproj` and `tests/Hexalith.Projects.PackageFixtures.AppHost/Hexalith.Projects.PackageFixtures.AppHost.csproj`. Commit `e9476479148eb86e6f7536cb97e6e5158e8de112` removed the Integration.Tests import. Removed that case and updated the docstring while keeping the original four assertions for both AppHosts.
- Restored `references/Hexalith.EventStore.PackageMode` to `b100b81c756c257dd3b58fe21a465890323d1680` and verified GitHub resolves the published `v5.8.0` tag to the same revision. The source-mode checkout keeps its separate gitlink.
- The review worktree holds the unstaged changes. The test reads the index, so verification applies the product patch to a separate index in a disposable clone before running the fixtures. The Hexalith baseline was read from the original workspace's root-declared AI.Tools checkout at `fbd7d5b2b6ca3d3812e85b34962ff50871958771`, the same pin as the review worktree.
- The disposable candidate passed all 49 release-package tests and the authority index and membership checks. The governed start check refused the candidate at the expected exact-revision check. The original workspace planning hashes matched before and after.
- The exact-source and byte-exact sign-off Story 7.1 tests also passed. The review patch applies with `git apply --index --whitespace=error` from the baseline.

## Plan Change Log

- The user selected EventStore 7.0.0 while preparing the PR. Its Git tag and publication receipt agree on `699d7c58e0780b0ff72fee397fda14d116a5def9`, replacing the earlier release-package target. NuGet published the relevant SDK coordinates. The package-mode MSBuild selection and dependency manifest now match the requested release. The manifest also records Commons.UniqueIds 3.0.8 and McpCli.Abstractions 6.0.0 from the existing Builds catalog.
- The release build exposed a duplicate `Microsoft.Bcl.Cryptography` declaration. The Projects override now replaces the catalog item and retains version 11.0.1. The Release build of all six packable projects, 49 release-package fixtures, 91 authority tests, and workflow policy check passed.

## Review Triage Log

- Quick review found one issue with the internal review snapshot. Verdict false for the deliverable. The skill includes untracked files in its internal snapshot, including this plan. `git apply --stat` verified that the supplied product patch contains only the fixture and PackageMode gitlink, and `cmp` verified it matches the tracked worktree diff.

## Verification

- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_release_package_tools.py -v` on a clean review candidate with the patch applied to its index.
- `python3 tools/planning/validate_production_authority.py --validate-index` and `python3 tools/planning/validate_production_authority.py --story-id 7.1` pass.
- `python3 tools/planning/validate_production_authority.py --start-story 7.1` refuses the candidate because its Projects revision differs from the qualified revision.
- `git diff --check HEAD` passes. The patch contains the fixture and PackageMode pin. The original workspace planning files retain their starting checksums.
