# Supported read cutover and rollback

**Current operator state, 22 November 2026.** Keep the affected primary Web reads in `Unavailable` pending v4 qualification. On Projects `6e9fc722`, a startup configured for `Supported` with the verified v3 packet logged `supported-gate-rejected`. A request to `/projects` returned HTTP 200 with **Workspace unavailable**. [Epic 6 retrospective](../_bmad-output/implementation-artifacts/epic-6-retro-2026-11-22.md)

The historical v3 run produced 77 passing authenticated comparisons and seven retained HTTP reads after explicit rollback. Both receipts apply to the source manifest recorded with that run. [v3 packet](../_bmad-output/implementation-artifacts/evidence/epic6/6.7/review-pass2-fixes/read-cutover-final-1.json) · [v3 rollback proof](../_bmad-output/implementation-artifacts/evidence/epic6/6.7/review-pass2-fixes/rollback-final-proof-1.json)

## Upgrading from 1.2.x to 2.0.0

Projects 2.0.0 shipped the Story 6.7 supported read contracts and client bindings. The retained v1 list and open routes now require `inspectDescriptiveMetadata=true` and separate inspection permission. Descriptive reads also require a successful inspection audit. Update REST callers to opt in explicitly, or use the supported list and open queries for safe metadata. The `IClient` list and open overloads now accept the inspection flag. [Projects 2.0.0 release](https://github.com/Hexalith/Hexalith.Projects/releases/tag/v2.0.0)

The retained Context, Explain, Context Refresh (`GET /api/v1/projects/{projectId}/context/refresh`), and Conversation-start routes now require the exact `conversationId` of a Conversation bound to the Project. Pass it through the corresponding `IClient` overload, including `RefreshProjectContextAsync`, or REST query parameter. When membership is missing or unavailable, these retained reads return HTTP 503 without usable context. The supported Context, Explain, and Conversation-start queries report unavailable evidence in their response snapshot when Project authorization succeeds.

## Inventory

The public supported reads use the existing EventStore Gateway and its authenticated
query envelope. The receiver remains the registered Projects `/query` composition.
Contracts owns each request/result pairing through `QueryResultContractAttribute`;
EventStore's existing RestApi.Generators emits typed Gateway bindings consumed by
Projects.Client. Runtime schemas use the same declarations. No new REST endpoints,
writer, replacement generator, or domain persistence is introduced.

| Read | Supported request → result | Retained v1 REST path |
| --- | --- | --- |
| List | ListProjectsQuery → ProjectListPage | GET /api/v1/projects |
| Open | GetProjectQuery → GetProjectResponse | GET /api/v1/projects/{projectId} |
| Conversation start | GetConversationStartSetupQuery → ConversationStartSetupResponse | GET /api/v1/projects/{projectId}/setup/conversation-start |
| Context | GetProjectContextQuery → ProjectContextReadResponse | GET /api/v1/projects/{projectId}/context |
| Explain | ExplainContextSelectionQuery → ExplainContextSelectionResponse | GET /api/v1/projects/{projectId}/context/explain |
| Conversation suggestions | ResolveProjectFromConversationQuery → ProjectAdvisoryResolutionResponse | GET /api/v1/projects/resolution/from-conversation |
| Attachment suggestions | ResolveProjectFromAttachmentsQuery → ProjectAdvisoryResolutionResponse | GET /api/v1/projects/resolution/from-attachments |

All discriminators retain `Hexalith.Projects.Queries.<operation>.v1` wire names.
List and suggestions target aggregate `projects`; other reads target the exact
opaque Project identity. Tenant and original actor, workload, delegation, scopes,
audience and action come from authenticated authority, never a result or discovery
row. Current Folder permission is independently checked where required. Ordinary
reads return Safe Metadata. Descriptive and quarantine inspection require separate
authorization and a successful metadata-only audit before disclosure.

Legacy-only reads remain: context refresh, Project conversations, operator
diagnostics, and proposal preview. Existing maintenance/write surfaces retain their
own admission. They are not substitute supported reads or accepted rollback proof.
`ResolveProjectChatBotAuthority` is owner-only and outside the seven public reads.
It requires the verified delegated actor's current Folder Read in addition to an
exact active Project grant. The ordinary Debug composition does not enroll the
Folders owner or configure its owner-query allow-list, so authority is unavailable
there and the query returns the same nondisclosing `404`. The DW-112 receiver tests
exercise the SDK owner hop with controlled HTTP responses. They do not replace the
live FR-26 release evidence required by DW-113 and Story 8.8-P1.

### History, keys and projections

The existing event folds retain ProjectCreated, ProjectSetupUpdated,
ProjectFolderSet, ProjectFolderCreationPending, FileReferenceLinked,
FileReferenceUnlinked, MemoryLinked, MemoryUnlinked, ProjectArchived,
ProjectRestored and ProjectResolutionConfirmed. The supported projection explicitly
classifies grant/revoke and rejection events as harmless position-advancing events;
unknown events fail closed. No historical event is renamed, rewritten or repaired.
Name-only creation remains accepted by the unchanged CreateProjectPayload and v1
client signature. Its UI-only/confirmation-required classifications are unchanged.

| Data | Store / physical key | Position and partial-record behavior |
| --- | --- | --- |
| Legacy list/detail/reference/audit folds | statestore / projects:projection-journal:{tenantId} | Tenant journal retains global position; Project row Sequence is its last source global position, distinct from the aggregate sequence. Absent, malformed and conflicting journals fail closed. |
| Supported enumeration | statestore / projects:reads:v1:{tenant-length}:{tenant}:index | ProjectReadIndex retains the exact global head and ordered identifiers; atomic batches retain prior values during incomplete writes. |
| Supported detail | statestore / projects:reads:v1:{tenant-length}:{tenant}:{project-length}:{project} | ProjectReadModel retains exact global position and Project sequence; stale/rebuilding/corrupt records cannot become healthy output. |
| Context/setup/explain source | projects-conversation-start-setup / {tenant}:projects:{project} | ConversationStartSetupProjectionHandler folds the same event history into ProjectDetailItem; sequence and UpdatedAt remain exact. |
| Tenant authority | statestore / projects:tenant-access:{tenant} | Tenant-owned watermark, observation, freshness and original-principal evidence remain independent of Project state. |
| Inspection/denial audit | statestore / projects:read-audit:v1:{SHA-256 surrogate} | Metadata-only audit writes are accounted separately from domain writes; audit failure prevents descriptive disclosure. |

Canonical key comparison uses EventStore AggregateIdentity, preserving physical
keys and rejecting collisions. Identifiers generated by the platform are ULIDs;
opaque historical Project, Conversation, Folder and owner reference identifiers
remain readable without GUID parsing. Folderless and Pending-without-Folder
Projects remain quarantined. Reads neither create a Folder nor finish an in-flight
command, repair a projection, confirm a suggestion, or mutate an event stream.

### Cursors

Retained v1 list is unpaged and checks at most 200 Tenant-scoped discovery rows per request. If the projection supplies more rows, an authorized inspection request receives the standard metadata-only HTTP 503 before per-Project checks or an audit write. A complete response still requires an inspection audit and final authority checks.

Supported list pages default to 50 and cap at 200; authority filters precede
pagination. The platform IQueryCursorCodec protects a ProjectReadCursorPosition
containing the Project boundary and original 15-minute expiry. Its independent
scope includes Tenant, actor, workload, delegation, scope/audience, action,
lifecycle, page size, inspection/quarantine mode, policy, Tenant/EventStore
watermarks, index ETag, visibility digest and exact global position. Continuations
retain their original expiry. Invalid, expired, wrong-filter and foreign-authority
cursors fail closed. Other supported reads reject paging rather than inherit an
unscoped continuation. Legacy list does not provide the same supported cursor;
legacy Conversation paging is a distinct legacy-only contract. Byte equality of
opaque tokens is never used as cursor equivalence.

### Advisory discovery above the supported budget

The supported advisory reads select at most 200 distinct Project IDs in ordinal
order, then read the selected details in parallel. Only a valid Project hint
from the Conversation owner reserves one slot. When discovery exceeds that
budget, the supported response reports
incomplete coverage. An empty result at that boundary is not a complete
`NoMatch` and cannot prove that a later Project would not qualify.

The retained Conversation route refuses discovery above its own 200-Project cap
with a metadata-only `503`. The retained Attachments route queries a reference
index and can still return a candidate beyond the supported Tenant-wide prefix.
Keep the actual outcomes from each route. Discovery truncation is neither an
owner dependency failure nor another closed D2 cause. Do not normalize these
outcomes into equivalence or count them toward cutover parity. This boundary
check does not add a D2 mapping or change the accepted 77-cell test matrix.

### Consumers

| Consumer | Migration state |
| --- | --- |
| Primary Web `/`, `/projects`, `/projects/{id}` and warnings entry | One startup choice selects supported, explicit verified rollback, or unavailable. |
| Web `/inspect/projects` and detail/suggestions | Existing delivered inspection surface now consumes Contracts-generated Gateway bindings. |
| Existing IClient / v1 REST integrations | Original method signatures and creation payload remain; generated output/fingerprints are regenerated from the spine. |
| Obsolete `Hexalith.Projects.Cli` / `Hexalith.Projects.Mcp` | Retained v1 callers have not opted into descriptive inspection: list/describe safely return 404; unbound refresh/re-evaluate return 503. Compatibility repair is deferred (Story 6.7 review decision 1; [consumer migration deferral](../_bmad-output/implementation-artifacts/deferred-work.md)). These proprietary surfaces are superseded by McpCli. |
| Shared Hexalith.McpCli | Existing decorated list/describe/advisory enrollment remains; this change does not add a proprietary CLI or grant additional authority. |
| External Hexalith.Chatbot | Adoption not established. No external consumption or first-response evidence is inferred from Web tests. |

## Selection and rollback

Configure `Projects:Reads:Mode` as `Supported`, `LegacyRollback`, or `Unavailable`.
Use the same section's EvidencePath, EvidenceHash (SHA-256), SourceRevision (full
Git identifier) and ContractHash (SHA-256). Restart/redeploy applies a choice.
Relative `EvidencePath` values resolve against the process working directory; native receipt paths resolve against the evidence file directory. Use an absolute EvidencePath when the service working directory may vary. Startup logs the selected mode and a bounded refusal reason once; inspect that reason before correcting configuration or evidence and restarting.
Selection is immutable for the process. A denial, timeout, regression or dependency
failure never changes the route or retries through legacy.

