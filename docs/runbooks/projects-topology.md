# Projects Local Topology Runbook

This runbook covers the local Aspire/Dapr topology for Hexalith.Projects. It is a development
operations guide, not production configuration.

## Start and Stop

Prerequisites:

- .NET SDK `11.0.100`.
- Aspire CLI `17.0.0` (matching the AppHost SDK/hosting/orchestration stack).
- Dapr CLI and runtime `1.19.1`, initialized for local sidecars. For a custom installation,
  set `HEXALITH_DAPR_HOME` to the directory containing `.dapr/bin/daprd`.
- `jq` for JSON endpoint extraction and `curl` for health probes.
- Docker-compatible container runtime for Aspire-managed infrastructure.
- The Dapr-initialized Redis backing endpoint must be reachable from the host. By default the AppHost uses
  `localhost:6379`; override
  with `Dapr:RedisHost` when your local Dapr Redis is exposed elsewhere.
- Owner-held route catalog custody and bound workload issuer settings under `Projects:DevelopmentRouteCatalog`
  in the AppHost user secrets, as described in [the ordinary local catalog](../../module/README.md#ordinary-local-catalog).
  Without them, the ordinary AppHost stops before composing its resources.
- Root-level sibling repositories already available through the workspace layout.

Before upgrading an existing `KeycloakPersistent=true` instance, export/back up its realm and verify
that the backup can be restored. This workload-credential change adds a container environment variable;
[Aspire can recreate persistent containers when configuration changes](https://aspire.dev/app-host/resource-lifetimes/).
The current Keycloak helper has no data volume, so the old container's identity data would be lost on
recreation. Do not restart that instance with the upgraded AppHost until its data has been preserved.
From the Projects root, prepare the Platform-selected Debug source mapping in Bash.
This requires PowerShell 7 (`pwsh`) to build the mapper and `jq` to read its output.
The helper builds a temporary copy of the exact Builds mapper revision that fixes
per-item checkout resolution. It does not change the Projects Builds gitlink,
release tool pins, or Platform-selected source and package catalog.
Keep the mapping directory until the AppHost has stopped. Aspire uses the mapped
checkout when you run `aspire run` or start the host in the background.

```bash
APPHOST="$PWD/src/Hexalith.Projects.AppHost/Hexalith.Projects.AppHost.csproj"
source scripts/prepare-projects-source.sh
mapping_directory=$(mktemp -d)
projects_prepare_source "$PWD" "$mapping_directory"
```

After source preparation succeeds, start the host and wait for the UI.

```bash
cleanup_apphost() { aspire stop --apphost "$APPHOST" --non-interactive && rm -rf -- "$mapping_directory"; }
aspire start --apphost "$APPHOST" --format Json --non-interactive && trap cleanup_apphost EXIT
aspire wait projects-ui --apphost "$APPHOST" --timeout 180 --non-interactive
```

To validate a fresh realm in the prepared shell, start an isolated host with persistence disabled:

```bash
KeycloakPersistent=false aspire start --apphost "$APPHOST" --isolated --non-interactive
```

To use an external human OIDC provider, configure `Authentication:JwtBearer:Authority`,
`Authentication:JwtBearer:Issuer`, and `Authentication:JwtBearer:Audience` for Projects and
the corresponding human bearer settings for EventStore and Tenants. Configure the UI's
OIDC client for that provider before disabling the shared Keycloak resource.

```bash
EnableKeycloak=false aspire start --apphost "$APPHOST" --format Json --non-interactive
```

Stop only this topology by selecting its AppHost explicitly:

```bash
cleanup_apphost && trap - EXIT
```

Do not use `aspire stop --all` when other workspaces may have active AppHosts.

Do not run recursive submodule initialization for this topology. If a root-level sibling project is
missing, fetch only the required root-level submodule or repository according to the workspace setup.

### WSL: security stays Starting and dependent services stay Waiting

Check the container runtime from the same WSL terminal that launches Aspire:

```bash
docker version
aspire doctor --format Json --non-interactive
aspire describe --apphost "$APPHOST" --format Json --non-interactive
aspire logs security --apphost "$APPHOST" --non-interactive
```

`docker version` must report both client and server information. A successful `docker.exe version`
only proves Windows can reach Docker Desktop. If `docker` reports missing WSL integration while
`docker.exe` works, Aspire cannot create Keycloak: security can remain Starting with no container ID,
endpoints, or logs. Check the AppHost log named by `aspire start` for an unhealthy container runtime
and failed Docker `Version` calls. Increasing the readiness timeout does not repair this condition.

In Docker Desktop, verify **Settings > Resources > WSL Integration** enables the current distribution
and apply the settings, as described in the [Docker WSL integration guide](https://docs.docker.com/desktop/features/wsl/).
If integration is already enabled but its CLI mount/socket is stale, stop the exact Projects AppHost
before restarting Docker Desktop. A Desktop restart briefly interrupts **all** its containers;
coordinate shared workloads, record their identities and restart policies, and verify their recovery.
Do not remove containers or volumes, reset Docker, or shut down WSL as part of this repair.

```bash
aspire stop --apphost "$APPHOST" --non-interactive
docker.exe desktop restart --timeout 180
docker version
```

Proceed only after Linux `docker version` succeeds and the shared containers have recovered. Restart
the topology with the normal command above, then use `aspire wait security` and `aspire wait projects-ui`
with `--apphost "$APPHOST" --timeout 180 --non-interactive`. Preserve Keycloak authentication and the
existing dependency waits; disabling security does not verify recovery of the authenticated topology.

### EventStore exits with missing workload credentials

Once Keycloak is healthy, EventStore requires `Authentication:WorkloadIssuer:ClientId` and
`ClientSecret` to obtain assertions for its internal domain-service calls. In the ordinary run topology,
the AppHost takes them from the bound workload issuer settings under `Projects:DevelopmentRouteCatalog:Workload`,
which also supply the Projects and Tenants client credentials.
A published composition instead supplies a generated secret parameter to both Keycloak's `eventstore`
service-account client and EventStore through the platform's `WithEventStoreWorkloadClientCredentials` helper.
Keycloak receives that secret in both modes. It follows `KeycloakPersistent`:
ephemeral by default, persisted with an explicitly persistent local Keycloak container.

The local realm grants no audience or operation by default. Its optional scopes cover the `projects`
and `tenants` audiences and the five domain-service operations; each acquisition requests one audience
and one operation. These ordinary local assertions do not establish Story 6.1 resource-binding or
production enrollment acceptance. A reused container does not re-import a changed realm, but the new
environment variable can instead force container recreation. Follow the backup/restore requirement
before the startup commands above; a fresh isolated validation instance does not migrate old data.

After readiness waits, inspect `aspire describe` every five seconds for 30 seconds and require the
long-running services to remain Running and Healthy with unchanged names and start timestamps.
Fail the check on an exit or restart. This is a bounded startup check, not a guarantee of future health.
A successful wait can precede a subsequent process exit; `eventstore` Finished
with exit code 134 is a failure even when its dependents already started. Inspect `aspire logs eventstore`
with the exact AppHost selector for the options-validation error; do not bypass validation or inject
dummy credentials merely to make the process start.

## Current G-6 qualification

G-6 now audits the effective versions and resolved consumer packages against
`tools/qualification/g6-current-policy-2026-11-23-toolkit-preview.json`. The local runner and CI use .NET SDK
`11.0.100`, Aspire `17.0.0`, Toolkit `17.0.0-preview.1.261120-0454`, and Dapr CLI
and runtime `1.19.1`. The Projects owner approved this selection for qualification
on November 23, 2026. The live checks produce the evidence for result acceptance.
Historical attempt 16 accepted Toolkit
`13.6.0-beta.910` at `2026-10-01T14:58:12Z` on reviewed packet SHA-256
`b7f940e512e17bcad98b021e4a7d4b9acce4f0c9fba4d3dc23f9d160245be139`;
that acceptance remains valid only for its recorded scope.

On a clean committed checkout with the root-declared submodules initialized,
run `python3 tools/qualification/run_g6_current.py --output .g6-current-evidence/<new-run>`.
The runner writes a compact `result.json`, the current tuple/material audit,
sanitized OQ8 capture files, command logs, and isolated cleanup receipt. It
never overwrites an existing result. Check the result with
`python3 references/Hexalith.Builds/Tools/g6_current.py validate --workspace . --policy tools/qualification/g6-current-policy-2026-11-23-toolkit-preview.json --evidence .g6-current-evidence/<new-run>/result.json`.
Pass `--release` to require the exact root SHA and gitlinks. Release itself
runs this focused proof anew on its checked-out source. CI audits the tuple and
resolved graph on every event. It runs the live proof for changed material
paths, runtime-owning submodule gitlinks, schedules, or an uncertain change
range. An unrelated change is reported as `not required by this change` with
the audit issues and approval status retained; that report makes no passing
qualification claim. Reuse of an older proof remains disabled while transitive
material-input coverage is being closed.

The qualifier installs isolated tools/cache and starts disposable loopback
PostgreSQL, Redis, placement, and scheduler. Every owned sidecar, including
restarts, uses a private SQLite discovery registry in the disposable fixture
directory, preserving the `sample` and `eventstore` app IDs. `NAMESPACE`
separates actors and the scheduler; Dapr 1.18.2's mDNS resolver does not use it
for service lookups. The SQLite resolver is Alpha and selected only for this
fixture, not production. Domain state remains in PostgreSQL through Dapr.
Exact process groups/container IDs and shared-resource comparisons are retained
with the current result.

The current G-6 input fingerprint includes the root-declared Builds
`Github/dapr-init/action.yml`. Its CLI input takes precedence over the CLI
fallback, and runtime selection uses the explicit runtime input, then an
explicit CLI version, then the action's runtime fallback. At Builds
`bf8a28b4bbcec619e8d9764d335f786f2bafb69e`, the default CLI is 1.19.1 and
the runtime fallback is 1.19.2. Projects CI supplies both 1.19.1 values
explicitly for its managed lane, and the G-6 qualifier uses its approved
tuple independently. Compare these inputs when reviewing catalog updates.

The checkout-source proof is distinct from published EventStore `3.110.0`
archives. Platform’s Works/mTLS `1.18.3` development preview remains
unselected and unqualified; Dapr.Workflow remains unselected. Attempt 16 has
accepted committed-source closure and exact gitlinks in its retained checkout.
Current P1R usability and downstream readiness remain unchanged.

### Deferred historical contract closures

The v2 packet contract supersedes five restrictions in the retained v1 validator:

- Every limitation, source-state, consumer-audit, AppHost-outcome, resolved-package
  and cleanup artifact is hash-bound. The bound baseline contains the pin audit.
- The real PostgreSQL two-sidecar restart qualifier must pass. The old credential
  preflight is no longer a required failing command.
- The package audit covers Dapr actor/AspNetCore packages, Aspire.Hosting packages
  and the EventStore package coordinate as well as the original package families.
- An additional clean inventory command may succeed. Every recorded command must
  succeed; an expected failure cannot qualify a packet.
- Accepted v2 packets require the allowed named approver's `accept` decision,
  timestamp on or after capture, and SHA-256 of the reviewed pending representation
  described below. The baseline approval binds the Builds, Platform and FrontComposer/Web owner
  roles. A status flip alone cannot grant acceptance or usability.

Run `python3 -m unittest tests/tools/test_g6_deferred_contracts.py -v` after
initializing the root-declared Builds dependency. It reuses hash-pinned synthetic
packet fixtures and the actual validators, with independent tampering and drift
controls. CI runs it in the blocking current G-6 preflight. These fixture results
verify validation behavior; they grant no live qualification or new acceptance.
The original v1 rules and historical evidence remain unchanged.

The v2 reviewed hash uses UTF-8 bytes from
`json.dumps(packet, ensure_ascii=False, indent=2) + "\n"` after setting
`status="pending"`, `acceptance=None` and `usableAsPrerequisite=False`. Preserve
field order and the final LF; hashing a minified or CRLF file is different. For
example, calculate the validator's reviewed hash from a candidate or accepted
packet without changing it:

```bash
python3 - /path/to/packet.json <<'PYHASH'
import hashlib, json, sys
from pathlib import Path
packet = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
packet.update(status="pending", acceptance=None, usableAsPrerequisite=False)
reviewed = (json.dumps(packet, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
print(hashlib.sha256(reviewed).hexdigest())
PYHASH
```

For retained v2 acceptance, `qualification_gates.G-6.current_candidate_*` indexes
its reviewed pending copy; `current_candidate_usable` stays false. The existing
`current_accepted_packet`, `current_accepted_reviewed_sha256`,
`current_accepted_packet_sha256`, `current_accepted_at_utc`, `current_accepted_by`
and `current_accepted_acceptance_record` keys describe the separately accepted
historical packet and its exact scope. The `current_checkout_*` fields describe
separate execution evidence. An older `g6_acceptance_procedure` in historical
follow-up notes is superseded by this named, hash-bound contract. Future
qualification must retain its own exact source, tuple/material fingerprint,
result and owner decision; do not reuse attempt 16 or change the sprint index
based on these regression results. The current compact execution result and its
tuple-selection approval remain separate from v2 packet acceptance.

`qualification_gates.G-6.accepted_scope` limits the accepted source, tuple and
excluded capabilities; `owner_roles` and `approved_by` identify the baseline's
responsible roles and approver. `current_accepted_usable` applies only within the
recorded historical scope. `current_checkout_usable` describes only the source
named by `current_checkout_source_revision`, not the present checkout. These
summaries may change only with independently validated evidence and the relevant
named owner decision; a passing fixture never changes them.

`p1r_current_revalidation.owner_decisions`, `role_decisions`, `accepted_at_utc`
and `usable_as_prerequisite` govern P1R's separate four-role decision. Its
`superseded_candidate.g6_*` follow-up fields retain dated observations: packet
and SHA fields identify that candidate; `g6_current_qualification` describes its
measured result; `g6_ci_jobs` and `g6_acceptance_procedure` record the then-current
workflow and procedure. They are historical context, not new decision records.
Preserve these observations and record a successor under its own source/evidence
identity. The active v7 planning store is `_bmad-output/initiative-projects/`.
Epic and story status comes from its v7 tickets and plans. Qualification gates,
retrospective dispositions, work packages, and acceptance coordinates are in
`production-authority.yaml`. The final v6 sprint index is retained unchanged
for historical verification, not used as a scheduling input.

Stage a candidate tree with its fixed evidence inputs and run
`python3 tools/planning/validate_production_authority.py --validate-index --workspace-root <dir>`.
Run `--validate-index` again against the published checkout. Explicit legacy
`--sprint-status` validation is only for replay and rollback comparison.

For a proposed start, use `--start-story <epic.story>`. A BMad board result
or a passing `--story-id` membership check does not approve dispatch. Story
7.1 is limited to the explicit `--scope isolated-sdk-writer-entry` check.
Governed entry remains gated. Do not start or resume BMad Loop runs unless
their dispatch path enforces this repository guard.

## Expected Resources

The AppHost resource graph should include:

- `eventstore`
- `tenants`
- `projects`
- `projects-workers`
- `projects-ui`
- Redis-backed Dapr component `statestore`
- Redis-backed Dapr component `pubsub`
- A reachable local Redis backing endpoint, normally the Dapr-initialized `dapr_redis` instance
- Shared EventStore security resource, backed by Keycloak when `EnableKeycloak` is not set to `false`

The stable Dapr app IDs are `eventstore`, `tenants`, `projects`, and `projects-workers`. The Dapr
component names are `statestore` and `pubsub`. Redis is a Dapr component backend in this topology;
Projects code must not access Redis directly.

In ordinary Debug run mode, only `eventstore`, `projects`, and `tenants` receive route-catalog
bootstrap and invocation grants. The `projects-workers` sidecar stays attached to `pubsub`
and consumes `system.tenants.events` without joining the catalog. If Tenant membership does
not reach Projects after bootstrap, check the worker sidecar, topic delivery, and persisted
Tenant access projection. A committed catalog alone does not prove that the subscriber ran.
The [DW-114 qualification](../../_bmad-output/implementation-artifacts/spec-dw-114-use-platform-workload-enrollment.md#verification)
verified the persisted worker projection with only the three catalog receivers.

The EventStore gateway signs human command receipts. The Projects-owned AppHost and package
fixtures do not pass its signing key to the Projects receiver. The real-owner read fixtures also
pass the key to the Folders domain host because it verifies those receipts.

## Health and Readiness

Discover endpoints from the live resource graph; do not copy a prior run's assigned ports:

```bash
TOPOLOGY="$(aspire describe --apphost "$APPHOST" --format Json --non-interactive)"
PROJECTS_URL="$(jq -r '.resources[] | select(.displayName == "projects") | .urls[] | select(.name == "http") | .url' <<<"$TOPOLOGY")"
PROJECTS_WORKERS_URL="$(jq -r '.resources[] | select(.displayName == "projects-workers") | .urls[] | select(.name == "http") | .url' <<<"$TOPOLOGY")"
PROJECTS_UI_URL="$(jq -r '.resources[] | select(.displayName == "projects-ui") | .urls[] | select(.name == "http") | .url' <<<"$TOPOLOGY")"
SECURITY_URL="$(jq -r '.resources[] | select(.displayName == "security") | .urls[] | select(.name == "http") | .url' <<<"$TOPOLOGY")"
```

Use the derived service endpoints:

```bash
curl --fail "$PROJECTS_URL/alive"
curl --fail "$PROJECTS_URL/ready"
curl --fail "$PROJECTS_WORKERS_URL/alive"
curl --fail "$PROJECTS_WORKERS_URL/ready"
```

For Epic 5 browser verification, map `PROJECTS_UI_URL` to `BASE_URL`, `PROJECTS_URL` to `API_URL`,
and `SECURITY_URL` to `KEYCLOAK_URL`, then set `E2E_LIVE_APPHOST=1`. The complete command sequence and
credential variables are documented in `tests/e2e/README.md`.

For the repeatable live verification path, use `run-with-temp npm --prefix tests/e2e run test:live:managed`.
The default runner owns fresh Redis and HTTPS Keycloak, private SQLite discovery, generic SDK catalog
composition and Platform mTLS/workload trust. It creates authority through real authenticated Tenant
commands only in that new backend. `Projects__IsolatedLiveFixtures__Enabled=true` selects this separate
compatibility topology; the real-owner supported-read profile keeps its existing exclusion.
Its gateway selects inline delivery and `EventStore__Projections__WorkersEnabled=false`, preserving
request-path projections while suppressing background effects during fresh writer activation and
fixture execution. This lane does not qualify background projection retries or production callback concurrency.
Its private Projects worker sidecar uses `AppMaxConcurrency=1` for legacy journal callbacks, independently
of the two actual browser workers. The launcher verifies both settings on their owned runtime processes.
The runner enables `Projects__E2E__LiveFixtures=true`, marks the exact AppHost as owned before
`aspire start`, waits for the core, sidecar, and fixture resources with an explicit bound
(`E2E_RESOURCE_TIMEOUT_SECONDS`, default 600), captures `aspire describe` exactly once, exports all
five dynamically assigned endpoints, runs the startup/session smoke and then the full two-worker
Chromium lane with zero skips under distinct phase identities, followed by repeat and real retry
isolation probes. A retry deliberately follows a successful setup failure and must observe prior
Project archival and sibling removal. The runner then starts the ordinary AppHost with every fixture
profile disabled, checks the graph and actual Projects process environment, and stops only
the exact Projects AppHost on every exit, including failures and interruptions. That ordinary startup
composes the SDK route catalog and needs the `Projects:DevelopmentRouteCatalog` custody and workload
issuer settings in [the module README](../../module/README.md#ordinary-local-catalog). Without them it
refuses at startup, and the final check accepts only that named refusal after verifying that no owned
AppHost, sidecar or application process remains. Local runs use the
Platform-owned supported Debug/source preparation and returned mapping, including root-declared
sibling paths. Source failures remain blockers; setting `CI=true` does not repair them. The separate
CI package lane needs a released EventStore snapshot-limits/Client cohort and the Tenants recovery
contract before its result can qualify; no package pin or gate is bypassed. `E2E_SHARED_APPHOST=1`
selects the legacy shared lane, which needs its owner's existing enrollment and credentials.
Live artifacts contain sanitized logs, JUnit/native XML and role/status cleanup diagnostics; browser
sessions, private keys and raw Aspire descriptions remain in private custody and are removed.

With the profile enabled, `conversations`, `folders`, and `memories` are internal role hosts that
Projects reaches through service discovery, and only the `live-fixtures` control resource exposes an
external endpoint to the runner. Each role answers the sibling client contract the Projects server
consumes (published Folders `api/v2/folders`, Conversations `api/v1/conversations`, Memories
`api/v1/tenants/{tenantId}/cases`) with metadata only; `LiveFixtureSiblingContractTests` pins every
role by calling it through the Projects adapters and the referenced sibling client packages. The
`live-fixtures` control resource and sibling fixture routes do
not exist when the profile is disabled; the AppHost then keeps Projects on its normal sibling
addresses and Keycloak-enforced authentication. Never publish or enable this profile outside the
managed local/scheduled test lane.

Before test collection, global setup requires the compiled public Tenants refresh contract in the
authenticated routing catalog. It takes tenant/principal from the unchanged live token, submits
`RefreshTenantAccess` in `platform:tenants` only when access recovery is needed, polls terminal
`Completed`, then requires Projects list HTTP 200. Rejected commands, HTTP 400 and HTTP 503 do not
qualify. The source human needs operation permission, `tenants:read`, and current TenantOwner or
source-verified global-administrator authority. Recovery preserves status, membership and roles;
missing Project list state remains a blocker. The default legacy topology's healthy resource state
alone does not prove this enrollment. The supported read/browser launcher is a narrower separate
proof with the compatibility profile disabled, not full fixture-matrix acceptance.

The Projects UI authenticates through the confidential `hexalith-projects-ui` authorization-code
client in the checked-in realm. The AppHost wires it with the EventStore Aspire
`WithOpenIdConnectSecurity` helper; the UI composes FrontComposer server security (HttpOnly cookie
session, server authentication state, and per-user token relay on the Projects client). Partial
OpenID Connect settings fail UI startup; only a topology started with `EnableKeycloak=false` runs the
UI without authentication.

Interpretation:

- `/alive` proves the process can respond.
- `/ready` includes metadata-only readiness checks for Dapr sidecar/configuration, state store,
  pub/sub, EventStore gateway dependency, and projection store wiring.
- `/health` returns the aggregate health status for local diagnostics.

Health responses must stay metadata-only. They must not include tenant data, project names, command
bodies, setup text, paths, tokens, secrets, raw event payloads, or sibling denial detail.

## Scheduled package-mode E2E

The scheduled job starts the ordinary Projects AppHost with its explicit compatibility
fixtures. Only after readiness, Chromium smoke/full/repeat/retry, and verified
ordinary cleanup does it run the package-fixture AppHost for the actual-owner
Chromium proof. The separate default `test:package` nightly entry still runs its
full package matrix, including its four native scenarios.

Ordinary compatibility requires the scheduled Aspire resource readiness checks,
Projects `/ready` and the real browser flows. The summary records EventStore
`/ready` separately. On a fresh compatibility backend the v2 writer marker
is not activated, so the pinned EventStore can return HTTP 503 with only
`projection-delivery-writer-protocol` unhealthy. This does not certify EventStore
v2 readiness. An unhealthy catalog or any unrelated failing readiness check
still fails the job. The actual-owner package proof retains its existing writer
activation and readiness checks.

The ordinary smoke also requires the primary `/projects/{id}` Web route to
render authorized Project data through server-side token relay. The route
stays `Unavailable` without the existing
[current read-cutover evidence](../read-cutover.md#selection-and-rollback).
For this retained compatibility assertion the UI needs the approved
`LegacyRollback` selection, its exact evidence path, SHA-256, source revision,
and matching native security receipts. The disposable AppHost, live seed, and
workflow retry do not provide that evidence. Do not copy stale receipts or
enable the route without the existing approval. In the local package run
without this input, ordinary startup and teardown passed, but the token relay
smoke did not. The remaining browser phases did not run.

[Hexalith.CiCd #18](https://github.com/Hexalith/Hexalith.CiCd/issues/18) owns the
scheduled job integration. The job delivered before this handoff only installs
tools/browsers and supplies the old shared-realm test account. On a fresh
runner, it must do the following for the new entry point:

- Keep `CI=true`, the pinned SDK/Dapr/Aspire/Node tuple, and only the
  root-declared checkout inputs. Run
  `dotnet build tests/Hexalith.Projects.Integration.Tests/Hexalith.Projects.Integration.Tests.csproj -c Release`
  and keep the conventional `bin/Release/net11.0` output trees. This prepares
  both AppHosts, their exact Projects, EventStore, Tenants and Folders executables,
  the private package driver and the native assertions that seed the actual-owner
  browser phase. Alternatively consume complete, verified same-SHA
  artifacts. Both AppHosts encode MSBuild-evaluated absolute executable paths,
  so outputs restored elsewhere must be rebuilt or restored at the same paths.
  Do not point the runner at a Debug host or force sibling library references.
- Build the pinned Platform Keycloak provider with `mvn -B -ntp package` in
  `references/Hexalith.Platform/infrastructure/keycloak-workload-binding`.
  Install locked Node dependencies and Chromium. Invoke the runner as the
  **direct child** of the Platform enrollment launcher using the command below.
  That launcher owns the process-bound lease, HTTPS trust and per-run workload
  credentials. The Projects child creates a fresh loopback Redis instance,
  private SQLite discovery and catalog custody. It checks the hosted Tenants
  bootstrap receipt, then makes the disposable Keycloak user's tenant and
  baseline Project through supported product commands. Do not copy lease
  files between jobs or supply shared admin credentials instead.
- Upload only the JSON from the new attempt directory under
  `tests/e2e/scheduled-package-evidence/` (or
  `E2E_SCHEDULED_EVIDENCE_ROOT` outside private scratch) on success and failure.
  Include the workflow run ID, attempt and SHA in the upload name. There is
  one summary, an ordinary lifecycle receipt, an actual-owner lifecycle
  receipt if that phase is attempted, and JSON with counts and allowlisted
  spec locations for attempted browser phases. A zero exit requires that all five phases passed with
  positive counts and zero skips, and that both owned lifetimes were cleaned
  up. Distinguish `not-started`, `no-activation-verified` and `unverified`.
  Never upload raw output, private state, browser sessions, screenshots,
  traces or the legacy Playwright report directories. Budget cancellation
  time for exact teardown. A successful unconditional workflow stop cannot
  turn an unverified runner receipt into a passing job.

```bash
run-with-temp env CI=true python3 -B references/Hexalith.Platform/infrastructure/keycloak-workload-binding/run_owned.py \
  --owner disposable-projects-acceptance --lifetime-seconds 3600 -- \
  bash tests/e2e/run-live-apphost.sh
```

In the workflow, use equivalent private temporary-directory custody if
`run-with-temp` is unavailable. The Platform launcher first needs the provider
JAR and a working Docker runtime. A failure before the Projects child launches
is a workflow provisioning failure, not an ordinary AppHost stop result.
Run `47255679907` is fixed at SHA
`5a42aabc6b35186d180b66dd04e0ca26a3cf3f1d`. This repair and the CiCd handoff
need a new SHA and a complete new scheduled run for end-to-end acceptance.

## Dead-Letter Topics

Configured dead-letter topics:

- Tenants events: `deadletter.system.tenants.events`
- Project events: `deadletter.projects.events`

Use Dapr or the EventStore/Admin-safe tooling path first when inspecting dead-letter state. Treat
dead-lettered messages as sensitive operational evidence: inspect metadata such as topic, app ID,
message ID, tenant ID, correlation ID, sequence, and failure reason. Do not paste or persist raw event
payloads in tickets or logs.

Recommended local triage:

```bash
dapr list
curl --fail "$PROJECTS_WORKERS_URL/ready"
```

If the worker is not ready, fix the sidecar/component dependency before replay. If it is ready, replay
from the authoritative EventStore stream or an approved Dapr pub/sub drain tool that re-delivers to
`projects-workers`; do not mutate the Redis component directly as the primary recovery path.

## Projection Replay and Rebuild

Runtime projection state is stored through the Dapr `statestore` component:

- Tenant access key shape: `projects:tenant-access:{tenantId}`
- Project projection journal key shape: `projects:projection-journal:{tenantId}`

Project list/detail/reference-index rebuild uses the same deterministic pure folds proven by the
projection tests: `ProjectListProjection.Rebuild(...)`, `ProjectDetailProjection.Rebuild(...)`, and
`ProjectReferenceIndexProjection.Empty.Apply(...)` (the reference index has no separate `Rebuild`
method — its rebuild path is `Empty.Apply(envelopes)`). A rebuild should feed EventStore
`EventEnvelope` data back through the worker projection path or an approved admin drain that uses the
same envelope shape. Do not create an alternate fold or write projected rows by hand.

Safe rebuild order:

1. Confirm `projects-workers` `/ready` is healthy.
2. Identify the tenant and stream watermark from metadata only.
3. Replay the authoritative EventStore project events for the tenant through the worker projection
   endpoint or approved drain tool.
4. Recheck `/ready` and then query the Projects API with normal authorization.

## Safe Failure Handling

Fail closed in these cases:

- Dapr sidecar, `statestore`, or `pubsub` is unavailable.
- The configured Redis backing endpoint for Dapr components is unavailable.
- Tenant access projection is missing, stale, malformed, or in replay conflict.
- Project projection journal is missing, malformed, or in replay conflict.
- Envelope tenant and event tenant disagree.
- Message ID appears with a different fingerprint.

Operators should collect metadata-only evidence: Dapr app ID, component name, endpoint, topic,
dead-letter topic, message ID, tenant ID, correlation ID, task ID, sequence/watermark, and health check
name/status. Escalate with that metadata and the command/test output; do not include raw payloads,
credentials, tokens, setup text, project context content, transcripts, or filesystem paths containing
private data.
