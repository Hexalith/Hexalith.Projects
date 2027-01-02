---
type: "epic"
title: "Users Complete Durable Project Decisions and Recover Them"
parent: "initiative-projects"
covers: ["R1", "R3", "R4", "R6", "R7", "R8", "R9", "R10", "R11", "R14", "R15", "R19", "R23", "R25", "R26", "R27", "R30", "R34", "R36"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "docs/adr/durable-task-commit-boundary.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "in-progress"
---

# Users Complete Durable Project Decisions and Recover Them

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Run Projects-owned writes as platform Durable Tasks with explicit confirmation, restart recovery, owner receipts and a single fenced writer cutover.

## Outcome

Make consequential Project decisions durable and recoverable.

## Requirements

- R1 (parent R1, FR-1) — Create Project. production owner 7.1. supporting work 7.16.
- R2 (parent R3, FR-3) — Update Project Setup. production owner 7.2.
- R3 (parent R4, FR-4) — Archive Project. production owner 7.13.
- R4 (parent R6, FR-6) — Link Conversation. production owner 7.3. supporting work 7.16.
- R5 (parent R7, FR-7) — Move Conversation Between Projects. production owner 7.4.
- R6 (parent R8, FR-8) — Set Project Folder. production owner 7.6. supporting work 7.1.
- R7 (parent R9, FR-9) — Link File Reference. production owner 7.7.
- R8 (parent R10, FR-10) — Link Memory. production owner 7.9.
- R9 (parent R11, FR-11) — Unlink Context Reference. production owner 7.5, 7.8, 7.10. supporting work 7.6.
- R10 (parent R14, FR-14) — Confirm Ambiguous Project. production owner 7.11.
- R11 (parent R15, FR-15) — Propose New Project. production owner 7.12. supporting work 7.1.
- R12 (parent R19, FR-19) — Validate Project Setup. production owner 7.1.
- R13 (parent R23, FR-23) — Restore Archived Project. production owner 7.14.
- R14 (parent R25, FR-25) — Select Association Target. production owner 7.16. supporting work 7.1, 7.3, 7.7, 7.9, 7.14.
- R15 (parent R26, FR-26) — Grant Scoped Chatbot Authority. supporting work 7.17.
- R16 (parent R27, NFR-1) — Security and privacy. supporting work 7.1.
- R17 (parent R30, NFR-4) — Durability and idempotency. supporting work 7.1, 7.15, 7.17.
- R18 (parent R34, NFR-8) — Retention and transient data. supporting work 7.2, 7.4.
- R19 (parent R36, NFR-10) — Compatibility. supporting work 7.15, 7.17.

## Done when

Establish Folder-first activation, recoverable command truth, replay and owner-auth equivalence, and one drained SDK-writer cutover without a mixed-writer state.

## Boundaries

Preserve G-1/G-2 and applicable identity/hosting gates. Isolated Story 7.1 entry is not governed entry or cutover. Acknowledgements and notifications are not completion.

## Delivery and next work

**2027-01-01 · Setup is blocked before enrollment.** The board shows Setup as refined in backlog and Archive and Link Conversation as planned. The [Projects guard](../../../../tools/planning/validate_production_authority.py) holds all three in backlog for scheduling. Index and membership checks passed. Setup’s start check returned exit 1, so the sequence stopped there. The [Archive spec](../../spec-7-13-archive-an-active-project.md) and [isolated build result](../../durable-task-primitives-7-2-7-13-result.md) grant no entry.

| Story | Evidence at Projects `b314c9b4` | Remaining acceptance |
| --- | --- | --- |
| 7.2 · Update Setup | Task-only admission, private intent, fenced append and exact-version step 2 read. The build recorded 18/18 policy and 33/33 two-replica tests. | Prove fresh Folder manage and named Conversation membership after restart, retained task state and one authorized update in the governed Setup suite (`fr-3`). |
| 7.13 · Archive | Single-use confirmation, fenced archive, generation-specific claim release and exact-version step 3 read. The build recorded 27/27 read and 13/13 two-replica tests. | Independently prove live actor and surface checks, inspection and denial audit, claim safety and read confirmation in the governed Archive suite (`fr-4`). |

1. **Qualify Setup first.** Both EventStore pins now include the three primitives. Follow the [ordered owner prompts](../../../implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#ordered-prompts-for-the-owning-repositories) to settle private target verification, obtain current original-actor decisions and qualify the worker, provider and evidence tooling. Require independent Setup acceptance before qualifying Archive under its own guard and evidence. Keep both external rows open.
2. **Refine 7.3 · Link an unassigned Conversation after Setup and Archive acceptance.** It supplies the first-link path for ambiguous choice (7.11) and proposed creation (7.12). The [native membership read](../../../../references/Hexalith.Conversations/src/Hexalith.Conversations.Server/Queries/ConversationQueryHandler.cs) withholds unassigned Conversations. Require Conversations to prove current actor read and absence of both current and prior membership explicitly. A missing result cannot authorize a link. Pin the expected-version assignment, receipt and status lookup for recovery (G-2). Live selection stays with 7.16. Restore (7.14) still needs Folder replacement (7.6) and Archive (7.13).
3. **Require explicit scheduling.** Check membership with `python3 tools/planning/validate_production_authority.py --story-id <id>`. The owner must open the scheduling boundary and the matching `--start-story <id>` must pass before development. The isolated 7.1 scope applies only to Folder-first activation. Keep readiness `NOT_READY`, reconciliation with 7.15, writer cutover with 7.17 and release with 8.11.

## References

- Parent — [Projects initiative](../../initiative-projects.md#requirements)
- Epic specification — [Epic 7 entry and acceptance criteria](../../../planning-artifacts/epics.md#epic-7-users-complete-durable-project-decisions-and-recover-them)
- Planning sources — [Architecture spine](../../../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md), [AD-12 durable task commit boundary ADR](../../../../docs/adr/durable-task-commit-boundary.md), [UX design specification](../../../planning-artifacts/ux-design-specification.md), and [AD-30 requirements and evidence](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- Tracking evidence — [Final v6 sprint index](../../../implementation-artifacts/sprint-status.yaml), [deferred-work ledger](../../../implementation-artifacts/deferred-work.md), and [reconciled Story 7.2 owner-handoff plan](../../../implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md)

## Notes

- Decision: 2027-01-01 — Keep 7.2 Setup → 7.13 Archive → 7.3 Link Conversation. The [pinned-source reassessment](../../../implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#current-qualification-handoff) supersedes the December pin advice. Credit the task primitives, ordinary callback fix and matching catalog contents in their verified scopes. Preserve the 7.1 closure, story states, dependency graph, authority and release gates.

- Decision: 2026-12-06 — Accept the signed G-6 attempt 1 for Story 7.1 governed-entry checks only on Projects `5a42aabc` with its exact gitlinks and Dapr 1.19.2 tuple. Current main does not inherit that acceptance. Story status, dispatch, release and writer cutover are unchanged. [Authority record](../../production-authority.yaml#story_7_1_governed) · [Signed G-6 job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47255679907/job/144784042997)
- Decision: 2026-12-19 — Accept the hosted G-6 successor run `50488262090` (attempt 1, job `155789765737`, artifact `17310669647`) for Story 7.1 governed-entry checks only on Projects `d29c3433` with its exact 14 root gitlinks, selection `2026-12-19-dapr-runtime-1193.json`, matching source-only P1R receipt, and Dapr 1.19.3 tuple, while preserving `5a42aabc` (Dapr 1.19.2). Later commits on main do not inherit this acceptance. Story status, dispatch, release and writer cutover are unchanged. [Authority record](../../production-authority.yaml#story_7_1_governed) · [Signed G-6 job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/50488262090/job/155789765737)
- Decision: 2026-12-19 — Keep Story 7.1 governed work paused on the Folder-first merge `ea27e0ac`. Require a fresh persisted P1R result, explicit execution approval, hosted G-6 qualification, owner acceptance and a passing governed check for this exact source. Preserve both prior acceptances and refer the earlier P1R evidence discrepancy to the owners. No status or cutover change. [Qualification runbook](../../../../docs/runbooks/story-7-1-governed-entry.md)
- 2026-12-20 — The owner accepted [G-6 run 50646958446](https://github.com/Hexalith/Hexalith.Projects/actions/runs/50646958446) and the [fresh persisted P1R receipt](../../../implementation-artifacts/evidence/epic7/7.1-p1r-source-only-ea27e0ac.json) for Projects `ea27e0ac`, its 14 root pins and Dapr 1.19.3. Governed entry still requires the live guard to pass on that exact clean source. The earlier acceptances retain their original scope. Story status and cutover are unchanged.
- Decision: 2026-12-26 — Close Story 7.1 for the bounded non-shipped SDK-writer source slice only ([source-closure receipt](../../../implementation-artifacts/evidence/epic7/7.1-source-closure-receipt.json)), covering isolated capability `540f3f65`, governed hardening merge `ea27e0ac` (G-6 run `50646958446`), Q-4/Q-6 fixes in `50ce40b0`, and fresh verification on `4ff81cd3` (`736/736` Release, `751/751` Debug source, `6/6` two-replica Docker Dapr `1.19.3` + Redis). Preserve all three exact-SHA governed-entry candidates (`ea27e0ac`, `d29c3433`, `5a42aabc`) without extending exact-SHA G-6 acceptance to `4ff81cd3`. Keep G-4 persisted TRX rows (`fr-1`, `fr-19`) on `6.1-P0`/Epic 8, live positive supplied-Folder FR-25 selection integration on Story 7.16 (`fr-25`, gated on `8.8-P3-H`), deployed writer cutover on Story 7.17, Story 7.2 in `backlog` pending its four upstream owner contracts, overall readiness `NOT_READY`, and release on Story 8.11.
- Decision: 2026-12-26 — Replan Epic 7 around EventStore-first AD-12 delivery after [durable-task-commit-boundary.md](../../../../docs/adr/durable-task-commit-boundary.md) (`8181f13c`) superseded the 2PC/cross-owner-CAS assumptions in [7.2-governed-qualification-preflight.md](../../../implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md). Reconcile Stories 7.2–7.15 references and intra-epic prerequisites (`7.11` after `7.3`/`7.4`, `7.12` after `7.1`/`7.3`/`7.7`, `7.14` after `7.6`/`7.13`, `7.15` after `7.1`–`7.14`), declare Epic 7/8 cross-epic prerequisites in the initiative breakdown, refine Story 7.2 in `backlog` without changing `production-authority.yaml` or `validate_production_authority.py`, and sequence upstream delivery of `Hexalith.EventStore`'s three minimal Durable Task primitives before building additional isolated SDK-writer slices in `Hexalith.Projects` (with Story 7.13 next once EventStore primitives land).
- Decision: 2026-12-27 — Supersede the prior EventStore build and Archive sequencing advice with the [delivery and qualification order](#delivery-and-next-work). Credit both isolated implementations without closing either story. Preserve the 7.1 source closure, all dependencies and the existing start and release gates.