The hash-bound receipt must use normalization revision
`story67-read-normalization-2026-11-22-v4`, match the selected application revision
and contract hash, prove contract/identity compatibility, and contain every
operation/scenario cell from ProjectReadCutoverGate. Duplicate, missing, skipped,
unexecuted or failing cells refuse activation. Every cell must also prove persisted
no-domain-write behavior; a passing summary cannot replace that field. Every cell binds to a named passing
test and an actual hash-verified native xUnit XML receipt with no failures or skips.
Native receipt paths are relative to the evidence file. Synthetic unit controls
are labeled as controls and never copied into the acceptance matrix as proof.

### Successor qualification recipe

Run from an isolated checkout of freshly fetched `origin/main`. Build in source
mode with Debug and use an owned disposable Dapr instance with `statestore` and
`projects-conversation-start-setup`. Export the loopback HTTP and gRPC addresses
as `STORY61_DAPR_HTTP_ENDPOINT` and `STORY61_DAPR_GRPC_ENDPOINT`. Keep the evidence
outside the checkout. The runner requires a new output directory for each run.

For a developer run, use Dapr runtime 1.19.2 with two `state.in-memory` state
components. Give them the metadata names `statestore` and
`projects-conversation-start-setup`, API version `dapr.io/v1alpha1` and component
version `v1`. Put their YAML files in a private resources directory. Start your
own `daprd` with `--app-id epic6-read-cutover`, `--resources-path` pointing to
that directory, `--dapr-listen-addresses 127.0.0.1`, and three free ports for
`--dapr-http-port`, `--dapr-grpc-port` and `--dapr-internal-grpc-port`. For the
developer checks, pass a single space to `--placement-host-address` and
`--scheduler-host-address` to disable those services. Wait for `/v1.0/healthz/outbound`
and verify both component names in `/v1.0/metadata` before running the fixture.
Stop the owned sidecar after the run. The signed DW-48 lane also requires the
native EventStore writer and projection guard topology described below.
The comparison runner sets `DW48_MATRIX_ROOT` to this checkout. For each of
the six setup cases, the parent theory runs the exact same row in a child
process using the same assembly and a new owned sidecar. Each child records
its evidence in a separate `dw48-<scenario>` directory. Only a passing child
can return its observation to the parent. Allow time for six Docker starts.

