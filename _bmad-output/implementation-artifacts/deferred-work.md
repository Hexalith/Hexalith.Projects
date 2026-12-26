# Deferred Work

### DW-1: Deliver and accept Story 6.5 supported-read prerequisites

origin: bmad-loop-resolve for spec-6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface.md, 2026-08-25
location: _bmad-output/implementation-artifacts/spec-6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface.md
severity: critical
reason: Story 6.5 consumes accepted 6.1–6.4 contracts and supported handlers plus FrontComposer server authentication, current-Tenant and per-circuit gateway credentials. Record accepting commits and test references here and in ordinary story prerequisites; close only when those inputs exist and are usable, then run focused 6.5 readiness. Anonymous UI, token bleed, absent read contracts, substituted legacy REST or missing owner authority block dispatch. Common-runner publication, package/rollback qualification, live production enrollment and a second immutable hash inventory are not dispatch requirements.
status: done
reopened: 2026-10-06 The 2026-09-06 closure was orchestrator bookkeeping, not delivery proof. Story 6.1 remains unaccepted; Story 6.4 is now done. The former null prerequisite_record/hash/G-4 ceremony is superseded by Jerome-approved E4 of sprint-change-proposal-2026-11-01.md, applied 2026-11-02; original 2026-10-06 reopening remains valid.
acceptance_references: Story 6.1 is done at Projects fb538a23201b419d1329d06faf2cd2b290ff8991; final acceptance and commit reconciliation are in evidence/story-6-1-platform-maintenance-20261105/parent-review/README.md and evidence/story-6-1-review-pass2-20261105/README.md. Stories 6.2–6.4 retain their accepted records. Full commit/test references and current seam check: evidence/story-6-5-prerequisite-readiness-20261105/README.md.
closed: 2026-11-05 for the verified source working tree. FrontComposer 4c24c287cde520631e960a322413bee804f7c3d4 plus evidence/story-6-5-prerequisite-readiness-20261105/repair/owner-source.patch supplies session/circuit + stable-subject + current-Tenant credentials. Owner Debug build passes with zero warnings/errors; focused native tests pass 114/114 with zero failures/errors/skips/not-run. Existing Projects UI source builds under the correct Platform-selected mapping with zero warnings/errors. Exact full revisions, uncommitted patch/file/assembly references and command/native XML receipts are in repair/README.md and repair/source-inputs.json. No repaired accepting commit is invented; the unchanged gitlink alone remains defective, and closure is scoped to this tested checkout. Stories 6.1–6.4 retain their ordinary accepted inputs above.
current_blocker: none for the delivered prerequisites in the verified checkout. The initial cross-session substitution is repaired. The dated reopening statement about unaccepted 6.1 and initial failing owner seam is superseded by the accepted inputs and verified repair.
postclosure_readiness: Completed 2026-11-06 for a separate implementation request; see evidence/story-6-5-prerequisite-readiness-20261105/readiness-final/README.md. Explicitly authorized synthetic-fixture proposal applied exactly; mapped Debug/source UI test build passes with zero warnings/errors and native authentication composition passes 12/12 with zero failures/errors/skips/not-run. Spec now uses actual Diagnostics/authentication/SDK paths and independent response/advisory semantics. All 17 owner repair source/test files, owner patch and prior tested owner assemblies remain unchanged. DW-1 stays done for that verified repair; no missing prerequisite was established. Spec remains draft for separate approval/dispatch; sprint status and Story 6.5 implementation are unchanged.
publication: 2026-11-06 Later user authorization to push all changes permits recording FrontComposer repair commit f577f958ed1c043eec7feabc4885f59d48428818, now pushed to owner origin/main. Fresh owner 114/114 and consumer 12/12 checks and zero-warning/error Debug/source builds pass; exact receipts/source references in evidence/story-6-5-prerequisite-readiness-20261105/publication/README.md. The original closure remains tied to the same verified repair; no missing prerequisite, story implementation or sprint-status edit.
gate: 6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface

### DW-2: Correct the Hexalith.AI.Tools agent entrypoints to reference `hexalith-git-instructions.md` instead of the absent `hexalith-commit-instructions.md`.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-3: Make the Projects E2E dependency installation path suppress the recursive submodule postinstall command by construction.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-4: Constrain BMAD legacy cleanup targets to direct descendants of the resolved `_bmad` root.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-legacy-cleanup-path-safety
resolution-undo: fbc12d6bdcb9408d53250ac593b2b7c43d82af87fb6abe8e4c7808ddf8728dcb 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-5: Add isolated destructive-path tests for the BMAD legacy cleanup classifier and replacement-skill guards.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-legacy-cleanup-path-safety
resolution-undo: fbc12d6bdcb9408d53250ac593b2b7c43d82af87fb6abe8e4c7808ddf8728dcb 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-6: Validate `merge-help-csv.py` argument relationships before writing the target CSV.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-7: Make `merge-config.py` validate both documents before committing coordinated configuration writes.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-8: Remove the workspace-specific absolute path from the checked-in Codex BMAD Loop hook commands.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-9: Validate BMAD Loop task IDs and event names before using them in event filenames.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-10: Render Quick Dev output into a validated temporary directory before replacing the previous workflow.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-11: Add executable fixture coverage for Quick Dev renderer precedence, review-layer customization, placeholders, cleanup, and failure paths.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-render-skill-fixture-coverage
resolution-undo: cd59c929b1db90412cd32cc4ca54c10fb3d7346e3c409daf3825a4ff991e43c4 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-12: Add temporary-directory CLI tests for BMAD Loop hook event normalization and atomic delivery.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-portable-safe-loop-hooks
resolution-undo: f07edf5b0801aa33fcef57cec31a638619b49084e2868b360043d30665422827 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-13: Make BMAD Dev Auto detect external HEAD, status, and path-set drift before reviewing or committing changes.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-build-auto-workspace-ownership
resolution-undo: 30119a05d487fd4a24797da98dce8f3d23409abcd886139546b8eb5d821df7a5 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-14: Replace BMAD Dev Auto's unscoped revert instructions with isolated-worktree or owned-hunk reversal semantics.

status: done 2026-08-25
resolution: resolved by sweep bundle dw-build-auto-workspace-ownership
resolution-undo: 30119a05d487fd4a24797da98dce8f3d23409abcd886139546b8eb5d821df7a5 2026-08-25 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-15: Add a Memories bounded-ledger test that refreshes an old workflow before trimming and then rejects its stale replay.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-fix-all-test-failures.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-all-test-failures.md
archived: 2026-10-23

### DW-16: Add a recurring managed live AppHost Playwright lane, including targeted AppHost startup smoke coverage, lifecycle ownership, and zero-live-skip enforcement.

status: done 2026-08-27
origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
archived: 2026-10-23

### DW-17: Implement and verify real browser OIDC authorization for projects-ui.

status: done 2026-08-27
origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
archived: 2026-10-23

### DW-18: Provision deterministic projected-tenant and sibling reference, proposal, and UI-state fixtures with parallel-safe identifiers.

