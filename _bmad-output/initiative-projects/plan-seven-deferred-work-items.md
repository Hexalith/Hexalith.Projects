---
title: 'Implement seven prioritized actionable deferred-work items'
type: chore
ticket: ''
created: '2026-12-12'
status: built
baseline_revision: '86e6c0f48c80ea1ec7e85860a69b2365a131aacc'
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran:
  - quick
review_loop_iteration: 0
context:
  - AGENTS.md
  - _bmad-output/implementation-artifacts/deferred-work.md
  - docs/read-cutover.md
  - docs/projection-catalog.md
  - docs/payload-taxonomy.md
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `_bmad-output/implementation-artifacts/deferred-work.md` retains 40 open/unmarked entries, including locally actionable Projects gaps in restricted projection callbacks (DW-97), read-cutover evidence and intrinsic fingerprint binding (L1860, L1835), durable BMAD legacy cleanup recovery (L572), intermittent proposal-confirmation 404 determinism (L1790), and integration rebuild/metadata failure diagnostics and retry safety (L1991, L2052).

**Approach:** Implement seven independent, locally actionable deferred-work items strictly in priority order (`critical` → `high` → `medium` → `unspecified`, ledger order within each tier), delegating each item's full implementation and focused verification to a dedicated subagent, marking each completed item `done` in `_bmad-output/implementation-artifacts/deferred-work.md`, and committing each item separately with a commitlint-validated Conventional Commit referencing the item.

**Success Signal:** One prerequisite `NU1903` security-pin commit (`Microsoft.Bcl.Cryptography` `11.0.1`) followed by seven distinct, verified local commits on `main` (each referencing its deferred-work item and updating its ledger entry to `done`), green Release package-mode builds and test suites across all affected .NET and Python suites, zero weakened security/audit/cutover gates, `references/Hexalith.EventStore` left untouched and unstaged, and a complete report of completed hashes, skipped items with reasons, build/test results, and remaining open count.

**Decisions:**
- **NU1903 build blocker (`GHSA-jhxf-6qff-p2jg`):** Add a dedicated prerequisite commit pinning `<PackageVersion Include="Microsoft.Bcl.Cryptography" Version="11.0.1" />` in `Directory.Packages.props` and `<PackageReference Include="Microsoft.Bcl.Cryptography" PrivateAssets="all" />` in `src/Hexalith.Projects.EventStoreExtensions/Hexalith.Projects.EventStoreExtensions.csproj` (preserves `release-packages.json` nuspec graphs and keeps NuGet audit active; not counted among the 7 deferred-work items).
- **7-item lineup:** Skip `Line 1661` (depends on blocked `Line 1657` production `IRouteCatalogHostObserver` and Debug source mode over the dirty `references/Hexalith.EventStore` checkout) and execute the seven `CI=true` Release-verifiable items in priority order: `DW-97`, `L1860`, `L572`, `L1790`, `L1835`, `L1991`, `L2052`.

## Boundaries & Constraints

