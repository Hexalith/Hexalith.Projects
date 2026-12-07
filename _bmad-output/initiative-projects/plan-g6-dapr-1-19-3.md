---
title: Support Dapr 1.19.3 in the Projects G-6 qualifier
type: bugfix
ticket: ''
created: 2026-12-07
status: built
baseline_revision: 99a73c7df9a4b9cd3ef375da766b30846ef4b2dc
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 0
context:
  - _bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md
  - _bmad-output/implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Projects CI already requests Dapr runtime 1.19.3 with CLI and .NET packages 1.19.1. The G-6 installer, runtime-image map, and version-derived governance switch cannot qualify that pair. Add an exact, opt-in governed 1.19.3 path that passes focused positive and refusal tests without claiming a hosted qualification or activating the policy.

## Boundaries & Constraints

**Always:** Require a reviewed execution selection, approved policy bytes, exact Git source closure, matching P1R, validated runtime provenance, and a clean Builds audit before admitting an actual successor run. Keep Projects Builds, Platform-selected catalog, workflow execution SHA and archive producer as separate identities. Preserve the existing historical and release behavior.

**Never:** Use floating latest, an old runtime image, a non-governed fallback, an inherited approval, or a passing not-required result for a selected successor. Do not change gitlinks, workflows' external action refs, historical policy and acceptance records, story status, production authority, or the renderer gate. Do not launch governed G-6 or dispatch Story 7.1. Approval of this implementation plan is not execution approval.

## I/O & Edge-Case Matrix

| ID | Input / State | Expected behavior |
| --- | --- | --- |
| DAPR-1 | Exact 1.19.1 CLI / 1.19.3 Linux amd64 runtime, valid archive selection | Verify the locked Builds Git blob and all four release archives. Confirm executable hashes and supported version checks. Place only the expected regular executables in private scratch. |
| DAPR-2 | Unselected or unsupported tuple, wrong blob/archive/executable, invalid base, or old runtime image | Refuse before executing unverified bytes. For an invalid selection or absent approval, refuse before downloading or starting resources. |
| DAPR-3 | Explicit successor selection with eligible synthetic inputs | CI selection, audit, runner and validator use the same policy. The governed path is required and binds receipts. Real admission additionally requires owner-approved inputs and exact-source P1R. |
| DAPR-4 | Missing, altered or cross-source P1R/catalog/selection/runtime receipt, a dirty checkout or non-green audit | Fail closed before resources for input defects. Refuse qualification if evidence changes afterward. |
| DAPR-5 | Historical 1.19.2 or existing release call | Preserve historical validation, fixture and decisions with no successor default. |

</frozen-after-approval>

## Code Map

- `tools/qualification/install_g6_current_tools.py` has the existing checksummed installer and limited pair set. Keep its historical API behavior and route 1.19.3 through separately verified archive-only material.
- `tools/qualification/run_g6_current.py` owns the runtime-dependent discriminator, fixed historical P1R validation and compact evidence. Keep that legacy validation intact. `run_g6_qualification.py` owns container identity, loopback ports and cleanup.
- `tests/tools/run_g6_ci_gate.py` and `.github/workflows/ci.yml` select the restore and G-6 policy. `.github/actions/prepare-g6-catalog/prepare.py` is the canonical read-only Git acquisition pattern. The pinned Builds `Tools/g6_current.py` validates the strict v1 policy and compact evidence, but does not check the new governed receipt set. Wrap it rather than changing the pinned implementation.

## Tasks & Acceptance

**Execution:**

