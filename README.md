# Hexalith.Projects

## Legacy compatibility surfaces

These are versioned compatibility binaries. They are not retired and stay outside every Hexalith.Platform composition.

- `Hexalith.Projects.Cli` (CLI): removal gate "Projects inventory gates" ([technical-tools inventory 1.0.4](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/technical-tools-migration-inventory-v1.0.4.md) PS08; [Projects inventory 2.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/projects-migration-inventory-v2.1.0.md)). Technical inventory SHA-256: `94985d72232864ab8f40ba212cd0fc73dbd0c5497856073cfd19c2972b89e8b8`. Projects successor G1–G6 retain publication, live acceptance, K03/AD-20 conformity, 6.7 cutover and K12 confidential UI evidence gates. Projects inventory SHA-256: `c4667069ab37cc495fc49a07ae2fdececd75a8c0e9201f3e6cdf6b562aa7d1af`.
- `Hexalith.Projects.Mcp` (FrontComposer MCP plug-in library): removal gate "G4: retire together with the FrontComposer host" ([technical-tools inventory 1.0.4](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/technical-tools-migration-inventory-v1.0.4.md) PS09; [Projects inventory 2.1.0](https://github.com/Hexalith/Hexalith.McpCli/blob/main/_bmad-output/implementation-artifacts/projects-migration-inventory-v2.1.0.md)). The Projects plug-in and the FrontComposer host (`Hexalith.FrontComposer.Mcp`) retire together. Technical inventory SHA-256: `94985d72232864ab8f40ba212cd0fc73dbd0c5497856073cfd19c2972b89e8b8`. Coupled gate: FK01–FK04 consumers move first; K12 Web/Chatbot UI evidence, Projects 6.7 cutover, DW-82 publication and live/release/rollback acceptance remain required; K13 compiler is retained independently. Projects inventory SHA-256: `c4667069ab37cc495fc49a07ae2fdececd75a8c0e9201f3e6cdf6b562aa7d1af`.

### Retained v1 create retries

For `POST /api/v1/projects` before the writer cutover, the
[v1 OpenAPI contract](src/Hexalith.Projects.Contracts/openapi/hexalith.projects.v1.yaml)
defines create replay equivalence by display name and request schema version.
The retained unversioned `name` request also accepts `projectId`, `description`
and `setupMetadata`. Supply a `projectId` on the first attempt and reuse it
with the same `Idempotency-Key` on retry to target the same Project in the same
Tenant. Omitting `projectId` makes the adapter generate a new ID on each call.
For that same Project and key, changing only valid `description` or
`setupMetadata` values does not change the retained create fingerprint. The
retry leaves the original metadata and creation event unchanged. Do not use
create retries to update metadata. Governed admission after the writer cutover
has its own equivalence rules.

## Shared McpCli access (reconciliation candidate)

Current McpCli source enrolls published Projects.Contracts 2.0.0 and discovers four reads: projects.list, projects.describe, projects.trace-conversation and projects.trace-attachments. The published McpCli 2.0.1 tool predates Projects enrollment. Independent Gateway authorization, native live qualification and release evidence remain required. Readiness/setup/task-control and audit operations must not be inferred from those reads. Preserve 6.7 cutover, K12 confidential UI and Payload paging versus AD-20 gates. Tenant selection is envelope-owned; actor attribution and independent Gateway authorization remain separate.

For the verified 2.0.1 examples, install `dotnet tool install --global Hexalith.McpCli --version 2.0.1`.
Run `hexalith modules`, `hexalith operations tenants` or
`hexalith operations parties`, and `hexalith describe tenants.list-tenants`
for offline discovery of the installed cohort. Start the MCP server with
`hexalith mcp --transport stdio`; it offers five generic tools, never a tool or
CLI subcommand per operation. Configure a McpCli profile with the documented
`hexalith config --help` flow before authorized `query` or `send` submission.
Do not copy the Admin `profiles.json`. Offline Catalog discovery proves neither
Gateway authorization, live availability nor retirement. A missing operation
fails safely; confidential human actions hand off to the owning UI, never to
an alternative module endpoint. No Gateway call is needed for this setup check.

