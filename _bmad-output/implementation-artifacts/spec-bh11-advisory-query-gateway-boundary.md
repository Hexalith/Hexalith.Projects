---
title: 'Settle the direct advisory query boundary (Story 6.4 BH11)'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Resolve whether `DelegatedOwnerQueryClient` preconditions can be mistaken for a Conversation 404 on a supported direct non-Gateway deployment. Record the adopted public surface and pin the shipped authentication boundary without adding direct access or changing existing query outcomes.

</frozen-after-approval>

## Implementation Notes

- AD-29 assigns supported advisory operations to the EventStore Gateway. The tracked module manifest grants `/query` only to EventStore, and the executable installs the SDK workload and catalog guard while mapping retained human endpoints separately. The shared JWT validation-contract fallback never changes those schemes, credential kinds or grants.
- The package-mode Production host fixture tests an ordinary authenticated human, including the valid fixture app-channel and matching catalog headers on the callback. Separately, an authenticated EventStore query workload without the signed originating query binding receives the existing safe denial. Neither refusal reaches Conversation or Folder owner reads or advisory discovery. The local fixture's direct-query composition does not set a production mapping decision.

## Verification

- `CI=true dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Release -m:1 --disable-build-servers --nologo --artifacts-path "$TMPDIR/artifacts"` passed with zero warnings and errors. The direct xUnit run selected the new advisory callback control, the two bound advisory results, the existing workload policy and the retained human route. All five passed without failures or skips. XML SHA-256 `0ab62e3f69c6ffd7080116bf122c422d488b2e4c6deb26ab58747279e8b72dd9` and commands are retained locally under `~/.local/state/hexalith-projects/deferred-bh11-20261204/`.
- The first test run used an overly specific 404 expectation for the unrelated retained human read, which returns 503 in the bare fixture. The corrected control checks human authentication admission separately from that domain outcome. The actual advisory assertions use exact 401 and the bound-authority safe 404.
- Post-review rerun passed the same five package-mode tests (including both unbound envelope controls), zero failures/skips. Build had zero warnings/errors. The final XML SHA-256 is `47fa56d580f0144f2dd0def2e7e9bf373cc446bc8cedeb98363d088cdab2f357`.
- Repository commitlint and `git diff --check` passed.

## Review Triage Log

- Patch: Exercise both an EventStore workload envelope without `CallerAuthority` and an explicitly unverified `CallerAuthority`. Both use the valid workload authentication path and must produce the existing safe 404 without querying Conversation, Folder, or Project discovery.
- Already independently verified: `BoundProjectAdvisoryQueryTests` pins the genuine SDK endpoint’s successful verified-caller dispatch and its administrator refusal. The existing HTTP fixture does not mint bound query assertions, and adding a second fixture signer is unnecessary for this negative deployment decision. The HTTP unbound-workload controls prove that an authorized workload reaches the SDK’s denial and does not masquerade as an authentication or catalog failure.
- Retain the human admission control: The current bare HTTP fixture returns 503 after authenticated retained REST admission because that fixture deliberately has no public retained Project read topology. The anonymous 401 beside the authenticated non-401/non-403 isolates human bearer validation without turning a fixture’s unavailable domain read into a compatibility commitment.
