---
title: 'Distinguish Folder dependency failure from fresh replay paging gaps (DW-63 follow-up)'
type: 'bugfix'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The full-replay verification lane reports missing or duplicated Projects when a fresh lookup actually returned unavailable Folder visibility. Diagnose the retained failure, make the source and package replay oracles report availability separately from a complete-but-incorrect page, and keep both the owner deadlines and all existing qualification assertions.

</frozen-after-approval>

## Implementation Notes

- Local evidence directory `~/.local/state/hexalith-projects/dw-63-candidate-5.6.0/live-full-replay-retry/full-replay/` contains the failing `distributed.xml` and sanitized `list-admission-observations.jsonl`. Verified native failure receipt SHA-256 `38f8cf9db253771c469542713ade91b588b271ca7a0696926b940b806a871bac` and sanitized page-observation SHA-256 `d2dce2707a6411045a947eb343803d97536031ba3fa507fe4727996a57492171`. At `2026-11-25T13:39:13.2493475+00:00` the first read returned HTTP 200, Complete, one row and a continuation. At `2026-11-25T13:39:17.1471267+00:00` its continuation returned HTTP 200, Unavailable, zero rows and `FolderVisibility/Unavailable/FolderUnavailable`. The Project read handler stops on that Folder evidence before decoding the cursor or selecting a page. The old assertion therefore mislabeled admission failure as paging loss. The historical Folder transport/owner subtype is not recoverable from that admitted response. This is diagnostic classification, not a repair of the underlying cause of owner unavailability.
- The source and package fixtures now classify the fresh two-Tenant paging observation shared by `ReadBothTenantTruthAsync`. The first non-Complete page fails with a bounded admission category, while a Complete page with incorrect membership or continuation still fails its paging check. Independent pre-rebuild, retained-continuation and stale-cursor refusal probes are unchanged. No retry, raw identity or cursor disclosure, deadline change, or adjustment to distributed acceptance was introduced.

## Verification

- `CI=true dotnet build tests/Hexalith.Projects.Integration.Tests/Hexalith.Projects.Integration.Tests.csproj -c Release -m:1 --disable-build-servers --nologo --artifacts-path "$TMPDIR/artifacts"` passed with no warnings or errors. The built xUnit assembly passed all seven `SupportedProjectReplayPagingTests` with zero skips.
- Package-only Release build of `Hexalith.Projects.Server.Tests.csproj` under the same options passed with no warnings or errors. The built xUnit assembly passed all four `ChatbotCannotOpenOrListAProjectWhoseFolderCannotCurrentlyBeRead` producer controls with zero skips.
- The first mapped Debug Integration.Tests attempt enabled `SupportedProjectReadDistributed` but reported `CS2001` for the concurrently removed Folders source `FoldersDomainServiceSafeDenialExceptionHandler.cs`. The isolated retry uses the parent’s original recorded Folders gitlink rather than the mutable Folders checkout.
- Pinned isolated retry built `Hexalith.Projects.Integration.Tests.csproj` with the repository’s Debug source mapping, `-p:SupportedProjectReadDistributed=true`, `-m:1`, `--disable-build-servers`, and disposable outputs, with no warnings or errors. Direct xUnit execution selected `SupportedProjectReplayPagingTests` and `SupportedProjectReadConcurrencyTests` and passed all 22 cases, zero skips.
- The same pinned Debug snapshot built `Hexalith.Projects.Server.Tests.csproj` with no warnings or errors and passed all four producer controls, zero skips.
- The exact commit message passed the repository’s commitlint rules with no problems or warnings. `git diff --check` passed.

## Review Triage Log

- Relevant conditional compilation gap. Run the source test project with `-p:SupportedProjectReadDistributed=true` and select both the paging and source concurrency classes. The Release test alone does not compile the source-only fixture.
- Relevant scope clarification. This change only classifies the fresh two-Tenant paging observation. It leaves the pre-rebuild, retained-continuation and stale-cursor probes unchanged.
- Relevant producer contract check. The existing actual `ProjectReadQueryExecutor.ListAsync` test now pins the exact stale/unavailable Folder component contract. The gate runs before cursor decode, so it is also the producer for continuations. The source-only gateway fixture already checks owner transport refusals; duplicating its Dapr topology is not needed to pin the classifier’s fields.
