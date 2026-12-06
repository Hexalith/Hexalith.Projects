# Epic 6 v4 source qualification attempt

**Story 6.7 / NFR-10 · 2026-12-06 · Not qualified.** The approved first candidate,
Projects `d5f8417be88bd6696c9bf17ac5eebd06c78d8d33`, was built in Debug source
mode with all 13 exact direct gitlinks. Both independent runs executed all 77
unique cells. Each reported 73 passing comparisons, four failures, and zero
skips. The enclosing native test failed, so **zero cells are accepted as
activation evidence**. No qualifying v4 packet was issued and no retained
rollback reads were executed. The action stays open and the affected reads
stay Unavailable.

| Operations | Scenarios | Observed | Pinned fixture expects |
| --- | --- | --- | --- |
| Context, Explain | `unavailable`, `conversation-binding` | Retained HTTP 503; supported HTTP 200 with an Unavailable snapshot, References reason `required-evidence-unavailable` and recovery `RefreshContext` | References reason `corruption-or-authorization-uncertain` for these scenarios |

The supported responses withheld Setup and returned empty private
collections in all four cases. All 77 cells preserved persisted domain
bytes and ETags without unexpected SDK writes. The pin contains Story 6.7
review pass 3's approved membership recovery mapping, but its source fixture
still expects the former reason. Later commit
`28a3ed0a03d9eed8959e58b6d68f416f57c7d1be` corrects that expectation and
strengthens other checks. Its source/dependency tuple was not substituted
for this candidate or qualified by this run.

The pinned Web host refused the failed v4 matrix, the genuine historical v3
packet at both revision/contract coordinates, and an isolated 76-cell v4
control. It also refused explicit LegacyRollback with an isolated six-slice
legacy security control. These controls are refusal tests only. They are not
a positive Supported selection, a LegacyRollback qualification, or a
deployment mode change.

- [Source and dependency manifest](source-manifest.json) and [commands](commands.json)
- [First attempt](first-attempt-summary.json), [77 observed recheck cells](matrix-summary.json) and [recheck native failure digest and outcome](matrix-native-failure.json). Original failure XML and raw fixture observations can include payloads and cursors. They were checked in scratch and are not published as receipts. The compatibility XML files retain passing test names and counts with host and path metadata removed. The command record distinguishes original and sanitized hashes.
- [Five Web startup refusals](selector-startup.json). The input recipes are the actual failed 77-cell observation, unchanged v3 with its original and candidate coordinates, one intentionally missing v4 cell, and one intentionally missing legacy security slice. The two incomplete inputs used affirmative placeholder flags only to isolate the missing-entry refusal. Neither contains a passing native receipt.
- [Historical v3 packet](../review-pass2-fixes/read-cutover-final-1.json) and [v3 rollback](../review-pass2-fixes/rollback-final-proof-1.json) are unchanged. Their SHA-256 values are `4da43f49c093a833b36a366570eadc5b6d7407d2f186be0d8b6306b1c7162d0c` and `2537d39f0a71bfb8a6da81147feadc673417649678810ca6fa5b256186df7aed`.

Next qualification needs a frozen, buildable successor that contains the
fixture correction and the Web authentication fix if that build is intended
for rollout. Rerun the whole matrix and the same-packet rollback before
reassessing Epic 6. Story 6.7's historical completion, the Epic 6 verdict,
and Epic 8 release requirements are unchanged.

[Approved action](../../../../../planning-artifacts/sprint-change-proposal-2026-11-22.md#1-qualify-reversible-reads-on-one-pinned-revision) ·
[Story 6.7 verification](../../../../spec-6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback.md#review-pass-3-patch-verification--2026-11-22) ·
[NFR-10 traceability](../../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml)
