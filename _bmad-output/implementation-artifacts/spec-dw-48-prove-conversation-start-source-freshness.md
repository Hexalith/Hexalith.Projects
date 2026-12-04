---
title: 'Prove Conversation-start setup freshness from the selected Project projection'
type: 'bugfix'
created: '2026-12-04'
status: 'draft'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/docs/read-cutover.md'
  - '{project-root}/docs/projection-catalog.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** The Project detail that supplies Conversation-start setup is not proven current against its own source stream and projection lifecycle. The supported response stamps Fresh, and retained v1 uses Tenant access for the label even though its watermark refers to a different source.

**Approach:** Bind freshness to the exact authorized setup row and the EventStore observations for that row. Keep Project freshness separate from Tenant, Project, Folder and Conversation authorization. An open prerequisite does not count as a fixed ledger entry.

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

## Open Questions

- **Delivery scope.** Pursue the EventStore owner prerequisite as a separate first stage while preserving the installed Projects topology (recommended, requires EventStore owner changes and qualified enrollment), or keep this Projects draft blocked until the platform owner provides compatible evidence (no runtime change now). A Projects-only head comparison would leave rebuild and row provenance unproven and cannot close DW-48.

## Code Map

- `src/Hexalith.Projects.Server/Queries/ProjectContextQueryExecutor.cs` loads and reauthorizes the exact supported row. `GetConversationStartSetupQueryHandler.cs` maps the result and currently stamps Fresh on a non-null setup.
- `src/Hexalith.Projects.Server/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandler.cs` writes a plain `ProjectDetailItem` with aggregate sequence, no owner receipt. `src/Hexalith.Projects.Contracts/Routing/ProjectsRuntimeCatalogDeclarations.cs` declares two named projections, one legacy callback, and computed domain queries.
- `src/Hexalith.Projects.Server/Queries/GetConversationStartSetupEndpoint.cs` and `src/Hexalith.Projects.Infrastructure/DaprProjectProjectionStore.cs` use the retained journal's global position. It is not the native Project aggregate sequence.
- `references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs` requires exactly one named FullReplay/reconciliation handler in the legacy coexistence mode. `references/Hexalith.EventStore/src/Hexalith.EventStore/Controllers/QueriesController.ProjectionCurrent.cs` requires a guarded owner selection. The metadata-only stream setting in `StreamsController.cs` is workload-wide. Projects' `src/Hexalith.Projects.Server/Authorization/ProjectChatBotAuthorityGateway.cs` already needs range reads under its current workload.

## Tasks & Acceptance

**Execution:**

- [ ] `references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DomainProjectionOwnerProof.cs` and owner-proof query tests — establish compatible, independently enrolled source/owner/lifecycle proof for the named setup route without weakening route coverage or existing writer fencing.
- [ ] `src/Hexalith.Projects.Server/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandler.cs` and `ProjectsServerServiceCollectionExtensions.cs` — bind SDK publication and authorized inspection to the actual durable setup row. An older row without proof is not current.
- [ ] `src/Hexalith.Projects.Server/Queries/ProjectContextQueryExecutor.cs`, `GetConversationStartSetupQueryHandler.cs` and `GetConversationStartSetupEndpoint.cs` — gate supported admission on proof and stop reporting retained Fresh from Tenant evidence. Preserve other Context operations and retained rollback contracts.
- [ ] `tests/Hexalith.Projects.Server.Tests/Queries/GetConversationStartSetupQueryHandlerTests.cs`, `GetConversationStartSetupTests.cs` and `tests/Hexalith.Projects.Server.Tests/Projections/ConversationStartSetup/ConversationStartSetupProjectionHandlerTests.cs` — exercise the matrix, both directions of independent Tenant/head evidence, and unchanged persisted values/ETags. Close `deferred-work.md` only with qualified evidence.

**Acceptance Criteria:**

- Given fresh Tenant authority and a lagging, rebuilding or unverifiable setup row, when Conversation-start reads it, then no supported setup is admitted and the retained adapter does not claim that row is Fresh.
- Given a matching row and head but a mismatched receipt or a changed rebuild generation, when inspection finishes, then it cannot establish freshness.
- Given current exact Project evidence but non-current authority, when the read runs, then Project freshness does not override the independent authorization decision.

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Verification

- `git diff --check` and focused EventStore owner-proof plus Projects Server projection/query tests, including persisted lag, rebuild, and recovery. Confirm actual enrolled host evidence before closing DW-48.
