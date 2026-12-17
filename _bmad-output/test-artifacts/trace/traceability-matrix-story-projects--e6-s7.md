---
runScope: story
runKey: story-projects--e6-s7
targetType: story
targetId: "6.7"
targetLabel: "Story 6.7 / NFR-10 — Successor read-cutover source qualification"
storyId: "6.7"
storyKey: projects--e6-s7
ticketRef: "6.7 @ _bmad-output/initiative-projects/tickets/epic-chatbot-and-operators-retrieve-authorized-project-truth"
storyFile: ""
workflowStatus: completed
stepsCompleted: ["step-01-load-context", "step-02-discover-tests", "step-03-map-criteria", "step-04-analyze-gaps", "step-05-gate-decision"]
lastStep: step-05-gate-decision
lastSaved: "2026-12-17T08:48:39.310746+00:00"
coverageBasis: acceptance_criteria
oracleResolutionMode: formal_requirements
oracleConfidence: high
oracleSources: ["_bmad-output/planning-artifacts/epics.md:1573", "_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml:611", "docs/read-cutover.md:131", "docs/read-cutover.md:223"]
externalPointerStatus: not_used
oracleGranularity: criteria
oracleLedger: [{"id": "NFR-10.1", "priority": "P0", "source": "docs/read-cutover.md:131", "requirement": "Every authenticated operation/scenario must pass the v4 equivalence gate with exact source observations, native execution and persisted no-domain-write evidence."}, {"id": "NFR-10.2", "priority": "P1", "source": "_bmad-output/planning-artifacts/epics.md:1573", "requirement": "Verify typed host and generated Client contract parity, retained historical identity and current ULID compatibility."}, {"id": "NFR-10.3", "priority": "P0", "source": "docs/read-cutover.md:231", "requirement": "Actual Web starts must select Supported and explicit LegacyRollback with the bound packet and refuse stale, incomplete and mismatched inputs."}, {"id": "NFR-10.4", "priority": "P0", "source": "docs/read-cutover.md:255", "requirement": "Prove all seven retained slices have current authority, Safe Metadata, indistinguishable denial and persisted no-domain-write behavior."}, {"id": "NFR-10.5", "priority": "P0", "source": "docs/read-cutover.md:249", "requirement": "Execute seven authenticated retained GET slices in a separate drill after explicit LegacyRollback and bind them to the same packet digest."}]
---

# Story 6.7 / NFR-10 — Successor read-cutover source qualification

**PASS for the non-container Debug source build** at Projects `04ddbbc33ad592b7c71ab4ad209989cb6ad58da8`. The run used 14 exact root gitlinks, an audited Debug source-mode restore and owned Dapr 1.19.2 infrastructure. The Web assembly alone was rebuilt with `--no-restore --no-dependencies -p:EnableContainer=false`. Its Git-derived informational version matched the Client assembly and the packet. The scope follows Story 6.7's routing and compatibility criteria and the active v4 runbook. [Story acceptance criteria](/home/administrator/projects/hexalith/projects/_bmad-output/planning-artifacts/epics.md:1573) · [NFR-10](/home/administrator/projects/hexalith/projects/_bmad-output/planning-artifacts/implementation-readiness-traceability-matrix.yaml:611) · [Read-cutover runbook](/home/administrator/projects/hexalith/projects/docs/read-cutover.md:122) · [Evidence archive](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/README.md)

