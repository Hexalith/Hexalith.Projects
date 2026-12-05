---
type: "epic"
title: "Operators Run Projects Safely and Release Owners Decide from Evidence"
parent: "initiative-projects"
covers: ["R21", "R22", "R24", "R26", "R27", "R28", "R29", "R30", "R31", "R32", "R33", "R34", "R35", "R36", "R37"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "in-progress"
---

# Operators Run Projects Safely and Release Owners Decide from Evidence

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Establish bounded operator diagnostics and current surface behavior. Then qualify packages, authenticated isolation, accessibility, performance, resilience, deployment, rollback and stakeholder acceptance.

## Outcome

Prove safe operation and record the terminal release decision.

## Requirements

- R1 (parent R21, FR-21) — Record Project Audit Events. production owner 8.1.
- R2 (parent R22, FR-22) — Support Operator Read Access and Task Reconciliation. supporting work 8.1, 8.3, 8.4, 8.5.
- R3 (parent R24, FR-24) — Create Safe Diagnostic Export. production owner 8.2.
- R4 (parent R26, FR-26) — Grant Scoped Chatbot Authority. production owner 8.8.
- R5 (parent R27, NFR-1) — Security and privacy. production owner 8.8.
- R6 (parent R28, NFR-2) — Encryption and key management. production owner 8.11. supporting work 8.6, 8.7.
- R7 (parent R29, NFR-3) — Availability and recovery. production owner 8.10. supporting work 8.6.
- R8 (parent R30, NFR-4) — Durability and idempotency. production owner 8.10.
- R9 (parent R31, NFR-5) — Performance and scale. production owner 8.9.
- R10 (parent R32, NFR-6) — Pagination and export bounds. production owner 8.9. supporting work 8.2.
- R11 (parent R33, NFR-7) — Back-pressure and dependency control. production owner 8.9.
- R12 (parent R34, NFR-8) — Retention and transient data. production owner 8.1. supporting work 8.2.
- R13 (parent R35, NFR-9) — Accessibility. production owner 8.8. supporting work 8.3.
- R14 (parent R36, NFR-10) — Compatibility. supporting work 8.7.
- R15 (parent R37, NFR-11) — Release evidence. production owner 8.11. supporting work 8.1, 8.6, 8.7, 8.8, 8.9, 8.10.

## Done when

Complete AD-30 critical evidence at exact candidate scope and require both release owners to accept. Do not count skips, unavailable environments or recorded blockers as a pass.

## Boundaries

Operator-value stories 8.1–8.6 do not wait for the full release track. Full release approval remains only at Story 8.11.

## References

- Parent — [Projects initiative](../../initiative-projects.md#requirements)
- Epic specification — [Epic 8 entry and acceptance criteria](../../../planning-artifacts/epics.md#epic-8-operators-run-projects-safely-and-release-owners-decide-from-evidence)
- Planning sources — [Architecture spine](../../../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md), [UX design specification](../../../planning-artifacts/ux-design-specification.md), and [AD-30 requirements and evidence](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- Tracking evidence — [Final v6 sprint index](../../../implementation-artifacts/sprint-status.yaml) and [deferred-work ledger](../../../implementation-artifacts/deferred-work.md)
