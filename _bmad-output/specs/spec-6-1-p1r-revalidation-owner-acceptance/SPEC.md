---
id: SPEC-6-1-p1r-revalidation-owner-acceptance
status: active
companions:
  - qualification-contract.md
sources:
  - ../../implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json
---

# 6.1-P1R exact-result acceptance for Story 7.1

The [fixed v2 record](../../implementation-artifacts/6-1-p1r-acceptance.json)
adopts EventStore `5.8.0` at `b100b81c756c257dd3b58fe21a465890323d1680`,
the Builds Module and Evidence CLI pair `6.12.1` at
`dd4b4864bc44cdde05e9273b1654eeaef56befde`, and Dapr runtime `1.19.2`
at `66efc169ba72dca18ab73394c98381d68cda88f0`. Dapr CLI and .NET packages
are `1.19.1`.

Jérôme Piquot accepted the exact result as EventStore Owner, Builds Owner,
Solution Architect and Test Architect at `2026-11-30T19:00:06Z`. The selection
covers published packages and their same-baseline tagged source in the
authenticated Development fixture. Its 101 cases passed with 12,597 assertions,
with 97 supported cases, two containment-only restore cases and two bounded
production-hop refusals. The recovery proof verifies a durable sequence-13
append, restart, and independent readback. AD-17 uses one fenced writer,
mutation freeze, and forward recovery. The fixed record must say
`"rollback": null`.

The P1R action, P0 Stage 1 and DW-35/DW-68 bind this result. The
[2026-10-01 v1 record](../../implementation-artifacts/evidence/6-1-p1r-acceptance-20261001-3.110.0.json)
and [2026-09-22 decision](../../implementation-artifacts/evidence/6-1-p1r-acceptance-20260922-3.106.0.json)
remain historical evidence. Governed Story 7.1 awaits separately accepted G-6
on the exact `1.19.2` closure. The [isolated SDK-writer entry](../../implementation-artifacts/evidence/epic7/7.1-entry-acceptance.json)
continues to authorize its recorded candidate and scope. P0 stages 2–7,
P2/P3 and the implementation readiness boundary retain their existing gates.

See the [qualification contract](qualification-contract.md) for the guarded
fields, candidate validation and owner deliveries.
