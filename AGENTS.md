# AI Assistant Instructions

This is a location-independent baseline. Its normalized text is intentionally
shared by Codex, Claude, and GitHub Copilot entry points in the superproject
and its root-declared submodules. It contains shared safeguards only; repository
documentation and configuration remain authoritative for repository-specific
rules.

## Required Hexalith LLM Baseline

Before working in a Hexalith repository, locate, read, and follow
`hexalith-llm-instructions.md`.

- If the current repository contains that file at its root, read that copy.
- Otherwise, use `git rev-parse --show-superproject-working-tree` to locate an
  enclosing superproject. When it returns no path, use the current repository
  root as the workspace. Then read
  `<workspace>/references/Hexalith.AI.Tools/hexalith-llm-instructions.md`.
- Before using that workspace copy, confirm its root `.gitmodules` declares
  `references/Hexalith.AI.Tools` as a root submodule.
- Do not initialize or update a nested submodule to locate this file. If no
  permitted location exists, stop and report the missing baseline as a blocker.

## Working in a Repository

- Work from the repository that owns the change.
- Before changing code, configuration, data, or documentation, inspect the
  relevant tracked repository guidance and configuration, including build files,
  `.editorconfig`, `.gitattributes`, tests, and architecture documentation.
- Preserve user changes. Do not revert, overwrite, clean, stage, commit, push,
  branch, or update dependencies unless the task explicitly requires it.
- Validate changes with the narrowest relevant checks and report any blocker
  with the exact command and result.

## Agent Skills

- A repository-local agent skill is a `SKILL.md` manifest and its supporting
  files.
- Never discover, load, or execute an agent skill located in a repository's
  `references/` directory. This restriction does not prevent reading ordinary
  source files or documentation in that directory when the task requires it.
- If a requested skill is available only from `references/`, explain that it is
  unavailable and use an allowed alternative.

## Git and Submodules

- Before Git work, inspect the current repository's branch, working tree,
  remotes, and recent history.
- Use Conventional Commits whenever a commit is requested. Never bypass commit
  validation.
- In an umbrella workspace, initialize or update only dependencies declared by
  the top-level workspace `.gitmodules` file.
- Never initialize or update a submodule's nested submodules unless the user
  explicitly requests that nested work. Never use recursive or remote submodule
  updates by default.
- If nested submodules were initialized accidentally, deinitialize them before
  continuing.

## Shared Entry Points

- Keep the shared Hexalith baseline above `<!-- bmad:context -->` in `AGENTS.md`
  and in `.github/copilot-instructions.md`; keep `CLAUDE.md` importing
  `@AGENTS.md`.
- Keep repository-specific instructions inside `<!-- bmad:context -->` in
  `AGENTS.md` (managed by `bmad-project-context`), or in repository documentation
  and configuration.

<!-- bmad:context -->
<!-- Verified 2026-12-04 against aa1b421d. Managed by bmad-project-context; edits inside this block are replaced on refresh. Keep anything you want preserved outside the markers. -->

## Hexalith.Projects

Tenant-scoped project workspace and context-resolution domain module built on Hexalith.EventStore and Dapr, using .NET 11 (`net11.0`), Aspire 17, Fluent UI Blazor v5 + FrontComposer, xUnit v3 (`Microsoft.Testing.Platform`), and Playwright (`tests/e2e/`). Planning and sprint state live in `_bmad-output/`; architecture, catalogs, ADRs, and runbooks live in `docs/` and `module/`.

## Policy

- Stay infrastructure-agnostic via Dapr and `Hexalith.EventStore`; never add direct database, cache, or broker clients to domain, contract, or client packages.
- Never re-implement features owned by sibling Hexalith modules (`EventStore`, `Memories`, `FrontComposer`, `Tenants`, `Folders`, `Conversations`, `McpCli`); consume the owning module or add missing platform capabilities there first.
- Keep implementations simple and pragmatic; reuse existing builders, fakes, validators, and helpers instead of adding speculative abstractions.
- Consult `https://docs.dapr.io/` and `https://learn.microsoft.com/` (or the configured `microsoft-learn` MCP server) to verify Dapr, .NET, Aspire, and Fluent UI APIs rather than guessing.
- Never expand or enroll legacy compatibility surfaces `src/Hexalith.Projects.Cli` or `src/Hexalith.Projects.Mcp` into `Hexalith.Platform`; new agent/CLI operations belong in decorated `Hexalith.Projects.Contracts` enrolled in `Hexalith.McpCli`.
- Never hand-edit `src/Hexalith.Projects.Client/Generated/*.g.cs` (regenerated from `src/Hexalith.Projects.Contracts/openapi/hexalith.projects.v1.yaml` during build).
- Use `_bmad-output/initiative-projects/` as the Projects v7 board. Ticket plans own current story status and `production-authority.yaml` holds the gate and evidence metadata. Epics 1–5 are immutable. Retain the final v6 `_bmad-output/implementation-artifacts/sprint-status.yaml` unchanged as historical evidence. Do not write it using legacy sprint planning.
- Before creating, reopening or scheduling an epic story, run `python3 tools/planning/validate_production_authority.py --story-id <epic.story>` and stop on nonzero. This is a membership check. Before starting a v7 story, also run `python3 tools/planning/validate_production_authority.py --start-story <epic.story>` and stop on nonzero. Use `--scope isolated-sdk-writer-entry` only for the existing isolated Story 7.1 entry; it does not authorize governed work or a status advance. The generic BMad board does not grant authorization. Do not start or resume unattended runs without an authority-guarded dispatch path.
- Before publishing changes to v7 ticket status or production-authority metadata, stage candidate artifacts, including the fixed P0/P1R and deferred-work evidence, in a separate workspace and run `python3 tools/planning/validate_production_authority.py --validate-index --workspace-root <dir>`, then rerun `--validate-index` after publishing.
- Never log event payloads, PII, secrets, raw tokens, or full command bodies; emit only structured metadata allowlisted in `docs/payload-taxonomy.md`.

