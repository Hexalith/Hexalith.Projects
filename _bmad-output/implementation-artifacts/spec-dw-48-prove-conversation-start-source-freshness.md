---
title: 'Prove Conversation-start setup freshness from the selected Project projection'
type: 'bugfix'
created: '2026-12-04'
status: 'in-review'
route: 'dispatch'
baseline_commit: '5c612009d27586c121bdfc4853fa71b28c09109c'
review_loop_iteration: 0
context:
  - '{project-root}/docs/read-cutover.md'
  - '{project-root}/docs/projection-catalog.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The Project detail that supplies Conversation-start setup is not proven current against its own source stream and projection lifecycle. The supported response stamps Fresh, and retained v1 uses Tenant access for the label even though its watermark refers to a different source.

**Approach:** Bind freshness to the exact authorized setup row and the EventStore observations for that row. Keep Project freshness separate from Tenant, Project, Folder and Conversation authorization. An open prerequisite does not count as a fixed ledger entry.

**Decision:** Implement the EventStore owner prerequisite as stage one. Preserve both installed Projects named projections and the response-only legacy callback. Verify the SDK proof independently before stage two consumes it. Do not publish, deploy, or enable production enrollment as part of this build.

## Boundaries & Constraints

**Always:** Preserve safe 404, read-only behavior, approved computation-time `asOf`/Setup `ObservedAt`, and the retained global-position watermark semantics. A current row needs matching tenant, domain, aggregate, projection, source head and owner generation, with no rebuild or unstable observation. Preserve current-empty setup and usable Partial behavior only with current required evidence.

**Never:** Substitute Tenant freshness, another projection's receipt, age, or sequence equality alone. Do not query actor internals, add a parallel trust store, widen existing source-reader permissions, change wire shapes or cutover mode, retire a route, or mutate EventStore data in a query.

## I/O & Edge-Case Matrix

| Input / state | Expected behavior |
|---|---|
| Current exact row, independently authorized | Return bounded supported setup or current-empty and existing AD-32 admission. |
| Lag, rebuilding, missing/denied proof, or row/source changes during the read | Supported Unavailable, no setup or first response. Retained v1 never labels the unproven row Fresh. |
| Missing, cross-Tenant, Archived or denied supported target | Preserve safe denial and no protected snapshot. |

</frozen-after-approval>

## Code Map

- `src/Hexalith.Projects.Server/Queries/ProjectContextQueryExecutor.cs` loads and reauthorizes the exact supported row. `GetConversationStartSetupQueryHandler.cs` maps the result and currently stamps Fresh on a non-null setup.
- `src/Hexalith.Projects.Server/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandler.cs` writes a plain `ProjectDetailItem` with aggregate sequence, no owner receipt. `src/Hexalith.Projects.Contracts/Routing/ProjectsRuntimeCatalogDeclarations.cs` declares two named projections, one legacy callback, and computed domain queries.
- `src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs` and `src/Hexalith.Projects.Infrastructure/DaprProjectProjectionStore.cs` use the retained journal's global position. It is not the native Project aggregate sequence.
- `references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs` requires exactly one named FullReplay/reconciliation handler in the legacy coexistence mode. `references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/QueriesController.ProjectionCurrent.cs` requires a guarded owner selection. The metadata-only stream setting in `StreamsController.cs` is workload-wide. Projects' `src/Hexalith.Projects.Server/Authorization/ProjectChatBotAuthorityGateway.cs` already needs range reads under its current workload.

## Tasks & Acceptance

**Execution:**

