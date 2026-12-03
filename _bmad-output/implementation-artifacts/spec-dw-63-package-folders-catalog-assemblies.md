---
title: 'Verify the actual-owner package AppHost enrolls Folders catalog assemblies'
type: 'chore'
created: '2026-12-03'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Exercise the actual-owner package AppHost composition and verify that it enrolls the published Folders Contracts and a separate Folders adapter assembly. Given the selected Folders Release outputs, when the AppHost composes its offline package catalog, then the Folders declarations in the generated catalog match `CompiledRouteCatalogDeclarations.Read` on the selected Contracts and the gateway has the matching adapter assembly binding. Do not start a live topology or change the shared source/package fixture enrollment.

</frozen-after-approval>

## Implementation Notes

- The model test runs the real `actual-owner` package AppHost entry point. It checks the gateway's Folders owner/adapters slot points to the selected Release Contracts and EventStoreExtensions assemblies, checks the adapter attribute, and matches all Folders declaration digests against the emitted canonical catalog. It then resolves every exact declaration through the SDK snapshot and requires the actual Folders App ID and the expected command, query, legacy projection, or named projection receiver method. The Folders Server remains the executable and load-context anchor.
- Review follow-up: `PrepareOfflineActualOwnerModelAsync` supplies private trust and config through the same fixture validation. Only this test uses inert loopback coordinates for the issuer and backend model. It starts neither a listener nor a container, and runtime fixture preparation is unchanged.
- Package-mode verification used the temporary `-p:HexalithEventStoreVersion=5.8.0` override because the repository’s pinned 5.6.0 cannot restore Folders 2.4.0. `CI=true dotnet build tests/Hexalith.Projects.Integration.Tests/Hexalith.Projects.Integration.Tests.csproj -c Release -m:1 --disable-build-servers --nologo -p:HexalithEventStoreVersion=5.8.0` passed without warnings or errors with disposable build outputs. The exact test passed individually and both native classes passed 13/13 with zero skips. The disposable layout preserved the Projects solution marker and mapped the newly built adapter to its required conventional Release path.
