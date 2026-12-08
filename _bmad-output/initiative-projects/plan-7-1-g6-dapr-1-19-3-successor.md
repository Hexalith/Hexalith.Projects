---
title: 'Prepare tracked Dapr 1.19.3 G-6 successor commit for Story 7.1 main qualification'
type: chore
ticket: ''
created: '2026-12-08'
status: built
baseline_revision: '37979b7767a733698fc5cce72a5cbf8f5f5179fb'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md
  - _bmad-output/initiative-projects/plan-g6-dapr-1-19-3.md
  - tools/qualification/selections/README.md
  - ../platform-projects-7-1-publication-evidence/plan.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Projects `main` has the opt-in governed Dapr 1.19.3 G-6 harness, but `references/Hexalith.Platform` still points to `806982ba` (whose four AppHost package pins fail the Aspire 17.0.1 Builds audit) and no tracked Builds v1 successor policy or `tools/qualification/selections/<name>.json` exists.

**Approach:** Advance only the `references/Hexalith.Platform` gitlink to published qualification candidate `21de2beb1fc2980813f5781ac5d3a0e530300ba3`, add the dated Builds v1 successor policy and tracked selection manifest with an owner-approved `controlPlaneBase` and verified provenance digests, and pass all local Builds package/graph, G-6 policy/gate, workflow-policy, and production-authority index checks. Success signal: zero direct-pin/graph issues against the live tuple, all targeted G-6/workflow/authority gates green, and historical policy/release/acceptance untouched.

## Boundaries & Constraints

**Always:**
- Advance only `references/Hexalith.Platform` to `21de2beb1fc2980813f5781ac5d3a0e530300ba3` (`qualification/projects-7-1-aspire-alignment`), keeping all other root gitlinks and nested submodules untouched.
- Keep Projects Builds (`d7dac156`), Platform-selected Builds catalog (`b8ef4c25`), CI execution SHA (`6ad5854a`), and Dapr archive authority (`66bafeb0`) as distinct verified identities.
- Preserve `tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json`, `.github/workflows/ci.yml` default policy, `.github/workflows/release.yml`, `_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json`, and `5a42aabc` acceptance byte-for-byte.
- **Owner decisions locked (2026-12-08T10:05:46Z, Jérôme Piquot):**
  1. `controlPlaneBase`: `gcr.io/distroless/static-debian13@sha256:89e00a7e78df216bcbf495e7f43135f03ddbd3e98024a4104731872d6c8cf3c6` (`static-debian13:nonroot`, single-arch `linux/amd64` manifest digest, live-verified with Placement & Scheduler 1.19.3 and writable `/tmp/g6-scheduler`).
  2. Successor policy & selection paths: `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` and `tools/qualification/selections/2026-12-08-dapr-runtime-1193.json`, with `approval.decision: "approved"`, `approvedBy: "Jérôme Piquot"`, `approvedAtUtc: "2026-12-08T10:05:46Z"`, `exceptions.communityToolkitAspireDapr: "approved-prerelease-exception"`, and a distinct policy-scope `reference` covering tuple `d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f` (explicitly excluding execution admission, P1R acceptance, live G-6 acceptance, and Story 7.1 authority).
  3. Commit hygiene: validate the Conventional Commit message and create the local commit on `main` (do not push) after all local checks pass, then verify `g6_current.py audit` cleanly on committed `HEAD`.
- Add focused verification tests covering the tracked successor policy and selection invariants without weakening existing tests.

