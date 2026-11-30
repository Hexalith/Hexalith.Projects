---
title: 'Complete deferred Builds qualification follow-ups'
type: 'chore'
created: '2026-11-30'
status: 'in-progress'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: '42528ac6c42545ecddec50211b52c59289aba52c'
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Complete eligible follow-ups under Hexalith.Builds Module CLI and qualification tooling. Start with DW-75, the highest-priority unresolved eligible item. Use seven as the target, as repeated in the request. Stop at the end of this sibling group if it offers fewer than seven verified completions.

## Boundaries & Constraints

Assign each implementation to its own agent. Commit each verified item in its owning repository with its ledger ID in the message. Keep package auditing and existing qualification requirements. Record skipped or blocked items and cite their evidence. Run the full applicable build and tests, commit gate fixes separately, and commit the ledger update after verification. Publish verified commits to the owning `main` branches and record any verified submodule advance in a separate Projects commit.

</frozen-after-approval>

## Code Map

- `deferred-work.md` in this directory is the ledger. `spec-next-actionable-deferred-work.md` documents the earlier incomplete DW-75 attempt and related dispositions.
- `references/Hexalith.Builds/test/Hexalith.Builds.Module.Tests/Workspace/WorkspaceCommandModeTests.cs` contains the six public plan-capture cases, including the five-second `test, null` failure. The assertion consumes the captured plan while discarding the public command outcome. Neighboring composition fixtures define expected readiness, cancellation and cleanup behavior.
- The current Builds `Tools/G4PackageQualification.functions.ps1` and `Tools/test-g4-tool-package-contracts.ps1` own active package inventory paths. The previously prepared patch also refers to an artifact-validator script that was removed.
- `Directory.Packages.props` pins Module CLI at 6.11.3, the nearest first-parent released Builds tag on the recorded gitlink. `.config/dotnet-tools.json` needs the matching Evidence CLI. The planning matrix and Builds Evidence CLI tests define validation inputs and outcomes.

## Tasks & Acceptance

- [ ] DW-75. Exercise the public `run` and `test` mode cases in a full local Builds qualification run. Verify the expected command outcome and captured plan for each case. Settle the carried hidden-file patch against the active inventory code and test an actual hidden fixture if the defect remains.
- [x] DW-105. Verify the Module CLI pin against the Builds selection, pin the matching Evidence CLI, restore the manifest and verify evidence validation from the Projects root.
- [x] Recheck the remaining tooling siblings in ledger order. Verify any independently actionable entry through its normal path. Report concrete reasons for any shortfall.
- [ ] Run the full applicable Builds and Projects build and test suites. Verify package consumer references. Commit independent gate fixes and rerun the affected full gates before recording closure and publishing.

## Implementation Notes

The current Projects CI package dependency manifest still expects Commons.UniqueIds 3.0.4 and McpCli.Abstractions 5.0.0, compared with effective resolution 3.0.5 and 5.0.1. G-6 separately reports an unsupported FrontComposer/EventStore source cohort.

The managed browser baseline stopped before app startup at FrontComposer's EventStore 5.8.0 guard. A disposable candidate qualified the 5.8.0 selection, built the Debug Projects AppHost, and reached the Chromium smoke run. Seven of eight smoke tests passed with zero skips. The protected Project token-relay case could not find `project-detail-name`. The current runner supplies no exact-revision `Projects:Reads` receipt, so the primary Projects pages default to `Unavailable`. The existing Epic 8 managed UI coverage entry records this gap. Both runs verified cleanup. The user chose to keep the approved batch scope when offered the separate managed UI qualification work.

DW-75 now checks the real public CLI outcome, the captured mapping and teardown across six `run` and `test` cases. All six passed, as did the real hidden fixture and modified-byte controls. The inventory found all 326 Git-tracked paths. The first full Builds run compiled the Release solution with zero warnings and errors and reported 3,555 passed and 16 environment-dependent skips. The packaged loader then failed when strict PowerShell attempted to read a child item that was absent from some MSBuild item groups.

Builds commit `898a472fd689336d38f08058c67e0de01dd29e12` fixes the packaged loader. A separate diagnostic passed the loader, the packaged seed HTTP checks and the installed-tool controls. Its inventory contains 55 evidence entries and 326 tracked fixture files. The diagnostic omitted its source stage because the earlier full run exercised source tests. It is partial qualification evidence.

The next full run passed the build and failed only `BatchArchivesEachEntriesInspectedFunctionalObservationsAsync` in Module.Tests. Report inspection and archival failed under its one-second fixture bounds. Builds commit `26bd3c59a8e1c23bbfaafbfb2d23224534686552` gives that success fixture ten seconds. The archive case and all six DW-75 cases passed in a focused rerun.

