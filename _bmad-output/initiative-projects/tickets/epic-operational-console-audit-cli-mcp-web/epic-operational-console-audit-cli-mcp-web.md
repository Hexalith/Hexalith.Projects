---
type: "epic"
title: "Operational Console & Audit (CLI / MCP / Web)"
parent: "initiative-projects"
covers: ["R21", "R22"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "done"
---

# Operational Console & Audit (CLI / MCP / Web)

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Description

Historical operator console, audit, diagnostic export and parity implementation over safe Project metadata.

## Outcome

Provide safe historical operator diagnostics across surfaces.

## Requirements

- R1 (parent R21, FR-21) — Record Project Audit Events. historical evidence only 5.1.
- R2 (parent R22, FR-22) — Support Operator Read Access and Task Reconciliation. historical evidence only 5.2.

## Done when

The historical cases verify authenticated operator inspection, privacy, parity and accessible diagnostics, with original AppHost evidence.

## Boundaries

Historical CLI/MCP surfaces remain compatibility-only. Current supported adapters and operator-release criteria stay in Epics 6 and 8.

## References

- Parent — [Projects initiative](../../initiative-projects.md#requirements)
- Epic specification — [Epic 5 entry and acceptance criteria](../../../planning-artifacts/epics.md#epic-5-operational-console--audit-cli--mcp--web)
- Planning sources — [Architecture spine](../../../planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md), [UX design specification](../../../planning-artifacts/ux-design-specification.md), and [AD-30 requirements and evidence](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
- Tracking evidence — [Final v6 sprint index](../../../implementation-artifacts/sprint-status.yaml) and [deferred-work ledger](../../../implementation-artifacts/deferred-work.md)

## Notes

- Retrospective — [historical retrospective index](epic-operational-console-audit-cli-mcp-web-retrospective.md). The historical decision is unchanged.