**Never:**
- Do not dispatch hosted G-6, run live governed qualification, change Story 7.1 / `production-authority.yaml` status, or embed exact-HEAD `G6_SUCCESSOR_ADMISSION` / `G6_SUCCESSOR_P1R_B64` decisions in this commit.
- Do not initialize nested submodules, alter other `references/` pins, modify CI workflow refs, or accept mutable tags or `dapr`/`daprio` images.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| SUC-1 | Platform gitlink advance | Fetch & checkout `21de2beb1fc2980813f5781ac5d3a0e530300ba3` in `references/Hexalith.Platform` | Only `references/Hexalith.Platform` gitlink changes; `apphost.cs` passes Aspire 17.0.1 direct-pin & package-graph checks; zero nested submodules initialized | Abort if commit is unreachable on `origin` or any other submodule changes |
| SUC-2 | Dated Builds v1 policy | New `tools/qualification/g6-current-policy-*.json` with effective tuple `d2e6f837...` | Passes `g6_current.policy_document`; preserves `resolvedProjects`, `materialPrefixes`, and superset of `materialFiles` including both new files | Fail closed if schema, `tupleSha256`, or material/project closure drifts |
| SUC-3 | Tracked selection manifest | New `tools/qualification/selections/*.json` | Passes `g6_successor` field, policy-SHA, catalog-pair, archive-authority, 4-binary hash, `buildsExecutionSha`, and `controlPlaneBase` checks | Fail closed on any raw-byte digest mismatch or forbidden base image |
| SUC-4 | Local Builds graph & workflow/authority gates | Platform `apphost.cs` + Builds direct-pin/audit + G-6/workflow/authority suites (owner renegotiated 2026-12-08T11:00:56Z: pre-existing `Hexalith.FrontComposer` EventStore `6.0.0` restore blocker on 4 of 11 `resolvedProjects` is tracked separately before hosted G-6 dispatch) | Zero direct-pin/Platform-graph issues; all G-6 unit tests, `run-ci-workflow-gates.ps1`, and `validate_production_authority.py --validate-index` pass; post-commit `g6_current.py audit` passes on `HEAD` (recording the separate FrontComposer 6.0.0 restore prerequisite) | Surface exact command failure; never suppress or relax a gate |

</frozen-after-approval>

## Code Map

- `references/Hexalith.Platform` -- Root submodule gitlink; currently `806982badcf4d380480084246d9e895baf817695`, advance to `21de2beb1fc2980813f5781ac5d3a0e530300ba3` (declares Builds `b8ef4c255318e08d0d18515541ce93885983cb74`, catalog blob `Props/Directory.Packages.props` SHA-256 `4448f2fdf4c5eb926f526749ee21d47269a721d04dadebdcf261579e65750379`).
- `references/Hexalith.Builds` -- Unchanged root pin `d7dac1562a8c637b8ec7cb48666c4b2bf4f0a785` (catalog blob SHA-256 `ebce1bacdd15f43ccaef6210f2acf2875670ee1e328c005ebe8de69856f375d4`); `Tools/g6_current.py` (`policy_document`, `audit`, `effective_tuple`, `builds_execution_sha`) is the strict schema & audit validator.
- `tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json` -- Historical default policy; preserve untouched and copy its `resolvedProjects`, `materialPrefixes`, and `materialFiles` (extending `materialFiles` with both new tracked files).
- `tools/qualification/g6_successor.py` -- Strict selection/admission validator (`SELECTION_PATH`, `POLICY_PATH`, `validate_base`, `validate_catalog_selection`, `validate_archive_selection`, `load_admission`, `verify_catalog`, `require_green_audit`).
- `tools/qualification/install_g6_current_tools.py` -- Locked `ARCHIVE_AUTHORITY` (`66bafeb09d3c2871118887e5e2fae842335201c2`, `Props/dapr-toolchain-sha256.json`, SHA-256 `ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095`, `linux/amd64`) and 4 binaries (`dapr` 1.19.1, `daprd`/`placement`/`scheduler` 1.19.3).
- `tests/tools/test_current_g6_policy.py` -- Owning policy and governed admission test suite; extend with a focused test verifying the new tracked policy + selection bytes, catalog pair, archive identities, and `controlPlaneBase` syntax without touching historical tests.
- `.github/workflows/ci.yml` & `.github/workflows/release.yml` -- Read-only reference (`buildsExecutionSha`: `6ad5854aa14a9950e1fbfc32d7e27953a1c4b82b`); do not modify.

## Tasks & Acceptance

