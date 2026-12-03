---
title: 'Verify Dapr 1.19.2 qualification and CI adoption (DW-101)'
type: 'chore'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

**Problem:** DW-101 remains open after the CI/CD owner delivered the Dapr runtime update. The ledger needs exact evidence that the revised workflow was used and that G-6 actually qualified runtime 1.19.2.

**Approach:** Bind the authorized CI/CD proposal and delivered workflow to the passing hosted G-6 run, its pinned runtime and its recorded live evidence. Record the closure only if the owner delivery and native results verify. Keep the closure scoped to adopting and qualifying the runtime, and record the unrelated latest-main checkout failure separately. Do not treat this as new qualification, evidence reuse, or owner acceptance for Story 7.1, Story 7.17 or the current checkout.

</frozen-after-approval>

## Implementation Notes

- [CiCd owner proposal](https://github.com/Hexalith/Hexalith.CiCd/blob/c5b19e8f4c53efce37c2ae1ef82e80ff8978dadd/docs/proposals/projects-g6-story-7-1.json) records `reviewed-tree-owner-authorized` and result tree `6cebb5aafae94d3d89f90f97010f862802f57c47`. The [successful CiCd delivery](https://github.com/Hexalith/Hexalith.CiCd/actions/runs/46614562921/job/142529847426) ran at owner source `9690a9a5966067dabb3c8ec897f4eb77ad062148`. Delivered Projects commit `0e4522a139861a581cfa54676ca09566f210352f` matches the reviewed base, result tree and all three reviewed paths. The delivered workflows select Dapr runtime 1.19.2 with CLI 1.19.1, and CI and release use the successor G-6 policy. The G-6 and Builds owner-approved tuple SHA-256 is `c358aad3ea7bb29f5a6668e620fbbf1f2c62509606284a1160dab27849513794`.
- Projects `78718eb986195774975e1c1badb3377d21abd40b` has the same `.github/workflows/ci.yml` blob `7df8cf8c26ded8cf453d7beef6fb0ed3591898b2` as the owner-delivered commit. It is not the same full tree. The qualifier checkout used Builds `b25188c36e607bf5827d43ca0dfb1ee3bbd039c2` under a [separately approved catalog override](https://github.com/Hexalith/Hexalith.Projects/blob/33ca6cdd6d272a22cd42523971b6f5d94c5b5b4b/tools/qualification/g6-execution-catalog-override-2026-12-03.json).
- The [ordinary `ci / build-and-test` job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47071048254/job/144132971183) succeeded at `78718eb986195774975e1c1badb3377d21abd40b`. Its successful `Install and initialize Dapr` step logged `Runtime version: 1.19.2` at `2026-12-03T09:08:21.2744301Z`, independently of the G-6 job.
- [Hosted G-6 qualification](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47071048254/job/144132970858) also passed at that revision. The exact version log shows `daprd --version` returned 1.19.2 and the CLI reported 1.19.1. The native receipt reports 33/33 deterministic support cases and 1/1 real PostgreSQL two-sidecar stop/restart case, with zero failures or skips. Verified Dapr executable hashing and the owned Redis PING returned exit code 0. Owned process and container cleanup, both scratch removals and preservation of shared resources all passed.
- The [hosted artifact](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47071048254/artifacts/15702637653) has SHA-256 `f044bf19cff44d53d7f7af51daca913e4fe99e441bf9082e29bb09a56996326f` and expires `2027-01-02T09:16:59Z`. The downloaded `result.json` has SHA-256 `9a8e703aa9a70fbb29a2cd251f30ea39361f79afd330ae3d354aacd8fb081c79`. It records status `qualified`, the approved tuple, no audit issues and embedded `artifactSha256` `709752b6d063bf863d6235f23bee53e2ebf31bfc53ba1d97dc05618d7de25d6f`. The result, G-6 version log and single ordinary CI runtime line are retained locally under `~/.local/state/hexalith/projects-deferred-20261203/dw-101/` without committing bulk logs.
- This is verification of existing hosted evidence. No qualification was rerun and no runtime or dependency pins changed. The [later main workflow-policy job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/47129890350/job/144336389275) at `090484733c266231d78737da75b1a6ab173f5c97` failed because the Builds remote returned `upload-pack: not our ref` for `918ed9cde652cc52ee6fe631df3f0a9ef87f9082`. G-6 was skipped on that revision. The successful older receipt does not qualify the later checkout or count as evidence reuse, Story 7.1/7.17 acceptance, or production/release readiness.

## Review Triage Log

- Low, resolved. The spec and ledger now both record completion.
- Medium, resolved. The verified workflow blob links the owner delivery and qualified revision without conflating their full trees or catalog selections.
- Medium, resolved. The independent ordinary CI job log also establishes use of Dapr runtime 1.19.2.
- Low, resolved. The artifact expiry and receipt hashes are recorded and the compact evidence is retained locally.
