---
title: 'Restore BMAD 7.2.1 shared skill renderer hardening'
type: bugfix
ticket: ''
created: '2026-12-13'
status: built
baseline_revision: 'e9aeea2bee2298b86c83e48d0595a255453b6fc4'
route: full
route_source: auto
risk: medium
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - AGENTS.md
  - references/Hexalith.AI.Tools/hexalith-llm-instructions.md
  - references/Hexalith.AI.Tools/hexalith-git-instructions.md
  - .github/workflows/ci.yml
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Commit `37979b7767a733698fc5cce72a5cbf8f5f5179fb` (`fix: bmad 7.2.1`) overwrote `_bmad/scripts/render_skill.py` and `.agents/skills/bmad/scripts/render_skill.py` with unhardened upstream blob `a7953be4` (identical to BMAD 7.2.0 `aa1b421d4bc1f4d95f67cf397c9c12baf0d234e4`), dropping `b892e88694e43cdc78de576b367ff7d47a059688` hardening. This fails `Validate workflow policy` (`Validate shared skill renderer`, 25 failures / 16 errors) and skips downstream `ci` jobs.

**Approach:** Branch off `origin/main` (`fix/restore-render-skill-hardening`), restore `b892e886` hardening plus POSIX `PermissionError` guidance in both `render_skill.py` copies, sync `_bmad/_config/files-manifest.csv`, fix two BMAD 7.2.x user-config paths in `tests/tools/test_render_skill.py` with non-weakening tests for mirror/manifest sync, `assets/`, and `PermissionError`, verify locally, commit, push, and open a PR targeting `main` while monitoring CI.

**Success signal:** Local CI renderer venv tests, workflow gates, companion Python tests, and BMAD 7.2.1 skill renders pass, and the PR passes `Validate workflow policy` and runs downstream `ci` jobs.

## Boundaries & Constraints

**Always:**
- Preserve all POSIX `dir_fd`/`O_NOFOLLOW`/`O_DIRECTORY`/`O_NONBLOCK`/`O_CREAT|O_EXCL` invariants: ancestor containment/movement checks, pre/post-publish verification with post-hash identity recheck, symlink/FIFO rejection, FD-only staging cleanup, in-memory `workflow.md` stdout, and the `customization.workflow.open_spec` empty-override exception.
- Keep `_bmad/scripts/render_skill.py` and `.agents/skills/bmad/scripts/render_skill.py` byte-identical and synced with `_bmad/_config/files-manifest.csv` row `scripts/render_skill.py`.
- Preserve BMAD 7.2.1 behavior (`--require-version 2`, Jinja2, `assets/`, `--no-workspace`, `--set`, `--overrides`, Windows fallback, `PermissionError` hint).
- Validate commit messages with `npx --no-install commitlint` and leave `references/` submodules untouched.

**Never:**
- Weaken/skip assertions in `tests/tools/test_render_skill.py`, or modify `.github/workflows/ci.yml` or `tests/tools/run-ci-workflow-gates.ps1`.
- Touch, initialize, update, or commit any `references/` submodule.
- Use pathname `shutil.rmtree` in POSIX cleanup or reopen the published snapshot in `main()`.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Behavior | Error Handling |
|----|----------|--------------|-------------------|----------------|
| R1 | Render with `assets/` | Skill (`--require-version 2`) + non-Markdown `assets/` | Publishes snapshot & assets via `dir_fd`, verifies manifest/hashes, prints in-memory `workflow.md` | None |
| R2 | Symlinked ancestor/entry | Symlink at `_bmad`, `render`, skill, workspace, generation, nested entry, or dangling link (reuse & new gen) | Halts before reading/writing external target; leaves link & target intact | `RenderError` (`exit 1`) |
| R3 | Concurrent TOCTOU swap | Dir/file/staging swapped during open, read, post-hash check, or rename | Fails `_same_entry`/`_file_identity`; never publishes/follows link | `RenderError` (`exit 1`) |
| R4 | FIFO / non-regular entry | FIFO at `guide.md` or `manifest.json` | Non-blocking check rejects before read | `RenderError` (`exit 1`) |
| R5 | Staging/rename failure | `os.rename` fails or staging name swapped for foreign dir | `_clear_owned_directory` clears only owned FD; `rmdir` only on `_same_entry`; foreign dir preserved | Re-raises `OSError`/`RenderError` |
| R6 | Read-only POSIX parent | `PermissionError` in `_publish` | Actionable sandbox / writable `--project-root` hint | `RenderError` (`exit 1`) |
| R7 | `open_spec` vs strings | `open_spec = ""` vs `headline = ""` | Allows empty `open_spec`; rejects other empty overrides | `RenderError` on non-`open_spec` |
| R8 | Mirror & manifest sync | Both scripts + `files-manifest.csv` line 401 | Copies byte-identical and match manifest SHA-256 | Test fails on drift |

