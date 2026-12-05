---
title: Restore the scheduled Projects package-mode AppHost E2E job
type: bugfix
ticket: ''
created: '2026-12-05'
status: blocked
blocked_reason: 'Local Release package startup and exact teardown verified. Ordinary Chromium smoke is 7/8 because the primary Projects read route has no approved current LegacyRollback evidence. The remaining browser phases did not run, and the scheduled workflow delivery is owned by Hexalith.CiCd.'
baseline_revision: '5b64c5390fdeb50d14f976ec28e079a1de5e78a9'
route: full
route_source: auto
risk: high
review: ''
review_source: ''
lenses_ran: []
review_loop_iteration: 0
context:
  - AGENTS.md
  - module/README.md
  - docs/runbooks/projects-topology.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Restore the scheduled managed AppHost E2E lane without weakening package-mode qualification. A successful scheduled job must prove AppHost readiness, passing Playwright phases with retained results, and verified teardown.

The ordinary `src/Hexalith.Projects.AppHost` is the required startup target. The separate package-fixture AppHost may supply the subsequent actual-owner browser proof, not replace the ordinary startup and compatibility phases.

## Boundaries & Constraints

- Keep `CI=true`, the released package graph, catalog admission, mTLS, workload binding, and the compatibility and actual-owner browser assertions.
- Do not change pins, Story 1.17, production configuration or V1Only. Do not deploy or rerun G-6 or build-and-test.
- Hexalith.CiCd owns workflow delivery. No new test credential values or sensitive artifacts belong in logs, job reports, or Git.
- Work locally. Do not edit the delivered workflow or perform remote mutations, staging, commits, or pushes. Keep planned-but-unverified CI integration distinct from verified local changes.
- Run 47255679907 remains on `5a42aabc6b35186d180b66dd04e0ca26a3cf3f1d`. Code or workflow fixes need a new SHA and cannot alter that run.

</frozen-after-approval>

## Code Map

- `src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs` and its project file — ordinary composition is compiled only with source references. It needs exact owner artifacts, disposable catalog custody and a trusted workload issuer. EventStore.Aspire 5.8.0 already exposes the catalog composition API required here.
- `src/PlatformMtlsHelpers.targets` — Platform-owned Dapr mTLS helpers. The existing package fixture integrates them with tooling from the pinned Builds CLI.
- `tests/Hexalith.Projects.PackageFixtures.AppHost/` — existing package composition and owner artifact selection, with separate compatibility and actual-owner graphs.
- `tests/e2e/run-live-apphost.sh` and `tools/qualification/run_supported_project_reads.py` — the scheduled shell starts the ordinary host, then unconditionally invokes a private source-only browser launcher. That launcher forces sibling project references, which `Directory.Build.props` rejects in CI.
- `.github/actions/nightly/action.yml` and `tests/e2e/package.json` — the existing module action invokes `test:package` against prepared Release outputs. A standalone scheduled job needs its own build or verified same-SHA artifacts.
- `tests/Hexalith.Projects.PackageFixtures/PackageFixtureRun.cs` and `tests/e2e/playwright.config.ts` — the package runner executes smoke, full, repeat, retry, and actual-owner Chromium phases plus four native scenarios. It requires nonempty zero-skip results and awaits stop and cleanup. The browser outputs currently remain in private scratch.

## Tasks & Acceptance

- [x] Keep the ordinary AppHost as the startup target.
- [x] In `src/Hexalith.Projects.AppHost`, compose the existing verified owner catalog and shared mTLS in package mode using the existing fixture's pinned Builds tooling precedent and the actual owners' selected build outputs. Retain the protected workload and catalog custody requirements. Extend `OrdinaryRunModeCompositionTests` to exercise this composition with package-mode outputs.
- [ ] In `tests/e2e/run-live-apphost.sh`, keep ordinary startup and compatibility and use the existing package-compatible proof for the mandatory actual-owner Playwright phase. Implemented the two phases with disposable provisioning. The live check has not passed the ordinary smoke gate to reach the actual-owner phase.
- [x] Export attempt-specific non-sensitive browser results and structured startup and teardown outcomes. Keep private scratch, credential-bearing state, traces, screenshots, and raw diagnostics out of retained artifacts. Make an incomplete phase or unproven cleanup fail the job.
- [x] Document remaining scheduled workflow provisioning, Release build or artifact inputs, and artifact upload for Hexalith.CiCd #18. Do not change delivered YAML.

When the scheduled package-mode lane runs with a complete test environment, all required browser phases shall report nonempty passing results with zero skips. When AppHost activation occurs, the run shall verify cleanup of the exact owned instance before concluding. When activation fails, the job shall retain a safe failure summary and distinguish an unstarted host from an unverified stop.

## Implementation Notes

The job-only retry passed the password guard and reached the ordinary catalog's explicit package-mode refusal. No AppHost or Playwright artifact was produced. MSBuild confirms the package-mode build selects `UseHexalithProjectReferences=false` and omits the source compilation symbol. Forcing it true fails `RejectUnsafeHexalithProjectReferenceMode`.

The local candidate passed the Release build, 23 focused C# cases, five Python diagnostics cases, Playwright typecheck, shell syntax and the package-dependency gate. Disposable live attempt `bq8un0qt` verified ordinary startup, tenant seeding and absence of the exact owned AppHost session, applications, sidecars and containers after cleanup. The repeatable smoke result was seven of eight passing and zero skipped. The primary protected read case in `projects-authentication.spec.ts:130` could not render Project details because no approved current read-cutover evidence was supplied. No route guard, production setting, workflow or test assertion was weakened.

Retained local evidence: [summary](../../tests/e2e/scheduled-package-evidence/attempt-bq8un0qt/summary.json), [smoke](../../tests/e2e/scheduled-package-evidence/attempt-bq8un0qt/smoke.json), and [ordinary lifecycle](../../tests/e2e/scheduled-package-evidence/attempt-bq8un0qt/ordinary-lifecycle.json). [Workflow handoff](../../docs/runbooks/projects-topology.md#scheduled-package-mode-e2e).

## Plan Change Log

## Review Triage Log

## Verification

- Query the project with `run-with-temp env CI=true dotnet msbuild src/Hexalith.Projects.AppHost/Hexalith.Projects.AppHost.csproj -p:Configuration=Release -getProperty:UseHexalithProjectReferences,DefineConstants` and require that sibling project references remain off.
- Build and run the focused ordinary composition tests in Release package mode from a disposable workspace.
- With the protected inputs available, run the selected Release package-mode ordinary AppHost and the complete relevant browser entry point in a disposable workspace. Verify the retained per-phase counts and exact teardown before treating a new scheduled run as passing. Report exact missing inputs if this check cannot run.
