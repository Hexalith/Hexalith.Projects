### DW-2: Correct the Hexalith.AI.Tools agent entrypoints to reference `hexalith-git-instructions.md` instead of the absent `hexalith-commit-instructions.md`.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: AGENTS.md, CLAUDE.md, and .github/copilot-instructions.md
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found the same broken guidance filename in all three agent entrypoints, preventing commit rules from being discovered.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit d0889739b33856e37a8cbbedbbb440940a43ab9b removed the absent hexalith-commit-instructions.md reference; references/Hexalith.AI.Tools/hexalith-llm-instructions.md:29-31 now names hexalith-git-instructions.md and all three entrypoints are byte-identical.

### DW-3: Make the Projects E2E dependency installation path suppress the recursive submodule postinstall command by construction.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: Projects E2E dependency installation
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Plain npm installation invoked `git submodule update --init --recursive --force`; only the inspected `CI=1` fallback prevented the forbidden mutation while current documentation still recommends an unsafe plain install.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit f03a8d6deb28dbc60062e176ab5813114d5a0ca3 resolved the unsafe install path; tests/e2e/README.md:22-29 requires CI=1 npm ci --ignore-scripts and .github/workflows/ci.yml:143-149 uses it.

### DW-4: Constrain BMAD legacy cleanup targets to direct descendants of the resolved `_bmad` root.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD legacy cleanup classifier in both agent copies
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Adversarial and edge-case reviews found that absolute or parent-traversal module names can escape `_bmad` before `shutil.rmtree` is called in both agent copies.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-legacy-cleanup-path-safety
resolution-undo: fbc12d6bdcb9408d53250ac593b2b7c43d82af87fb6abe8e4c7808ddf8728dcb 2026-08-25 7374617475733a206f70656e

### DW-5: Add isolated destructive-path tests for the BMAD legacy cleanup classifier and replacement-skill guards.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD legacy cleanup and replacement-skill test coverage
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Verification-gap review found no tests proving live config directories and sole installed skill copies are protected while only verified duplicates are removed.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-legacy-cleanup-path-safety
resolution-undo: fbc12d6bdcb9408d53250ac593b2b7c43d82af87fb6abe8e4c7808ddf8728dcb 2026-08-25 7374617475733a206f70656e

### DW-6: Validate `merge-help-csv.py` argument relationships before writing the target CSV.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: merge-help-csv.py
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Two independent reviewers found that `--legacy-dir` without `--module-code` reports an error only after shared configuration has already been mutated.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit c2f60e9cf0db942a54cd2c130884aec8459288f2; .agents/skills/bmad-bmb-setup/scripts/merge-help-csv.py:358-366 rejects --legacy-dir without --module-code before publication at line 416.

### DW-7: Make `merge-config.py` validate both documents before committing coordinated configuration writes.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: merge-config.py
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found that shared config is written before user config is loaded and converted, allowing an error to leave a partially applied configuration update.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit c2f60e9cf0db942a54cd2c130884aec8459288f2; .agents/skills/bmad-bmb-setup/scripts/merge-config.py:579-630 loads and serializes both prospective documents before the failure-atomic pair publisher runs.

### DW-8: Remove the workspace-specific absolute path from the checked-in Codex BMAD Loop hook commands.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: .codex/hooks.json
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found the hook commands hard-code the current checkout path, so hooks fail when the repository is cloned or moved.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e

### DW-9: Validate BMAD Loop task IDs and event names before using them in event filenames.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD Loop hook event filename handling
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found that separators or traversal segments from environment-derived identifiers can escape the events directory or make lifecycle hooks fail.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e

### DW-10: Render Quick Dev output into a validated temporary directory before replacing the previous workflow.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: Quick Dev workflow renderer
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found the renderer deletes prior Markdown before reading and writing replacements, so a later failure can leave Quick Dev missing or partially rendered.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit a0dea374b3b990a38e23357934817969ba4a03e4 replaced legacy Quick Dev rendering; _bmad/scripts/render_skill.py:295-319 renders to a sibling staging directory, atomically renames it, and cleans staging on every exit.

### DW-11: Add executable fixture coverage for Quick Dev renderer precedence, review-layer customization, placeholders, cleanup, and failure paths.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: Quick Dev renderer test coverage
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Verification-gap review found no test or normal gate invokes the new renderer, so syntactically valid but incomplete generated workflows can pass all current product checks.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-render-skill-fixture-coverage
resolution-undo: cd59c929b1db90412cd32cc4ca54c10fb3d7346e3c409daf3825a4ff991e43c4 2026-08-25 7374617475733a206f70656e

### DW-12: Add temporary-directory CLI tests for BMAD Loop hook event normalization and atomic delivery.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD Loop hook CLI test coverage
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Verification-gap review found no test exercises absent or present environment variables, payload key variants, task attribution, or canonical event emission.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e

### DW-13: Make BMAD Dev Auto detect external HEAD, status, and path-set drift before reviewing or committing changes.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD Dev Auto workflow
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found the unattended workflow derives and commits a baseline diff without ownership revalidation; the originating run directly experienced a concurrent root commit and submodule fast-forwards.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-build-auto-workspace-ownership
resolution-undo: 30119a05d487fd4a24797da98dce8f3d23409abcd886139546b8eb5d821df7a5 2026-08-25 7374617475733a206f70656e

### DW-14: Replace BMAD Dev Auto's unscoped revert instructions with isolated-worktree or owned-hunk reversal semantics.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: BMAD Dev Auto workflow
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Blind review found intent-gap and bad-spec loopbacks can erase concurrent edits because `revert code changes` has no path ownership or overlap guard.
status: done 2026-08-25
archived: 2026-10-23
resolution: resolved by sweep bundle dw-build-auto-workspace-ownership
resolution-undo: 30119a05d487fd4a24797da98dce8f3d23409abcd886139546b8eb5d821df7a5 2026-08-25 7374617475733a206f70656e

### DW-15: Add a Memories bounded-ledger test that refreshes an old workflow before trimming and then rejects its stale replay.

origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
location: Hexalith.Memories bounded workflow ledger tests
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
reason: Verification-gap review demonstrated that remove-and-reinsert watermark behavior can regress without any existing test failing once more than 256 workflow IDs are tracked.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit 9af726a336aa604b051e2203438dc15ee728e9ce added references/Hexalith.Memories/tests/Hexalith.Memories.Server.Tests/Actors/CaseIngestionCounterLogicTests.cs:164-190, which refreshes an old workflow at the 256-entry limit, trims, and rejects its stale replay.

### DW-16: Add a recurring managed live AppHost Playwright lane, including targeted AppHost startup smoke coverage, lifecycle ownership, and zero-live-skip enforcement.

origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
location: scheduled E2E workflow and AppHost Playwright lane
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
reason: Verification-gap review found the scheduled E2E job exercises only the offline lane and therefore cannot detect AppHost startup, discovery, authentication, or accidental live-test skips.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: Commit ae37c2341f026ddca29551156150193aba269a53; .github/workflows/ci.yml:13-14,145-203 defines the scheduled managed lane and teardown, tests/e2e/run-live-apphost.sh:31-63 owns lifecycle, and tests/e2e/reporters/zero-live-skip-reporter.ts:16-20 rejects empty or skipped live runs.

### DW-17: Implement and verify real browser OIDC authorization for projects-ui.

origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
location: projects-ui browser authentication
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
reason: Review found token state can target the discovered UI origin, but projects-ui has no browser OIDC or session assertion; the current real-Keycloak proof protects only the API access boundary.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: Commit ae37c2341f026ddca29551156150193aba269a53; src/Hexalith.Projects.UI/Program.cs:34-47,56-72 composes OIDC, authorization, token relay, and protected routes, while tests/e2e/specs/projects-authentication.spec.ts:5-40 proves the real Keycloak authorization-code challenge and HttpOnly session.

### DW-18: Provision deterministic projected-tenant and sibling reference, proposal, and UI-state fixtures with parallel-safe identifiers.

origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
location: AppHost-backed Projects E2E fixture provisioning
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
reason: The full AppHost-backed run exposed a missing tenant access projection plus fixed sibling IDs and placeholder states that the current test harness cannot establish independently.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: Commits 87bf82d597235b2663db385bfc8bc9d8b353478e and ae37c2341f026ddca29551156150193aba269a53; tests/e2e/support/factories/live-fixture-identities.ts:36-73 derives parallel-safe identities, tests/e2e/global-setup.ts:19-33 establishes tenant access, and src/Hexalith.Projects.AppHost/ProjectsLiveE2EFixtureProfile.cs:59-85 provisions profile-scoped sibling graphs.

### DW-19: Reconcile repository-required CRLF files with the default Git whitespace check.

origin: migrated from legacy ledger ("flat append from spec-prevent-submodule-skill-loading.md"), 2026-08-25
location: .editorconfig and Git whitespace configuration
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-prevent-submodule-skill-loading.md
reason: Review confirmed ordinary `git diff --check` flags carriage returns on newly added CRLF lines because no repository attribute or `core.whitespace=cr-at-eol` policy exists while `.editorconfig` requires CRLF.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: Commit fc359e96ba6dd83d8cfe9b2c0775bfcee1044443; .gitattributes:1 declares * whitespace=cr-at-eol, tests/tools/test_git_whitespace_policy.py:53-69 verifies acceptance of CRLF and rejection of real trailing whitespace, and .github/workflows/ci.yml:49-52 runs the gate.

### DW-20: Enforce the canonical ProjectMetadata displayName requirement without falling back to a legacy top-level name.

origin: migrated from legacy ledger ("flat append from spec-resolve-create-project-metadata-class-enforcement.md"), 2026-08-25
location: Create Project endpoint ProjectMetadata validation
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-resolve-create-project-metadata-class-enforcement.md
reason: Review confirmed the OpenAPI schema requires `projectMetadata.displayName`, but the pre-existing direct endpoint accepts a canonical object with a missing or blank displayName when a top-level name is supplied; this is outside the bounded metadataClass E-9 correction.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: Commit 97b7d2e5a0169d6c21279b5505dc36a717e19237; src/Hexalith.Projects.Server/ProjectsDomainServiceEndpoints.cs:596-610 rejects missing or blank canonical projectMetadata.displayName without legacy top-level fallback, with null/omitted/empty/whitespace coverage at tests/Hexalith.Projects.Server.Tests/CreateProjectEndpointTests.cs:109-145.

