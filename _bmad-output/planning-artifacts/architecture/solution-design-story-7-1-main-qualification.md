---
title: Qualify Projects main for Story 7.1 governed entry without repinning
template: solution-design
status: final
updated: 2026-12-06
decision: proposed-for-owner-review
created: 2026-12-06
sources:
  - ../../implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json
  - ../../implementation-artifacts/evidence/epic7/7.1-g6-sign-off-47255679907.json
  - ../../implementation-artifacts/6-1-p1r-acceptance.json
  - ../../implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json
  - ../../specs/spec-6-1-p1r-revalidation-owner-acceptance/qualification-contract.md
  - ../../initiative-projects/production-authority.yaml
  - ../../../tools/qualification/run_g6_current.py
  - ../../../tools/qualification/install_g6_current_tools.py
  - ../../../.github/actions/prepare-g6-catalog/prepare.py
  - https://github.com/Hexalith/Hexalith.Builds/blob/66bafeb09d3c2871118887e5e2fae842335201c2/Props/dapr-toolchain-sha256.json
---

# Qualify Projects main for Story 7.1 governed entry without repinning

## Table of Contents

- [Executive summary](#executive-summary)
- [Problem and constraints](#problem-and-constraints)
- [Options considered](#options-considered)
- [Proposed solution](#proposed-solution)
- [Integration and data flows](#integration-and-data-flows)
- [Operational and security posture](#operational-and-security-posture)
- [Rollout and risks](#rollout-and-risks)
- [Cost and effort](#cost-and-effort)
- [Open questions](#open-questions)
- [Ordered owner handoff](#ordered-owner-handoff)
- [Paste-ready first implementation task](#paste-ready-first-implementation-task)

## Executive summary

Build the **EventStore-owned persisted P1R fixture first**. Then run a fresh, explicitly governed G-6 qualification on a reviewed Projects successor commit with the same dependency pins. Let G-6 take **archive identities only** from a reviewed Builds receipt for `66bafeb`. Keep the committed Builds dependency, Platform-selected catalog, CI execution pin, and archive producer as separate identities. This proposal is for owner review. The only approval on record for the successor is to **try** qualifying EventStore `a08ca16d` from source.

## Problem and constraints

- The [preflight recorded by `0d568a82`](../../implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json) tested Projects `d826a810` with EventStore `a08ca16d`. Five wire tests passed, the old fixture patch passed `git apply --check`, and the four Linux x64 Dapr runtime archive digests matched upstream. None proves persisted recovery or G-6. Projects main already requests Dapr runtime `1.19.3`, with CLI and .NET packages `1.19.1`.
- The [accepted G-6 result](../../implementation-artifacts/evidence/epic7/7.1-g6-sign-off-47255679907.json) is exact to Projects `5a42aabc`, run `47255679907` attempt `1`, and Dapr runtime `1.19.2`. Preserve that result and the [fixed EventStore 5.8.0 P1R record](../../implementation-artifacts/6-1-p1r-acceptance.json) byte-for-byte. The [entry guard](../../../tools/planning/validate_production_authority.py) binds them to the clean source checkout and exact root gitlinks. Main remains blocked. The ticket plan's isolated SDK-writer scope is unchanged and is not a fallback for governed entry.
- This design changes no pins, policy, authority, or ticket data. No Story 7.1 start or dispatch, release, cutover, package acceptance, or production topology change is in scope. G-4/G-5, the accepted P1/P2 and DW-63 evidence, and later closure gates remain separate. [Projects v7 authority](../../initiative-projects/production-authority.yaml) · [Story 7.1 plan](../../initiative-projects/tickets/epic-users-complete-durable-project-decisions-and-recover-them/tickets/story-activate-a-project-with-exactly-one-authorized-folder-plan.md)

## Options considered

| Option | Benefit | Decision |
| --- | --- | --- |
| Keep the current exact acceptance only | No new evidence machinery. The `5a42aabc` decision stays usable within its own scope. | Safe hold if the successor cannot qualify. Does not qualify main. |
| Advance the Builds gitlink to the archive producer | Uses the normal catalog location and avoids a second provenance input. | Outside scope. Changes the build graph and does not by itself fix the governed branch or prove P1R. |
| Use the existing non-governed runner or local Dapr installation | Useful for diagnosis. | Cannot qualify entry. It lacks governed evidence requirements and exact runtime provenance. |
| Keep pins and admit a reviewed archive-only receipt | Preserves existing dependency and workflow identities. Each provenance claim is verifiable. | Recommended. Requires a narrow acquisition/validation path and explicit governed execution. |

## Proposed solution

### Persisted source-only P1R

Reuse the prior EventStore `PublishedCompatibility` fixture seams for materialization, Host/Domain composition, scenario inventory, and runtime receipts. Build the fixture coordinator, Host, Domain, and Probe fresh in Debug using the exact Projects-declared EventStore, Builds, Commons, and Tenants sources and explicit project references. Verify `.deps.json`, resolved project edges, and assembly hashes from the running processes. Keep any reviewed fixture-only overlay separate and hash it. Do not patch the product under test, change a gitlink, use nested submodules, or let EventStore resolve from a feed, tag, or cached binary. Use an isolated authenticated Development topology with real Redis persistence, two independent Host/Domain peers and Dapr sidecars, and private Placement, Scheduler, Sentry and mTLS. [Prior fixture owner packet](../../implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json) · [Dapr self-hosted mTLS](https://docs.dapr.io/operations/security/mtls/#self-hosted)

Freeze a reviewed case map before running. Start from the historical 101 cases across 19 families (97 supported, 2 containment-only, 2 bounded refusals). Those are historical counts, not a successor quota. Map each prior case to an executed source analogue, preserved containment/refusal, or an explicitly reviewed package/tag-only exclusion with rationale. A missing, skipped, failed or newly unmapped required case blocks the result. The successor must prove the following.

| Boundary | Required persisted observation |
| --- | --- |
| Actor and route authority | Exercise the declared idempotency adapter and stock query/replay/projection actors with real authenticated requests. Independently check both peers agree on the serving root and activation epoch, with matching strong reads of committed root, ETag and state hash. Check that failed activation leaves no pending state or dispatch lease and denied or unknown routes and cross-tenant probes have no durable side effects. |
| Replay and projections | Assert full replay and snapshot-plus-tail against durable inventory, retention floor and snapshot coverage. Cover missing, corrupt, protected and unknown data with the recorded deny/unknown/refusal boundaries. Check JSON/typed XML authority round-trips, legacy unknown projection position and mixed-API tri-state behavior against durable watermark, cursor and projected state. Exercise reminder recovery. Responses alone do not count. |
| Fenced forward recovery | Freeze mutations and stop the old writer and both sidecars before the provider snapshot. Verify the backup and restore into a fresh private Redis. Resume one fenced writer, append at 13 from head 12, replay through 13 on a fresh host, and independently read durable head 13. Check floor 5, snapshot and event inventory, tenant isolation, and no competing writes. Earlier-point restores are containment-only. Writable rollback stays `null`. [Single-writer recovery (AD-17)](architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md#ad-17--adopted-cutover-is-shadow-read-first-and-single-writer-always) |
| Failure and cleanup | Exercise failure before and after the restore boundary. Compare durable state and prove fail-closed behavior, no leaks, and removal of the run's processes, containers, scratch and backup. Confirm shared resources are unchanged. |

Emit a separate, versioned **source-only P1R candidate result**, never a tagged/package acceptance lookalike. Bind it to the Projects source anchor and full root map, EventStore revision, both relevant Builds catalogs, effective tool/package graph, fixture and case-map hashes, provider/runtime identities, and retained native results. Include metadata-only route, persisted end-state, recovery and cleanup receipts, plus a replayable evidence audit. A fixture author can report success or failure, but cannot accept the result.

### Governed G-6 inputs

| Identity | Source and permitted use |
| --- | --- |
| Projects dependency graph | Root Builds `d7dac156` and Platform `806982ba` at preflight. Both EventStore roots are `a08ca16d`. Preserve the entire root gitlink map. Evaluate actual AppHost and transitive package graphs, including Platform's existing package-mode file host. |
| Platform-selected catalog | Read `Props/Directory.Packages.props` from Builds `3c33e746`, the gitlink declared by Platform `806982ba`. Keep the existing catalog-acquisition receipt and bind the raw Git blob digest `07ad303a2b12ab731633039b175e4c16424dcb59329b310ff842c907ee74bf99`. Bind the separately observed Projects Builds `d7dac156` catalog digest `ebce1bacdd15f43ccaef6210f2acf2875670ee1e328c005ebe8de69856f375d4`. The difference requires review of this exact pair and a rationale. Do not apply the historical `b25188c` override. |
| CI execution source | Keep the committed reusable Builds workflow/action SHA (`6ad5854a` in the preflight source). The archive receipt is not a workflow ref or a replacement for the pinned auditor. |
| Archive producer | Read only `Props/dapr-toolchain-sha256.json` at full Builds commit `66bafeb09d3c2871118887e5e2fae842335201c2`. Its raw blob SHA-256 is `ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095`. Those bytes name `daprd`, `placement` and `scheduler` at `1.19.3`, and CLI `1.19.1`. **Sentry is not in this blob.** For the authenticated P1R fixture, verify Sentry independently against the official release and preflight hash and label it as upstream evidence. Obtain separate Builds-owner review for any governed use of that extra identity. [Producer manifest](https://github.com/Hexalith/Hexalith.Builds/blob/66bafeb09d3c2871118887e5e2fae842335201c2/Props/dapr-toolchain-sha256.json) · [Dapr release assets](https://github.com/dapr/dapr/releases/expanded_assets/v1.19.3) |

## Integration and data flows

```mermaid
flowchart LR
    S[Exact Projects source and root gitlinks] --> P[Persisted source-only P1R]
    S --> A[Builds tuple and graph audit]
    B[Reviewed Builds archive blob] --> V[Verify runtime bytes before launch]
    V --> P
    V --> G[Explicit governed G-6]
    P --> R[Independent P1R result acceptance]
    R --> G
    C[Platform-selected catalog receipt] --> G
    A --> G
    W[Green renderer and workflow gates] --> G
    G --> E[Independent exact G-6 result acceptance]
```

1. **Acquire.** Reuse the read-only acquisition pattern in [prepare-g6-catalog](../../../.github/actions/prepare-g6-catalog/prepare.py), with a distinct `dapr-archive-acquisition.json`. Read the regular Git blob by full commit, using the canonical Builds origin and scratch object storage if needed. No checkout, refs, index, gitlinks, or package catalog change. A committed, owner-reviewed successor selection binds the producer commit/path/blob SHA-256, Linux `amd64`, exact versions, archive names and checksums, and named approval. CI verifies the bytes against that selection, verifies each download before extraction, and records the launched executable hashes and version checks. Never execute code from `66bafeb` or accept a caller-supplied catalog or mutable URL as authority.
2. **Launch.** Adapt [the installer](../../../tools/qualification/install_g6_current_tools.py) to consume that verified receipt for `1.19.1`/`1.19.3`. Use the verified `daprd` executable and run the verified Placement and Scheduler executables in the existing run-owned containers, via read-only mounts and a reviewed digest-pinned base. Preserve the fixture's container names, ports, readiness and restart contract. Confirm the base can launch these exact binaries before proceeding. The old `daprio/dapr` image digest table is a second blocker. Archive hashes are not OCI manifest digests, and neither a mutable `1.19.3` tag nor an old image qualifies. Record Sentry as exercised only in a lane that actually runs it.
3. **Run governed.** Replace the `daprRuntime == "1.19.2"` control in [the runner](../../../tools/qualification/run_g6_current.py) with explicit governed selection. Use a tracked successor selection document that binds governed mode to the exact approved policy digest without adding fields to the strict Builds v1 policy schema. Keep the historical path intact. Have the [CI gate](../../../tests/tools/run_g6_ci_gate.py) use the same policy for restore and qualification, and require governed execution with no pending-policy exception, legacy fallback, evidence reuse, or green `not required` substitution. Use the existing Builds audit/validate for schema, tuple, package graph, material fingerprint and exact source. Include the selection and archive authority inputs in that fingerprint. Add a governed receipt check around the auditor for the new archive, catalog, and matching P1R receipts. Missing or unknown policy mode or any mismatch must fail before resources start. Preserve the ordinary Release/package and release gates.
4. **Validate and retain.** Audit before and after, check exact source and disk state, and rehash the governed receipts. Require all ten AppHost build targets, fresh tested binaries, all 21 named support selectors yielding **33/33** native cases, and **1/1** real PostgreSQL two-sidecar stop/restart with zero failures or skips. Keep digest-pinned PostgreSQL and Redis, Redis `PONG` and version proof, the native CTRF reports, all three capture documents, provenance and owned-resource cleanup. Retain the hosted run/attempt/job/artifact IDs, archive hash and `result.json` hash. Do not infer the effective tuple from the historical policy. Measure it, including the observed Aspire `17.0.1` selection and Toolkit exception. If the current pinned graph or a direct pin fails audit, stop for the owner. Do not suppress the check or change the graph under this scope.

## Operational and security posture

Use `run-with-temp`, fresh checkout inputs, synthetic tenants, ephemeral credentials and unique resource names. Keep shared services untouched. Retain sanitized evidence outside scratch, never payloads, raw tokens, or full business command bodies. Use nonzero exit and unqualified diagnostics for unavailable inputs, bad archive bytes, failed runtime observations, missing native evidence, or failed cleanup. In the G-6 installer, runner and CI gate tests, reject changed producer bytes, missing Sentry provenance when required, old control-plane binaries, wrong catalogs or source SHA, missing receipts, and an attempt to route `1.19.3` through the old non-governed path. Verify the old exact-candidate path still behaves identically. [Projects payload taxonomy](../../../docs/payload-taxonomy.md)

## Rollout and risks

- **Renderer repair is independent.** Hosted run `47647625182` failed `Validate shared skill renderer` in `workflow-gates`. The dependent G-6 job was skipped, so there is no G-6 artifact from that run. Reproduce the renderer test at the failed SHA, repair it through the shared renderer owner and CiCd where workflow delivery is involved, and keep `needs: workflow-gates` and the test enabled. A green renderer is necessary, not qualification. [Failed workflow policy job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47647625182/job/146076110553) · [Skipped G-6 job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47647625182/job/146080135177)
- **Freeze a committed successor.** `d826a810` is preflight provenance, not a SHA that can contain later fixes. Keep its root pins, commit reviewed harness/policy/CI changes through their owners, and qualify the exact committed Projects successor from clean sources. P1R must match the final governing source and relevant materials. Recapture it on the frozen candidate if the earlier attempt cannot bind it exactly. A later source or policy change invalidates the hosted result for entry.
- **Do not move authority with the tooling.** If the effort fails, discard the scratch run and retain its failed receipt. Main stays blocked. Only a separate, explicit decision may add a successor acceptance and extend the authority guard to recognize that exact candidate alongside `5a42aabc`. That later change must keep clean-checkout, exact-root-map, live-ledger and digest checks intact. Stage and run the required authority index validation before publishing and again afterward. No acceptance or guard change as part of this design or first task.

## Cost and effort

The main work is recovering the persisted fixture and proving input provenance. Reuse EventStore's fixture and the existing Linux hosted runner. Add no production infrastructure, new feeds, or runtime services. Hosted qualification remains bounded by the current 90-minute job budget. A run that cannot complete within the configured limits is incomplete evidence.

## Open questions

- **Builds and Platform, before hosted policy approval.** Verify the digest-pinned control-plane base, package-graph and catalog compatibility on the exact candidate. If the existing pins cannot satisfy the audited tuple, escalate for a new decision instead of making an exception in code.
- **EventStore and Test Architect, before the persisted attempt.** Confirm the case-by-case disposition and the approved fixture-only delta. Leave unsupported cases visible and resolve any loss of an existing source-observable assertion before proceeding.

## Ordered owner handoff

| Order | Owner | Deliverable and decision boundary |
| --- | --- | --- |
| 1 | EventStore owner with Test Architect | Adapt and attempt the persisted source-only P1R fixture. Produce an unaccepted, independently auditable packet or an exact blocker. This is the first implementation task. |
| 2 | Builds owner, then Platform owner | Review the archive-only receipt and actual runtime launch provenance. Review the exact Platform source, both catalog identities and effective graph. Platform source review is not published module intake. CiCd can route the separate renderer repair in parallel with steps 1–2. |
| 3 | Projects G-6 maintainer and CiCd owner | Prepare the explicit governed runner, dated successor policy and supported hosted delivery, with unchanged dependency and workflow refs. G-6 Policy Owner and Builds owner approve the exact tuple, exception and execution scope before any governed run. Freeze the clean Projects successor with the original root pins. [CiCd ownership contract](https://github.com/Hexalith/Hexalith.CiCd/blob/main/templates/partials/ownership-block.txt.j2) |
| 4 | EventStore, Builds, Solution Architect and Test Architect | Review and separately accept the exact matching persisted P1R result, if earned. Preflight approval and a measured pass are not this decision. |
| 5 | Projects G-6 maintainer, then G-6 Policy Owner, Builds, Platform and Test Architect | Obtain and independently accept a fresh, matching hosted G-6 result only if every governed check passes. Escalate an exact result for a separate Projects authority decision. Keep Story 7.1 blocked on main pending that decision. |

## Paste-ready first implementation task

```text
$bmad-build — In the EventStore owner workspace, implement and attempt only the
persisted source-only P1R fixture for the Projects Story 7.1 prerequisite.
Read this design in the sibling Projects repo:
../projects/_bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md
Use the preflight recorded in Projects commit 0d568a82. The baseline is Projects
d826a810 with EventStore a08ca16d at both Projects root EventStore gitlinks.
The approval is to try this source basis, not to accept a result.

Adapt the 2026-11-30 compatibility harness in a run-with-temp workspace. Create
a reviewable fixture-only delta and case map. Build and verify the loaded Host,
Domain and Probe from the exact declared sources with no EventStore package or
tag fallback. Use authenticated private Dapr 1.19.3 with verified Linux amd64
archives, CLI and .NET packages 1.19.1, and real Redis. Prove actor and route
authority, durable replay/projection, tenant and refusal boundaries, and fenced
forward restore with independent head readback and owned-resource cleanup.

Return the fixture diff, case dispositions and unaccepted candidate packet with
exact inputs, commands, native results and evidence hashes, or the exact
blocker. Preserve the historical fixed P1R and 5a42aabc acceptance. Do not change
product sources under test, dependency pins, hosted policy, the renderer,
ticket status or the authority guard. Do not start or dispatch Story 7.1, or
grant release or cutover authority. Main stays blocked.
```
