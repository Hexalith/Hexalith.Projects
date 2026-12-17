---
title: 'Qualify first Conversation-start owner publication at the ordinary Project checkpoint'
type: 'feature'
created: '2026-12-04'
baseline_revision: '1d25dfb8bd60040d5365f0da34b14c513e4d835a'
eventstore_baseline: '607514d627770ec50e967fbf65cfb0320ebae9b1'
status: 'built'
review: quick
review_source: pinned
lenses_ran: [quick]
eventstore_parent: 'b8574ad6a6fa026b345657248b51433b14be86c1'
eventstore_revision: '4d8c6abec1927977c1e99523d84cd9eb820dc2aa'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/docs/read-cutover.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-dw-48-prove-conversation-start-source-freshness.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** A newly created Project can reach an ordinary setup checkpoint but cannot publish its first guarded owner receipt through an authenticated operator flow. Qualification requires that receipt and does not create it. The ordinary rebuild targets multiple routes and cannot supply the exact native setup input.

**Approach:** Add a fenced EventStore operator path that publishes just the enrolled setup owner at its existing ordinary checkpoint. Prove the whole path on an isolated authenticated host rebuilt from the current source, starting with an actual Project creation.

## Boundaries & Constraints

**Always:** Require existing attributable global-admin and maintenance authority, exact installed guarded catalog, active v2 writer protocol, complete native history, and a valid non-zero checkpoint equal to the expected head. Use a scoped lifecycle fence and terminal SDK batch receipt. Keep ordinary delivery and `project-reads` recovery independent. Leave existing DW-48 changes intact.

**Never:** Put bootstrap in a read or automatic Project creation, fake a receipt, send an unscoped all-projection rebuild, invent a wider workload grant, or change existing query wire shapes. Run against disposable owned state only. No publishing, production enrollment, deployment, or cutover-mode change.

## I/O & Edge-Case Matrix

| Input / state | Expected behavior |
|---|---|
| Newly created Project, ordinary setup at exact non-zero head, authorized isolated bootstrap | Publish one selected terminal owner receipt. Existing qualification and activation can then enable signed Fresh setup without changing the sibling. |
| Lag, changed head, unproven history, wrong catalog, lifecycle conflict, or missing authority | Refuse that attempt without claiming Current or writing another route. |
| Retry after interrupted publication | Resume the same bound operation or fail closed. Do not prepare a different publication under the same identity. |
| Activated owner falls behind or rebuilds | Signed setup is Unavailable until the exact current receipt and lifecycle can again be observed. |

</frozen-after-approval>

## Code Map

- EventStore `src/Hexalith.EventStore/Controllers/AdminProjectionRebuildController.SourceGuard.cs` owns authenticated qualification/activation and maintenance attestations. `ProjectionSourceGuardQualification.cs` needs an existing owner receipt and preserves the checkpoint.
- EventStore `src/Hexalith.EventStore.Server/Projections/NamedProjectionDispatchCoordinator.cs` coalesces ordinary full-replay routes. Reuse scoped `IProjectionSourceGuardTransport`, `ProjectionSourceGuardHistoryReader` and the staged replay pattern in `ProjectionSourceGuardTailDelivery.Replay.cs`, not the all-route coordinator.
- EventStore `src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs` binds guarded manifests. `DomainProjectionGuardedReplay` does not accept a strict replay head without a prior owner binding. Authorize a first-owner intent explicitly in the protected replay protocol, use the native head message as dispatch identity, and reject ordinary fallback before promotion.
- Projects `ConversationStartSetupProjectionHandler.CreateOwnerProofRegistration()` declares the exact setup owner. Independent `project-reads` sibling and signed inspection allow-list are required. The source-only `SupportedProjectGatewayHttpTests.Cutover.cs` fixture currently seeds plain detail.

## Tasks & Acceptance

**Execution:**

- [x] `references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/AdminProjectionRebuildController.SourceGuard.cs` and `src/Hexalith.EventStore.Server/Projections/` in EventStore — add exact-route baseline publication under the existing operator checks. Validate the checkpoint against the complete admitted native prefix. Reuse conditional Stage/Commit/Verify and reject a candidate without the selected owner before promotion. Preserve prior actor and delivery state on refusal.
- [x] `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.Tests/Projections/` — verify admission, refusal, interruption/retry, and the untouched sibling through production transport seams.
- [x] `tests/Hexalith.Projects.Server.Tests/Queries/` and an owned Dapr fixture — enroll only setup, create a Project, wait for ordinary delivery, invoke operator publication and activation, then use the real signed setup query. Capture metadata-only evidence and no-domain-write observations. Keep 77-cell and release acceptance separate.
- [x] `docs/read-cutover.md` — record the reproducible isolated run, any remaining exact blocker, and the release/pin dependency without closing DW-48 prematurely.

**Acceptance Criteria:**

- Given a real ordinary checkpoint and no selected owner, when authorized scoped publication and activation succeed, then signed admission returns the exact current setup and the sibling store/checkpoint are unchanged by bootstrap.
- Given no matching receipt or an active rebuild, when the signed query runs, then it admits no setup and creates no writes.

## Implementation Notes