**Execution:**
- [x] `references/Hexalith.Platform` -- Fetch `qualification/projects-7-1-aspire-alignment` and checkout `21de2beb1fc2980813f5781ac5d3a0e530300ba3` (`--no-recurse-submodules`), verifying no nested submodules are initialized and no other `references/` gitlink moves -- aligns Platform's 4 AppHost pins and Builds catalog to Aspire 17.0.1 / Dapr 1.19.3.
- [x] `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` -- Create strict `hexalith.g6-current-policy.v1` policy for effective tuple `d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f` with Jérôme Piquot's named approval (`2026-12-08T10:05:46Z`) and approved Toolkit prerelease exception, preserving historical projects/prefixes and adding both new paths to `materialFiles` -- binds the governed 1.19.3/17.0.1 tuple without modifying historical policy.
- [x] `tools/qualification/selections/2026-12-08-dapr-runtime-1193.json` -- Create `hexalith.projects.g6-successor-selection.v1` manifest recording exact raw policy SHA-256, `buildsExecutionSha` (`6ad5854aa14a9950e1fbfc32d7e27953a1c4b82b`), Projects/Platform catalog commits & raw Git blob SHA-256s with exact 2-line diff rationale, locked archive authority `66bafeb0` + verified 4-binary archive/executable SHA-256s, and approved `controlPlaneBase` (`gcr.io/distroless/static-debian13@sha256:89e00a7e78df216bcbf495e7f43135f03ddbd3e98024a4104731872d6c8cf3c6`) -- enables opt-in governed dispatch after commit freeze.
- [x] `tests/tools/test_current_g6_policy.py` -- Add a focused unit test validating the tracked successor policy and selection against `g6_current.policy_document`, `g6_successor` validators, raw catalog Git blobs, and `install_g6_current_tools.successor_archive_identities` -- prevents drift between policy, selection, and submodules.
- [x] Verification & local commit on `main` -- Restore the 11 `resolvedProjects` + Platform `apphost.cs` (in isolated temp artifacts), run Builds `g6_current.py audit`, Platform graph check, G-6 unit tests, `run-ci-workflow-gates.ps1`, and `validate_production_authority.py --validate-index`; validate the Conventional Commit message, create the local commit on `main` (no push), and re-run `g6_current.py audit` on committed `HEAD` -- proves readiness (`tupleApproved: true`, 0 issues) without running hosted G-6 or changing authority.

**Acceptance Criteria:**
- SUC-1: WHEN `git submodule status` is checked, only `references/Hexalith.Platform` shall resolve to `21de2beb1fc2980813f5781ac5d3a0e530300ba3` with zero nested submodules initialized.
- SUC-2: WHEN `g6_current.py audit` runs on committed `HEAD` against `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` and restored graphs, it shall report `tupleApproved: true`, zero issues, and `effectiveTuple` matching `d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f`.
- SUC-3: WHEN the tracked selection is validated against `g6_successor` and `install_g6_current_tools`, every raw byte SHA-256 (policy, Projects/Platform catalogs, archive manifest, 4 executables) and `controlPlaneBase` shall pass without modifying historical policy, release workflow, or `5a42aabc` acceptance.
- SUC-4: WHEN the G-6 unit test suite, `tests/tools/run-ci-workflow-gates.ps1`, and `tools/planning/validate_production_authority.py --validate-index` run, all checks shall exit 0.

## Implementation Notes

- Tasks 1–4 implemented cleanly:
  - Advanced only `references/Hexalith.Platform` to `21de2beb1fc2980813f5781ac5d3a0e530300ba3` (`--no-recurse-submodules`, zero nested submodules initialized, zero other root gitlinks changed).
  - Created `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` (SHA-256 `d118152a25c323aa8b9a1de5e9ceec1163f7912e9f40f3c2ab46fab5da756ed7`).
  - Created `tools/qualification/selections/2026-12-08-dapr-runtime-1193.json` (SHA-256 `814e8038e430cc9bbd7f54eb8b3fc49953afba931caa2c03dc895c52ce3f68c2`).
  - Added `OwningCurrentPolicyTests.test_tracked_1193_successor_policy_and_selection_bind_verified_inputs` in `tests/tools/test_current_g6_policy.py`.
