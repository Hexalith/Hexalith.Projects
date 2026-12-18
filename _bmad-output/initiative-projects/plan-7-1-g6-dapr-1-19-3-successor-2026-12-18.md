---
title: 'Prepare 2026-12-18 tracked Dapr 1.19.3 G-6 successor commit for Story 7.1 main qualification'
type: chore
ticket: ''
created: '2026-12-18'
status: built
baseline_revision: 'a01e5cf0919a366b2ee0a19e1ceefdb811633a69'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/initiative-projects/plan-7-1-g6-dapr-1-19-3-successor.md
  - tools/qualification/selections/README.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Projects `main` at `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` pins `references/Hexalith.EventStore` at `23acd54c4203144349dd2f1420439092823d0eb9`, where legacy `.github/workflows/integration.yml` has been retired, and `tools/qualification/g6_successor.py` currently requires an unconditional superset of the 2026-11-30 `materialFiles`. No 2026-12-18 successor policy or tracked selection manifest exists for the current Option A frozen gitlink set (`3dd0b297` / `53b8ac80`).

**Approach:** Relax `g6_successor.py` with a single fail-closed retirement rule allowing omission of `references/Hexalith.EventStore/.github/workflows/integration.yml` only when verified absent from the frozen EventStore commit tree and replaced in `materialFiles` by `IdempotencyAdmissionOq8PostgresqlTests.cs`, add the 2026-12-18 Builds v1 successor policy, tracked selection manifest, `-text` `.gitattributes` entries, and focused regression tests, and verify everything in a clean `run-with-temp` checkout pinned to all 14 `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` root gitlinks. Success signal: zero pin/graph/toolkit issues and only the expected pending-approval issue (while `OWNER_A1_APPROVAL` is pending) or `tupleApproved: true` with `issues: []` (if A1 approval is supplied before execution), plus all 9 Python test modules, `run-ci-workflow-gates.ps1`, and `validate_production_authority.py --validate-index` exiting 0 with all preserved files and submodule checkouts untouched.

## Boundaries & Constraints

**Always:**
- Keep all 14 committed root gitlinks of `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` untouched, including `references/Hexalith.EventStore` (`23acd54c4203144349dd2f1420439092823d0eb9`) vs `references/Hexalith.EventStore.PackageMode` (`dd6675c3b4fb612bd29273fde91205a95ca1d435`).
- Leave the 13 newer uncommitted submodule checkouts in the main working tree (`AI.Tools`, `Builds`, `CiCd`, `Commons`, `EventStore`, `EventStore.PackageMode`, `Folders`, `FrontComposer`, `McpCli`, `Memories`, `Parties`, `Platform`, `Tenants`) completely untouched.
- Preserve byte-for-byte:
  - `tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json`
  - `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json`
  - `tools/qualification/selections/2026-12-08-dapr-runtime-1193.json`
  - `tools/qualification/install_g6_current_tools.py`
  - `.github/workflows/ci.yml`
  - `.github/workflows/release.yml`
  - `_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json`
  - `_bmad-output/implementation-artifacts/evidence/epic7/7.1-g6-sign-off-47255679907.json`
- **Owner approval state:** `OWNER_A1_APPROVAL` is currently **PENDING**. Populate the 2026-12-18 policy with `approval.decision: "pending"`, `approvedBy: null`, `approvedAtUtc: null`, a distinct policy-scope `reference` different from both 2026-11-30 and 2026-12-08, and `exceptions.communityToolkitAspireDapr: "pending-prerelease-exception"`. Do **not** commit an unapproved or synthesized-approval policy; leave candidate edits uncommitted on `main`, run full pinned-worktree verification, report exact results and raw file SHA-256s, and stop for A1 approval. (If the human pastes verbatim `OWNER_A1_APPROVAL` before execution, record the decision here, emit `approved` / `approved-prerelease-exception`, stage only the 5–6 edited/added files, create one validated Conventional Commit on `main` without pushing, and re-run `g6_current.py audit` on committed `HEAD`.)
- Keep `resolvedProjects` equality and `materialPrefixes` superset checks intact in `g6_successor.py`, and keep LF line endings with trailing newline on all edited/added files.
- Keep `catalogs.projects` (`3dd0b2970434a6a6735e341c42f008a3eb5db688`), `catalogs.platform` (`53b8ac80c4758a8df5f472be36ec87771a4a5cef`), `buildsExecutionSha` (`6ad5854aa14a9950e1fbfc32d7e27953a1c4b82b`), and `archives.authority.commit` (`66bafeb09d3c2871118887e5e2fae842335201c2`) as 4 distinct Builds commits.

