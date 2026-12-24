# Governed Dapr 1.19.3 G-6 inputs

A v1 selection is valid only for manual CI on protected Projects main.
A v2 selection also binds an explicit `executionEvent`. Push and scheduled
CI require separate selections for `ci.yml` job `g6-current`. A full release
requires its own `workflow_dispatch` selection for `release.yml` job `release`.
The admission's selection digest prevents replay across events, and release
requires both a successful push on the same SHA and fresh release evidence.

For push or scheduled CI, set `G6_PUSH_SELECTION` or `G6_SCHEDULE_SELECTION`
to the respective reviewed path. Use the same event prefix for `_ADMISSION`
and `_P1R_B64`. Release uses the tracked release selection with
`G6_RELEASE_ADMISSION` and `G6_RELEASE_P1R_B64`. The two `G6_SUCCESSOR_*`
variables below remain specific to manual CI. Unselected CI can only audit
the current graph for changes requiring no live qualification. A material
change, missing base or schedule still requires live evidence.

Each reviewed selection is a tracked
`tools/qualification/selections/<name>.json` with these exact fields:

| Field | Required content |
| --- | --- |
| `schema`, `mode`, `executionScope` | `hexalith.projects.g6-successor-selection.v1` or `.v2`, `governed`, `ci` or `release` |
| `executionEvent` (v2 only) | `push`, `schedule` or `workflow_dispatch`, matching the exact job and scope above. |
| `policy` | `path` of a new tracked Builds v1 policy and `sha256` of its complete raw bytes. The policy must list both its path and the selection path as material files and preserve the audited project and material inventory (sole exception: retiring `references/Hexalith.EventStore/.github/workflows/integration.yml` when absent from the frozen EventStore commit tree and checkout and replaced in `materialFiles` by `references/Hexalith.EventStore/tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/IdempotencyAdmissionOq8PostgresqlTests.cs`). |
| `buildsExecutionSha` | The full immutable execution SHA of the selected workflow, not a Builds gitlink or archive producer revision. |
| `catalogs` | `projects` and `platform` identities, each with a full `commit` and raw Git blob `sha256`, plus `review` explaining the exact catalog pair. The Platform catalog comes from Platform's committed Builds gitlink. |
| `archives` | `authority` with `origin`, `commit`, `path`, `sha256` and `platform` as fixed in the installer, plus exactly four `binaries` keyed by `dapr`, `daprd`, `placement` and `scheduler`. Each has `archive`, `archiveSha256` and `executableSha256`. Sentry is not installed or exercised in G-6. |
| `controlPlaneBase` | An independently reviewed Linux amd64 non-Dapr base as `repository@sha256:<digest>`, compatible with the verified Placement and Scheduler executables and Scheduler's writable temporary data directory. Owner approval is carried in the tracked policy and selection, not by this README. |

The policy carries the named tuple approval. Exact execution approval and
persisted source-only P1R acceptance are separate from it. They must be issued
after freezing the reviewed Projects commit. Do not put an exact-HEAD input
into that same commit.

- The repository-controlled Actions variable `G6_SUCCESSOR_ADMISSION` carries
  the reviewed JSON for schema `hexalith.projects.g6-successor-admission.v1`.
  Its other fields are `sourceRevision`, `selectionSha256`, `p1rSha256`,
  `executionScope` (`ci` or `release`), and `decisions`. The latter contains distinct
  `buildsOwner` and `g6PolicyOwner` execution decisions. The G-6 Policy Owner
  must match the named policy approver, but this execution decision is
  separate from the policy decision.
- The repository-controlled Actions variable `G6_SUCCESSOR_P1R_B64` carries
  Base64 of the raw, separately accepted P1R receipt. The approved digest in
  the admission record is the SHA-256 of those **decoded** bytes.
  Use schema `hexalith.projects.g6-source-only-p1r-acceptance.v1` with
  `status: accepted`, `source` (`rootSha` and full `rootGitlinks`),
  `policySha256`, `catalogs` (the `projects` and `platform` identities),
  `dapr` (`cli`, `runtime`, `dotnetPackages`, `archiveAuthority`),
  `evidenceSha256` for the reviewed source-only result, and `decisions`.
  Require distinct `eventStoreOwner`, `buildsOwner`, `solutionArchitect`,
  and `testArchitect` decisions.

Each decision records `decision`, `approvedBy`, `approvedAtUtc`,
`reference`, and `subjectSha256`. Compute the digest with Builds' canonical
JSON SHA-256 over an object with `role` (the decision's role key) and
`subject` (all top-level fields of its receipt except `decisions`). Use a
separate review reference per role and receipt. The software verifies those
bindings and the trusted owner-provisioned bytes. It does not authenticate
the people named in the decisions. These inputs are metadata only and must
not contain credentials or business payloads.

CI seals the catalog and approved inputs before restore and revalidates them
before launch and after cleanup. The pinned Builds audit must pass without
exceptions to direct pins or the resolved graph. The compact result continues
to require the ten AppHosts, all 33 support cases and the real two-sidecar
PostgreSQL restart. Keep the uploaded evidence with its job, run, attempt,
artifact ID, archive digest and result digest for separate review.
