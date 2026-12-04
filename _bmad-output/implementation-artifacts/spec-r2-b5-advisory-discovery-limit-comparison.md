---
title: 'Record advisory discovery-limit non-equivalence (R2-B5)'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Record how Story 6.7 compares retained and supported advisory reads when a Tenant
has more Projects than the supported discovery budget. Exercise the boundary
with actual reads. A healthy dependency and exhausted discovery budget never
qualify as a D2 degraded-dependency mapping. Leave budgets, disclosure rules,
the closed D2 mappings and the 77-cell acceptance unchanged.

</frozen-after-approval>

## Implementation Notes

Retained Conversation discovery now refuses a Tenant population above 200 before
per-Project checks. Retained Attachments uses the reference index instead of the
Tenant-wide prefix. A shared first-omitted match makes the paths distinguishable
for both operations. The 200-row control proves a visible candidate on both paths
when the match remains within the supported budget.

The retained Conversation host and Attachments route handler run through their
existing HTTP boundaries. The supported executor gets owner-authorized fixtures
and executes its real response policy. The test deserializes the wire
`QueryResult` and inspects its actual inner body. This focused check is not
a live Gateway qualification.

At 200 rows, both routes report the same qualifying Project, score, rank and
reasons, with complete supported coverage. With 201 rows, the otherwise
qualifying Project sorts last and is not read by the supported executor. Retained
Conversation responds with metadata-only 503. Retained Attachments returns that
Project from its reference index. Both supported responses return HTTP 200 with
incomplete coverage, null result, no candidates and no unsupported input kinds.
The comparator does not recognize this cause and no synthetic D2 equivalence
credit is assigned. Both supported cases read only the ordinal 200 and write
nothing.

## Review Triage Log

- Medium, patched. Execute the supported response and deserialize the actual
  contract rather than taking the executor's payload directly.
- Medium, patched. For the 200/200 Attachments pair, the ordinary comparator
  isolates exactly `canonical-output` at 201 rows. It finds no outcome
  difference in the 200-row control. The separate closed D2 cause check refuses
  population truncation.
- Medium, patched. Seed both retained and supported Attachment fixtures with
  the entire population and distinct Folder bindings. The retained index stub
  selects the last Project by its Folder, not by a preselected singleton fixture.
- Medium, patched. The Conversation overflow test compares the exact
  metadata-only problem envelope, including its type, retry and correlation
  values and absence of extraneous fields.
- Low, clarified. Identifier order applies to selection rather than parallel
  read order. The reserved slot requires a valid Conversation owner hint.

## Verification

`CI=true dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Release -m:1 --disable-build-servers --nologo --artifacts-path <job-output>`
passed with zero warnings and errors. The two boundary theories passed all four
cases, and the complete retained Conversation, Attachments and read-cutover
comparison test classes passed 130 cases (including those four) with no failures
or skips. The 77-cell fixture and its historical receipts were not changed.
