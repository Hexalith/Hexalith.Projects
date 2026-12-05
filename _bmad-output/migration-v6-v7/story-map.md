# Proposed v7 story and authority mapping

This is a draft inventory for the side-by-side migration. All IDs, source v6 keys and statuses below come from the existing sprint index. Story titles come from the actual story headings in the reconciled epic file. The proposed plan basename is relative to that epic’s tickets folder. Matching record counts show the direct, numbered Markdown candidates at the existing implementation path, including alternate records. Counts are an aid to reconciliation, not a choice of baseline or acceptance evidence.

## Authority inputs

| Source path | SHA-256 |
| --- | --- |
| `_bmad-output/planning-artifacts/epics.md` | `52fe160fad89262fc6cea9a733f1537e8098d532601ffd019cab95dc2926355a` |
| `_bmad-output/implementation-artifacts/sprint-status.yaml` | `52e3422d6934862740c4d2c178ad02967454a471ddff68373fcbb1c636c61134` |
| `_bmad-output/implementation-artifacts/deferred-work.md` | `a47c3f2e9ea9acc7aad24471b87185e97d84a3f19461eda7e747ff42f5cf7465` |
| `_bmad-output/implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md` | `54888a62d1eab2138a329519bb08ec6b56c8115e0f7b99c55c8a38cb589837a8` |
| `_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json` | `c66dc5dccb7fafcc1928e3db523f532db01c1fc399abac80276f898f66857891` |

Representative fixed-path consumers include the production-authority validator and its test fixtures, CI’s guard test job, BMAD Loop state and configuration, and the supported-reads and topology runbooks. No original paths will move. The four pacing conditions below stay in their source ledgers and are not simplified into a single ready flag.

| Story | Status and scope to retain |
| --- | --- |
| 7.1 | Ready for isolated SDK-writer entry only. Governed entry remains gated. Preserve exact P1R scope, matching G-6 and the separate closure gates. |
| 8.1 | Blocked. Internal read implementation awaits Story 7.15 and governed acceptance evidence. The index separately records 7.1-P2 as accepted. |
| 8.8 | Blocked. Preserve the authoritative prerequisite evidence packages, including the externally blocked 8.8-P3. |
| 8.11 | Blocked. Preserve the prerequisite release evidence and the dated owner decisions required by the epic. |

The PRD and coverage map remain the source of requirement identifiers. Keep historical ownership (Epics 1–5) distinct from production authority (Epics 6–8). Coverage that lives in a deferred item stays there and will be cited by the snapshot rather than assigned to a story.

## Epic 1 · Project Workspace Foundation

