---
title: 'Align the Aspire package family and live AppHosts on 17.0.1'
type: 'bugfix'
created: '2026-12-04'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: '6dc424f3c19b6aa1e81aaedd8a57f151c50c8f71'
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

The grouped Dependabot update raised `Aspire.Hosting` and `Aspire.Hosting.AppHost` independently of the twelve SDK selections recorded by Builds. Align the live first-party Aspire package and toolchain cohort on the latest shared stable NuGet version, `17.0.1`, without weakening the alignment rule.

## Boundaries & Constraints

- Use the matching Keycloak prerelease `17.0.1-preview.1.26602.2`, since that integration has no stable package. Preserve the existing third-party CommunityToolkit Dapr selection and unrelated dependencies.
- Keep archived G-6 approvals, pinned evidence, release receipts, and replay inputs intact. A live 17.0.1 candidate may not be presented as a qualified tuple.
- Keep current AppHost topology and APIs. Do not migrate to the new AppHost model. Do not push, merge, or delete remote branches in this task.
- User selected the recommendation to stage and verify the whole 17.0.1 candidate only in disposable checkouts, preserving the approved live G-6 lane. Do not edit the existing owner checkouts or create commits or branches in them. Put the candidate diffs, the Builds Git bundle retaining audit provenance, verification logs and a handoff README under the ignored `artifacts/aspire-17.0.1-candidate/` path in Projects. No successor G-6 policy or live cutover is authorized.

</frozen-after-approval>

## Code Map

- Builds: `Props/Directory.Packages.props`, `Tools/package-version-exceptions.json`, `Tools/package-version-audit.json`. The catalog controls the first-party family. The exception validator enforces exact Hosting/SDK equality. The official audit requires a clean committed catalog and records that commit.
- The exception inventory enumerates two Projects AppHosts and one each in ChatBot, Conversations, EventStore, Folders, FrontComposer, McpCli, Memories, Parties, Tenants and Timesheets. ChatBot and Timesheets are sibling owner checkouts, not Projects submodules. EventStore.PackageMode duplicates EventStore; change the owning source once and include the duplicate in verification. Platform's file AppHost is separate.
- Projects' scheduled live tools use `.github/workflows/ci.yml` and `tests/tools/run-ci-workflow-gates.ps1`. Consumer `aspire.config.json` files, install workflows and local CPM overrides can independently pin the version. Conversation compatibility lockfiles are generated inputs; don't search-and-replace them.
- Projects' `tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json` and `g6-execution-catalog-override-2026-12-03.json` bind the approval. Builds' `Tools/g6_current.py` also reads the actual Projects AppHost and workflow versions; if they change, the current lane rejects the resulting tuple.
- The sibling roots are `../chatbot` and `../timesheets`. Use existing repositories as read-only sources. Follow their own Git and baseline guidance. Use `run-with-temp` for clones and builds, no nested submodule initialization, preserve user work. Verify the twelve listed real pins explicitly; the umbrella-wide exception scanner is already red for unrelated fixtures, so do not edit the scanner or historical inputs to make it pass. Validate the CLI pin and a representative restore where feasible. Temporary audit provenance commits must pass the Builds pinned message validator.

## Tasks & Acceptance

- [x] Update the Builds stable first-party Aspire selections, SDK selection, Keycloak preview, and all twelve recorded SDK versions. Regenerate the Aspire family audit from the exact candidate catalog commit in a disposable full-history clone. Preserve the candidate commit and audit together if needed for handoff, since an audit for a discarded commit is not publishable.
- [x] Update active owner AppHost, CLI and overriding package pins, including the sibling ChatBot and Timesheets paths and Platform's `apphost.cs`. Update project-owned live workflow expectations and regenerate affected compatibility locks using their owning restore commands. Keep package baseline and published evidence inputs unchanged.
- [x] Verify actual paths against the Builds inventory. Use an isolated workspace with canonical repository names or per-owner checks to cover both the external entries and the duplicate EventStore checkout. Run ordinary live restores or focused builds using the candidate catalog and check that G-6 still distinguishes its approved version from the new live candidate.

