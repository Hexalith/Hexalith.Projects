---
title: 'Document retained v1 create replay equivalence (DW-90)'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Document the established retained v1 create replay semantics. Pin that a retry of the same create
with changed optional description or setup metadata replays without changing the saved values.
Do not change the OpenAPI equivalence fields, command fingerprint, generated clients, or governed
admission after the writer cutover.

</frozen-after-approval>

## Implementation Notes

The v1 OpenAPI `CreateProject` operation names exactly `project_metadata.display_name` and
`request_schema_version`. `ProjectCommandValidator` computes the same field-scoped fingerprint.
The README now explains this compatibility behavior without changing the frozen OpenAPI file.
The existing OpenAPI spine test already pins those exact two fields. The aggregate replay tests
change each optional value independently and both together, asserting the result adds no events and
the original values survive the fold. The HTTP regression sends two valid requests for the same
resolved Project, using the existing server fixture with an in-memory Gateway transport. It exercises
the real submitter and processor and observes the retained event stream, without assuming the
Gateway sets an optional replay flag or simulating a deployment.

## Review Triage Log

- Medium, patched. The README names the unversioned `name` request, which accepts the legacy
  optional fields, and explains that a retry must reuse an explicit `projectId` to target the
  same Project. The retained adapter allocates a fresh ID when that field is omitted.
- Medium, patched. The HTTP fixture's transport acknowledges submissions independently of the
  processor, so only the real processor result and folded stream establish replay. Changing only
  the display name for the same mapped identity is a conflict control at that same processor seam.
- Low, clarified. The published v1 equivalence extension is the normative field list. The README
  explains the established compatibility behavior without modifying the OpenAPI file, generated
  clients, governed admission, or fingerprints.

## Verification

Built `Hexalith.Projects.Server.Tests`, `Hexalith.Projects.Tests`, and
`Hexalith.Projects.Contracts.Tests` in CI package mode with
`CI=true dotnet build tests/<project>/<project>.csproj -c Release -m:1 --disable-build-servers --nologo --artifacts-path <job-output>`.
All three builds had zero warnings and errors. Native xUnit execution passed the targeted HTTP
adapter/processor test (1/1), command-delivery replay class (11/11), and OpenAPI create contract test
(1/1), with zero failures or skips.