**Never:**
- Never invent or synthesize an owner approval or commit an `"approved"` policy while `OWNER_A1_APPROVAL` is pending.
- Never modify, reset, stage, or commit any `references/*` submodule checkout or initialize nested submodules.
- Never modify `_bmad-output/initiative-projects/production-authority.yaml`, `tools/planning/validate_production_authority.py`, any ticket/story status, `_bmad-output/initiative-projects/deferred-work.md`, or any GitHub Actions variable.
- Never push, dispatch G-6, run P1R, or start Story 7.1 (deferred to subsequent REPLAN steps / Story 7.1 authority).

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| RET-1 | Retired workflow replaced | `integration.yml` absent in EventStore commit tree; policy drops `integration.yml` and lists `IdempotencyAdmissionOq8PostgresqlTests.cs` | `load_admission` succeeds when all other checks pass | No error expected |
| RET-2 | Workflow still present | `integration.yml` exists in EventStore commit tree; policy drops `integration.yml` even with replacement oracle | Refused fail-closed | Raises `AdmissionError` (`cannot narrow`) |
| RET-3 | Replacement oracle omitted | `integration.yml` absent; policy drops `integration.yml` without listing `IdempotencyAdmissionOq8PostgresqlTests.cs` | Refused fail-closed | Raises `AdmissionError` (`cannot narrow`) |
| RET-4 | Other legacy file dropped | `integration.yml` absent and replaced; policy also drops another legacy `materialFiles` entry (e.g. `global.json`) | Refused fail-closed | Raises `AdmissionError` (`cannot narrow`) |
| RET-5 | Prefix or project narrowed | `integration.yml` absent and replaced; policy drops a `materialPrefixes` entry or alters `resolvedProjects` | Refused fail-closed | Raises `AdmissionError` (`cannot narrow`) |
| POL-1 | 2026-12-18 candidate policy | Pending A1 approval (`decision: "pending"`, `pending-prerelease-exception`), tuple `d2e6f837...` | Passes `g6_current.policy_document`; distinct `reference` from 2026-11-30 and 2026-12-08; monotonic `materialFiles` | `g6_successor.named_approval` raises `AdmissionError` (`named policy`) |
| SEL-1 | 2026-12-18 selection manifest | `mode: "governed"`, `executionScope: "ci"`, raw policy SHA-256, catalog pair `3dd0b297`/`53b8ac80`, archives, distroless base | Matches real Git blobs (`fb977418...` identical), 4 distinct Builds commits, archive manifest `ad8f86ad...`, 4 executable digests, and `controlPlaneBase` | Fails closed on any raw-byte digest mismatch |

</frozen-after-approval>

## Code Map

