- source_plan: `/home/administrator/projects/hexalith/projects/_bmad-output/initiative-projects/plan-seven-deferred-work-items.md`
  summary: Update upstream `Hexalith.EventStore.DomainService` so `DomainProjectionDispatcher.RebuildAsync` (`/project/rebuild/v1`) resolves multi-part transport payloads uploaded via `/project/rebuild/part/v1`, then expand `RestrictedRebuildAndReconcileHttpTests` to drive end-to-end transport-part consumption on `/project/rebuild/v1`.
  evidence: Verified in `references/Hexalith.EventStore.PackageMode/src/Hexalith.EventStore.DomainService/DomainProjectionDispatcher.cs:207-220, 583-597, 1082-1091` and `EventStoreDomainServiceExtensions.cs:546, 693-736` that `RebuildAsync` never calls `DomainProjectionRebuildTransport.ResolveAsync` and rejects `Events.Length == 0` with HTTP 400 (`malformed-outcome`); only ungranted staged rebuild endpoints (`/project/rebuild/stage/v1` et al., pinned ungranted in `ProjectsRuntimeCatalogTests.cs:280-292`) call `ResolveAsync`.
- source_plan: `/home/administrator/projects/hexalith/projects/_bmad-output/initiative-projects/plan-fix-render-skill-hardening.md`
  summary: Review the boundary for BMAD configuration discovery when `_bmad` is linked.
  evidence: Configuration and setup discovery can read through `_bmad` before the separate snapshot publication guard rejects the link. This predates the restoration.
- source_plan: `/home/administrator/projects/hexalith/projects/_bmad-output/initiative-projects/plan-fix-render-skill-hardening.md`
  summary: Define snapshot integrity guarantees for readers when the render tree can still be modified.
  evidence: The historical post-hash verifier revisits each identity. A tree can change after a member was checked, although CLI stdout uses the rendered workflow in memory.
- source_plan: `/home/administrator/projects/hexalith/projects/_bmad-output/initiative-projects/plan-fix-render-skill-hardening.md`
  summary: Review ownership guarantees for staging directories before descriptor-based cleanup.
  evidence: The historical cleanup confines traversal to held descriptors, but the initial open and nested entry checks do not establish prior ownership of all directories they accept.
