# Projects domain declaration

`hexalith.module-manifest.v2.json` declares the existing Projects executable domain server. It is a normal owner declaration using the supported v2 schema, independent of Story 6.4 verification. The root `projects` module identity lets public Builds `prepare-build` generate a mapping containing `Hexalith.Projects` and its declared direct references. Builds owns the generated mapping and imports.

## Route catalog authority

[ProjectsRuntimeCatalogDeclarations](../src/Hexalith.Projects.Contracts/Routing/ProjectsRuntimeCatalogDeclarations.cs) in the compiled Projects Contracts assembly is the only inventory for typed runtime operation admission. It supplies command, query and projection declarations, typed schemas and receiver methods. The manifest binds the executable's composition identity (`projects` module, `domain` server, `projects` Dapr app and `projects-domain` interface) and the finite transport grants for EventStore. Its callback entries describe transport, not individual typed operations. Many typed operations share one SDK receiver, and auxiliary grants such as replay, reconcile and rebuild do not add typed operations.

[ProjectsRuntimeCatalogTests](../tests/Hexalith.Projects.Server.Tests/ProjectsRuntimeCatalogTests.cs) verifies the agreement in three directions.

- `CompiledOwnerMatchesActualProcessorQueriesAndProjectionReceivers` checks the compiled declarations against installed handlers and SDK endpoints.
- `CompiledCatalogReceiversMatchManifestComposition` checks the module, domain and receiver identities against the compiled declarations and SDK targets. Every typed receiver must have an exact POST grant from EventStore on the bound interface.
- `ManifestGrantsMatchTheRestrictedSdkReceiver` checks the exact admitted SDK grant set, including auxiliary callbacks. [OrdinaryRunModeCompositionTests](../tests/Hexalith.Projects.Integration.Tests/OrdinaryRunModeCompositionTests.cs) also checks composition grants against the manifest.