Given the live candidate, when the catalog and exception checks run, then all twelve recorded SDK selections and Hosting agree at 17.0.1 and the audit validates against the owning candidate revision.

Given a consumer on the live path, when its effective inputs are evaluated, then it resolves the aligned first-party cohort without downgrades or stale SDK/CLI overrides. Given an archived qualification input, when checked, then it is unchanged and no 17.0.1 qualification is claimed.

## Implementation Notes

- The [candidate handoff](../../artifacts/aspire-17.0.1-candidate/README.md) records bundle provenance, owner bases, and verification logs. The candidate built five AppHosts, and the G-6 negative control rejected 17.0.1. The published Conversations product source mapper and checksum-pinned McpCli runtime profile remain separately unverified for the new version. No live owner package or policy files were edited.
- Review corrections passed the pinned Platform directive check, two Parties C# tests, the Parties Python discovery test, patch applicability, and all artifact checksums. The Builds bundle was independently cloned and the audit passed again for 337 packages and 158 families. The approved scope keeps the live repositories uncommitted and unchanged.

## Spec Change Log

## Review Triage Log

| Finding | Verdict | Evidence and route |
|---|---|---|
| Shared Builds native CLI | medium | The installer still requires an authenticated 17.0.0 archive and embedded bundle. Defer the checksum-profile migration, record as a cutover prerequisite. |
| Conversations template | high | The exact parity test fails against the unchanged Platform gitlink. Patch the handoff to preserve this pinned fixture until both prerequisite gitlinks move. |
| Conversations ordinary lock restore | medium | The nested Builds gitlink still selects 17.0.0. Patch candidate replay instructions to make the tested catalog wiring explicit. |
| FrontComposer governance | medium | Its nested Builds checkout takes precedence over the sibling. Document how to select the candidate without claiming owner-pinned CI parity. |
| Parties reusable CI workflow | medium | The currently referenced Builds workflow still installs 17.0.0. Defer its rollout and note the pinned dependency. |
| Parties Python discovery | medium | Executing the test file directly did not invoke unittest. Run discovery and replace the log. |
| Platform and Memories published run/debug | medium | Standalone restore does not exercise the published tool's exact CLI selection. Defer the pairing and document its gate. |
| Scratch replay | medium | The initial README only reproduced the Builds audit. Document owner bases and targeted scratch catalog wiring. |
| Broad scanner attribution | low | A prior local baseline shows 69 findings, but the canonical layout is not identical. Narrow the claim to observed results. |
| Timesheets setup version wording | medium | Bumping the published-tool instructions without a matching tool would mislead. Remove the candidate README change, preserve synchronized agent guidance. |
| Parties patch-level test | medium | The prefix test accepts 17.0.10. Check exact first-party versions and the exact Keycloak prerelease. |
| McpCli separately qualified route | medium | The active runner rejects any version other than 17.0.0 before running the AppHost. Defer successor profile and record why. |
| Verification gap in shared CI setup | medium | Mocked installer and runner tests don't exercise shared CI against the new package. Defer until a verifiable successor archive exists. |
| Verified template fixture failure | high | Disposable parity run confirmed the mismatch at the pinned Platform revision. Same deferred pinned fixture change as above. |
| FrontComposer direct catalog precedence | medium | Checked-in nested Builds pin still selects 17.0.0. Explicitly document standalone prerequisite and candidate scratch override. |
| Parties Dapr false rejection | medium | The assertion selects the intentionally preserved Dapr prerelease. Test it separately from first-party Aspire. |
| Parties current documentation fitness | medium | The tested architecture/index/overview text still describes 17.0.0. Update maintained AppHost descriptions only, preserve published tool instructions. |

## Verification

- Builds `Tools/validate-central-package-versions.ps1`, `Tools/test-authoritative-package-catalog.ps1`, `Tools/test-aspire-apphost-catalog-reference.py` (adapt exact expected catalog result), `Tools/validate-package-version-audit.ps1`, `Tools/validate-package-version-exceptions.ps1` with explicit inventory and catalog paths, and its regression test.
- Run the Projects workflow gate and targeted G-6 policy tests. Validate package restores and at least one representative AppHost build in isolated scratch space with NuGet auditing unchanged. Log any limitation that prevents proving parity.