- [x] `references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs` and DomainService owner-proof tests — support explicit selection of the guarded named route alongside the installed sibling and response-only callback. Verify exact route identity, terminal owner receipt, source identity and stable lifecycle. Existing unenrolled routes must not inherit authority.
- [x] `src/Hexalith.Projects.Server/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandler.cs` and `ProjectsServerServiceCollectionExtensions.cs` — bind SDK publication and authorized inspection to the actual durable setup row. An older row without proof is not current.
- [x] `src/Hexalith.Projects.Server/Queries/ProjectContextQueryExecutor.cs`, `GetConversationStartSetupQueryHandler.cs` and `GetConversationStartSetupEndpoint.cs` — gate supported admission on proof and stop reporting retained Fresh from Tenant evidence. Preserve other Context operations and retained rollback contracts.
- [x] `tests/Hexalith.Projects.Server.Tests/Queries/GetConversationStartSetupQueryHandlerTests.cs`, `GetConversationStartSetupTests.cs` and `tests/Hexalith.Projects.Server.Tests/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandlerTests.cs` — exercise the matrix, both directions of independent Tenant/head evidence, and unchanged persisted values/ETags. Close `deferred-work.md` only with qualified evidence.

**Acceptance Criteria:**

- Given the existing two named routes and response-only legacy callback, when only the setup route is enrolled, then EventStore can prove its exact terminal receipt and lifecycle without granting proof or changing delivery for the unenrolled sibling.
- Given fresh Tenant authority and a lagging, rebuilding or unverifiable setup row, when Conversation-start reads it, then no supported setup is admitted and the retained adapter does not claim that row is Fresh.
- Given a matching row and head but a mismatched receipt or a changed rebuild generation, when inspection finishes, then it cannot establish freshness.
- Given current exact Project evidence but non-current authority, when the read runs, then Project freshness does not override the independent authorization decision.

## Implementation Notes

- EventStore baseline `a196c7df30df527d8ea316c5661fd5dc27b3b6fe`. Stage one verified 18 coexistence, 27 scoped inspection and delivery, and 84 SDK receipt tests. The selected-only inspection does not change aggregate-wide delivery.
- Projects writes the exact detail and its compact selection in the same terminal SDK batch. Supported setup requires stable receipt, native source, lifecycle, both ETags and independent authority. Retained v1 conservatively reports Stale without replacing its journal watermark.
- Mapped Debug verification passed 59 focused Projects tests. The ordinary pinned-package Release Server suite passed 1,844 tests with one existing skip. The executed matrix covers current/empty, usable Partial, stale/missing/rebuilding, substituted detail/selection, membership change, safe denial and unchanged persisted bytes/ETags.
- No production enrollment, deployment, dependency update, or publication. The attempted pre-change Aspire start exited 6 because no Platform source map had been prepared. Mapped source tests passed later, but do not replace authenticated enrolled-host/cutover qualification. The DW-48 ledger remains open.
- Review repairs preserve the unenrolled rebuild inventory, fence publication under the actual guarded catalog, and check the real signed adapter from active request scope. The final mapped Debug focused run passed 63 tests. The final pinned Release Server run passed 1,849, with one pre-existing skip. Final EventStore Debug passed 18 coexistence, 29 scoped inspection/router and 250 read-model batch tests. Both diffs pass whitespace checks.
- The authenticated 77-cell cutover lane has not been qualified. Its positive setup rows still need a real enrolled native publication, and its comparator must explicitly account for the two independently verified freshness labels. Do not select or claim cutover from focused SDK receipts or a pending operator enrollment.

## Spec Change Log

## Review Triage Log