</frozen-after-approval>

## Code Map

- `_bmad/scripts/render_skill.py` -- Runtime renderer (`a7953be4`, empty diff from `aa1b421d` to `37979b77`). Reapply `b892e886` (`_DESCRIPTOR_IO`, `_root_hash`, `_project_slug`, `_generation_hash`, `open_spec` exception, `_verify_existing_windows`/`_publish_windows`, `_same_entry`, `_file_identity`, `_open_directory`, `_snapshot_files`, `_verify_identities`, hardened `_verify_existing`, `_clear_owned_directory`, hardened `_publish`, `_render_snapshot`, in-memory `main()`) + POSIX `PermissionError` -> `RenderError`.
- `.agents/skills/bmad/scripts/render_skill.py` -- Setup source (`setup.py:188-202` `SHARED_SCRIPTS`); keep byte-identical.
- `_bmad/_config/files-manifest.csv` -- Line 401 (`scripts/render_skill.py`); update SHA-256.
- `tests/tools/test_render_skill.py` -- 29 tests. Fix lines 660 & 890 (`_bmad/config.user.toml` -> `_bmad/custom/config.user.toml` per `config_utils.py:1154`) so `new=True`/movement tests truly create a new generation; add tests for R1 (`assets/`), R6 (`PermissionError`), R8 (mirror + manifest).
- `.github/workflows/ci.yml` (53-60), `tests/tools/run-ci-workflow-gates.ps1`, `references/*` -- Do not modify.

## Tasks & Acceptance

**Execution:**
- [x] `git` -- Fetch `origin main` and create `fix/restore-render-skill-hardening` off `origin/main` -- Clean product branch.
- [x] `_bmad/scripts/render_skill.py` -- Reconcile `b892e886` hardening + POSIX `PermissionError` wrapping onto BMAD 7.2.1 -- Restores invariants and CI gate.
- [x] `.agents/skills/bmad/scripts/render_skill.py` -- Mirror `_bmad/scripts/render_skill.py` byte-for-byte -- Keeps BMAD setup in sync.
- [x] `_bmad/_config/files-manifest.csv` -- Update line 401 SHA-256 -- Syncs manifest hash.
- [x] `tests/tools/test_render_skill.py` -- Fix lines 660 & 890 (`_bmad/custom/config.user.toml`) and add R1/R6/R8 tests -- Restores real new-generation testing and blocks future drift.
- [x] `git` / PR -- Verify locally, validate commit with `npx --no-install commitlint`, commit, push, open PR to `main`, and monitor all checks through completion.
- [ ] PR -- Confirm end-to-end green CI after the Build Auto workspace-ownership gate is repaired.

**Acceptance Criteria:**
- AC-1: WHEN the exact CI venv (`jinja2==3.1.6`) runs `tests/tools/test_render_skill.py -v`, all tests shall pass (0 failures, 0 errors).
- AC-2: WHEN `render_skill.py --require-version 2` runs on `bmad-build`, `bmad-agent-po` (with `assets/`), and `bmad-code-review`, each shall exit 0 and emit rendered workflow text.
- AC-3: WHEN `run-ci-workflow-gates.ps1`, `test_bmad_loop_hook.py`, `test_production_authority_guard.py`, and `test_git_whitespace_policy.py` run, all shall pass with `.github/workflows/ci.yml` and `references/` untouched.
- AC-4: WHEN the PR runs GitHub `CI`, `Validate workflow policy` shall pass and downstream `ci` jobs shall execute and report results.

## Implementation Notes

