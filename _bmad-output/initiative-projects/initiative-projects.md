---
type: "initiative"
title: "Hexalith.Projects"
sources: ["_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md", "_bmad-output/planning-artifacts/epics.md"]
companions: ["_bmad-output/planning-artifacts/briefs/brief-Hexalith.Projects-2026-05-24/brief.md", "_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/ux-design-specification.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
---

# Hexalith.Projects

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Projects gives Hexalith.Chatbot a durable, Tenant-aware workspace spanning Conversations, one authorized Project Folder, File References, Memories and setup. It supports authorized context resumption and operator work, not generic project management.

## Outcome

Chatbot users resume useful work from the right, authorized Project. Operators get bounded and truthful diagnostics, and consequential decisions recover through durable server truth.

## Requirements

- R1 (FR-1) — Create Project. Chatbot can admit Project creation as an idempotent Durable Task. A Project becomes caller-visible and `Active` only after exactly one authorized Project Folder is verified and bound. Realizes UJ-2.
- R2 (FR-2) — Open Project. Chatbot can open an authorized Project to inspect its metadata, lifecycle state, Setup, and references. Admitting a Conversation’s first response also requires the membership check in FR-16 and the Setup outcome in FR-20. Realizes UJ-1.
- R3 (FR-3) — Update Project Setup. A Project User with Folder manage authority can update Project Setup used for Conversation continuity through Chatbot.
- R4 (FR-4) — Archive Project. An authorized Project User, Tenant Operator, or Tenant Project Administrator can archive an Active Project through server Preview, single-use confirmation, and an idempotent Durable Task. FR-23 defines the corresponding restore operation.
- R5 (FR-5) — List Projects. Authorized callers can list visible Active and Archived Projects.
- R6 (FR-6) — Link Conversation. An authorized Project User can link an existing Conversation to a Project. Realizes UJ-1 and UJ-3.
- R7 (FR-7) — Move Conversation Between Projects. An authorized Project User or Tenant Project Administrator can move a Conversation through Preview, single-use confirmation, and an idempotent Durable Task.
- R8 (FR-8) — Set Project Folder. A Project User sets the single Project Folder within FR-1 creation or FR-23 restore with manage on that Folder; a Project User with manage authority on both Folders or a Tenant Project Administrator can replace it through Preview and confirmation. A Tenant Project Administrator can bind the Project Folder of a quarantined legacy folderless Project through the same Preview and confirmation. Realizes UJ-2.
- R9 (FR-9) — Link File Reference. An authorized Project User can link a File Reference without changing the Project Folder.
- R10 (FR-10) — Link Memory. An authorized Project User can link a Memory. Realizes UJ-1 and UJ-3.
- R11 (FR-11) — Unlink Context Reference. An authorized Project User or Tenant Project Administrator can unlink a Conversation, File Reference, or Memory through Preview, confirmation, and an idempotent Durable Task. The Project Folder can be replaced but not removed from an Active Project.
- R12 (FR-12) — Resolve Project From Conversation. Chatbot can request Candidate Projects for a Conversation with no explicit Project. Realizes UJ-3.
- R13 (FR-13) — Resolve Project From Attachments. Chatbot can resolve Candidate Projects from an attached Project Folder or File References. Realizes UJ-2.
- R14 (FR-14) — Confirm Ambiguous Project. When resolution returns candidates that are not an existing confirmed membership, Chatbot presents an accessible, unselected comparison and records the Project User's choice through a Confirmation Artifact and Durable Task. This applies to `MultipleCandidates` and to any `SingleCandidate` that is an Inferred Association. Realizes UJ-3.
- R15 (FR-15) — Propose New Project. When no suitable Project exists, Chatbot can present a proposed Project and admit creation only after the Project User confirms a bound Preview. Realizes UJ-2.
- R16 (FR-16) — Get Project Context. Chatbot can request Project Context for an Active Project on behalf of a named Conversation. Realizes UJ-1 and UJ-4.
- R17 (FR-17) — Explain Context Selection. Authorized callers can obtain current metadata explaining why a reference was included or excluded. Realizes UJ-4.
- R18 (FR-18) — Refresh Project Context. Chatbot can request a read-only refresh after links, setup, authorization, or resource availability changes.
- R19 (FR-19) — Validate Project Setup. Projects validates setup and creation admission before accepting durable work.
- R20 (FR-20) — Retrieve Conversation-Start Setup. Chatbot can retrieve the subset of Project Setup needed to start or resume a Conversation.
- R21 (FR-21) — Record Project Audit Events. Projects records metadata-only audit events for consequential task admission and outcome, confirmed Project mutations, security-relevant confirmation outcomes, reconciliation, and Safe Diagnostic Export.
- R22 (FR-22) — Support Operator Read Access and Task Reconciliation. Tenant Operators and Tenant Project Administrators can inspect authorized Project metadata, lifecycle state, references, Durable Task status, confirmed resolution outcomes, and audit metadata.
- R23 (FR-23) — Restore Archived Project. An authorized Project User, Tenant Operator, or Tenant Project Administrator can restore an Archived Project through Preview, confirmation, and an idempotent Durable Task. Only an actor with FR-8 replacement authority may restore with a replacement or newly created Folder; when the prior Folder is missing or unreadable its permitted set is undefined, so such a restore is a Tenant Project Administrator operation under FR-8's rules. A Tenant Operator may only rebind the prior Folder. This is the restore counterpart to FR-4 and realizes UJ-5.
- R24 (FR-24) — Create Safe Diagnostic Export. A separately authorized Tenant Operator or Tenant Project Administrator can create a bounded Safe Diagnostic Export through Web, CLI, or MCP.
- R25 (FR-25) — Select Association Target. A Project User can pick the target of an additive association (a Project for a Conversation, File, or Memory link, or a Folder for FR-1/FR-23 binding) inside the Projects-owned selection component, producing Selection Evidence. Realizes UJ-1 and UJ-2.
- R26 (FR-26) — Grant Scoped Chatbot Authority. The Tenant owner can grant and revoke a scoped, expiring Chatbot authority for one Project. The grant is a delegated-operation record, not Project access (§2.1, §9 A-3).
- R27 (NFR-1) — Security and privacy. Every read, write, task, confirmation, audit event, and export is Tenant-, actor-, action-, target-, and current-version-scoped. Every referenced resource and the acting session are same-Tenant as the Project; authorization on both ends never substitutes for that predicate. Authorization is recomputed at every decision from current Folders and Tenant-role evidence. Authorization decisions bind to the original actor, never to workload identity. Trust-bearing mutations fail closed when authorization evidence is stale, unknown, rebuilding, or unavailable. Logs, telemetry, errors, measurement, and evidence carry Safe Metadata only.
- R28 (NFR-2) — Encryption and key management. Production traffic uses platform-approved authenticated encryption in transit. Durable Project, task, idempotency, and audit data uses platform-managed encryption at rest. Projects owns no private keys; approved platform KMS/secret-provider rotation and revocation evidence is release-blocking.
- R29 (NFR-3) — Availability and recovery. Authenticated metadata APIs and task admission target 99.9% monthly availability excluding planned maintenance. With required dependencies healthy, service RTO after process/node failure is 15 minutes, and accepted tasks resume or reach truthful `NeedsAttention` within 5 minutes.
- R30 (NFR-4) — Durability and idempotency. A Project event acknowledged as committed has RPO 0 within the configured primary-region durability domain. No Project admitted through v1 workflows is ever Active and folderless, and no caller-visible Active Project is folderless; legacy folderless Projects stay quarantined per §2.4 until reconciled. Equivalent retries return the same task; changed requests conflict. Accepted tasks are never silently dropped or duplicated.
- R31 (NFR-5) — Performance and scale. v1 supports 10,000 Projects per Tenant, 5,000 Context References per Project excluding its Folder, and 100,000 retained audit records per Project. Metadata reads target p95 under 500 ms at a data shape of 1,000 Projects and 500 references, and p95 under 1 second at the supported maximum. Durable-task admission targets p95 under 500 ms under authenticated warm steady-state with required dependencies available.
- R32 (NFR-6) — Pagination and export bounds. Cursor pages default to 50 and cap at 200. Safe Diagnostic Export obeys FR-24's per-export global size/row bounds and a per-Tenant limit of two concurrent exports.
- R33 (NFR-7) — Back-pressure and dependency control. Per Tenant, v1 supports 100 metadata reads/second with burst 200, 20 mutation admissions/second with burst 40, 1,000 nonterminal tasks, and 2 concurrent Safe Diagnostic Exports. Interactive dependency timeout defaults to 2 seconds and durable-step timeout to 10 seconds. Idempotent calls retry at most three times within 30 seconds before truthful waiting or intervention status. Overload returns structured retry guidance.
- R34 (NFR-8) — Retention and transient data. Active tasks remain pollable until terminal. A terminal result and its scoped idempotency record remain available for at least 30 days or for the result's lifetime, whichever is longer. Preview/Confirmation Artifacts expire after 15 minutes; Selection Evidence expires after 5 minutes. Audit metadata is retained at least 365 days and never less than applicable retained event-history obligations. Resolution Traces and generated exports are not persisted.
- R35 (NFR-9) — Accessibility. Chatbot candidate, confirmation, cancellation, recovery, and task journeys, plus operator read, mutation, and export journeys, conform to WCAG 2.2 AA. They are keyboard operable, visibly focused, announced to assistive technology, do not rely on color or timing alone, and are usable at 200% zoom and a width of 320 CSS pixels. Verification combines automated evidence with authenticated manual keyboard and screen-reader evidence.
- R36 (NFR-10) — Compatibility. Contracts are additive and serialization-tolerant unless a breaking change is explicitly approved. Historical v1 data and unversioned name-only creation remain readable/accepted throughout v1. Retirement requires a major version, migration notice, usage evidence, compatibility tests, and rollback evidence; event history is not rewritten.
- R37 (NFR-11) — Release evidence. Authenticated persisted-boundary, cross-Tenant, restart/concurrency, duplicate-delivery, lost-response, accessibility, privacy, performance, deployment, smoke, rollback, and stakeholder-acceptance evidence must pass. A failed critical case or unexplained critical skip blocks release; unavailable environments remain “not verified,” never “passed.”

## Constraints

- C1 — Keep Tenant, actor, current owner authorization and original target binding at every decision. Delegated authority never creates Project membership or replaces Folder authority.
- C2 — One authorized Folder per Active Project. Durable Tasks and read-model-confirmed completion own mutation truth. Interactive selection and confirmation remain on confidential surfaces.
- C3 — Preserve event history, additive contracts, metadata-only observability and existing approval boundaries.
- C4 — Epics 1–5 preserve historical evidence. Epics 6–8 are the only production-authority epics. The v7 ticket tree holds epic and story statuses. The authority ledger holds gate and decision records.

## Done when

- Authenticated workspace and context admission pass the availability and isolation checks (SM-1, SM-3).
- Durable decisions meet the correct-terminal-or-NeedsAttention and recovery requirements under retry, restart and lost response (SM-2).
- Metadata latency, bounded load and authenticated accessibility meet the stated acceptance thresholds (SM-4, SM-5).
- Every required critical row passes without unexplained skips, and both release owners accept the exact Story 8.11 candidate (SM-6, NFR-11).

## Boundaries

Advisory resolution does not confirm membership or authorize first-response admission. This snapshot neither enables a production capability nor changes a sibling owner’s contract.

## References

- [Product requirements](../planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md)
- [Product brief](../planning-artifacts/briefs/brief-Hexalith.Projects-2026-05-24/brief.md)
- [Architecture spine](../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md)
- [UX design specification](../planning-artifacts/ux-design-specification.md)
- [Reconciled v6 epics](../planning-artifacts/epics.md)
- [Production-authority ledger](production-authority.yaml)
- [Final v6 sprint index (historical)](../implementation-artifacts/sprint-status.yaml)
- [Deferred-work ledger](../implementation-artifacts/deferred-work.md)
- [AD-30 evidence matrix](../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- [sprint change proposal 2026 11 20](../planning-artifacts/sprint-change-proposal-2026-11-20.md)
- [sprint change proposal 2026 11 21](../planning-artifacts/sprint-change-proposal-2026-11-21.md)
- [Verified side-by-side migration](../migration-v6-v7/migration-v6-v7.md)
- [Full v7 cutover record](../migration-v6-v7/v7-cutover-plan.md)

## Notes

- FR-18 production owner is DW-85 in the [deferred-work ledger](../implementation-artifacts/deferred-work.md). Story 3.4 is historical implementation evidence. Story 6.3 is supporting Get/Explain only, not the supported Refresh owner.
- Action items and release evidence are maintained in their source ledgers and are not v7 work items.