| Criterion | Priority | Retained evidence | Coverage |
| --- | --- | --- | --- |
| NFR-10.1 Authenticated v4 equivalence | P0 | **77/77** distinct cells across seven operations and eleven scenarios. Each binds a named native pass and a hash-verified observation. Checked asserted canonical output, independent keys, exact positions, cursor scope, isolation and unchanged persisted bytes and ETags. The six independently executed DW-48 Conversation-start rows match their own signed selected receipts. [Packet](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/read-cutover-v4.json) · [Native comparison XML](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/native/comparison.xml) | FULL |
| NFR-10.2 Contract and identity | P1 | Native receipts show **1/1** typed host, **3/3** generated Client fingerprint and compatibility, **2/2** historical identity and **1/1** current ULID. Contract spine SHA-256 `d0c83bbad389498757c84e3d5f4c7b4a850aa45ba9af64dbf428102f2310c4c8` matches the candidate. [Native executions](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/native-execution.json) | FULL |
| NFR-10.3 Actual Web selection | P0 | Two positive starts and four refusal starts observed from the same Web assembly. The 59 Client selector tests also passed. [Client test log](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/client-selector.log) | FULL |
| NFR-10.4 Legacy security | P0 | **7/7** distinct cases passed with current authority, Safe Metadata, indistinguishable denial and unchanged persisted bytes and ETags. [Native legacy-security XML](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/native/legacy-security.xml) | FULL |
| NFR-10.5 Explicit rollback | P0 | **7/7** separately executed authenticated retained GET slices used the packet-bound Server test assembly after the actual Web rollback start. All seven passed authority, disclosure, denial and persisted-state checks. [Rollback drill](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/rollback-drill/rollback-drill.json) · [Rollback XML](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/rollback-drill/native/rollback-drill.xml) | FULL |

The review verified all 383 listed archive checksums, compared the 14 gitlinks and contract spine with the committed source, then checked the native names and outcomes, observation hashes and persisted snapshots. The positive Web starts and all seven rollback observations bind packet SHA-256 `7984f035447a9694f7a8aad9cf31f8b004e34dc627da2ea63d9eff4dd16cc308`. The drill also binds the exact `LegacyRollback` startup receipt. The GETs ran through the retained HTTP fixture in the separate drill process. This review used retained evidence without re-executing the runtime lanes. [Archive checksums](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/SHA256SUMS) · [Build coordinates](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/coordinates.json) · [Rollback native execution](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/rollback-drill/native-execution.json)

| Actual Web input | Selected mode | Refusal reason |
| --- | --- | --- |
| [Qualified packet, Supported](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-Supported.json) | Supported | — |
| [Qualified packet, explicit LegacyRollback](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-LegacyRollback.json) | LegacyRollback | — |
| [Stale source revision](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-stale.json) | Unavailable | `intrinsic-revision-mismatch` |
| [Incomplete comparison matrix](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-incomplete-supported.json) | Unavailable | `supported-gate-rejected` |
| [Incomplete legacy security proof](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-incomplete.json) | Unavailable | `legacy-security-rejected` |
| [Wrong configured packet hash](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/qualify/web-mismatched.json) | Unavailable | `evidence-hash-mismatch` |

## Recommendation for the Projects maintainer

Accept the v4 packet and drill for the specific non-container Debug source build. The five scoped criteria are fully covered, including all four P0 criteria. The selector validated intrinsic provenance on the qualifying binary. A source sign-off limited to these coordinates can proceed without a fix or rerun.

The default Web build selected `Unavailable` with `intrinsic-revision-unavailable`. With container support enabled, the build targets supply `SourceRevisionId=local` when unset, producing `1.0.0+local` in the Web assembly. The documented plain Debug command therefore needs the non-container switch for this source run or valid intrinsic Git provenance for the default build. Require a provenance fix and a fresh packet, Web selector controls and packet-bound rollback drill on the intended artifact before signing off the default/container build or using it for deployment cutover. The reviewed packet binds the qualified Web assembly's bytes. [Container build defaults](/home/administrator/projects/hexalith/projects/Directory.Build.targets:21) · [Intrinsic revision check](/home/administrator/projects/hexalith/projects/src/Hexalith.Projects.Client/ProjectsReadRouteSelection.cs:73) · [Default-run refusal](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/runtime-run/qualify.log) · [Qualified Web build command](/home/administrator/projects/hexalith/qualification-evidence/epic6-read-cutover-04ddbbc3-20261217T074910Z.0jhY0T/non-container-web-run/web-git-provenance-command.txt)

This evidence covers Story 6.7's successor read-cutover source qualification. Package and production acceptance, Epic 8 release acceptance and AD-25 retirement retain their existing gates. [Runbook rollback scope](/home/administrator/projects/hexalith/projects/docs/read-cutover.md:249)