| Finding | Verdict and evidence | Route |
|---|---|---|
| Blind — ordinary aggregate rebuild mixes two stores | High. The catalog advertises both full-replay handlers; the coordinator submits them together and the dispatcher rejects unequal stores. | Patch default route registration and test retained inventory. Enrolled bootstrap remains a qualification gate. |
| Blind — ordinary operator replay has no native owner input | Medium. The ordinary coordinator request contains the replay sequence but no native proof. The guarded fixture specifically supplies one. | Defer independently authorized enrolled recovery qualification. |
| Blind — a new aggregate has no automatic initial-owner proof | Medium. EventStore's initial-owner protocol is single-event only; the full replay owner must be bootstrapped and qualified separately. | Defer existing platform bootstrap limitation. |
| Blind — registration factory does not alone declare the sibling | False as a standalone enrollment claim. The factory explicitly requires the enrolling host to add the exact sibling declaration using the compatible SDK. The source fixture supplies it. | Reject. Record exact deployment handoff. |
| Blind — clean gitlink does not contain local EventStore changes | False as a reproducibility claim. Both baseline pins are unchanged by design and only the mapped, dirty source worktree was tested as the combined candidate. | Reject. Record release/pin gate. |
| Blind — authenticated Dapr lane seeds only an ordinary row | High. An old fixture expecting Complete cannot use the unguarded incremental seed under the approved proof rule. | Patch or leave the real qualification gate explicitly open, never use a fake to qualify. |
| Blind — cutover canonicalizer compares independent freshness values as equal | Medium. Cutover canonicalization currently includes freshness for both models, although the retained row and the supported row carry different proof. | Patch narrow comparison or report as a verified qualification blocker. |
| Blind — source drift during final Project authorization | High. The last proof originally precedes the final awaited authorization and the Project row can stay unchanged while the source advances. | Patch ordering and test. |
| Blind — membership revocation during final owner proof | High. The last membership sample originally precedes the second owner proof and final authorization does not cover Conversation membership. | Patch and test. |
| Blind — lifecycle revision not compared across two receipts | False as a stale-output claim for a completed, same-receipt requalification. Each returned receipt must match its exact current Idle lifecycle revision within inspection. A later successful proven observation is not stale because an unobserved, completed rebind preserved the same publication and source. | Reject. Scope the claim to observed instability. |
| Blind — unguarded replay can leave an owner marker without receipt | High. A verified native request and local registration do not establish that the independently installed catalog admitted guarded publication. | Patch exact route admission gate and test. |
| Blind — durable ETag provenance docs overstate behavior | Low. The terminal receipt binds content and batch identity, not the pre-request provider ETag; read-time ETags fence both observations. | Patch wording. |
| Blind — changed-row HTTP case can pass on an already-unavailable row | Medium. The negative control uses an ordinary row and therefore does not show the change caused non-admission. | Patch with a current publication and positive control. |
| Edge — membership revoked during final owner/Project checks | High. The named Conversation check is independent of the final Project/Tenant authorization. | Patch with the membership ordering group. |
| Edge — head/rebuild change during final Project checks | High. A change to native source or lifecycle need not alter the stored setup ETag synchronously. | Patch with the final proof ordering group. |
| Edge — same bytes rewritten to a new ETag before start | Low for wording. This is the same logical owner generation when exact content and terminal batch still match. Within-request row replacement must still be rejected. | Patch wording with the ETag group. |
| Edge — null selected projection falls into aggregate observer | Low. A deserialized null bypasses selected-only filtering before the exact owner lookup would refuse. | Patch argument/scope validation. |
| Verification — real signed adapter bypassed by fake | Medium. Positive Projects tests substitute the proof source and the EventStore tests build the bound request independently. | Patch loopback adapter test. |
| Verification — catalog change mid-inspection untested | Medium. Existing positive/negative controller fixtures hold the catalog fixed during the inspection. | Patch catalog-drift vector. |
| Verification — in-flight ordinary write fence untested | Medium. Existing delayed write starts after publication and stops at the outer marker check, not within the optimistic policy. | Patch forced interleaving. |
| Verification — singleton captures scope-configurable client | High. Supported Gateway tests register the existing delegated client as scoped. The proof singleton cannot safely take it directly. | Patch lifetime and verify. |
| Verification — authenticated cutover seed and comparator incompatible | High. Opt-in lane uses the ordinary seed and compares both raw freshness fields. Ordinary unit Release cannot establish that lane is green. | Patch or record the authenticated qualification blocker with the cutover group. |

## Verification

- `git diff --check` and focused EventStore owner-proof plus Projects Server projection/query tests, including persisted lag, rebuild, and recovery. Confirm actual enrolled host evidence before closing DW-48.
