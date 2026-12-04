---
title: 'Qualify first Conversation-start owner publication at the ordinary Project checkpoint'
type: 'feature'
created: '2026-12-04'
status: 'ready-for-dev'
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

- [ ] `references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/AdminProjectionRebuildController.SourceGuard.cs` and `src/Hexalith.EventStore.Server/Projections/` in EventStore — add exact-route baseline publication under the existing operator checks. Validate the checkpoint against the complete admitted native prefix. Reuse conditional Stage/Commit/Verify and reject a candidate without the selected owner before promotion. Preserve prior actor and delivery state on refusal.
- [ ] `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.Tests/Projections/` — verify admission, refusal, interruption/retry, and the untouched sibling through production transport seams.
- [ ] `tests/Hexalith.Projects.Server.Tests/Queries/` and an owned Dapr fixture — enroll only setup, create a Project, wait for ordinary delivery, invoke operator publication and activation, then use the real signed setup query. Capture metadata-only evidence and no-domain-write observations. Keep 77-cell and release acceptance separate.
- [ ] `docs/read-cutover.md` — record the reproducible isolated run, any remaining exact blocker, and the release/pin dependency without closing DW-48 prematurely.

**Acceptance Criteria:**

- Given a real ordinary checkpoint and no selected owner, when authorized scoped publication and activation succeed, then signed admission returns the exact current setup and the sibling store/checkpoint are unchanged by bootstrap.
- Given no matching receipt or an active rebuild, when the signed query runs, then it admits no setup and creates no writes.

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Verification

- Run focused EventStore operator, source guard and receipt tests in Debug. Use the Platform-selected Debug Projects source build and the owned isolated Dapr authentication fixture. Capture actual execution receipts and run `git diff --check` in both owning repositories.
