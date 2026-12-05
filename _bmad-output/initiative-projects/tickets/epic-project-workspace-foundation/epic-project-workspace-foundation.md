---
type: "epic"
title: "Project Workspace Foundation"
parent: "initiative-projects"
covers: ["R1", "R2", "R3", "R4", "R5", "R19"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "done"
---

# Project Workspace Foundation

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Historical workspace foundation: scaffold and contracts, create/open/list/setup/archive, projection replay and operational hosting.

## Outcome

Ship a tenant-isolated, authenticated Projects workspace foundation.

## Requirements

- R1 (parent R1, FR-1) — Create Project. historical evidence only 1.4.
- R2 (parent R2, FR-2) — Open Project. historical evidence only 1.7.
- R3 (parent R3, FR-3) — Update Project Setup. historical evidence only 1.8.
- R4 (parent R4, FR-4) — Archive Project. historical evidence only 1.8.
- R5 (parent R5, FR-5) — List Projects. historical evidence only 1.7.
- R6 (parent R19, FR-19) — Validate Project Setup. historical evidence only 1.4, 1.8.

## Done when

The original foundation acceptance criteria establish a deployable workspace with Folder-first creation, authenticated access, replay-safe metadata and test-gated topology.

## Boundaries

Historical implementation evidence only. Later production-authority epics own current release qualification.

## References

- Parent — [Projects initiative](../../initiative-projects.md#requirements)
- Epic specification — [Epic 1 entry and acceptance criteria](../../../planning-artifacts/epics.md#epic-1-project-workspace-foundation)
- Planning sources — [Architecture spine](../../../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md), [UX design specification](../../../planning-artifacts/ux-design-specification.md), and [AD-30 requirements and evidence](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- Tracking evidence — [Final v6 sprint index](../../../implementation-artifacts/sprint-status.yaml) and [deferred-work ledger](../../../implementation-artifacts/deferred-work.md)

## Notes

- Retrospective — [historical retrospective index](epic-project-workspace-foundation-retrospective.md). The historical decision is unchanged.