- `tools/qualification/g6_successor.py` -- Lines 19–22 (path constants), 137–138 (`tree_entry` via `git ls-tree -z`), 320–327 (`load_admission` legacy `materialFiles` superset check). Add exact constants for retired workflow and replacement oracle; replace unconditional line 326 superset with the fail-closed conditional removal.
- `tools/qualification/g6-current-policy-2026-12-18-dapr-runtime-1193.json` -- New `hexalith.g6-current-policy.v1` file (LF, trailing newline), matching `tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json` schema/tuple (`d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f`), `reuseEnabled: false`, preserved `resolvedProjects` and `materialPrefixes`, `materialFiles` keeping monotonic closure (2026-11-30 minus `integration.yml`, plus oracle, 2026-12-08 policy/selection, and 2026-12-18 policy/selection).
- `tools/qualification/selections/2026-12-18-dapr-runtime-1193.json` -- New `hexalith.projects.g6-successor-selection.v1` file (LF, trailing newline), mirroring `2026-12-08-dapr-runtime-1193.json` structure with exact raw SHA-256 of the new policy, `buildsExecutionSha: "6ad5854aa14a9950e1fbfc32d7e27953a1c4b82b"`, `catalogs.projects` (`3dd0b2970434a6a6735e341c42f008a3eb5db688`), `catalogs.platform` (`53b8ac80c4758a8df5f472be36ec87771a4a5cef`), both `sha256: "fb977418ba62553584656ad71fb842a6c8685ee3a8bc0865b2308edf37b72b25"`, concise `catalogs.review` noting byte-identical blobs and single commit `3dd0b297` (`v6.21.0`) touching only container-backfill files, unchanged `archives` block (`66bafeb09d3c2871118887e5e2fae842335201c2`), and unchanged `controlPlaneBase` (`gcr.io/distroless/static-debian13@sha256:89e00a7e78df216bcbf495e7f43135f03ddbd3e98024a4104731872d6c8cf3c6`).
- `.gitattributes` -- Lines 65–67 (`-text` entries for 2026-12-08 JSON files). Append matching `-text` entries for both 2026-12-18 JSON files.
- `tests/tools/fixtures/g6/successor_fixture.py` -- `HostedFixture.__init__` lines 54–82. Add optional `eventstore_edit=None` hook invoked before `record(root / s.EVENTSTORE)` (copied to `EventStore.PackageMode`) so tests can place `integration.yml` in the frozen EventStore commit tree.
- `tests/tools/test_current_g6_policy.py` -- `OwningCurrentPolicyTests` (lines 170–257) and `GovernedPolicyAdmissionTests` (lines 259–400). Reuse `CURRENT`, `BUILDS`, `g6_successor`, `install_g6_current_tools`, and `HostedFixture`; add tests for POL-1, SEL-1, and RET-1..RET-5 without modifying existing tests.
- `references/Hexalith.Builds` (pinned `3dd0b297...`, read-only) -- `Tools/g6_current.py` (`policy_document` lines 126–158, `audit` lines 357–381, `resolved_graph` lines 284–314); both `53b8ac80...` and `66bafeb0...` are verified ancestors of `3dd0b297...` and all 14 `a01e5cf0...` gitlink commits exist locally. Do not modify.
- `tools/qualification/check_conversations_toolkit.py` -- Read-only `toolkit_issue(audit)` check used during verification.
- `.github/workflows/ci.yml` -- Read-only reference for the exact 11-project restore logic (lines 270–330).

## Tasks & Acceptance

**Execution:**
- [x] `tools/qualification/g6_successor.py` -- Define `RETIRED_EVENTSTORE_WORKFLOW_RELATIVE`, `RETIRED_EVENTSTORE_WORKFLOW`, and `EVENTSTORE_SUPPORT_ORACLE`, and replace line 326's unconditional legacy `materialFiles` superset with the fail-closed check allowing omission of only `RETIRED_EVENTSTORE_WORKFLOW` when `not tree_entry(root / EVENTSTORE, source["rootGitlinks"][EVENTSTORE], RETIRED_EVENTSTORE_WORKFLOW_RELATIVE)` and `EVENTSTORE_SUPPORT_ORACLE in material_files` -- satisfies RET-1..RET-5 while preserving `resolvedProjects` and `materialPrefixes` checks.
- [x] `tools/qualification/g6-current-policy-2026-12-18-dapr-runtime-1193.json` -- Write strict `hexalith.g6-current-policy.v1` JSON (LF, trailing newline) for tuple `d2e6f837...` with pending approval state (or approved if `OWNER_A1_APPROVAL` is supplied prior to execution), distinct policy-scope `reference`, and monotonic `materialFiles` replacing `integration.yml` with `IdempotencyAdmissionOq8PostgresqlTests.cs` -- satisfies POL-1 and `g6_current.py` schema.
- [x] `tools/qualification/selections/2026-12-18-dapr-runtime-1193.json` -- Write `hexalith.projects.g6-successor-selection.v1` JSON (LF, trailing newline) binding exact raw SHA-256 of the new policy, `buildsExecutionSha`, catalog pair `3dd0b297`/`53b8ac80` (`fb977418...`) with concise review rationale, unchanged `archives` block, and unchanged `controlPlaneBase` -- satisfies SEL-1.
- [x] `.gitattributes` -- Append `-text` lines for `tools/qualification/g6-current-policy-2026-12-18-dapr-runtime-1193.json` and `tools/qualification/selections/2026-12-18-dapr-runtime-1193.json` -- prevents CRLF conversion from breaking raw SHA-256 checks across platforms.
- [x] `tests/tools/fixtures/g6/successor_fixture.py` & `tests/tools/test_current_g6_policy.py` -- Add optional `eventstore_edit` hook and focused unit tests covering RET-1..RET-5, POL-1, and SEL-1 (including exact raw SHA-256s, real Git blob catalog/archive verification directly from `BUILDS` without `patch.object`, 4 distinct Builds commits, and `controlPlaneBase`) -- locks contract and keeps existing tests passing in `workflow-gates` (where only `Hexalith.Builds` is initialized).
- [x] Clean-worktree verification -- Run the `run-with-temp` pinned-gitlink checkout (using read-only `git clone --no-checkout --shared` with `-c submodule.recurse=false` so the main repo and its `.git` stay untouched), copy the 6 edited/added candidate files in, execute the verification commands below, verify all 8 preserved file SHA-256s and all 14 submodule checkouts in the main tree are unchanged, and report raw policy/selection SHA-256s plus exact results (stopping without committing while `OWNER_A1_APPROVAL` is pending).