```bash
# CUTOVER_EVIDENCE_ROOT is a persistent directory outside the checkout.
run-with-temp bash -c '
  set -e
  source scripts/prepare-projects-source.sh
  projects_prepare_source "$PWD" "$TMPDIR/source"
  artifacts="$TMPDIR/artifacts"
  dotnet build src/Hexalith.Projects.UI --configuration Debug --artifacts-path "$artifacts"
  for project in Hexalith.Projects.Server.Tests Hexalith.Projects.Client.Tests \
    Hexalith.Projects.Tests Hexalith.Projects.Contracts.Tests; do
    dotnet build "tests/$project" --configuration Debug --artifacts-path "$artifacts"
  done
  ln -s "$PWD/Hexalith.Projects.slnx" "$artifacts/Hexalith.Projects.slnx"
  ln -s "$PWD/src" "$artifacts/src"
  assemblies="$artifacts/bin"
  dotnet "$assemblies/Hexalith.Projects.Client.Tests/debug/Hexalith.Projects.Client.Tests.dll" \
    -class Hexalith.Projects.Client.Tests.ReadCutoverRoutingTests
  python3 tools/qualification/run_read_cutover.py verify \
    --output "$CUTOVER_EVIDENCE_ROOT/developer-verification" --assets-root "$artifacts/obj" \
    --web "$assemblies/Hexalith.Projects.UI/debug/Hexalith.Projects.UI.dll" \
    --server "$assemblies/Hexalith.Projects.Server.Tests/debug/Hexalith.Projects.Server.Tests.dll" \
    --client "$assemblies/Hexalith.Projects.Client.Tests/debug/Hexalith.Projects.Client.Tests.dll" \
    --projects "$assemblies/Hexalith.Projects.Tests/debug/Hexalith.Projects.Tests.dll" \
    --contracts "$assemblies/Hexalith.Projects.Contracts.Tests/debug/Hexalith.Projects.Contracts.Tests.dll"
'
```

