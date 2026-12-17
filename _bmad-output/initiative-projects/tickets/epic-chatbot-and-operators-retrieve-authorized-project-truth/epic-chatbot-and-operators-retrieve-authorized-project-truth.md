---
type: "epic"
title: "Chatbot and Operators Retrieve Authorized Project Truth"
parent: "initiative-projects"
covers: ["R1", "R2", "R5", "R12", "R13", "R14", "R15", "R16", "R17", "R18", "R19", "R20", "R21", "R22", "R27", "R31", "R35", "R36"]
sources: ["_bmad-output/planning-artifacts/epics.md", "_bmad-output/planning-artifacts/prds/prd-Hexalith.Projects-2026-05-24/prd.md"]
companions: ["_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml"]
status: "done"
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

- Decision: 2026-12-17 — The user approved Epic 6 as done for the non-container Debug Web source build (`EnableContainer=false`) at Projects `04ddbbc33ad592b7c71ab4ad209989cb6ad58da8` and its 14 pinned root gitlinks only. The [signed Story 6.7 / NFR-10 PASS](../../../test-artifacts/trace/source-qualification-sign-off-story-projects--e6-s7.md) resolves the December 14 blocker. Readiness remains `NOT_READY`. Before deployment cutover, fix Git provenance on the default/container artifact, rerun qualification and repeat the rollback drill against the new packet.

- Retrospective — [historical retrospective index](epic-chatbot-and-operators-retrieve-authorized-project-truth-retrospective.md). The recorded verdict is rejected. This archive reference does not reopen individual done stories.

- Decision: 2026-12-14 — Keep Epic 6 in progress and route one successor read-cutover qualification to the Projects maintainer and Test Architect, with the EventStore owner responsible for DW-48 publication. Keep the existing story and action statuses, the November 22 rejection, the December 6 acceptance scoped to `e2490842`, the final v6 sprint index, and the production-authority gates. [December 6 decision](../../../implementation-artifacts/epic-6-reassessment-2026-12-06.md) · [Approved qualification procedure](../../../planning-artifacts/sprint-change-proposal-2026-11-22.md#1-qualify-reversible-reads-on-one-pinned-revision)

### Successor qualification for Story 6.7 and NFR-10

1. **Projects maintainer and Test Architect.** Prepare one genuinely executed, distinct passing xUnit case for each of the 77 authenticated comparison cells and each of the seven pre-activation legacy security slices. Bind each to its case name and SHA-256-verified native XML. Provide independently bound contract-parity and identity-compatibility proofs. Preserve exact comparisons, current authority, Safe Metadata, indistinguishable denial, unchanged persisted bytes and ETags, and zero unexpected writes. [Receipt gate](../../../../src/Hexalith.Projects.Client/ProjectReadCutoverGate.cs) · [Compatibility evidence row](../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
2. **EventStore owner with the Projects maintainer.** On isolated authenticated infrastructure, publish the enrolled setup owner's native terminal receipt at a real Project's preserved ordinary checkpoint. Qualify, activate and read back the selected receipt through the signed owner query, leaving the independent `project-reads` route intact. Prove retained `Stale` with its exact legacy journal global-position watermark and supported `Fresh` with its exact aggregate stream version and selected terminal receipt. [First owner publication](../../../implementation-artifacts/spec-dw-48-qualify-first-setup-owner.md) · [Source freshness contract](../../../../docs/read-cutover.md#recorded-repairs-and-release-obligations)
3. **Projects maintainer and Test Architect.** After those prerequisites land, freeze one buildable `origin/main` commit and every direct gitlink. Use that clean, isolated Debug source build and the authenticated fixture with owned Dapr and both stores. Capture the source manifest, restore graph, commands, native XML and hashes. Bind the new v4 packet to the clean matching Web and Client revisions, compiled contract, and SHA-256 fingerprints of the loaded Web entry, Projects Client and Contracts, and EventStore Client and Contracts assemblies.
4. **Test Architect and Projects maintainer.** Observe `Supported` and explicit `LegacyRollback` in the actual built Web process on separate starts using the identical packet SHA-256. In a separate authenticated invocation bound to that SHA-256, execute all seven retained HTTP GETs and record the security and persisted read-only checks. Verify that stale, incomplete and mismatched evidence selects `Unavailable`. Update the cutover runbook and return the packet, separate rollback proof and dated, named owner sign-off to the Product Owner, or the exact failed check. Seek user confirmation to close Epic 6 only after this qualification passes. [Selection and rollback](../../../../docs/read-cutover.md#selection-and-rollback)

**Routing blocker on 2026-12-14.** The inspected `origin/main` at `1d25dfb8bd60040d5365f0da34b14c513e4d835a` still uses an aggregate native test, and the fixture lacks DW-48's enrolled owner publication and readback. The rollback helper selects modes inside Server.Tests. Story membership passed, and `python3 tools/planning/validate_production_authority.py --start-story 6.7` exited 1 with `BLOCKED: Story 6.7 cannot start from done`. The current tip is an inspection record. The qualification candidate can be frozen after the owners deliver the prerequisites. [Aggregate fixture](../../../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.Cutover.cs) · [Rollback helper](../../../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.RollbackProof.cs)
