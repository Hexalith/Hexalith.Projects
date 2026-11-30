# 6.1-P1R qualification contract

## Fixed record

`_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json` uses
`hexalith.projects.p1r-acceptance.v2` and contains exactly `schema`,
`selected`, `rollback`, `timestamp_utc` and `decisions`.

The exact `selected` fields and values are in the fixed record and the sprint
index. They identify the EventStore version, tag, source revision and its
tagged Builds gitlink, the released CLI pair version, Builds tag, revision and
catalog SHA-256, the Dapr runtime version and revision, the Dapr CLI and .NET
package versions, and the qualification manifest SHA-256. The EventStore tag's
Builds gitlink `e66d782a769ac98afca6ee347171de2df1137198` is provenance for
that tag. The accepted CLI pair uses Builds
`dd4b4864bc44cdde05e9273b1654eeaef56befde`.

The `rollback` member is required in both records and has the explicit null
value. AD-17 recovery freezes mutations and resumes forward with a single
fenced writer.

`timestamp_utc` and all four `decided_at_utc` fields are
`2026-11-30T19:00:06Z`. Each role has precisely `decision` (`accept`),
`approver` (Jérôme Piquot), `decided_at_utc`, `decision_reference` (the
owner packet's `#/owner_decision_evidence`), `record` (the fixed path) and
`selected` (`#/selected`). The roles are EventStore Owner, Builds Owner,
Solution Architect and Test Architect.

The guard verifies the [owner packet](../../implementation-artifacts/6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json)
at SHA-256 `d5a1a5d8556c884a0179d981d723960febbe1d7ef69e9fd5fcd3dbb2f0303ff1`.
The original packet captures the pre-transition status and the four approvals.
Its evidence index binds each owner-held file by path and digest, including
the campaign SHA256SUMS at
`bfaee39a5751cc5b7033dd12e9c3dfab9c0c82a21f7efda4226a793afd033c97`.
The [v1 archive](../../implementation-artifacts/evidence/6-1-p1r-acceptance-20261001-3.110.0.json)
must match SHA-256
`37e2532154319cc030b9559f3cfee4bfb0853a4e50d47dcc0196f89e448a4eb7`.

## State and validation

With no fixed record, P1R, P0 Stage 1 and DW-35/DW-68 must be open. With the
valid v2 record, all four must be done and the P0 Stage 1 and DW closures must
bind the selected qualification manifest digest. P1R is usable in the accepted
Story 7.1 scope. The sprint index requires the governed Story 7.1 gate to be
pending matching G-6 at runtime `1.19.2`. The isolated entry is validated
through its existing record and receipts.

Run the guard against the three candidate planning files and a disposable
workspace root containing the candidate fixed record at its canonical path,
the pinned packet and archive, and the existing Story 7.1 entry receipts.

```bash
python3 tools/planning/validate_production_authority.py --validate-index \
  --sprint-status "$candidate/sprint-status.yaml" \
  --deferred-work "$candidate/deferred-work.md" \
  --p0-artifact "$candidate/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md" \
  --workspace-root "$candidate_workspace"
python3 -m unittest discover -s tests/tools -p test_production_authority_guard.py
```

## Owner deliveries for matching G-6 and governed Story 7.1

| Owner | Required artifacts and exact-source requirements |
| --- | --- |
| G-6 Policy Owner and Projects G-6 Maintainer | A dated successor to `tools/qualification/g6-current-policy-2026-11-23-toolkit-preview.json` with named approval, tuple digest and reviewed source closure. Update `tools/qualification/run_g6_current.py`, `install_g6_current_tools.py`, `tests/tools/test_current_g6_policy.py`, `test_run_g6_current.py`, `test_install_g6_current_tools.py` and `run-ci-workflow-gates.ps1`. Verify Redis and PostgreSQL runtime inputs and the Dapr `1.19.2` binaries. Dapr CLI and .NET packages remain `1.19.1`. |
| Builds Owner | Supply the exact `Props/Directory.Packages.props`, `Props/dapr-toolchain-sha256.json` and `Tools/g6_current.py` at the selected source. Anchor the catalog to `dd4b4864bc44cdde05e9273b1654eeaef56befde` and the accepted catalog digest in the fixed record. Record the full execution-source revision and any successor qualification changes in the named G-6 decision. |
| Platform Owner | Publish an exact Platform revision with `eng/module-intake.json`, `docs/contracts/module-intake-v1.md` and `apphost.cs`. Admit EventStore `5.8.0` at `b100b81c756c257dd3b58fe21a465890323d1680` with the packet's package hashes and required release, image and attestation provenance. Select the matching Builds catalog. Provide the real `projects/domain` executable, Folders `2.3.2`, scoped workload identity and state bindings. Projects consumes the reviewed Platform revision and its exact catalog via `.github/actions/prepare-g6-catalog/` and documents the bindings in `module/README.md`. |
| CiCd Owner | Deliver `templates/.github/workflows/ci.yml.j2` and `release.yml.j2`, or the equivalent Projects-specific delivery, and the generated Projects `.github/workflows/ci.yml` and `release.yml`. Pin Dapr runtime `1.19.2` and CLI `1.19.1`. Deliver hosted `g6-current` and release qualification receipts keyed to the exact Projects source and reviewed execution revisions. Coordinate any owned Builds gitlink change. |
| G-6 Policy Owner, Builds Owner, Platform Owner and Test Architect | Accept a fresh `result.json`, `source-mapping/catalog-acquisition.json`, dependency audit, native reports for all 33 cases, `capture/observations.json`, `capture/test-results.json`, `capture/deterministic-support.json`, command logs and `cleanup.json`. Include Redis runtime proof, a real PostgreSQL two-sidecar stop/restart, provenance and owned-resource cleanup. Bind the named decision to the exact result and tuple digests. |
| Builds Owner, Platform Owner and Test Architect | For G-4/P0, deliver `builds/evidence/g4/6.1-p0-acceptance.json` and the updated `builds/evidence/g4/story-7-1-durable-20261130/README.md`. Qualify the released `6.12.1` pair from the fixed Builds revision against the real two-module persisted fixture with native evidence, cleanup and AD-17 recovery receipts. |
| Projects Owner | The released pair is pinned in `.config/dotnet-tools.json`. Add a unique Story 7.1 native `tests` entry in `module/hexalith.module-manifest.v2.json` that consumes `HEXALITH_TEST_ENVIRONMENT_PATH` with the approved Platform bindings. Retain the native TRX and runner cleanup for the same invocation and exact Projects source. |

The existing Projects Builds gitlink
`26bd3c59a8e1c23bbfaafbfb2d23224534686552` has the selected catalog bytes
locally. A clean fetch by SHA from the Builds origin returned
`upload-pack: not our ref`. The Builds Owner and CiCd Owner need to make the
execution revision reachable or deliver a reviewed reachable revision before
hosted qualification. The released CLI source and its catalog are pinned
separately by the fixed record.