**Always:**
- Preserve user changes and leave `references/Hexalith.EventStore` (and all other `references/` submodule pointers) untouched, unstaged, and uncommitted.
- Follow `AGENTS.md`, `hexalith-llm-instructions.md` (single C# type per file, XML docs, `TreatWarningsAsErrors=true`, CRLF/4-space `.editorconfig`), and `hexalith-git-instructions.md` (Conventional Commits validated with `npx --no-install commitlint` before every commit).
- Keep all security, read-cutover, NuGet audit, and payload-privacy invariants fail-closed; emit only structured metadata allowlisted in `docs/payload-taxonomy.md`.
- Mark an entry `done` in `_bmad-output/implementation-artifacts/deferred-work.md` only after its exact acceptance criteria and focused tests pass.

**Never:**
- Edit files inside `references/` submodules, bump submodule gitlinks, or push to remote.
- Disable/suppress NuGet vulnerability audits, weaken read-cutover/authorization/catalog guards, skip tests, or add `[skip ci]`/`skip-checks` trailers.
- Hand-edit `src/Hexalith.Projects.Client/Generated/*.g.cs`, expand legacy `Hexalith.Projects.Cli`/`Hexalith.Projects.Mcp`, or touch immutable Epics 1–5 / `production-authority.yaml` governed story gates.

## I/O & Edge-Case Matrix

| ID | Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----|----------|--------------|---------------------------|----------------|
| DW-97 | Restricted rebuild-part & reconcile callbacks | Multi-part `POST /project/rebuild/part/v1`, rebuild, and `POST /project/v2/reconcile` against restricted `AddProjectsDevelopmentCatalog()` receiver | Handler uploads/rebuilds/reconciles and persists updated detail & index rows | Ungranted callback refused by restricted receiver (503/403); invalid replay/stale sequence rejected without corrupting state |
| L1860 | Read-cutover gate proof & per-cell binding | Receipt JSON with `contractParityProof`, `identityCompatibilityProof`, and distinct per-cell/slice native test proof | `CanActivate` and `ValidateNativeReceipts` admit `Supported` / `LegacyRollback` only when all proofs match passing native XML tests and cells are not aliased to one test | Missing/mismatched proof hashes/tests or single-test cell aliasing returns `Unavailable` |
| L572 | Durable legacy cleanup crash & partial-delete recovery | Simulated crash during `staging`, `rolling-back`, or partial `rmtree` during `finalizing` with `.cleanup-journal.json` | `--recover` restores pre-commit targets byte-for-byte with SHA-256 verification; post-commit partial delete reports exact `intact`/`partially_deleted`/`deleted` per target and supports idempotent purge | Corrupt/missing journal or leftover transaction fails closed with JSON exit 2; never claims byte-complete recovery after partial physical unlink |
| L1790 | Deterministic proposal-confirm clock & 404 regression | `ProposeNewProjectEndpointTests` using `FixedUtcClock`; negative test with `LastEventTimestamp = fixedNow + 1 tick` | Accepted separator cases deterministically return `202 Accepted`; 1-tick future timestamp deterministically triggers `404 NotFound` safe denial | Production fail-closed `MalformedEvidence`/`Future` guard remains intact |
| L1835 | Intrinsic runtime identity binding on read cutover | Startup with stale receipt + matching stale `ProjectsReadRoutingOptions` after contract/binary/dependency change | `ProjectsReadRouteSelection.Create` checks receipt against `ProjectsReadIntrinsicIdentity` (`ContractSpineSha256`, running revision, dependency fingerprints) and selects `Unavailable` | Mismatched contract/revision/dependency fails closed with bounded refusal reason |
| L1991 | Full-prefix rebuild HTTP 500 hardening & diagnostics | Empty index with `GlobalPosition <= 0` in `PrepareRebuildAsync`; non-200 HTTP 500 Dapr response in `RequireProjectionAttemptAsync` and Dapr logs in `safe_log_facts` | `PrepareRebuildAsync` avoids NRE; non-200 failure records allowlisted metadata (`contentType`, Dapr `errorCode` / `ProblemDetails` title, byte count) and Dapr log errors | No raw response bodies, tokens, or payloads logged |
| L2052 | Transient `MetadataAsync` probe resilience | Transient `500`/`502`/`503`/`504` vs deterministic `401`/`403` on `admin/operational-index-metadata` | Retries transient 5xx within caller `CancellationToken` deadline and succeeds on recovery; fails fast on 4xx | Exhausted retries or 4xx include HTTP status and safe Dapr `errorCode` in error message |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Projects.Server/Projections/ProjectReads/ProjectReadProjectionHandler.cs:13-73` -- Implements only `IAsyncDomainProjectionRebuildHandler`; add `IAsyncDomainProjectionRebuildTransportHandler` and `IAsyncDomainProjectionReconciliationHandler` (DW-97) and fix `:64` null-deref (`index.Value?.LastVerifiedAt ?? rebuilt.LastVerifiedAt`, L1991). Reuse `ProjectReadModelFolder`, `ProjectReadModelKeys`, `IReadModelPendingBatchRecoveryStore`.
- `src/Hexalith.Projects.Aspire/ProjectsCallbackCatalogReceiver.cs:36-38` & `src/Hexalith.Projects.Server/ProjectsDevelopmentCatalogExtensions.cs:29` -- Already grant `project/v2/reconcile` and `project/rebuild/part/v1` with `restrictAuxiliaryToInvocations: true`; do not weaken grants. Optional allowlist extension in `tests/Hexalith.Projects.PackageFixtures/PackageCatalogWorker.cs:139`.
- `src/Hexalith.Projects.Client/ProjectReadCutoverGate.cs:30-73` & `src/Hexalith.Projects.Client/ProjectsReadRouteSelection.cs:26-105` -- Currently ignore `contractParityProof`/`identityCompatibilityProof`, allow all 77 cases / 7 slices to share one `nativeTestName`, and compare only against operator-supplied `ProjectsReadRoutingOptions`. Reuse `HexalithProjectsIdempotencyHelpers.ContractSpineSha256` (`Generated/HexalithProjectsIdempotencyHelpers.g.cs:14`, read-only generated file). Add single-type `ProjectsReadIntrinsicIdentity.cs` for L1835.
- `tests/Hexalith.Projects.Client.Tests/ReadCutoverRoutingTests.cs`, `tests/Hexalith.Projects.Server.Tests/Queries/ReadCutoverTests.cs`, `tests/Hexalith.Projects.UI.Tests/Components/PrimaryReadRoutingTests.cs`, `tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.RollbackProof.cs` -- All callers of `ProjectReadCutoverGate.CanActivate` / `ProjectsReadRouteSelection.Create`; keep test builders aligned and add negative tests.
- `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:471-744` & `.agents/skills/bmad-module-builder/assets/setup-skill-template/scripts/cleanup-legacy.py` (plus `.claude/` byte-identical mirrors), `.agents/skills/bmad-module-builder/scripts/tests/test-cleanup-legacy.py` (plus `.claude/` mirror), `_bmad/_config/files-manifest.csv:91-92,124` -- Add atomic `fsync`-flushed `.cleanup-journal.json`, startup leftover detection, `--recover`, SHA-256 verification, fix `ENTRY_POINTS` L27 (`.agent/` removed in `2bcf6bbb`), keep copies byte-identical, update manifest SHA-256s.
- `tests/Hexalith.Projects.Server.Tests/Queries/ProposeNewProjectEndpointTests.cs:573-616,959-1029` -- Replace live `SystemUtcClock` / `DateTimeOffset.UtcNow` (`:1020`) with `FixedUtcClock` (`src/Hexalith.Projects/Projections/TenantAccess/FixedUtcClock.cs:12`) and add 1-tick future-clock regression test exercising `TenantAccessAuthorizer.cs:91-95` → `ProposeNewProjectEndpoint.cs:192-194`.
- `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadDistributedFixture.cs:1333-1367,1496-1501` & `PackageReadFixture.cs:1420-1454,1583-1588`, `tools/qualification/run_supported_project_reads.py:1194-1229`, `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadEvidenceTests.cs`, `tests/tools/test_supported_project_reads_launcher.py` -- Extract testable helpers for safe non-200 failure diagnostics (L1991) and bounded transient-5xx retry / 4xx fail-fast / status diagnostics on `MetadataAsync` honoring `CancellationToken` (L2052).
- `_bmad-output/implementation-artifacts/deferred-work.md` -- Update each completed entry's `status` to `done 2026-12-12` with resolution evidence inside its own commit.

## Tasks & Acceptance

**Execution:**
- [x] Prerequisite: `Directory.Packages.props` & `src/Hexalith.Projects.EventStoreExtensions/Hexalith.Projects.EventStoreExtensions.csproj` -- Pin `Microsoft.Bcl.Cryptography` `11.0.1` (with `PrivateAssets="all"` in `EventStoreExtensions`) to resolve live `NU1903` (`GHSA-jhxf-6qff-p2jg`) without suppressing NuGet audits or altering packed nuspec graphs; commit separately -- Unblocks clean `CI=true` Release builds across `Server`, `UI`, and test suites.
- [x] Item 1 (DW-97): `src/Hexalith.Projects.Server/Projections/ProjectReads/ProjectReadProjectionHandler.cs` & new/updated tests in `tests/Hexalith.Projects.Server.Tests/` (plus `tests/Hexalith.Projects.PackageFixtures/PackageCatalogWorker.cs` if needed) & `_bmad-output/implementation-artifacts/deferred-work.md` -- Implement `IAsyncDomainProjectionRebuildTransportHandler` and `IAsyncDomainProjectionReconciliationHandler` and add HTTP tests driving `POST /project/rebuild/part/v1` + persisted rebuild and `POST /project/v2/reconcile` through a restricted `AddProjectsDevelopmentCatalog()` receiver with negative ungranted-refusal coverage; commit separately -- Satisfies DW-97 removal condition.
- [x] Item 2 (Line 1860): `src/Hexalith.Projects.Client/ProjectReadCutoverGate.cs`, `src/Hexalith.Projects.Client/ProjectsReadRouteSelection.cs`, cutover tests (`ReadCutoverRoutingTests.cs`, `ReadCutoverTests.cs`, `PrimaryReadRoutingTests.cs`, `SupportedProjectGatewayHttpTests.RollbackProof.cs`), & `deferred-work.md` -- Validate `contractParityProof`, `identityCompatibilityProof`, and distinct per-cell/slice native XML proof (preventing single-test aliasing); add positive & negative tests; commit separately -- Closes Line 1860.
- [x] Item 3 (Line 572): `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py` (and synchronized `.agents`/`.claude` copies), `test-cleanup-legacy.py` (both copies), `_bmad/_config/files-manifest.csv`, & `deferred-work.md` -- Add atomic `fsync`-flushed `.cleanup-journal.json`, startup leftover fail-closed detection, `--recover` byte-exact SHA-256 rollback & honest partial-deletion integrity reporting, fix `ENTRY_POINTS`, update manifest hashes, add hermetic crash/partial-delete tests; commit separately -- Closes Line 572.
- [x] Item 4 (Line 1790): `tests/Hexalith.Projects.Server.Tests/Queries/ProposeNewProjectEndpointTests.cs` & `deferred-work.md` -- Inject `FixedUtcClock` in `BuildProviderAsync` and add deterministic 1-tick future-clock regression test proving the exact `404` `SafeDenial` guard (`MalformedEvidence / Future`); verify repeated runs; commit separately -- Closes Line 1790.
- [x] Item 5 (Line 1835): `src/Hexalith.Projects.Client/ProjectsReadIntrinsicIdentity.cs`, `src/Hexalith.Projects.Client/ProjectsReadRouteSelection.cs`, `tests/Hexalith.Projects.Client.Tests/ReadCutoverRoutingTests.cs`, UI/Server cutover tests, & `deferred-work.md` -- Bind `ProjectsReadRouteSelection.Create` to intrinsic compiled `ContractSpineSha256`, running assembly revision, and dependency assembly fingerprints with injectable test seam and negative stale-binary/contract/dependency tests; commit separately -- Closes Line 1835.
- [x] Item 6 (Line 1991): `src/Hexalith.Projects.Server/Projections/ProjectReads/ProjectReadProjectionHandler.cs`, `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadDistributedFixture.cs`, `PackageReadFixture.cs`, `SupportedProjectReadEvidenceTests.cs`, `tools/qualification/run_supported_project_reads.py`, `tests/tools/test_supported_project_reads_launcher.py`, & `deferred-work.md` -- Guard `:64` null-deref + unit test, record forensic handler-exclusion findings, add safe metadata-only non-200 failure diagnostics (`contentType`, allowlisted Dapr `errorCode` / `ProblemDetails` title, byte count) and Dapr log error extraction + unit tests; commit separately -- Closes Line 1991.
- [x] Item 7 (Line 2052): `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadDistributedFixture.cs`, `PackageReadFixture.cs`, `SupportedProjectReadEvidenceTests.cs`, & `deferred-work.md` -- Extract and wire testable `MetadataAsync` helper reporting HTTP status + safe Dapr `errorCode`, retrying transient 5xx within caller `CancellationToken`, and failing fast on 4xx, with unit tests; commit separately -- Closes Line 2052.

**Acceptance Criteria:**
- AC-1: WHEN `POST /project/rebuild/part/v1` and `POST /project/v2/reconcile` are invoked through a restricted Projects receiver, the system shall execute multi-part rebuild and terminal reconciliation with persisted read-model verification when granted, and refuse ungranted callbacks.
- AC-2: WHEN read-cutover startup evaluates an evidence packet, the system shall fail closed (`Unavailable`) if `contractParityProof`/`identityCompatibilityProof` is missing or mismatched, if multiple cells alias one native test without distinct per-cell proof, or if the receipt's contract/revision/dependency identity diverges from the running binary's intrinsic identity.
- AC-3: WHEN legacy cleanup terminates abruptly during staging or fails partway through final `rmtree`, the system shall detect the persisted `.cleanup-journal.json`, restore pre-commit staged targets byte-for-byte verified by SHA-256 on `--recover`, and report exact per-target `intact`/`partially_deleted`/`deleted` integrity on post-commit failures, with all synchronized copies and `_bmad/_config/files-manifest.csv` passing `test-cleanup-legacy.py`.
- AC-4: WHEN `ProposeNewProjectEndpointTests` executes repeatedly, the system shall pass deterministically using `FixedUtcClock` and prove via a dedicated test that a 1-tick future `LastEventTimestamp` triggers `404 NotFound` safe denial.
- AC-5: WHEN projection rebuild or operational metadata probes encounter non-200 responses, the system shall avoid null-reference faults on empty indices, capture only allowlisted metadata diagnostics, retry transient 5xx on `MetadataAsync` within caller cancellation bounds, and fail fast on deterministic 4xx.
- AC-6: WHEN all seven items complete, each item shall have its own commitlint-validated commit on `main`, zero `references/` submodule pointer changes, and green Release (`CI=true`) builds and test suites across all affected assemblies and Python suites.

## Implementation Notes

- Commits on `main` (all commitlint-validated, baseline `86e6c0f48c80ea1ec7e85860a69b2365a131aacc`, `references/` gitlinks untouched):
  - `750f59a7bbcfdf11443ed2fe022b6f92eb75fb5c`: Prerequisite `NU1903` pin (`Microsoft.Bcl.Cryptography` `11.0.1`, `PrivateAssets="all"`).
  - `30c19abaf2edcc367200a1de15687907b13f67f8`: Item 1 (`DW-97`).
  - `4b4d61590f039a09757d63abb5b49750aa6c9858`: Item 2 (`L1860`).
  - `833b17969bfee6dac8320bc50d23e448fd70fe73`: Item 3 (`L572`).
  - `a23a1370f875107249f28b579208aecf800d58fd`: Item 4 (`L1790`).
  - `f538e53292a91f30a4b301ec915b34d71e09195b`: Item 5 (`L1835`).
  - `08485148d5c7f8486b5d1ef6815d37dcb44ff883`: Item 6 (`L1991`).
  - `753688988ef5117bd8dca938667046d4d5fcc864`: Item 7 (`L2052`).
  - `24f0ecba4a67a583ff6d0fb1b7c49ce2fec7c1f1`: Review fixes addressing all 7 `quick` lens findings.
  - `e3d08f7f`: Plan and review deferral record.
  - Follow-up `quick` review fixes: converged `ProjectReadIndex` in `ReconcileAsync` even when detail is already `Current`; handled symlink/file purge, pre-commit `staging -> finalizing` journal rollback, and `file_mode` permission errors in `cleanup-legacy.py` (all 4 mirrors + manifest); replaced open `ERR_*` regexes with a closed canonical Dapr error-code allowlist and scope guard in `run_supported_project_reads.py` and `SupportedProjectReadHttpFailureMetadata.cs`.
- Skipped: `Line 1661` (depends on blocked `Line 1657` production `IRouteCatalogHostObserver` and Debug source mode over dirty `references/Hexalith.EventStore`).
- Deferred to [deferred-work.md](deferred-work.md): pre-existing upstream `Hexalith.EventStore.DomainService` gap where `DomainProjectionDispatcher.RebuildAsync` (`/project/rebuild/v1`) does not call `DomainProjectionRebuildTransport.ResolveAsync`.
- Remaining open/unmarked count in [deferred-work.md](../implementation-artifacts/deferred-work.md): 33 (31 `status: open` + 2 unmarked `DW-48` entries), down from 40.
- Final verification after follow-up review fixes: `Hexalith.Projects.CI.slnx` Release build (with root `Directory.Packages.props` + `CentralPackageTransitivePinningEnabled=true`, 47 projects) 0 warnings / 0 errors; `Integration.Tests` (`-p:SupportedProjectReadDistributed=true`) 0 warnings / 0 errors; `Client.Tests` 197/197; `UI.Tests` 313/313; `Integration.Tests` (`SupportedProjectReadEvidenceTests`) 115/115; `Server.Tests` 1,859/1,860 passed (1 pre-existing opt-in live Dapr skip); `test-cleanup-legacy.py` 29/29 on both `.agents/` and `.claude/` mirrors; `test_supported_project_reads_launcher.py` 170/170; `run-ci-workflow-gates.ps1` passed; `run-package-dependency-gate.ps1` packed all 6 packages with `missing=[], unexpected=[]` (exits 1 solely on pre-existing baseline `wrong_versions` drift in `tools/release-packages.json`).

## Plan Change Log

## Review Triage Log

| # | Lens | Location | Verdict | Route | Evidence |
|---|------|----------|---------|-------|----------|
| 1 | quick | `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadHttpFailureMetadata.cs:59-60, 108, 177-179` | high | patch | Verified against `CatalogInvocationClient.cs:46`: real fixture responses return headerless `ByteArrayContent(result.Body)` with null `Content-Type`, so `IsJsonMediaType(null)` always returns false and suppresses `ErrorCode`/`ProblemTitle` extraction in live runs. |
| 2 | quick | `src/Hexalith.Projects.Client/ProjectsReadIntrinsicIdentity.cs:73-77, 104-123` | high | patch | Verified against `Directory.Build.targets:21` and `Hexalith.Projects.UI.AssemblyInfo.cs:18` (`1.0.0+local`) vs `Hexalith.Projects.Client.AssemblyInfo.cs:18` (`1.0.0+<sha>`): `CaptureCurrent()` falls back silently from a `+local`/dirty `entryAssembly` to `clientAssembly`, never verifies entry/client revision agreement, and `TryGetRevision` falls back from dirty `InformationalVersion` to `SourceRevisionId` metadata. |
| 3 | quick | `tests/Hexalith.Projects.Server.Tests/Projections/ProjectReads/RestrictedRebuildAndReconcileHttpTests.cs:76-131` & `_bmad-output/implementation-artifacts/deferred-work.md:882-883` | medium | defer + patch | Verified in `DomainProjectionDispatcher.cs:207-220, 583-597, 1082-1091` and `ProjectsRuntimeCatalogTests.cs:280-292`: upstream `Hexalith.EventStore.DomainService`'s `RebuildAsync` (`/project/rebuild/v1`) never calls `DomainProjectionRebuildTransport.ResolveAsync` (only ungranted staged rebuild endpoints do). Pre-existing upstream SDK gap deferred to `_bmad-output/initiative-projects/deferred-work.md`; test assertion and `DW-97` resolution wording patched so boundary is explicit and not overstated. |
| 4 | quick | `src/Hexalith.Projects.Client/ProjectReadCutoverGate.cs:40-55, 80-107` & `src/Hexalith.Projects.Client/ProjectsReadRouteSelection.cs:179-253` | medium | patch | Verified by inspection: `usedTests`/`claimedCellTests` only deduplicate `cases` (or `legacySecurity`) independently from `contractParityProof` and `identityCompatibilityProof`, allowing cross-proof and proof-to-cell test aliasing. |
| 5 | quick | `tests/Hexalith.Projects.Client.Tests/ReadCutoverRoutingTests.cs:35-67` | medium | patch | Verified at lines 61-64: `MalformedOrUnexecutedNativeReceiptsSelectUnavailable` calls 1-arg `Create(options)` with synthetic `Revision` and checks only `Mode == "Unavailable"`, allowing intrinsic revision mismatch to mask all six malformed-XML controls. |
| 6 | quick | `tools/qualification/run_supported_project_reads.py:1218-1219` | high | patch | Verified at lines 1218-1219: open regex `r"\[([A-Z][A-Z0-9_]{2,64})\]"` emits arbitrary bracketed uppercase tokens verbatim into `daprErrorFacts`, violating `AGENTS.md` / `docs/payload-taxonomy.md` closed-allowlist rules. |
| 7a | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:969-971` (and 3 mirrors) | medium | patch | Verified at line 970: post-restore `write_journal_atomic(tx_dir, journal)` is outside `try/except (OSError, RuntimeError)`, violating the fail-closed JSON exit-2 contract on persistence errors. |
| 7b | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:1143-1183` (and 3 mirrors) | medium | patch | Verified at lines 1143-1183: if journal write or `fsync_directory` fails after `mkdtemp`, the empty `.legacy-cleanup-*` directory remains on disk while reporting `recovery_directory: None`, wedging future runs and `--recover`. |
| 7c | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:766-776, 973-982, 1057-1068` (and 3 mirrors) | medium | patch | Verified at lines 766-776: `remove_transaction_metadata` unlinks `.cleanup-journal.json` before `rmdir()` without restoring it on `rmdir()` failure, breaking idempotent `--recover` / `--recover --purge`. |
| 7d | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:117, 570, 1011, 1121-1122, 1154-1156, 1300` (and 3 mirrors) | low | patch | Verified: `expected_file_count` comes from `count_files` (following file symlinks) while `actual_file_count` uses `snapshot_directory()["regular_file_count"]` (`follow_symlinks=False`), causing count mismatch on intact directories with file symlinks; trivial 2-line fix. |
| 8 | quick | `tests/Hexalith.Projects.Server.Tests/Projections/ProjectReads/RestrictedRebuildAndReconcileHttpTests.cs:122-155` & `_bmad-output/implementation-artifacts/deferred-work.md:881-883` | medium | defer | carried: Same upstream `Hexalith.EventStore.DomainService` `DomainProjectionDispatcher.RebuildAsync` boundary as logged row #3; code, explicit test boundary, and deferred entry in `_bmad-output/initiative-projects/deferred-work.md` still match row #3. |
| 9 | quick | `src/Hexalith.Projects.Server/Projections/ProjectReads/ProjectReadProjectionHandler.cs:231-269` | high | patch | Verified at lines 242-259: `ReconcileAsync` returned `Completed`/`AlreadyCompleted` on `next == prior` before computing `index` or verifying `currentIndex` convergence, leaving a missing/stale `ProjectReadIndex` or retained `UnavailableProjectIds` marker unhealed. Patched to compute `index` first and require both `next == prior` and `IndexMatches(currentIndex, index)` before early return. |
| 10 | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:801-811` (and 3 mirrors) | medium | patch | Verified at lines 618-620, 808-810, 1094: `purge_staged_targets_before_journal` called `shutil.rmtree(staged_path)` unconditionally on symlinks and non-directory files classified as `partially_deleted`, causing `--recover --purge` to fail with exit 2 (`purge-failed`). Patched to unlink symlinks/non-directories and `shutil.rmtree` regular directories. |
| 11 | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:1335-1393` (and 3 mirrors) | medium | patch | Verified at lines 1335-1393: if `write_journal_atomic` failed before `os.replace` on `staging -> finalizing`, `.cleanup-journal.json` remained `"staging"` while exit-2 JSON reported `"phase": "final-cleanup"` and `"directories_removed": removed`, causing `--recover --purge` to restore directories declared removed. Patched to check persisted phase and roll back cleanly when the commit point never landed. |
| 12 | quick | `.agents/skills/bmad-bmb-setup/scripts/cleanup-legacy.py:662, 672, 827` (and 3 mirrors) | medium | patch | Verified at lines 101-106, 662, 672, 827, 1429-1434: `file_mode` re-raises `PermissionError` and other OS errors without catching in `load_and_validate_journal` or `recover_transactions`, crashing `--recover` with exit code 1 traceback instead of structured JSON exit code 2. Patched with `try/except (OSError, RuntimeError)` emitting `runtime_error`. |
| 13 | quick | `tools/qualification/run_supported_project_reads.py:1213-1229` & `tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadHttpFailureMetadata.cs:27-29, 115-120` | high | patch | Verified in both files: open `ERR_[A-Z0-9_]{1,96}` regexes emitted arbitrary uppercase `ERR_*` tokens verbatim from unstructured Dapr `msg` text, non-Dapr/info log dicts, and arbitrary JSON `errorCode` values. Patched both to enforce a closed canonical Dapr error-code allowlist and gate `direct_code` on standalone envelopes or validated Dapr warning/error/fatal logs. |

## Verification

**Commands:**
- `CI=true dotnet build Hexalith.Projects.CI.slnx --configuration Release --nologo -warnaserror` -- expected: 0 warnings, 0 errors.
- `dotnet tests/Hexalith.Projects.Client.Tests/bin/Release/net11.0/Hexalith.Projects.Client.Tests.dll` -- expected: all tests pass, 0 failures, 0 skips.
- `dotnet tests/Hexalith.Projects.Server.Tests/bin/Release/net11.0/Hexalith.Projects.Server.Tests.dll` -- expected: all new/updated tests pass (and full suite reports exact pass/skip counts).
- `dotnet tests/Hexalith.Projects.UI.Tests/bin/Release/net11.0/Hexalith.Projects.UI.Tests.dll` -- expected: all tests pass, 0 failures, 0 skips.
- `dotnet tests/Hexalith.Projects.Integration.Tests/bin/Release/net11.0/Hexalith.Projects.Integration.Tests.dll -class 'Hexalith.Projects.Integration.Tests.SupportedProjectReadEvidenceTests'` -- expected: all tests pass, 0 failures, 0 skips.
- `PYTHONDONTWRITEBYTECODE=1 python3 .agents/skills/bmad-module-builder/scripts/tests/test-cleanup-legacy.py` -- expected: all tests pass (0 failures).
- `python3 -m unittest discover -s tests/tools -p 'test_*.py'` -- expected: all tests pass.
- `pwsh ./tests/tools/run-ci-workflow-gates.ps1` and `pwsh ./tests/tools/run-package-dependency-gate.ps1` -- expected: exit 0 (if `Directory.Packages.props` / `Client` / `EventStoreExtensions` changed).
- `npx --no-install commitlint --edit <tmp-commit-msg-file>` -- expected: exit 0 before every commit.
