---
title: "Epic 6 successor read-cutover qualification harness"
type: feature
created: "2026-12-14"
status: built
baseline_revision: "1d25dfb8bd60040d5365f0da34b14c513e4d835a"
route: full
route_source: auto
risk: high
review: quick
review_source: pinned
lenses_ran: [quick]
review_loop_iteration: 1
context: [docs/read-cutover.md, docs/payload-taxonomy.md, _bmad-output/implementation-artifacts/spec-dw-48-qualify-first-setup-owner.md]
---

<frozen-after-approval reason="human-owned intent">

## Intent

The December 14 successor qualification needs individually executed, hash-bound receipts for NFR-10. The Projects harness will run the authenticated matrix and legacy security cases, assemble a complete v4 packet, observe the actual Web selector, and run a separate retained GET drill.

## Boundaries & Constraints

Use an isolated checkout of freshly fetched origin/main for implementation. Keep Story 6.7 done and Epic 6 in progress. Preserve prior evidence and production authority. Keep test output to Safe Metadata and proof measurements. Live signed setup requires the EventStore owner's scoped DW-48 publication at a real ordinary checkpoint, qualification, activation, and selected receipt readback. Freeze a clean source candidate only after both prerequisites land. Keep production, package, deployment, and other epic gates with their current owners.

| Scenario | Expected behavior |
| --- | --- |
| Complete native run | 77 named comparison cases, seven named legacy security cases, and independent typed contract and identity receipts bind to their own passing XML. |
| Setup owner absent | Live success cases report the DW-48 dependency and cannot produce qualifying proof. Retained Stale and signed Fresh use their respective exact source positions. |
| Complete packet | Separate actual Web starts select Supported and explicit LegacyRollback with the same packet digest. |
| Stale, incomplete, or mismatched packet | Actual Web starts select Unavailable. |
| Separate rollback invocation | Exercise seven authenticated retained GETs and record current authority, Safe Metadata, indistinguishable denial and persisted read-only checks bound to the packet digest. |

</frozen-after-approval>

## Code Map

- `tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.Cutover*.cs` hosts the authenticated Gateway and retained endpoints, seeds both Dapr stores, and asserts exact responses, correlation, raw source positions, cursor bounds, durable audit and no domain writes.
- `tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.RollbackProof.cs` contains the historic in-test selector. Reuse fixture services for a standalone retained drill.
- `src/Hexalith.Projects.Client/ProjectReadCutoverGate.cs` and `ProjectsReadRouteSelection.cs` own packet vocabulary and runtime validation. Web startup already logs its immutable mode and refusal reason.
- Existing Client generation/compatibility, Server typed-host, Projects historical identity, and Contracts ULID tests provide independent native proofs.

## Tasks & Acceptance

- [x] Extract the fixture's comparison body to operation/scenario theories with isolated state, repeatable seeds and scope-specific metadata observations. Preserve independently measured comparisons and include exact Conversation-start evidence requirements.
- [x] Run seven native retained-security slices and share their retained read and security checks with a separate packet-bound drill.
- [x] Add a qualification runner under `tools/qualification/` to bind native test names and XML digests to measured observations, bind the five Web assembly fingerprints and execution coordinates, and run two independent Web starts plus refusal controls.
- [x] Update `docs/read-cutover.md` with the runnable recipe, precise prerequisite, and test evidence. Check developer verification without creating an acceptance candidate.

When an assertion fails, the individual xUnit case shall fail and the packet assembler shall refuse the lane. When a real rollback drill invocation receives a Web observation for a different packet or without explicit LegacyRollback, it shall refuse before executing retained GETs.

## Implementation Notes

- The isolated development checkout matched current origin/main and all 14 direct gitlinks. The existing Story 6.7 and Epic 6 records kept their statuses.
- The exact Debug Server.Tests restore failed with NU1903 for Microsoft.Bcl.Cryptography 10.0.2 in pinned Conversations and Folders projects. A disposable MSBuild import raised only that diagnostic graph to 10.0.16 with the audit enabled.
- The authenticated diagnostic run used Dapr 1.19.2 and both owned stores. All 77 comparison cases executed. Seventy-one passed. The six Conversation-start dependency failures include the historical Pending case, where production checks the selected owner before returning PollTask. The seven separate legacy-security cases passed.
- Separate Release package-mode receipts recorded 59 Client selector tests, four contract tests and three identity tests. Actual Web refusal controls passed. The drill refused a Web startup receipt showing Unavailable. The signed setup transport focused test passed independently.
- [Diagnostic receipt hashes and native case counts](../implementation-artifacts/evidence/epic6/6.7/successor-diagnostics/checked-native-results.json) record the executed harness. The actual Web host refused the same archived v4 packet for both configured modes and refused the stale, incomplete and mismatched controls.
- The pinned EventStore exposes qualification and activation after a terminal receipt exists. DW-48 must add the authenticated scoped first-owner operator publication and wire its real native writer and source guard into the Projects fixture. Clean acceptance and the named owner decision remain pending.

## Plan Change Log

## Review Triage Log

| Finding | Verdict and route | Evidence |
| --- | --- | --- |
| First native setup owner path | High, external prerequisite | The isolated Gateway has no source guard delivery and the ordinary test seed has no selected receipt. The EventStore prerequisite must provide the real writer checkpoint, scoped publication and signed inspection connection. |
| Independent missing response and denial headers | High, patch | The same denied actor could short-circuit both requests. Check the authorized absence control and compare the denied wire responses. |
| Retained Conversation membership | High, patch | A retained setup without typed reference policy takes the historical fast path. Exercise current and missing owner membership under a typed rule. |
| Retained Safe Metadata | High, patch | Wire shape alone left known disclosure fields untested. Check the allowed setup and bounded context fields. |
| Descriptive audit failure | High, patch | Both handlers could skip audit and produce matching 200s. Require safe refusal after audit-write failure outside generic parity. |
| Candidate source graph | High, patch | DLL hashes and project basenames alone allowed unrelated artifacts. Require the exact Debug artifact tree, project paths and source references. |
| Supported incomplete control | Medium, patch | Legacy-only incomplete proof did not exercise the Supported fail-closed gate. Add the separate actual Web start and document the independent Client selector command. |
| Selected owner persisted state | High, patch and prerequisite | Snapshot the owner selection as bytes and ETag. Signed inspections establish the exact selected terminal receipt and native source before and after the read when DW-48 supplies the production route. |
| Native XML host metadata | Medium, patch | xUnit includes host, user and paths. Keep original digest plus a verified native report with those attributes and captured output removed. |

## Verification

Run the source-mode Server comparison and legacy-security theories with owned Dapr and both stores. Capture separate native XML for typed host, Client contract, historical identity and ULID. Run focused Client selector tests. Run the actual Web process against stale, incomplete and mismatched controls. Validate hashes and repository whitespace. Record unavailable lanes and the exact missing upstream proof.