status: done 2026-08-27
origin: migrated from legacy ledger ("flat append from spec-5-12-live-apphost-operational-console-verification.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-5-12-live-apphost-operational-console-verification.md
archived: 2026-10-23

### DW-19: Reconcile repository-required CRLF files with the default Git whitespace check.

status: done 2026-08-27
origin: migrated from legacy ledger ("flat append from spec-prevent-submodule-skill-loading.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-prevent-submodule-skill-loading.md
archived: 2026-10-23

### DW-20: Enforce the canonical ProjectMetadata displayName requirement without falling back to a legacy top-level name.

status: done 2026-08-27
origin: migrated from legacy ledger ("flat append from spec-resolve-create-project-metadata-class-enforcement.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-resolve-create-project-metadata-class-enforcement.md
archived: 2026-10-23

### DW-21: Align proposal-confirmation file-reference ID ordering between accepted HTTP requests and generated-client fingerprints.

status: done 2026-08-28
origin: migrated from legacy ledger ("flat append from spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md
archived: 2026-10-23

### DW-22: Align proposal-confirmation null fileReferenceIds semantics between the server and generated client.

status: done 2026-08-28
origin: migrated from legacy ledger ("flat append from spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-u2028-u2029-idempotency-canonicalizer-parity-coverage.md
archived: 2026-10-23

### DW-23: Restore monotonic sprint tracker chronology after the pre-existing last_updated timestamp regression.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-canonicalize-reference-health-freshness-vocabulary.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-canonicalize-reference-health-freshness-vocabulary.md
archived: 2026-10-23

### DW-24: Reconcile the U+2028/U+2029 sprint action promised by its approved July 31 duplicate-trigger closure proposal.

status: done 2026-08-25
origin: migrated from legacy ledger ("flat append from spec-canonicalize-reference-health-freshness-vocabulary.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-canonicalize-reference-health-freshness-vocabulary.md
archived: 2026-10-23

### DW-25: Preserve caller cancellation through Web warning/dashboard list and diagnostic requests.

status: done 2026-08-28
origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
archived: 2026-10-23

### DW-26: Make the Web diagnostic-unavailable tile drill-in select only rows represented by its count.

status: done 2026-08-28
origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
archived: 2026-10-23

### DW-27: Define and align warning diagnostic scan cardinality across Web, MCP, and CLI.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
archived: 2026-10-23

### DW-28: Define MCP warning-queue output when diagnostics fail but no healthy warning row is emitted.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
archived: 2026-10-23

### DW-29: Build the MCP operational dashboard from one visible-inventory snapshot.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-warning-scan-consistency
resolution-undo: 2b0d6b83ce84e10cffba780e9b5354af635d22acc510feca65e3a0dd91cadb97 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-partial-failure-diagnosticunavailable-parity-coverage.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-partial-failure-diagnosticunavailable-parity-coverage.md
archived: 2026-10-23

### DW-30: Add the mandatory 6.1-P1R prerequisite to the Story 6.4 implementation artifact.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-story-6-4-prerequisite-truth
resolution-undo: 9de8bb3b016b3f891a16d3ddf291689d8b5209123894ba2af7a022516c412931 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
archived: 2026-10-23

### DW-31: Replace Story 6.4's stale current EventStore 3.86.0 observations with the truthful unaccepted 3.88.0 candidate state.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-story-6-4-prerequisite-truth
resolution-undo: 9de8bb3b016b3f891a16d3ddf291689d8b5209123894ba2af7a022516c412931 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
archived: 2026-10-23

### DW-32: Bind canonical readiness artifacts to the actual module-manifest byte hash.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-readiness-evidence-identity
resolution-undo: 0e50a15ad24c573f405846987442bab6fba21795f2c13dcc294bdc7ab5f71411 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
archived: 2026-10-23

### DW-33: Bind passing readiness rows to normalized filter, fixture, manifest, and hash identities in module-run evidence.

status: done 2026-09-05
resolution: resolved by sweep bundle dw-readiness-evidence-identity
resolution-undo: 0e50a15ad24c573f405846987442bab6fba21795f2c13dcc294bdc7ab5f71411 2026-09-05 7374617475733a206f70656e
origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline.md"), 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md
archived: 2026-10-23

### DW-34: Propagate the verified EventStore 3.90.0 candidate and exact qualifying Builds revision through the Projects sprint ledger, Epic 6 context, epics, and readiness matrix views.

origin: migrated from legacy ledger ("flat append from spec-6-1-p1r-revalidate-platform-baseline-2.md"), 2026-08-25
location: Projects sprint ledger, Epic 6 context, epics, and readiness matrix views
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline-2.md
reason: These root planning edits form a separately reviewable repository change and depend on the exact qualifying Builds revision produced by the narrowed Builds alignment task.
status: done 2026-12-04
resolution: Superseded. The source spec retired the EventStore 3.90.0 candidate. The fixed 6-1-p1r-acceptance.json selects EventStore 5.8.0 and Builds 6.12.1. Historical qualification records do not change.

### DW-35: Accept the selected P1R baseline through the minimal gate.

origin: Epic 6 production-readiness correction
location: Projects sprint ledger and fixed P1R acceptance record
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-minimal-acceptance-gate.md
reason: The four exact-result owner decisions select the Story 7.1 P1R baseline.
status: done
resolution: 2026-11-30 Adopted the v2 fixed record, accepted by Jérôme Piquot in all four roles at 2026-11-30T19:00:06Z.
historical_resolution: 2026-10-01 v1 fixed acceptance preserved byte-for-byte at _bmad-output/implementation-artifacts/evidence/6-1-p1r-acceptance-20261001-3.110.0.json. The 2026-09-22 acceptance remains at _bmad-output/implementation-artifacts/evidence/6-1-p1r-acceptance-20260922-3.106.0.json.
acceptance_record: _bmad-output/implementation-artifacts/6-1-p1r-acceptance.json
selected: EventStore 5.8.0 / v5.8.0 / b100b81c756c257dd3b58fe21a465890323d1680; Builds CLI pair 6.12.1 / dd4b4864bc44cdde05e9273b1654eeaef56befde; Dapr runtime 1.19.2 / 66efc169ba72dca18ab73394c98381d68cda88f0
qualification_manifest_sha256: bfaee39a5751cc5b7033dd12e9c3dfab9c0c82a21f7efda4226a793afd033c97
rollback: null (AD-17 mutation freeze and forward recovery)
current_candidate_packet: _bmad-output/implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json
current_candidate_usable: true (Story 7.1 P1R only)
current_decisions: EventStore Owner, Builds Owner, Solution Architect, and Test Architect accept the exact result. Matching G-6 on Dapr runtime 1.19.2 remains pending.

### DW-36: Sequential shutil.rmtree calls across multiple validated targets are not atomic, so a later target's filesystem failure can leave earlier targets already deleted.
origin: spec-deferred 8d336adc2d02
location: .agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:cleanup_directories
source_spec: `spec-legacy-cleanup-path-safety.md`
severity: medium
reason: cleanup_directories() in all six cleanup-legacy.py copies loops over validated targets and calls shutil.rmtree per target inside its own try/except; if an OSError/RuntimeError is raised on target N after targets 1..N-1 already succeeded, main() exits via runtime_error (exit 2) but the already-removed directories are not restored. This sequential, non-atomic deletion behavior is unchanged from the pre-diff implementation -- the diff only changed which exception types are caught and how the failure is reported.
status: done 2026-12-04
resolution: Projects abcc588db40e9618ed7f8dd09c385cbca30896d6 replaced sequential live-target deletion with batch staging and reverse rollback on later staging failure. All 23 cleanup tests passed, including byte-exact rollback and partial final-delete reporting. Crash durability and restoring bytes removed during final purge remain open in the separate legacy cleanup recovery entry.

### DW-37: A symlink cycle nested inside an already-validated cleanup target can make find_skill_dirs and count_files raise an unhandled RecursionError instead of the documented JSON exit-2 contract.

status: done 2026-08-27
origin: spec-deferred 6e82e0d0ef7e
source_spec: `spec-legacy-cleanup-path-safety.md`
severity: medium
archived: 2026-10-23

### DW-38: Follow-up review still recommended for dw-legacy-cleanup-path-safety after the damping cap was spent

status: done 2026-10-23
origin: review-budget-followup
source_spec: `spec-legacy-cleanup-path-safety.md`
severity: low
archived: 2026-10-23

### DW-39: Existing-generation verification follows symlinked output files, so matching external bytes can satisfy an immutable snapshot check.

status: done 2026-10-23
origin: spec-deferred bfaafa1248ab
source_spec: `spec-render-skill-fixture-coverage.md`
severity: high
archived: 2026-10-23

### DW-40: The fixture suite's `assert_manifest_integrity` helper re-derives root_hash, generation_hash, and project_slug with its own copy of the renderer's hashing/slugging formulas instead of importing the re

status: done 2026-10-23
origin: spec-deferred c023fdd6d1ee
source_spec: `spec-render-skill-fixture-coverage.md`
severity: medium
archived: 2026-10-23

### DW-41: The keyed review layer's `when` clause is only ever asserted absent from rendered output, never asserted present for a layer whose `when` clause survives to the final resolution.

status: done 2026-10-23
origin: spec-deferred f63e08052e13
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
archived: 2026-10-23

### DW-42: The `customization.workflow.open_spec` field's special-cased empty-string allowance has no fixture coverage.

status: done 2026-10-23
origin: spec-deferred 8b5c84060986
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
archived: 2026-10-23

### DW-43: No fixture demonstrates the existing render-source escape guard, so a regression there would ship undetected.

status: done 2026-10-23
origin: spec-deferred e5621d164d42
source_spec: `spec-render-skill-fixture-coverage.md`
severity: low
archived: 2026-10-23

### DW-44: Introduce an admission state (responseState, components, recoveryActions) for the Conversation-start read.

status: done 2026-09-05
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-10-23

### DW-45: Bind the Conversation-start snapshot to an authorized projectVersion.

status: done 2026-09-05
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-10-23

### DW-46: Evaluate exactly-one-Folder eligibility on the Conversation-start read.

status: done 2026-09-05
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-10-23

### DW-47: Derive dual-principal authority (delegation, workload, scopes, audience) for Conversation-start reads.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-11-24

### DW-48: Source freshness from the projection that supplies the Conversation-start data.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs:114
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: critical
reason: Freshness is mapped from the tenant-access projection while the payload comes from ProjectDetailItem, whose Sequence watermark is never consulted. A rebuilding or stale ProjectDetail is reported Fresh whenever tenant-access is fresh, so even the advisory label is untrustworthy. Needs the Story 6.2 persisted read model with provenance. Promoted 2026-08-26 from deferred to a blocking prerequisite of Story 6.2 AC2: the "block on non-current evidence" ruling fires on the wrong signal in both directions until this is fixed, blocking when tenant-access is stale but the detail is fine, and failing to block when the detail is stale but tenant-access is fresh.
status: open
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth

### DW-49: Generate a correlation id when the caller supplies none, or correct the declared adapter behavior.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
archived: 2026-11-24

### DW-50: Echo X-Correlation-Id on error responses, not only on 200.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
archived: 2026-11-24

### DW-51: Produce persisted before/after zero-write evidence for the Conversation-start read.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-11-24

### DW-52: Close or explicitly accept the denial-depth timing channel.

status: done 2026-11-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-12-03

### DW-53: Extract the shared query-handler request preamble.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
archived: 2026-11-24

### DW-54: Resolve OpenAPI spine inconsistencies surfaced by the Story 3.5 audit.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-25
location: src/Hexalith.Projects.Contracts/openapi/hexalith.projects.v1.yaml
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
reason: One payload mixes PascalCase (Active, Fresh) with camelCase (authorizedReferences) enum values, a permanent client-side trap; the requested-versus-authoritative tenant guard is tautological on this path because both arguments are the authoritative tenant, leaving one declared defense layer dead; and the new public route landed with no changelog entry and no info.version bump. All are consistent with Stories 3.2-3.4 precedent, so they need a spine-wide fix rather than a per-endpoint one.
status: open
decision: 2026-08-26 Add versioned normalized contract — Introduce an additive corrected supported contract, use camelCase for its enum wire names, feed real QueryEnvelope authority into its tenant guard, regenerate clients and fingerprints, and record release metadata while preserving v1.
decision: 2026-08-26 Break v1 in place — Normalize current v1 wire enums and guards, bump contract metadata, regenerate every client, and provide explicit migration evidence for consumers.

### DW-55: Create the standalone Hexalith.Projects.UI.Contracts split story and land it before Stories 6.6, 8.4 and 8.5.

origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
location: src/Hexalith.Projects.Contracts/Hexalith.Projects.Contracts.csproj:13-47 (corrected 2026-11-15 from :22-33)
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: high
reason: AC6 was removed from Story 6.2 on 2026-08-26 because it is packaging hygiene with no runtime admission consequence and Story 6.2 already carries multiple-goals and oversized warnings. The coupling is structural rather than file placement: src/Hexalith.Projects.Contracts/Ui/ProjectContextFreshness.cs:10,25,29 decorates a domain/wire enum with [ProjectionBadge] from Hexalith.FrontComposer.Contracts.Attributes, so the split requires stripping UI attributes off domain enums and re-expressing badge mapping in the UI layer. Acceptance gate already exists at tests/tools/run-package-dependency-gate.ps1. Must land before Stories 6.6, 8.4 and 8.5 or the CLI and MCP surfaces inherit Blazor/Fluxor transitively through the supported contracts. Story creation requires tools/planning/validate_production_authority.py --story-id and a sprint-status.yaml entry; neither may be performed by Story 6.2.
status: done
closed: 2026-11-15 by Story 6.8 (spec-6-8-split-hexalith-projects-ui-contracts-from-contracts.md) (verified over baseline 6bea95a3; the tested tree is pinned by evidence/story-6-8-ui-contracts-split/source-manifest.tsv and lands in the Story 6.8 commit). The non-packable src/Hexalith.Projects.UI.Contracts now owns the 12 FrontComposer projections, the vocabulary descriptors with an explicit badge-slot table, ProjectsFrontComposerDomain and the generator; the vocabulary enums in Contracts carry no [ProjectionBadge]. Contracts declares no FrontComposer, ASP.NET Core, Fluxor or Fluent UI reference, and its packed graph is Conversations.Contracts, EventStore.Contracts and their Commons/Ulid pins with no framework reference. Package dependency gate, FrontComposer inspect gate (against UI.Contracts) and the new negative gate case pass; evidence in evidence/story-6-8-ui-contracts-split/README.md.
decision: 2026-08-26 Create and execute split story — Run the planning authority gate, create and schedule the standalone story, introduce the non-packable UI.Contracts boundary, strip UI attributes from domain and wire enums, re-home descriptor mapping, and update the package dependency gate before Stories 6.6, 8.4, and 8.5.
decision: 2026-08-26 Create and execute split story — Run the planning authority gate, create and schedule the standalone story, introduce the non-packable UI.Contracts boundary, strip UI attributes from domain and wire enums, re-home descriptor mapping, and update the package dependency gate before Stories 6.6, 8.4, and 8.5.

### DW-56: Give the supported Conversation-start response structural equality over its bounded collections.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-2-retrieve-conversation-start-setup-with-admission-truth
archived: 2026-11-24

### DW-57: Make the conversation-start freshness response header reflect actual freshness.

status: done 2026-11-22
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-58: Reject Idempotency-Key supplied as a query parameter, not only as a header.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-59: Reconcile the declared 401 and 403 responses with the safe-denial collapse.

status: done 2026-11-22
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-60: Widen the retryable collapse so transient authorization failures return 503, not a permanent 404.

status: done 2026-11-22
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-61: Enforce the declared bounded-collection limits on the conversation-start response.

status: done 2026-08-26
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-10-23

### DW-62: Add cache directives to the tenant-sensitive conversation-start read.

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md, 2026-08-26
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-63: Migrate the Projects Server hand-rolled `/process`, `/project`, and `/query` endpoints onto the SDK's `AddEventStoreDomainService()`/`UseEventStoreDomainService()` host.

status: done 2026-11-28
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
gate: 7-1-activate-a-project-with-exactly-one-authorized-folder
archived: 2026-12-03

### DW-64: Concurrent Story 6.2 review, deferred-work ledger, and submodule updates were committed while the warning-scan bundle was running.
origin: spec-deferred 026631391ace
location: Repository change set after baseline 2e096e4cb13fc121c6fb03a4b2e8960270bdc9b2
source_spec: `spec-warning-scan-consistency-2.md`
severity: medium
reason: The warning-scan run began from clean baseline 2e096e4cb13fc121c6fb03a4b2e8960270bdc9b2. Commits f4509ef1d0bfe045b0733d8ef2906d3e32eb44eb and 152ca393bb7128d0ff1e5fe54531624af8534506 appeared on main and origin/main during implementation and review; they contain the unrelated Story 6.2 artifact, deferred-work ledger entry, and EventStore/Folders/Parties submodule pointer updates. The warning-scan implementation session did not author those edits, and separating already-published concurrent work requires its owner or orchestrator.
status: done 2026-12-04
resolution: Obsolete as an implementation item. The warning-scan spec is done and both concurrent changes are attributable in published history at f4509ef1d0bfe045b0733d8ef2906d3e32eb44eb and 152ca393bb7128d0ff1e5fe54531624af8534506. No history or gitlinks were changed to close this entry.

### DW-65: Define the accepted serialization grammar for readiness verification commands before broadening identity binding beyond the current canonical token form.

status: done 2026-09-06
origin: spec-deferred cf4fbe1482fb
source_spec: `spec-readiness-evidence-identity.md`
archived: 2026-10-23

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-g-6-runtime-toolchain-baseline.md`
  summary: Remove the duplicate DW-56 decision line introduced by concurrent ledger work.
  evidence: The same dated decision appears twice consecutively; this is unrelated to G-6 and should be corrected by the ledger-owning work.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-planning-consistency-items.md; Removed only the repeated 2026-09-06 DW-56 decision; the original dedicated-supported-value decision and open implementation obligation remain.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-g-6-runtime-toolchain-baseline.md`
  summary: Constrain legacy cleanup targets to safe descendants of the selected `_bmad` directory.
  evidence: Absolute and parent-traversal directory names are joined without containment validation, so concurrent cleanup code can relocate and delete paths outside `_bmad`.
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-tooling-safety-items.md; Existing installed cleanup copies already reject absolute, traversal, nested, linked and duplicate targets before mutation. The canonical 23-case cleanup suite passed, including preserved target bytes and installed-copy/manifest identity. This closure does not cover abrupt termination or partial final deletion; DW-36 and the durable-recovery entry remain open.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-g-6-runtime-toolchain-baseline.md`
  summary: Make legacy cleanup recovery durable across abrupt process termination and partial final deletion.
  evidence: Staging has no persistent original-to-staged journal, and a partially failed `rmtree` reports remaining paths without proving byte-complete recovery.
  status: done 2026-12-12
  resolution: Added atomic fsync-flushed .cleanup-journal.json persistence with pre-commit SHA-256 directory manifests, fail-closed startup leftover-transaction detection, per-target staged deletion before journal removal, --recover byte-exact SHA-256 pre-commit restoration, and post-commit per-target intact/partially_deleted/deleted integrity reporting with idempotent --recover --purge across all four cleanup-legacy.py copies. Updated ENTRY_POINTS (.agents, .claude) and added hermetic crash/partial-delete/corruption tests in both test-cleanup-legacy.py copies plus updated SHA-256 entries in _bmad/_config/files-manifest.csv. All 27/27 cleanup tests passed on both .agents and .claude entry points with PYTHONDONTWRITEBYTECODE=1.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-g-6-runtime-toolchain-baseline.md`
  summary: Run the failure-atomic legacy cleanup suite in a blocking root CI job.
  evidence: The seven cleanup tests pass locally but no workflow invokes them, so rollback regressions can merge unnoticed.
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-tooling-safety-items.md; The existing workflow-gates job runs the canonical cleanup suite unconditionally with bytecode disabled. New executable workflow-policy controls reject omission, commented invocation, tolerated exit, false condition and continue-on-error. Canonical cleanup suite: 23 passed. This establishes blocking coverage, not crash-safe deletion.

### DW-66: Implement the `Partial` branch of the AD-32 admission matrix for Conversation-start setup.

status: done 2026-11-22
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-67: Distinguish Folder `ReferenceState` outcomes instead of collapsing them to one generic "Unavailable".

status: done 2026-10-24
origin: bmad-code-review of spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md, 2026-09-05
source_spec: /home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-2-retrieve-conversation-start-setup-with-admission-truth-2.md
severity: medium
gate: 6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback
archived: 2026-11-24

### DW-68: Keep the P1R coordinate qualification open until the minimal record is accepted.

origin: Epic 6 P1R coordinate qualification
location: Projects sprint ledger and fixed P1R acceptance record
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-minimal-acceptance-gate.md
reason: The four exact-result owner decisions select the Story 7.1 P1R baseline.
status: done
resolution: 2026-11-30 Adopted the v2 fixed record, accepted by Jérôme Piquot in all four roles at 2026-11-30T19:00:06Z.
historical_resolution: 2026-10-01 v1 fixed acceptance preserved byte-for-byte at _bmad-output/implementation-artifacts/evidence/6-1-p1r-acceptance-20261001-3.110.0.json. The 2026-09-22 acceptance remains at _bmad-output/implementation-artifacts/evidence/6-1-p1r-acceptance-20260922-3.106.0.json.
acceptance_record: _bmad-output/implementation-artifacts/6-1-p1r-acceptance.json
selected: EventStore 5.8.0 / v5.8.0 / b100b81c756c257dd3b58fe21a465890323d1680; Builds CLI pair 6.12.1 / dd4b4864bc44cdde05e9273b1654eeaef56befde; Dapr runtime 1.19.2 / 66efc169ba72dca18ab73394c98381d68cda88f0
qualification_manifest_sha256: bfaee39a5751cc5b7033dd12e9c3dfab9c0c82a21f7efda4226a793afd033c97
rollback: null (AD-17 mutation freeze and forward recovery)
current_candidate_packet: _bmad-output/implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json
current_candidate_usable: true (Story 7.1 P1R only)
current_decisions: EventStore Owner, Builds Owner, Solution Architect, and Test Architect accept the exact result. Matching G-6 on Dapr runtime 1.19.2 remains pending.

### DW-69: Reconcile Story 6.5 status across its spec and sprint tracker.

origin: restored independent obligation from the pre-minimal P1R ledger
location: Story 6.5 specification and sprint-status.yaml
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
reason: The Story 6.5 spec records `blocked` while the sprint tracker records `backlog`, so queue consumers do not receive one authoritative state.
status: done
resolution: 2026-10-06 Approved sprint-change-proposal-2026-10-06-epic-6-tracking-reconciliation.md set the sprint tracker and production-authority guard to `blocked` for Story 6.5, matching its specification; no dispatch, readiness or prerequisite state changed.

### DW-70: Make retained EventStore 3.97 qualification logs durable.

status: done 2026-11-24
origin: restored independent obligation from the pre-minimal P1R ledger
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
archived: 2026-12-03

### DW-71: Verify retained qualification manifests against tracked artifacts.

origin: restored independent obligation from the pre-minimal P1R ledger
location: qualification-evidence manifest validation
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
reason: No executable repository check re-hashes each retained `artifact-manifest.sha256` entry and confirms that every referenced artifact is tracked.
status: done
resolution: 2026-11-23. The committed-manifest verifier checks each artifact against its Git blob. Of 270 entries, 247 matched and 23 logs were missing from the three 3.97 bundles. DW-70 subsequently recovered those exact bytes. [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md)

### DW-72: Define the command-ledger policy for retained qualification evidence.

origin: restored independent obligation from the pre-minimal P1R ledger
location: qualification-evidence governance
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
reason: The Test Architect still must decide when retained evidence requires a machine-readable mapping from commands to exits, timestamps, and logs; no historical ledger should be reconstructed or used to revive the removed 3.106 attempt flow.
status: open

### DW-73: Define package retention and LFS policy for qualification evidence.

status: done 2026-11-24
origin: restored independent obligation from the pre-minimal P1R ledger
source_spec: _bmad-output/implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md
archived: 2026-12-03

### DW-74: Resolve the Builds release-tooling npm audit findings.

origin: moved out of Story 6.4 by sprint-change-proposal-2026-11-01-close-story-6-4.md
location: references/Hexalith.Builds release tooling npm dependency graph
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
reason: The refreshed audit exits 1 with 37 moderate and one high entry across eight unique advisories in bundled npm leaves; glob/minimatch reachability is unresolved. A fail-closed vulnerability-audit patch and its controls are prepared under _bmad-output/implementation-artifacts/evidence/6-4-advisory-resolution-20261021/producer-publication-verification-20261031/. Owner: Hexalith.Builds. Gates Builds release security only, never a Projects story.
status: done 2026-12-04
resolution: Builds f3523b9242c3abafed325c26e28a4a7e1923688c removed the original bundled npm publisher chain. A fresh audit of the pinned lock no longer reports the original advisories on that chain, but reports separate cross-spawn findings (GHSA-ghv9-86vm-4v8m and GHSA-m6qr-m48x-3xhh). This closes the original findings only and is not a clean-audit claim.

### DW-75: Stabilize Builds Module CLI local full qualification.

status: done 2026-12-03
origin: moved out of Story 6.4 by sprint-change-proposal-2026-11-01-close-story-6-4.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
archived: 2026-12-03

### DW-76: Restore green Projects main CI after the 2026-11-01 submodule sync.

origin: observed while closing Story 6.4 by sprint-change-proposal-2026-11-01-close-story-6-4.md
location: .github CI run 41298330907 at ded1e704 (ci / build-and-test, G-6 current runtime qualification)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
reason: Validate package consumer references fails with `Package Hexalith.Projects dependency graph differs from the manifest; wrong_versions=['Hexalith.EventStore.Contracts']`, so no test shard runs; G-6 fails one real PostgreSQL two-sidecar stop/restart qualifier case. The last fully green run is 41229091248 at 353cfd33. Owner: Projects build hygiene with Hexalith.EventStore. Not a story gate.
status: done
investigation: Builds gitlink 2132fe0e276059dcd9fc35a7115fd2a1795ce538 -> d3fb9d3d62c32953a1769a6b4cdb63ad3c983a3f includes catalog commit 69f07af0aadd4166f75f6b965ebfac9b4fd51de2, raising HexalithEventStoreVersion 3.129.0 -> 3.130.1. Projects imports that catalog with transitive pinning; its four tools/release-packages.json Contracts expectations were stale. Corrected those four values to 3.130.1 in Projects; no catalog override or rollback.
validation: With CI=true and NUGET_PACKAGES=/tmp/dw76/nuget, dotnet build Hexalith.Projects.CI.slnx --configuration Release -m:1 --disable-build-servers passed (0 warnings/errors); python3 -m unittest tests/tools/test_release_package_tools.py -q passed 19 tests; python3 scripts/pack-release-packages.py /tmp/dw76/packages 0.0.0-ci-test, python3 scripts/validate-nuget-packages.py /tmp/dw76/packages and python3 scripts/validate-consumer-package-references.py /tmp/dw76/packages passed all five packages/isolated consumers.
upstream: Reproduced the one PostgreSQL qualifier once (1 failed, 0 skipped) with Dapr 1.18.2 and the pinned PostgreSQL image. EventStore child startup cannot load Contracts 3.130.1.0 after the support build overwrites shared source output with 3.129.0 from the Tenants edge; the support build also fails MSB3030 on missing Contracts/ServiceDefaults 3.129.0 paths. Tracked as EventStore DW-545; no Projects runtime, qualifier or gate change.
historical_completion: Pending approval to commit/push the Projects manifest correction and the separate EventStore ledger entry, followed by an observed green Projects main CI run. EventStore DW-545 remains independently open; no Story 6.x reopening, evidence receipt or new gate.

supersession: 2026-11-01; the later explicit user authorization in spec-release-maintenance-2026-11-01.md supersedes the pending commit/push approval and manifest-only/G-6-immaterial assumptions above. Preserve the investigation and failed evidence as historical. The current dependency synchronization requires fresh current-source G-6 qualification and exact-current-main CI before release; no additional human approval pause is required.

closed: 2026-11-13; tracking reconciled after the user chose closure of the original incident only.
completion: The completed [release-maintenance operation](spec-release-maintenance-2026-11-01.md#final-public-release-closure-2026-11-02) repaired the original failure. [Main CI 41376917554](https://github.com/Hexalith/Hexalith.Projects/actions/runs/41376917554) succeeded on 2026-11-02 at e6eb06a87f1a924c8815306683c6299c41d5c3d4, including package build/tests, generated artifacts and G-6. Existing [PostgreSQL qualifier results](release-evidence/nuget-trusted-publishing-1.2.3-e6eb06a87f1a924c8815306683c6299c41d5c3d4/g6-test-results.json) report one passed, zero failed/skipped; adjacent exact-source-ci.json and g6-result.json retain the successful source-bound records. The original failed investigation remains historical. Today's CI failures and closure of the independently tracked [EventStore DW-545](../../references/Hexalith.EventStore/_bmad-output/implementation-artifacts/deferred-work.md#dw-545-keep-one-eventstore-assembly-identity-through-the-postgresql-qualifier-and-support-source-builds) are outside this operation; no current-main success, story re-verification, new receipt or new gate is claimed.

### DW-77: Record and publish a coherent Platform identity for package-mode preparation.

origin: moved out of Story 6.4 by sprint-change-proposal-2026-11-01-close-story-6-4.md
location: references/Hexalith.Platform release tag and committed Builds pin
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
reason: Package-mode preparation last exited 2 on 2026-10-30 with HXW011 (no SemVer release tag at the recorded Platform identity) and HXW009 (Platform's committed Builds pin differs from the umbrella checkout). Re-check before acting. Owner: Hexalith.Platform with Hexalith.Builds. Gates Story 6.7 / Epic 8 release, not Story 6.4.
status: open

### DW-78: Provide an owner-backed File identity mapping for advisory resolution.

origin: Story 6.4 completion boundary, recorded by sprint-change-proposal-2026-11-01-close-story-6-4.md
location: src/Hexalith.Projects.Server/Queries advisory attachment composition; File identity owner
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-01-close-story-6-4.md
reason: Advisory resolution reports File inputs as explicitly unsupported/incomplete because no production owner-backed File mapping provider exists; identity must never be guessed from a path, Folder ID or Projects reference ID. Owner: Hexalith.Folders (File identity). Needs its own story; consumers are an advisory File follow-up and Story 7.7.
status: open


### DW-79: Remove the Projects release tooling's bundled undici advisory exposure.

origin: 2026-11-01 maintenance npm audit and implementation review
location: root package-lock.json release-tooling dependency graph
source_spec: _bmad-output/implementation-artifacts/spec-release-maintenance-2026-11-01.md
reason: Projects' locked semantic-release 25.0.9 -> @semantic-release/npm 13.2.0 -> npm 11.21.1 -> node-gyp 12.4.0 -> bundled undici 6.29.0 retains high advisories GHSA-xjj6-f33q-929c, GHSA-2m5v-pch6-74hx and GHSA-qrxm-fqhp-jwvm. Owner: Hexalith.Projects release-tooling maintainer; consume a compatible upstream fix without forced dependency overrides. This follows the Projects root graph only; Builds DW-74 retains its own scope.
removal_condition: A supported upstream refresh removes the affected bundled version (all three high advisories are fixed at undici 6.29.1 or later); a fresh root npm audit no longer reports these IDs on this chain, registry signatures verify, and the existing release-tooling checks pass. Record the verified lock version and audit result before closing.
status: done 2026-12-04
resolution: The current lock resolves bundled undici 6.29.1 on the npm/node-gyp chain, and a fresh npm audit no longer reports the three tracked advisory IDs. Registry signature verification passed. Separate audit findings and a separate EventStore PackageMode gitlink assertion failure remain outside this closure.

### DW-80: Bring the live multiple-Folder advisory read inside the 2 s interactive timeout.

origin: moved out of Story 6.5 by sprint-change-proposal-2026-11-15-close-story-6-5.md
location: src/Hexalith.Projects.Server/Queries/ProjectAdvisoryQueryExecutor.cs shared 2 s deadline; EventStore gateway route-catalog observation; Folders owner authorization
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-close-story-6-5.md
reason: In the managed Debug/source topology, the supported Folder advisory makes four sequential delegated Folder authorization waves (initial inputs, discovery, final inputs, final candidates) of about 0.5 s each, all sharing the NFR-7 2 s interactive timeout. Single-Folder is borderline; multiple-Folder has returned HTTP 200 with a null result, incomplete coverage and zero candidates in every attempt since 2026-11-07 (latest 0/27 at 6bed1ee4). During readiness the gateway uses about 1.17 CPU-s per wall second and reads about 9.2 GB from page cache per 10 s, which is consistent with fresh Development route-catalog image reads (an inference, not a per-call measurement). Release/package behavior is unmeasured. Evidence: _bmad-output/implementation-artifacts/evidence/story-6-5-acceptance-20261115/. Do not relax the authority-observation order, privacy floor or deadline without a separate decision; the positive single/multiple Folder assertions in tests/e2e and the managed launcher stay unchanged as the acceptance probe. Owner: Hexalith.EventStore (gateway route-catalog observation cost) with Hexalith.Folders (owner authorization fan-out). Consumer: Story 8.9 (NFR-5/NFR-7). Not a Story 6.5 gate.
removal_condition: The unchanged `E2E_SUPPORTED_READS_ONLY=1 ... npm --prefix tests/e2e run test:live:managed` passes positive SINGLE and MULTIPLE readiness, the native seed and the authenticated browser case at a recorded commit.
status: done 2026-12-04
resolution: The unchanged managed Debug/source lane passed at Projects 6dc424f3c19b6aa1e81aaedd8a57f151c50c8f71 with all committed gitlinks. Native single- and multiple-Folder readiness each passed on the first attempt with complete results, and the native OIDC seed and authenticated Chromium journey each passed 1/1. Source stability and owned cleanup passed. The two-second server budget and authority order are unchanged. This qualifies the named managed case, not general latency or Release/package mode. See [DW-80 qualification](spec-dw-80-qualify-folder-advisory.md).

### DW-81: Restore G-6 current runtime qualification after the .NET 11 move.

origin: observed while closing Story 6.5 by sprint-change-proposal-2026-11-15-close-story-6-5.md
location: CI run 43654669161 at eaa95558, job "G-6 current runtime qualification"; references/Hexalith.McpCli
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-close-story-6-5.md
reason: Restore fails with NU1202: Hexalith.Commons.UniqueIds 3.0.0 supports only net11.0, while references/Hexalith.McpCli (gitlink a92a2969db6903b8c6cca7e437446167e135ec9d) still targets net10.0. ci / build-and-test, the generated-artifact gates and the P1R replay pass on the same run. Owner: Hexalith.McpCli (target framework) with Projects build hygiene. Not a story gate.
status: done
closed: 2026-11-15 by sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md (E10). G-6 current runtime qualification passed on main at b756d01a (CI run 43692737105) with references/Hexalith.McpCli at 63df6d2b (net11.0, Directory.Build.props:33); NU1202 no longer occurs. The later G-6 failure at fc58cefd is a separate regression tracked by DW-83.

### DW-82: Publish the decorated Hexalith.Projects.Contracts and integrate the McpCli Projects enrollment.

origin: routed out of Story 6.6 by sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md (E8, E11)
location: references/Hexalith.McpCli/src/Hexalith.McpCli/Hexalith.McpCli.csproj:24-31; references/Hexalith.McpCli/tools/dependency-policy.json; references/Hexalith.AI.Tools/hexalith-mcpcli-migration-instructions.md (Projects inventory row)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md
reason: McpCli enrolls Contracts only as restored NuGet packages (Build/ModuleAssemblyManifest.targets matches NuGetPackageId), and its CI restores only published packages. Story 6.6 is therefore validated against a locally packed Hexalith.Projects.Contracts at a recorded McpCli candidate revision. Publishing the slim, decorated package needs green Projects release CI (see DW-83). After the McpCli enrollment and projects-migration-inventory-v2 land on McpCli main, the AI.Tools migration plan must re-pin the Projects row to v2 under a new plan_version and inventory_revision. Owner: Hexalith.Projects release maintainer with the Hexalith.McpCli and Hexalith.AI.Tools maintainers. Consumers: Stories 8.4, 8.5 and 8.7. Not a Story 6.6 gate.
removal_condition: McpCli main CI passes with Hexalith.Projects.Contracts enrolled at a published version, and the AI.Tools migration plan links projects-migration-inventory-v2 at that McpCli revision.
note: 2026-11-16 Story 6.6 code review pass 4. The enrollment landed on McpCli main ahead of publication as ab92da41 (pushed 08:48). McpCli main CI run 43826462552 fails restore with NU1102 for Hexalith.Projects.Contracts 2.0.0-story66.3 (nearest on nuget.org: 1.2.4). Jerome chose to fix forward rather than revert: publish under this entry. Prerequisites: green Projects release CI (the Story 6.6 release-tool KeyError patch, the 2026-11-16 EventStore 5.1.1 release-graph deferral, DW-83). The 6.6 deferrals for signer capacity, the live list vector and native topology (lines 1389, 1393, 1397) are now due. Keep the local Projects gitlink moves (de8a710b, 5f8c3d5c) unpushed until publication, because Projects G-6 restores references/Hexalith.McpCli/src/Hexalith.McpCli/Hexalith.McpCli.csproj. 2026-11-16 Story 6.6 code review pass 6: that condition is moot. Both gitlink moves reached Projects origin/main with bf9f9896 (pushed 09:23:33), and Jerome accepted them and chose to record the pointer at McpCli baa20ef2, which carries the pass-4 README corrections, and then at 1ffbdd2d, which corrects projects-migration-inventory-v2.md. 1ffbdd2d still pins 2.0.0-story66.3, so the Projects G-6 step "Restore effective G-6 package graphs" fails with NU1102 until publication; before 0573c52c, main CI stopped earlier, at "Validate release package tool fixtures".
status: open

### DW-83: Restore green Projects main CI after the 2026-11-15 submodule pointer moves.

status: done 2026-11-24
origin: observed while preparing sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md (E10, E11)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md
archived: 2026-12-03

### DW-84: Reconcile Epic 8 and UX confirmation wording with AD-29.

origin: routed by sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md (E5, E11)
location: _bmad-output/planning-artifacts/epics.md Stories 8.4 and 8.5; _bmad-output/planning-artifacts/ux-design-specification.md:716 (Journey 4) and :948-956 (CLI navigation)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md
reason: The amended AD-33 and UX-DR19 state that McpCli never confirms: A-7 and Story 8.11 cannot enable confirmation-required actions on McpCli (AD-29, Platform AD-14). Stories 8.4 and 8.5 still say "CLI after A-7" and "MCP after A-7 + 8.11", Journey 4 still shows an MCP confirmation gate, and the UX CLI navigation list predates the McpCli operation names in UX-DR19. Recheck the PRD §9 A-7 revisit clause at the same time. Owner: Product Owner with Solution Architect. Not an Epic 6 gate.
removal_condition: Stories 8.4 and 8.5 and the UX spec are specified against the amended AD-33 and UX-DR19.
status: resolved
resolution: 2026-11-21. Stories 8.4 and 8.5, the terminal release criteria and UX Journey 4 require refusal on both public heads. UX navigation names the four enrolled inspection operations. PRD A-7 preserves Platform AD-14. See sprint-change-proposal-2026-11-21.md.

### DW-85: Supported context Refresh and Reference Trust Index

origin: Story 6.3 implementation decision and Epic 6 retrospective, reconciled 2026-11-22
owner: Projects maintainer with the Folders, Conversations and Memories contract owners. Product Owner and Solution Architect accept scope and approved G-2 contracts.
location: Story 6.3 and evidence rows fr-16, fr-17 and fr-18
reason: Supported Get and Explain use Project-owned persisted detail. A later Folder revocation reaches context, setup and explain when their persisted evidence refreshes. Refresh runs on retained v1. Supported Refresh and owner-backed trust require the approved G-2 batch contracts and index schema.
removal_condition: Demonstrate bounded original-actor owner batches for supported read-only Refresh, Tenant-scoped index ingestion and rebuild, and Refresh shadow equivalence on authorized comparable inputs. Verify persisted outcomes, subsequent Folder revocation, stale and unavailable evidence, cross-Tenant denial, payload safety and zero writes by Get, Explain and Refresh. Keep ingestion writes separate from query execution. Record exact revisions and authenticated evidence with the FR rows.
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-22.md
status: open

### DW-86: Run the 7.1-P1 creation-contract tests in Projects CI once Server.Tests builds in package mode.

origin: code review of spec-7-1-p1-qualify-projects-creation-contracts.md (2026-11-25)
location: tests/Hexalith.Projects.Server.Tests (trait Package=7.1-P1, CreateProjectEndpointTests); main CI unit-test-projects lane
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: Server.Tests does not compile in CI=true package mode (CS0246, DW-63). The 77 Package=7.1-P1 tests and the flipped create tests therefore run only through the manual evidence/epic7/7.1-P1/run-qualification.sh (Debug source mode). A regression in duplicate, non-string or versioned-without-metadata create rejection could merge without a failing check. Owner: Projects build hygiene. Not a 7.1-P1 gate.
removal_condition: Main CI builds Hexalith.Projects.Server.Tests in package mode, and its recorded results include the Package=7.1-P1 tests.
status: done 2026-12-04
resolution: Package-mode CI includes the unfiltered Server.Tests project. Projects main CI run 47188475198 at 5a42aabc6b35186d180b66dd04e0ca26a3cf3f1d retains all 80 passing Package=7.1-P1 cases in artifact 15768642766 (SHA-256 73478ead6dc0991f582155f68482e3c97564a78bcd53a33c246bb47b35aa75b6). This does not claim that later main runs are green.

### DW-87: Reject duplicate and non-string classifications on proposal confirmation.

origin: code review of spec-7-1-p1-qualify-projects-creation-contracts.md (2026-11-25)
location: src/Hexalith.Projects.Server/Queries/ProposeNewProjectEndpoint.cs (~186, body read with the shared RequestJsonOptions)
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: Confirm still parses with the shared RequestJsonOptions, which allow duplicate properties (last value wins) and report a non-string class as a generic parse failure. A body with "metadataClass":"unsupported_metadata","metadataClass":"tenant_sensitive" is now rejected by direct create but accepted by confirm. 7.1-P1 covered confirm for validator parity only (Q2=A). Route to Story 7.12 together with the confirm parse-before-authorize entry. Owner: Projects maintainer.
removal_condition: Confirm returns 400 projectMetadata for duplicate and non-string classifications without submitting anything, pinned by tests.
status: done 2026-12-04
resolution: Projects 975c735435f6100d6657ddc27a157e29f87f9308 applies strict classification parsing to proposal confirmation. The HTTP regression checks duplicate and non-string values return 400 projectMetadata before any submission or write.

### DW-88: Return 400 for a missing or non-JSON Content-Type on POST /api/v1/projects.

origin: code review of spec-7-1-p1-qualify-projects-creation-contracts.md (2026-11-25)
location: src/Hexalith.Projects.Server/ProjectsDomainServiceEndpoints.cs CreateProjectAsync (ReadFromJsonAsync, catch JsonException)
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: ReadFromJsonAsync throws InvalidOperationException when the Content-Type is missing or not JSON, or the charset is unsupported. The handler catches only JsonException, so an authorized caller gets an unhandled 500 instead of 400 validation_error. Present at the 6.7 baseline; not yet reproduced by a test. Owner: Projects maintainer.
removal_condition: Authorized create requests with a missing or non-JSON Content-Type return 400 validation_error with rejectedField body and no submission, pinned by tests.
status: done 2026-12-04
resolution: Projects 82e0e3cfe33ff655335564239d81f41b2b473ad8 and 54b12f390c047d8271c017fee2ed6ae096d85801 return a body validation 400 for missing, non-JSON, or unsupported-charset create requests after authorization and before submission. The HTTP tests preserve valid JSON and authorization controls.

### DW-89: Decide and enforce the accepted shape of a create projectId string.

origin: code review of spec-7-1-p1-qualify-projects-creation-contracts.md (2026-11-25)
location: src/Hexalith.Projects.Server/ProjectsDomainServiceEndpoints.cs CreateProjectAsync (projectId); src/Hexalith.Projects.Contracts/Identifiers/ProjectId.cs
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: A null, empty or whitespace projectId becomes a generated id, and ProjectId accepts any other non-whitespace string. The 400 projectId branch is therefore unreachable, and values with spaces, slashes or more than 128 characters reach the processor, while GET paths require CanonicalIdentifierRegex. Unverified: whether the EventStore gateway rejects such aggregate ids. Settle it by submitting one against a real gateway or by reading the AggregateIdentity rules. Medium if confirmed. Present at the 6.7 baseline. Owner: Projects maintainer.
removal_condition: The create projectId rule is decided, and HTTP tests pin rejection of non-conforming ids.
status: done 2026-12-04
resolution: Projects 481550626a1bdcb025fbec292fc6d2a6e42508c8 requires retained route grammar and the EventStore alphanumeric suffix for supplied create IDs. HTTP tests verify rejection before submission and preserve generated IDs for omitted or null input.

### DW-90: Decide whether create replays with different optional fields are conflicts.

origin: code review of spec-7-1-p1-qualify-projects-creation-contracts.md (2026-11-25)
location: src/Hexalith.Projects/Aggregates/Project/ProjectCommandValidator.cs (create IdempotencyFingerprint)
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: All ten accepted 7.1-P1 fixture cases share IdempotencyFingerprint sha256:7d9b6ec5…, including legacy-full with description and setupMetadata. Reusing an Idempotency-Key with a different description or setupMetadata is treated as a replay rather than a 409 conflict, and the new values are dropped. Present at the 6.7 baseline. ProjectCommandValidator.cs is a 7.1-P1 fingerprinted file, so a change moves that fingerprint. Owner: Projects maintainer with the Projects Owner.
removal_condition: A create replay with a different description or setupMetadata returns 409, or the replay rule is accepted and documented in the create contract.
status: done 2026-12-04
resolution: The [retained v1 create contract](../../README.md#retained-v1-create-retries) documents the existing OpenAPI equivalence rule. Valid changes to description or setupMetadata on the same Tenant, Project and key replay without changing the saved values. A changed display name still produces a processor conflict. All three Release package-mode builds passed, and 13 targeted HTTP adapter, aggregate and OpenAPI tests passed with no failures or skips. See [DW-90 verification](spec-dw-90-retained-create-replay-equivalence.md#verification).

### DW-91: Compose the ordinary local route catalog in package mode.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25), human decision on review Group A
location: src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs (package-mode branch); IsolatedLiveE2EFixtureProfile.cs, SupportedProjectReadFixtureProfile.cs and SupportedProjectReadDevelopmentInfrastructure.cs; Hexalith.Projects.AppHost.csproj
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: SDK receivers refuse every canonical callback with 503 until a catalog generation is committed, and every catalog composition in this AppHost compiles only in Debug source mode. CI must build packages (Directory.Build.props rejects project references with CI=true), so Release `aspire run` and the scheduled managed E2E lane cannot start a topology that serves callbacks. That lane currently stops earlier, in tests/e2e/run-live-apphost.sh, because PROJECTS_E2E_TEST_USER_PASSWORD is empty (run 45391323833, before DW-63). The work needs the released EventStore catalog API, Platform mTLS in package builds, an assembly loader for package outputs, and CI catalog custody and workload-issuer secrets through Hexalith.CiCd. Owner: Projects Owner with the EventStore and CiCd owners.
removal_condition: A CI=true package build starts the ordinary AppHost with a committed catalog and serves a Projects command and query.
status: open

### DW-92: Model-test the ordinary run-mode AppHost composition.

status: done 2026-11-25
origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
archived: 2026-12-03

### DW-93: Settle whether projects-workers must be enrolled in the ordinary catalog.

status: done 2026-12-03
origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
archived: 2026-12-03

### DW-94: Settle whether the gateway comparison fixture must strip resilience from every client.

status: done 2026-12-03
origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
archived: 2026-12-03

### DW-95: Keep manifest callback grants aligned with SDK receivers and composition grants.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25)
location: module/hexalith.module-manifest.v2.json; src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs, IsolatedLiveE2EFixtureProfile.cs and SupportedProjectReadDevelopmentInfrastructure.cs
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: Review finding BH-13. DW-63 added the /replay-state grant by hand to the manifest and to the compositions, and no test compares manifest callbacks with SDK-mapped receivers or composition grants. That drift is how replay-state was missing before this change. A cross-check is new test infrastructure. Severity medium. Owner: Projects maintainer.
removal_condition: A test fails when the manifest callbacks, the SDK-mapped receivers and the composition grant lists disagree.
progress: 2026-11-25, OrdinaryRunModeCompositionTests compares the ordinary run-mode Projects receiver grants with the manifest callbacks. The isolated, supported-read and package fixture compositions are not yet compared.
status: done 2026-12-04
resolution: Projects ee5b7955357a642fbc624a5850cf24f70449fbfb centralized grants across the ordinary, isolated, supported-read and package fixture compositions. Tests compare the manifest, actual SDK-mapped receivers and admitted callback grants. DW-97 remains open for persisted rebuild and terminal reconciliation proof.

### DW-96: Authorize proposal confirmation before parsing its body.

origin: spec-7-1-p1-qualify-projects-creation-contracts.md, decision Q2=A (2026-11-25)
location: src/Hexalith.Projects.Server/Queries/ProposeNewProjectEndpoint.cs ConfirmNewProjectProposalAsync (ReadFromJsonAsync and TryValidateConfirmRequest run before AuthorizeCreateAsync)
source_spec: _bmad-output/implementation-artifacts/spec-7-1-p1-qualify-projects-creation-contracts.md
reason: Direct create authorizes before it reads the body, and 7.1-P1 pins that with zero body bytes read for every denial mode. Confirm still reads and validates the body first, so an unauthorized caller gets 400 validation_error with a rejectedField for a malformed or invalid body instead of the 404 safe denial. 7.1-P1 covered confirm for validator parity only (Q2=A). Route to Story 7.12 together with DW-87. Owner: Projects maintainer.
removal_condition: Confirm authorizes before reading the body, and unauthorized callers get the 404 safe denial with zero body bytes read for valid, malformed and invalid bodies, pinned by tests.
status: done 2026-12-04
resolution: Projects 1e0aff47823229e5dda47d119ead5f993fbc80e7 moved authorization before body parsing. Projects e68abeea0759fcb2a82ab3b22c75195d7d455bef covers safe 404 and zero body bytes read across denial layers and valid, invalid and malformed inputs.

### DW-97: Grant the rebuild-part and reconcile callbacks in restricted Projects catalogs.

origin: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md (2026-11-25), review loop 2
location: src/Hexalith.Projects.AppHost/ProjectsLocalDevelopmentCatalog.cs, IsolatedLiveE2EFixtureProfile.cs and SupportedProjectReadDevelopmentInfrastructure.cs (projects receiver Calls); tests/Hexalith.Projects.PackageFixtures.AppHost compositions; src/Hexalith.Projects.Server/ProjectsDevelopmentCatalogExtensions.cs (restrictAuxiliaryToInvocations)
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
reason: Review finding EC2-6. EventStore's NamedProjectionDispatchCoordinator invokes project/rebuild/part/v1 for large rebuild transports and project/v2/reconcile for terminal reconciliation. The Projects grant lists omit both, and restricted Development receivers refuse ungranted callbacks, so a large Project rebuild or a reconciliation fails in these lanes. The pre-DW-63 host mapped neither route, so both flows already failed with 404 before this change. Severity medium. Owner: Projects maintainer.
removal_condition: Every restricted Projects composition grants both callbacks, and a test drives a rebuild part upload and a reconcile call through a restricted receiver. The working-tree candidate declares both exact POST grants and checks receiver admission. Persisted large rebuild and terminal reconciliation evidence is pending.
status: done 2026-12-12
resolution: ProjectReadProjectionHandler now implements IAsyncDomainProjectionRebuildTransportHandler (store statestore) and IAsyncDomainProjectionReconciliationHandler with pending-batch recovery and fail-closed state preservation. RestrictedRebuildAndReconcileHttpTests drives multi-part POST /project/rebuild/part/v1 uploads (with persisted part storage, idempotent duplicate upload, and conflicting-byte 400 rejection), persisted inline full-prefix POST /project/rebuild/v1 rebuilds, and POST /project/v2/reconcile terminal reconciliation through a restricted AddProjectsDevelopmentCatalog() receiver with persisted ProjectReadModel and ProjectReadIndex verification, stale/invalid replay rejection without state corruption, and ungranted callback refusal. Note on upstream EventStore SDK boundary: pinned Hexalith.EventStore.DomainService's DomainProjectionDispatcher.RebuildAsync (/project/rebuild/v1) does not invoke DomainProjectionRebuildTransport.ResolveAsync, so transport-only POST /project/rebuild/v1 requests with Events = [] are rejected with HTTP 400 while leaving persisted transport parts untouched (and staged rebuild callbacks remain ungranted in the restricted catalog), as pinned by RestrictedRebuildAndReconcileHttpTests. All 84 focused Server.Tests cases (RestrictedRebuildAndReconcileHttpTests, ProjectsRuntimeCatalogTests, SupportedProjectProjectionTests) passed in CI Release package mode with 0 warnings and 0 errors.

### DW-98: Move the allow-all authorization registrations out of shipped composition and add the production startup guard.

origin: Architecture Spine 2026-11-25 update, finding C1(a) (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects Server owner
location: src/Hexalith.Projects.Server/ProjectsServerServiceCollectionExtensions.cs (AddProjectsServerRuntimeInfrastructure at :218, registrations at :240-243); src/Hexalith.Projects/Authorization/AllowingProjectEventStoreAuthorizationValidator.cs; src/Hexalith.Projects.Server/Authorization/AllowingProjectDaprPolicyEvidenceProvider.cs
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: The shipped path calls AddProjectsServerRuntimeInfrastructure, which replaces the deny-all defaults with AllowingProjectEventStoreAuthorizationValidator and AllowingProjectDaprPolicyEvidenceProvider, so a test-only allow-all validator authorizes every command. AD-20 allows allow-all implementations only in explicit test or local-development composition, and a production-capable host must refuse to start with one. This needs no G-5 input. Land it no later than the real validator (8.8-P1), so no deployed host runs deny-all writes, and before the writer cutover. DW-63 stays behavior-preserving.
removal_condition: Both Allowing registrations exist only in explicit test and local-development composition, and a test shows that a production-capable host refuses to start when either is registered.
gate: no later than the real EventStore-authorization validator (8.8-P1); 7-17-cut-over-project-writes-to-the-sdk-writer
status: done 2026-12-04
resolution: Projects de3336ba6b554122430add19caed2e5dbb8df5b8 confines both allow-all implementations to explicit Development catalog composition. Production-capable startup rejects either registration, with activation tests covering the guard.

### DW-99: Publish an EventStore release that carries IDomainQueryResponsePolicy, select it in Builds, then advance the Projects Builds gitlink.

status: done 2026-11-25
origin: Architecture Spine 2026-11-25 update, finding H1 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: DW-63 acceptance
archived: 2026-12-03

### DW-100: Bind each v1 request to exactly one Tenant instead of the first Tenant claim.

status: done 2026-11-28
origin: Architecture Spine 2026-11-25 update, finding H8 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: 7-1-activate-a-project-with-exactly-one-authorized-folder
archived: 2026-12-03

### DW-101: Run Dapr runtime 1.19.2 in G-6 and CI.

status: done 2026-12-03
origin: Architecture Spine 2026-11-25 update, finding H11 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: Story 7.1 claim-race proof; 7-17-cut-over-project-writes-to-the-sdk-writer
archived: 2026-12-03

### DW-102: Remove the preview audit and task-status Contracts decorations and enforce the AD-29 inventory with a reflection test.

origin: Architecture Spine 2026-11-25 update, finding H15 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects Contracts owner
location: src/Hexalith.Projects.Contracts/Queries/GetProjectAuditQuery.cs:10; src/Hexalith.Projects.Contracts/Queries/GetProjectTaskStatusQuery.cs:6 (decorated in 95f2984c)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: AD-29: decoration is enrollment. In every Projects.Contracts version the set of [HexalithQuery] and [HexalithCommand] types equals the approved AD-29 inventory, and a Projects-owned reflection test fails the build on any difference. The audit and task-status queries are preview operations, decorated before Story 8.1 is approved, so McpCli would discover them on the next publication. Re-adding them needs an AD-29 inventory amendment and G-3 evidence. The Gateway remains the only runtime authorization.
removal_condition: Both decorations are removed, and a reflection test that compares the decorated types with the approved inventory fails the build on any difference.
gate: next Projects.Contracts publication (DW-82)
status: done 2026-12-04
resolution: Projects 53d49ef11be3cedd2b5fd1b18a77d654ac443c13 leaves audit and task status undecorated and verifies the exact four AD-29 query decorations and zero command decorations in ProjectMcpCliDecorationTests. This does not close DW-82 publication acceptance.

### DW-103: Import v1 idempotency keys at the writer cutover.

origin: Architecture Spine 2026-11-25 update, finding M7 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: AD-17 cutover inventory owner (Story 7.17)
location: retained v1 create and proposal-confirmation idempotency (aggregate fingerprints; src/Hexalith.Projects.Server/Proposals/InMemoryProjectProposalConfirmationIdempotencyLedger.cs); platform admission records
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: AD-5: the platform admission record is the only equivalence authority, and aggregate fingerprints are defence in depth. Nothing carries v1 keys across the cutover, so a v1 retry after it could admit duplicate work. At the cutover, every v1 idempotency key seen in the previous 30 days is imported as an AD-5 record resolving to its original outcome, or fenced to the AD-19 nondisclosing 409. The caller-projectId rule follows AD-18.
removal_condition: The cutover record shows every v1 key from the prior 30 days imported or fenced, and a test replays a pre-cutover key after the cutover and receives either the original outcome or the nondisclosing 409.
gate: 7-17-cut-over-project-writes-to-the-sdk-writer
status: open

### DW-104: Code the AD-19 invalid-input exception as a four-type allow-list.

origin: Architecture Spine 2026-11-25 update, finding M11 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: DW-63 owner (Projects Server)
location: src/Hexalith.Projects.Server/Queries/ProjectsQueryResponsePolicy.cs
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: AD-19 keeps the safe 404 for invalid input on exactly GetProjectContext, GetConversationStartSetup, ExplainContextSelection and ResolveProjectChatBotAuthority for the life of v1, and every other registered Projects query type uses the AD-19 mapping (400). The policy is coded as a deny-list of six types, so a new query type gets one behavior or the other without review.
removal_condition: The policy names the four types as an allow-list, and a test enumerates every registered IDomainQueryHandler query type and asserts the mapping each receives.
gate: before the first new Projects query type
status: done 2026-12-04
resolution: Projects 53d49ef11be3cedd2b5fd1b18a77d654ac443c13 implements the exact four-type allow-list. ProjectsRuntimeCatalogTests enumerates the installed IDomainQueryHandler services and checks invalid-envelope and invalid-cursor mappings plus safe denial.

### DW-105: Reconcile the Builds Module CLI pin and pin hexalith-evidence.

origin: Architecture Spine 2026-11-25 update, finding M25 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects build-tooling owner
location: Directory.Packages.props:6 (HexalithBuildsModuleCliVersion 6.4.2); .config/dotnet-tools.json (no hexalith-evidence entry)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: Module.Cli and Evidence.Cli versions must match the pinned Builds release or the published version Builds selects, CI builds Module.Cli from the gitlink, and hexalith-evidence must be pinned before any AD-30 row is recorded as validated. Module.Cli is pinned at 6.4.2 while 6.8.2 is published, and `dotnet tool run hexalith-evidence validate` exits 1 because the tool is absent from the manifest.
removal_condition: The Module.Cli pin matches the Builds selection or its reason is recorded, hexalith-evidence is pinned in .config/dotnet-tools.json, and the prescribed validate command runs from the Projects root.
gate: AD-30 evidence rows (Epic 8 release)
status: done 2026-12-04
resolution: Projects 06116c4f71310db8757158b4726ce6e61013f653 introduced the Evidence CLI pin and the current manifest and Module CLI property select the accepted 6.12.1 pair. Tool restore and Evidence validation of the Builds positive fixture passed. The validator runs against the Projects matrix and returns seven existing HXE108 diagnostics (exit 6). No AD-30 evidence acceptance is claimed.

### DW-106: Bump the FrontComposer CLI tool to the 6.1.0 package line.

origin: Architecture Spine 2026-11-25 update, finding L5 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Projects tooling owner
location: .config/dotnet-tools.json (hexalith.frontcomposer.cli 6.0.1)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: The FrontComposer CLI tool is pinned at 6.0.1 while the FrontComposer packages are 6.1.0 (tool 6.1.0 was published on 2026-11-23). Until it is bumped, 6.0.1 output is not evidence for 6.1.0 descriptors.
removal_condition: The tool manifest pins the FrontComposer CLI version that matches the selected packages.
gate: none
status: done 2026-12-04
resolution: Superseded by the matching FrontComposer CLI and selected package cohort at 6.4.0, advanced in Projects 5803d2a9e65cb90b6eab1a1edf5d6e7946ed2a6a. Returning to 6.1.0 would downgrade the current tool selection.

### DW-107: Add v1 proposal-ledger orphans to the AD-17 partial-record inventory with a repair disposition.

origin: Architecture Spine 2026-11-25 update, finding L6 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: AD-17 cutover inventory owner; the repair task belongs to Story 7.15
location: src/Hexalith.Projects.Server/Proposals/InMemoryProjectProposalConfirmationIdempotencyLedger.cs; src/Hexalith.Projects.Server/Queries/ProposeNewProjectEndpoint.cs
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: The per-replica v1 proposal-confirmation ledger can leave orphans: a Project without membership of its initiating Conversation, or a duplicate Project. AD-17 lists them as partial records, each of which needs an idempotent repair task with durable receipts, status recovery and a terminal disposition before the writer cutover. Reviewer status PLAUSIBLE.
removal_condition: The Story 7.15 inventory detects both orphan shapes, each has a repair task with a terminal disposition, and the Story 7.17 cutover inventory lists them.
gate: 7-17-cut-over-project-writes-to-the-sdk-writer
status: open

### DW-108: Assert a single keyed projects processor and replay, and refuse startup on more than one.

origin: Architecture Spine 2026-11-25 update, finding L7 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: Writer cutover owner (Story 7.17)
location: src/Hexalith.Projects.Server/ProjectsServerServiceCollectionExtensions.cs:173-175 (keyed IDomainProcessor registration)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: AD-17: a host build registers exactly one keyed processor per Projects aggregate type, each with its matching replay, and a production-capable host refuses to start with more than one keyed processor per domain. GetRequiredKeyedService returns the last registration, so a second registration, such as the SDK aggregate discovered in Hexalith.Projects, would silently become the writer. No test asserts this today.
removal_condition: A test asserts that GetKeyedServices<IDomainProcessor>("projects") and the matching replay are each single and refer to the same writer, and a production-capable host fails startup when a second keyed processor is registered for a domain.
gate: 7-17-cut-over-project-writes-to-the-sdk-writer
status: done 2026-12-04
resolution: Projects c884ee73ce5960e5ee28272ca0ef45a961ed65c8 and ca6a3f12f9678aeebde100e01d6b5c9bfe2585b6 enforce one keyed Projects writer and matching replay. Startup tests cover competing keyed sync processors, exact and wildcard async fallback, and duplicate replay.

### DW-109: Name one route-catalog authority and the check that binds the other.

status: done 2026-12-03
origin: Architecture Spine 2026-11-25 update, finding L8 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: none
archived: 2026-12-03

### DW-110: Move the extra types out of the multi-type Server files.

status: done 2026-12-03
origin: Architecture Spine 2026-11-25 update, finding L9 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: none
archived: 2026-12-03

### DW-111: Replace the raw bound-stream signing key with platform-issued signing material.

origin: Architecture Spine 2026-11-25 update, finding L10 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
owner: G-5 owner with the Projects Server owner
location: src/Hexalith.Projects.Server/Authorization/ProjectChatBotAuthorityGateway.cs:74-85 (Authentication:BoundStreamRead:PrivateKey)
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
reason: The gateway imports a raw PKCS#8 RSA private key from configuration. AD-28 and G-5 require platform-issued signing material, such as a key handle or a remote signer, and Projects owns no private keys (NFR-2).
removal_condition: The gateway signs through platform-issued signing material, and no Projects configuration carries a private key.
gate: Epic 8 release
status: open

### DW-112: Return the safe 404 from ResolveProjectChatBotAuthority unless the delegated actor has current Folder read.

status: done 2026-12-03
origin: Architecture Spine 2026-11-25 update, finding H2 (architecture/architecture-projects-2026-07-15/.memlog.md); routed by sprint-change-proposal-2026-11-25-spine-upstream-sync.md
source_spec: _bmad-output/planning-artifacts/sprint-change-proposal-2026-11-25-spine-upstream-sync.md
gate: Epic 8 release
archived: 2026-12-03

### DW-113: Qualify scoped Chatbot authority for the Epic 8 release.

origin: 2026-11-25 implementation-readiness report, FR-26 acceptance coverage
owner: Projects owner, with the 8.8-P1 Test Architect accepting the evidence
location: Projects grant/revoke admission, delegated-operation authorization and Folder-derived permitted-set reads
source_spec: _bmad-output/planning-artifacts/epics.md#story-88-integrate-authenticated-isolation-privacy-parity-and-accessibility-evidence
reason: Story 7.17 compares SDK writer behavior with the existing grant and revoke commands. FR-26 also needs authenticated evidence of owner-only admission, exact grant scope and lifetime, current Folder authority and an unchanged permitted set.
removal_condition: The 8.8-P1 release security package passes the DW-113 cases in Story 8.8 at an immutable revision. The safe-404 cases close under DW-112.
gate: Epic 8 release (8.8-P1 release security evidence)
status: open

### DW-114: Run the ordinary local topology with owner catalog custody and a bound workload issuer.

status: done 2026-11-28
origin: spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md step-03 task audit (2026-11-25), human decision "close on its ACs"
source_spec: _bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md
gate: DW-63 owner acceptance
archived: 2026-12-03

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-bmad-config-merge-atomicity.md`
  summary: Allowlist live `answers.core` keys the same way legacy import allowlists `_CORE_KEYS`.
  evidence: `merge_config` still writes every non-user core answer onto the shared root, so a crafted answers file can overwrite another module section. This is preserved vendor success behavior, not an atomicity regression.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-bmad-integrity-items.md; Live answers are validated against the established core key set before publication, and shared-core merging also filters that set. Across all nine script copies, unknown/module-shaped keys return exit 1 with byte/mode preservation of both outputs and legacy inputs.

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-bmad-config-merge-atomicity.md`
  summary: Reconcile help-CSV `HEADER` (`after`/`before`) with production `preceded-by`/`followed-by` columns.
  evidence: `render_csv` keeps the target header and appends source rows, so a real asset merge can produce mixed column shapes. The vendor document shape was preserved by this story.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-bmad-integrity-items.md; All nine help merger copies normalize legacy aliases to the production header, align reordered rows by column name before identity/filtering, and reject missing, duplicate, alias-colliding, unknown or malformed schemas before publication and cleanup. The blocking merge suite covers both schema generations and preservation controls.

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-bmad-config-merge-atomicity.md`
  summary: Copy root `user_name` / `communication_language` into `config.user.yaml` when they are stripped from `config.yaml`.
  evidence: `extract_user_settings` only reads answers, so an existing shared file can lose those values on a successful pair publish. Same vendor behavior as before this story.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-bmad-integrity-items.md; Existing shared root/nested core user preferences migrate through coordinated pair publication. Explicit answers override existing user config, which overrides legacy/shared fallbacks; unrelated user settings survive. All nine copies have absent/existing-user, explicit-answer and failed-user-publication rollback controls.

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-ci-cd-2.md`
  summary: Harden manual release publication and exact GitHub/NuGet post-publication verification.
  evidence: Split at human request because release planning, frozen/no-op routing, duplicate preflight, strict publication, and public verification are independently shippable after package-only CI and candidate validation; exact-green-source gating keeps release blocked meanwhile.
  status: done 2026-11-24
  resolution: The manual release runbook uses verify-release-publication.py to bind the successful release attempt, publication timestamp, and GitHub tag to the source SHA, validate both five-package inventories, compare payload entries, and verify NuGet signatures before emitting a receipt. Ten hermetic release checks pass.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-fix-ci-cd-2.md`
  summary: Narrow the BMad spec and sprint-planning persistent-context overrides to the Projects root context file.
  evidence: The current `**/project-context.md` glob also matches eight sibling contexts under `references/`, which can inject contradictory planning facts; review policy defers fixes to agent-context configuration.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-bmad-integrity-items.md; Both overrides now select only file:{project-root}/_bmad-output/project-context.md. A real renderer fixture uses each checked-in override with synthetic root and sibling contexts and proves that only the root context is selected.

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-ci-cd-run-release-verify-nuget-publication.md`
  summary: Make the Folders generated redaction contract distinguish an omitted member from the explicit `Not_redacted` value in source-reference builds.
  evidence: Both the current source client and official `Hexalith.Folders.Client` `1.0.0` package generate a non-nullable enum whose zero value is `Not_redacted`, so omitted JSON defaults to an accepted value and presence cannot be recovered after deserialization. An explicit `redacted` wire value fails generated-client deserialization and the Projects adapter denies it; the remaining omission ambiguity requires an owning Folders contract change.
  status: done 2026-11-24
  resolution: The pinned Folders generated DTO requires explicit redaction. Added HTTP-driven Projects client controls for an otherwise valid item with absent and null redaction. Both are unavailable, while the explicit not_redacted control remains accepted. All 36 adapter cases pass in Release.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-migrate-nuget-trusted-publishing.md`
  summary: Audit the pre-existing EventStore, Folders, and FrontComposer gitlink update and repair the Folders source-reference Debug compile break.
  evidence: Baseline commit `ffa922d0f7a278da3bb02ee09769564df02d5f01` advanced all three gitlinks before this implementation began; the current Folders client exposes a four-argument cancellation overload while `FoldersProjectFolderDirectory` still calls it with five arguments, producing CS1501 in source-reference Debug builds.
  status: done 2026-11-24
  resolution: Audited the three gitlink changes in ffa922d0f7a278da3bb02ee09769564df02d5f01 independently from the current direct pins. The earlier Projects permissions-client repair 10aba2537c097b6d60906f279775a533f2a72f3a removed the split task-ID call. The current mapped source Server.Tests build compiled the generated Folders caller with zero warnings/errors and all 47 ProjectFolderDirectoryTests cases passed.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-3-retrieve-assembled-project-context-through-supported-read-models.md`
  summary: Hermetically execute the release exact-green-source preflight across its accepted and rejected source states.
  evidence: The release workflow has source-text checks but no execution coverage for a green SHA, stale main, malformed API data, or missing successful push CI; this is a real release-verification gap unrelated to Story 6.3.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-verification-items.md; The real workflow shell now has green and stale-main controls plus isolated run SHA, branch, event, completion, conclusion, missing/malformed API data, wrong dispatch ref and API-failure cases.

## Deferred from: code review of spec-6-3-retrieve-assembled-project-context-through-supported-read-models.md (2026-09-20)

- Folders file-reference linking now sends `PathPolicyClass.Metadata_only` instead of `tenant_sensitive_document`. This is maybe-false: production harm exists only if Folders treats `Metadata_only` as a weaker ACL class than the previous value. Settle it against the Folders path-policy contract before keeping or reverting `src/Hexalith.Projects.Server/Folders/FoldersProjectFileReferenceDirectory.cs:62`.
  status: done 2026-11-24
  resolution: Passed five mapped Debug HTTP-adapter and owner classifier cases. The exact metadata_only request preserves the owner classifications for allowed, excluded, restricted, metadata-only, and outside-allowlist paths. The adapter continues to deny the owner 404. The Folders contract defines the owner policy as authoritative.
- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-3-retrieve-assembled-project-context-through-supported-read-models.md`
  summary: Require an all-absent package inventory before unrelated NuGet `--skip-duplicate` release publication.
  evidence: The release workflow can invoke Semantic Release while its NuGet command tolerates duplicate packages, so a partially occupied version can yield a mixed or incomplete public release; this release-hardening defect predates Story 6.3.
  status: done 2026-11-24
  resolution: Semantic Release checks all five manifest package IDs in the NuGet flat-container index before tagging and again before upload and fails on an occupied coordinate or an invalid observation. The upload no longer tolerates duplicates. Four preflight fixture groups pass.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-minimal-acceptance-gate.md`
  summary: Document all companion-path and workspace-root arguments required to validate an atomic P1R candidate set in the repository agent context.
  evidence: The current `_bmad-output/project-context.md` candidate command names only `--sprint-status`, while accepted closure spans sprint status, deferred work, the P0 artifact, and the acceptance record under a candidate workspace root; review policy defers agent-context edits.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-verification-items.md; The project context names all four candidate arguments and the fixed workspace-relative acceptance-record path; the documented explicit command passes the real production-authority validator without changing index or acceptance state.
- source_spec: `references/Hexalith.Builds/_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md`
  summary: Add a CI job that runs the G-4 live composition lane (HEXALITH_G4_LIVE=1) with Docker and a verified Dapr 1.18.0/1.18.2 home.
  evidence: No workflow sets HEXALITH_G4_LIVE or HEXALITH_DAPR_HOME; ci.yml runs the IntegrationTests project where every live test reports skipped (Stage 3 review R15).
  status: resolved
  resolution: Superseded by the current hosted G-6 runtime qualification and the separate managed AppHost E2E lane. DW-101 records the qualifying Dapr 1.19.2 evidence. No pass is claimed for the original Dapr 1.18 lane.
- source_spec: `references/Hexalith.Builds/_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md`
  summary: Make runner cleanup proof cross-platform (process enumeration beyond /proc, graceful AppHost stop on Windows).
  evidence: CompositionRunResourceScanner.FindProcesses returns [] off Linux and DownAsync sends no graceful stop on Windows (Stage 3 review R16).
  status: done 2026-12-03
  resolution: Builds 7461fb05ad170375fc0df66e6a39a4d2432e6247 and successor code use exact tagged process discovery on Windows and macOS, return unverified when discovery is incomplete, and send a bounded stdin stop to the owned AppHost on Windows as well as Linux.
- source_spec: `references/Hexalith.Builds/_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md`
  summary: Surface AppHost-side failures (cutover fault, blocked stdin listener, unbounded readiness probes) as fast, specific diagnostics instead of a generic HXR021 timeout.
  evidence: AppHostRunner/StopSignal/RunReadiness/WriterProtocolCutover loop or block without per-probe bounds; outcome stays fail-closed (Stage 3 review R17).
  status: done 2026-12-03
  resolution: Builds 643c640567e74989c141aa0482c7ee82552a8f00 and b7a9c9ec9f57e098b408d3b940929ef4b160985b added startup-task and probe deadlines, specific readiness and cutover reporting, and blocked-stdin controls.
- source_spec: `references/Hexalith.Builds/_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md`
  summary: Verify RunTopology endpoint handling for consumer module projects whose launch profiles expose only https (unverified, would be medium).
  evidence: Settle by composing a module whose launchSettings declares only an https endpoint and checking RunEndpoints.TryGet (Stage 3 review R18).
  status: done 2026-11-24
  resolution: Executed the actual Builds bf8a28b4bbcec619e8d9764d335f786f2bafb69e RunTopology.Compose and RunEndpoints.TryGet in an isolated Aspire 17 model. An HTTPS-only launch profile acquired a separate direct HTTP endpoint at the reserved port. TryGet was null before synthetic allocation and returned the allocated HTTP URL afterward. No AppHost process was started.
- source_spec: `references/Hexalith.Builds/_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md`
  summary: Replace the stale "candidate" XML doc wording on SupportedPlatformPins.EventStoreVersion at the next G-6 re-seal.
  evidence: The file is G-6-bound source state; editing it now would invalidate the accepted packet (Stage 3 review R19).
  status: done 2026-12-03
  resolution: Builds 00d91d526ec54c0269a9abdfff7c9c8a5f7f80da changed the documentation to describe the frozen v1 EventStore package pin and distinguish it from the current catalog.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Fix the Folders malformed-success tests so they reach the changed fallback under the published `Hexalith.Folders.Client` 1.0.0; `ValidateLink_MalformedSuccess_IsUnavailable` currently fails in CI package mode.
  evidence: Commit `6bc5155` (not P1R); under `CI=true` a 200 `{}` body deserializes and `Evaluate` returns Denied, while the folder test passes through `ValidateLifecycle` instead of `MapFoldersStatus` (review VG-01/BH-28/EC-20).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-boundary-checks.md; The current catalog uses Folders.Client 1.3.0. Added invalid-JSON bodies that reach generated-client status-200 exception mapping, retained incomplete-body evidence controls, and verified metadata, lifecycle and permission responses in Debug/source and Release/package modes (81 cases each). The original 1.0.0 diagnosis is retained as history; no pin was changed.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Restrict the Folders `MapFoldersStatus` Unavailable fallback to unexpected 2xx and restore a deliberate fail-closed default for unlisted 3xx/4xx statuses.
  evidence: Commit `6bc5155` changed `_ => Denied` to `_ => Unavailable` in both adapters, so 405/410/412/429 and folder-side 413/422 become retryable (review BH-27/EC-08/EC-09/VG-07).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-boundary-checks.md; Both adapters now limit the unexpected-success Unavailable mapping to 2xx and use Denied for otherwise unlisted failures. HTTP-driven tests cover both adapters and both Folder hops, including 201/204/206/299, redirects, 405/418/429/499 and server failures; existing explicit status mappings remain intact.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Stop the accepted-only G-6 step from masking the FrontComposer inspect and OpenAPI fingerprint gates and the scheduled E2E lane in Projects CI.
  evidence: `project-gates` runs the G-6 validator first and it exits 1 while the packet is pending (already true for the historical packet at baseline), so later gates never run (review BH-19/EC-04/VG-06).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-verification-items.md; The independent CI layout is retained. Real PowerShell gate fixtures reject an inserted accepted-only check, coupled G-6 dependencies on project/E2E lanes and reversal of G-6 independence. Explicit dependency guards prevent regression.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Record approval provenance for the 2026-09-27 "Approved McpCli course correction" notes in the Spine, PRD, and epics, and reconcile Spine line 342 with AD-29 (unverified, would be medium).
  evidence: Commit `b42beb3` added the notes but no `sprint-change-proposal-2026-09-27*` exists; settle by locating the approval record and comparing AD-29 with line 342 (review BH-29/EC-24).
  status: resolved
  resolution: 2026-11-15; sprint-change-proposal-2026-11-15-schedule-stories-6-8-and-6-6.md; §E9 records the approval of record (the PRD, Spine and epics notes now read "drafted 2026-09-27; approved 2026-11-15"), and §E5 reconciles Spine :375 (formerly :342) with AD-29 through the amended AD-33 archive/restore row and MCP footnote.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Confirm whether `prepare-oq8-v5-candidate.py` reports `workingTreeDirty=false` while reading ROOT selector inputs from a dirty worktree (unverified, would be medium).
  evidence: Story 4.15 helper change swept into EventStore `1cc6b44b`; settle by running with `--for-v5-activation` against a dirty selector and inspecting the output (review EC-18).
  status: resolved
  resolution: Historical-only. EventStore 6a0b6441f6d78a3007678a1d0ec336e9cb8ff961 retired the old OQ8 tooling. The preparation entry point is absent from the current tree and no longer selects the active qualification. The original dirty-worktree hypothesis was not adjudicated.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Add a Conversations check that the AppHost restores the catalog-pinned `CommunityToolkit.Aspire.Hosting.Dapr` version.
  evidence: Removing the direct reference added in Conversations `62ddb9e` falls back to `.757` with no failing test (review VG-03).
  status: done 2026-11-24
  resolution: The local and CI G-6 audits require the Conversations AppHost restored graph to contain exactly the approved Toolkit version. The policy fixtures cover the approved version, retired fallback, and missing package with project-specific diagnostics.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Bind the G-6 limitation files (source closure, AppHost builds, Toolkit resolution, pin audit, control-plane restoration) into the packet hash.
  evidence: The validator's fixed `EXPECTED_ARTIFACT_KINDS` leaves them unbound, so owner acceptance of a packet hash does not cover them (review R2-BH-01).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-g6-contract-closures.md; Superseded by the existing v2 packet contract: source-state, consumer-audit, apphost-outcomes, resolved-packages, limitations and cleanup artifacts are individually hash-bound; the bound baseline contains pinAudit. New root regression controls reject omitted bindings and changed bytes. Original v1 rules and historical packet bytes remain unchanged; no current qualification is granted.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Let the G-6 command contract record a real managed restart smoke instead of requiring the credential preflight to exit 1.
  evidence: `REQUIRED_COMMAND_EXIT_CODES` forces exit 1, so the 2026-09-29 run unset `TEST_USER_PASSWORD` to comply (review R2-BH-03b).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-g6-contract-closures.md; Superseded by the existing v2 command contract: the real PostgreSQL two-sidecar stop/restart qualifier must succeed; the old credential preflight is not mandatory. Root controls admit its optional successful record and reject its failure, and reject missing/failed real qualifier records. This verifies contract behavior only; no live smoke or new qualification is claimed.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Record EventStore container image digests, per-platform manifests and signatures in the P1R package evidence.
  evidence: Neither the 3.108.1 nor the 3.109.0 evidence verifies `registry.hexalith.com/eventstore` images (review R2-BH-05).
  status: resolved
  resolution: Superseded for active P1R by the exact EventStore 3.110.0 and Builds 4.29.1 acceptance, and the later selected tuple. The historical 3.108.1/3.109.0 packets remain unchanged and do not claim image provenance.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Extend G-6 catalog and pin audit to Dapr actor/AspNetCore packages, `Aspire.Hosting` and `HexalithEventStoreVersion`.
  evidence: Only `Dapr.Client`/`Dapr.Workflow` and four other packages are checked; the P1R coordinate itself can drift unnoticed (review R2-BH-09).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-g6-contract-closures.md; The existing v2 controlled-family inventory covers Dapr.*, Aspire.Hosting* and Hexalith.EventStore*, resolving the EventStore catalog property against the selected baseline coordinate. Independent temporary catalog/project controls now exercise the requested families and reject drift in each. No package pin or Builds source changed.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Align or explicitly exempt the Projects `release.yml` Builds execution SHA from the root Builds gitlink.
  evidence: `release.yml` runs Builds `a07078ad…` while the gitlink and G-6 bindings use another revision (review R2-BH-11/R2-EC-04).
  status: done 2026-11-24
  resolution: The NuGet Trusted Publishing runbook explicitly exempts the separately checked release execution SHA from equality with the dependency gitlink. It records the exact observed coordinates and their independent validation.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Add a release containment rule for Projects `main` while it builds against an unaccepted EventStore tuple, and name the rollback pin target.
  evidence: Package builds consume EventStore 3.109.0 while the accepted P1R tuple is 3.106.0; semantic-release could publish from that state (review R2-BH-12).
  status: resolved
  resolution: The specific 3.109.0 versus 3.106.0 pin mismatch was superseded by the four-role 3.110.0 acceptance and its recorded rollback target in spec-6-1-p1r-current-baseline-acceptance.md. This says nothing about the publishability of a later checkout.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Refresh the Story 6.1 draft spec's Design Notes, which still call 3.108.1 the current Builds baseline.
  evidence: `spec-6-1-list-and-open-projects-through-supported-authenticated-paths-2.md` Design Notes predate the 3.109.0 retarget (review R2-EC-17).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-planning-consistency-items.md; Reconciled prior fix: the -2 spec is already superseded and no longer contains the reported 3.108.1 claim. Added a dated Design Notes clarification linking its successor, fixed 3.110.0 acceptance and current owner packet while preserving the September 30 historical paragraph and blocked Story 6.1.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Archive the EventStore 3.109.0 release bypass log excerpts, failing tag-CI test output, and `release-evidence-36238526310-1` `publication-identity.json` before GitHub retention expires (about 2026-12-25).
  evidence: The bypass and release-time Builds claims are only replayable from Actions logs and artifacts (review R3-BH-07).
  status: open
  triage: The historical artifact and job log were previously unavailable (HTTP 404 and 410 in spec-next-ten-deferred-work-items.md). Keep this open for exact owner archive recovery, not for current P1R gating.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Decide whether the 14-package `verify_public_packages.py` replay runs automatically before the P1R decision.
  evidence: No CI caller exists; the lightweight evidence job lacks `dotnet nuget verify` and the archive downloads (review R3-BH-08/R3-VG-04).
  status: resolved
  resolution: The current P1R CI job replays the selected tuple. CI explicitly retains the 3.109.0 checks for manual historical execution. The retired 14-package replay is not a gate for the selected tuple.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Let the G-6 command contract accept a clean package-exception inventory and check the reason for any required exit-1 preflight.
  evidence: `REQUIRED_COMMAND_EXIT_CODES` requires the inventory to exit 1, so fixing its 14 drifts would invalidate a packet (review R3-BH-10).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-g6-contract-closures.md; Superseded by the existing v2 all-success command contract: the old failing inventory/preflight requirement is absent. Root controls admit a clean optional inventory and reject exit 1; no tolerated exit-1 preflight remains that would require a reason. Original v1 historical validation stays immutable.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Compile the APIs changed in 3.109.0 (`CommandStatusQueryResponse.EventCount`/`TenantId`, `Contracts.Effects`, `IAggregateActor.ProcessTrustedEffectAsync`) in the EventStore P1R consumer smoke.
  evidence: The consumer compiles only types unchanged since 3.106.0 (review R3-BH-17).
  status: resolved
  resolution: Superseded by selection of the later EventStore 3.110.0 acceptance tuple. Keep the 3.109.0 consumer smoke as historical evidence of only the APIs it actually compiled.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Record the test-binary source commit in the EventStore OQ8 capture artifacts, and state when `shippedReleaseEntryAssemblies` means checkout-built rather than published binaries.
  evidence: The hash-bound `eventstore/observations.json` omits the source commit, so the bound packet alone can be misread as evidence for the published release (review R4-BH-09).
  status: resolved
  resolution: 2026-11-23. The detached capture record binds the September packet, command log and observations to the checkout-built tests. The archive regression checks their hashes and source revision. [Capture record](qualification-evidence/g-6-runtime-toolchain-20260929/eventstore/test-binary-provenance.json) [Verification](spec-five-deferred-qualification-provenance.md)
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Require a named G-6 decision record (reviewed hash, allowlisted approver, owner roles, date on or after capture) whenever the packet status is `accepted`, and define its `sprint-status.yaml` keys and follow-up fields.
  evidence: A bare status flip turns both G-6 jobs green today; the validator has never checked a decision record (review R5-BH-01/02, R5-EC-10).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-g6-contract-closures.md; The existing v2 accepted-only validator requires a named allowed accept decision, reviewed pending-packet hash, capture-ordered timestamp, committed closure and usability; packet approval binds baseline owner roles. Root negative controls verify decision and role tampering. The topology runbook defines current_candidate_*, current_accepted_* and current_checkout_* index scopes and supersedes the historical status-flip-only note. Active compact execution qualification is separate. No sprint state, decision or acceptance changed.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Audit and bind the Builds `Github/dapr-init/action.yml` defaults, whose runtime falls back to 1.18.0 when callers omit `runtime-version`.
  evidence: The action is outside the 2026-09-29 `pinAudit` and source-state (review R5-BH-05).
  status: done 2026-11-24
  resolution: The active Projects G-6 policy binds the direct Builds action to its material fingerprint. The topology runbook records its current input precedence and defaults alongside the explicit CI tuple. Tests prove changed and missing action bytes invalidate the material observation; historical packets are preserved.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: Make the Builds execution-SHA check follow nested Builds action refs, or narrow its message to direct `ci.yml` references.
  evidence: `domain-ci.yml` pins `dapr-init@410bd595…`, which is neither the gitlink nor bound; latent while byte-identical (review R5-BH-06).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; The historical candidate gate, PowerShell gate and CI wrapper now explicitly limit their Builds execution-SHA diagnostics to direct workflow references; a mismatched direct immutable SHA is rejected by the executable fixture. No transitive identity claim is made.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: At the next G-6 recapture, tighten `test_g6_packet_references.py` (exact replaced-hash and gitlink matches, fixtures, an accepted-status case) and add expected-repository-set and argument assertions to the G-6 gate tests.
  evidence: These packet-bound files accept loose matches and never exercise the accepted branch (review R5-BH-09/11, R5-VG-02).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-boundary-checks.md; The preceding verification spec supplied exact archived hashes, repository rows, accepted-state and mutation fixtures. This change completes the remaining repository-set and argv obligations: gate fixtures assert exact workspace/baseline/packet/mode arguments, and binding checks reject omitted, extra, duplicate or malformed repository identities against the root index. Historical evidence is unchanged; archived reference tests pass.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md`
  summary: At the next G-6 recapture, build the Builds self-test catalog fixture from a test-owned package table and add a drift control per catalog package.
  evidence: Removing entries from `CATALOG_TUPLE_FIELDS` leaves the self-test green and lets a `daprDotnetPackages` 1.18.8 baseline validate (review R5-VG-01).
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-tooling-safety-items.md; Added an independent six-package table in the root blocking G-6 contract suite. The actual historical baseline validator accepts each of three retained v1 baseline fixtures and rejects every individually drifted coordinate (18 controls), with restored positive validation after each case. The table never reads CATALOG_TUPLE_FIELDS, so removing a validator mapping fails CI. Historical Builds self-test/validator/evidence bytes and current qualification acceptance remain unchanged; this supplies independent coverage without re-sealing retained packets.
- source_spec: `_bmad-output/implementation-artifacts/spec-update-eventstore-package-version.md`
  summary: The Builds package audit still has a duplicate xunit consumer, so an incremental refresh of one family fails closed.
  evidence: `package-version-audit.json` lists `P0Fixture.NativeTests.VsTest.csproj` twice under family `xunit` (6 rows, 5 unique). `audit-central-package-versions.ps1 -Family hexalith-eventstore` stopped on that prior-family check. This pin used a complete refresh instead. The duplicate predates the EventStore `3.110.0` pin.
  status: done 2026-12-03
  resolution: Builds af20682ac8fc420068a731ecb87cff84727a3d53 distinguishes the representative package relations, deduplicates consumer identities for validation and exercises an incremental EventStore-family refresh.
- source_spec: `_bmad-output/implementation-artifacts/spec-update-eventstore-package-version.md`
  summary: Projects package validation still fails because ServiceDefaults packs OpenTelemetry 1.19.1 while `tools/release-packages.json` says 1.19.0.
  evidence: `python3 scripts/pack-release-packages.py ./nupkgs 0.0.0-ci-test` and `scripts/validate-nuget-packages.py` exit 1 with `wrong_versions` for `OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, and `OpenTelemetry.Extensions.Hosting`. The four `Hexalith.EventStore.Contracts` nuspecs are `3.110.0`. The OpenTelemetry mismatch was already in the catalog.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-boundary-checks.md; The current catalog and manifest already agree on OpenTelemetry 1.20.0. A freshly packed Debug ServiceDefaults archive passed the real manifest validator for every dependency (with four synthetic sibling archives only to satisfy inventory). Added six independent stale-1.19.0 dependency mutations, all rejected by the existing validator. No dependency version update was required.
- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-3.md`
  summary: Prove shadow equivalence of supported list/open against legacy GET.
  evidence: Split from the Story 6.1 spec because the 2142-token draft mixed the read with its legacy comparison harness. Routing cutover stays in Story 6.7; this slice keeps the equivalence proof.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-supported-read-verification.md; Actual signed legacy list/open GET responses are compared with supported inspected /query pages and opens over identical Project events in SupportedProjectReadHttpTests.Shadow.cs. Common authorized/current metadata, populated setup, update timestamps, Active/Archived filters, ordered page coverage and Folder fields agree with explicit setup/reference-kind normalization; raw supported payloads also match their closed DTOs; persisted read bytes remain unchanged. Existing SupportedProjectShadowTests retain key, watermark, cursor and authority controls. This is local regression evidence, not live owner or cutover acceptance.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-3.md`
  summary: Inspect a quarantined folderless Project on the Tenant-role open path.
  evidence: Split from the Story 6.1 spec because operator inspection of Safe Metadata, the Project name, and any pre-v1 Folder or creation receipt is a separate edge from authorization-filtered list/open. Chatbot still omits these Projects.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-supported-read-verification.md; TenantCanInspectFolderlessHistoryWithoutChangingProjectState covers authorized safe and descriptive inspection of folderless history with and without a retained creation-progress event. Name/description are inspection-gated, Folder evidence remains Unavailable/Pending, historical state and ETag remain unchanged, and only a dedicated inspection audit is added. No repair or activation is inferred.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-4.md`
  summary: Limit Chatbot list and open to Projects whose Folder that actor can currently read.
  evidence: Split from the Story 6.1 spec because Chatbot Folder-read visibility, Unavailable non-current Folder rows, and hiding pre-activation work are a separate disclosure goal from the supported Safe Metadata list/open path.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-supported-read-verification.md; Chatbot list/open controls cover current owner denial, archive, stale and unavailable evidence, followed by an authorized owner-read control. Two real delegated Folder client cases bind the same Folder to different original actors and distinguish Allowed from Denied at the controlled owner boundary. Folderless and pending-creation history are omitted before pagination and denied on open. Owner outages make enumeration Unavailable rather than an exhaustive empty list.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-4.md`
  summary: Return the Project name on Tenant-role list and open only when inspection is authorized, and write no FR-21 event.
  evidence: Split from the Story 6.1 spec because inspection-gated name disclosure is a separate goal from the supported Safe Metadata list/open path. Story 8.1 records that inspection.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-supported-read-verification.md; TenantNamesRequireInspectionAndPreservePersistedProjectState exercises both list/open with and without independent inspection permission: safe reads omit names, protected inspection denies, and authorized inspection returns names. Persisted Project/index bytes and ETags are unchanged; key growth is exactly the dedicated metadata-only audit inventory, and equivalent retry adds no key. The executor has no command/event writer dependency; AD-26 inspection audit remains separate from domain mutation history. This fixture measures read-model persistence, not a live event stream.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p3-approve-production-identity-authentication-contract.md`
  summary: Unverified medium concern: determine whether a reachable additional-identity producer can feed unauthenticated authority claims into the pre-existing Projects tenant-context accessor.
  evidence: Resumed Blind B4 found principal-wide accessor reads while the P3 transformer isolates its authenticated identity; the current bearer host produces a single identity. A concrete secondary-identity producer or explicit accessor contract is needed to settle the HTTP-path claim. No platform or accessor policy was changed.
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-conversation-start-safety.md; Established the explicit accessor contract requested by this concern: only the primary authenticated identity supplies Tenant, actor, permissions and callback dual-principal claims, matching the existing claims transformer. Supplementary authenticated and unauthenticated identities cannot fill missing authority or expand it. Accessor and binding regressions cover both forms, missing primary identity fields, canonical precedence, and attempted scope/audience/delegation injection. This is a preventative contract correction; no production additional-identity producer or exploit is claimed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p3-approve-production-identity-authentication-contract.md`
  summary: Unverified medium concern: bind the eventual production deployment graph to managed identity configuration instead of the local AppHost UI fixture credential.
  evidence: Resumed Blind B7 identified the explicitly local E2E credential in the Development AppHost, but no production deployment graph or secret-binding record was available. Inspect the owner-supplied production graph to establish whether that fixture could reach deployment. P3 local verification does not authorize deployment or select an identity provider.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium guard consistency gap: optional current usability flags and accepted revalidation metadata can drift while the minimal acceptance/index guard still passes.
  evidence: Disposable fixtures flipping p1r_current_revalidation.usable_as_prerequisite and both current_candidate_usable fields to true, or changing the optional candidate to 9.0.0, returned (6, 7, 8). The authoritative fixed record/gate remain strict and the actual transition preserves false flags. Add a separate consistency policy that still allows pending future candidates to differ from historical acceptance.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-planning-consistency-items.md; Added optional consistency validation to the real atomic index guard: present P1R/remediation and preserved-pending G-6 usability flags must be literal false; accepted P1R candidate, timestamp and role summaries must match the fixed record. Pending future candidates may differ, optional summaries may be absent, and historical G-6 checkout/accepted usability remains independent. Temporary-workspace regressions cover open and accepted gates, independent flag/value mutations, metadata mismatch and pending/absent positive controls.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium authentication issue: a validly signed raw numeric sub is normalized to a string subject and passes the current callback.
  evidence: The raw-JSON scratch reproduction signed sub=42 with RS256; JsonWebTokenHandler accepted it as string 42 and OnTokenValidated reported no failure. RFC 7519 section 4.1.2 defines a string subject (https://www.rfc-editor.org/rfc/rfc7519#section-4.1.2). Authentication files are concurrent P3 work untouched by P1R; add raw-type rejection and middleware fixtures there.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-authentication-items.md; Verified existing HasStringSubject guard and Production/Staging signed middleware rejection; the fixture now asserts that the signed payload sub is a JSON number, independently of identity aliases. No new authentication policy or production acceptance is claimed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium coverage gap: verify bearer forwarding through the registered outbound gateway pipeline.
  evidence: Both forwarding controls construct EventStoreGatewayTokenForwardingHandler directly, so removal of AddHttpMessageHandler registration in ProjectsServerServiceCollectionExtensions.cs would escape those tests. Exercise the actual registered client in the owner authentication verification.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-authentication-items.md; RegisteredGateway_RealQueryControllerPreservesDualPrincipalClaims now invokes the production-registered IEventStoreGatewayClient from an authenticated HTTP request through the real downstream QueriesController. The destination alone is redirected; the fixture asserts exact forwarded bearer bytes plus actor, Tenant, workload, delegation, scope/scp and audience for all four combinations.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium coverage gap: use a signed tenant-b token against existing tenant-a Project data with authorized controls in both tenants.
  evidence: ProtectedRead_CrossTenantHint_ReturnsSameSafeDenial changes only a hint while its token remains tenant-a. Separate principal-binding controls use constructed principals, leaving the complete JWT-to-tenant read composition without this negative control.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-authentication-items.md; ProtectedRead_SignedForeignTenant_ReturnsSameSafeDenial proves each signed Tenant principal reads its own seeded Project, then compares the foreign existing Project with a nonexistent Project. Production and Staging cover requests without a hint and with a conflicting tenant-a hint; both return identical redacted safe-404 bodies.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium coverage gap: reject a signed middleware token with no expiration.
  evidence: CreateToken always sets Expires; no no-exp middleware fixture was found. RequireExpirationTime currently protects the host, but disabling it would not be detected by the existing expired-token control.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-authentication-items.md; Production/Staging InvalidCredentials controls create signed tokens with automatic timestamp insertion disabled and assert exp is absent. Real authentication returns an empty Bearer 401 and the protected Project read returns safe 404 after a valid-token control.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Unverified medium concern: bind the concurrent no-build Aspire health observation to retained command output and executed AppHost/service binary hashes.
  evidence: The P3 manifest records summary results, source hashes, and test-assembly hashes without the launch/describe streams or AppHost/service hashes. No wrong runtime bytes were demonstrated. Retain those outputs, launch metadata, and matching binary hashes to settle the binding; P1R does not grant runtime qualification.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium CI issue: update or retire the obsolete 3.109.0 P1R candidate replay and its matching CI invariants.
  evidence: test_p1r_candidate_evidence.py documents retirement on changed checkout src or a superseding accepted record. The source had already drifted at the initial 6dededde EventStore gitlink, and P1R now accepts 3.110.0. The old CI job and exact-job invariants remain active; it is historical evidence, not current qualification.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-boundary-checks.md; Routine P1R CI now explicitly runs only SelectedPublishedEvidenceTests and SelectedEvidenceMutationTests (8 passing tests), and no longer fetches v3.109.0. Exact workflow invariants and mutation controls enforce that selection. Historical classes, records and full-module manual invocation remain available; owner acceptance and qualification do not advance.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md`
  summary: Pre-existing medium verification gap: isolate duplicate-sub rejection from conflicting-alias rejection in the signed middleware fixture.
  evidence: The multiple-sub fixture supplies NameIdentifier=actor-a and first sub=actor-b, so choosing the first subject would still reject on the alias rule and pass the fixture. Add multiple subjects with no conflicting alias and assert authentication failure plus safe protected-read denial in the concurrent P3 suite.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-authentication-items.md; Production/Staging InvalidSubjectIdentity controls now include multiple-sub,false, which supplies no name-identifier alias. Real middleware rejects authentication and protected Project reads return safe denial independently of the alias rule.


- source_spec: `_bmad-output/implementation-artifacts/spec-run-all-tests-and-fix-failures.md`
  summary: Low owner-packet documentation drift: append a dated clarification that the Projects P1R CI lane now includes the selected EventStore 3.110.0 replay.
  evidence: `6-1-p1r-current-exact-baseline-candidate.md:40` says the lane still fetches only v3.109.0, while `.github/workflows/ci.yml`, its exact policy fixture, and the 16-test selected replay now include v3.110.0. Preserve the historical owner decision and remaining rollback/runtime limitations; this correction grants no new acceptance.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-planning-consistency-items.md; Reconciled prior correction and subsequent CI selection: added dated reading notes beside the stale claim and earlier combined-replay paragraph. Routine CI fetches v3.110.0 and runs the selected evidence/mutation classes; historical 3.109.0 checks remain manually executable. No runtime/rollback qualification or acceptance changes.

- source_spec: `_bmad-output/implementation-artifacts/spec-run-all-tests-and-fix-failures.md`
  summary: Medium pinned-package parity blocker: qualify a Folders client that implements the current metadata v2 route before changing the dependency pin.
  evidence: The Release Server run against pinned Folders.Client 1.0.0 has 807 passing tests and one failing required v2 metadata-route assertion; its generated client calls v1. The corresponding current Debug/source client passes. The empty-response defect was repaired without changing pins. Log: `/tmp/projects-build-20261002-release-Server-reviewed.Tests.log`; this task's frozen Intent prohibits dependency updates and weakening the assertion.
  status: done 2026-12-03
  resolution: Published Folders.Client 2.0.1 covers the metadata v2 route. The Release adapter regressions and package provenance were reconciled in spec-next-ten-deferred-work-items.md and spec-five-deferred-release-package-checks.md.

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: High G-6 CI readiness blocker: make the CI `g6-current` job able to qualify the approved current tuple.
  evidence: CI run 37106225245 at root e7dc4d876793f6254ce42409c9067bd6516901d4 reported `G6-CURRENT-FAILED` with a clean, approved audit and support 33/33. The local final run at dac6ef2c was `qualified` with validate exit 0. There are two gaps. First, the qualifier failed 0/1 because `Oq8PostgresqlFixture.cs:1625` runs `docker image inspect` on the pinned PostgreSQL digest, which no step pulls onto a fresh runner. Second, the FrontComposer and Parties AppHost source builds fail with NU5118, because packing Hexalith.Commons adds `[workspace]/references/README.md` beside `/README.md`. This is a Hexalith.Commons packing defect, not a GitHub Actions gap. `$(ProjectRoot)/README.md` (`Hexalith.Package.props:32`, with `ProjectRoot` set at `Hexalith.Build.props:24`) resolves to `references/README.md`, and it reproduces in any non-IDE shell. The local runs avoided it only because the inherited `TERM_PROGRAM=vscode` set `IDEBuild=true` (`Props/Environment.Build.props:9`), which makes `IsPackable=false` (`Hexalith.Package.props:20`). The local pre-check therefore never exercised that pack path. Evidence is in `_bmad-output/implementation-artifacts/qualification-evidence/g-6-current-20261003/ci-37106225245-1/`. The owner chose to defer this from the G-6 tuple spec on 2026-10-03. Until it is fixed, `current_checkout_status` stays `failed`.
  status: resolved
  resolution: 2026-10-03; `spec-g-6-ci-readiness.md`; CI [37111866011](https://github.com/Hexalith/Hexalith.Projects/actions/runs/37111866011) at root `387b5af242bc99f48848f3d0265fa3c38575bc03` printed `G6-CURRENT-QUALIFIED`; retained evidence `qualification-evidence/g-6-ci-readiness-20261003/SHA256SUMS`. Exact PostgreSQL pull and Commons/Builds README ownership fixes passed fresh non-IDE local validation and authoritative CI; `current_checkout_status` is now `qualified`.

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: Medium verification gap: build and start the Platform AppHost app model against the approved preview Toolkit and the published EventStore.Aspire 3.110.0 binary.
  evidence: The G-6 runner only compiles `references/Hexalith.Platform/apphost.cs` (`tools/qualification/run_g6_current.py:186-190`). Compiling does not exercise the Toolkit calls made inside the EventStore.Aspire 3.110.0 package IL: `WithDaprSidecar`, `AddDaprComponent`, `DaprSidecarOptions`, and the `SidecarOf` annotation check at `apphost.cs:206-215`. That package was compiled against Toolkit 13.5.1-beta.770. An app-model step changes runner material inputs and requires fresh qualification.
  status: resolved
  resolution: The EventStore.Aspire 3.110.0 preview pair is no longer the selected G-6 tuple. DW-101 records qualification of a later approved runtime and cohort. The requested historical app-model check was not rerun.

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: High release-path blocker: the release G-6 rerun has the same missing pinned-PostgreSQL pull and the same NU5118 packing path as CI `g6-current`.
  evidence: `.github/workflows/release.yml:139` runs `tools/qualification/run_g6_current.py` on a fresh `ubuntu-latest` runner, and no step pulls `postgres@sha256:a02db8…`, which `Oq8PostgresqlFixture.cs:1625` requires via `docker image inspect`. Fix it together with the CI readiness item. When `ci.yml` is touched again, add a comment that names the 2026-10-03 owner decision behind `env -u CI`, so it is neither removed nor copied elsewhere.
  status: resolved
  resolution: 2026-10-03; `spec-g-6-ci-readiness.md`; CI [37111866011](https://github.com/Hexalith/Hexalith.Projects/actions/runs/37111866011) at root `387b5af242bc99f48848f3d0265fa3c38575bc03` printed `G6-CURRENT-QUALIFIED`; retained evidence `qualification-evidence/g-6-ci-readiness-20261003/SHA256SUMS`. The release rerun now unconditionally pulls the same pinned digest and uses the shared packing fixes. Workflow pull ordering/failure propagation are covered; the CI restore comment names the owner decision. Release was not dispatched and release readiness is unchanged.

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: Medium runner isolation gap: the G-6 qualification runner inherits the caller's environment, so local pre-checks can pass where CI fails.
  evidence: `tools/qualification/run_g6_qualification.py:135-139` copies `os.environ` and removes only `CI`. When the inherited `TERM_PROGRAM=vscode` or `VSCODE_PID`/`VSCODE_CWD` is set, `IDEBuild=true` and Commons gets `IsPackable=false` (`Props/Environment.Build.props:9`, `Hexalith.Package.props:20`). That masked NU5118 locally. `GITHUB_ACTIONS`-gated properties (`ContinuousIntegrationBuild`, `CIBuild`) also differ between local and CI runs, and none of this is recorded in `result.json` `environment`.
  status: resolved
  resolution: 2026-10-03; `spec-g-6-ci-readiness.md`; CI [37111866011](https://github.com/Hexalith/Hexalith.Projects/actions/runs/37111866011) at root `387b5af242bc99f48848f3d0265fa3c38575bc03` printed `G6-CURRENT-QUALIFIED`; retained evidence `qualification-evidence/g-6-ci-readiness-20261003/SHA256SUMS`. Runner commands and tool installation share normalized GitHub Actions build controls with caller IDE/MSBuild overrides removed. Real hostile-environment MSBuild tests and the retained local/CI environment receipts verify packing remains enabled.

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: Medium fingerprint reproducibility gap: the G-6 material fingerprint hashes working-tree bytes, so EOL-drifted checkouts produce fingerprints that cannot be reproduced.
  evidence: The local final run recorded `3ad7d5d5…` and CI recorded `81d2066a…` for the same tracked files. Submodule working trees hold CRLF bytes for LF-committed files while `git status` is clean: FrontComposer 6082, Memories 4372, McpCli 224, Builds 197 (`git ls-files --eol`). Hash committed content (e.g. `git cat-file --filters`) or require a renormalized checkout before `reuseEnabled` can be considered.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-g-6-qualify-current-toolkit-preview-tuple.md`
  summary: Medium stale-gate issue: `tests/tools/test_g6_packet_references.py` fails 17 subtests and no workflow runs it.
  evidence: It fails at HEAD and already failed at baseline `53c6f29` on packet-bound gitlink and Builds execution-SHA differences (for example `51af786…` vs. the Builds gitlink). Its only reference is a `Forbid-Match` in `tests/tools/run-ci-workflow-gates.ps1:690`. Retire it or rebase it on the accepted attempt-16 provenance so it is not mistaken for live coverage.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-verification-items.md; Rebased the suite on archived attempt-16 packet/README provenance, removing comparisons with current gitlinks and current planning documents. Exact full bindings, changed-packet and accepted-normalization controls pass; the suite now runs in the blocking workflow fixture lane.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-compatibility-replay-and-rollback-verification.md`
  summary: Parent gitlinks other than the EventStore verification commit, and later EventStore commits after that verification commit, need their own provenance check.
  evidence: Since `cbcf54fa` the Projects diff moves Conversations, Folders, FrontComposer, Memories, Parties, Tenants, and Builds, and EventStore HEAD `ff7f07d1` is many commits after the verification commits. The verifier SOURCES still bind the approved comparison coordinates. Those pointer moves are not produced by the fixture runner.
  status: resolved
  resolution: 2026-11-23. Verified the eight owner ranges against the two historical Projects pointer updates. The last 25 EventStore commits retained the verifier script and evidence tree. The comparison contract identifies the qualified source coordinates. [Verification](spec-five-deferred-qualification-provenance.md)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-compatibility-replay-and-rollback-verification.md`
  summary: Story 6.1 non-frozen acceptance text was condensed to "full frozen scope" while the test task still names Folder filtering and inspection audit.
  evidence: `spec-6-1-list-and-open-projects-through-supported-authenticated-paths-6.md` lost the explicit Folder-before-pagination, FR-21 audit, and indistinguishable-denial acceptance sentences. The 2026-10-03 frozen prerequisite line matches the recorded P1R decision. Restore the detailed acceptance text in that story, not in the verification packet.
  status: resolved
  resolution: 2026-10-06; Jerome approved sprint-change-proposal-2026-10-06.md. The non-frozen Story 6.1 acceptance section now explicitly requires Folder filtering before pagination, inspection authorization plus durable FR-21 audit, and indistinguishable safe-404 denial. Frozen intent, runtime/tests, pins and blocked readiness remain unchanged.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-compatibility-replay-and-rollback-verification.md`
  summary: Unverified whether a null `CommandEnvelope` body reaches the verification host lambda or is rejected by minimal-API binding.
  evidence: `host/Program.cs` maps `/command` to a non-null `CommandEnvelope` parameter and dereferences `command.AggregateIdentity` immediately. Confirm with a null-body request whether ASP.NET returns 400 before the lambda. If the lambda runs, the host turns a null body into an unstructured failure.
  status: done 2026-11-24
  resolution: Restored the exact historical host from EventStore b7ba9bb1fdff85fb47817d35506bd6ca81b23d70 and matched its sealed SHA-256 6a5b7e24e9b431c9b32baa9eb062ca004b556b344b3af594cfbeb896be3ed5a7. The published EventStore 3.110.0 host built with zero warnings/errors. Kestrel returned 400 and made zero actor calls for empty and JSON-null bodies. A valid envelope returned 200 and made one SDK remoting call to the isolated synthetic actor.

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-ci-gate-catalog-pins.md`
  summary: The CI workflow gate does not stop the root from overriding the catalog's `HexalithConversationsVersion`/`HexalithFoldersVersion` version-set properties.
  evidence: `references/Hexalith.Builds/Props/Directory.Packages.props` sets both properties to `1.0.0` only when they are empty. Setting either one in root `Directory.Packages.props`, in `Directory.Build.props`, through a CI `-p:` switch, or through an environment variable changes the whole set without touching any `PackageVersion`, and `run-ci-workflow-gates.ps1` passes. This predates the fix, which deliberately scoped itself to root `PackageVersion` declarations.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; The gate rejects case-insensitive declarations directly in both root props files (including namespaced MSBuild XML), literal workflow environment/MSBuild assignments, and inherited environment overrides. Imported props closure and dynamic script evaluation are outside this static check. Hermetic positive and negative fixtures execute the real gate without initialized submodules.

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-ci-gate-catalog-pins.md`
  summary: `run-ci-workflow-gates.ps1` reports only its first collected failure.
  evidence: The script sets `$ErrorActionPreference = 'Stop'`, and its final reporting loop calls `Write-Error` once per failure. The first `Write-Error` therefore ends the script, and the CI log shows one failure even when several exist. On 2026-10-06, a copy that printed every failure listed 4 Conversations/Folders pin failures, while CI printed only the first. Fix: print every failure, then `exit 1`.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; Console stderr reporting prints every collected diagnostic before exit 1; a four-package simultaneous-violation fixture verifies all four messages.

- source_spec: `_bmad-output/implementation-artifacts/spec-fix-ci-gate-catalog-pins.md`
  summary: `run-ci-workflow-gates.ps1` has no regression test; its negative cases are checked by hand in scratch copies.
  evidence: No `tests/tools/test_*.py` drives this gate, although `test_release_package_tools.py` shows the pwsh-from-unittest pattern. The 10 Directory.Packages.props mutation cases from the catalog-pin fix, and every other gate invariant, can regress silently on the next gate edit. The live-apphost spec already plans gate edits.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; tests/tools/test_run_ci_workflow_gates.py runs the actual PowerShell gate against temporary checkout fixtures for catalog imports/items/properties, workflow and environment overrides, complete reporting, direct SHA drift and existing safety invariants. CI runs it as a blocking step, guarded against removal and weakening.

- source_spec: `references/Hexalith.EventStore/_bmad-output/implementation-artifacts/spec-6-1-p1r-31190-requalification.md`
  summary: P1R published-executor restore receipts bind recovery steps to `self.commands[-1]`, so the `create-database` and `backup` steps cite the wrong command.
  evidence: In `restore_case`, `create-database` records the last `pg_isready` probe instead of `docker create`/`docker start`, and `backup` records the `docker cp` copy-out instead of `pg_dump`. Baseline 785260fa had the same pattern on its Redis path, where these steps bound the `docker inspect` and `docker cp` rows. No check depends on the step label, but owners reading restore receipts are misled. Fix: return command ids from `container`/`postgres_backup` and pass them to `recovery_command`.
  status: resolved
  resolution: 2026-11-23. The historical restore fixture verified the container start and PostgreSQL dump witnesses for both candidate versions, including command timing, exit and backup digest. [Verification](spec-five-deferred-qualification-provenance.md)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-restore-receipt-command-attribution.md`
  summary: Bind both the PostgreSQL dump and its Docker copy-out to the P1R restore receipt's backup provenance.
  evidence: The recovery receipt schema binds one command to its backup artifact hash. Before the attribution fix that command was `docker cp`; afterward it is `pg_dump`. The raw execution journal retains both, and inventory equality checks the restored state, but the receipt does not explicitly link the two commands as one byte-transfer chain. This is a pre-existing evidence-model limitation requiring a separate compatible receipt contract change.
  status: done 2026-12-04
  resolution: Superseded. EventStore 6a0b6441f6d78a3007678a1d0ec336e9cb8ff961 retired the historical published executor and receipt tooling in favor of product tests and CI. The historic one-command receipt and its accepted artifacts remain unchanged.

- source_spec: `references/Hexalith.EventStore/_bmad-output/implementation-artifacts/spec-6-1-p1r-current-ci-repair.md`
  summary: Add isolated public projection-only domain diagnostics discovery coverage in EventStore.
  evidence: Both public projection fixtures use widget, already contributed by an aggregate, so the exact diagnostics-domain assertion cannot detect omitted synchronous or asynchronous projection-domain enumeration; this existing gap predates the P1R CI fixture repair.
  status: done 2026-11-24
  resolution: The EventStore host diagnostics independently discover the synchronous and asynchronous projection-only domains. The complete extension test class passed all 105 cases. Local Hexalith.EventStore commit 9a51ddd4c36c36e618f1213b4039f31fff3f35df.

- source_spec: `spec-6-1-p1r-successor-enrollment-publication-readiness.md`
  summary: Qualify or explicitly refuse TLS-authenticated remote outer Docker controllers in the P1R isolation wrapper.
  evidence: Independent review B8 found the pre-existing controller strips DOCKER_TLS_VERIFY/certificate/configuration inputs; this task uses the observed local Unix outer endpoint and does not qualify the separate remote TLS profile.
  status: resolved
  resolution: 2026-11-23. Reconciled the original report with the recovered-wrapper B7 closure below. The replay confirmed that the controller refused remote endpoints before provisioning and omitted credentials from its failure receipt. [Verification](spec-five-deferred-qualification-provenance.md)


- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Bind the recovered P1R final-isolation importer to literal container creation and actual image inspection for all three pinned tools.
  evidence: B1: the exact reviewed proposed-successor fixture imports without create/image inspection records or a Python-tools container; independently reproduced on 2026-10-16. Pre-existing in recovery commit b7a1917cec2a59ffe80dc3ee977cf3aa31376b14; changing the frozen 23-path recovery is excluded.
  status: resolved
  resolution: 2026-11-23. The importer checks creation and image inspection for all three tool containers. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Bind the recovered P1R final-isolation importer to the actual SDK launch, complete arguments and selected input hash.
  evidence: B2: deleting --inputs from both retained command fields still imports successfully; literal SDK docker exec evidence is not required. Independently reproduced with temporary receipts; pre-existing reviewed source, separate hardening required.
  status: resolved
  resolution: 2026-11-23. The importer binds the SDK launch arguments and the selected input file and digest. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Reject unrelated outer Docker mutations when importing P1R final-isolation journals.
  evidence: B3: adding a correctly hashed docker rm -f unowned-id journal entry still imports as passed; probe never executes Docker. The exact reviewed validator predates this recovery and must be hardened separately before future reliance.
  status: resolved
  resolution: 2026-11-23. The importer rejects a correctly hashed journal entry that mutates an unrelated container. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Validate private supervisor, owned process identities and cleanup observations in recovered P1R final-isolation imports.
  evidence: B4: a temporary proposed-successor fixture imports after supervisor, owned-process and cleanup observation fields are absent. This pre-existing reviewed validator gap requires separate source rebinding and tests.
  status: resolved
  resolution: 2026-11-23. The importer verifies the supervisor, process ownership and timed cleanup observations. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Bind all measured Docker and dotnet tool identities and versions in recovered P1R final-isolation imports.
  evidence: B5: arbitrary dotnet/Docker paths and hashes plus dotnet version 0.0.0 still import; only Python is checked. Independently reproduced with temporary receipts; no operational qualification is claimed by recovery.
  status: resolved
  resolution: 2026-11-23. Tool and namespace regression cases verify the measured Docker and dotnet identities and versions. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Require distinct ordered repeated absence observations in recovered P1R final-isolation imports.
  evidence: B6: replacing each second inspect command with an exact copy of the first still imports. Independently reproduced with temporary receipts; pre-existing in the exact reviewed source, requiring separate hardening.
  status: resolved
  resolution: 2026-11-23. The importer requires two distinct ordered absence observations, including when timestamps tie. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Qualify or explicitly refuse TLS-authenticated remote outer Docker controllers in the recovered P1R isolation wrapper.
  evidence: B7: p1r_isolation.py strips DOCKER_TLS_VERIFY/certificate/configuration inputs while accepting tcp://. Source-only recovery retains the exact pre-existing code and the historical local-Unix-only qualification boundary.
  status: resolved
  resolution: 2026-11-23. The controller refuses remote endpoints before provisioning and keeps credentials out of its diagnostic output. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Bound private Docker startup with an overall deadline and short probe timeouts in the recovered P1R isolation wrapper.
  evidence: B8: 120 readiness attempts each inherit a 300-second Docker timeout, allowing roughly ten hours before startup refusal. This control flow already exists in the exact recovery commit; adjust it in separately rebound source.
  status: resolved
  resolution: 2026-11-23. Readiness probes share a monotonic deadline and have short per-probe timeouts. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-p1r-5.md`
  summary: Test the recovered P1R controller published-run receipt finalization through its real caller after outer cleanup.
  evidence: V1: an in-memory mutation disabling IsolatedRunner._run finalization left all 228 existing Python tests passing. Direct finalizer tests and generic controller tests miss this call site. Add a controlled published-run test whose persisted receipts pass the real importer; exact recovered runner/test hashes remain unchanged here.
  status: resolved
  resolution: 2026-11-23. The real controller finalizes persisted receipts after outer cleanup. Removing finalization makes the positive control fail. Historical EventStore replay and verification in [spec-ten-deferred-qualification-evidence-items.md](spec-ten-deferred-qualification-evidence-items.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-7.md`
  summary: Story 6.1 cannot serve successful production callbacks until EventStore verifies originating query authority and Folders supports its delegated owner reads.
  evidence: B10/E08; the genuine workload-policy HTTP test admits SDK projection but safely denies queries because the workload principal lacks the originating actor/inspection permission. See docs/supported-project-reads.md for exact producer/consumer paths. Dependency edits remain outside the approved local Projects scope; Story is incomplete.
  status: open
  triage: The accepted isolated Story 6.1 proof is not production deployment evidence. Keep this obligation distinct from the completed Development catalog enrollment below.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-7.md`
  summary: Resolution of the local Story 6.1 B09/B10/E08 dependency gaps under the user's 2026-10-17 exception.
  status: resolved-local-production-blocked
  resolution: SDK-owned conditional-batch recovery and exact signed query-authority transport, current delegated Folder authorization, and their Projects consumers are implemented. Final local verification passed 4,941/4,941 with no skips, including real gateway/owner HTTP and Dapr recovery; evidence is `/tmp/story61-dependency-fixes-20261017-jt9oasms/local-completion-summary.json`. The preceding entry records the earlier scope and remains historical. Production OIDC issuer binding capability, accepted deployed fixture qualification, P1R and formal Story 6.1 acceptance remain blocked. No package pins or release state changed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Specify the server-owned action for future Story 6.4 resolution authorization.
  evidence: The existing blocked Story 6.4 draft names Tenant, actor, workload and delegation but omits the action required by Epic 6; this EventStore prerequisite explicitly excludes resolution handlers.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-advisory-policy-items.md; Implemented by supported advisory admission: projects.read scope and literal projects:read permission bind Tenant, original actor and exact candidate Project, with final reauthorization. ProjectAdvisoryQueryTests.Policy.cs adds both query kinds with successful and revoked controls and unchanged persisted state.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Distinguish unauthorized or foreign attachment no-match behavior from safe denial of a protected Project target in Story 6.4.
  evidence: The existing draft has one protected-target row; Epic 6 requires unauthorized attachment evidence to behave as no match. Resolution implementation remains gated.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-advisory-policy-items.md; Implemented for approved Folder/Conversation advisory coverage: Folder owner outcome Denied behaves like empty NoMatch and cannot contribute scores; other non-Accepted outcomes are incomplete. Advisory requests target the projects collection, so protected Project candidates are omitted rather than exposing a target; direct protected Project reads retain their independent safe-denial contract (SupportedProjectReadHttpTests). Protected Conversation owner outcomes safely deny. Policy regression compares denied matching input versus empty input and an authorized mixed-input control; exact candidate-denial tests remain. File mapping is explicitly unsupported/incomplete, not accepted here.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Specify Conversation membership and explicitly opened session Project fallback for Story 6.4.
  evidence: Epic 6 names the precedence rule, while the pre-existing blocked draft does not; owner metadata contracts remain absent.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-advisory-policy-items.md; Superseded by approved 2026-10-21 advisory scope reset: ConversationLinked is an observed unselected hint, not membership authority. Supported input has no session Project fallback. Policy regressions cover link/no-link observations, reject injected fallback fields before owner reads, and assert the closed unselected response. Independent context and confirmation behavior remains outside this closure.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Enumerate current Project, Folder, Setup and first-response authority evidence required for usable Partial resolution.
  evidence: The pre-existing Story 6.4 draft uses a generic current-required-evidence phrase; the prerequisite package cannot set future query policy.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-advisory-policy-items.md; Superseded for advisory queries by approved 2026-10-21 scope reset and Architecture Spine advisory exception. They return no AD-32 Complete/Partial context certificate. Policy regressions retain suggestions with Stale metadata and missing Setup while asserting exact advisory-only wire fields, evaluation time and unchanged persisted state. Stronger context/first-response gates retain their independent requirements.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Enforce exactly one authorized Folder and quarantine folderless legacy Projects in Story 6.4 candidate admission.
  evidence: Epic 6 states the Folder invariant, while the pre-existing blocked draft does not make it an explicit candidate test.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-advisory-policy-items.md; Replaced for advisory resolution by approved Story 6.4 fourth-pass option 3 on 2026-10-22. Null and Pending-null Folder bindings may suggest under exact Project Read authorization; final revocation removes them. Attachment matching skips them; bound Folder IDs still require Included and owner Accepted. New policy controls cover both folderless forms and final revocation; existing FolderlessProjectsUseExactProjectAuthorityWithoutOwnerCalls and UnacceptedCommittedFolderBindingCannotBecomeACandidate preserve the complementary cases. No context readiness is inferred.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Spell out AD-32 snapshot fields in Story 6.4 acceptance before the draft becomes ready.
  evidence: The main draft abbreviates the snapshot as shared; the blocked story source lists response state, as-of, disclosable version, component freshness, safe reasons and recovery actions.
  status: resolved
  resolution: The approved 2026-10-21 advisory scope in Story 6.4 supersedes the shared AD-32 snapshot requirement for this response. Current metadata-only advisory acceptance is explicit. AD-32 still applies to the routes that own that snapshot contract.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-p1r-source-readiness.md`
  summary: Add Epic 6 metadata-read latency targets to future Story 6.4 resolution acceptance.
  evidence: The pre-existing draft omits p95 under 500 ms at 1,000 Projects/500 references and under one second at supported maximum size; no resolution read is implemented yet.
  status: done 2026-12-03
  resolution: Story 6.4 now links the NFR-5 latency acceptance to Story 8.9, which explicitly covers authorized Conversation and single/multiple-Folder advisory paths at median and maximum shapes. The performance run itself is not closed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Qualify or repair cold native source inspection before Story 6.4 G-4 consumption.
  evidence: AggregateActor.OnActivateAsync can perform recovery/reminder writes before InspectSourceProofAsync; stable warm-turn tests do not prove cold zero-write behavior. Owner evidence and parent gates remain blocked.
  status: open
  triage: The advisory story no longer gates on G-4 or native-head proof. The cold zero-write owner check itself is not verified.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Deliver and qualify the existing Conversations metadata mutation dispatcher before claiming production scoring-label reclassification.
  evidence: SL-B1; UpdateConversationMetadataCommand pre-exists without a native production command/boundary/aggregate dispatch path; this source slice verifies contracts and event replay only.
  status: open

- source_spec: `spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Reconcile G-6 CLI default policy with the approved current workflow selection.
  evidence: NH-B8; runner and CI gate defaults still use g6-current-policy.json while the workflows explicitly select the dated policy. Preflight fails closed, but the historical default path targets the older tuple; this predates the native metadata source slice.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; Both Python entry points now default to g6-current-policy-2026-10-20.json; the runbook agrees. Behavioral fixtures prove default and explicit policy forwarding. This is the same obligation as the later October 20 defaults entry and grants no qualification acceptance.

- source_spec: `spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Reconcile the P0 handoff's approved continuation with its older missing-approval paragraph.
  evidence: NH-B9; the existing P0 handoff records the approved current-catalog tuple near its start but its measured continuation still says no replacement approval was located. P0 owners must retain historical evidence while identifying the current execution boundary.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-planning-consistency-items.md; Labeled the missing-approval observation as historical and linked the later approved October 20 local preparation target and exact source G-6 boundary. The separate 4.35.0 selection remains pending; P0 delivery/adoption, usable P1R and final acceptance remain blocked.

- source_spec: `spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Bind portable immutable references for P0 receipts currently named only by external absolute checkout paths.
  evidence: NH-B10; the existing owner proposal and continuation receipt paths resolve outside this Projects checkout. A reviewer or CI consumer needs owner-controlled repository/artifact identities and hashes; no P0 acceptance or receipt is fabricated by this source change.
  status: resolved
  resolution: 2026-11-23. The P0 handoff now links three immutable owner records at Builds 92fd7a37. Verified the proposal hash against both the approval and the continuation. [Verification](spec-five-deferred-qualification-provenance.md)

- source_spec: `spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Add behavioral verification of G-6 placement and scheduler immutable image identities.
  evidence: NH-V1; the independent verification-gap reviewer traced all three runner tests to exits before image selection and found the retained validator checks roles/IDs but not image values. Add a launch-path regression and mutable-tag negative control in the existing G-6 work; the source pin change predates this resume.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-verification-items.md; A controlled run_g6_current.main execution reaches both real launch calls and verifies the exact approved Dapr manifest for each role; an in-memory mutable-tag mutation demonstrates the same observations distinguish a substituted tag. This closes launch verification only and grants no live qualification or imported-receipt acceptance.

- source_spec: `spec-6-4-prerequisite-current-authorized-resolution-evidence.md`
  summary: Reconcile the EventStore authoring guardrail's nested Tenants path with supported umbrella source layout.
  evidence: Independent full SDK DomainService source run on 2026-10-21 executed 1091 tests (1090 passed, 1 failed, no skips); DomainModuleAuthoringGuardrailTests.TenantsDomainService_DoesNotReferenceGeneratedApiHostOrDeclarePerMessageControllers requires references/Hexalith.EventStore/references/Hexalith.Tenants/src/Hexalith.Tenants/Hexalith.Tenants.csproj. Only root-declared dependencies may be initialized, so this run preserves the guard and layout. Exact command, native XML and failure log are retained in the native provenance evidence bundle; focused source results are separate.
  status: done 2026-12-03
  resolution: EventStore f704401ff9033919b1e9925564d814d7410bfe3d lets DomainModuleAuthoringGuardrailTests resolve the declared sibling Tenants checkout when the nested copy is absent, while retaining the authoring assertions.

## Deferred from: code review of spec-6-4-resolve-projects-with-transient-current-explanations.md (2026-10-21)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-resolve-projects-with-transient-current-explanations.md`
  summary: Run the delegated Conversation advisory owner hop (`DelegatedProjectAdvisoryConversationDirectory` → `GetConversationAdvisoryMetadata.v1`) in a routinely executed lane.
  evidence: The only test that exercises this hop is `SupportedProjectGatewayHttpTests`. That file is wrapped in `#if HEXALITH_SOURCE_FIXTURE`, a symbol defined only when `UseHexalithProjectReferences=true`, and CI forces `UseHexalithProjectReferences=false`. The test also skips unless `STORY61_DAPR_HTTP_ENDPOINT`/`STORY61_DAPR_GRPC_ENDPOINT` are set, and no CI workflow sets them. Every always-run test substitutes `AdvisoryTestConversationDirectory`, and no unit harness exists for `DelegatedOwnerQueryClient`. A change to the request's domain, aggregate or payload would therefore break every Conversation suggestion while CI stays green (medium; Verification Gap finding 2).
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-supported-read-verification.md; Eleven unconditional Conversation cases in DelegatedProjectAdvisoryConversationDirectoryTests run the registered Projects directory through the real published DelegatedOwnerQueryClient and SDK VerifiedQueryCaller with controlled HTTP transport. Exact owner route/query/payload, actor and originating authority, workload assertion, signed bound proof, typed complete/incomplete metadata, failure mapping and no-transport trust failures are checked. Existing blocking CI server project includes these tests in package mode; no live owner qualification is claimed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-resolve-projects-with-transient-current-explanations.md`
  summary: Align the default G-6 runner, CI wrapper and topology runbook with the current October 20 qualification policy.
  evidence: Final BH2 verified that tools/qualification/run_g6_current.py and docs/runbooks/projects-topology.md default to g6-current-policy.json (SDK 10.0.401/Aspire 13.6.0), while the checkout uses SDK 10.0.402 and CI explicitly selects g6-current-policy-2026-10-20.json. The same runner default exists at the original Story 6.4 baseline; this is independent qualification-tooling work.
  status: resolved
  resolution: 2026-10-23; spec-five-deferred-ci-qualification-items.md; Both runner defaults and documented validation commands select g6-current-policy-2026-10-20.json, matching CI/release. Behavioral fixtures cover default and explicit policy forwarding; historical evidence and acceptance state remain unchanged. Also closes the earlier NH-B8 description of this same defect.

## Deferred from: code review of spec-6-4-resolve-projects-with-transient-current-explanations.md (2026-10-22)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-resolve-projects-with-transient-current-explanations.md`
  summary: Decide whether local `DelegatedOwnerQueryClient` precondition failures may surface as a Conversation 404 in the advisory query.
  evidence: Fourth-pass chunk-1 BH11, maybe-false (medium if true). `ProjectQueryEnvelopePrincipalBinding.TryBind` admits a JWT principal without a `VerifiedQueryCaller`. `DelegatedOwnerQueryClient.InvokeAsync` then returns the same `safe-denial` string it uses for an owner 404, and `ProjectAdvisoryQueryExecutor.ConversationAsync` maps that to Denied, so every Conversation query would look missing. To settle it, confirm whether a direct, non-gateway `/query` composition is a supported deployment; if it is, check `VerifiedQueryCaller` before the owner hop and report Incomplete.
  status: done 2026-12-04
  resolution: The shipped Projects SDK receiver is EventStore-only. Even with the shared JWT validation-contract fallback, a human bearer receives 401 before advisory dispatch. A valid EventStore workload without verified originating authority receives the established safe 404, with zero discovery or owner reads. Public and retained mappings are unchanged. Five package-mode controls passed. See [BH11 deployment boundary](spec-bh11-advisory-query-gateway-boundary.md).
- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-resolve-projects-with-transient-current-explanations.md`
  summary: Report Conversation-owner unavailability on the retained `GET /api/v1/projects/resolution/from-conversation` route instead of NoMatch.
  evidence: Fourth-pass chunk-1 AA4b. This is pre-existing, documented fail-closed behavior: the legacy `IProjectConversationResolutionDirectory` returns degraded metadata, and the endpoint maps it to NoMatch (200). The legacy `ProjectResolution` response has no coverage field. Address it when the CLI and UI move to `/query` and the legacy routes are retired.
  status: resolved
  resolution: 2026-11-22. spec-five-deferred-project-read-outcomes.md. The retained route and typed owner adapter already map unavailable Conversation evidence to a retryable 503. Regression checks verify the mapping, safe 404 for denied evidence, and zero discovery or Folder reads on failure.

## Deferred from: renderer snapshot hardening review (2026-10-23)

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-39-43-renderer-snapshot-hardening.md`
  summary: Constrain renderer publication and reuse beneath trusted render-tree ancestors.
  evidence: Independent review and a temporary CLI-equivalent reproduction moved destination.parent outside the render tree and replaced it with a symlink; rendering still succeeded. Ancestor containment is a pre-existing limitation outside DW-39's generation-directory and descendant checks; qualify the trusted boundary before changing publication paths.
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-tooling-safety-items.md; Renderer publication/reuse now walks from the trusted resolved project root using held no-follow directory descriptors and performs staging writes/rename/cleanup relative to those handles. Tests reject links at all four render ancestors for both reuse and new generations while preserving outside bytes. Ancestor ownership must remain exclusive during rendering; same-permission processes can relocate opened directories, which the renderer cannot atomically prohibit. Initial binding and pre-write checks reject detected movement. Safe descriptor primitives are required; unsupported platforms halt before publication. Paths modified after return are outside this operational guarantee.

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-39-43-renderer-snapshot-hardening.md`
  summary: Make existing-snapshot verification resistant to concurrent substitutions between structural checks and byte reads.
  evidence: Independent review and a deterministic temporary reproduction replaced guide.md with a matching external symlink during manifest.read_text, after rglob/lstat; _verify_existing still succeeded. This pre-existing concurrent-writer limitation requires separately scoped descriptor-based traversal and reads, while DW-39 rejects links already present at verification preflight.
  status: resolved
  resolution: 2026-10-24; spec-five-deferred-tooling-safety-items.md; Snapshot verification now traverses and reads through held no-follow directory/file descriptors, checks regular-file identity/content metadata and directory-entry sets, and rechecks bindings before release. Deterministic file, manifest, nested-file/directory and after-read substitution controls reject matching external symlinks and preserve external bytes. Required descriptor support fails closed when unavailable; no guarantee is made against path mutation after return.

- source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-ci-qualification-items.md`
  summary: Extend catalog property ownership validation to the effective local props import closure.
  evidence: Independent review reproduced a pre-existing bypass: root Directory.Build.props imports override.props, which declares HexalithFoldersVersion=9.9.9; the static direct-file gate passes while dotnet msbuild reports 9.9.9. This slice checks direct root declarations and literal workflow/environment inputs without initializing submodules; import evaluation needs a separately bounded resolver or an effective-MSBuild gate.
  status: done 2026-11-24
  resolution: The policy gate follows nested, literal Projects-local MSBuild imports from both root props files, checks catalog properties and package items in each, and rejects imports it cannot resolve. It preserves the three exact Builds owner catalog paths. Regression fixtures cover benign nested imports, case-insensitive property overrides, package redefinitions, catalog redirection, and unevaluable imports.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-4-resolve-projects-with-transient-current-explanations.md`
  summary: Make EventStore Admin source edges compatible with producer-owned mapping without per-edge EventStore version overrides.
  evidence: Pre-existing EventStore Directory.Build.targets appends HexalithEventStoreVersion to its Tenants.Contracts edge. With the unchanged generated Conversations source mapping environment, `dotnet msbuild src/Hexalith.EventStore.Admin.Server/Hexalith.EventStore.Admin.Server.csproj -target:HexalithReconcileSourceMapping -getItem:ProjectReference -nologo` from EventStore exits 1 with HXW006 on that metadata. The current mapped Conversations Debug graph passes after the narrow Tenants correction; no whole-workspace source acceptance is claimed. Exact command/environment and output are retained under `evidence/6-4-advisory-resolution-20261021/resumption-after-landing-20261027/mapping-correction/`.
  status: done 2026-12-03
  resolution: Current EventStore Directory.Build.targets excludes tool-mapped source mode from the per-edge Tenants package-version override. The historical HXW006 metadata conflict is distinct from later whole-workspace build failures.

- source_spec: `spec-6-4-owner-host-qualification.md`
  summary: Enroll the real Folders production catalog observer from independently retained topology, authentication and installed owner policy inputs before accepting conforming producer activation.
  evidence: RouteCatalogAuthority.ValidateAsync requires IRouteCatalogHostObserver; Folders Program currently registers none. Configuration fingerprints and the receiver-only fixture authority cannot establish this adoption gate; retain fail-closed behavior; gates Folders deployment/consumer adoption (Epic 8), not Story 6.4.
  status: open
- source_spec: `spec-6-4-owner-host-qualification.md`
  summary: Run the gateway advisory acceptance lane through actual guarded and independently activated owner compositions before accepting deployment or consumer adoption.
  evidence: SupportedProjectGatewayHttpTests uses the pre-existing manually composed Folders and Conversations owner endpoints. Its signed gateway/store assertions and separate owner filter/HTTP cases do not prove a complete installed owner catalog boundary.
  status: open

- source_spec: `spec-6-4-owner-host-qualification.md`
  summary: Support and qualify synchronous OTLP HTTP/protobuf export through the SDK route-catalog HTTP wrapper.
  evidence: The new actual-host export probe reached synchronous HttpClient.Send, while RouteCatalogInvocationHandler overrides only SendAsync; the exporter reports an unsupported synchronous send. Retained failed execution distinguishes this SDK producer limitation from the owner-defaults startup fix. Do not claim export delivery from the provider-startup test.
  status: done 2026-11-24
  resolution: The actual Folders composition delivered traces, metrics and logs over OTLP HTTP/protobuf. The collector observed the marker from each guarded named exporter client. Local Hexalith.Folders commit b85ab9d05c75522ababcaa78c88043b154d72100.

- source_spec: `_bmad-output/implementation-artifacts/spec-release-maintenance-2026-11-01.md`
  summary: Verify the updated axe and Playwright dependencies against the real managed Projects AppHost accessibility and application lanes.
  evidence: No regression was demonstrated; 24 harness tests and typecheck pass, but three existing live lifecycle cases were skipped and the accessibility suite was not run. A successful actual managed AppHost/application/accessibility run settles this medium unverified compatibility concern; retain normal automated release qualification independently.
  status: done 2026-12-04
  resolution: The managed supported browser case passed against the current locked Playwright 1.65.1 and axe 4.14.0 on the real authenticated Projects AppHost. Native seed and browser each passed 1/1 with no skips. Eleven real UI scans recorded zero violations and three indeterminate color-contrast observations. This does not qualify the legacy inspector or other browser lanes. See [managed browser tooling verification](spec-verify-managed-browser-accessibility-tooling.md).

- source_spec: `spec-release-maintenance-2026-11-01.md`
  summary: Verify build/runtime project selection for a deliberately partial direct dependency checkout (unverified medium).
  evidence: Runtime sibling fallback uses requested-project existence while existing MSBuild roots use Contracts-directory existence; actual workspace dependencies are complete or deinitialized, so a partial-checkout source-build reproduction is needed to establish a reachable mismatch.
  status: done 2026-11-24
  resolution: A disposable .NET 11.0.100 probe at Memories 667fbf2564ee2a1a30487e24cba20b37eebb76d0 reproduced the mismatch with and without the direct EventStore Aspire csproj. MSBuild selects the partial direct root and switches its source flag according to the Aspire file. The compiled runtime resolver selects the declared sibling host in both cases. [Reproduction](spec-next-ten-deferred-work-items.md#partial-direct-dependency-checkout)

- source_spec: `spec-tenants-bootstrap-timeout-2026-11-01.md`
  summary: Extend the preexisting readiness polling regression matrix for non-serving, wrong-root and temporarily unavailable catalog observations.
  evidence: Existing bootstrap polling rejects these states and retries inside a linked deadline, but focused tests cover ready, blocked, expired and cancelled observations rather than a transient sequence; no runtime defect was demonstrated.
  status: done 2026-11-24
  resolution: The real bound command waits through non-serving, wrong-root and temporarily unavailable observations and dispatches once on the correct serving observation. The mapped Debug bootstrap suite passed all 365 cases. Local Hexalith.Tenants commit 5733cd363f96b987841bfe066a67ce7311fd70e1.

- source_spec: `spec-tenants-bootstrap-timeout-2026-11-01.md`
  summary: Bound the preexisting bootstrap transport response buffer while preserving the SDK resilience and body-read cancellation policy.
  evidence: Default HttpClient.SendAsync buffers the full response before the existing8KiB diagnostic probe runs; the new classifier bounds only parsed input. A transport completion-mode change needs its own timeout and byte-consumption coverage.
  status: done 2026-11-24
  resolution: The named bootstrap client stops socket draining, skips accepted and oversized bodies, bounds unknown-length diagnostics, and propagates deadline and shutdown cancellation. All 31 focused transport cases passed after review. Local Hexalith.Tenants commit bc88a458d374087d86340490d0bbdf760da6e39f.

- source_spec: `spec-tenants-bootstrap-timeout-2026-11-01.md`
  summary: Harden the existing Tenants package-consumer verifier against exclusive/minimum-only SDK ranges and mismatched resolved EventStore cohorts.
  evidence: The unchanged parser extracts a dependency lower bound and validates only the restored Tenants archives; an exclusive(3.131.0,) range can be labeled3.131.0 before restore. Current produced candidates use inclusive3.131.0 dependencies and pass the real consumer; malformed-range and resolved-closure controls remain a separate preexisting follow-up.
  status: done 2026-12-03
  resolution: Tenants 3dfa3f2b70d38c95d3de9591bf7e6c88f77fbc8d and 44d529248d08d6cb2594657d84eb8a823a4c27d5 validate complete SDK ranges, reject exclusive or malformed minima, and refuse restored EventStore packages outside the selected cohort. The owner verifier suite passed 22/22.

- source_spec: `spec-tenants-bootstrap-timeout-2026-11-01.md`
  summary: Pin the SDK inside the existing temporary Tenants packed-consumer workspace.
  evidence: The existing verifier creates a temporary project without global.json. Current direct observation selects10.0.403, equal to the repository pin, with only older alternatives installed; a later newer installed SDK could change this selection. Copying or otherwise explicitly binding the pin and exercising a conflicting installed-SDK case would settle the follow-up.
  status: done 2026-11-24
  resolution: The consumer workspace copies the exact Tenants global.json. All 15 verifier tests passed, and the published 8.0.4 pair restored, built and discovered declarations under SDK 11.0.100 despite an incompatible ancestor pin. Local Hexalith.Tenants commit e5f1dbb162f0f4c8d8f7fd076a6504a6379712cd.

- source_spec: `spec-durable-projection-command-response-2026-11-01.md`
  summary: Preserve durable projection activation for ambiguous actor commits whose RPC result is lost and whose caller never reconciles.
  evidence: Baselinefa can consume pre-route old-head activation before an actor commit; a lost RPC result skips inline projection and returns no ACK. New accepted-response restoration and successful reconciliation are covered, but independently recovering never-retried unacknowledged outcomes requires a separate protocol change.
  status: open

- source_spec: `spec-tenant-flow-disposal-2026-11-01.md`
  summary: Harden retained-flow cleanup against an authorization cancellation callback that throws before unsubscribe/detach.
  evidence: InvalidateAdmission precedes unsubscribe/detach in the unchanged baseline Dispose ordering. The current five-flow fix removes proven disposed-provider lookups; callback-exception cleanup is a preexisting distinct hardening case.
  status: done 2026-11-24
  resolution: All five retained flows detach ownership when authorization cancellation throws. Create Tenant also cancels its separate refresh and authorization operations while preserving the first callback failure. The post-review disposal run passed all 16 focused cases. Local Hexalith.Tenants commit d58f24d8d6909d7498ecec34955e7f17720c1ba0.

- source_spec: `spec-tenant-domain-invocation-budget-2026-11-01.md`
  summary: Align standalone Tenants gateway and production Dapr invocation policies with bounded native authority verification.
  evidence: At baseline6b, deploy/source-authority-settings.example.json omits the invocation override and deploy/dapr/resiliency.yaml targets tenants with5seconds, while the authority verifier allows10seconds plus a2second final observation. The actual AppHost trace demonstrates valid verification can exceed5seconds; standalone deployment policy was unchanged by the scoped AppHost correction. Preserve proof checks and validate the full deployed timeout chain before changing those policies.
  status: done 2026-11-02
  resolution: The separate historical resolution note below records Tenants ca93fe19847d3535353c8b4850497350aaba47d3, the aligned 30-second invocation budgets, and CI 41366387993. This does not close the separate REST source-profile failure.

- source_spec: `spec-tenant-api-query-budget-2026-11-02.md`
  summary: Qualify and bound response-body consumption in the shared gateway transport independently of the HTTP resilience header deadline.
  evidence: The unchanged SDK SendAsync/ReadFromJsonAsync path buffers or reads response content after the standard resilience handler returns response headers, with the caller token and the inherited infinite HttpClient timeout. A delayed-content handler plus caller cancellation controls should establish an explicit owning body bound without weakening native proof or transport ownership. This behavior predates the scoped API attempt correction.
  status: done 2026-12-03
  resolution: EventStore 5e095995e9bcfa87799678a9830f7debecc1fcce bounds query response consumption separately from headers and preserves finite client timeouts, the byte cap, caller cancellation, and existing error classification. All 181 focused gateway tests passed.

- source_spec: `spec-tenant-domain-invocation-budget-2026-11-01.md`
  status: done 2026-11-02
  resolution: 2026-11-02; upstream Tenants ca93fe19847d3535353c8b4850497350aaba47d3 aligns deploy/dapr/resiliency.yaml tenantsInvocation and deploy/source-authority-settings.example.json gateway invocation with30seconds, with SourceAuthorityInvocationBudgetTests and configuration controls. Preserved by fast-forward. Its exact main CI41366387993 passes all six enabled jobs including both published SDK profiles and authenticated live routes. This resolves the earlier standalone policy follow-up; the separate first REST source-profile failure remains open under the API query budget spec.

- source_spec: `spec-native-query-admin-transport-budget-2026-11-02.md`
  summary: Bound native-query response-body consumption independently of the standard resilience header deadline.
  evidence: Blind1 and independent Edge1 reproduce a stalled body beyond a shortened standard total; baselinea825 already used the global standard client with infinite HttpClient.Timeout and unchanged SendAsync/ReadFromJsonAsync caller-token buffering. The scoped named30/30 client retains this preexisting body behavior; AdminApi keeps its independent outer30s timeout. A future owning body deadline needs delayed-content/caller controls while retaining payload bounds, proof and ambiguity semantics.
  status: done 2026-12-03
  resolution: EventStore dadfbccd04bf273ab5bdcd0554da1ed4729d5cf6 bounds body consumption in the actual named native invoker with its configured invocation budget. The body does not retry and original caller cancellation, payload caps, catalog proof, and safe failure mapping are preserved. All 34 focused native query tests passed.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Enroll the isolated Story 6.1 supported-read Development lane in the current EventStore route catalog before persisted acceptance.
  evidence: The 2026-11-02 owned run started all services healthy and built Integration.Tests, but `BootstrapGlobalAdmin` received gateway HTTP 503 with `RouteCatalogUnavailableException`; `evidence/story-6-1-20261102/distributed.xml` and `distributed-run.json` retain the failed result. Current EventStore requires independently observed, activated route-catalog authority; the existing Projects fixture does not compose that cohort. Do not bypass the catalog or claim the persisted matrix passed.
  status: done 2026-11-05
  resolution: The Story 6.1 accepted-source packet documents catalog and workload enrollment and the eleven-case authenticated persisted matrix. See 6-1-list-and-open-projects-through-supported-authenticated-paths.md and Projects fb538a23201b419d1329d06faf2cd2b290ff8991. This is not a later checkout or deployed acceptance.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Restore full source Server.Tests build compatibility between the current Conversations and EventStore revisions.
  evidence: The mapped Debug `dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Debug -m:1 -p:NuGetAudit=false` fails with 8 Conversations.Server errors for missing EventStore `Checkpointed`, `ITenantProjectionSnapshotStore`, and `TenantProjectionSnapshot`; see `evidence/story-6-1-20261102/server-tests-source-build.log`. The fallback test build uses prebuilt sibling assemblies and cannot establish full source acceptance. No sibling edits were made in Story 6.1.
  status: done 2026-11-22
  resolution: A later mapped Debug/source Server.Tests build against the committed dependency graph succeeded without warnings or errors, as recorded in spec-five-deferred-project-read-outcomes.md. The later Memories mapping/AppHost problem is separate from the original Conversations SDK type failures.

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Unverified medium risk: a noncooperative Organization permission source can hold no-catchup cancellation/drain after a Folder failure.
  evidence: Review BR-08 identifies the new two-task drain with WaitForCatchUp=false; the supported lane uses bounded Dapr sources and enabled500ms catch-up. Settle with a concrete supported noncooperative source/caller reproduction and its lease/ownership contract before changing cleanup or adding a timeout.
  status: open

- source_spec: `/home/administrator/projects/hexalith/projects/_bmad-output/implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Bound the synthetic issuer TLS handshake so an idle TCP peer cannot block owned launcher shutdown.
  evidence: Review BR-09 reproduced the hang; baseline47a1ffd02cb3e1cde80bd7697ac1b46fdefda8cc already has the same HTTPServer/listening-socket TLS wrapping/server.shutdown sequence. This is pre-existing lifecycle work, not a new story6.1 regression.
  status: done 2026-11-24
  resolution: The synthetic issuer applies a one-second TLS handshake deadline to the accepted socket. The real HTTPS fixture verifies an idle peer is disconnected, discovery still works, and the existing signed token checks pass.

## Deferred from: code review of 6-1-list-and-open-projects-through-supported-authenticated-paths.md (2026-11-05)

- source_spec: `_bmad-output/implementation-artifacts/6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Exclude quarantined Active folderless Projects from advisory resolution candidates.
  evidence: `src/Hexalith.Projects.Server/Queries/ProjectAdvisoryQueryExecutor.cs:168` admits a candidate when `detail.ProjectFolder?.FolderId is null`. `ProjectAdvisoryQueryTests.Review4.FolderlessProjectsUseExactProjectAuthorityWithoutOwnerCalls` asserts `SingleCandidate` for folderless and Pending-folder Projects. This contradicts PRD §2.4 and NFR-4 (quarantined Projects are excluded from resolution) and the Story 6.1 Dev Notes. Story 6.1 list/open now applies quarantine; resolution does not. The behavior predates the Story 6.1 diff (last change ded1e70) and belongs to Story 6.4 resolution scope. Verification Gap layer, medium.
  status: resolved
  resolution: 2026-11-22. spec-five-deferred-project-read-outcomes.md. Supported and retained advisory reads exclude Active quarantined Projects at initial and final detail checks. Regression coverage exercises folderless and Pending evidence, a change before the final read, and allowed Archived history.

- source_spec: `_bmad-output/implementation-artifacts/6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Map supported-read recovery actions per cause instead of advertising `Retry` for every non-Complete snapshot outside quarantine.
  evidence: Second-pass review of `a6c415f..19a0548`. `src/Hexalith.Projects.Server/Queries/ProjectReadQueryExecutor.cs:321` returns `[Retry]` for every non-Complete, non-quarantined snapshot. That includes Archived folderless Projects (FolderState Pending), Folders refreshed as `Unauthorized` or `Archived`, and Partial snapshots whose references are owner-unverified or bound to another Folder after a confirmed replacement. Retrying fixes none of these. The new tests `ArchivedFolderlessProjectRemainsOrdinaryAndOutsideQuarantineInventory` and `ConfirmedFolderReplacementKeepsEnumerationCompleteAndReadsPartial` assert no recovery actions. The rule predates this diff (517976e). AD-32 offers `None`, `ResolveNeedsAttention`, `ContactAdministrator` and `SelectAlternative` as cause-specific codes. Raised by Blind Hunter, Acceptance Auditor and Edge Case Hunter; medium. Jerome decided on 2026-11-05 to include the quarantine branch at `:320` as well. It also returns `ResolveNeedsAttention` alone for in-flight creations, since `CreateProject` always emits `ProjectFolderCreationPending` with `Retryable: true`, and for stale quarantined snapshots. Only the Administrator inventory is affected.
  status: resolved
  resolution: 2026-11-22. spec-five-deferred-project-read-outcomes.md. List item and Open snapshots map required evidence, explicit Folder outcomes, automatically pending creation, and historical quarantine to cause-specific recovery actions. Optional-only omissions carry None.

- source_spec: `_bmad-output/implementation-artifacts/6-1-list-and-open-projects-through-supported-authenticated-paths.md`
  summary: Confirm the package-mode Server.Tests build once a compatible EventStore/Tenants package graph exists.
  evidence: The story's open verification item says the CI-mode Release `Server.Tests` restore fails with 3 NU1109 errors: Tenants.Client 7.0.0 requires EventStore Client/Contracts >=4.0.4, while `Directory.Packages.props:7` selects 3.133.0. The source-only worker test gate (G1 patch) has therefore never been confirmed in package mode. Under the approved E1–E7 readiness this is a package/platform gate, not a Story 6.1 acceptance criterion, and it was not tracked anywhere else. Raised by Acceptance Auditor; medium.
  status: resolved
  resolution: 2026-11-23. spec-five-deferred-release-package-checks.md. The package-only Release Server.Tests project built with zero warnings and errors against EventStore 5.4.0 and Tenants.Client 8.0.3. The package-mode ProjectsWorkerCatalogTests ran its production bootstrap guard successfully.

- source_spec: `_bmad-output/implementation-artifacts/spec-run-all-tests-and-fix-failures.md`
  summary: Investigate actual-owner Folder advisory reads that exhaust the existing two-second dependency budget before supported OIDC browser verification can start.
  evidence: The current candidate's supported-browser/browser-seed.xml reproduces the pre-existing positive-readiness failure; all 30 two-Folder observations return incomplete with zero candidates, despite current bound Project/index/Folder evidence. The separate absent-Folder owner probe returns HTTP 503 after 2009 ms. The retained metadata does not identify a safely removable computation; no deadline, authorization reread, privacy rule or candidate assertion was weakened. Logs are under /home/administrator/.local/state/hexalith/test-runs/projects-tests-20261114-resume/candidate-final/supported-browser/.
  status: resolved
  resolution: Duplicate of open DW-80, which tracks acceptance of the same actual-owner multiple-Folder workload within the existing two-second deadline. Keep the failure evidence here and do not count a second open obligation.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-8-split-hexalith-projects-ui-contracts-from-contracts.md`
  summary: Diagnose the intermittent `ProposeNewProjectEndpointTests.Confirm_SeparatorFingerprintsDoNotCollideAndUnsafeVariantsAreRejected(field: "description")` failure (404 instead of 202 at `tests/Hexalith.Projects.Server.Tests/Queries/ProposeNewProjectEndpointTests.cs:587`).
  evidence: During the Story 6.8 post-review verification, a full Server.Tests run on a fresh in-memory `daprd` failed this one case (1 of 1407; `evidence/story-6-8-ui-contracts-split/tests/Hexalith.Projects.Server.Tests.intermittent-failure.{log,xml}`). The same patched tree passed 1407/1407 in three other full runs and 77/77 three times as an isolated class. Story 6.8 changes neither the test nor any Server code, and Server does not reference UI.Contracts. To settle it, reproduce under repeated full-assembly runs at baseline `6bea95a3` and trace which confirm-path guard returns the safe 404 (proposal lookup, fingerprint or timing).
  status: done 2026-12-12
  resolution: Traced the intermittent 404 to BuildProviderAsync seeding ProjectTenantAccessProjection.LastEventTimestamp from live DateTimeOffset.UtcNow while using SystemUtcClock: any 1-tick backward wall-clock skew causes TenantAccessAuthorizer (lines 91-95) to return MalformedEvidence/Future, which ProposeNewProjectEndpoint (lines 192-194) maps to 404 NotFound SafeDenial. Replaced live clock usage in ProposeNewProjectEndpointTests.BuildProviderAsync with FixedUtcClock while keeping the production fail-closed guard unchanged, and added Confirm_FutureTenantProjectionTimestampByOneTick_ReturnsSafeDenial404 proving the exact MalformedEvidence/Future -> 404 SafeDenial boundary (with zero writes) versus a 0-tick 202 Accepted control. Verified 10/10 consecutive Release package-mode runs (102/102 each, 0 failures, 0 skips).
  triage: A passing rereun does not identify which guard returned the original 404.

## Deferred from: code review of spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md (2026-11-15)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Confirm the Projects inventory signer's owning-maintainer capacity before DW-82 release/main integration.
  evidence: Review B1 is unverified medium: §E8 records session approval for four local targets and explicitly no external owner sign-off; the machine artifact uses owning-maintainer authority. Establish authentic module-owner capacity before release use; current local feature verification grants no release readiness.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Qualify the Projects live list vector against an explicit authenticated native fixture before DW-82 main integration.
  evidence: Review B4: projects.list.json invokes an offline vector asserting empty items and Unavailable, without a native setup that establishes those conditions; a healthy inventory can fail those assertions. Provide discriminating fixture data and live assertions; no live qualification is claimed by 6.6.
  status: done 2026-12-04
  resolution: At McpCli 46407cf252922dbcda080808ca3957c5c87152dd, LiveVectorTests uses NativeProjectsListSetup to seed through real Tenant commands and wait for authority. Owner Stories 5.13 and 5.21 record authenticated live Project list proof, including populated and denied native reads. DW-82 still owns green main integration.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Add the Projects native service, committed routes and signed read grants before activating its plan on McpCli main under DW-82.
  evidence: Review V1: LiveVectorTests.cs:15 enumerates all plans-current JSON, but AppHost Program.cs:96/appsettings and NativeFixtureIdentity.cs:22 have only EventStore/Tenants/Parties. The Projects plan cannot pass the default isolated native lane. §E11 explicitly defers McpCli main CI integration; publication and this topology prerequisite must both pass before integration.
  status: done 2026-12-04
  resolution: At McpCli 46407cf252922dbcda080808ca3957c5c87152dd, the native AppHost composes Projects and Workers, prepares the committed route bundle and supplies the signed Project read grants for live vectors. This closes the missing fixture topology only. DW-82 still owns green main integration.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Apply the 6.6 D8 missing-credential amendment to the official Story 6.6 acceptance criterion.
  evidence: `_bmad-output/planning-artifacts/epics.md:1522` still says "A missing credential fails before any query is sent." D8 (Jerome, 2026-11-15) amends it to: the Gateway rejects a call without a token (401, exit 2, no payload) before any Projects query executes. Only `epic-6-context.md:79` was updated; the implemented and tested behavior follows D8 (medium; second-pass review acceptance-auditor finding).
  status: done 2026-11-16
  resolution: 2026-11-16; final Story 6.6 review R3-B10 corrected epics.md to the approved Gateway 401, exit 2, no payload before Projects execution. Scoped diff/byte checks passed.

## Deferred from: code review of spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md (2026-11-16)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Regenerate the `tools/release-packages.json` EventStore.Contracts expectations after the merged EventStore 5.1.1 pin.
  evidence: `Directory.Packages.props:9` selects `HexalithEventStoreVersion` 5.1.1 (from `f9ec093e`, merged at `e228f185`). `tools/release-packages.json:27,44,63,78` still expect `Hexalith.EventStore.Contracts` 5.1.0, so a pack of the committed tree fails the exact dependency comparison. `e228f185` main CI is already red at "Validate package consumer references". This predates Story 6.6 and is the same drift class as DW-83. Every 6.6 receipt and the retained 2.0.0-story66.3 candidate were produced under 5.1.0. Owner: Projects build hygiene. Not a Story 6.6 gate.
  status: resolved
  resolution: 2026-11-23. spec-five-deferred-release-package-checks.md. The four packed nuspecs that depend on EventStore.Contracts match the current 5.4.0 expectation. The same pack exposed stale Commons.UniqueIds expectations in those four entries. They now match the emitted 3.0.2 dependency.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-6-inspect-projects-through-an-authenticated-cli-read-surface.md`
  summary: Align the Folders.Client and McpCli.Abstractions package cohort so Projects Server.Tests restores in Release/package mode.
  evidence: Story 6.6 resumed verification at Projects bf9f98969efa036fd60700c627e712b4375e654a fails before compilation with NU1109: Hexalith.Folders.Client 2.0.0 requires Hexalith.McpCli.Abstractions >=3.0.0, while Projects centrally pins 2.0.1. Exact command and raw result are retained in `evidence/epic6/6.6/review-pass4/verification.json` and `server-package-build.log`. The unchanged production cohort is separate from the seven test/documentation corrections; Debug/source build and all four new admission cases pass. Owner: Projects package/release maintenance (DW-82/DW-83 prerequisites). No package-mode success is asserted.
  status: resolved
  resolution: 2026-11-23. spec-five-deferred-release-package-checks.md. Audited Release restore resolved Folders.Client 2.0.1 with McpCli.Abstractions 3.0.0 from packages, and Server.Tests built with that pair.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Bind released read-cutover evidence to intrinsic running application, contract and dependency fingerprints before production adoption.
  evidence: The source-only gate compares receipt identity with operator-supplied startup configuration; retaining both an old receipt and its old configuration after binary replacement can still qualify. Current local proof verifies exact source hashes, and no deployed acceptance is claimed.
  status: done 2026-12-12
  resolution: Added `ProjectsReadIntrinsicIdentity` (`src/Hexalith.Projects.Client/ProjectsReadIntrinsicIdentity.cs`) capturing the compiled `HexalithProjectsGeneratedArtifacts.ContractSpineSha256`, embedded 40-hex Git revision from the running entry/client assembly, and SHA-256 image fingerprints of the entry assembly plus core read-cutover dependency assemblies (`Hexalith.Projects.Client`, `Hexalith.Projects.Contracts`, `Hexalith.EventStore.Client`, `Hexalith.EventStore.Contracts`). Updated `ProjectsReadRouteSelection.Create` to verify receipt `sourceRevision`, `contractHash` (for `Supported`), and `dependencyFingerprints` against the intrinsic runtime identity (with an injectable overload for deterministic tests), failing closed with bounded refusal reasons when a stale receipt matches stale startup options. Verified in CI Release package mode: `Client.Tests` (191/191), `UI.Tests` (313/313), and `Server.Tests` `ReadCutoverTests` (41/41) passed with 0 warnings and 0 errors.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: DW-85 owns current Folder owner/RTI admission for context/setup/explain together with supported Refresh.
  evidence: Baseline c6541a3 consumes persisted Included Folder evidence; delivered 6.2/6.3 explicitly defer sibling ACL fan-out. A later owner revocation is not observed by those persisted reads until owner-backed evidence is integrated.
  status: resolved
  resolution: Duplicate of open DW-85. Supported Refresh and current Folder owner/RTI evidence remain open there. This is a tracking reconciliation only.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Recheck retained attachment candidate linkage against the final authorized Project Folder.
  evidence: The unchanged retained attachment path scores original reference-index matches after rereading detail, whereas supported advisory rechecks the new Folder relationship. A change between discovery and final authorization can retain an obsolete suggestion.
  status: done 2026-11-22
  resolution: 2026-11-22. spec-five-deferred-read-cutover-followups.md. The retained resolver requires the finally authorized Project Folder to match the discovery row and the reauthorized attachment input. The regression changes the binding during the last Folder owner read and verifies that only the still-matching Project is returned.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Preserve existing Open timeout/unavailable feedback in ProjectDetailSource.
  evidence: The baseline and current source replace any missing Open payload with safe_denial even when ProjectReadQueryClient supplied more precise safe feedback.
  status: resolved
  resolution: 2026-11-22. spec-five-deferred-project-read-outcomes.md. The detail source preserves the read client feedback on an absent Open payload. Tests cover unavailable and timeout responses, empty success, denied or mismatched payloads, and no dependent reads.

## Deferred from: code review of spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md (2026-11-16)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Bind the read-cutover startup gate to the actual evidence identity and per-cell proof (extends the intrinsic-binding entry above).
  evidence: Code review 2026-11-16 pass 1: `review-01/read-cutover-final.json` labels `sourceRevision` `981ceef1` (docs-only commit; the cutover source landed in `e8fe8141`, whose files match all 144 manifest hashes), so activation requires declaring a revision that contains none of the running code. All 77 cases and 7 legacy slices bind to the single matrix test `SupportedProjectGatewayHttpTests.NativeConversationMembershipUsesTheRealGatewayOwnerAndPersistedNativeSource`; `ProjectsReadRouteSelection.ValidateNativeReceipts` checks name membership only, and `ProjectReadCutoverGate.CanActivate` accepts `contractParity`/`identityCompatibility` flags without checking `contractParityProof`. Severity medium. Release/adoption obligation; not a 6.7 source gate.
  status: done 2026-12-12
  resolution: ProjectReadCutoverGate.CanActivate now requires valid contractParityProof and identityCompatibilityProof objects and distinct per-cell nativeTestName bindings across all 77 cells; CanRollback requires distinct per-slice nativeTestName bindings across all 7 legacy slices; ProjectsReadRouteSelection.ValidateNativeReceipts verifies all cell/slice, contractParityProof (nativeTests and hostNativeTest), and identityCompatibilityProof (nativeTests and optional currentUlidNativeXmlHash) tests against passing native xUnit XML receipts and rejects single-test aliasing. Client.Tests (183/183), PrimaryReadRoutingTests (12/12), and ReadCutoverTests (40/40) passed in CI Release package mode with 0 warnings and 0 errors.
  triage: Related to the intrinsic application binding note above, but this remains open for its additional per-cell proof requirements.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Publish the EventStore and Conversations owner APIs that Story 6.7 consumes before Projects package-mode (CI/Release) builds.
  evidence: `QueryResultContractAttribute` and `TypedGatewayQueryEmitter` exist only at untagged EventStore `0be0c922` (`git describe`: `v5.2.0-6-g0be0c9228`); cached 5.1.1 and 5.2.0 Contracts DLLs lack the type, and `Directory.Packages.props:9` pins 5.1.1. Projects.Contracts queries (`GetProjectQuery.cs:15` etc.), `ProjectsSupportedReadClient` and `ProjectsRuntimeCatalogDeclarations.QueryResultType` therefore cannot compile with `UseHexalithProjectReferences=false`. Server also needs the Conversations `f1a2b3da` APIs (`GetConversationQuery.NativeMembershipOnly`/`AdvisoryMetadataOnly`, `NativeMembershipPurpose`, `ConversationDetailResult.ReadPurpose`). Main CI run 43945387197 stopped earlier at the workflow-policy step, so the build job did not observe it. Severity high. Owners: EventStore and Conversations release maintainers with Projects release maintenance (DW-82/DW-83 cohort). Publication is outside the 6.7 scope.
  status: resolved
  resolution: 2026-11-23. spec-five-deferred-release-package-checks.md. The owner APIs have shipped in EventStore 5.4.0 and Conversations 2.1.0. Restored client and contract archives matched NuGet.org bytes. The production Server and Server.Tests compiled against these packages, and the 39 ReadCutoverTests cases passed in Release.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Replace the hand-mirrored Folders v1 read DTOs with an owner-generated v1 read client.
  evidence: `FoldersV1ProjectReadDirectory` plus `FoldersV1ReadLifecycle`/`FoldersV1ReadPermissions`/`FoldersV1ReadFreshness` hand-build `api/v1/folders/{id}/lifecycle-status` and `/effective-permissions` and hard-code owner vocabulary because the generated Folders client targets the non-routed v2 candidate. Any owner v1 change silently degrades Projects Folder evidence. Severity medium. Owner: Hexalith.Folders (generated v1 client or routed v2), then Projects adoption.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Confirm the CutoverMatrix callers independently prove what ReadCutoverComparator delegates (unverified, medium).
  evidence: `ReadCutoverComparator.Compare` replaces cursor-evidence comparison with two caller-supplied `TransportCursorAssertions == true` flags, skips physical-address validation when both sides are null, and assumes D2 mappings are already applied; `IsApprovedUnavailablePair` relies on caller booleans for nondisclosure and D6 conditions. Settle in code review pass 2 (tests) by checking `SupportedProjectGatewayHttpTests.CutoverMatrix.cs` sets those flags only after independent scope/boundary/expiry and address assertions.
  status: done 2026-11-24
  resolution: The native fixture now derives per-transport cursor outcomes, checks exact persisted physical addresses independently of the key builders, and requires the exact approved unavailable pair with the closed retained problem body. The assertion uses the existing required-evidence-unavailable reason for missing or unavailable native membership. All 77 authenticated comparison cells passed with no skips.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Test the Conversations owner refusal of ambiguous tenant/subject claims.
  evidence: `references/Hexalith.Conversations/src/Hexalith.Conversations.Server/Api/ConversationReadApi.cs:454-456` (commit `f1a2b3da`) now refuses conflicting `tid`/`tenant_id` or `NameIdentifier`/`sub` values and accepts `sub` alone; no Conversations or Projects test covers it. Severity medium. Owner: Hexalith.Conversations test suite.
  status: done 2026-11-24
  resolution: Actual native HTTP accepts sub without a caller header, refuses conflicting tenant or subject claims, and refuses caller-header-only identity before owner or projection reads. All seven focused admission cases passed. Local Hexalith.Conversations commit 5af2eda3b08694b480505168d333c72aa2d03204.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Test the EventStore correlation-header restore after an exception handler clears headers.
  evidence: `references/Hexalith.EventStore/src/Hexalith.EventStore/Middleware/CorrelationIdMiddleware.cs:32-35` (commit `0be0c922`) restores `X-Correlation-Id` via `Response.OnStarting`; `CorrelationIdMiddlewareTests` has no started-response or cleared-header case. Severity low. Owner: Hexalith.EventStore test suite.
  status: done 2026-11-24
  resolution: Actual Kestrel exception handling clears response headers and the middleware restores the supplied or generated correlation ID at response start. All seven targeted Release/package cases passed. Local Hexalith.EventStore commit 204cc0eb990e3bfa7d806eeb9a84fcdfd9252d9f.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Migrate or retire the in-repo Hexalith.Projects.Cli and Hexalith.Projects.Mcp v1 read consumers broken by the Story 6.7 cutover.
  evidence: `ProjectsCliApplication` (`:96` list, `:121` describe, `:222` warning scan, `:532` re-evaluate), `ProjectsMcpResourceReader` (`:98`, `:248`, `:270`, `:398`, `:420`) and `ProjectsMcpCommandService.ReevaluateAsync` (`:211`) call the four-argument overloads, which now send `inspectDescriptiveMetadata=false` (safe 404) or no `conversationId` (503). Their tests mock `IClient` and still pass. Severity high. Decision 2026-11-16 (Jerome): document and defer. Reason: Obsolete per-module CLI/MCP surfaces superseded by McpCli; limited to safety/continuity fixes and retired under the McpCli migration plan.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Remove the 2N+1 unbounded authorization fan-out from the retained legacy list.
  evidence: `ProjectsDomainServiceEndpoints.cs:1793-1821` calls `AuthorizeReadAsync` (Tenant-access authorization plus detail read) per row before and after the inspection audit, then `AuthorizeListAsync` again; the legacy list is unpaged. Suggested design: one fresh list-level Tenant authority with per-row detail/final checks, or a row cap failing Unavailable. Severity medium. Decision 2026-11-16 (Jerome): defer. Reason: Rollback-only legacy path; the per-row recheck preserves the E2 stale-authority guarantee; optimize before any production rollback drill.
  status: done 2026-11-24
  resolution: Bound retained list authorization to 200 Tenant-scoped discovery rows. Explicit inspection authority is checked before discovery. Above the limit the standard metadata-only 503 is returned before any detail check or audit. Eight HTTP list regression cases passed, including the complete authorized 200-row list and no detail lookup for 201 rows.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Use a consistent authorized detail version for retained list/advisory discovery metadata.
  evidence: R2-B2; Original-baseline list and Conversation resolver authorize detail separately but still emit discovery-row name/lifecycle. The current cutover retains that pre-existing behavior; reject or refresh inconsistent versions in follow-up.
  status: resolved
  resolution: 2026-11-22. spec-five-deferred-project-read-outcomes.md. The retained list audits and returns metadata and freshness from the authorized detail and rechecks the lifecycle against that snapshot. Retained Conversation scoring uses the final authorized detail. Both paths withhold mismatched or invalid detail. Discovery coverage remains separately tracked.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Define retained versus supported advisory equivalence above the supported 200-Project discovery limit.
  evidence: R2-B5; Both limits predate Story 6.7. The fixed 77-cell source matrix does not execute a 201-Project population; retain actual incomplete/retained outcomes and obtain any additional normalization decision rather than inventing an error-to-empty pair.
  status: done 2026-12-04
  resolution: The existing closed D2 normalization does not give parity credit for exhausted discovery. Actual 201-row cases record a retained Conversation 503 and a retained Attachments candidate versus supported 200 with incomplete, null result and no candidates. The 200-row controls retain the same authorized candidate. Release package build passed with no warnings or errors, and all 130 relevant tests passed with no skips. See [R2-B5 verification](spec-r2-b5-advisory-discovery-limit-comparison.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Remove the pre-existing dependency-audit suppression from the release-packaging helper.
  evidence: R2-B7; scripts/_pack_release_packages.py already passes NuGetAudit=false in committed release-tooling work. The Story 6.7 Debug verification preserves audits; release-tooling repair must remove that override and retain actual audit failures.
  status: resolved
  resolution: 2026-11-23. spec-five-deferred-release-package-checks.md. The pack helper now inherits the repository audit policy. A regression exercises the generated pack command and verifies that the first pack failure stops the helper.

## Deferred from: code review of spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md (2026-11-22)

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Account for the Story 6.7 feature and approved legacy behavior change in release versioning and notes.
  evidence: Pass 3; the Story 6.7 source landed only in `e8fe8141` and `329ddd1e` ("build: sync local changes via /pushall"). They add public IClient metadata overloads and change retained v1 list/open (explicit audited inspection) and context reads (named Conversation). Conventional-Commit release tooling will neither bump the minor version nor record the behavior break from these commits. Severity medium. Owner: the release that first ships the cutover.
  status: done 2026-11-24
  resolution: Projects v2.0.0 already contains both Story 6.7 source commits. Added version-specific upgrade notes for the typed supported client and the retained inspection and named-Conversation requirements, including the Context Refresh overload. Verified the behavior against the generated IClient in the published tag.

- source_spec: `_bmad-output/implementation-artifacts/spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md`
  summary: Restore managed AppHost E2E UI coverage under the read cutover.
  evidence: Pass 3, decision 4; the scheduled "Run managed AppHost E2E suite" step failed on 2026-11-21 and 2026-11-22. The readiness probe and list/open helpers now opt into audited descriptive inspection. Most UI specs (maintenance, lifecycle, reference health, resolution trace, console shell, audit, inventory detail, accessibility) exercise the legacy inspector, which only the LegacyRollback page renders; the supported `/inspect/` pages lack those sections, and the lane cannot select LegacyRollback or Supported without evidence bound to its exact revision. Severity medium. Owner: the work that gives the managed lane a real read mode or retires the legacy inspector (Epic 8).
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-read-cutover-followups.md`
  summary: Establish a coherent Project detail and authorization observation for retained attachment disclosure.
  evidence: The final authorization pass captures Project detail before EventStore and Dapr policy validation. A later commit to the detail projection can leave that snapshot behind the owner state at response time. The resolver now checks the observed final Folder and lifecycle; a stronger cross-store guarantee needs its own design and deadline evidence.
  status: done 2026-11-24
  resolution: Only the Projects selected for disclosure are reread after the final authority checks under the original deadline. Changes to identity, sequence, lifecycle or Folder binding produce retryable Unavailable. Focused HTTP tests cover detail changes during final Project and Tenant authorization, the final Folder recheck and a blocked last read.

## Deferred from: code review of spec-five-deferred-project-read-outcomes.md (2026-11-22)

- source_spec: `_bmad-output/implementation-artifacts/spec-five-deferred-project-read-outcomes.md`
  summary: Align retained discovery coverage with the authorized Project detail when projections disagree.
  evidence: The retained list prefilters candidates by discovery lifecycle. The retained Conversation route prefilters by explicit linkage or discovery name to keep exact authorization and owner reads bounded. A newly matching Project whose discovery row has lagged can remain outside either candidate set. A coverage repair must preserve the existing owner budget and the exact-authorization boundary.
  status: done 2026-11-24
  resolution: Retained List applies lifecycle to authorized detail after bounded Tenant discovery. Retained Conversation evaluates the authoritative link or authorized detail name within the 200-Project cap and reserves Folder owner checks for matches. Focused HTTP tests cover reverse projection disagreement, a missing linked list row, denied or nonmatching Projects, and 200/201-row limits.

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Qualify Conversation-start projection persistence in the isolated browser topology.
  evidence: The browser fixture grants named projection callbacks but attaches only the shared state and pub/sub components. The pre-migration fixture had the same gap. Bind the named Conversation-start store to Projects in that fixture and observe its persisted result after admitted delivery.
  status: done 2026-12-03
  resolution: The isolated AppHost binds the named Redis setup store only to Projects. Authenticated create and archive delivery persisted the expected row at source sequence 3 with matching timestamps and lifecycle, SHA-256 ae9cbe9ad5278c886f1815e413e79d76208127e75dd1672c60045bbf7bd69946. The live proof used a temporary correction to the Builds source mapper. Twelve AppHost profile tests and 29 catalog guards passed. The later browser smoke failed its separate protected-detail assertion.

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Diagnose intermittent Folder owner unavailability during fresh paging after full Project replay.
  evidence: The prior full-replay lane rebuilt all four Projects and rejected the stale cursor, then received FolderUnavailable on a fresh second page. The isolated rerun at 5025fde60965b77b4e7a5662b26ce31867a8b4c3 passed fresh paging and the remaining replay assertions. Retain the owner operation deadlines and distinguish a Folder dependency failure from a paging gap in the diagnostics.
  status: done 2026-12-04
  resolution: The retained native failure receipt (`38f8cf9db253771c469542713ade91b588b271ca7a0696926b940b806a871bac`) and sanitized page observations show Folder visibility unavailable before cursor decode, not lost Project rows. The shared source and package two-Tenant paging oracle now reports admission separately from a gap or duplicate on a Complete page. No retry, deadline or acceptance change. The lower-level owner failure is unknown. See [fresh replay paging diagnosis](spec-dw-63-diagnose-fresh-replay-paging.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Declare the projects-conversation-start-setup state component for the published Projects composition.
  evidence: Projects always registers ConversationStartSetupProjectionHandler, which writes to that fixed store, but only the ordinary run-mode catalog, the supported-read profile and the package fixture declare the component. The pre-DW-63 baseline declared it only in the supported-read profile, so the publish gap predates DW-63. module/README.md lists it as a runtime prerequisite.
  status: done 2026-12-03
  resolution: Standard publish mode now binds the Redis setup store only to Projects and publishes a scoped Dapr component file beside the Aspire manifest. The manifest references that file, which carries the configured Redis host and the required key prefix. See [DW-63 published Conversation-start store](spec-dw-63-declare-published-conversation-start-store.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Cover the advisory original-admin-flag refusal in the package-mode CI lane.
  evidence: ProjectAdvisoryQueryExecutor.cs:72 refuses an SDK-normalized envelope whose original administrator flag was true. Its only test, SupportedProjectAuthorityHttpTests.AdvisoryQueryRefusesAnUnverifiedBoundAdministratorFlag, compiles only with HEXALITH_SOURCE_FIXTURE. VerifiedQueryCaller has a private constructor, so a package-mode test needs an SDK test seam or a package-mode caller-bound host harness.
  status: done 2026-12-03
  resolution: Package-mode Server.Tests now exercises the real SDK /query endpoint, normalization and Projects HTTP response policy. An originally true, unverified admin flag returns 400 InvalidEnvelope with no payload, owner calls, discovery reads or writes even after the SDK clears it. The original-false control returns a candidate. All 156 package-mode advisory tests passed, and a disposable normalized-only mutation failed the refusal test as expected.

## Deferred from: code review of spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md and the 7.1-P2 EventStore G-1 slice (2026-11-25)

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Settle whether the Projects executable needs the human authority receipt signing key in its declared secrets.
  evidence: Review finding B8, unverified. All three AppHost profiles pass Authentication__HumanAuthorityReceipt__SigningKey to Projects, but module/hexalith.module-manifest.v2.json integration.secrets lists only APP_API_TOKEN, WorkloadIssuer:ClientSecret and BoundStreamRead:PrivateKey. A grep finds the key read by the EventStore gateway (CommandsController) and no Projects Server source. Settle it by checking whether the Projects executable or its SDK reads the key; if it does, a deployment built from the declaration lacks it (medium), otherwise remove the Projects environment entry.
  status: done 2026-12-03
  resolution: Projects does not sign or verify human authority receipts. EventStore signs for the Folders audience. Projects-owned ordinary, isolated, supported-read and package fixture compositions retain the key only on the gateway and the actual Folders verifier. The manifest correctly omits this key from Projects. Five Debug/source AppHost model cases, both actual Release package AppHost model cases and the package credential smoke passed. The package fixture Release build passed with no warnings or errors. PlatformLocalProfile remains an independently owned binding.

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Verify that Durable Task rows written before the failure count existed load and resume under the new candidate.
  evidence: Review finding VG-4 (pre-verified). DurableTaskProgress adds a persisted attempt count (Attempts) with new IsConsistent rules, and every test writes rows with the new types, so no fixture reads old-format JSON such as a WaitingForDependency row with a pending step. Belongs with the EventStore G-1 rollback item in references/Hexalith.EventStore/docs/architecture/g1-durable-task-scope-decision.md.
  status: done 2026-12-03
  resolution: EventStore 783ec11917b4f4c455a032c2896431d815fb81ed restores an unmodified pre-budget row through a real Redis and Dapr restart. The replacement worker fences the previous lease and recovers the committed owner receipt without a duplicate effect, reaching Succeeded at fence 2. All 83 focused lifecycle tests and eight native cases passed.

## Deferred from: DW-63 live requalification

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md`
  summary: Diagnose an intermittent HTTP 500 on the protected full-prefix Project rebuild.
  evidence: At Projects `928f66f552c041efa306a445587a6ae9a9fb5486` with its tracked gitlinks, three rebuilds completed and the fourth `POST /project/rebuild/v1` returned HTTP 500 without a durable outcome. The same source passed all four rebuilds and the persisted replay assertions on one standalone retry. The first run preserved preexisting resources. The retry removed its own resources and exited 1 when two preexisting containers disappeared. The DW-63 spec records the native receipt hashes and paths. The cause of the 500 is unconfirmed.
  status: done 2026-12-12
  resolution: Forensic exclusion confirmed that `DomainProjectionDispatcher.RebuildAsync` / `PrepareRebuildBatchAsync` catches handler and batch-store exceptions and returns HTTP 200 `Indeterminate / handler-failure` (verified by `PrepareRebuildHandlerFailureReturnsIndeterminateOutcomeInsteadOfEscapingAsHttp500`), so an HTTP 500 without a durable outcome on `POST /project/rebuild/v1` originates outside `ProjectReadProjectionHandler` (Dapr sidecar invocation/transport failure or pre-dispatch host middleware). Independently fixed the latent null-dereference in `ProjectReadProjectionHandler.PrepareRebuildAsync` via `MergeRebuildIndex` (`existingIndex?.LastVerifiedAt ?? rebuilt.LastVerifiedAt`) with empty-index `GlobalPosition <= 0` unit coverage (`SupportedProjectProjectionTests` 61/61). Added allowlisted, payload-free non-200 HTTP failure diagnostics (`SupportedProjectReadHttpFailureMetadata`: `statusCode`, validated `contentType`, Dapr `ERR_*` `errorCode`, closed RFC 7807 `problemTitle`, `contentLength`) wired into `RequireProjectionAttemptAsync` in both `SupportedProjectReadDistributedFixture.cs` and `PackageReadFixture.cs` (`SupportedProjectReadEvidenceTests` 108/108), and extended `safe_log_facts` in `tools/qualification/run_supported_project_reads.py` with allowlisted `daprErrorFacts` extraction and payload/token redaction (`test_supported_project_reads_launcher.py` 170/170).

## Deferred from: code review of the 7.1-P2 G-2 correction candidate (2026-11-26)

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Decide how callers retry an owner safe-denial 503 that the aggregate actor records as a terminal idempotent result.
  evidence: Review findings ECC-3 and BHC-5 (medium). `references/Hexalith.EventStore/src/Hexalith.EventStore.Server/Actors/AggregateActor.cs:1540-1546` completes `DomainServiceSafeDenialException` through `CompleteTerminalAsync`, so a retry with the same MessageId replays the 503 after the freeze lifts. The shared gateway and the Folders host both report `retryable: true`. The EventStore owner chooses between non-terminal recording of 503 denials and a client action that requires a new MessageId.
  status: open
- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Add EventStore tests for the domain-service invoker's safe-denial gate.
  evidence: Review finding BHC-7 (medium, pre-existing). `DaprDomainServiceInvoker` raises `DomainServiceSafeDenialException` only for domain `folders`, statuses 401, 403, 404 or 503, and the exact `X-Hexalith-Authorization-Denial: v1` header. No EventStore test references that header.
  status: done 2026-12-03
  resolution: EventStore 3249a3be425894b541cdd802f4737f69d817e163 covers exact Folders status and response-header admission, near misses, unread failure bodies, and unchanged successful responses. All 74 invoker tests passed, including 21 new cases.
- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Retire the Folders host's `FoldersDomainServiceSafeDenialExceptionHandler` once Folders consumes an EventStore release with the shared handler.
  evidence: Review finding BHC-9 (medium). `references/Hexalith.Folders/src/Hexalith.Folders.EventStore/Program.cs:22` registers the Folders copy before `AddEventStore()`, so it handles denials in that host. The two copies already differ in their aborted-response guard and serializer path. Folders builds against released EventStore 5.6.0, which lacks the shared handler.
  status: done 2026-12-04
  resolution: Folders a4d569e8f68b98f53a97b587f5c103debfcfe84e delegates writable command denials to the shared handler from released EventStore 5.8.0. The separate Folders projection-query 503 and no-write behavior for aborted or started responses are unchanged. The reviewed Release package build passed with zero warnings and errors, and all 232 gateway tests passed without skips. The native XML SHA-256 is cf98cc439011a585ebe9655a61347c7accd4c91e8ce50e95ffcece6cd83c22ff. The Projects gitlink remains unchanged.

## Deferred from: 7.1-P2 package acceptance review (2026-11-26)

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Align the Projects source and package AppHost catalog composition with the Folders owner assembly split.
  evidence: Both fixtures enroll Folders Server for declarations now in Folders Contracts. The package fixture also uses Server as the adapter assembly. The metadata test already reads Contracts but does not start either composition. P2-BH1, P2-EC3 and P2-EC4.
  status: done 2026-12-03
  resolution: The supported-read and package AppHost code load Folders Contracts and a separate EventStoreExtensions adapter. Projects 9e9c69c18f18fc00446abceaa96a2baab7b24d49 verifies the actual-owner package composition and declaration digests. Its two focused native classes passed 13/13.

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Verify type-specific identity validation for typed rejection events during Projects replay.
  evidence: ValidateReplayRejection checks Tenant and Project when supplied, so an object with neither can advance replay for ProjectSetupUpdateRejected. Preserve rejection formats with genuinely optional identity. P2-BH9 and P2-EC5.
  status: done 2026-12-03
  resolution: Replay now rejects missing, malformed, duplicate or wrong-stream identities for typed rejection events, preserving genuine optional identities. A valid rejection advances the sequence without changing the reconstructed Project. See [P2-BH9 and P2-EC5](spec-p2-bh9-validate-replay-rejection-identity.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Use the same committed declaration for source-pinned candidate and published package validation.
  evidence: validate_packages reads the working tree when no module_manifest is supplied. Publication passes the manifest from the exact Git commit, so a dirty candidate can produce mismatched decisions. P2-BH10.
  status: done 2026-12-03
  resolution: Candidate validation now reads the declaration from its explicit source SHA or resolved HEAD, using the same immutable Git object lookup as publication. Tests cover dirty declarations, replaced objects, and missing committed declarations. See [P2-BH10](spec-p2-bh10-validate-committed-package-declaration.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Exercise the refused ordinary startup with partially surviving owned resources.
  evidence: Unverified medium risk. record_refused_ordinary_startup accepts the named pre-build refusal after process censuses and records absence without a container census. Establish whether the refused path can leave one process role or an owned container. P2-BH11 and P2-EC6.
  status: done 2026-12-03
  resolution: Projects 8f091dec429ccd635cc4f82d9fa5ce0779ca9380 verifies an exact owned-container census and rejects surviving owned processes. The four RefusedOrdinaryStartupTests cover the missing graph, surviving sidecar and exact container cleanup cases.

- source_spec: `_bmad-output/implementation-artifacts/spec-7-1-p2-qualify-durable-task-and-folder-provisioning.md`
  summary: Assert the committed prefix sequence when DW-63 Projects replay returns a truncated failure.
  evidence: The truncated callback branch returns LastAppliedSequenceNumber from the valid prefix, but existing assertions cover failed status and null state. Removing the lastApplied argument still passes those assertions. P2-VG3.
  status: done 2026-12-03
  resolution: The processor regression now requires a conflict result with last applied sequence 1 and no state for a two-event history truncated after its valid first event. See [P2-VG3](spec-p2-vg3-pin-truncated-replay-prefix.md).


- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host-2.md`
  summary: Update `PackageActualOwnerInfrastructure.Add` to load `Hexalith.Folders.Contracts.dll` for `folderOwner` (keeping an adapter-bearing Folders assembly for `folderAdapters`) and add a test validating its declared Folders artifacts against `CompiledRouteCatalogDeclarations.Read`.
  evidence: Review findings BH-1 and VG-1 (pre-verified, pre-existing from Folders `v2.2.1` `bf60ba51`). `tests/Hexalith.Projects.PackageFixtures.AppHost/PackageActualOwnerInfrastructure.cs:65-66` still loads `Hexalith.Folders.Server.dll` for `folderOwner`, which throws `RouteCatalogUnavailableException` under `Projects:PackageFixtures:Mode=actual-owner`, and neither `PackageOwnerArtifactSelectionTests` nor `PackageOwnerMetadataTests` executes `PackageActualOwnerInfrastructure.Add`.
  status: done 2026-12-03
  resolution: The actual-owner AppHost model test verifies the existing Folders Contracts and separate EventStoreExtensions assembly binding, matches declaration digests against the emitted catalog, and resolves every exact declaration to the Folders receiver and method. The focused package-mode build and all 13 native cases passed with the temporary EventStore 5.8.0 override. See [BH-1 and VG-1](spec-dw-63-package-folders-catalog-assemblies.md).

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host-2.md`
  summary: Diagnose the transient `full-replay` startup flake where `SupportedProjectReadDistributedFixture.MetadataAsync` fails with `The real protected query catalog is unavailable.`.
  evidence: Review finding BH-6. During DW-63 qualification on `d5dfcda5` + runner fixes, `full-replay` attempt 1 failed in `SupportedProjectReadDistributedFixture.MetadataAsync` (`line 1533`) with `The real protected query catalog is unavailable.` (`live/full-replay-attempt1/distributed.xml` SHA-256 `8cc7491e1f3022355a582b6c3da28252f1417a1f9733a2b409f3afb0e1d89111`) and passed on its single retry (`live/full-replay/distributed.xml` SHA-256 `c0d6ce55d6dba60afaf4e2c46ac291e31f2e7a55c03b3241b37d838b4d33eb92`).
  status: done 2026-12-12
  resolution: Extracted `ProtectedCatalogMetadataProbe.ReadAsync` (`tests/Hexalith.Projects.Integration.Tests/ProtectedCatalogMetadataProbe.cs`) and wired it into `MetadataAsync` in both `SupportedProjectReadDistributedFixture.cs` and `PackageReadFixture.cs` (propagating caller `CancellationToken` through `InvokeWorkloadAsync`/`InvokeCatalogAsync`). Transient startup/sidecar 5xx responses (`500`, `502`, `503`, `504`) are retried with bounded linear backoff honoring caller cancellation and succeed on recovery; deterministic 4xx responses (`400`, `401`, `403`, `404`) fail fast without retry; exhausted retries and 4xx failures report exact attempt count, HTTP status, and allowlisted payload-free `SupportedProjectReadHttpFailureMetadata` (`contentType`, Dapr `ERR_*` `errorCode`, RFC 7807 `problemTitle`, `contentLength`). Verified in CI Release mode (`SupportedProjectReadEvidenceTests` 115/115 passed, 0 warnings, 0 errors).
  triage: A passing retry does not establish the catalog startup failure's cause.

## Deferred from: DW-114 Platform enrollment review

- source_spec: `spec-dw-114-use-platform-workload-enrollment.md`
  summary: Publish the reviewed Platform enrollment change and advance the Projects Platform gitlink when authorized.
  evidence: The current qualification binds the Platform working-tree overlay. A fresh Projects checkout still selects the previously recorded Platform revision until the owner publishes and pins the change.
  status: done 2026-12-04
  resolution: Platform 11c1f7337fb566951293eb3ac8153d660f732d48 was published to Platform main and is an ancestor of the existing Projects Platform pin 96254731bb8f13cd984e4347f37822157ae4aa4c. The pinned source bytes match both retained enrollment source hashes. No gitlink changes were needed and DW-77 release alignment remains open.

## Deferred from: Story 7.2 isolated SDK review

- source_spec: `_bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md`
  summary: Qualify the governed Setup task against EventStore's three AD-12 Durable Task primitives and task-backed sibling authorization.
  evidence: The isolated batch guards task generation and Project version after rechecks using test-only `ProjectSetupTaskStore` and `ProjectSetupCommitFence`/`ProjectSetupCommitEffect` read-model stream rewrites. Reconciled on 2026-12-26 by `docs/adr/durable-task-commit-boundary.md` (commit `8181f13c`): cross-service 2PC / cross-owner CAS is explicitly rejected per AD-12. Projects' `completionRead` seam landed in `3fce28a9` (`spec-setup-completion-read.md`) and active `"Open"` Conversations lifecycle enforcement landed in `8181f13c`. Remaining governed qualification requires EventStore's three minimal primitives (bounded private intent on `DurableTaskAdmissionState` CAS, `ExpiresAt > now` lease-expiry enforcement, bounded O(1) `{taskId}/step/{number}` expected-version submit + `Committed | Absent | Rejected | Unresolved` lookup), task-backed original-actor `Allowed | Denied | Unavailable` pre-commit checks at Folders and Conversations, and Platform/Builds `durable-story-7-2` runner enrollment with matching G-6 proof before deployment. Review L1-BH-2, L1-BH-3, L1-EC-3, L1-EC-7 and L1-EC-8 (reconciled to AD-12 in `docs/adr/durable-task-commit-boundary.md` and `evidence/epic7/7.2-governed-qualification-preflight.md`).
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md`
  summary: Reconcile committed Setup when the authorized projection advances beyond the exact expected version.
  evidence: A later head with matching values cannot prove exact-version confirmation. The isolated path deliberately withholds success. Story 7.15 can qualify authorized historical confirmation or operator recovery. Review BH-8.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md`
  summary: Qualify the governed Setup audit query and task-transition facts in Story 8.1.
  evidence: The fixture asserts one safe credential-kind mutation fact from the persisted stream. It does not enroll task admission, terminal or denial facts or an authoritative audit-history check binding each mutation to its stream rather than global position. Review BH-10, BH-11 and L1-BH-12.
  status: open

- source_spec: `_bmad-output/implementation-artifacts/spec-7-2-update-project-setup-idempotently.md`
  summary: Qualify an aggregate safe omission reason for optional configured references without owner proof.
  evidence: An unverified optional Include must never disclose its configured ID. The governed context lane should prove an aggregate omission can be represented without that disclosure. Review L1-BH-8.
  status: done 2026-12-03
  resolution: Supported admission omits unproven optional references and reports `Partial` with the existing `optional-omission` reason and context-refresh action. It removes the unproven identity from reference and diagnostic collections. Exact owner evidence still admits an eligible reference. This verifies the isolated SDK behavior, not production release acceptance. See [L1-BH-8](spec-l1-bh8-report-safe-reference-omissions.md).

## Deferred from DW-48 review

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-48-prove-conversation-start-source-freshness.md`
  summary: Qualify authenticated selected-route replay and guard activation from an existing Projects setup checkpoint.
  evidence: The ordinary operator replay has a source sequence but does not publish a guarded native receipt. An enrolled-host run must prove selected setup replay and preserve the independent project-reads store and recovery path before DW-48 closes.

- source_spec: `_bmad-output/implementation-artifacts/spec-dw-48-prove-conversation-start-source-freshness.md`
  summary: Qualify first-owner bootstrap for new Projects after setup proof enrollment.
  evidence: EventStore's initial-owner protocol is single-event only. A full-replay setup projection cannot infer currentness at its first ordinary checkpoint. Prove an authorized bootstrap to a committed owner receipt or an approved explicit recovery path.