Folder `epic-project-workspace-foundation`. Source epic status `done`. 9 entries (9 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 1.1 | Module scaffold & build/CI wiring | `1-1-module-scaffold-build-ci-wiring` | done | `story-module-scaffold-build-ci-wiring-plan.md` | 1 |
| 1.2 | Shared vocabulary, identifiers & payload taxonomy | `1-2-shared-vocabulary-identifiers-payload-taxonomy` | done | `story-shared-vocabulary-identifiers-payload-taxonomy-plan.md` | 1 |
| 1.3 | OpenAPI Contract Spine + generated typed client | `1-3-openapi-contract-spine-generated-typed-client` | done | `story-openapi-contract-spine-generated-typed-client-plan.md` | 1 |
| 1.4 | Create Project (end-to-end tracer bullet) | `1-4-create-project-end-to-end-tracer-bullet` | done | `story-create-project-end-to-end-tracer-bullet-plan.md` | 1 |
| 1.5 | Projection rebuild/replay & idempotency | `1-5-projection-rebuild-replay-idempotency` | done | `story-projection-rebuild-replay-idempotency-plan.md` | 1 |
| 1.6 | Tenant access & layered fail-closed authorization | `1-6-tenant-access-layered-fail-closed-authorization` | done | `story-tenant-access-layered-fail-closed-authorization-plan.md` | 1 |
| 1.7 | Open & List Projects | `1-7-open-list-projects` | done | `story-open-list-projects-plan.md` | 1 |
| 1.8 | Update Project Setup & Archive Project | `1-8-update-project-setup-archive-project` | done | `story-update-project-setup-archive-project-plan.md` | 1 |
| 1.9 | Aspire/Dapr/Workers topology & operational skeleton | `1-9-aspire-dapr-workers-topology-operational-skeleton` | done | `story-aspire-dapr-workers-topology-operational-skeleton-plan.md` | 1 |

## Epic 2 · Context References

Folder `epic-context-references`. Source epic status `done`. 7 entries (7 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 2.1 | Conversation Reference Read ACL (Projects → Conversations) | `2-1-conversation-reference-read-acl` | done | `story-conversation-reference-read-acl-plan.md` | 1 |
| 2.2 | Conversation project (re)assignment — upstream capability *(enabler / PR-1 / AR-G1)* | `2-2-conversation-project-reassignment-upstream-capability` | done | `story-conversation-project-reassignment-upstream-capability-plan.md` | 1 |
| 2.3 | Link & Move Conversation (write-side) | `2-3-link-move-conversation-write-side` | done | `story-link-move-conversation-write-side-plan.md` | 1 |
| 2.4 | Set & auto-create Project Folder | `2-4-set-auto-create-project-folder` | done | `story-set-auto-create-project-folder-plan.md` | 1 |
| 2.5 | Link/Unlink File Reference | `2-5-link-unlink-file-reference` | done | `story-link-unlink-file-reference-plan.md` | 1 |
| 2.6 | Memories linkage decision spike *(enabler / PR-4 / AR-G4)* | `2-6-memories-linkage-decision-spike` | done | `story-memories-linkage-decision-spike-plan.md` | 1 |
| 2.7 | Link/Unlink Memory | `2-7-link-unlink-memory` | done | `story-link-unlink-memory-plan.md` | 1 |

## Epic 3 · Project Context Assembly

Folder `epic-project-context-assembly`. Source epic status `done`. 5 entries (5 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 3.1 | Context-assembly policy & allowlist | `3-1-context-assembly-policy-allowlist` | done | `story-context-assembly-policy-allowlist-plan.md` | 1 |
| 3.2 | Get Project Context | `3-2-get-project-context` | done | `story-get-project-context-plan.md` | 1 |
| 3.3 | Explain Context Selection | `3-3-explain-context-selection` | done | `story-explain-context-selection-plan.md` | 1 |
| 3.4 | Refresh Project Context | `3-4-refresh-project-context` | done | `story-refresh-project-context-plan.md` | 1 |
| 3.5 | Retrieve Conversation-Start Setup | `3-5-retrieve-conversation-start-setup` | done | `story-retrieve-conversation-start-setup-plan.md` | 1 |

## Epic 4 · Project Resolution

Folder `epic-project-resolution`. Source epic status `done`. 5 entries (5 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 4.1 | Resolution engine (compute-on-demand) | `4-1-resolution-engine-compute-on-demand` | done | `story-resolution-engine-compute-on-demand-plan.md` | 1 |
| 4.2 | Resolve Project From Conversation | `4-2-resolve-project-from-conversation` | done | `story-resolve-project-from-conversation-plan.md` | 1 |
| 4.3 | Resolve Project From Attachments | `4-3-resolve-project-from-attachments` | done | `story-resolve-project-from-attachments-plan.md` | 1 |
| 4.4 | Confirm Ambiguous Project | `4-4-confirm-ambiguous-project` | done | `story-confirm-ambiguous-project-plan.md` | 1 |
| 4.5 | Propose New Project | `4-5-propose-new-project` | done | `story-propose-new-project-plan.md` | 1 |

## Epic 5 · Operational Console & Audit (CLI / MCP / Web)

Folder `epic-operational-console-audit-cli-mcp-web`. Source epic status `done`. 12 entries (12 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 5.1 | Audit timeline projection & metadata-only audit events | `5-1-audit-timeline-projection-metadata-only-audit-events` | done | `story-audit-timeline-projection-metadata-only-audit-events-plan.md` | 1 |
| 5.2 | Operator read access | `5-2-operator-read-access` | done | `story-operator-read-access-plan.md` | 1 |
| 5.3 | FrontComposer console shell & shared rendering | `5-3-frontcomposer-console-shell-shared-rendering` | done | `story-frontcomposer-console-shell-shared-rendering-plan.md` | 1 |
| 5.4 | Project inventory & detail views | `5-4-project-inventory-detail-views` | done | `story-project-inventory-detail-views-plan.md` | 1 |
| 5.5 | Reference inventory & health view | `5-5-reference-inventory-health-view` | done | `story-reference-inventory-health-view-plan.md` | 1 |
| 5.6 | Resolution Trace Workbench | `5-6-resolution-trace-workbench` | done | `story-resolution-trace-workbench-plan.md` | 1 |
| 5.7 | Audit timeline view & Safe Diagnostic Export | `5-7-audit-timeline-view-safe-diagnostic-export` | done | `story-audit-timeline-view-safe-diagnostic-export-plan.md` | 1 |
| 5.8 | Warnings queue & operational dashboard | `5-8-warnings-queue-operational-dashboard` | done | `story-warnings-queue-operational-dashboard-plan.md` | 1 |
| 5.9 | Audit-first maintenance actions | `5-9-audit-first-maintenance-actions` | done | `story-audit-first-maintenance-actions-plan.md` | 1 |
| 5.10 | MCP & CLI parity surfaces | `5-10-mcp-cli-parity-surfaces` | done | `story-mcp-cli-parity-surfaces-plan.md` | 1 |
| 5.11 | Cross-surface parity, responsive design & accessibility hardening | `5-11-cross-surface-parity-responsive-design-accessibility-hardening` | done | `story-cross-surface-parity-responsive-design-accessibility-hardening-plan.md` | 1 |
| 5.12 | Live AppHost operational-console verification | `5-12-live-apphost-operational-console-verification` | done | `story-live-apphost-operational-console-verification-plan.md` | 1 |

## Epic 6 · Chatbot and Operators Retrieve Authorized Project Truth

Folder `epic-chatbot-and-operators-retrieve-authorized-project-truth`. Source epic status `in-progress`. 8 entries (8 done).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 6.1 | List and open Projects through supported authenticated paths | `6-1-list-and-open-projects-through-supported-authenticated-paths` | done | `story-list-and-open-projects-through-supported-authenticated-paths-plan.md` | 52 |
| 6.2 | Retrieve Conversation-start setup with admission truth | `6-2-retrieve-conversation-start-setup-with-admission-truth` | done | `story-retrieve-conversation-start-setup-with-admission-truth-plan.md` | 2 |
| 6.3 | Retrieve assembled Project Context through supported read models | `6-3-retrieve-assembled-project-context-through-supported-read-models` | done | `story-retrieve-assembled-project-context-through-supported-read-models-plan.md` | 1 |
| 6.4 | Resolve authorized advisory Project suggestions | `6-4-resolve-projects-with-transient-current-explanations` | done | `story-resolve-projects-with-transient-current-explanations-plan.md` | 30 |
| 6.5 | Inspect Projects through an authenticated FrontComposer read surface | `6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface` | done | `story-inspect-projects-through-an-authenticated-frontcomposer-read-surface-plan.md` | 1 |
| 6.6 | Inspect Projects through an authenticated CLI read surface | `6-6-inspect-projects-through-an-authenticated-cli-read-surface` | done | `story-inspect-projects-through-an-authenticated-cli-read-surface-plan.md` | 1 |
| 6.7 | Cut over supported reads while preserving compatibility and rollback | `6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback` | done | `story-cut-over-supported-reads-while-preserving-compatibility-and-rollback-plan.md` | 1 |
| 6.8 | Split Hexalith.Projects.UI.Contracts from the packable Contracts package | `6-8-split-hexalith-projects-ui-contracts-from-contracts` | done | `story-split-hexalith-projects-ui-contracts-from-contracts-plan.md` | 1 |

## Epic 7 · Users Complete Durable Project Decisions and Recover Them

Folder `epic-users-complete-durable-project-decisions-and-recover-them`. Source epic status `backlog`. 17 entries (16 backlog, 1 ready-for-dev).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 7.1 | Activate a Project with exactly one authorized Folder | `7-1-activate-a-project-with-exactly-one-authorized-folder` | ready-for-dev | `story-activate-a-project-with-exactly-one-authorized-folder-plan.md` | 5 |
| 7.2 | Update Project Setup idempotently | `7-2-update-project-setup-idempotently` | backlog | — | 1 |
| 7.3 | Link an unassigned Conversation | `7-3-link-an-unassigned-conversation` | backlog | — | 0 |
| 7.4 | Move a Conversation between Projects | `7-4-move-a-conversation-between-projects` | backlog | — | 0 |
| 7.5 | Unlink a Conversation | `7-5-unlink-a-conversation` | backlog | — | 0 |
| 7.6 | Replace a Project Folder | `7-6-replace-a-project-folder` | backlog | — | 0 |
| 7.7 | Link an authorized File Reference | `7-7-link-an-authorized-file-reference` | backlog | — | 0 |
| 7.8 | Unlink a File Reference | `7-8-unlink-a-file-reference` | backlog | — | 0 |
| 7.9 | Link an authorized Memory | `7-9-link-an-authorized-memory` | backlog | — | 0 |
| 7.10 | Unlink a Memory | `7-10-unlink-a-memory` | backlog | — | 0 |
| 7.11 | Confirm an ambiguous Project choice | `7-11-confirm-an-ambiguous-project-choice` | backlog | — | 0 |
| 7.12 | Confirm a proposed new Project | `7-12-confirm-a-proposed-new-project` | backlog | — | 0 |
| 7.13 | Archive an Active Project | `7-13-archive-an-active-project` | backlog | — | 0 |
| 7.14 | Restore an Archived Project | `7-14-restore-an-archived-project` | backlog | — | 0 |
| 7.15 | Reconcile legacy and interrupted workflows | `7-15-reconcile-legacy-and-interrupted-workflows` | backlog | — | 0 |
| 7.16 | Select an association target | `7-16-select-an-association-target` | backlog | — | 0 |
| 7.17 | Cut over Project writes to the SDK writer in one fenced deploy | `7-17-cut-over-project-writes-to-the-sdk-writer` | backlog | — | 0 |

## Epic 8 · Operators Run Projects Safely and Release Owners Decide from Evidence

Folder `epic-operators-run-projects-safely-and-release-owners-decide-from-evidence`. Source epic status `in-progress`. 11 entries (8 backlog, 3 blocked).

| ID | Title | Original index key | Source status | Proposed plan | Numbered records |
| --- | --- | --- | --- | --- | ---: |
| 8.1 | Inspect task, audit, and reconciliation truth | `8-1-inspect-task-audit-and-reconciliation-truth` | blocked | `story-inspect-task-audit-and-reconciliation-truth-plan.md` | 1 |
| 8.2 | Create a bounded Safe Diagnostic Export | `8-2-create-a-bounded-safe-diagnostic-export` | backlog | — | 0 |
| 8.3 | Integrate conformant Project maintenance in the Web console | `8-3-integrate-conformant-project-maintenance-in-the-web-console` | backlog | — | 0 |
| 8.4 | Operate Projects through a deterministic CLI contract | `8-4-operate-projects-through-a-deterministic-cli-contract` | backlog | — | 0 |
| 8.5 | Operate Projects through agent-safe MCP contracts | `8-5-operate-projects-through-agent-safe-mcp-contracts` | backlog | — | 0 |
| 8.6 | Observe truthful dependency and projection health | `8-6-observe-truthful-dependency-and-projection-health` | backlog | — | 0 |
| 8.7 | Consume reproducible packages and supply-chain evidence | `8-7-consume-reproducible-packages-and-supply-chain-evidence` | backlog | — | 0 |
| 8.8 | Integrate authenticated isolation, privacy, parity, and accessibility evidence | `8-8-integrate-authenticated-isolation-privacy-parity-and-accessibility-evidence` | blocked | `story-integrate-authenticated-isolation-privacy-parity-and-accessibility-evidence-plan.md` | 0 |
| 8.9 | Meet bounded performance and back-pressure objectives | `8-9-meet-bounded-performance-and-back-pressure-objectives` | backlog | — | 0 |
| 8.10 | Prove cross-workflow resilience | `8-10-prove-cross-workflow-resilience` | backlog | — | 0 |
| 8.11 | Record the terminal production-release decision | `8-11-record-the-terminal-production-release-decision` | blocked | `story-record-the-terminal-production-release-decision-plan.md` | 0 |