**Acceptance Criteria:**
- AC-1: WHEN `g6_current.py audit` runs in the pinned `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` checkout after restoring all 11 `resolvedProjects` (matching `ci.yml`), it shall report zero resolved-graph, direct-pin, gitlink, tuple, or material-input issues, and `check_conversations_toolkit.toolkit_issue` shall return `None`; only the pending-approval issue shall appear while `OWNER_A1_APPROVAL` is pending (or `issues: []` and `tupleApproved: true` if approved).
- AC-2: WHEN `g6_current.resolved_graph` runs on the isolated package-mode restore of `references/Hexalith.Platform/apphost.cs`, it shall return zero issues against tuple `d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f`.
- AC-3: WHEN all 9 listed Python test modules, `pwsh ./tests/tools/run-ci-workflow-gates.ps1`, and `validate_production_authority.py --validate-index` run against the pinned checkout with the candidate changes, every command shall exit 0.
- AC-4: WHEN `git status --short`, `git ls-tree HEAD references/`, `git submodule status`, and SHA-256 checks on all 8 preserved files are inspected afterward, all 14 root gitlinks, all 13 uncommitted submodule checkouts, and all 8 preserved files shall match their pre-task baselines identically.

## Implementation Notes

- Implemented all 6 candidate files in **pending** approval state (`OWNER_A1_APPROVAL` not supplied); left uncommitted and unstaged on `main` at `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` (all LF, single trailing newline, no BOM, `git diff --ignore-submodules=all --check` clean, `git check-attr text` reports `unset` for both new JSON files):
  - `tools/qualification/g6-current-policy-2026-12-18-dapr-runtime-1193.json`: SHA-256 `ae9afe5388b13a9f7dc8240d0b1d8b8044e6a217e3ff1632c4a3db95bd388014` (6,625 bytes).
  - `tools/qualification/selections/2026-12-18-dapr-runtime-1193.json`: SHA-256 `f2d058f5a0c0b7469a6d79bb00b1b84f5b3d33fb52d0dd91691d165b10f2b10a` (2,805 bytes).