The Projects integration builds on the successor harness at `a2c41331265ef0875c66bae6b4966cbbb6ca733e`.
The isolated EventStore checkout advanced from the initial baseline to
`b8574ad6a6fa026b345657248b51433b14be86c1` before the first local commit.
See [the isolated operator recipe](../../docs/read-cutover.md#isolated-first-owner-check).
Story 6.7 stays done. Epic 6 stays in progress pending qualification and owner sign-off.

## Spec Change Log

- The isolated fixture runs a separate authenticated owner for each of the six affected comparisons. The full harness retains its native theory and receipt checks.

## Review Triage Log

| Finding | Verdict | Resolution |
|---|---|---|
| Lost lifecycle acquisition or promotion reply | High | The gateway can acquire a fence before its cancellable postcheck. Cleanup now attempts release with the original operation ID and an independent token. Lost and canceled reply tests cover both acquisitions. |
| Retry under another catalog | High | The prior preparation key varied with catalog while the batch scope stayed fixed. First-owner lookup now follows batch identity. The digest rejects catalog changes at either preparation key. |
| Private replay manifest retained | High | Publication now reclaims the verified manifest through the guarded endpoint. A cleanup-only retry validates the same digest and selection. Tests cover lost and refused cleanup and delayed Stage. |
| Shared writer marker and output across six cases | Medium | A second native host cannot activate a populated store. The matrix runner gives each affected theory row an isolated child, sidecar and evidence directory. |
| Endpoint and backup mismatch | High | The previous endpoint check accepted any nonempty URL. Before native writes the fixture verifies both loopback protocols against separate challenges in both owned Redis databases. |
| Unpublished gitlink | Medium | The local source mapper needs the selected pin in the isolated index. The integration commit and harness PR omit the local pin. Adoption awaits an available EventStore revision. |

## Verification

- Run focused EventStore operator, source guard and receipt tests in Debug. Use the Platform-selected Debug Projects source build and the owned isolated Dapr authentication fixture. Capture actual execution receipts and run `git diff --check` in both owning repositories.

### Isolated results on 2026-12-14

- EventStore Debug passed 404 Server, 250 Client and 148 DomainService tests, including all 24 first-owner cases. Both repositories passed `git diff --check`.
- The authenticated diagnostic returned `Complete` and `Fresh` at sequence 4. Two signed inspections matched receipt `v1:1nl_md7aE3dKzjjDD_b2c2j4YAbv_lKRaKIvt9UUeGg`. The sibling stayed at 4 with unchanged lifecycle, rows, checkpoint and ETags. The reads before activation and during rebuild returned `Unavailable` without changes to either store.
- All 77 comparison cases passed in one diagnostic invocation. The six previously blocked cases used separate native publications. No acceptance packet was assembled.
- Exact Debug restore failed with three NU1903 errors. The diagnostic used a temporary 10.0.16 transitive pin for Microsoft.Bcl.Cryptography with audit enabled. See [the reproduction notes](../../docs/read-cutover.md#diagnostic-results-and-outstanding-dependencies). Candidate freeze, release adoption and owner sign-off remain open.

## Code Review

### 2026-12-14

EventStore review of `b8574ad6a6fa` through `4d8c6abec192` identified 14 repairs and verification gaps.

- [x] [Review][Patch] Same-head projections share SDK identity [src/Hexalith.EventStore.DomainService/DomainProjectionRebuildTransport.cs:394]
- [x] [Review][Patch] Interrupted Stage cannot install remaining keys [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:47]
- [x] [Review][Patch] Generation writes precede immutable preparation [src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:750]
- [x] [Review][Patch] Oversized selection publishes unreadable proof [src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs:62]
- [x] [Review][Patch] Expiring first-owner row cannot be qualified [src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs:65]
- [x] [Review][Patch] Equivalent catalog refresh aborts publication [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:115]
- [x] [Review][Patch] SDK promotes after the source cut changes [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:63]
- [x] [Review][Patch] A lost Stage reply followed by append leaves pending candidates [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:54]
- [x] [Review][Patch] Qualification can make manifest reclamation ineligible [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:85]
- [x] [Review][Patch] Crash can leave the projection fenced [src/Hexalith.EventStore.Server/Projections/ProjectionSourceGuardQualification.Publication.cs:37]
- [x] [Review][Patch] Missing protected context negative test [src/Hexalith.EventStore.DomainService/DomainProjectionGuardedReplay.cs:91]
- [x] [Review][Patch] Missing negative case for SDK native reread [src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:641]
- [x] [Review][Patch] Missing exact persisted selection key negative case [src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs:57]
- [x] [Review][Patch] EventStore component evidence does not exercise Projects native signed flow [tests/Hexalith.EventStore.Server.Tests/Projections/ProjectionDeliveryReconcilerTests.FirstOwner.cs:19]

The reviewed EventStore candidate completed 815 focused Debug tests with zero failures or skips. The isolated Projects preview bound two signed readbacks to its sequence-4 owner receipt, preserved the sibling checkpoint and model digests, and observed no domain-store writes from any read. The preview used the published Folders review head. The qualification freeze requires the landed Projects revision and its exact pins.
