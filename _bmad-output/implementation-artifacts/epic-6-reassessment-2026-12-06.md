---
epic: 6
date: '2026-12-06'
disposition: reversible-reads-qualified-for-exact-source-pin
---

# Epic 6 reassessment — 2026-12-06

The reversible-read criterion for Story 6.7 and NFR-10 is met for the isolated Debug source build of Projects `e2490842fffba312e1d6caf13cc883ce4e828bde` and its 14 committed direct gitlinks. On 2026-12-06, Jérôme Piquot confirmed this as the intended acceptance revision in both capacities, Projects maintainer and Test Architect.

The fresh v4 packet records 77 of 77 distinct passing authenticated cells with no skips or unexpected writes. The local Web selector chose `Supported` with that packet and refused the stale v3 and incomplete v4 controls. A separate native invocation used the same packet hash for explicit `LegacyRollback` and executed all seven authenticated retained v1 GETs. The reads preserved persisted bytes and ETags, made zero unexpected writes, and passed authority, Safe Metadata and nondisclosure checks. The incomplete rollback security control selected `Unavailable`. [Fresh Story 6.7 / NFR-10 evidence](evidence/epic6/6.7/v4-e2490842-20261206/README.md)

| Verified binding | SHA-256 |
| --- | --- |
| [v4 cutover packet](evidence/epic6/6.7/v4-e2490842-20261206/read-cutover-v4.json) | `8656c61f0a976efc779bee2ea014e174293721d7f8357d76e8af88d6321e5ce0` |
| [Separate rollback proof](evidence/epic6/6.7/v4-e2490842-20261206/rollback-proof.json) | `3567a61d802500989ce22f53af42dd05085dd9b88eaf67822daa6694a3116043` |
| OpenAPI contract fingerprint | `d0c83bbad389498757c84e3d5f4c7b4a850aa45ba9af64dbf428102f2310c4c8` |
| [Committed gitlink listing](evidence/epic6/6.7/v4-e2490842-20261206/gitlinks.txt) | `4360a196896c773a17f88813b45a19e9be863ab64d9b0e9ce88c1cbd02be3c96` |

This decision closes only `epic-6-retro-requalify-v4`, the pinned v4 reversible-read qualification action. The 22 November `rejected` verdict remains the historical decision for the reviewed revision. The first candidate `d5f8417be88bd6696c9bf17ac5eebd06c78d8d33` remains a failed attempt with 73 of 77 passing cells and no qualifying rollback. [Historical retrospective](epic-6-retro-2026-11-22.md) · [First-candidate evidence](evidence/epic6/6.7/v4-d5f8417b-20261206/README.md) · [Production-authority ledger](../initiative-projects/production-authority.yaml)

Epic 6 remains `in-progress` and Story 6.7 remains `done` at its historical disposition. This does not qualify package mode, a deployed topology, a different revision or production release. The other actions, dependency pins, deployment settings and Epic 7 and 8 gates remain unchanged.