- Verification in `run-with-temp` read-only `git clone --no-checkout --shared` checkouts at `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` (`-c submodule.recurse=false`, `GIT_OPTIONAL_LOCKS=0`, zero nested submodules):
  - Workflow-gates slice (only `Hexalith.Builds` at `3dd0b297`, `Hexalith.Platform` uninitialized): `test_run_g6_ci_gate.py test_current_g6_policy.py` passed (`Ran 30 tests in 11.019s`, `OK`).
  - All 9 Python test modules (14 submodules pinned): passed (`Ran 134 tests in 415.654s`, `OK`, 0 skipped). Independent `test_current_g6_policy.py` rerun also passed (`Ran 18 tests in 11.515s`, `OK`).
  - `pwsh ./tests/tools/run-ci-workflow-gates.ps1`: exit 0 (`PASSED`).
  - `validate_production_authority.py --validate-index`: exit 0 (`PASS: production-authority index is [6, 7, 8]`) in both pinned checkout and main workspace.
  - All 11 `resolvedProjects` restored with exit 0 (matching `ci.yml`, using `Hexalith.Builds.Module.Cli prepare-build` for `Conversations` and `tools/qualification/g6_mcpcli_dotnet.sh` for `McpCli`).
  - `g6_current.py audit`: exit 0, `rootSha: a01e5cf0919a366b2ee0a19e1ceefdb811633a69`, 14/14 gitlinks matching `HEAD`, `policySha256: ae9afe53...`, `materialInputs: {"fingerprint": "2c3ea2acd4fce278b14e401e4d5f3230a560400dc4188dcccb12dd99ed4b5418", "fileCount": 10679}`, `tupleApproved: false`, `issues: ["current tuple and Toolkit prerelease exception await named owner approval"]`, `toolkit_issue(audit) is None`.
  - Isolated package-mode `references/Hexalith.Platform/apphost.cs` restore (without `/nr:false`, which forces MSBuild project-file mode on file-based apps; `MSBUILDDISABLENODEREUSE=1` instead) + `g6_current.resolved_graph`: exit 0, 148 total packages, 13 controlled packages, `issues: []`.
- Matrix test audit: all 7 rows (`RET-1`..`RET-5`, `POL-1`, `SEL-1`) are directly asserted and passed with 0 skips.
- Main-workspace integrity: all 8 preserved file SHA-256s and all 14 committed `git ls-tree HEAD references/` gitlinks are unchanged. 13 of 14 working-tree submodule checkouts match the session start; `references/Hexalith.Builds` moved externally from `f8c0891c5b21b500ff5243ff7635233c9bbf05ff` to `3702ce2dfe9a505339def782e7c5871205cea3b4` via an external `/pushall` run (`2026-12-18 15:49:19–15:56:19 +0100`, verified via reflog) and was left untouched.
- Post-review patches applied (all 3 from Pass 1, adding `tools/qualification/selections/README.md` as a 7th uncommitted candidate file; neither 2026-12-18 JSON file changed, so both raw SHA-256s remain `ae9afe5388b13a9f7dc8240d0b1d8b8044e6a217e3ff1632c4a3db95bd388014` and `f2d058f5a0c0b7469a6d79bb00b1b84f5b3d33fb52d0dd91691d165b10f2b10a`). Full post-review re-verification in a fresh `run-with-temp` read-only `--shared` clone pinned to `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` with all 7 candidate files and 14 root submodules (zero nested): 11/11 `resolvedProjects` restores exit 0, Platform `apphost.cs` package-mode restore exit 0 (148 total packages, 13 controlled, `issues: []`), `g6_current.py audit` exit 0 (`materialInputs: {"fingerprint": "000997da919101b58021b8607b27d34745a880446f667416ece99e9485ab1f96", "fileCount": 10679}`, `tupleApproved: false`, `issues: ["current tuple and Toolkit prerelease exception await named owner approval"]`, `toolkit_issue: None`, 14/14 gitlinks verified), 9 Python test modules `Ran 134 tests in 270.020s` `OK`, `run-ci-workflow-gates.ps1` `PASSED`, and `validate_production_authority.py --validate-index` `PASS: production-authority index is [6, 7, 8]`. Left unstaged and uncommitted pending `OWNER_A1_APPROVAL`.

## Plan Change Log

## Review Triage Log

Pass 1 (`quick`): **0 high, 2 medium, 1 low, 0 false, 0 maybe-false**

| Verdict | Route | Evidence and action |
| --- | --- | --- |
| Medium | Patch | `tools/qualification/g6_successor.py:330-340` checked only `not tree_entry(...)` for `.github/workflows/integration.yml`; `git ls-tree` does not traverse `120000` symlink ancestors and `frozen_source` omits `--ignored`, while `run_g6_current.py:180-187` reads `integration.yml` directly from disk. Patched `load_admission` to also require `.github` and `.github/workflows` to have `tree_entry(...)[:2] in ([], ["040000", "tree"])` and `not is_symlink()`, plus `not retired_workflow.exists() and not retired_workflow.is_symlink()`, and added 3 subtests (symlinked file, symlinked `.github/workflows`, gitignored file) in `tests/tools/test_current_g6_policy.py`. |
| Medium | Patch | `tests/tools/test_current_g6_policy.py:323-328` gated `s.tree_entry(platform_root, "c65df3ff...", s.BUILDS)` on `(platform_root / ".git").exists()`, which raises `AdmissionError` on shallow `--depth 1` `Platform` checkouts (created by `initialize-build` at `6ad5854a`, with `GIT_NO_LAZY_FETCH="1"`) once `Platform` advances past `c65df3ff`, contradicting `b56ca8ea`. Removed the conditional block to match the sibling 2026-12-08 test while keeping unconditional `projects`/`platform` commit, SHA-256, and `s.git_blob` assertions on `BUILDS`. |
| Low | Patch | `tools/qualification/selections/README.md:16` still said a successor policy must unconditionally preserve the audited material inventory. Added a concise parenthetical clause on line 16 documenting the sole retired-`integration.yml` replacement exception (matching the 2026-12-08 review precedent). |

