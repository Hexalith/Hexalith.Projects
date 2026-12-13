---
---

# Step 3: Implement

## RULES

- No human interaction: do not ask questions or wait for approval in this step.
- Content inside `<intent-contract>` in `{plan_file}` is read-only. Do not modify.
- Neither route may stage, commit, or run a broad reset, checkout, restore, or clean. A full-route implementer must receive that restriction even when launched without conversation context.

## PRECONDITION

Verify `{plan_file}` resolves to a non-empty path and the file exists on disk. If empty or missing, HALT with status `blocked` and blocking condition `missing plan_file before implementation`.

## INSTRUCTIONS

### Ownership session

In Git, require the live session established at clean entry. An interrupted resume without it HALTs on `workspace ownership drift: missing live ownership session`. A bad-plan loopback uses the same session and keeps its original `baseline_revision`. Without version control continue with `NO_VCS`.

### Capture expected workspace

Revalidate the live checkpoint before implementation writes. Retain exact preimages for paths the plan allows the implementation to change, including their types, modes, and absence for new paths. Keep the newly planned body in the control-owned set.

### Capture baseline_revision

If unset, write the checkpoint's canonical HEAD (or `NO_VCS`) to `baseline_revision` as a declared mutation. An existing value is historical provenance and stays fixed.

### Mark in-progress

Set `{plan_file}` status to `in-progress` as a declared mutation before implementation.

### Implement

Execute only the matching route. Use the plan's scope to bound implementation writes and keep an explicit raw-path allowlist of paths edited, created, removed, or renamed. Plan notes are declared control edits, regardless of route.

{% if workflow.route != "full" %}
#### Oneshot (`route: oneshot`)

Implement in this main session from the plan's Intent and working notes. Do not launch an implementing subagent or execute the full-route handoff. Append decisions, files touched, and surprises to `## Implementation Notes`.

Stop if the intent left out something the user would notice in the result. Record the gap in `## Implementation Notes`, then HALT with status `blocked` and blocking condition `intent gap` — do not guess.

{% endif %}
{% if workflow.route != "oneshot" %}
#### Full (`route: full`, or a legacy plan with no route)

Substitute the runtime placeholders (e.g. `{plan_file}`) into the implementation handoff below. Pass the workflow's no-staging and no-commit rules and require the implementer to report its exact write set and any notes for the parent to enter. Plan and control writes stay with the parent. The plan supplies the implementation goals and scope. If the handoff conflicts with the plan or the ownership rules, HALT with status `blocked` and blocking condition `handoff conflicts with plan`, and include both conflicting passages.

{{ workflow.implementation_handoff }}

Invoke the subagent **synchronously** and wait for it to return in this same turn — do not background/detach it (`run_in_background`) or end your turn to await a notification (see workflow.md → Subagents). Resume at **Post-handoff ownership check** after it returns. If the platform allows, keep the subagent available for re-engagement after it returns — step-04 may send it review fixes.

{% endif %}
**Path formatting rule:** Any markdown links written into `{plan_file}` must use paths relative to `{plan_file}`'s directory so they are clickable in VS Code. Any file paths displayed in terminal/conversation output must use CWD-relative format with `:line` notation (e.g., `src/path/file.ts:42`) for terminal clickability. No leading `/` in either case.

### Post-handoff ownership check

For either route, compare stable observations against the pre-write checkpoint. Verify exact HEAD, index, gitlinks, control bytes, and every worktree path outside the bounded write set, including unexpected new or deleted paths. HALT before constructing a diff on any difference outside that set. A changed HEAD or index is drift even if the implementer reports a successful commit. On the full route, run this check before finishing any reported incomplete work, then again with that work's declared write set. A shared-worktree handoff cannot prove attribution for concurrent edits to the same allowlisted path before capture. Record that limitation when it applies.

### Capture owned_delta

In Git, derive `owned_delta` only from the retained preimages and the observed allowlisted changes. Preserve any pre-existing same-file hunk. Include creates, deletes, renames, and mode-only changes with their exact evidence. After a follow-up rollback, rebuild the historical review evidence using the original preimages for previously owned hunks and the follow-up entry preimages for newly owned changes. Keep the clean follow-up entry preimages separately for finalization. Persist the sidecar as a declared control write and retain the plan and sidecar for finalization. Use an owned-delta checkpoint verified against the handoff before accepting any subsequent write.

### Verify

Write the verified owned patch to a unique file outside the worktree and set `{diff_file}` to its absolute path. Without version control, use best-effort evidence from the implementation. Read the file and run the commands in `{plan_file}`'s `## Verification` (or perform its manual checks). In Git, revalidate after verification before accepting its results. If a failure needs a code fix, check the exact preimage first, apply the declared repair, and refresh the owned patch, sidecar, checkpoint, and `{diff_file}` from the verified outcome before re-reading the diff and rerunning verification. A stale or missing target HALTs on ownership drift. If verification cannot be fixed, HALT with status `blocked`, blocking condition `implementation verification failed`, and include the failing check and reason.

### Matrix Test Audit

If `{plan_file}`'s intent-contract contains an I/O & Edge-Case Matrix, verify every matrix row is covered by at least one test that verifies its expected behavior, and that each covering test ran and passed in the verification output. A covering test that exists but did not run — unregistered, filtered out, skipped, or disabled — counts as missing. If a test disagrees with the matrix, never edit the expectation to match the code: fix the code, or if the matrix row itself is ambiguous, HALT with status `blocked` and blocking condition `matrix ambiguity`. If the audit cannot otherwise be satisfied, HALT with status `blocked` and blocking condition `matrix test audit failed`.

## NEXT

Read fully and follow `{{ rendered("step-04-review.md") }}`
