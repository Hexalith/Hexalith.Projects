---
title: "Projects JWT compatibility with EventStore 8.0.0"
ticket: ""
source: "_bmad-output/initiative-projects/eventstore-8-consumption-result.md"
status: built
interactive: true
review: "medium"
baseline_revision: "d9b96d0653338b6397c80a24be7492ef876bad7b"
---

# Projects JWT compatibility on 2026-12-27

This standalone result supplements the [original consumption record](eventstore-8-consumption-result.md).
It covers local server compatibility on `main`. Epic 7 remains **NOT_READY**.
No ticket, production authority, deployment route, dependency selection or governed run changed.

## Diagnosis

Before the fix, `dotnet "$dll" -method Hexalith.Projects.Server.Tests.Queries.SupportedProjectAuthorityHttpTests.RealBrokerAndBothRs256ReceiversAuthorizeListOpenAndContinuationWithoutDomainWrites` exited 1 at Projects startup.
A minimal host with the SDK inventory reproduced the same exception, `JWT scheme 'Bearer' does not match the shared validation contract.`
Projects built its own validation parameters and callback. EventStore's
[configuration fingerprint](../../references/Hexalith.EventStore/src/Hexalith.EventStore.ServiceDefaults/Authentication/JwtBearerAuthenticationContract.Profiles.cs#L107)
requires the shared binding, exact validation parameters and registered human claims callback.

[Projects registration](../../src/Hexalith.Projects.Server/Authentication/ProjectsAuthenticationServiceCollectionExtensions.cs#L53)
now uses the shared configurator and inventory. The [Projects token handler](../../src/Hexalith.Projects.Server/Authentication/ProjectsJsonWebTokenHandler.cs#L21)
first checks the result of [IdentityModel validation](https://learn.microsoft.com/en-us/dotnet/api/microsoft.identitymodel.jsonwebtokens.jsonwebtokenhandler.validatetokenasync).
It can only reject additional credentials or mark tenant evidence unusable before EventStore normalizes the identity.
No EventStore extension or upstream code change is required.

## Verification & AC Proof

| Requirement | Implementation | Executed check | Observed result |
| --- | --- | --- | --- |
| Startup and readiness | [Inventory tests](../../tests/Hexalith.Projects.Server.Tests/Authentication/ProjectsAuthenticationContractTests.cs#L281) | Start a production-mode host, check readiness and change the callback. Separately change the handler list, callback or lifetime validation before startup. | Healthy baseline, unhealthy after drift, all three startup changes refused. |
| Identity and token validation | [Authentication tests](../../tests/Hexalith.Projects.Server.Tests/Authentication/ProjectsAuthenticationContractTests.cs) | `ProjectsAuthenticationContractTests` | 153/153 Debug and 153/153 Release. Includes issuer, discovery drift, exact audience, signature, expiration, subject, alias, tenant, permissions, original actor, delegation and forwarding. |
| Signed two-hop authority | [Authority tests](../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectAuthorityHttpTests.cs#L22) | `SupportedProjectAuthorityHttpTests` | 44/44, including the original reproduction, signed envelope rejection, grant revocation and unchanged domain bytes and ETags. |
| Supported reads | [Read tests](../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectReadTests.cs#L22) | `SupportedProjectReadTests` | 99/99. The additional `SupportedProjectReadHttpTests` and `ProjectsClaimsTransformationTests` run passed 106/106 combined. |
| Gateway | [Gateway tests](../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.cs#L68) | `SupportedProjectGatewayHttpTests` with the native comparison fixture | 96 passed, 0 failed, 8 skipped (104 total), exit 0. All six native comparisons passed. |
| Full server | [Server.Tests](../../tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj) | Unfiltered Debug assembly with isolated endpoints and native comparisons | 2,111 passed, 0 failed, 8 skipped (2,119 total), 0 errors, exit 0. XML counts confirmed the four class results above. |
| Package compatibility | [CI solution](../../Hexalith.Projects.CI.slnx) | `CI=true dotnet build Hexalith.Projects.CI.slnx -c Release -m:1 --artifacts-path "$TMPDIR/release"` | Exit 0, zero warnings and errors. The test dependency manifest selected all eight EventStore assemblies from 8.0.0 packages. |

The initial gateway class run with the ordinary isolated sidecar passed 90, failed six conversation-start comparisons and skipped eight.
Those six require the repository's native owner fixture. The [native runner](../../tools/qualification/run_dw48_owner.sh)
started private placement, scheduler, Dapr 1.19.2 and Redis per case. The eighth skip, `NativeFirstSetupOwner`, passed separately under that runner.
The seven [rollback drills](../../tests/Hexalith.Projects.Server.Tests/Queries/SupportedProjectGatewayHttpTests.RollbackProof.cs#L31)
remain **NOT VERIFIED**. They require a candidate-bound packet and an observation from a separately started Web process.

## Reproduction coordinates

- Used `run-with-temp`, .NET SDK 11.0.101, Builds CLI 6.24.5 in source mode, and unchanged Builds `4abb324547789db4f304f0a56fda67b3f90f1866`. Both EventStore pins remain `2ecaf16cdea445be8310d0a1666528f8ddfd50a5`.
- Used a loopback-only Dapr 1.19.3 sidecar with disposable Redis 7.4.12 Alpine and separate databases for `statestore` and `projects-conversation-start-setup`. Set `STORY61_DAPR_HTTP_ENDPOINT` and `STORY61_DAPR_GRPC_ENDPOINT` to the owned endpoints. The tests use synthetic credentials and loopback service discovery. The isolated sidecar and Redis container were removed after the run.
- Built `dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Debug -m:4 --artifacts-path "$TMPDIR/out"` with the prepared source mapping. Used `dotnet "$dll" -class "<fully qualified class>"` and `dotnet "$dll" -result-xml "$TMPDIR/allserver.xml"`. For native comparisons set `DW48_MATRIX_ROOT` to the repository root and `PROJECTS_CUTOVER_OBSERVATIONS` to a new scratch directory. Ran `bash tools/qualification/run_dw48_owner.sh "$TMPDIR/nativeverified" "$dll"` for the separate owner case.
- Final Server.Tests SHA-256 values were `94be57ea422ded03bf929e3504c6b29b293448c76ed339ea9edc0170ee683357` in Debug and `e30cbda89d316ad4d8644e920064010fb97772cf82698a60062111dfa6deb26d` in Release.

## Review

Independent medium review covered registration, identity handling, callers, fixtures and the shared contract. A new signed HTTP test reproduced acceptance of repeated permission members before the fix. Projects now rejects multiple permission members across both spellings. The three conflict cases passed. Tests also cover tenant conflicts before normalization.

The [authority fixture](../../tests/Hexalith.Projects.Server.Tests/Queries/ProjectReadAuthorityFixture.cs) now disallows redirects on invocation, binds the exact Folders query to its domain and asserts EventStore's public error details. Receiver tenant mismatch returns 403 before catalog lookup. The gateway maps it to the same safe 404 as a missing resource. The test still checks the signed digest and persisted state.

## Remaining checks and approvals

- Projects and Identity/Security owners must verify provider compatibility with the [identity contract](../../docs/runbooks/projects-production-identity-contract.md) before rollout. Human OIDC requires asymmetric signing even in Development. Verify `global_admin` is a JSON boolean. The [local Keycloak realm](../../src/Hexalith.Projects.AppHost/KeycloakRealms/hexalith-realm.json#L721), [distributed fixture](../../tests/Hexalith.Projects.Integration.Tests/SupportedProjectReadDistributedFixture.cs#L129) and [package fixture](../../tests/Hexalith.Projects.Integration.Tests/PackageReadFixture.cs#L176) still specify strings. No live provider or downstream deployment acceptance was tested. The Solution Architect retains contract and rollback approval.
- `KeycloakPersistent=false aspire run --apphost "$apphost" --isolated --non-interactive --detach` exited 2 at `references/Hexalith.FrontComposer/Directory.Build.targets:92` because FrontComposer has no EventStore 8.0.0 qualification. `aspire describe --apphost "$apphost" --non-interactive` found no running AppHost.
- FrontComposer qualification, Folders and Conversations live authorization, Platform and Builds reconciliation (HXW011 and HXW009), fresh G-6 and explicit owner approval for governed 7.2 then 7.13 remain open. The [AD-12 boundary](../../docs/adr/durable-task-commit-boundary.md) is unchanged.