### DW-21: Align proposal-confirmation file-reference ID ordering between accepted HTTP requests and generated-client fingerprints.

origin: migrated from legacy ledger ("flat append from spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md"), 2026-08-25
location: proposal-confirmation endpoint and generated client
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md
reason: Review confirmed the pre-existing endpoint accepts unsorted `fileReferenceIds` after sorting them for validation and server hashing, while the generated helper hashes the caller's original array order.
status: done 2026-08-28
archived: 2026-10-23
resolution: already resolved: Commit 005c2d5d8fea513a8c15c0fb95d0da0fd1fcc5e8; src/Hexalith.Projects.Client/Generated/HexalithProjectsIdempotencyHelpers.g.cs:225 ordinally orders FileReferenceIds before hashing, with parity coverage at tests/Hexalith.Projects.Client.Tests/ClientGenerationTests.cs:729-751.

### DW-22: Align proposal-confirmation null fileReferenceIds semantics between the server and generated client.

origin: migrated from legacy ledger ("flat append from spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md"), 2026-08-25
location: proposal-confirmation endpoint and generated client
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md
reason: Review confirmed the pre-existing endpoint accepts null `fileReferenceIds` when no file references exist and hashes an empty array, while the generated helper hashes the null property as null.
status: done 2026-08-28
archived: 2026-10-23
resolution: already resolved: Commit 005c2d5d8fea513a8c15c0fb95d0da0fd1fcc5e8; src/Hexalith.Projects.Client/Generated/HexalithProjectsIdempotencyHelpers.g.cs:225 maps null FileReferenceIds to Array.Empty<string>(), with null/empty parity coverage at tests/Hexalith.Projects.Server.Tests/Queries/ProposeNewProjectEndpointTests.cs:366-387.

### DW-23: Restore monotonic sprint tracker chronology after the pre-existing last_updated timestamp regression.

origin: migrated from legacy ledger ("flat append from spec-canonicalize-reference-health-freshness-vocabulary.md"), 2026-08-25
location: _bmad-output/implementation-artifacts/sprint-status.yaml
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-canonicalize-reference-health-freshness-vocabulary.md
reason: Review confirmed the sprint tracker records July 31 action completions while its pre-existing dirty `last_updated` value moves backward to July 19, which may cause incremental consumers to miss updates.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit 729798ab09cbff27223e06c019a1532865713da1 advanced sprint chronology; current _bmad-output/implementation-artifacts/sprint-status.yaml:2 records last_updated 2026-08-03T08:21:35+02:00, later than the July 31 completions.

### DW-24: Reconcile the U+2028/U+2029 sprint action promised by its approved July 31 duplicate-trigger closure proposal.

origin: migrated from legacy ledger ("flat append from spec-canonicalize-reference-health-freshness-vocabulary.md"), 2026-08-25
location: _bmad-output/implementation-artifacts/sprint-status.yaml
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-canonicalize-reference-health-freshness-vocabulary.md
reason: Review confirmed the pre-existing approved proposal states that the action was moved to done while the sprint tracker still leaves the matching action in-progress; the originating correction intentionally changed only the freshness-vocabulary action.
status: done 2026-08-25
archived: 2026-10-23
resolution: already resolved: Commit 729798ab09cbff27223e06c019a1532865713da1 moved the U+2028/U+2029 action to done; current _bmad-output/implementation-artifacts/sprint-status.yaml:203-209 records done with fresh green evidence.

### DW-25: Preserve caller cancellation through Web warning/dashboard list and diagnostic requests.

origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
location: ProjectWarningsDashboardSource
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
reason: Review confirmed `ProjectWarningsDashboardSource` catches `OperationCanceledException` through its general exception handlers, returning safe feedback or a synthetic unavailable row instead of propagating requested cancellation; this production behavior predates the coverage-only change.
status: done 2026-08-28
archived: 2026-10-23
resolution: already resolved: Commit 8b60ab6fcd5d9fd371dd711717f71b1362c720f7; src/Hexalith.Projects.UI/Diagnostics/ProjectWarningsDashboardSource.cs:41-43 and :86-88 propagate requested cancellation, with coverage at tests/Hexalith.Projects.UI.Tests/Diagnostics/ProjectWarningsDashboardSourceTests.cs:164-219.

### DW-26: Make the Web diagnostic-unavailable tile drill-in select only rows represented by its count.

origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
location: Web diagnostic-unavailable tile filter
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
reason: Review confirmed the tile count tracks diagnostic failures while its existing state-only filter selects every `ReferenceState.Unavailable` row, including ordinary unavailable references; changing filter semantics was outside the coverage-only task.
status: done 2026-08-28
archived: 2026-10-23
resolution: already resolved: Commit 8b60ab6fcd5d9fd371dd711717f71b1362c720f7; src/Hexalith.Projects.UI/Components/Pages/Home.razor:390-393 applies the diagnostic-only drill-in predicate defined at src/Hexalith.Projects.UI/Diagnostics/ProjectWarningsDashboardMapper.cs:63-66, with coverage at tests/Hexalith.Projects.UI.Tests/Components/ProjectInventoryPageTests.cs:189-220.

### DW-27: Define and align warning diagnostic scan cardinality across Web, MCP, and CLI.

origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
location: Web, MCP, and CLI warning scans
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
reason: Review confirmed Web enriches every returned visible Project while MCP and CLI scan at most 25 Projects, and MCP also uses query `Take` to bound the scanned set; inventories larger than the bound can therefore produce surface-specific unavailable counts.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e
decision: 2026-08-25 Shared 25-project window — Define one deterministic 25-project diagnostic window shared by Web, MCP, and CLI, keep inventory totals separate from scanned-warning totals, decouple MCP output Take from scan scope, and add inventories-over-25 parity tests.

### DW-28: Define MCP warning-queue output when diagnostics fail but no healthy warning row is emitted.

origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
location: MCP warning resource
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
reason: Review confirmed the existing MCP warning resource carries `DiagnosticUnavailable` only on emitted warning rows, so a nonzero count is unobservable from an empty warning queue; the approved spec explicitly reserved no-row semantics for a separate contract decision.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e
decision: 2026-08-25 Add summary resource — Add a dedicated MCP warning-scan summary DTO and resource that always emits scan cardinality and DiagnosticUnavailable while leaving warning rows unchanged, then update dispatch, documentation, and contract tests.

### DW-29: Build the MCP operational dashboard from one visible-inventory snapshot.

origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
location: MCP operational dashboard
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
reason: Review confirmed the existing dashboard reads inventory once for lifecycle totals and again inside warning scanning, so concurrent inventory changes can yield counters derived from different snapshots; production scan restructuring was outside the coverage-only task.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e

### DW-30: Add the mandatory 6.1-P1R prerequisite to the Story 6.4 implementation artifact.

origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
location: Story 6.4 implementation artifact
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
reason: Review confirmed the pre-existing Story 6.4 `blocked_by` metadata and entry-condition prose omit P1R even though the current Epic 6 dependency context requires accepted P1R for later consumers; Story 6.4 was outside the candidate-baseline patch.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-story-6-4-prerequisite-truth
resolution-undo: 9de8bb3b016b3f891a16d3ddf291689d8b5209123894ba2af7a022516c412931 2026-09-05 7374617475733a206f70656e

### DW-31: Replace Story 6.4's stale current EventStore 3.86.0 observations with the truthful unaccepted 3.88.0 candidate state.

origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
location: Story 6.4 implementation artifact
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
reason: Review confirmed the pre-existing Story 6.4 artifact still calls 3.86.0 the current central pin after the source, catalog, and committed runner candidate moved to 3.88.0; Story 6.4 was outside the candidate-baseline patch.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-story-6-4-prerequisite-truth
resolution-undo: 9de8bb3b016b3f891a16d3ddf291689d8b5209123894ba2af7a022516c412931 2026-09-05 7374617475733a206f70656e
decision: 2026-08-28 Modernize current observation — Replace Story 6.4's 3.86.0 claim with the exact unaccepted 3.97.0 catalog and stale 3.90.0 runner split, retain the 3.70.1 rollback baseline, and preserve the story's blocked state.
decision: 2026-08-28 Modernize current observation — Replace Story 6.4's 3.86.0 claim with the exact unaccepted 3.97.0 catalog and stale 3.90.0 runner split, retain the 3.70.1 rollback baseline, and preserve the story's blocked state.

### DW-32: Bind canonical readiness artifacts to the actual module-manifest byte hash.

origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
location: canonical readiness fixture and module manifest
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
reason: Review confirmed the pre-existing readiness fixture uses a synthetic all-`A` `manifestHash` even though production run evidence computes SHA-256 from the manifest file, allowing the fixture to validate without proving the manifest identity it cites.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-readiness-evidence-identity
resolution-undo: 0e50a15ad24c573f405846987442bab6fba21795f2c13dcc294bdc7ab5f71411 2026-09-05 7374617475733a206f70656e

### DW-33: Bind passing readiness rows to normalized filter, fixture, manifest, and hash identities in module-run evidence.

origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
location: ArtifactBindsToRow readiness evidence validation
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
reason: Review confirmed the pre-existing `ArtifactBindsToRow` check compares only the module subcommand and profile, so a row declaring a filter and fixture can pass with an artifact that records neither; broadening the evidence contract was outside the pin-revalidation patch.
status: done 2026-09-05
archived: 2026-10-23
resolution: resolved by sweep bundle dw-readiness-evidence-identity
resolution-undo: 0e50a15ad24c573f405846987442bab6fba21795f2c13dcc294bdc7ab5f71411 2026-09-05 7374617475733a206f70656e

