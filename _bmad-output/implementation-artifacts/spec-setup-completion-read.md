---
title: 'Confirm Setup with an authorized fenced worker read'
type: 'bugfix'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
---

<frozen-after-approval reason="human-owned intent">

## Intent

The isolated Setup writer must complete under the original admitted actor after worker replacement, without HTTP credentials. Bind private proof to committed intent and the active step fence. Confirm exactly the expected next version and every normalized Setup value, including policy and the unchanged metadata reference from the admission version. Persist a content-free receipt before terminal success and keep every public read unchanged.

</frozen-after-approval>

## Implementation Notes

- `MetadataClassification` remains validated admission and idempotency input, not a projected value or receipt field.
- Use the existing durable step checkpoint and lease CAS. The isolated owner seam supplies current Tenant, Project and Folder read authorization for the committed original actor.

### Runner verification

1. Recover the committed admission and step-one append receipt. The worker's current authority port is asked about the original actor, Tenant, Project, Folder, task, step, lease fence and request digest. The read never constructs an HTTP principal or accepts a caller token. The first and final authority checks must match the private intent and live Platform lease.
2. Require stable current detail and an exact `expectedVersion + 1` on both the read model and its Project detail. Compare every normalized Setup value, then exact typed policy. Separately compare the digest of the opaque `SetupMetadata` from the stream at `expectedVersion` with the projected reference. Null has its own encoding. Admission and the pre-append state agree on that digest. The update does not edit the reference. `MetadataClassification` participates in admission validation and the private request digest only. It is not a projected value or receipt field.
3. Assert the persisted task is `Running` with checkpoint 2, no pending effect and ordered append and `setup-read-confirmed:v<version>:f<fence>` receipts. Interrupt before the terminal CAS. An expired replacement lease can complete from that same receipt, with no second read or extra receipt. A write paused before the receipt CAS cannot land once another fence has taken over.
4. Use the runner-only read disposition to distinguish `Denied`, `Stale`, `WrongScope`, `SetupMismatch`, `ReferencePolicyMismatch`, `MetadataMismatch`, `LaterVersion`, and `Unavailable`. Assert checkpoint 1 and no read receipt for each refusal. A later model with even byte-for-byte identical Setup is not proof. Refusals leave the irreversible append intact and spend the existing dependency retry budget. A recognized-format receipt is necessary for success. A malformed receipt on an otherwise readable checkpoint fails closed as a technical failure.

For the built integration test assembly, use the xUnit v3 selector `-class '*Story72SetupTwoReplicaTests*'`. The persisted tests use fresh task admissions and two isolated Dapr/Redis clients. They supply current owner authorization through the qualification seam, not a live owner service. Pre-change isolated rows lack the metadata binding and are not upgraded or treated as proof. No public read route, response, or policy redaction changed.

### Verification results

- Focused Debug source build and Dapr/Redis Story 7.2 plus Story 7.1 recovery regression lane: 35 passed, zero skipped (30 Story 7.2 and 5 Story 7.1).
- Focused package-mode Server read suite: 211 passed and one existing distributed-only case skipped. Built with `dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Release -m:1 -p:HexalithEventStoreVersion=5.8.0` and invocation-only `CI=true`, then ran the built assembly with `-class '*ProjectRead*'`.
- Governed baseline was not established. The mapped `prepare-build --mode source` command returned `HXW004` for the EventStore checkout/gitlink mismatch, and the existing isolated AppHost run exited at the Redis owner-custody guard. The focused lane used the checked-out source roots without changing dependency pins.


## Review Triage Log

- Fixed. Confirmation from the read delegate requires two successful exact owner/fence checks and a current fence after the proof. A delegate returning a scoped success without authorization cannot create a receipt.
- Fixed. Both checkpoint receipts are verified before success. Invalid completed checkpoints fail closed and tested malformed completion evidence never reports success. A pending read with invalid prior evidence cannot authorize and follows the bounded dependency path.
- Verified. Takeovers pause both the owner decision and the actual receipt CAS. The replacement fence wins in both cases.
- Scope only. This is a new binding for fresh isolated admissions, not a migration or real owner-service qualification. Public redaction and already committed terminal success semantics are unchanged.