`verify` runs the 77 individually named `CutoverComparison` rows, the seven
`CutoverLegacySecurity` rows, and separate typed-host, generated Client contract,
historical identity and current ULID invocations. The evidence records the runner XML
digest, native test names and individual outcomes for each lane. Passing lanes
also retain the native xUnit report with usernames, machine names, local paths and
captured test output removed. The packet binds the retained report digest. Each case
uses separately seeded state and checks exact responses and cursors in memory.
Observations contain status, positions, correlation, content digests and ETags,
audit measurements and assertion results. The actual Web host selects
`Unavailable` for the stale, incomplete and mismatched controls. `controls` runs
only those starts using `--web` and `--output`. Developer verification creates no
packet.

Conversation-start success depends on the EventStore owner's DW-48 operator
path. Create the Project through the native writer in the owned environment,
observe its ordinary non-zero setup checkpoint at the exact committed head, and
publish the **setup route only** under the guarded catalog and writer protocol.
Qualify and activate that generation, then read the terminal selected receipt
through the signed EventStore query. The fixture checks the selected receipt and
native head against the exact persisted scope and aggregate version. The retained
GET must report `Stale` at the original legacy global position while the signed
Gateway response must report `Fresh` at the exact aggregate version. An absent
owner or readback fails the five successful return scenarios and the historical
Pending scenario, which needs the selected setup proof before it can return
`PollTask`. The other Setup refusal cases still run. The
[DW-48 owner publication spec](../_bmad-output/implementation-artifacts/spec-dw-48-qualify-first-setup-owner.md)
has an [isolated operator check](#isolated-first-owner-check). Each comparison
requires its own native history, selected receipt and matching signed readbacks.

After the Projects harness and DW-48 owner path have both landed, freeze a clean
checkout with the exact dependency pins. Run `qualify` with the same five assembly
arguments and a new output directory. It binds the matrix and security cases to
individual native names, the typed and identity slices to separate XML receipts,
and the candidate to its Git revision, contract spine, five Web assembly hashes,
and the evaluated source-mode ProjectReference graph and assets SHA-256 inventory
from `--assets-root`. Test selectors and Web startup coordinates are retained with
each invocation.
A complete packet is retained only after separate actual Web starts have selected
`Supported` and explicit `LegacyRollback` with its exact digest and the refusal
controls have selected `Unavailable`.

Run the retained drill as a separate invocation, keeping the owned stores and the
same source-mode Server test assembly available. `QUALIFIED_RUN` points to the
successful `qualify` output and `SERVER_TEST_DLL` to the built assembly. When the
assembly is under `$TMPDIR`, run the second Python process before the outer build
wrapper exits.

```bash
run-with-temp python3 tools/qualification/run_read_cutover.py rollback \
  --server "$SERVER_TEST_DLL" \
  --output "$CUTOVER_EVIDENCE_ROOT/rollback-drill" \
  --packet "$QUALIFIED_RUN/read-cutover-v4.json" \
  --web-observation "$QUALIFIED_RUN/web-LegacyRollback.json"
```

The drill checks the packet hash and actual Web selection before starting the
fixture, then executes seven authenticated retained GET slices with separate native
XML and persisted before/after checks. The summary binds every slice to the same
packet digest. Keep the affected primary reads `Unavailable` while a required lane
is missing or fails.

Explicit LegacyRollback requires separate current security receipts for all seven
legacy slices: current authority, Safe Metadata, indistinguishable denial and
persisted no-domain-write behavior. Missing or failed legacy proof selects
Unavailable. Writer rollback and legacy-runtime retirement remain separate gates.
Retain legacy implementations until Epic 8 acceptance and AD-25 retirement proof.
In LegacyRollback the primary Web pages (`/`, `/projects`, `/projects/warnings` and
`/projects/{id}`) read through retained v1 list/open with explicit descriptive
inspection (approved amendment 4). Their users need the descriptive-inspection
permission (`projects:inspect_descriptive_metadata`); other users receive the safe
not-found result. Every page load writes a durable metadata-only inspection audit
before names are shown.

Approved normalization permits object property order only without extra proof.
Lifecycle spelling, Folder field alignment, Sequence/ProjectVersion,
ObservedAt/AsOf, and null Setup/current-empty mappings require the identical enum,
authorized reference, source sequence, observation, or independently verified
current-empty evidence respectively. Exact timestamps and array order remain.
Raw keys, cursor behavior and supported-only admission assertions remain separate.
Revision v4 (Story 6.7 review decision, 2026-11-22) adds one closed spelling mapping
for the retained v1 reference-summary `reasonCode`: `reference_unavailable` to
`ReferenceUnavailable` and `owner_read_unverified` to `OwnerReadUnverified`. Retained
v1 open emits the snake_case spellings its schema requires; no other value is mapped.
The historical story61 comparator revision is retained as historical evidence.

Snapshot `asOf` and Conversation-start Setup `ObservedAt` are the current computation instant from the injected clock. Component/reference last-verified observations retain the original source evidence times and describe evidence age. This interpretation was explicitly retained by Story 6.7 review decision 2; it does not introduce timestamp tolerance into comparisons.

## Isolated first-owner check

Use an isolated source checkout with the harness, integration changes and
committed dependency pins. The Platform mapper checks the EventStore checkout
against the Projects gitlink. The first-owner implementation is available at
the reviewed EventStore PR head. Use the exact committed provider revisions
and keep NuGet auditing enabled.
[EventStore PR 451](https://github.com/Hexalith/Hexalith.EventStore/pull/451)

Run from the Projects source checkout with .NET 11, Docker, the Dapr 1.19.2
images and Redis 7.4 available. Give `CUTOVER_EVIDENCE_ROOT` an existing absolute
path outside the checkout. The runner requires a new output directory. It starts
its own loopback sidecar, placement and scheduler, and checks a backup against
a separate restored instance before attesting to maintenance. It removes the
owned processes and containers when the test ends. Before starting any host,
the fixture checks independent database challenges over both the HTTP and gRPC
endpoints against the Redis instance used for backup and restore.

```bash
run-with-temp bash <<'BASH'
  set -e
  unset CI
  source scripts/prepare-projects-source.sh
  mkdir "$TMPDIR/source"
  projects_prepare_source "$PWD" "$TMPDIR/source"
  dotnet build tests/Hexalith.Projects.Server.Tests -c Debug -m:4 --artifacts-path "$TMPDIR/artifacts"
  server="$TMPDIR/artifacts/bin/Hexalith.Projects.Server.Tests/debug/Hexalith.Projects.Server.Tests.dll"
  bash tools/qualification/run_dw48_owner.sh "$CUTOVER_EVIDENCE_ROOT/first-owner" "$server"
  bash tools/qualification/run_dw48_owner.sh "$CUTOVER_EVIDENCE_ROOT/setup-cells" "$server" six
BASH
```

`NativeFirstSetupOwner` enrolls only `conversation-start-setup` alongside the
ordinary `project-reads` route and the response-only legacy callback. It creates
a Project, sets its Folder and updates Setup through authenticated native commands.
After both ordinary checkpoints reach the native head, the attributable global
administrator posts to
`/api/v1/admin/projections/{tenant}/source-guard/projects/{project}/conversation-start-setup/publish-first-owner`
with the same expected head, incarnation, complete writer inventory and maintenance
attestations as `qualify`. The operator keeps writers stopped throughout the sequence.
The source reader uses the existing Projects workload for its own domain.

Publication verifies the complete native prefix, stages the conditional setup
batch under a scoped rebuild fence, commits and verifies the selected terminal
receipt. It verifies and reclaims the private manifest while retaining the
immutable retry reference. It preserves the delivery checkpoint. `owner_published` leaves both
`qualified` and `activated` false. Request `qualify` and then `activate` on
the same scope before checking signed freshness. If a response is lost, inspect
the existing receipt first. A retry can only resume the same bound operation.
A changed head, unverified history, conflicting lifecycle or missing receipt
cannot establish current setup. Do not retry through an all-projection rebuild.

The optional third argument `six` runs each affected `CutoverComparison` row
in its own process with fresh infrastructure. Pass one of `complete`, `partial`,
`descriptive-audit`, `no-domain-writes`, `cursor-scope-continuation-expiry`
or `historical-pending-folderless` to select a single case. The runner enables
xUnit theory pre-enumeration and filters by the scenario’s `DW48` trait.
It supplies a random channel credential, local endpoints, backup and snapshot
helpers, and an isolated observation directory. The retained journal receives
the admitted native prefix with original metadata and payload bytes. Ordinary
delivery supplies both projected rows. The partial case links and excludes a
Memory. The pending case stops after creation at sequence 2 and requires
`PollTask` after two signed readbacks. No pending result admits setup.

Use these observations to diagnose the six cases. The full qualification runner
requires the complete native matrix in one execution. Do not combine
individual diagnostic receipts into a qualification packet.

### Diagnostic results and outstanding dependencies

On 2026-12-14 the isolated Debug run reached sequence 4 on both routes.
The signed query returned `Unavailable` before publication and again before
activation. After activation it returned `Complete` and `Fresh` with two matching
signed proofs. It returned `Unavailable` during rebuild. Each query preserved
the digests of both domain stores. Publication preserved the sibling checkpoint,
lifecycle revision, rows and ETags. The runner records these checks in
`owner.json`, with the native result and XML digest alongside it.

The full diagnostic comparison lane passed all 77 native cases with no skips
or errors. Each affected row checked its own selected receipt. The cursor
control produced four matching signed inspections. Each other guarded row
produced two. This run covers the comparison lane only.

The unmodified Platform-selected Debug restore with EventStore
`4d8c6abec1927977c1e99523d84cd9eb820dc2aa` still failed with `NU1903` for
`Microsoft.Bcl.Cryptography` 10.0.2
([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg)).
The diagnostic kept audit enabled. To reproduce **only that diagnostic**,
insert the following after `projects_prepare_source` inside the wrapper above.
This applies a temporary transitive pin to the three affected sibling projects.

```bash
  export CustomAfterMicrosoftCommonTargets="$TMPDIR/diagnostic-security.targets"
  cat > "$CustomAfterMicrosoftCommonTargets" <<'XML'
<Project Condition="'$(MSBuildProjectName)' == 'Hexalith.Conversations.Server'
    Or '$(MSBuildProjectName)' == 'Hexalith.Conversations.EventStoreExtensions'
    Or '$(MSBuildProjectName)' == 'Hexalith.Folders.EventStoreExtensions'">
  <PropertyGroup>
    <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>
  </PropertyGroup>
  <ItemGroup>
    <PackageVersion Remove="Microsoft.Bcl.Cryptography" />
    <PackageVersion Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />
  </ItemGroup>
</Project>
XML
```

The sibling dependency fixes and a compatible released EventStore pin remain
required for exact-source acceptance. Keep DW-48 open. The diagnostic runs supply
no release acceptance and change no cutover mode.

## Recorded repairs and release obligations

Retained Conversation-start reports the exact authorized legacy-source global-position
watermark, distinct from supported ProjectVersion (DW-57). Its journal is not the selected
SDK setup row, so it reports `Stale` under the existing `Fresh`/`Stale` contract when
that journal row has no qualified current proof. Tenant freshness does not upgrade the label.

Supported Conversation-start requires the terminal SDK receipt to bind the authorized setup's
logical content and batch identity to a stable native stream and lifecycle generation. ETags
check that the detail and selection remain unchanged within the request. They are not printed
by the receipt or used as source versions. The existing signed owner query supplies proof,
separately from Tenant, Project, Folder and Conversation authorization. Missing enrollment,
old rows, lag and rebuilds leave setup unavailable.

Ordinary setup delivery remains incremental. The guarded producer requires a compatible
EventStore release, an exact owner registration naming `project-reads` as an independent
sibling, and admission through the guarded catalog. An operator must bootstrap the exact
setup generation with an admitted native replay and terminal receipt at its preserved delivery
checkpoint, then qualify the idle lifecycle and activate the scope with the approved writer
protocol and maintenance fencing. The signed Projects owner query also needs explicit
workload admission for this query and domain. No release, production enrollment, deployment,
reader permission change or cutover-mode change has been performed.

The successor fixture treats absent selected owner proof as a DW-48 dependency.
Its success comparison checks retained `Stale` and signed `Fresh` independently,
then compares the remaining exact payload fields. Persisted journal and SDK
positions, timestamps, authority, nondisclosure, audit and no-write checks remain
part of the native receipts. Historical v3 receipts preserve their original expectations.

DW-59: the retained handler statuses are 200, 400,
safe 404 and retryable 503; Gateway authentication is separate. V1 client method
signatures remain. DW-60: all retryable context authorization outcomes return 503,
independent of reason spelling. DW-66: optional reference omissions preserve
Partial, References component evidence and recovery guidance in the supported
Conversation-start snapshot; the legacy ConversationStartSetup DTO is unchanged.
Previously completed cache, idempotency-key, collection-ownership and Folder-state
repairs are retained.

Context/setup/explain now accept additive `ConversationId` metadata. Legacy refresh
forwards the same explicit Conversation through its compatible client overload and UI
action, rechecks native membership after all owner reads, and sanitizes returned metadata. The existing
Conversation owner read verifies the original actor, native Tenant/Conversation/Project
identity and current membership. Its delegated Projects mode returns bounded native
evidence only; direct authorized owner reads retain their full result. First-response
usability is established by that separate named membership read, never by list/open
Complete or `contextActivation.enabled`. Missing or unavailable native membership yields
no usable Setup: retained reads return 503, and supported reads return Unavailable with
cause `MissingOrStaleRequiredContext` and recovery `RefreshContext` (Story 6.7 review
decision, 2026-11-22). Session/opened-Project fallback remains deferred.

Legacy list/open require `inspectDescriptiveMetadata=true`, the existing inspection
permission and successful durable metadata-only audit. Original generated client methods
and constructors remain callable; additive overloads carry inspection/Conversation input.
New generated IClient overloads have default implementations, so old implementers keep
working for old calls and safely reject unsupported new metadata. This source compatibility
is distinct from unperformed package publication and external consumer adoption.

The retained Folder read adapter explicitly uses the owner's two existing v1 GET
contracts (lifecycle-status and effective-permissions), forwarding the authenticated
bearer with the existing handler. The current Folders generated IClient is sourced
from its explicitly non-routed PD10 v2 candidate and would otherwise call `/api/v2/`
against a v1-only owner. The bounded read adapter consumes the authoritative v1
schemas directly; there is no prefix rewrite, retry after denial, owner edit, generator
fork or writer transport change.

The v3 comparator keeps legacy global Sequence and supported aggregate ProjectVersion
separate and checks each against original event envelopes. Legacy freshness observations
remain source timestamps; supported AsOf is the injected computation clock. There is no
timestamp tolerance. Typed optional nulls and current-empty Setup map only with exact
independent source proof; raw responses, keys, logical records, ETags and positions remain
in the receipt. Finite stale-Tenant, native-binding-unavailable, unsupported File and degraded
advisory outcome pairs require their own authority, nondisclosure and AD-32/coverage proof.
D6 additionally covers only original historical Pending Folder materialization evidence:
legacy 503 versus supported Unavailable/null Setup/PollTask, with current authority,
native membership, quarantine and unchanged history independently asserted.

The authenticated matrix writes diagnostics before requiring every one of its 77 cells
to pass. Its Partial row uses original MemoryLinked and ProjectSetupUpdated exclusion events,
with actual Partial admission, exact omission evaluations and recovery evidence; advisory
rows prove incomplete coverage, including mixed current Folder/unsupported File input.
The comparison fixture delivers injected Conversation owner responses directly so a failure
in one cell cannot open a shared HTTP circuit for a later cell. The executable retains
the SDK resilience defaults. The distributed Aspire lane exercises that live transport.
Physical and logical persisted records, source envelopes, exact positions, ETags and
unexpected SDK writes are checked throughout cursor and rollback sequences. Rich native
Conversation detail with pending isolated advisory metadata is retained as a negative control.
Legacy advisory reads require a server-owned response-purpose marker from the existing owner
read, so an older owner ignoring the additive flag cannot qualify a rich Label as classified
scoring metadata. Native membership remains a separate proof.

The final packet cites both host typed-result/schema reconciliation and generated Client
fingerprint/compatibility tests. The rollback run uses that real packet and actual native XML:
Supported is accepted, a regressed comparison is refused without changing an existing
selection, explicit LegacyRollback executes seven retained reads, and incomplete legacy
security proof selects Unavailable. Prior blocked packets and XML remain unchanged.

DW-63 was open at this checkpoint. Projects/EventStore later accepted the SDK host integration.
[Recorded sign-offs](../_bmad-output/implementation-artifacts/evidence/epic7/dw-63-acceptance-2026-11-27.md#recorded-sign-offs)
The source generator additions require the corresponding EventStore package
release before package-mode adoption; this local source implementation does not
publish packages, change version pins, accept production authority, or retire
runtime projects.

## Historical proposals superseded by the approved amendments

The following historical proposals led to the approved 2026-11-16 amendment record.
Current rules and implementation are described above; this retained discussion is not a passing receipt:

| Current observation | Required comparison | Smallest proposed amendment |
| --- | --- | --- |
| Legacy journal Sequence=101; source event SequenceNumber=2 and GlobalPosition=101; supported ProjectVersion=2 and GlobalPosition=101 | Compare exact global positions and original aggregate sequences independently | Map legacy Sequence only to the same source GlobalPosition; assert supported ProjectVersion against independently captured original SequenceNumber. Never alias 101 to 2. |
| File-only legacy read returns existing 503; supported read returns 200 with result=null, incomplete=true and unsupportedInputKinds=[file] | Preserve honest unavailable/partial semantics without claiming exhaustive NoMatch | Explicitly approve this pair of outcomes as compatible for unsupported coverage; retain/assert every supported coverage field and record both transport statuses. |
| Stale Tenant legacy read returns 503; supported context returns 200 Unavailable with null Setup, or advisory returns empty incomplete 200 | Neither response grants context or suggestions | Explicitly approve the status/envelope difference only when both independent authority and nondisclosure checks pass; preserve exact AD-32 fields. |
| Context/setup/explain accept only ProjectId; native Conversation membership exists but no session/opened-Project proof was found | Bind to the named Conversation or an authoritative opened-session Project | Owner identifies the existing proof and transport, or approves a narrower member-only scope. Advisory metadata cannot substitute. |
| Retained list/open return required name fields without the supported descriptive-inspection audit boundary | Safe Metadata and durable audit before descriptive disclosure | Keep these rollback slices unavailable until the owner authorizes a compatible inspection contract or a withdrawal of the unsafe legacy disclosure. No name difference is normalized away. |

### Native membership only option (historical proposal; implemented by approved D4)

An implementable narrower option is to require a named Conversation whose native
`ConversationDetailsV1.ProjectId` equals the requested Project. A null membership,
a mismatched Project/Tenant, a hidden Conversation, or unavailable/currentness
failure would disclose no context. Session fallback would stay Unavailable.
Neither `ProjectHydration.ProjectId` nor resolution/advisory metadata is admissible
for this check.

The existing transport candidate is the owner-registered `conversation-detail`
Gateway query in
`references/Hexalith.Conversations/src/Hexalith.Conversations.Contracts/Routing/ConversationsCatalogDeclarations.cs`.
It returns `ConversationDetailResult` and delegates to GetConversationQuery through
`GetConversationDomainQueryHandler` and ConversationQueryHandler.GetAsync. The
public owner DTO is GetConversationQuery(SchemaVersion, TenantId,
CallerPrincipalId, CorrelationId, ConversationId); only the native Details.ProjectId
would be consumed. The SDK wire request is the existing internal
`GetConversationPayload(ConversationId)` (or the envelope EntityId/AggregateId),
not the public GetConversationQuery record itself. The adapter currently forwards
QueryEnvelope.UserId to CallerPrincipalId, and its catalog declaration does not
require delegated context. Thus the route cannot be presumed to carry the needed
original actor safely merely because it exists. This route is currently classified
internal/UI-only, while the other owner metadata routes explicitly permit scoring
only. Owner approval must
enroll the detail route for this original-actor-bound Projects use and verify the
existing authenticated transport; a Projects service identity must never replace
the original actor. No permission or first-response grant is inferred from the
membership check.

If approved, append an optional ConversationId to the three supported Contracts
queries while explicitly preserving their existing one-string constructors and
Deconstruct signatures. Use the existing delegated owner-query platform seam,
recheck the same Tenant/Conversation/native Project membership before disclosure,
and retain the independent Project, Folder, Setup and Tenant admission checks.
Existing unbound callers, including the current Web inspector, would receive
Unavailable until they provide a named Conversation. V1 REST/client methods would
retain their signatures; they cannot acquire a required new Conversation argument
silently. An additive REST query parameter and generated overloads preserving the
old signatures, or continued unavailability of unbound legacy context reads, is a
separate explicit compatibility choice. This option narrows the approved session
fallback behavior and therefore requires the user's approval before code changes.

For list/open, the exact constraint is OpenAPI `Project` and `ProjectListItem`:
`name` is required with minLength 1 and is classified tenant_sensitive. The v1
client's corresponding Name properties use JsonProperty Required.DisallowNull.
Omitting/nulling the field conflicts with that contract; empty or fabricated names
would violate or falsify it. The existing supported InspectDescriptiveMetadata
and ProjectReadAudit policy can be reused after an owner-approved additive legacy
inspection contract, with preserved old overloads, or the unsafe legacy slices can
remain unavailable for rollback. This proposal does not normalize that disclosure.

Authoritative investigation source files (read only):

- `references/Hexalith.Conversations/src/Hexalith.Conversations.Contracts/Queries/{GetConversationQuery,GetConversationPayload,ConversationDetailsV1,ConversationResolutionMetadataV1}.cs`
- `references/Hexalith.Conversations/src/Hexalith.Conversations.Contracts/Routing/ConversationsCatalogDeclarations.cs`
- `references/Hexalith.Conversations/src/Hexalith.Conversations.Server/Queries/{ConversationDomainQueryHandler,ConversationQueryHandler}.cs`

The smallest binding decision is whether the owner approves this native-membership-only
use, including original-actor enforcement on its existing transport, with unbound
callers unavailable; otherwise the owner must name an existing session/opened-Project
proof contract and transport. No upstream source is changed by this proposal.

## Historical v3 review verification

The pass-2 source recorded 2,909 full-suite passes, 77 authenticated comparison cells and seven configured rollback reads under v3. Its receipts are in `evidence/epic6/6.7/review-pass2-fixes`. See the selection and rollback instructions above for the active v4 requirements. Valid-empty collection results are separate from genuine missing resources, unavailable evidence and denials. Storage evidence distinguishes the physical legacy journal container from logical aggregate keys, and each transport retains its own cursor proof.

Legacy list refuses retryable or stale row evidence and rechecks final authority. Legacy quarantine matches supported inspection, and diagnostics reload safely when the named Conversation changes. Pre-registering a configured generated Folders client retains the v1 read transport; explicit custom directory overrides remain effective. Successful stale v1 lifecycle/permission responses cannot advertise Included Folder evidence or its label.

The startup revision and contract values are deployment declarations, verified against source qualification receipts here. Intrinsic binding to running application/dependency fingerprints remains a production release obligation, alongside the deferred owner/RTI admission and existing retained attachment-link race. This source acceptance does not qualify a deployed topology or advance readiness/AD-25 gates.

The final review also rechecks fresh, unchanged Project/Tenant/EventStore evidence after inspection audit, Folder reads and native membership. Retained delegated ChatBot list/open share the supported current Folder boundary. Folder v1 metadata responses are capped at 16 KiB. The cursor proof enumerates three pages, advances the clock, retains the original expiry and rejects replay under four independently authorized changed identities. Additional ChatBot stale/unavailable transport outcomes are retained as safety controls and explicitly do not add an approved D2 normalization pair. Retained context, Conversation-start, explain and refresh reads likewise re-read Project/Tenant/EventStore authority after their last owner await and before disclosure (Story 6.7 review pass 3).