### DW-37: A symlink cycle nested inside an already-validated cleanup target can make find_skill_dirs and count_files raise an unhandled RecursionError instead of the documented JSON exit-2 contract.
origin: spec-deferred 6e82e0d0ef7e
location: .agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:find_skill_dirs,count_files
source_spec: `spec-legacy-cleanup-path-safety.md`
severity: medium
reason: Both functions catch only (OSError, RuntimeError) around their Path.rglob() calls. rglob recurses into symlinked subdirectories, so a self-referential symlink inside a target's subtree (not the top-level target itself, which is already rejected by the direct-child symlink guard in resolve_cleanup_targets) can trigger unbounded recursion. This traversal behavior predates this diff -- both functions used the same rglob pattern before this change, with no handling for this case either.
status: done 2026-08-27
archived: 2026-10-23
resolution: already resolved: .agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:196 and :422 use Path.rglob, which does not follow symlinked directories under the current Python runtime; a focused nested self-cycle probe returned normally with empty results.

### DW-38: Follow-up review still recommended for dw-legacy-cleanup-path-safety after the damping cap was spent
origin: review-budget-followup
location: n/a
source_spec: `spec-legacy-cleanup-path-safety.md`
severity: low
reason: The follow-up-review damping cap (limits.max_followup_reviews = 1) was spent with the story finalized (status: done, verify green) while the review pass still recommended an independent follow-up. The work was committed by bmad-loop run 20260825-081747-f4a1; this entry preserves the lingering recommendation for a deliberate later review.
status: done 2026-10-23
archived: 2026-10-23
decision: 2026-08-27 Run bounded follow-up — Run exactly one independent review over the synchronized cleanup scripts and tests, patch only newly substantiated in-scope defects, and preserve DW-36 as separately tracked work.
resolution: spec-five-deferred-bmad-integrity-items.md; Exactly one dedicated independent follow-up identified four vendor-update regressions. Restored direct-child target validation, live migration protection, mandatory safe external SKILL.md replacements, and guarded JSON/exit-2 inspection failures across all six scripts. Restored eleven safety tests alongside eleven existing quarantine/CI/synchronization tests and added low-level filesystem-error preservation controls; final canonical suite passed 23/23. Explicit stat/lstat and scandir operations prevent Python predicate/traversal error suppression from bypassing guards. Current quarantine transaction behavior is preserved; DW-36 remains separately open.


### DW-39: Existing-generation verification follows symlinked output files, so matching external bytes can satisfy an immutable snapshot check.
origin: spec-deferred bfaafa1248ab
location: _bmad/scripts/render_skill.py:279
source_spec: `spec-render-skill-fixture-coverage.md`
severity: high
reason: `_verify_existing` builds its file set with `Path.is_file()` and hashes outputs with `Path.read_bytes()`; both follow symlinks. A symlink to external bytes matching the manifest therefore verifies successfully, while the external target can change after verification without changing the generation directory or manifest.
status: done 2026-10-23
archived: 2026-10-23
resolution: Reject unlinked-directory violations, symlinks and nonregular entries before reading an existing snapshot. Hermetic CLI cases cover linked outputs, manifest, nested directory, whole generation, dangling links and FIFO while preserving links and external bytes. Evidence: spec-dw-39-43-renderer-snapshot-hardening.md; tests/tools/test_render_skill.py (17/17 passing, no skips).

