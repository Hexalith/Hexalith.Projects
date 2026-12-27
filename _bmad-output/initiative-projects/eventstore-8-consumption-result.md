---
title: "EventStore 8 consumption for isolated Setup and Archive"
ticket: ""
source: "_bmad-output/implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md"
status: blocked
blocked_reason: "Isolated workflows pass. Projects host startup and governed owner evidence remain open."
interactive: true
review: "medium"
baseline_revision: "540290e7e94a7d89015f8f87bca72fb34b0b9533"
---

# EventStore 8 consumption on 2026-12-27

**Isolated dependency checks passed. Hold deployment and governed enrollment.** This result supplements the [qualification handoff](../implementation-artifacts/evidence/epic7/7.2-governed-qualification-preflight.md#current-qualification-handoff). It changes no story decision, production authority, shipped route or G-6 selection.

## Verification & AC Proof

| ID | Implementation | Executed test or command | Observed result |
| --- | --- | --- | --- |
| Containing release | [EventStore v8.0.0](https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v8.0.0) | Compare tag, publication record, NuGet repository commits and hashes of all payload entries excluding the NuGet signature | 14/14 archives matched `2ecaf16cdea445be8310d0a1666528f8ddfd50a5`. The tag points directly at the change. |
| Source and PackageMode | Both root EventStore gitlinks | Compare the release to the Projects index and Platform `5981ffab` source | Both Projects links previously selected `062e2d88`, three commits beyond the release. Both now select the exact release, matching Platform source and excluding the later admin audit work. |
| Catalog | [Builds 4abb3245](https://github.com/Hexalith/Hexalith.Builds/commit/4abb324547789db4f304f0a56fda67b3f90f1866), catalog revision `91e31e2b` | Central version, audit and authoritative catalog validators, family tests and Release solution build | 13 EventStore entries moved from 7.7.0 to 8.0.0. Audit passed for 339 packages across 159 families. Family tests passed 5/5. No local version override. |
| Release dependencies | [Release manifest](../../tools/release-packages.json) and [cohort check](../../tests/tools/test_release_package_tools.py#L733) | `CI=true dotnet build Hexalith.Projects.CI.slnx -c Release -m:1`, `pwsh ./tests/tools/run-package-dependency-gate.ps1`, `python3 -B -m unittest tests/tools/test_release_package_tools.py` | Zero warnings and errors, six package consumers passed, 49/49 tests passed. Workflow and authority index checks passed. |
| Setup | [Two-replica tests](../../tests/Hexalith.Projects.Integration.Tests/Story72/Story72SetupTwoReplicaTests.cs) | `Story72SetupTwoReplicaTests` and `Story72SetupPolicyTests` | 33/33 on mapped source and 33/33 on published packages. Policy 18/18. |
| Archive | [Two-replica tests](../../tests/Hexalith.Projects.Integration.Tests/Story713/Story713ArchiveTwoReplicaTests.cs) | `Story713ArchiveTwoReplicaTests`, `Story713ArchiveDomainAndProjectionTests`, `ProjectReadQueryExecutorArchiveConfirmationTests` | 13/13 on mapped source and 13/13 on published packages. Domain 7/7, confirmation 27/27. |
| Request pipeline | [Authentication tests](../../tests/Hexalith.Projects.Server.Tests/Authentication/ProjectsAuthenticationContractTests.cs) | `ProjectsAuthenticationContractTests` and `FolderFixtureRequiresCommittedGenerationBeforeOwnerDispatch` | 139/139 and 1/1 after adopting EventStore dispatch in the test hosts and removing a redundant Folders key replacement. |

The test runs used disposable workspaces, .NET SDK 11.0.101, two Dapr 1.19.3 sidecars and Redis 7.4 Alpine with injected authority. A temporary project compiled the existing Story72 and Story713 files and their shared Docker fixture without the UI host. Builds CLI 6.24.5 prepared the Debug source mapping. A separate Release probe enabled the existing source-guarded test code and friend access only in scratch. Seven EventStore assemblies resolved from source in Debug and from 8.0.0 packages in Release. All seven package DLLs matched the publication hashes. The ordinary Release build excludes these workflows. No fixture containers or networks remained.

## Remaining checks and approvals

- **Projects and EventStore identity owners** must reconcile the [custom Bearer registration](../../src/Hexalith.Projects.Server/Authentication/ProjectsAuthenticationServiceCollectionExtensions.cs#L53) with EventStore's shared JWT contract while preserving Projects identity checks. With owned Dapr endpoints, the Debug server assembly run via `dotnet <assembly> -class <class>` failed at startup with `JWT scheme 'Bearer' does not match the shared validation contract.` The inventory is already present in 7.7.0 and the previous source pin. `SupportedProjectAuthorityHttpTests` failed 44/44, `SupportedProjectReadTests` passed 96 and failed 3, and `SupportedProjectGatewayHttpTests` passed 10, failed 86 and skipped 8 native-sidecar or rollback cases. Production authentication was left intact.
- **FrontComposer** must qualify 8.0.0. `dotnet build tests/Hexalith.Projects.Integration.Tests/Hexalith.Projects.Integration.Tests.csproj -c Debug -m:4` stopped at its `Directory.Build.targets:92`. The same guard rejected the prior catalog's 7.7.0. The independent shared renderer check `python3 -B -m unittest tests/tools/test_render_skill.py -v` also remains red (32 tests, 26 failures and 20 errors including subtests).
- **Folders** at `cda8b6ce` must prove current original-actor `manage_folder_access` on the same-Tenant incumbent Folder bound to the Project version. The verified task query exists. The shared `Administer` level alone does not establish that action. Exercise revocation, scope mismatch and outage.
- **Conversations** at `b09838c0` must support restartable delegation per distinct named Conversation. Prove `NativeMembershipOnly`, both freshness checks, exact Tenant, Conversation and native Project IDs, and ordinal `Open`. Cover move, unlink, closure, stale data and revoked access. [AD-12](../../docs/adr/durable-task-commit-boundary.md) supersedes the cross-owner compare proposal. Recheck Tenant and applicable owner authority at admission and just before commit. Only `Allowed` proceeds.
- **Platform and Builds** must reconcile the untagged Platform pin and its Builds `0818c1c0` with the selected catalog (HXW011 and HXW009). Update the runner handoff for the delivered primitives and completion read. Approve retained storage, clock/skew, lease, deadline, retry, size and retention limits. Prove durable discovery, two independent worker identities with step grants, retained restart, takeover, stale-worker rejection and lost-reply recovery without a second append. Verify `IDurableTaskStepFenceVerifier` if using AggregateActor.
- **Projects and qualification owners** must authorize separate Setup and Archive G-4 suites and fresh exact-source G-6 evidence, including gitlinks, material files, catalogs, binaries, runtime and provider. Follow the [successor approval roles](../../tools/qualification/selections/README.md) for P1R and execution decisions. Prior 7.1 approvals do not transfer. No governed run or enrollment occurred. Story 7.17 retains writer cutover.

## Review

Independent medium review covered the Builds update and Projects consumers. The review checked the EventStore dispatch migration and the Folders fixture fix. The open host and enrollment issues above prevent a production qualification claim.