- The branch is ready at the recorded baseline. Complete the code and local checks first. The workflow owner handles commit validation, commit, push, PR creation, and CI monitoring after review.
- Use `run-with-temp` for jobs that create disposable workspaces. Put temporary repository copies, environments, and build outputs under its `$TMPDIR`.
- The pinned Jinja2 run exercised all eight matrix rows with zero skips. R1 covers binary asset bytes, their generation key, the snapshot manifest, and in-memory stdout. R2 through R5 cover linked render paths, directory and file substitution, FIFO rejection, and descriptor-based cleanup. R6 verifies the permission diagnostic and exit code. R7 checks both empty overrides. R8 verifies both mirror bytes and the manifest hash.
- After the quick-review test correction, all 32 renderer, 91 production-authority, and 15 hook and whitespace tests passed. The PowerShell policy gate and all three version-2 skill renders passed. The runtime and setup renderer copies matched the manifest.
- Commitlint passed for `cdb5e26c083141543fdd039a0b10279077f090be`. The branch was pushed and [PR #9](https://github.com/Hexalith/Hexalith.Projects/pull/9) is open against `main`. The PR title was updated to a Conventional Commit, and the rerun of its commitlint job passed.
- [GitHub CI](https://github.com/Hexalith/Hexalith.Projects/actions/runs/49120669474) passed `Validate shared skill renderer`. `Validate Build Auto workspace ownership` then exited 2 because `python3 .agents/skills/bmad-build-auto/scripts/tests/test_workspace_ownership.py` could not open the fixture. The fixture was deleted in `aa1b421d4bc1f4d95f67cf397c9c12baf0d234e4` and checks workflow instructions that were also replaced there. AC-4 remains open because GitHub skipped downstream `ci`.
- [CodeQL](https://github.com/Hexalith/Hexalith.Projects/actions/runs/49120669402) passed. [Dependency Review](https://github.com/Hexalith/Hexalith.Projects/actions/runs/49120669420) reported that the repository does not support the check. `gh pr checks 9 --watch --interval 20` reached terminal results and returned exit 1 for the failed checks.
- PR #9 merged to `main` as `35677acd8fba2a69597a587e8155ba66d8da4cbf`. [Post-merge CI](https://github.com/Hexalith/Hexalith.Projects/actions/runs/49124581862) passed the shared renderer check, hit the same missing Build Auto workspace-ownership fixture, and skipped downstream `ci`.

## Plan Change Log

## Review Triage Log

| Finding | Verdict and route | Evidence |
| --- | --- | --- |
| R3, staging link at the destination after a failed rename check | low, reject | The renderer detects the changed identity and refuses to accept a snapshot or read the target. The pre-existing fixture requires preserving the foreign link. Removing it by name would broaden the fix and risk modifying an entry the renderer does not own. |
| R2, linked `_bmad` configuration reads | medium, defer | Central configuration and setup discovery precede snapshot publication, so they can read through a linked `_bmad` before the restored publication guard halts. This also occurs in the historical hardening and is separate from snapshot reads. |
| R3, mutation during the final identity pass | medium, defer | The restored verifier rechecks identities after hashing, but a mutable tree can change after an individual check. The CLI emits the verified in-memory workflow. Stronger guarantees about subsequent filesystem readers need a separate design. |
| R5, staging directory ownership before open and for nested cleanup | high, defer | Historical cleanup is relative to the held descriptor. It cannot establish ownership of a foreign directory already present when the descriptor is first acquired. This review found a separate ownership-hardening issue. |
| R4, ordering of regular-file reads and FIFO rejection | false, reject | The approved matrix requires refusing to read the FIFO itself. Each member is type-checked before reading, and regular-file opens use `O_NONBLOCK` with an identity recheck. The historical notes about checking every descendant before any read describe a stricter ordering. |
| R1, portable asset path assertion | low, patch | The renderer emits a path using `as_posix()`. The expected test value must use the same path format on Windows. |

## Design Notes

- `git diff aa1b421d..37979b77 -- _bmad/scripts/render_skill.py` is empty, so `b892e886` preserves full BMAD 7.2.1 behavior.
- Catching only `PermissionError` in POSIX `_publish` restores upstream sandbox guidance while keeping generic `OSError` propagation exact for failure-injection tests.
- Fixing `_bmad/config.user.toml` -> `_bmad/custom/config.user.toml` at `tests/tools/test_render_skill.py:660,890` fixes silent reuse in BMAD 7.2.x without weakening any assertion.

## Verification

**Commands:**
- Fresh venv (`jinja2==3.1.6`): `PYTHONDONTWRITEBYTECODE=1 "$venv/bin/python" -m unittest tests/tools/test_render_skill.py -v` -- expected: `OK`.
- `pwsh ./tests/tools/run-ci-workflow-gates.ps1` -- expected: exit 0.
- `PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_bmad_loop_hook.py tests/tools/test_git_whitespace_policy.py -v` -- expected: `OK`.
- Fresh venv (`pyyaml==6.0.3`): `PYTHONDONTWRITEBYTECODE=1 "$venv/bin/python" -m unittest tests/tools/test_production_authority_guard.py -v` -- expected: `OK`.
- `uv run --no-cache _bmad/scripts/render_skill.py --project-root . --skill .agents/skills/<skill> --require-version 2` (`bmad-build`, `bmad-agent-po`, `bmad-code-review`) -- expected: exit 0.
- `cmp _bmad/scripts/render_skill.py .agents/skills/bmad/scripts/render_skill.py`, SHA-256 check vs `_bmad/_config/files-manifest.csv`, `git diff --check`, `git submodule status` -- expected: identical copies, matching hash, clean whitespace, untouched submodules.
- `npx --no-install commitlint --edit <msg-file>` and `gh pr checks --watch` -- expected: valid Conventional Commit; PR passes `Validate workflow policy` and downstream `ci` jobs report results.