- Direct pin check (`g6_current.direct_pin_issues`) returned `[]` and Platform `apphost.cs` package-mode restore + `g6_current.resolved_graph` returned 148 packages, 13 controlled packages, and `[]` issues.
- **SUC-4 restore blocker (external to this task's scope):** Restoring 4 of the 11 `resolvedProjects` (`src/Hexalith.Projects.AppHost`, `references/Hexalith.Folders/...AppHost`, `references/Hexalith.FrontComposer/...AppHost`, `references/Hexalith.Tenants/...AppHost`) with `-p:UseHexalithProjectReferences=true -p:HexalithConversationsFromSource=false` fails at `references/Hexalith.FrontComposer/Directory.Build.targets(88,5)` with `FrontComposer has no qualification for the selected catalog's EventStore version '6.0.0'.` `references/Hexalith.Builds` (`d7dac156`) selects EventStore `6.0.0`, whereas `references/Hexalith.FrontComposer` (`90bd0f62`, and upstream `main` `08d4e93b`) only permits `{5.4.0, 5.5.1, 5.5.2, 5.6.0, 5.7.0, 5.7.1, 5.8.0}`. - Owner chose Option 2 (2026-12-08T11:00:56Z): proceed with review and local commit on `main`, keeping the separate `Hexalith.FrontComposer` EventStore `6.0.0` qualification documented as a prerequisite before hosted G-6 dispatch.
- Post-review verification after applying all 3 review patches (`.gitattributes`, `tests/tools/test_current_g6_policy.py`, `tools/qualification/selections/README.md`): 130/130 Python tests OK (`test_git_whitespace_policy.py` + 8 G-6/workflow test modules), `run-ci-workflow-gates.ps1` PASSED, `validate_production_authority.py --validate-index` PASS (`[6, 7, 8]`), `g6_current.direct_pin_issues == []`, and Platform `apphost.cs` 148-package restore `issues == []`.

## Plan Change Log

## Review Triage Log

Pass 1 (`quick`): **1 high, 2 medium, 1 low, 1 false, 0 maybe-false**

| Verdict | Route | Evidence and action |
| --- | --- | --- |
| High | Patch | `.gitattributes` lacked `-text` for the two new raw-SHA-256-bound JSON files (`tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` and `tools/qualification/selections/2026-12-08-dapr-runtime-1193.json`), risking CRLF conversion and raw digest failure under `core.autocrlf=true`. Added `-text` entries matching `.gitattributes:53-63`. |
| Medium | Patch | `tests/tools/test_current_g6_policy.py:230-243` built its archive manifest from `selection["archives"]["binaries"]` itself, making archive and executable SHA-256 verification tautological. Patched to compare archive digests against independent tracked files (`references/Hexalith.Builds/Props/dapr-toolchain-sha256.json` and `_bmad-output/implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json`) and assert exact verified executable SHA-256 digests. |
| Medium | Patch | `tests/tools/test_current_g6_policy.py:216-229` silently skipped Platform gitlink and Platform catalog SHA-256 checks in CI (`workflow-gates` initializes only Builds) and locally (`d7dac156` lacks commit `b8ef4c25`). Patched to unconditionally assert exact `catalogs.platform` commit/SHA-256 and assert Platform gitlink `21de2beb...` whether or not `references/Hexalith.Platform` is checked out. |
| Low | Patch | `tools/qualification/selections/README.md:3,9,19` still stated "No successor is approved or enabled here" / "A future reviewed selection" after adding `2026-12-08-dapr-runtime-1193.json`. Patched wording to clarify that tracked selections are opt-in only while the default CI policy and release route remain historical and `README.md` itself grants no execution admission or authority. |
| False | Reject | Plan-only finding on `_bmad-output/initiative-projects/plan-7-1-g6-dapr-1-19-3-successor.md` (`SUC-2` wording, empty `Plan Change Log`, unchecked Task 5 before commit) named no code defect; the `Hexalith.FrontComposer` EventStore `6.0.0` restore blocker and stale-assets caveat were already explicitly reported and renegotiated by the owner (Option 2) ahead of review. |

## Design Notes

- **Verified Dapr 1.19.1 / 1.19.3 binary linkage & digests** (independently downloaded and verified against `66bafeb0:Props/dapr-toolchain-sha256.json` blob `ad8f86ad...`): all four binaries are statically linked ELF64 x86-64 Go executables (`interp: []`):
  - `dapr`: archive `6e9a339d261e430e5914909cc4443572573c197c174c3e14504c34116831de3b`, exe `b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd`
  - `daprd`: archive `11b76f0f4795f49fab54fdab46c991169068541c610d7c7f9280e39a6dbe3b23`, exe `eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85`
  - `placement`: archive `34f7d2d76d406b6d6729ba8db0ccde20d27ff0124eb1067ba8fc305ab186791a`, exe `b9afea5d0bee785941693e8365d40301dd1abb2b3c4c19e18476f8a93ee2e05c`
  - `scheduler`: archive `8f0bbd0f0b95f6f215591d7f704dd07beac96f0491fb1247a7f0e0b7541e7ade`, exe `e94f65d56f687d0a821652e4ec7b27f1a7ce0a287aad11353541286e41109a1c`
- **Catalog pair diff** (`d7dac156` vs `b8ef4c25` `Props/Directory.Packages.props`): differs on exactly 2 lines — `HexalithCommonsVersion` (`3.0.6` vs `3.0.7`, matching Projects' `v3.0.7` submodule) and `HexalithDaprRuntimeVersion` (`1.19.2` vs `1.19.3`, matching Projects CI). All controlled Aspire, Dapr CLI/SDK, Toolkit, Fluent UI, Fluxor, and NSubstitute versions match identically.
- **Single-arch `linux/amd64` manifest digest for `controlPlaneBase`**: Pinning the single-arch `linux/amd64` manifest digest (rather than the multi-arch OCI index digest) guarantees identical `Id` and `RepoDigests` matching in `base_observation` across both containerd and classic Docker graphdrivers on `ubuntu-latest`. Both `gcr.io/distroless/static-debian13:nonroot` and `gcr.io/distroless/static-debian12:nonroot` passed live Docker launch of verified Placement 1.19.3 (leadership acquired) and Scheduler 1.19.3 (embedded etcd in `/tmp/g6-scheduler` as UID 65532, quorum & `api is ready`).
- **Audit gitlink check**: `g6_current.py:360-363` checks that every submodule `HEAD` equals `git ls-tree HEAD -- <path>`. Until the gitlink update is committed to `HEAD`, a pre-commit audit on the working tree reports that single expected uncommitted-gitlink discrepancy (whereas auditing on the committed `HEAD` or in a clean staged commit clears it completely).

## Verification

**Commands:**
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_install_g6_current_tools.py tests/tools/test_run_g6_current.py tests/tools/test_g6_qualification_runner.py tests/tools/test_run_g6_ci_gate.py tests/tools/test_current_g6_policy.py tests/tools/test_g6_deferred_contracts.py tests/tools/test_g6_mapper_build.py tests/tools/test_run_ci_workflow_gates.py -v` -- expected: all tests pass with exit 0.
- `pwsh ./tests/tools/run-ci-workflow-gates.ps1` -- expected: exit 0.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 tools/planning/validate_production_authority.py --validate-index` -- expected: `PASS: production-authority index is [6, 7, 8]`, exit 0.
- Restoring the 11 `resolvedProjects` (matching `ci.yml` restore rules) + Platform `apphost.cs` (isolated temp artifacts) and running `references/Hexalith.Builds/Tools/g6_current.py audit --workspace . --policy tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json --out <temp>` + `g6_current.resolved_graph` on Platform's restored graph -- expected: `tupleApproved: true`, zero issues on committed `HEAD`.