### DW-40: The fixture suite's `assert_manifest_integrity` helper re-derives root_hash, generation_hash, and project_slug with its own copy of the renderer's hashing/slugging formulas instead of importing the re
origin: spec-deferred c023fdd6d1ee
location: tests/tools/test_render_skill.py:316-358
source_spec: `spec-render-skill-fixture-coverage.md`
severity: medium
reason: `tests/tools/test_render_skill.py` recomputes `_sha256(str(project_root).encode())[:12]` and `_sha256(_canonical_json(inputs))[:20]` inline rather than calling into `render_skill.py` (already loadable via the file's own `_load_renderer_module()` helper). A regression in the real hashing/slugging algorithm would be mirrored by the test's parallel implementation and pass silently.
status: done 2026-10-23
archived: 2026-10-23
resolution: Extract shared root-hash, project-slug and generation-hash helpers used by render() and assert_manifest_integrity(). Retain independent byte hashes and add literal fixed vectors for path identity, slug fallback/truncation and Unicode canonical input. Evidence: spec-dw-39-43-renderer-snapshot-hardening.md; tests/tools/test_render_skill.py (17/17 passing, no skips).

### DW-41: The keyed review layer's `when` clause is only ever asserted absent from rendered output, never asserted present for a layer whose `when` clause survives to the final resolution.
origin: spec-deferred f63e08052e13
location: _bmad/scripts/render_skill.py:171-172
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
reason: `test_layer_precedence_lists_and_keyed_review_replacement` only exercises the negative case (`assertNotIn("Run only when: always", rendered)`) for a layer whose `when` field is dropped by a whole-table override. No fixture keeps a `when` clause on a surviving layer through to final render, so a regression in the `Run only when: {value}` formatting at `render_skill.py:172` would go undetected.
status: done 2026-10-23
archived: 2026-10-23
resolution: Add a surviving review-layer condition fixture asserting the exact rendered Run only when line and the resolved manifest value; retain whole-table replacement coverage that removes a condition. Evidence: spec-dw-39-43-renderer-snapshot-hardening.md; tests/tools/test_render_skill.py (17/17 passing, no skips).

### DW-42: The `customization.workflow.open_spec` field's special-cased empty-string allowance has no fixture coverage.
origin: spec-deferred 8b5c84060986
location: _bmad/scripts/render_skill.py:180
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
reason: `_resolve_customization_value` at `render_skill.py:180` hardcodes `label == "customization.workflow.open_spec"` as an exception permitting an empty override even when the default is non-empty. No fixture defines an `open_spec` customization key, so this named carve-out ships with zero coverage.
status: done 2026-10-23
archived: 2026-10-23
resolution: Add a nonempty-default open_spec fixture with an empty user override, immutable prior generation and empty manifest value, plus a control that rejects an empty override for another required string. Evidence: spec-dw-39-43-renderer-snapshot-hardening.md; tests/tools/test_render_skill.py (17/17 passing, no skips).

### DW-43: No fixture demonstrates the existing render-source escape guard, so a regression there would ship undetected.
origin: spec-deferred e5621d164d42
location: _bmad/scripts/render_skill.py:105-106
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
reason: `_load_sources` at `_bmad/scripts/render_skill.py:105-106` resolves each candidate source and raises `RenderError(f"render source escapes skill directory: {name}")` when the resolved path is not relative to `skill_dir` (guarding against a symlinked or otherwise escaping source file). `tests/tools/test_render_skill.py` has no fixture that creates such a source and asserts this HALT message, so a regression that weakens or removes the check would pass the current suite silently.
status: done 2026-10-23
archived: 2026-10-23
resolution: Add a CLI source-escape fixture proving external Markdown symlinks halt without publication or target mutation, plus an internal-source-link positive control. Evidence: spec-dw-39-43-renderer-snapshot-hardening.md; tests/tools/test_render_skill.py (17/17 passing, no skips).

### DW-44: Introduce an admission state (responseState, components, recoveryActions) for the Conversation-start read.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects/Context/ProjectContextInclusionPolicy.cs
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
reason: ProjectContextInclusionPolicy.Assemble hardcodes Assembled on the success path and the wire DTO deliberately omits AssemblyOutcome, so a Chatbot receiving 200 has no signal on which to withhold a first response. 200 means "authorized", not "usable".
status: done 2026-09-05
archived: 2026-10-23
resolution: already resolved: Commit d3a115df3c7243204ce9fe76757d39937761477f; src/Hexalith.Projects.Contracts/Queries/ConversationStartSetupResponse.cs:14-46 defines ResponseState, Components, and RecoveryActions, and src/Hexalith.Projects.Server/Queries/GetConversationStartSetupQueryHandler.cs:60-65,86-100 computes admission state and omits setup when unavailable.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-45: Bind the Conversation-start snapshot to an authorized projectVersion.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Contracts/Models/ConversationStartSetup.cs
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
reason: ProjectDetailItem carries a Sequence watermark but the DTO explicitly excludes it, enforced by GetConversationStartSetup_BodyDoesNotContainAuditMetadata. Nothing ties the setup a Chatbot admits on to a Project version, so a concurrent archive or setup update is undetectable by the caller.
status: done 2026-09-05
archived: 2026-10-23
resolution: already resolved: Commit d3a115df3c7243204ce9fe76757d39937761477f; src/Hexalith.Projects.Server/Queries/GetConversationStartSetupQueryHandler.cs:86-90 binds ProjectVersion to detail.Sequence, with version and persisted AsOf assertions at tests/Hexalith.Projects.Server.Tests/Queries/GetConversationStartSetupQueryHandlerTests.cs:46-51.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-46: Evaluate exactly-one-Folder eligibility on the Conversation-start read.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:126
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
reason: The handler constructs ProjectContextReferenceEvidence with ProjectFolder null and empty collections while authorization.ProjectDetail already carries ProjectFolderReference. A Project with no Folder, an archived Folder, or an ambiguous Folder produces the same admissible-looking 200.
status: done 2026-09-05
archived: 2026-10-23
resolution: already resolved: Commit d3a115df3c7243204ce9fe76757d39937761477f; src/Hexalith.Projects.Server/Queries/GetConversationStartSetupQueryHandler.cs:55-65 requires the singular ProjectDetailItem.ProjectFolder to be Included and returns Unavailable without setup otherwise, covered at tests/Hexalith.Projects.Server.Tests/Queries/GetConversationStartSetupQueryHandlerTests.cs:66-76.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-61: Enforce the declared bounded-collection limits on the conversation-start response.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Contracts/Models/ConversationStartSetup.cs
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The spine constrains goals and userInstructions to 16 items with per-item length 1 to 512, and the source-kind arrays to 4 items, but ConversationStartSetup copies whatever the projection holds with no truncation or validation, so the server can emit a body violating its own published schema. Story 3.5 deviation L3 accepted this on the stated grounds that the lengths are bounded upstream in ProjectSetup validation; that premise is false, as no count or length check on Goals or UserInstructions exists anywhere in src/. Deferred to Story 6.7 because enforcement changes legacy response behavior for already-stored oversized setups.
status: done 2026-08-26
archived: 2026-10-23
resolution: already resolved: src/Hexalith.Projects/Aggregates/Project/ProjectCommandValidator.cs:41-43 and :850-893 enforce the exact 16-item/512-character and 4-source-kind bounds declared at src/Hexalith.Projects.Contracts/openapi/hexalith.projects.v1.yaml:3917-3946; git blame attributes the checks to pre-origin commits a12ca891 and 88be25e2.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-65: Define the accepted serialization grammar for readiness verification commands before broadening identity binding beyond the current canonical token form.
origin: spec-deferred cf4fbe1482fb
location: references/Hexalith.Builds/src/libraries/Hexalith.Builds.Tooling/Evidence/ReadinessEvidenceValidator.cs:1161
source_spec: `spec-readiness-evidence-identity.md`
reason: Review could not establish whether readiness rows are required to use the current space-delimited `--manifest`, `--profile`, and `--filter` form or may use equals forms, quoted/escaped values, shell wrappers, and trailing operators. An authoritative producer/consumer contract plus representative accepted commands would settle the question.
status: done 2026-09-06
archived: 2026-10-23
resolution: already resolved: Commit d0049833f2ac0416075eed37f173712f3ac90e56; references/Hexalith.Builds/README.md:288-298 defines the accepted canonical space-delimited readiness command grammar, references/Hexalith.Builds/test/Hexalith.Builds.Evidence.Tests/ReadinessEvidenceValidatorTests.cs:158-202 rejects noncanonical identity forms, and references/Hexalith.Builds/test/Hexalith.Builds.Module.Tests/ModuleRunEvidenceSerializationTests.cs:205-247 pins producer serialization.

### DW-47: Derive dual-principal authority (delegation, workload, scopes, audience) for Conversation-start reads.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Authorization/ProjectAuthorizationGate.cs:350
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
reason: HttpContextProjectTenantContextAccessor resolves only a tenant claim and a NameIdentifier/sub principal; no delegation, scope or audience is derived anywhere in Hexalith.Projects.Server. A delegated Chatbot workload is authorized as if it were the original actor, which is the exact distinction first-response admission rests on.
status: done 2026-10-24
archived: 2026-11-24
resolution: spec-five-deferred-conversation-start-safety.md; The supported query already binds actor, user, Tenant, workload, delegation, scopes and audience and reauthorizes exact projects:read authority. Eight new Conversation-start mutations deny without payload while the matching control succeeds. Missing-primary-permission controls reject supplementary grants before protected reads; a validator-bound final-pass revocation proves exact Tenant, actor, Project and literal projects:read authority with unchanged persisted state. This closes the supported-path obligation; legacy route cutover and production qualification are unchanged.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-49: Generate a correlation id when the caller supplies none, or correct the declared adapter behavior.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:141
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: OpenAPI declares caller-provided-or-generated-correlation but nothing in the module generates one; a caller that omits or malforms the header gets no X-Correlation-Id back. Systemic across ResolveProjectFromAttachments, ResolveProjectFromConversation, GetProjectContextExplanation and eight sites in ProjectsDomainServiceEndpoints, so fixing one endpoint alone would be inconsistent.
status: done 2026-10-24
archived: 2026-11-24
resolution: 2026-10-24; spec-five-deferred-read-request-safety.md; The shared legacy query preamble preserves canonical caller correlation IDs and generates a platform ULID for absent or malformed values across all eleven read operations. HTTP and owner-hop regressions verify generation, preservation, uniqueness and matching owner-call identity.

### DW-50: Echo X-Correlation-Id on error responses, not only on 200.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:141
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The correlation header assignment sits after every SafeDenial, ReadModelUnavailable and ValidationProblem return, so 400/404/503 carry no correlation id — the exact responses where a caller most needs one. Systemic across the module, and no test asserts headers on any error response.
status: done 2026-10-24
archived: 2026-11-24
resolution: 2026-10-24; spec-five-deferred-read-request-safety.md; Correlation response headers are set before route validation and authorization, so handler-generated 400/404/503 responses carry the same ID as Problem Details. HTTP outcome coverage and both resolution dependency/deadline branches plus proposal failures verify the contract.

### DW-51: Produce persisted before/after zero-write evidence for the Conversation-start read.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: tests/Hexalith.Projects.Server.Tests/Queries/GetConversationStartSetupTests.cs
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The strongest existing assertion is sibling-scoped call counts in GetConversationStartSetup_DoesNotCallSiblingAcls. The path does appear write-free, but no state-store end-state assertion exists, so there is no evidence artifact to carry into AC4.
status: done 2026-10-24
archived: 2026-11-24
resolution: spec-five-deferred-conversation-start-safety.md; Five Conversation-start end-state controls now compare serialized persisted bytes, ETags and total key count across two repeated successful, unavailable, Archived, foreign-Tenant and wrong-workload reads. A second Tenant sentinel is preserved as well. The actual Tenant-access projection, including its concurrency Version, is also serialized before/after. Evidence uses the SDK serialized InMemoryReadModelStore, not only mock call counts; live persisted-runner qualification and Story acceptance remain separate.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-53: Extract the shared query-handler request preamble.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Queries/
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: Correlation and task id reads, the IsCanonicalIdentifier guard, the Idempotency-Key check, the X-Hexalith-Freshness strict-equality check and the TenantAccessResult defensive collapse are duplicated across at least four query handlers, so any fix to them must be applied N times. The Story 3.5 handler documents itself as a port of Story 3.2.
status: done 2026-10-24
archived: 2026-11-24
resolution: 2026-10-24; spec-five-deferred-read-request-safety.md; Extracted private helpers for correlation/task normalization, post-authorization idempotency/freshness validation, and the four context/setup handlers' canonical Project ID, authorization, detail and TenantAccessResult preamble. All eleven read operations reuse the appropriate boundary; mutation admission and existing task-disclosure rules are preserved.

### DW-56: Give the supported Conversation-start response structural equality over its bounded collections.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Contracts/Models/ConversationStartSetup.cs
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: ConversationStartSetup.FromContext aliases the caller-owned collections held by ProjectContext.Setup rather than copying them, so the bounded subset is a live view of caller state when the source is a mutable list. The obvious fix was attempted during the 2026-08-26 review and reverted: ConversationStartSetup is a record in a packable assembly and record equality compares IReadOnlyList<T> members by reference, so defensive copying makes two projections of the same context unequal and breaks Project_IsPureFunction_SameInputProducesSameOutput. Copying therefore changes public DTO equality semantics for every consumer and must not be done to the legacy type in isolation. Resolve it on the Story 6.2 supported response wrapper by using a collection type with structural equality (for example ImmutableArray<T> with an explicit equality contract) from the start, then align the legacy type at the Story 6.7 cutover.
status: done 2026-10-24
archived: 2026-11-24
resolution: spec-five-deferred-conversation-start-safety.md; The dedicated supported ConversationStartSetupResponse value boundary now owns read-only copies of all four setup collections and both snapshot collections, including with-expression assignments, and implements structural equality and hashing across every scalar and ordered collection. Legacy ConversationStartSetup, its constructor and its equality semantics remain unchanged. New contract tests cover mutation, hash membership, independent instances, JSON round trips, null setup and every unequal field; the existing constructor/wire compatibility tests remain.
decision: 2026-09-06 Dedicated supported value — Keep the legacy DTO unchanged and introduce a supported setup value that defensively copies bounded collections and explicitly implements structural equality and hashing, then update the supported response, serialization, and contract tests.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-57: Make the conversation-start freshness response header reflect actual freshness.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:144
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The header is written unconditionally as eventually_consistent while OpenAPI declares freshnessBehavior returns-projection-watermark-when-available, so a stale or unavailable read is indistinguishable from a fresh one at the header and no watermark is ever returned. Deferred to Story 6.7 rather than patched now because changing legacy response headers moves the baseline the shadow comparison is specified against.
status: done 2026-11-22
archived: 2026-11-24
resolution: spec-five-deferred-read-cutover-followups.md. The retained header mirrors the Setup freshness and discloses the exact authorized Project position on success. The response check distinguishes the Project position from the Tenant watermark and withholds both headers on stale authority.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-58: Reject Idempotency-Key supplied as a query parameter, not only as a header.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:93
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The operation description states that Idempotency-Key is not a query parameter and is rejected if present, but only HasHeader is checked, and GetConversationStartSetup_ExtraQueryParameters_AreIgnoredNotFailed makes the query form pass silently. Deferred to Story 6.7 because it changes legacy request-validation behavior.
status: done 2026-10-24
archived: 2026-11-24
resolution: 2026-10-24; spec-five-deferred-read-request-safety.md; All retained reads reject Idempotency-Key supplied in headers or query strings only after authorization, including empty, repeated, encoded and case-varied query keys. Unknown query parameters remain compatible. The intentional legacy-baseline change is documented for Story 6.7; cutover acceptance and normalization approval remain gated.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-59: Reconcile the declared 401 and 403 responses with the safe-denial collapse.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Contracts/openapi/hexalith.projects.v1.yaml:584
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The operation declares 401 and 403 and the generated client throws distinct typed exceptions for both, but the handler only ever emits 200, 400, 404 and 503 because all denial outcomes collapse to a safe 404. Either the declaration is wrong or the collapse is under-specified, and Story 6.2 AC3 needs an agreed baseline status set to compare against. Deferred to Story 6.7 because editing the spine requires client regeneration and a fingerprint update, and it changes the published contract.
status: done 2026-11-22
archived: 2026-11-24
resolution: spec-five-deferred-read-cutover-followups.md. The retained OpenAPI operation and generated client declare 200, 400, safe 404 and retryable 503. Gateway authentication is independent. The spine check pins the exact handler status set and shared denial and unavailable responses.
decision: 2026-08-26 Declare safe 404 only — Remove unreachable 401 and 403 responses from this operation, document the safe-denial status set, regenerate clients and fingerprints, and preserve gateway authentication handling separately.
decision: 2026-08-26 Declare safe 404 only — Remove unreachable 401 and 403 responses from this operation, document the safe-denial status set, regenerate clients and fingerprints, and preserve gateway authentication handling separately.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-60: Widen the retryable collapse so transient authorization failures return 503, not a permanent 404.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:87
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: The branch requires both Retryable and Reason == ReferenceState.Unavailable, so a retryable outcome carrying a different reason collapses to a permanent 404 and the caller never retries. ProjectDaprPolicyEvidenceResult.Unavailable sets Retryable true with reason dapr_policy_unavailable, so reachability depends on the gate's reason mapping and should be confirmed before the fix. Deferred to Story 6.7 because it changes legacy status-code behavior.
status: done 2026-11-22
archived: 2026-11-24
resolution: spec-five-deferred-read-cutover-followups.md. The retained request preamble returns safe 503 for retryable authorization failures at initial authorization and the final disclosure check. Both paths have coverage with a different denial reason and no Setup or freshness headers.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-62: Add cache directives to the tenant-sensitive conversation-start read.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:145
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: goals and userInstructions are tagged x-hexalith-sensitive-metadata-tier tenant_sensitive, yet the response is emitted with no Cache-Control no-store and no Vary handling. This is the fast-path endpoint called at every conversation start, so it is the one intermediaries are most likely to cache. Deferred to Story 6.7 because it changes legacy response headers and therefore the shadow baseline.
status: done 2026-10-24
archived: 2026-11-24
resolution: 2026-10-24; spec-five-deferred-read-request-safety.md; All retained reads set Cache-Control no-store and preserve Vary while adding missing Authorization/Cookie fields case-insensitively; wildcard Vary is preserved. Success, denial, validation, dependency and deadline controls pass. The repaired legacy baseline is documented without accepting Story 6.7 or claiming live qualification.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-66: Implement the `Partial` branch of the AD-32 admission matrix for Conversation-start setup.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupQueryHandler.cs:389-391
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
reason: ConversationStartResponseState.Partial is declared and is a required scenario in the spec's own I/O matrix ("Required evidence current; optional values explicitly omitted" -> Partial), but responseState is a binary hasFolder ? Complete : Unavailable -- no branch ever yields Partial. Needs a design decision on what counts as "optional" evidence distinct from the required Project/Folder/Setup set before this can be implemented; deferred to resolve alongside the cutover/shadow-comparison work.
status: done 2026-11-22
archived: 2026-11-24
resolution: spec-five-deferred-read-cutover-followups.md. The supported snapshot preserves AD-32 Partial when required evidence is current and an optional source is omitted. The check verifies usable Setup and exact References omission metadata and recovery.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-67: Distinguish Folder `ReferenceState` outcomes instead of collapsing them to one generic "Unavailable".

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupQueryHandler.cs:385
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
reason: hasFolder = detail.ProjectFolder?.ReferenceState == ReferenceState.Included treats Pending, Excluded, Unauthorized, Unavailable, Stale, Archived, Ambiguous, TenantMismatch, Conflict, and InvalidReference identically. An authorization-denied folder reference (Unauthorized, fail-closed) receives the same RefreshContext/ContactAdministrator recovery guidance as a folder simply never linked, masking a genuine access denial as a transient/recoverable condition. Deferred: same admission-matrix design work as DW-66 (Partial); resolve together in Story 6.7.
status: done 2026-10-24
archived: 2026-11-24
resolution: spec-five-deferred-conversation-start-safety.md; The supported shared admission assembler already maps Folder causes to distinct recovery actions. Ten new Conversation-start state controls verify Pending/PollTask, Stale or Unavailable/RefreshContext, Archived or Ambiguous/SelectAlternative, and protected or invalid states/ContactAdministrator, with null Setup and no Folder identifier. Missing-Folder and Included controls remain. Legacy comparison routes and the separate DW-66 Partial cutover remain unchanged.
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback

### DW-52: Close or explicitly accept the denial-depth timing channel.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Authorization/ProjectAuthorizationGate.cs:350
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: AuthorizeAsync returns at six different depths, each skipping the remaining awaited calls. Status, headers and body are uniform because SafeDenial discards the reason, so timing is the only residual discriminator against AC3's requirement that every caller-visible category including timing be indistinguishable. Currently untested.
status: done 2026-11-24
archived: 2026-12-03
resolution: Extended the approved shared EventStore 50 ms safe-404 mitigation proof to Conversation-start Setup. Two gateway dispatch controls and a real Projects/Conversations/Folders fixture passed. Three requests for a missing Project and three requests denied at Tenant authority all crossed the floor and matched in caller-visible response and recorded diagnostic categories. The approved mitigation allows timing variation above the floor.
decision: 2026-08-27 Mitigate and test — Design a bounded safe-denial indistinguishability strategy, implement it at the shared authorization boundary, and add stable timing-distribution tests without exposing protected outcomes.
decision: 2026-08-27 Mitigate and test — Design a bounded safe-denial indistinguishability strategy, implement it at the shared authorization boundary, and add stable timing-distribution tests without exposing protected outcomes.
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-63: Migrate the Projects Server hand-rolled `/process`, `/project`, and `/query` endpoints onto the SDK's `AddEventStoreDomainService()`/`UseEventStoreDomainService()` host.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
location: src/Hexalith.Projects.Server/ProjectsServerServiceCollectionExtensions.cs:212-321
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
reason: hexalith-state-instructions.md mandates a two-line host (AddEventStoreDomainService/UseEventStoreDomainService) that already maps /process, /replay-state, /query, /project, and more, with route-validation and duplicate-registration guards Hexalith.Projects.Server does not get by hand-rolling its own MapPost calls. This predates Story 6.2 (/process and /project were already hand-rolled); Story 6.2 added a hand-rolled /query following the same existing local pattern rather than introducing a new deviation. Deferred because migrating requires re-wiring the whole endpoint surface, not a Story-6.2-scoped fix.
status: done 2026-11-28
archived: 2026-12-03
owner: Projects Owner (host integration) / EventStore Owner (SDK capability)
gate: 7-1-activate-a-project-with-exactly-one-authorized-folder
decision: 2026-11-16; Jerome selected "apply recommended" in the Story 6.7 bmad-build session. Move whole-host integration alongside the first Epic 7 writer slice; retain the current query composition in 6.7. SDK hosting need not change the writer, but this migration spans process/project/query. Require host-route/catalog, authorization, projection and supported-read regression proof, plus AD-17 replay/command-equivalence, fencing and rollback gates before writer cutover. DW-63 remains open; no Epic 7 scheduling or AD-25 retirement acceptance is granted. See _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-16-story-6-7-cutover-decisions.md.
disposition: 2026-11-27. Complete post-review technical qualification refreshed and passing on Projects `d5dfcda5cdccdf6309d9052965e219ad0cd1f68b` plus the reviewed runner/fixture fixes (code-scoped `git diff --binary -- src/ tests/ tools/` + untracked files under `src/ tests/ tools/` SHA-256 `4fadba5808049ed8f56ae6f0a46daed6fb098e407b91351b35b940becebbccf8`, 18,673-entry source manifest `58c7e6642fb722a0669acff586219e1d8ffe1421eadb6efca7d822f9e8055ced`, all 13 root gitlinks `c1bbf302bed15afb3859a63c5611a21a9fc3a2d041c4c0365ad282f145d648d1`, contract fingerprint `d0c83bbad389498757c84e3d5f4c7b4a850aa45ba9af64dbf428102f2310c4c8`): 169/169 launcher unit tests, 262 mapped Debug Server + 2 Domain + 3 Client tests, `CI=true` Release package builds with 0 warnings/errors for AppHost, Integration.Tests (217/217), and Server.Tests (1,662/1,662), 77 authenticated v4 cells (packet `898affd756a2e5bf9dea730448494d81718bb95271692b695d4673741b15fa7c`), 7 separately executed `LegacyRollback` HTTP 200 reads (proof `963677bb32b1e8d06d28078a38002c088da10dd78dc241086322b08cbeb1cc5d`), and clean first-attempt whole-lane distributed `duplicate`, `full-replay`, and `main --regressions` (9 main cases, owned `projects` restart, 368/368 Integration, and 1,733/1,733 Server tests against `projects-dapr-cli`/`projects-state-grpc`) — all with 0 failures, 0 skips, verified owned cleanup, and `preexistingResourcesPreserved: true`. DW-99 is complete. Remains `open` pending dated Projects maintainer, Test Architect, Projects Owner, and EventStore Owner approvals. [Acceptance disposition and receipts](evidence/epic7/dw-63-acceptance-2026-11-27.md)
acceptance update: 2026-11-28. Jerome accepted the technical qualification. DW-114 completed the ordinary Debug AppHost proof with a shared committed generation, persisted delivery, credential refusals, and verified cleanup. DW-63 remains open for the role-specific decisions. [Dated acceptance](evidence/epic7/dw-63-acceptance-2026-11-27.md#technical-qualification-acceptance--2026-11-28) · [Ordinary qualification](evidence/epic7/dw-63-acceptance-2026-11-27.md#ordinary-debug-apphost-qualification--2026-11-28)

owner decision: 2026-11-28. Jérôme Piquot confirmed the current Projects and SDK target and accepted the available evidence. DW-63 stays open pending refreshed receipts and dated role-specific sign-offs. [Dated decision](evidence/epic7/dw-63-owner-decision-2026-11-28.md)

qualification refresh: 2026-11-28. Projects `e2490842fffba312e1d6caf13cc883ce4e828bde` with 14 root gitlinks (listing SHA-256 `4360a196896c773a17f88813b45a19e9be863ab64d9b0e9ce88c1cbd02be3c96`), mapped EventStore `b88c7a184f288a96fab9df78abdfd044812ed145`, EventStore Release `5.6.0`, and Builds `aebabdadadffa108801992253c7910f37437b115`. Source manifest file SHA-256 `44ff36b73774cbf3e1446a29b26e074040e916b459a33bb55438f3833bb079a6`, contract fingerprint `d0c83bbad389498757c84e3d5f4c7b4a850aa45ba9af64dbf428102f2310c4c8`. DW-100 and ordinary Debug AppHost evidence carried forward. Exact-revision CI `46131348890` plus the isolated restart test completed the Release package checks. Mapped Debug passed 169 launcher, 271 Server, 2 Domain, and 3 Client checks. All 77 authenticated v4 cells passed and the selector returned `Supported` for packet SHA-256 `15bc1239ba34a08f9971c485c6ceee088c93bf261e145054ac91e2d8c5a95885`. The separate seven-read `LegacyRollback` proof SHA-256 is `30b4e468e5996c3675d4ac6da38a2ef4fba305edd8a94d5dcb1aaf1a9a56699b`. [Current receipts](evidence/epic7/dw-63-acceptance-2026-11-27.md#qualification-refresh-for-e2490842) · [Verified receipt index](/home/administrator/.local/state/hexalith-projects/dw-63-qualification-e2490842-2026-11-28/verified-receipts.json)
qualification blockers: 2026-11-28. All three distributed scenarios exited 1 on both attempts. The `duplicate` retry returned `FolderUnavailable` on the post-duplicate first page (run SHA-256 `6352f6a9e251f7a883884895da9da6ca3cf6290df8e146a37367c5e183c460b0`). The `full-replay` retry completed four rebuilds, persisted comparisons, and stale-cursor rejection, then returned HTTP 404 on a fresh read (run SHA-256 `e67bd3b76d271b71032e01350effb1a547c997aa74efcdfdddf3cf27e872f716`). The `main --regressions` retry verified Projects restart, endpoint rediscovery, and persisted stability before the restored Folder service returned HTTP 404 on all 34 recovery probes (run SHA-256 `c74dbec4902b41c779726672b04ccd0d77b3a3e474e0d7367cc927d7e08ab657`). All six runs verified owned cleanup and `preexistingResourcesPreserved: true`. The independent legacy fixture matched the three command responses and failed the exact historical projection comparison on four additive default-valued state fields (field comparison SHA-256 `eeb232c1c134532e3532fbb644412d9add451055251798a49eeaf1fc215a9f64`). DW-63 stays open pending passing distributed evidence. Story 7.1 stays blocked with the accepted writer at `540f3f65ecbd43b561e429fbb48ec6aac5d35833`. Story 7.17 owns deployed writer cutover. [Distributed outcomes and receipts](evidence/epic7/dw-63-acceptance-2026-11-27.md#distributed-scenarios-on-the-frozen-inputs)

regression follow-up: 2026-11-28. Both live main attempts stopped before the full suites. A standalone owned Dapr run on the same frozen mapped Debug inputs passed 373 Integration and 1,783 Server tests with zero failures or skips and verified cleanup with `preexistingResourcesPreserved: true`. Integration XML SHA-256 `b8f092d8debbe1f8a4f1933343a5945edb5df78309cd0b1c854ff90913b22853`, Server XML SHA-256 `82333cf62db99b44b25bd93d310ca8fbf9b77b314370cd8a56600144bcc94f1a`. The distributed main recovery gate remains failed. [Verified receipt index](/home/administrator/.local/state/hexalith-projects/dw-63-qualification-e2490842-2026-11-28/verified-receipts.json)

sign-off request: `2026-11-28T11:55:03Z`. Requested dated `accept` or `withhold` decisions from the Projects maintainer, Test Architect, Projects Owner, and EventStore Owner against v4 packet SHA-256 `15bc1239ba34a08f9971c485c6ceee088c93bf261e145054ac91e2d8c5a95885` and the recorded distributed failures. [Dated request and evidence bindings](evidence/epic7/dw-63-acceptance-2026-11-27.md#dated-sign-off-request)

sign-off decisions: `2026-11-28T12:11:52Z`. Jérôme Piquot recorded `accept` for Projects maintainer, Test Architect, Projects Owner, and EventStore Owner in the qualification conversation. All four decisions bind to v4 packet SHA-256 `15bc1239ba34a08f9971c485c6ceee088c93bf261e145054ac91e2d8c5a95885`, separate rollback proof SHA-256 `30b4e468e5996c3675d4ac6da38a2ef4fba305edd8a94d5dcb1aaf1a9a56699b`, and the `e2490842` native receipts. At that revision, DW-63 remained open with the distributed technical gate failed and Story 7.1 blocked. [Recorded role decisions](evidence/epic7/dw-63-acceptance-2026-11-27.md#recorded-role-decisions)

fixture qualification refresh: 2026-11-28. Projects `aacb60f028548f768db15c6821cdd80a5ae8e588` plus the source overlay (raw binary diff SHA-256 `b14d47f8a51254ce1993371046e833a77385b87c02e64ae9c2ea214f034b6e3a`) and all 14 gitlinks (listing SHA-256 `4360a196896c773a17f88813b45a19e9be863ab64d9b0e9ce88c1cbd02be3c96`). The 24,242-entry source manifest file SHA-256 is `e10d404931a09f4a2ce839dfd6325845170bc2a02133932db8c3e8c19700b7d9`. Mapped EventStore `b88c7a184f288a96fab9df78abdfd044812ed145` and the EventStore 5.6.0 and Commons 3.0.4 package pairing under Builds `aebabdadadffa108801992253c7910f37437b115` passed focused mapped Debug and full Release package checks with a separate isolated restart. The v4 packet `47ad0d9262998251c08175c6c79b8a24fca998ae7a9f88a6a7bfa38170368012` passed 77 cells and selected `Supported`. The independent seven-read rollback proof SHA-256 is `0aba49254d9ade1ee6fc73d17e9962f848bb8aaf6d70612dae530be1e13b29a8`. The distributed duplicate, full-replay and main with full regressions passed, including owned Projects restart and endpoint rediscovery. The checked receipts verify owned cleanup and `preexistingResourcesPreserved: true`. DW-100, DW-114 and the historical legacy wire evidence carry forward. This refresh was submitted for fresh Projects maintainer, Test Architect, Projects Owner and EventStore Owner decisions. Story 7.1 remains `blocked` and `NOT_READY` with the isolated writer pin `540f3f65ecbd43b561e429fbb48ec6aac5d35833`. Epic 7 remains `backlog`. `ProjectsDomainProcessor` remains the deployed writer until Story 7.17. [Current qualification](evidence/epic7/dw-63-acceptance-2026-11-27.md#qualification-refresh-for-the-folder-fixture) · [Verified receipt index](/home/administrator/.local/state/hexalith-projects/dw-63-qualification-aacb60f0-2026-11-28/verified-receipts.json)

closure: `2026-11-28T15:13:37Z`. Jérôme Piquot accepted DW-63 in all four roles for Projects `a3f6f5add1dab72da3140b0d43b00c69b84d03be` and, as Projects Owner, accepted the four historical projection additions as wire-compatible against `wire-diff.json` SHA-256 `eeb232c1c134532e3532fbb644412d9add451055251798a49eeaf1fc215a9f64`. DW-63 is done. Story 7.1 remains blocked pending a superseding `READY` decision. [Recorded sign-offs](evidence/epic7/dw-63-acceptance-2026-11-27.md#recorded-sign-offs) · [Historical wire disposition](evidence/epic7/dw-63-acceptance-2026-11-27.md#historical-wire-disposition)

### DW-70: Make retained EventStore 3.97 qualification logs durable.

origin: restored independent obligation from the pre-minimal P1R ledger
location: qualification-evidence/6-1-p1r-397-20260824*/logs
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
reason: The three preserved 3.97 evidence roots originally contained untracked log files vulnerable to workspace cleaning. This obligation concerns only preserved historical evidence.
status: done 2026-11-24
archived: 2026-12-03
resolution: Tracked all 23 original logs from the three 3.97 bundles. All 55 entries in those manifests match their recorded SHA-256 digests.

### DW-73: Define package retention and LFS policy for qualification evidence.

origin: restored independent obligation from the pre-minimal P1R ledger
location: qualification-evidence binary packages
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
reason: Preserved `.nupkg` and `.snupkg` artifacts have no bounded retention, pruning, or Git LFS policy, so historical evidence growth remains unbounded.
status: done 2026-11-24
archived: 2026-12-03
resolution: The qualification evidence README defines archive inventories, 90-day candidate retention, durable current and rollback retention, pruning review, and ordinary Git preservation of the eight historical package blobs.

### DW-75: Stabilize Builds Module CLI local full qualification.

origin: moved out of Story 6.4 by sprint-change-proposal-2026-11-01-close-story-6-4.md
location: references/Hexalith.Builds Module CLI test suite
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
reason: Full local qualification fails PublicCommandWritesResolvedMappingIntoEnginePlanAsync(test, null) with HXR021 at its five-second readiness bound and shows intermittent port-bind/file-lock failures, while hosted qualification passes. Also apply or drop the prepared, unapplied hidden-file robustness patch recorded under _bmad-output/implementation-artifacts/evidence/6-4-advisory-resolution-20261021/producer-publication-verification-20261031/. Owner: Hexalith.Builds. Gates Builds qualification only.
status: done 2026-12-03
archived: 2026-12-03
resolution: Builds 918ed9cde652cc52ee6fe631df3f0a9ef87f9082 removes the reproduced bind race by keeping one OS-assigned loopback socket for the cutover HTTP fixture. The earlier 4eefeca45df0e11eee584c58723cdd84b6319c34 supplies the readiness and hidden-file fixes. All 62 focused cases and all three hidden inventory controls passed, including the original six public mapping cases. This does not claim a green standalone Platform-dependent suite.

### DW-83: Restore green Projects main CI after the 2026-11-15 submodule pointer moves.

origin: observed while preparing sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md (E10, E11)
location: main CI runs 43692737105 (b756d01a), 43694739240 and 43697046014 (fc58cefd); job "ci / build-and-test" step "Validate package consumer references"; job "G-6 current runtime qualification" step "Restore effective G-6 package graphs"; tools/release-packages.json
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md
reason: Two regressions follow the root pointer moves recorded on 2026-11-15. (1) Since b756d01a, build-and-test fails package creation: "Package Hexalith.Projects dependency graph differs from the manifest; missing=[], unexpected=[], wrong_versions=['Hexalith.FrontComposer.Contracts', 'Hexalith.FrontComposer.Contracts.UI', 'Hexalith.FrontComposer.Shell']". The committed references/Hexalith.Builds pointers 99f7c860 (b756d01a) and 7cd0c17a (fc58cefd) select HexalithFrontComposerVersion 6.0.0 (Props/Directory.Packages.props:155), while tools/release-packages.json still pins 5.0.0; at eaa95558 the Builds pin selected 5.0.0 and build-and-test passed. As a knock-on, Tier 1 reports no Microsoft.Testing.Platform failure count. (2) At fc58cefd, G-6 exits 2 while Hexalith.Builds.Module.Cli prepare-build --manifest module/hexalith.module-manifest.v2.json --mode source runs for references/Hexalith.Conversations, with empty stderr. G-6 passed at b756d01a; the Conversations pointer is unchanged (c34dc3c1), and the Builds pointer moved 99f7c860 -> 7cd0c17a. The cause is not yet diagnosed; the run's G-6 output artifact holds the mapping JSON. Story 6.8 rewrites the Contracts manifest entry and must not mask (1); if its regeneration clears all FrontComposer drift, record that here. Owner: Projects build hygiene with the Builds Module CLI maintainers. Not a story gate.
removal_condition: ci / build-and-test and G-6 current runtime qualification both pass on main at a recorded commit.
status: done 2026-11-24
archived: 2026-12-03
resolution: Projects main 6cd73dca5bb90076e809bf2a9fa28ce96e8c233b passed both [build-and-test](https://github.com/Hexalith/Hexalith.Projects/actions/runs/45389514642/job/138432148070) and [G-6 current runtime qualification](https://github.com/Hexalith/Hexalith.Projects/actions/runs/45389514642/job/138432147739) in the same push CI run. The run verifies the package and mapper repairs already on main.
note: 2026-11-15 Story 6.8 regenerated the Contracts, Hexalith.Projects, Client and Testing graphs in tools/release-packages.json from packed nuspecs. No packed Projects graph carries FrontComposer any more, so drift item (1) is cleared locally (package dependency gate PASSED; main CI not yet rerun). The same regeneration records Hexalith.Conversations.Contracts 2.0.0, which the current Builds catalog (73e60af8) selects, in place of the stale 1.6.0. Item (2), the G-6 prepare-build failure, is untouched; this entry stays open.

### DW-92: Model-test the ordinary run-mode AppHost composition.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
location: src/Hexalith.Projects.AppHost/Program.cs (run-mode branch); src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs; tests/Hexalith.Projects.Integration.Tests/WorkloadCredentialTopologyTests.cs
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: Review findings VG-3, BH-5 and EC-15. The only AppHost model test now runs with --operation publish and no longer asserts that KeycloakPersistent=true persists the workload secret. Dropping replay-state from a receiver grant list, inverting the credential skip or removing persist: fails no test outside the live lanes. Run mode needs owner custody and Dapr mTLS before a model test can build it. Severity medium. Owner: Projects maintainer.
removal_condition: Run-mode model tests pin the receiver grants, the workload binding environment, the credential skip and workload-secret persistence.
status: done 2026-11-25
archived: 2026-12-03
resolution: tests/Hexalith.Projects.Integration.Tests/OrdinaryRunModeCompositionTests.cs composes the actual AppHost in Development run mode with a fresh private custody profile and configuration defaults disabled. It pins the receiver grants against the manifest callbacks, the workload binding and owner proof trust, the gateway credential skip and the persisted and ephemeral Keycloak workload secret, and refuses missing Projects and Tenants client credentials. A positive run with owner custody remains DW-63 owner evidence.

### DW-93: Settle whether projects-workers must be enrolled in the ordinary catalog.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
location: src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs (receivers)
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: Review finding BH-2, unverified. The catalog builder selects every sidecar app but throws only for shared app IDs, and the workers sidecar keeps the ordinary accesscontrol.yaml with no catalog binding. Settle it with a positive-admission run under real custody: does bootstrap or the workers ACL depend on enrolment? Medium if confirmed. Owner: Projects maintainer.
removal_condition: A positive-admission run shows the workers subscriber either needs enrolment (then enrolled and tested) or does not (then recorded).
status: done 2026-12-03
archived: 2026-12-03
resolution: `projects-workers` does not need route-catalog enrollment or invocation grants in ordinary Debug run mode. Keep its Dapr sidecar on the shared `pubsub` component for `system.tenants.events`, but outside the bootstrap receiver cohort. The retained DW-114 run used fresh Redis custody and a bound HTTPS issuer. EventStore, Projects, and Tenants alone reported the same serving catalog at epoch and generation 1 while the worker and its sidecar were healthy. The native probe verified the accepted administrator bootstrap and Tenant source events, then read the worker-written `projects:tenant-access:{tenantId}` state with an ETag and matched the Tenant Owner, watermark, and processed envelopes before exercising the Project command and query. The named Project projection callback is separate from the worker's Tenant pub/sub delivery. No production wiring changed.
evidence: The [DW-114 spec](spec-dw-114-use-platform-workload-enrollment.md#verification) locates the retained `dw-114-review-final/` evidence directory. `run.json` SHA-256 `85dd2eeb45774ee6e4b87ea66ac1cbfb4e27875f14a0c1aa980c32de8c8d2187`. `source-manifest.json` SHA-256 `25ab55c0c995c3088dff5f8d1b93d4b052eaf88cf071f9fe328d107aab65876f`. The run recorded Projects base `b4a92ba2d9649e716f71d1608a86a6cb4455f9c6` with reviewed source overlays. The relevant AppHost, worker, and native probe files match the manifest at `8f091dec429ccd635cc4f82d9fa5ce0779ca9380`. `ordinary-native.json` SHA-256 `f4b25f114b34f9bffe1453caa3e04e5b2d6288226207ab8caebf75cc5fb8c607`. `ordinary-native.xml` SHA-256 `3e9b10a5ba8013e42a7f44b0858ed46387add8a322c13c1d8bf5e696d4443cdd`, one pass with no skips.
verification_limit: The current Debug/source integration build fails before AppHost composition in `Hexalith.Memories/Directory.Build.props(116,5)`, where the dependency guard checks Commons against the Platform root. No unverified model assertion was added.

### DW-94: Settle whether the gateway comparison fixture must strip resilience from every client.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
location: tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.cs:495-504
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: Review finding EC-16, unverified. SDK service defaults add standard resilience to every HTTP client, and the comparison fixture strips it only from IConversationClient, so an injected Folder or owner fault could be retried or open a shared circuit across comparison cells. The 77-cell run passed twice. Settle it by checking whether any cutover cell injects a Folder or owner fault through a client that keeps SDK resilience. Medium if confirmed. Owner: Projects maintainer.
removal_condition: Every faulted client in the comparison fixture runs without SDK resilience, or no cell injects faults through one, and the result is recorded.
status: done 2026-12-03
archived: 2026-12-03
resolution: Unavailable comparison cells inject transport faults into the retained Folder, generated Folder, Conversation and default delegated-owner clients. The fixture removes resilience only from those four pipelines. Package-mode tests verify one attempt, recovery on the next request and preserved retry for the unrelated command client. The mapped Debug/source build passed and the authenticated HTTP suite passed all three tests, including all 77 cutover cells, using the same dependency roots with an invocation-only Memories guard correction.

### DW-99: Publish an EventStore release that carries IDomainQueryResponsePolicy, select it in Builds, then advance the Projects Builds gitlink.

origin: Architecture Spine 2026-11-25 update, finding H1 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: EventStore release owner, then Builds owner, then Projects owner for the Builds gitlink advance (gitlink policy owned by Hexalith.CiCd)
location: src/Hexalith.Projects.Server/Queries/ProjectsQueryResponsePolicy.cs:8; references/Hexalith.Builds catalog selection; EventStore 208af26a (untagged)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: Published EventStore up to 5.5.2 lacks IDomainQueryResponsePolicy, first present in untagged 208af26a. CI builds in package mode, so build-and-test fails with CS0246 on every revision that uses the type and the downstream jobs are skipped; CI therefore supplies no DW-63 acceptance evidence. Project references in CI stay forbidden. Rechecked during the 2026-11-25 spine finalization: nuget.org still lists 5.5.2 as the latest DomainService release.
progress: Later on 2026-11-25, NuGet published EventStore 5.6.0 and the Builds owner catalog selected it at a6abb7908ec38dcb3fbd99d69e7ed29ae25794d2. Projects package-mode Server build and 54 focused tests passed against that catalog without overrides. At Projects 5025fde60965b77b4e7a5662b26ce31867a8b4c3, the tracked Builds gitlink still selects 5.5.1 and main CI failed with CS0246. [CI build-and-test](https://github.com/Hexalith/Hexalith.Projects/actions/runs/45627252920/job/139253049059)
removal_condition: EventStore publishes a release after 5.5.2 that carries the type, Builds selects it, Projects advances its Builds gitlink, and main CI build-and-test passes in package mode.
gate: DW-63 acceptance
status: done 2026-11-25
archived: 2026-12-03
resolution: EventStore 5.6.0 carries the type, Builds a6abb7908ec38dcb3fbd99d69e7ed29ae25794d2 selects it, and Projects advanced its Builds gitlink at 602816fc5f3bb206beafcbf5a61eed0a43b75416. At Projects 782506aa737fadd6bf05a906ca5d47d4019c0c73, with tools/release-packages.json aligned to EventStore 5.6.0 and Commons 3.0.4, main CI build-and-test passed in package mode. [CI build-and-test](https://github.com/Hexalith/Hexalith.Projects/actions/runs/45659737590/job/139368355600)

### DW-100: Bind each v1 request to exactly one Tenant instead of the first Tenant claim.

origin: Architecture Spine 2026-11-25 update, finding H8 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Story 7.1 owner (Projects Server)
location: src/Hexalith.Projects.Server/HttpContextProjectTenantContextAccessor.cs; src/Hexalith.Projects.Server/Authentication/ProjectTenantClaims.cs; src/Hexalith.Projects.Server/Authentication/ProjectsClaimsTransformation.cs
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: The v1 Tenant accessor takes the first matching Tenant claim, so a principal with more than one Tenant is bound by token claim order. AD-18: each request binds exactly one Tenant, either the Gateway envelope Tenant verified against the principal's Tenant set or, on retained v1 routes, a single current-tenant claim. A multi-Tenant principal without a verified selection gets the safe 404. First-claim selection is forbidden.
removal_condition: Tests show that a principal with more than one Tenant and no verified selection receives the safe 404 on v1 routes, that a single current-tenant claim binds that Tenant, and that no code path selects the first of several Tenant claims.
gate: 7-1-activate-a-project-with-exactly-one-authorized-folder
status: done 2026-11-28
archived: 2026-12-03
resolution: Projects resolves one concrete Tenant from the primary authenticated identity and verifies an explicit selection against exact membership. Retained v1 create, list, and open tests confirm the matching Tenant binds and ambiguous or malformed evidence returns the safe 404 without reading the request body or dispatching a command. The ListProjectsV2 handler returns Unavailable with no rows or continuation for an abandoned creation. The CI package-mode solution and focused Server builds passed with zero warnings or errors. All 375 focused tests, including the signed bearer contract, passed with zero skips in both source-mapped Debug and package-mode Release. The production-authority index remained [6, 7, 8].

### DW-101: Run Dapr runtime 1.19.2 in G-6 and CI.

origin: Architecture Spine 2026-11-25 update, finding H11 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: G-6 policy owner; the CI runtime change is a proposal to Hexalith.CiCd
location: tools/qualification/g6-current-policy-2026-11-23-toolkit-preview.json ("daprRuntime": "1.19.1"); tools/qualification/run_g6_current.py (Redis and PostgreSQL lanes); tests/tools/test_current_g6_policy.py and tests/tools/run-ci-workflow-gates.ps1 pins; .github/workflows/ci.yml (owned by Hexalith.CiCd)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: Dapr runtime 1.19.2 fixes ETag and first-write enforcement on the Redis, PostgreSQL and in-memory stores, plus three CVEs. Evidence for AD-15 serialization, AD-17 fencing and the AD-35 claim must run on 1.19.2 or later unless the owner records an explicit risk acceptance on each affected evidence row; 1.19.1 results do not qualify those invariants. The Builds catalog already sets HexalithDaprRuntimeVersion to 1.19.2.
removal_condition: G-6 qualifies on runtime 1.19.2 or later and the accepted Hexalith.CiCd proposal moves CI to it, or the owner records a risk acceptance on each affected evidence row.
gate: Story 7.1 claim-race proof; 7-17-cut-over-project-writes-to-the-sdk-writer
status: done 2026-12-03
archived: 2026-12-03
resolution: Hexalith.CiCd approved and delivered runtime 1.19.2 in Projects `0e4522a139861a581cfa54676ca09566f210352f`. Hosted G-6 qualified `78718eb986195774975e1c1badb3377d21abd40b` on observed daprd 1.19.2 with all 33 support cases, the real PostgreSQL two-sidecar stop/restart case and owned-resource cleanup passing. The closure applies to the runtime adoption and exact qualified source, not a later checkout or any story or release gate. [Owner delivery and hosted evidence](spec-dw-101-verify-dapr-1192-qualification.md).

### DW-109: Name one route-catalog authority and the check that binds the other.

origin: Architecture Spine 2026-11-25 update, finding L8 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: DW-63 owner
location: src/Hexalith.Projects.Server/ProjectsRuntimeCatalogDeclarations.cs; module/hexalith.module-manifest.v2.json
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: Route-catalog authority is split between ProjectsRuntimeCatalogDeclarations and the module manifest with no reconciling check, and the development catalog's retirement owner (DW-63 or AD-25) is contradictory. DW-95 covers callback grants only.
removal_condition: One source is named the authority, and a test fails when the other disagrees with it.
gate: none
status: done 2026-12-03
archived: 2026-12-03
resolution: Compiled Projects Contracts own typed operation admission. The module manifest binds executable identity and finite transport grants. The catalog test verifies matching module, domain, app, interface and SDK receiver identities plus the required EventStore POST grants. DW-95 retains the exact auxiliary-grant check and AD-25 owns replacement and retirement proof. All 23 package-mode catalog tests passed, and seven manifest drift controls were rejected.

### DW-110: Move the extra types out of the multi-type Server files.

origin: Architecture Spine 2026-11-25 update, finding L9 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects Server owner (hygiene)
location: src/Hexalith.Projects.Server: the five multi-type files named by the 2026-11-24 validation, for example IProjectCommandSubmitter.cs
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: Five Server files declare more than one type, against the one-type-per-file convention. Existing cases are tolerated until the types move under AD-24 (H3): code used only by the retained v1 adapter stays in Projects.Server and retires with it, and handler types move to Hexalith.Projects.
removal_condition: Each remaining Server file declares one type.
gate: none
status: done 2026-12-03
archived: 2026-12-03
resolution: Moved six extra declarations from the five named Server files into type-named files. Exact declaration, implementation, documentation and namespace comparison confirmed all eleven types retained their identity and behavior. The package-mode Release Server build passed with no warnings or errors. Native Server results were 1,770 passed, zero failed and one existing distributed-only skip.

### DW-112: Return the safe 404 from ResolveProjectChatBotAuthority unless the delegated actor has current Folder read.

origin: Architecture Spine 2026-11-25 update, finding H2 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects Server owner
location: src/Hexalith.Projects.Server/Queries/ProjectChatBotAuthorityQueryHandler.cs (an absent stream returns Forbidden; an existing Project without a grant returns 200 with Head, ObservationId and ObservedAt)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: AD-19 and AD-3 (PRD FR-26): the authority query returns the same safe 404 for an absent Project, a denied caller and no grant, with no stream head or observation, unless the delegated actor has current Folder read. A grant never suffices without current Folder authority, and a Folder revocation wins immediately. Today the query tells an existing Project from an absent one before any Folder check.
removal_condition: Handler tests return an identical status and body for "Project exists, actor has no Folder read", "no grant" and "Project absent", and a grant whose holder lost Folder read is denied.
gate: Epic 8 release
status: done 2026-12-03
archived: 2026-12-03
resolution: ChatBot authority verifies the exact delegated caller before stream access, requires an exact live Project grant and bound native owner Folder Read evidence, then rechecks the Project head and grant expiry. It uses the latest stream-derived Folder and never falls back to direct credentials. Missing, denied, stale, ungranted and in-flight changed authority return the same payload-free safe 404. All 35 ChatBot cases and 72 focused package-mode SDK tests pass. Ordinary Debug does not enroll Folders. Live release proof remains DW-113.

### DW-114: Run the ordinary local topology with owner catalog custody and a bound workload issuer.

origin: spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md step-03 task audit (2026-11-25), human decision "close on its ACs"
owner: Projects Owner, with Platform for the workload binding
location: src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs; tools/qualification/run_live_project_fixtures.py (ordinary-startup phase); module/README.md
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: DW-63 technical qualification covered the private and isolated catalog profiles. The ordinary composition required owner-held Redis custody and a trusted HTTPS workload issuer for EventStore, Projects, and Tenants. The live runner previously treated missing custody as an expected refusal (review BH5-1, VG5-O1).
removal_condition: An exact-source ordinary Debug AppHost run over owner custody and a bound issuer records the committed generation, wrong and missing credential refusals, and persisted command, query and projection deliveries, and the live runner's ordinary phase supplies fresh custody and an issuer instead of accepting the refusal.
gate: DW-63 owner acceptance
status: done 2026-11-28
archived: 2026-12-03
disposition: The ordinary Debug source run passed on Projects `b4a92ba2d9649e716f71d1608a86a6cb4455f9c6` and Platform `80a60039b46ea6bdccd9eeac5091551bc59643fa` with the recorded source overlays. Platform verified 15 workload probes over HTTPS. EventStore, Projects, and Tenants reported the same committed generation and epoch (both 1) over fresh Redis custody. The native probe verified the hosted administrator bootstrap, tenant creation and membership, the retained Project writer's two-event history, the named SDK projection callback and matching bound query. Missing and wrong credentials left the stored history and projection bytes and versions intact. The runner verified owned process, container, and private-material cleanup and preservation of preexisting resources. DW-63 owner acceptance and deployment remain separate. [DW-114 spec](spec-dw-114-use-platform-workload-enrollment.md) · [Run receipt](/home/administrator/.local/state/hexalith-projects/dw-114-ordinary-attempt-13/run.json) · [Source manifest](/home/administrator/.local/state/hexalith-projects/dw-114-ordinary-attempt-13/source-manifest.json) · [Native results](/home/administrator/.local/state/hexalith-projects/dw-114-ordinary-attempt-13/ordinary-native.json)
post-review verification: The final two-phase run exited 0 and binds the reviewed source manifest SHA-256 `25ab55c0c995c3088dff5f8d1b93d4b052eaf88cf071f9fe328d107aab65876f`. All 27 catalog guards passed. The ordinary test checked missing and wrong workload credentials before authorized delivery and proved that all owned resources were removed and preexisting resources were preserved. [Final run receipt](/home/administrator/.local/state/hexalith-projects/dw-114-review-final/run.json) · [Native XML](/home/administrator/.local/state/hexalith-projects/dw-114-review-final/ordinary-native.xml)