The final clean `test-g4-tool-package-contracts.ps1 -Version 0.0.0-dw75.5 -RequireControls -RetainPackageDirectory` run built successfully with zero warnings and errors. Evidence.Tests passed 191 cases. Module.Tests reported 3,362 passes, one failure and four environment-dependent skips. The failure was the `durable-file` case of `ArchiveRejectsChildCreatedParentAndFileLinksAsync`, which reported `HXT002` and `HXT008`. All five cases passed on the single focused rerun. This intermittent companion test blocks the combined qualification receipt. The packaged controls passed in the separate diagnostic.

FrontComposer commit `576a8f1ed1d46ad7967d62e3edea39adf1bb9f1a` addresses the independent umbrella catalog build failure. The focused control verifies the accepted 5.8.0 catalog and rejects mismatched or unsupported choices. The Projects managed UI gate still requires the revision-specific route evidence described above.

The Builds implementation commit is `052bc48b1d3fa0be5c88564183bbde51042fbf46`. Projects commit `06116c4f71310db8757158b4726ce6e61013f653` pins Evidence CLI 6.11.3. Manifest restore and an upstream passing evidence fixture exited zero. The tracked Projects matrix exited six and reported seven existing release-evidence diagnostics. The separately committed package-manifest repair `3470526dab919033aa2dad240fc77866dd7adf41` passed all six package inspections, isolated consumer builds and 46 focused tooling checks. The Projects Release rebuild and all 3,433 .NET tests passed again with no skips. The 527 general tooling checks, 88 BMAD tooling controls and seven standalone browser smoke checks also passed.

The selected group yielded two implementation commits and a shortfall of five. DW-105 passed its item-level verification. DW-75 passed its focused tests and the packaged diagnostic and remains pending a complete qualification receipt. The failed managed browser and Builds gates hold the ledger update and publication. There are 39 open numbered entries and 67 legacy items without a completed disposition.

### Priority and sibling dispositions

| Entry | Disposition |
| --- | --- |
| DW-48 | Blocked. Conversation-start still needs authoritative source head and rebuild provenance tied to the detail row. The current response watermark alone supplies the observed sequence. |
| DW-36 | Already addressed. The installed cleanup stages the batch in quarantine and rolls back a failed staging move. Durable recovery after final deletion is tracked separately. |
| DW-54 | Blocked. The accepted cutover preserves v1. A normalized successor requires the contract owner’s version decision. |
| DW-64 | Obsolete. Both concurrent commits are in published history. The entry records an event without a remaining code defect. |
| DW-34 | Superseded by the accepted historical EventStore 3.110.0 and Builds 4.29.1 baseline. |
| DW-72 | Blocked on the Test Architect’s evidence-retention decision. |
| DW-74 | Already resolved. The pinned Builds lock no longer bundles the vulnerable publishing chain, and `npm audit --package-lock-only --json` reported zero advisories. |
| DW-77 | Blocked on a coherent owner tuple. Platform `v2.14.0` records Builds `f7e99f15ad917e8de527400058f05f4f963ded51`, while Projects records `dd4b4864bc44cdde05e9273b1654eeaef56befde`. |
| DW-101 | Blocked on CiCd approval and qualifying G-6 evidence on Dapr 1.19.2, or an owner-recorded risk acceptance. |
| Historical G-4 CI lane and pin wording | The Dapr 1.18 cohort is obsolete. `SupportedPlatformPins` now describes the frozen v1 package pin. |
| Cross-platform runner cleanup | Native Windows and macOS discovery is present. The Windows external stop still waits before killing, and this Linux checkout cannot verify a graceful Windows process stop. |
| AppHost-side diagnostics | Already addressed by bounded writer cutover, readiness evidence and independent stdin stopping. Owners added specific failure paths for cutover, blocked stdin and startup probes. |
| Package-audit xUnit row and 3.110 preview pair | The audit distinguishes the package consumers. The current toolchain supersedes the historical preview pair. |
| G-6 line-ending reproducibility | Blocked on a Builds source-fingerprint contract change. Current qualification binds actual bytes and disables reuse. |

## Spec Change Log

## Review Triage Log

## Verification

- Run the Builds and Projects `.slnx` builds and individually run the test projects. Use the Projects tooling and browser gates applicable to the final source. Retain logs outside disposable workspaces.
- Run the repository commit validator on each exact message. Fetch and verify each `main` branch before pushing, then verify the published commit identities.
