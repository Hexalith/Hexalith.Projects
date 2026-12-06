# Epic 6 v4 source qualification

**Story 6.7 cutover and NFR-10 evidence handoff · 2026-12-06**

Qualified for reversible reads on Projects `e2490842fffba312e1d6caf13cc883ce4e828bde` only.
The production selector was exercised in the built local Web host. No deployment
setting, dependency pin, story status, retrospective action status, or historical
receipt changed. This does not qualify a newer build, package mode, a deployed
topology, or Epic 8.

| Gate | Fresh result |
| --- | --- |
| Source identity | Detached Debug source build with 14 exact direct gitlinks, no nested initialization or source overlays. The actual restore graph used source for available dependencies and selected EventStore `b88c7a184f288a96fab9df78abdfd044812ed145`, without using EventStore.PackageMode. |
| Authenticated comparison | 77/77 distinct passing cells across seven operations and eleven scenarios, zero failures or skips. Persisted bytes and ETags were unchanged and there were zero unexpected writes. |
| Contract and identity | One typed host test, three client tests, two historical identity cases and one current ULID test passed. The checked-in client constant and OpenAPI bytes agree on the contract fingerprint. |
| Supported startup | Selected `Supported` with the fresh packet. The genuine stale v3 packet was refused with both the candidate and original coordinates. An independently hashed v4 packet missing `resolve-attachments/no-domain-writes` also selected `Unavailable`. |
| Explicit rollback | Selected `LegacyRollback` with the identical packet SHA-256. A separate native invocation made 7/7 actual authenticated retained HTTP GETs. All passed current authority, Safe Metadata, and before/after persisted byte and ETag checks with zero unexpected writes. Per-operation denial controls retained the canonical redacted 404 for both absent-denied and foreign-tenant cases. |
| Incomplete rollback security | A separate hash-bound packet missing the `resolve-attachments` security slice selected `Unavailable`. |

- Contract fingerprint `d0c83bbad389498757c84e3d5f4c7b4a850aa45ba9af64dbf428102f2310c4c8`
- [Cutover packet](read-cutover-v4.json) SHA-256 `8656c61f0a976efc779bee2ea014e174293721d7f8357d76e8af88d6321e5ce0`
- [Separate retained rollback proof](rollback-proof.json) SHA-256 `3567a61d802500989ce22f53af42dd05085dd9b88eaf67822daa6694a3116043`
- [Gitlinks](gitlinks.txt) SHA-256 `4360a196896c773a17f88813b45a19e9be863ab64d9b0e9ce88c1cbd02be3c96`

The [source manifest](source-manifest.json), [mapping environment](mapping-environment.json),
[Server fixture evaluation](server-evaluation.json) and [actual restore graph](actual-source-reference-graph.json)
record the pinned inputs, tools, fixture definition and project references. The
[source and build commands](source-build-commands.json), [execution commands](execution-commands.json),
[routing-proof input recipe](routing-proof-input-recipe.json), [Web startup outcomes](selector-startup.json)
and [sidecar receipts](owned-sidecars.json) record the isolated checks and cleanup.

The packet binds the [first matrix](matrix-cells.json) and allowlisted native XML.
The [handoff integrity record](handoff-integrity.json) distinguishes the two
invocations by their original native XML and observation SHA-256 values. The XML
projections have the same digest because they retain the same passing test name
and counts but omit run metadata. Original raw diagnostics, payloads, and tokens
are not retained. The [historical v3 packet](../review-pass2-fixes/read-cutover-final-1.json)
was used only as a refusal control, and no DW-63 results were reused.

[Story 6.7](../../../../spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md#v4-qualification-follow-up--2026-12-06) ·
[NFR-10 traceability](../../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) ·
[Approved action](../../../../../planning-artifacts/sprint-change-proposal-2026-11-22.md#1-qualify-reversible-reads-on-one-pinned-revision) ·
[Receipt checksums](SHA256SUMS)