For future replacement or retirement of the Projects-owned development catalog and composition, [AD-25](../_bmad-output/planning-artifacts/architecture/architecture-projects-2026-07-15/ARCHITECTURE-SPINE.md#ad-25--adopted-local-execution-uses-a-platform-development-composition-runner) governs the proof. [DW-63](../_bmad-output/implementation-artifacts/spec-dw-63-migrate-projects-server-to-eventstore-sdk-host.md) remains the historical SDK host qualification record. It does not replace AD-25's retirement gates.

## Contract provenance

- `src/Hexalith.Projects.Server/Program.cs` starts the executable with the EventStore domain-service SDK. Projects registers its existing keyed processor, aggregate replay, full-replay projection, named projections and queries before SDK discovery.
- `ProjectsServerModule.DomainName` is `projects`; runtime registration defaults the projection app identity and workload audience to `projects`, and the allowed workload caller to `eventstore`.
- The SDK maps `POST /process`, `/replay-state`, `/query`, `/project`, `/project/v2`, `/project/v2/reconcile`, `/project/rebuild/v1`, `/project/rebuild/part/v1` and `/admin/operational-index-metadata`. The declaration grants EventStore these exact callbacks. Each requires its workload policy, app-channel token, and a peer binding to the admitted catalog. Additional SDK projection protocols carry no invocation grant in this declaration.
- The SDK maps `/health`, `/alive` and `/ready`. Catalog readiness requires the committed authority.
- `src/Hexalith.Projects.Infrastructure/ProjectsStateStoreOptions.cs` binds `Projects:StateStore:StateStoreName`. The shared state component uses conservative `authoritative-restore` classification, matching the shared EventStore state capability. Projects projection rows being derived does not make that shared component disposable or establish an implemented restore hook.
- Dependencies follow existing EventStore, Tenants, Parties, Conversations, Folders and Memories contract/client/runtime references and registration. `ProjectsDomainProcessor` delegates grant/revoke bootstrap to `ProjectOwnerBootstrapVerifier`, which requires the Parties authority query through EventStore. This declaration does not invent missing dependency declarations.

`runtime.extensions` is empty because this executable does not declare an extension package. `Hexalith.Projects.Server.csproj` has `IsPackable=false`; it is not represented as a released package. Resource requests/limits, pub/sub subscriptions, workers, lifecycle hooks and external-provider bindings are not invented.

The retained `/api/v1/projects` routes use the SDK's explicit human bearer policy and keep their tenant, resource and action checks. The internal `/query` receiver keeps handler-side authorization and uses the Projects response policy for its existing 400 and 404 outcomes.

## Public preparation

With the qualified Builds CLI available, run from the Projects repository root, choosing a fresh output directory:

```text
hexalith-module prepare-build --manifest module/hexalith.module-manifest.v2.json --mode source --workspace <fresh-absolute-directory> --output json
```

Use every emitted `buildPreparation.environment` value unchanged for local Debug builds. Never reuse Conversations' mapping for Projects or edit emitted imports. Source preparation can warn about Platform identity/release or catalog mismatches; it cannot qualify package mode.

## Ordinary local catalog

Set `Projects:DevelopmentRouteCatalog` in AppHost user secrets. Supply the owner-held `CustodyDirectory`, `AuthorityComponentName`, `AuthorityStateKey`, `ActiveDigestKeyGeneration`, `DigestKeys` and `SecretMapGeneration` for the selected Redis backend. A newly provisioned digest ring is appropriate only for a new isolated business backend. The EventStore [development route catalog reference](../references/Hexalith.EventStore/docs/reference/development-route-catalog.md) describes how to provision and retain this custody. The ordinary AppHost admits the compiled Projects and Tenants declarations through the SDK and uses the Platform's local Dapr mTLS control plane to bind peer identities in both Debug source and Release package mode. In Release it reads the declaration and adapter assemblies beside the exact prebuilt owners selected during the AppHost build. It refuses to use missing outputs or replace a selected owner with a same-name package. See the [scheduled package-mode handoff](../docs/runbooks/projects-topology.md#scheduled-package-mode-e2e) for the disposable CI test setup.

Supply `Projects:DevelopmentRouteCatalog:Workload` settings `Authority`, `Issuer` and `TokenEndpoint` for the bound workload issuer, and its client credentials `GatewayClientId`, `GatewayClientSecret`, `ProjectsClientId`, `ProjectsClientSecret`, `TenantsClientId` and `TenantsClientSecret`. Supply `HumanAuthorityReceiptSigningKey` in the same section for the EventStore gateway, which signs human command receipts at admission. The Projects receiver does not use this key, and the deployment manifest does not declare it for Projects. The workload issuer grants EventStore the exact operation and audience required by each callback and signs the authenticated originating caller binding for Projects queries. It grants Projects `eventstore:stream-read` and `eventstore:owner-authority-query`, and Tenants `eventstore:stream-read`, for the `eventstore` audience. The AppHost generates run-scoped owner proof keys for Projects and Tenants. EventStore trusts their public keys for the `projects` domain and for the `tenants` and `global-administrators` domains respectively, and admits both as internal callers. Keycloak supplies the separate local human bearer contract. The private read and isolated live profiles continue to use their own custody and issuer.

### Disposable ordinary Debug qualification

Build the Platform Keycloak provider with `mvn -B -ntp package` in
`references/Hexalith.Platform/infrastructure/keycloak-workload-binding`. Install
the locked Playwright dependencies with `CI=1 npm ci --ignore-scripts` in `tests/e2e`.
The launcher runs a Playwright focus check even for `--ordinary-only`. From the
Projects root, launch the runner as the direct child of Platform's
[run-owned enrollment launcher](../references/Hexalith.Platform/docs/security/workload-binding-enrollment.md#disposable-run-owned-enrollment).
Choose a new evidence directory outside the temporary workspace.

```bash
run-with-temp python3 -B references/Hexalith.Platform/infrastructure/keycloak-workload-binding/run_owned.py \
  --owner disposable-projects-acceptance --lifetime-seconds 1200 -- \
  python3 -B tools/qualification/run_live_project_fixtures.py --ordinary-only \
  --evidence '<new-absolute-evidence-directory>'
```

If the Aspire dashboard container tunnel times out, add
`env ASPIRE_ENABLE_CONTAINER_TUNNEL=false` immediately after `run-with-temp` for
that invocation. The native checks and cleanup still run against the owned topology.
[Aspire container networking](https://aspire.dev/fundamentals/container-networking/#disable-the-container-tunnel)

The runner builds Debug sources and verifies a single-use lease for EventStore,
Projects, and Tenants over HTTPS with process-scoped trust. It creates a fresh
Redis backend and private catalog custody for the ordinary phase. The ordinary
local Keycloak realm supplies its scoped human account and Tenants bootstrap.
The native probe records the SDK's shared committed generation and persisted
command history. It dispatches that history through the enrolled named
projection callback and compares the resulting projection with the Project
query. It also checks that credential refusals leave persisted state unchanged.
The runner reports cleanup and verifies preservation of preexisting processes
and containers. Omit `--ordinary-only` to run the compatibility matrix first
and choose a lease long enough for both phases.

Use the owner-held configuration above for shared or persistent installations.
Projects workers continue to receive tenant and project events through the
ordinary pub/sub configuration. DW-93 tracks their workload enrollment scope.
DW-97 tracks reconcile and staged rebuild qualification.

## Story 7.1 native suite and Platform bindings

`module/hexalith.module-manifest.v2.json` declares the unique Story 7.1 native suite `durable-story-7-1` (`executor: mtp`, `entry: tests/Hexalith.Projects.Platform.IntegrationTests/Hexalith.Projects.Platform.IntegrationTests.csproj`, `reportFormat: trx`, `mode: source`). The suite consumes `HEXALITH_TEST_ENVIRONMENT_PATH` through `Hexalith.EventStore.Testing.Integration.AspireTopologyFixtureBase` (failing closed if the handoff is absent or invalid) and emits a real TRX report through Microsoft.Testing.Platform (`--report-xunit-trx`).

Platform composition for Story 7.1 matching G-6 requires these exact bindings:

- **`projects/domain` executable** — composed from `src/Hexalith.Projects.Server/Hexalith.Projects.Server.csproj` with server id `domain`, `appId: projects`, `resourceId: projects`, readiness probe `/ready`, and the declared EventStore callback grants.
- **Folders `2.3.2`** — admitted at the exact P1R / Builds catalog version (`HexalithFoldersVersion=2.3.2`) for Projects dependency composition and Folder provisioning bindings.
- **Scoped workload identity** — dedicated `Authentication:WorkloadJwtBearer` receiver validation, outbound `Authentication:WorkloadIssuer` client credentials/token-endpoint configuration (`Authentication:WorkloadIssuer:ClientSecret`), `Authentication:BoundStreamRead:PrivateKey` with EventStore public-key trust for authoritative stream and owner-authority reads, Dapr sidecar channel `APP_API_TOKEN`, and peer bindings restricting callbacks to `eventstore`.
- **`statestore`** — named Dapr state-store component required by `ProjectReadModelKeys.StoreName` for named Project reads (in addition to `Projects:StateStore:StateStoreName`).
- **`projects-conversation-start-setup`** — named Dapr state-store component required by `ConversationStartSetupProjectionHandler.StoreName` for Conversation-start projections.

## Remaining runtime prerequisites

Starting a composed runtime additionally requires an owner-supported binding for the actual Projects executable (`projects/domain`), dependency declarations including Folders, and scoped authentication configuration. The current owner executable consumes `Authentication:JwtBearer` (Authority, Issuer, Audience and RequireHttpsMetadata), workload receiver settings, the `Authentication:WorkloadJwtBearer` JWT contract, and outbound `Authentication:WorkloadIssuer` client credentials/token-endpoint settings (authority discovery comes from the workload JWT contract). The sidecar channel consumes `APP_API_TOKEN`; outbound issuer credentials use `Authentication:WorkloadIssuer:ClientSecret`. `ProjectChatBotAuthorityGateway` also requires `Authentication:BoundStreamRead:PrivateKey` for authoritative stream and owner-authority proofs, with its public trust enrolled by EventStore. The declaration records these logical secret names without values and supplies no credentials or fabricated extension package. Identity egress records bearer and workload OIDC metadata/JWKS and the explicit or discovered workload token endpoint as symbolic destinations; deployment must resolve them. Only when the entire `Authentication:WorkloadJwtBearer` section is absent does the SDK select `Authentication:JwtBearer`. A missing Authority value within a present dedicated workload section does not trigger fallback.

The configurable `Projects:StateStore:StateStoreName` binding does not cover every registered projection. `ProjectReadModelKeys.StoreName` fixes named Project reads to `statestore`; `ConversationStartSetupProjectionHandler.StoreName` fixes Conversation-start projections to `projects-conversation-start-setup`. Full runtime enrollment must supply both named components through an owner-supported binding. Changing the Projects option does not redirect them. The current v2 Dapr declaration requires a real configuration key; no key is invented for these fixed names. This remains a runtime prerequisite rather than a claim of complete runtime enrollment.

Gateway/store/runtime proof also needs authenticated EventStore and owner services, Dapr sidecars, enrolled authority grants, current tenant/resource evidence, and measured store end-state. Empty lifecycle hooks/recovery inventory do not establish recovery readiness. Source tests of this candidate are not a qualified release, deployed acceptance or Story completion.
