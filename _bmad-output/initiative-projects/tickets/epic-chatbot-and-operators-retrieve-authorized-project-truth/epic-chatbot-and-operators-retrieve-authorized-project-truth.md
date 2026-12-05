---
type: "epic"
title: "Chatbot and Operators Retrieve Authorized Project Truth"
parent: "initiative-projects"
covers: ["R1", "R2", "R5", "R12", "R13", "R14", "R15", "R16", "R17", "R18", "R19", "R20", "R21", "R22", "R27", "R31", "R35", "R36"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "in-progress"
---

# Chatbot and Operators Retrieve Authorized Project Truth

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Authorization-filtered list, open, Conversation-start setup, Get/Explain and bounded advisory resolution via supported EventStore query handlers and authenticated read surfaces.

## Outcome

Serve current authorized Project reads with a reversible cutover.

## Requirements

- R1 (parent R1, FR-1) — Create Project. supporting work 6.1.
- R2 (parent R2, FR-2) — Open Project. production owner 6.1.
- R3 (parent R5, FR-5) — List Projects. production owner 6.1.
- R4 (parent R12, FR-12) — Resolve Project From Conversation. production owner 6.4.
- R5 (parent R13, FR-13) — Resolve Project From Attachments. production owner 6.4.
- R6 (parent R14, FR-14) — Confirm Ambiguous Project. supporting work 6.4.
- R7 (parent R15, FR-15) — Propose New Project. supporting work 6.4.
- R8 (parent R16, FR-16) — Get Project Context. production owner 6.3. supporting work 6.7.
- R9 (parent R17, FR-17) — Explain Context Selection. production owner 6.3. supporting work 6.4, 6.7.
- R10 (parent R18, FR-18) — Refresh Project Context. supporting work 6.3.
- R11 (parent R19, FR-19) — Validate Project Setup. supporting work 6.7.
- R12 (parent R20, FR-20) — Retrieve Conversation-Start Setup. production owner 6.2. supporting work 6.7.
- R13 (parent R21, FR-21) — Record Project Audit Events. supporting work 6.5, 6.6.
- R14 (parent R22, FR-22) — Support Operator Read Access and Task Reconciliation. production owner 6.5, 6.6.
- R15 (parent R27, NFR-1) — Security and privacy. supporting work 6.1, 6.5.
- R16 (parent R31, NFR-5) — Performance and scale. supporting work 6.1, 6.4, 6.7.
- R17 (parent R35, NFR-9) — Accessibility. supporting work 6.5.
- R18 (parent R36, NFR-10) — Compatibility. production owner 6.7. supporting work 6.1.

## Done when

Authenticate, filter before paging, prove truthful context and advisory degradation, and record exact read-equivalence and reversible cutover evidence.

## Boundaries

No consequential writes or terminal release acceptance. The revised 6.4 advisory scope stands, and DW-85 owns supported Refresh and Reference Trust Index.

## References

- Parent — [Projects initiative](../../initiative-projects.md#requirements)
- Epic specification — [Epic 6 entry and acceptance criteria](../../../planning-artifacts/epics.md#epic-6-chatbot-and-operators-retrieve-authorized-project-truth)
- Planning sources — [Architecture spine](../../../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md), [UX design specification](../../../planning-artifacts/ux-design-specification.md), and [AD-30 requirements and evidence](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- Tracking evidence — [Final v6 sprint index](../../../implementation-artifacts/sprint-status.yaml) and [deferred-work ledger](../../../implementation-artifacts/deferred-work.md)
- Supplements — [6-1-p1r-revalidation-owner-acceptance](../../../specs/spec-6-1-p1r-revalidation-owner-acceptance/SPEC.md), [6-4-owner-metadata-reference-trust](../../../specs/spec-6-4-owner-metadata-reference-trust/SPEC.md)

## Notes

- Retrospective — [historical retrospective index](epic-chatbot-and-operators-retrieve-authorized-project-truth-retrospective.md). The recorded verdict is rejected. This archive reference does not reopen individual done stories.