## Design Notes

- **Fail-closed absence check:** Reusing `g6_successor.tree_entry` (`git ls-tree -z <rev> -- .github/workflows/integration.yml`) checks any entry type (blob, symlink, or tree); only an empty return `[]` permits omission, and any `git` failure raises `AdmissionError`.
- **Keep repeating test structure:** Add a separate `test_tracked_1193_successor_2026_12_18_policy_and_selection_bind_verified_inputs` method in `OwningCurrentPolicyTests` instead of refactoring the 2026-12-08 test, keeping historical tests untouched. Read `66bafeb0:Props/dapr-toolchain-sha256.json` directly via `s.git_blob` (verified ancestor of `3dd0b297`, `ad8f86ad...`) rather than patching `ARCHIVE_SHA256`, and check `Platform` (`c65df3ff`) `tree_entry` only when the Platform submodule checkout is present while unconditionally asserting the exact `53b8ac80` commit and `fb977418` SHA-256 so CI `workflow-gates` passes without initializing Platform.
- **Pending approval fields:** `g6_current.policy_document` checks exact keys `{"decision", "approvedBy", "approvedAtUtc", "reference", "tupleSha256"}` and relaxes string/timestamp checks when `decision == "pending"`, while `g6_successor.named_approval` rejects non-`"approved"` and non-string fields; using `null` for `approvedBy` and `approvedAtUtc` prevents anything resembling a synthesized approval.

## Verification

**Commands:**
- `run-with-temp` script creating a read-only `--shared` clone of `.` at `a01e5cf0919a366b2ee0a19e1ceefdb811633a69` and all 14 submodules at their exact `HEAD` gitlinks (`-c submodule.recurse=false`, zero nested submodules), copying the 5–6 candidate files in, restoring the 11 `resolvedProjects` (with `Hexalith.Builds.Module.Cli prepare-build` for `Conversations` and `tools/qualification/g6_mcpcli_dotnet.sh` for `McpCli`) and package-mode `references/Hexalith.Platform/apphost.cs` (`--artifacts-path`), then running `references/Hexalith.Builds/Tools/g6_current.py audit`, `g6_current.resolved_graph` on Platform's graph, and `check_conversations_toolkit.toolkit_issue` -- expected: exit 0, zero graph/pin/toolkit issues, expected `tupleApproved`/`issues` per approval state.
- `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_git_whitespace_policy.py tests/tools/test_install_g6_current_tools.py tests/tools/test_run_g6_current.py tests/tools/test_g6_qualification_runner.py tests/tools/test_run_g6_ci_gate.py tests/tools/test_current_g6_policy.py tests/tools/test_g6_deferred_contracts.py tests/tools/test_g6_mapper_build.py tests/tools/test_run_ci_workflow_gates.py -v` (in the pinned checkout) -- expected: exit 0, all tests pass.
- `pwsh ./tests/tools/run-ci-workflow-gates.ps1` (in the pinned checkout) -- expected: exit 0.
- `PYTHONDONTWRITEBYTECODE=1 python3 tools/planning/validate_production_authority.py --validate-index` -- expected: exit 0 (`PASS`).
- Compare SHA-256 of the 8 preserved files, `git ls-tree HEAD references/`, `git submodule status`, and `git status --short --ignore-submodules=all` in the main workspace against pre-task baselines -- expected: all 8 preserved files, 14 gitlinks, and 13 submodule checkouts unchanged.