- [x] `tools/qualification/` and `tests/tools/run_g6_ci_gate.py` — add a tracked, strict successor selection model bound to full policy SHA-256, with a named approval and execution-scope check. Keep its path in audited material. Revalidate exact external P1R and archive receipt bytes against the frozen HEAD and root map. Unknown, omitted for 1.19.3, pending, or mismatched selection must never enter the legacy path.
- [x] `install_g6_current_tools.py` — acquire only `Props/dapr-toolchain-sha256.json` at Builds `66bafeb09d3c2871118887e5e2fae842335201c2` and verify raw SHA-256 `ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095`. Use a private Git store and canonical Builds origin because that object is absent from Projects’ pinned Builds store. Verify and safely extract CLI, daprd, Placement and Scheduler. Do not install Sentry or claim it was exercised in this G-6 lane.
- [x] `run_g6_current.py` and `run_g6_qualification.py` — add digest-pinned, architecture-checked Placement and Scheduler base handling for read-only binary mounts. Maintain existing names, ports, Scheduler arguments and owned-resource cleanup. Retain archive, executable, selected base, launch, policy, catalog and exact P1R identities. Fail validation on missing or changed receipts or missing required native and cleanup proof.
- [x] `.github/workflows/ci.yml` and G-6 gate — make any reviewed successor opt-in fail closed and bind restore, audit, execution and validation to one selection. Leave the existing default input and release workflow intact. Use fixtures to prove routing and owner approval checks. Do not add a production selection that claims approval.
- [x] `tests/tools/test_install_g6_current_tools.py`, `test_run_g6_current.py`, `test_g6_qualification_runner.py`, `test_run_g6_ci_gate.py` and `test_current_g6_policy.py` — add positive hosted-input fixtures and refusal controls for DAPR-1 through DAPR-5. Do not start hosted or governed jobs.

**Acceptance criteria:**

- When the supported pair is selected by valid fixtures, all four binaries are bound to exact archives and the same approved-policy input reaches every tested phase.
- When the live graph or a direct pin differs from the effective tuple, the successor cannot proceed. Preserve Builds' ten AppHost targets, 33 support cases, real PostgreSQL restart and cleanup requirements.

## Implementation Notes

The opt-in lane verifies approved source and dependency inputs before launch, preserves the historical policy and release, and retains separately bound runtime, Platform package graph, fixture and hosted identity proof. No production selection, workflow dispatch, governed run, or authority change was made.

Verification after independent review and fixes: 105 Python tests passed, including the installer, gate, current and historical runners, exact policy, workflow whitespace, deferred proof mutations, and source mapper tests. An offline .NET 11.0.100 file-based AppHost probe corroborated the isolated restore-assets path. Workflow lint, the PowerShell workflow policy gate, production-authority index, and protected-input diff checks passed. The deliberately offline first probe hit NU1100 for its default AOT packs. The shape-only probe rerun explicitly used a framework-dependent synthetic app, with no change to the real target or its build flags.

## Plan Change Log

## Review Triage Log

| Verdict | Route | Evidence and correction |
| --- | --- | --- |
| Medium | Patch | The audited queue sees 1.19.3 even on historical nonmaterial changes. Keep ordinary change-selection behavior, but never let required 1.19.3 execution bypass explicit selection. |
| Medium | Patch | The hosted dispatch pulled PostgreSQL before verifying the locked archive identities. Move the successor pull behind verified archive provenance. |
| High | Patch | The historical resolved-project inventory does not include the package-mode file AppHost. Audit its actual resolved graph with the same controlled-package rules and retain the evidence. |
| High | Patch | Attached observation bytes were hashed but not interpreted. Verify their runtime, topology, provider and restart evidence against the current run. |
| High | Patch | A repeated native support row could satisfy the total count. Check distinct identities as well as native counts and selectors. |
| Medium | Patch | Matching claimed names do not express all accountable exact-digest decisions. Require explicit G-6 Policy and Builds execution decisions and all four P1R role decisions from owner-provisioned inputs. |
| Medium | Patch | GitHub job key is not its unique job ID. Retain the numeric job ID with the run, attempt and artifact identity. |

## Design Notes

The existing pinned Builds audit independently rejects four direct Platform AppHost package pins against Aspire 17.0.1. Docker, Kubernetes and Redis declare 17.0.0, and Keycloak declares 17.0.0-preview.1.26567.5. This fix must leave those refusals in force. The Builds and Platform owners must resolve that graph separately before activation. Exact matching successor P1R, a reviewed immutable control-plane base, the independent renderer repair, and named approval remain prerequisites to executing the resulting route.

## Verification

- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 -m unittest tests/tools/test_install_g6_current_tools.py tests/tools/test_run_g6_current.py tests/tools/test_g6_qualification_runner.py tests/tools/test_run_g6_ci_gate.py tests/tools/test_current_g6_policy.py` — all focused tests pass with no live launch. Baseline for installer, runner and CI gate is 33 passing tests.
- `run-with-temp env PYTHONDONTWRITEBYTECODE=1 python3 tools/planning/validate_production_authority.py --validate-index` — current entries continue to validate. No acceptance or authority change follows.