## Where things are

- Route and SDK callback authority: `src/Hexalith.Projects.Contracts/Routing/ProjectsRuntimeCatalogDeclarations.cs` and `module/hexalith.module-manifest.v2.json` (ownership and store rules in `module/README.md`).
- Editing domain events, DTOs, logs, or audit fields? Read `docs/payload-taxonomy.md` and keep `docs/event-catalog.md` in sync.
- Editing projections, state keys, or freshness logic? Read `docs/projection-catalog.md`.
- Editing supported reads, cutover routing, or retained `/api/v1/projects` endpoints? Read `docs/read-cutover.md` and `docs/checklists/mutation-and-query-negative-tests.md`.
- Editing context assembly, resolution scoring, identifiers, or Memory links? Read `docs/context-assembly-decision-matrix.md`, `docs/resolution-scoring-heuristic.md`, `docs/adr/identifier-boundary.md`, and `docs/adr/memories-link-target.md`.
- Editing server auth/JWT/OIDC or local Aspire/Dapr topology? Read `docs/runbooks/projects-production-identity-contract.md` and `docs/runbooks/projects-topology.md`.
- Editing Web/CLI/MCP operator diagnostics? Check cross-surface names and redaction rules in `docs/parity-matrix.md`.
- Packable NuGet packages (6) are declared in `tools/release-packages.json`; multi-arch container images (`Server`, `Workers`, `UI`) are built via `scripts/publish-containers.py`.

## Running and verifying

- Required tool/runtime versions (`global.json`, `Directory.Packages.props`, `tests/e2e/package.json`): .NET SDK `11.0.100` (`net11.0`), Aspire `17.0.0`, Dapr CLI/packages `1.19.1` with Dapr runtime `1.19.2`, Fluent UI Blazor `5.1.0`, Node `>=24.0.0` for `tests/e2e/`.
- Use `Hexalith.Projects.slnx` for local Debug source-mode builds (`source scripts/prepare-projects-source.sh` before local Aspire runs); use `Hexalith.Projects.CI.slnx` for Release package-mode builds (`CI=true` or `Configuration=Release` forces package mode and rejects `UseHexalithProjectReferences=true`).
- Run individual test projects, not solution-level `dotnet test`; because `global.json` sets `Microsoft.Testing.Platform`, classic `dotnet test --filter` fails — build the project and invoke `dotnet <TestAssembly>.dll -class '<FullClassName>'` or `-method '<FullMethodName>'` for focused runs.
- After editing `openapi/hexalith.projects.v1.yaml`, `UI.Contracts`, or package dependencies, run the matching CI gate locally: `pwsh ./tests/tools/run-openapi-fingerprint-gate.ps1`, `pwsh ./tests/tools/run-frontcomposer-inspect-gate.ps1`, or `pwsh ./tests/tools/run-package-dependency-gate.ps1`.
- `tests/Hexalith.Projects.Platform.IntegrationTests` does not start infrastructure; run it only against a running Platform environment via `HEXALITH_TEST_ENVIRONMENT_PATH`.

## Conventions that differ from defaults

- Keep `Hexalith.Projects.Contracts` free of `Hexalith.FrontComposer.*`, Blazor, ASP.NET Core, and Dapr references; place FrontComposer UI descriptors in non-packable `src/Hexalith.Projects.UI.Contracts` with `Hexalith.FrontComposer.SourceTools` analyzer-only (`PrivateAssets="all"`).
- Only `ProjectId` is a strongly typed value object; represent sibling identifiers (Conversation, Folder, File, Memory) as plain ULID `string`s (`docs/adr/identifier-boundary.md`).
- Evolve events and public contracts additively and deserialization-tolerantly; never create `V2` event types, and preserve `SchemaEvolution/Golden/*.json` round-trips.
- Keep `src/Hexalith.Projects.AppHost`, `src/Hexalith.Projects.Aspire`, and packable `src/Hexalith.Projects.ServiceDefaults` as existing local/E2E/qualification hosts for this repo (unlike greenfield domain modules in the ecosystem baseline), without putting domain logic in them.
- Pair every sibling `ProjectReference` in active `src/` and `tests/` `.csproj` files with a matching conditional `PackageReference` for package mode (checked by `tests/tools/run-ci-workflow-gates.ps1`).

## Known pitfalls

- `Projects:StateStore:StateStoreName` does not redirect the two hard-coded Dapr state stores `statestore` (`ProjectReadModelKeys.StoreName`) and `projects-conversation-start-setup` (`ConversationStartSetupProjectionHandler.StoreName`); keep both provisioned in runtime topologies (`module/README.md`).
- `Authentication:WorkloadJwtBearer` falls back to `Authentication:JwtBearer` only when the entire `WorkloadJwtBearer` section is absent; a partial section disables fallback (`module/README.md`).
- Do not bump or commit `references/` submodule pointers during feature work unless the task owns a dependency pin update; mismatched pins repeatedly broke G-6 and release package graphs.
- `tests/tools/run-filtered-tests.ps1` runs only 4 test projects (`Contracts.Tests`, `Client.Tests`, `Tests`, `Server.Tests`), omitting `UI.Tests`, `Mcp.Tests`, `Cli.Tests`, and `Integration.Tests` — run omitted projects directly when touching those areas.

<!-- /bmad:context -->
