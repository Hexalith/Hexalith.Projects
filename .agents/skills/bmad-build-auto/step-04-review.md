{% if workflow.review == "auto" and workflow.route == "oneshot" %}
{% set review = "quick" %}
{% elif workflow.review == "auto" and workflow.route == "full" %}
{% set review = "thorough" %}
{% else %}
{% set review = workflow.review %}
{% endif %}
# Step 4: Review

## RULES

- No human interaction: do not ask questions or wait for approval in this step.
- All review subagents must run at the same model capability as the current session.
- Review lenses are read-only. In a shared worktree, stage only through the private-index finalization below. Do not use `git add -A`, `git add --all`, broad reset, checkout, restore, or `git clean`.

## INSTRUCTIONS

### Ownership gate

Before any review-status change or diff construction, revalidate exact HEAD, index, worktree, path inventory, gitlinks, control bytes, and owned hunks. In Git, an interrupted review without this invocation's `live_ownership_session` HALTs with `workspace ownership drift: missing live ownership session`.

- **Live implementation or loopback:** use the verified `owned_delta` and current live checkpoint.
- **Committed `built` or `done` follow-up:** require step 01's clean follow-up capture and retain its exact entry preimages, the original plan status, and `baseline_revision`. Load the sidecar, validate its patch digest, and require complete mode, rename, path/type, and preimage evidence. Missing, corrupt, or mismatching evidence is ownership drift. Never reconstruct ownership from a file list or a range of commits since the historical base. After validation, reset `review_loop_iteration` to `0` as a declared mutation.
- **No version control:** use best-effort change evidence and skip Git staging, rollback, and commit.

### Mark in-review

Change `{plan_file}` status to `in-review` and apply the following frontmatter writes as a `declared_mutation`.

{% if workflow.review == "none" %}
Write `review: none`, `review_source: pinned`, and `lenses_ran: []` to `{plan_file}` frontmatter.
{% elif workflow.review == "quick" or workflow.review == "thorough" %}
Write `review: {{ workflow.review }}` and `review_source: pinned` to `{plan_file}` frontmatter.
{% elif workflow.route == "oneshot" %}
Write `review: quick` and `review_source: auto` to `{plan_file}` frontmatter.
{% elif workflow.route == "full" %}
Write `review: thorough` and `review_source: auto` to `{plan_file}` frontmatter.
{% else %}
Write `review` to `{plan_file}` frontmatter from its `route`: `quick` when `route` is `oneshot`, `thorough` when `full`; `review_source: auto`.
{% endif %}
{% if review != "none" %}

### Stage the owned diff

In Git, revalidate the checkpoint and write `{diff_file}` from the persisted, digest-checked `owned_delta` with its path/type evidence. Use the existing temporary file or create a unique one outside the worktree. Without version control, use best-effort change evidence. Pass the file path to review lenses and keep the diff text out of their prompts.

Set `{claims_file}` = `{plan_file}`. The plan is the change's own account of itself. It goes to the edge-case lens as a path, read only after its own tracing, and to the Quick lens for its acceptance criteria; no other lens sees it.

Writing `{diff_file}` is the only change this section makes. Do NOT `git add` anything.

### Review

Runtime placeholders: `{diff_file}` is the diff staged above, `{claims_file}` the narrative staged with it, and `{plan_file}` the plan — all paths, substituted absolute so a lens can read them; a launch prompt never carries diff text. Before launching a lens, expand its skill-root placeholder to this skill's absolute installed directory; never leave that placeholder unresolved in a child prompt.

`{verbatim_intent}` is the invocation intent exactly as this run received it at step-01. When that invocation only pointed at the work (a story or ticket id, a folder+id dispatch, a ticket file), use the ticket's own text in full — the story file, or the entry's title, description, verify, covers, okrs, invariants, references, and notes — instead. If the run started from an existing plan file rather than a fresh intent, use the plan's `<intent-contract>` block plus its `**Acceptance Criteria:**` section instead.

Announce skipped lenses first, then launch every active lens before handling any lens's result. Try running all active lenses simultaneously: substitute the runtime placeholders (e.g. `{diff_file}`) into each lens's instruction. When an instruction launches a reviewer subagent, launch that child with the prompt text after placeholder substitution; do not load the reviewer instruction file yourself. For any other customized instruction, execute it as written. Parallel means several blocking calls awaited together in this turn — never backgrounded or detached, never ending the turn to await results (see workflow.md → Subagents). Spawn every reviewer subagent before reading or reacting to any of their output; begin collection and triage only once all are launched.

{% if review == "quick" %}
{{ workflow.quick_lenses }}
{% elif review == "thorough" %}
{{ workflow.thorough_lenses }}
{% else %}
The launch paragraph above applies to the set the mapping selects: read `route` from `{plan_file}` frontmatter — the quick set when it is `oneshot`, the thorough set when it is `full`. Launch only that set.

**Quick set**

{{ workflow.quick_lenses }}

**Thorough set**

{{ workflow.thorough_lenses }}
{% endif %}

After the lenses finish, revalidate the checkpoint and write `lenses_ran` — the ids launched, in launch order — to `{plan_file}` frontmatter as a declared mutation.

### Classify

1. Once every lens has reported — and not before — render a verdict on each finding, ahead of any deduplication or grouping. Disregard any severity a reviewing subagent assigned — they lack the context to grade.

   If `## Review Triage Log` already has rows — a loopback, a resumed review, or a follow-up pass on a `built` or `done` plan — check each finding against them first. Same location and same claim as a logged row, and the code there still reads as the row describes: keep the row's verdict and route, write the row again with `carried` in front of the evidence, skip verification, and never patch or defer it again. Verify everything else as below.

   For each finding:
   - A gap finding from the verification-gap lens arrives pre-verified — that lens's evidence rules made it read the tests and run the searches it cites, and triage trusts the claim as filed. Skip verification and render the verdict from the filed evidence. Its `Other findings` are verified like everything else.
   - **Verify the finding's claim.** At the cited file and line, does the bad outcome the reviewer describes actually occur? Read beyond the changed lines — follow callers, guards upstream, etc — until you can answer yes or no. A different finding about nearby code does not settle this one. Judge whether the problem is real, not whether the proposed fix is plausible. Code that loudly fails on a situation you never showed the program can reach is correct behavior, not a defect.
   - **Render exactly one verdict** from what verification established — the verdict is the whole triage decision; there is no separate keep-or-dismiss.
     - `high` (intolerable), `medium` (tolerable), `low` (cosmetic or negligible) — the bad outcome is real. Assign severity by how much it hurts end users or developers. For developer-only problems (inconsistent design, eroded invariants, duplicated sources of truth), name where it will cause trouble — which caller will diverge, which rule will break. A vague "this is messy" with no named harm is not a severity grade; use `false` or `maybe-false` instead. When the harm is real but you cannot tell how bad, pick the higher grade.
     - `false` — you checked, and the bad outcome does not happen at the cited location. Write what disproves this specific claim. A true fact about nearby code that does not disprove the claim does not count.
     - `maybe-false` — you could not tell whether the bad outcome happens. Write what you would need to check to find out. Use this only when the diff and surrounding code leave the question open; when they are enough to decide, pick `high`, `medium`, `low`, or `false`.

   - Every finding gets one row in the triage log below — verdict plus its evidence in a sentence or two; never drop, merge, or silently skip one.

   Reject `false` findings on their refutation.

   Reject `low` findings when it is unlikely that users or developers would meet the defect in everyday use (judged plainly — no proof needed) and the fix is more than a direct correction or deletion — adding guards, branches, parameters, or other complexity.

   Out of scope: reject or defer a finding as out of scope only when the intent itself excludes it — not because the plan's scope section or the shape of the diff says so. If only those would exclude it, keep the finding: the plan drew the line somewhere the intent did not, so it routes to intent_gap or bad_plan, never to patch or defer.

   Reject any finding about this build's plan file that names no defect or deviation in the code; a plan flaw that caused a defect or deviation in the code routes to intent_gap or bad_plan.

   All remaining findings continue to grouping.

2. Group the survivors by shared root cause — two findings belong in one entry only when the same defect produced both. Same location alone is not a shared root cause, and neither is a shared fix. An entry carries every member's verified bad outcome and the highest verdict among them (`high` > `medium` > `low` > `maybe-false`).
3. Route each entry into exactly one triage category. A group that includes verified `high`, `medium`, or `low` members routes by its highest such verdict — not to defer just because a member is `maybe-false`. The first three are **this change's problem** — caused or exposed by the current change. The last is **not this change's problem**.
   - **intent_gap** — caused by the change; cannot be resolved from the plan because the captured intent is incomplete. Do not infer intent unless there is exactly one possible reading.
   - **bad_plan** — caused by the change, including direct deviations from the plan. The plan should have been clear enough to prevent it. When in doubt between bad_plan and patch, prefer bad_plan — a plan-level fix is more likely to produce coherent code.
   - **patch** — caused by the change; its smallest fix is trivial, adds no public surface, and guards no state you did not demonstrate. Just part of the diff. A finding whose smallest fix fails any of those conditions routes to intent_gap when the plan does not settle that fix, otherwise to bad_plan.
   - **defer** — pre-existing issue not caused by this change; or an entry whose members are all `maybe-false` and the claim, if true, would be `medium` or `high` — record that severity marked unverified, plus what would settle it (if it would only be `low`, reject it with the same note); or any entry whose fix edits agent-context files (CLAUDE.md, AGENTS.md, rules, etc).

### Restore or repair

Prepare one row per finding in lens report order, including all members of grouped entries. Use this format:
   ```markdown
   ### {date} — Review pass
   - verdicts: <total> findings — high <N>, medium <N>, low <N>, false <N>, maybe-false <N>
   - findings:
     - `[verdict]` `[intent_gap|bad_plan|patch|defer|reject]` <finding summary> — <evidence: the refutation for false, what would settle it for maybe-false, the action taken for patches, why a rejected low was not worth fixing>
   ```

`<total>` must equal the number of findings reported. Append exactly one entry per pass as a declared mutation after the branch outcome is known (including deferral or non-convergence). On ownership drift, take the no-mutation HALT path without appending.

Process `intent_gap` first, else `bad_plan`, else `patch` and `defer`. Revalidate before any restoration or repair. A failed reverse preflight must leave index and worktree unchanged.

- **intent_gap** — Preflight restoration first. Save the verified owned patch beside `{plan_file}` (replace `.md` with `.patch`) as a declared control write and preserve it during restoration. Reverse only owned implementation changes, record the outcome and patch path in the triage log, then HALT with status `blocked`, blocking condition `intent gap`, and the unresolved questions. Without Git, preserve the available evidence and halt without rollback.
- **bad_plan** — Preflight restoration first. Increment `review_loop_iteration` (missing means `0`) as a declared mutation. If it exceeds 5, log the outcome and HALT with status `blocked` and blocking condition `review repair loop exceeded 5 iterations (non-convergence)`. Otherwise, extract KEEP instructions and reverse only owned implementation changes. Respect prior entries in `## Plan Change Log` and amend only the root-cause sections outside `<intent-contract>`. Record the finding, amendment, state avoided, and KEEP instructions as declared plan changes. Log the outcome, then follow `{{ rendered("step-03-implement.md") }}` with the live checkpoint and original baseline. Without Git, halt with the findings if safe re-derivation requires rollback.
- **patch** — Check the owned target's exact preimage and declare the paths and permitted hunks before writing or re-engaging an implementer. HALT with `workspace ownership drift: stale repair preimage` if a target is missing or stale, with no write and no checkpoint refresh. Apply the same no-staging and no-commit constraints as step 03.
{% if workflow.route == "oneshot" %}
     Apply the patches yourself.
{% else %}
  {% if workflow.route == "full" %}
     Re-engage the step-03 implementation subagent — the same one, addressed by the name or id its launch returned; a fresh launch is not re-engagement. Send it one message, exactly this, with the findings filled in:
  {% else %}
     On the full route, re-engage the step-03 implementation subagent — the same one, addressed by the name or id its launch returned; a fresh launch is not re-engagement. Send it one message, exactly this, with the findings filled in:
  {% endif %}

     ```text
     Review of your implementation found problems. Fix each one below with the smallest change that does the job.

     Run only the tests that cover the files you edit — nothing wider. Full verification runs on my side after you return. Reply with what you changed.

     - <file> — <what is wrong> — <what the smallest fix must do>
     ```

  {% if workflow.route == "full" %}
     If the subagent cannot be continued, apply the patches yourself.
  {% else %}
     On oneshot, or if the full-route subagent cannot be continued, apply the patches yourself.
  {% endif %}
{% endif %}
     Verify that the repair changed only its declared hunks. Refresh the owned patch, sidecar, checkpoint, and `{diff_file}` from that verified repair. Rerun the plan's verification and revalidate the workspace. If verification fails and cannot be fixed, record the outcome and HALT with status `blocked` and blocking condition `patch verification failed`. Record the applied fix on each patched row.
- **defer** — Update the single `deferred` list in `{plan_file}` frontmatter as a declared mutation. If the field is absent (including on plans created before this field existed), add it once as an empty list. If it is `deferred: []`, replace that empty value when adding the first item; otherwise append to the existing list. Preserve every existing item, do not look for duplicates, and never add a second `deferred:` key. Serialize free-form values as YAML block scalars so characters such as `:`, `#`, quotes, and line breaks remain data. Each item uses this shape:
     ```yaml
     deferred:
       - summary: >-
           <one sentence>
         evidence: |-
           <why this is real; for a maybe-false finding, what evidence would settle it>
         location: >- # optional — file:line or component
           src/foo.py:42
         severity: medium # optional — high | medium | low; for a maybe-false entry, its if-true grade plus " (unverified)"
     ```
     After all appends, parse the complete frontmatter as YAML and verify that `deferred` is one list containing every prior item plus the new items with their intended text. Repair serialization errors before continuing.

**Restoration rules**

1. Revalidate exact current identities and reverse-check the verified patch before applying it. On overlap, identity mismatch, or any failed check, HALT with `workspace ownership drift: reverse preflight`. Treat a reversal as one checked operation. If applying it fails, restore its precise pre-operation bytes.
2. In a shared worktree, reverse only implementation-owned hunks, creates, and deletes. An owned untracked path may be removed only when its type and bytes still match. Preserve the plan, sidecar, patch, ledger, index, and all unrelated bytes.
3. Use a whole-worktree restore only in an exclusive isolated worktree under a continuously held OS lease (`flock` on a lock file that names the exact worktree). A worktree listing proves no lease. Keep control evidence outside the restored state and snapshot the index and worktree before mutation so they can be reinstated byte for byte on failure. If the lease, preflight, or exact rollback cannot be proved, HALT on ownership drift. After a successful restore, verify only the declared reversal took effect before replacing the checkpoint.
{% endif %}

### Finalize

Revalidate ownership even when review was skipped. The final status is `built`, or `done` if this was a follow-up of a plan that entered as `done`. Write the final plan fields and result as declared mutations.

If `{plan_file}` has `## Tasks & Acceptance`, tick `- [x]` every completed execution task (keep existing `[x]` ticks); leave only unfinished tasks `[ ]` and name them under residual risks.

Write or update `## Auto Run Result` in `{plan_file}` so it holds a single `Status:` line matching the final status, with:
- Status: <final status>
- Summary of implemented change
- Files changed with one-line descriptions
{% if review != "none" %}
- Review findings breakdown: patches applied, items deferred, and every rejected finding with its recorded reason
- Follow-up review recommendation: default `false`. Count only this pass's entries triaged `patch`, at entry verdict — never deferred or `false` ones. On a first pass, `true` if any patched entry was `high`, or if two or more `medium` entries were patched. On a follow-up pass (`{followup_pass}` = `true`), `true` only if this pass patched a `high` — otherwise the work has converged; patch volume is never grounds. A `true` names the specific unverified risk under `## Auto Run Result`; if none can be named, it is `false`. Record the patched counts by verdict.
{% else %}
- Review: none, no lenses launched
{% endif %}
- Verification performed, including command outcomes or manual inspection notes
- Any residual risks

{% if review != "none" %}
Set `{plan_file}` frontmatter `followup_review_recommended` from the computation above.
{% else %}
Set `{plan_file}` frontmatter `followup_review_recommended: false`.
{% endif %}

Set `{plan_file}` frontmatter `status` to the final status, then verify on disk that `{plan_file}` holds an `## Auto Run Result` section whose `Status:` line matches it.

If version control is unavailable, proceed to HALT.

If version control is available:

1. Revalidate the live checkpoint immediately before staging. Seed a private index from the checkpoint's current HEAD. Stage exactly the pending owned hunks using their captured modes and types plus the exact control-owned plan, sidecar, and any other declared control edits. Include the same-run plan even if untracked. On follow-up, the historical patch is review evidence. Derive the pending implementation patch against the retained clean follow-up entry preimages, including the net effect of any authorized historical-hunk reversal and re-derivation. That comparison retains a deletion or other change left by a loopback even when step 03 made no additional edit to that path. If an owned patch cannot be applied without taking unowned bytes, HALT on ownership drift.
2. Check the private staged diff against the permitted commit contents. If it is empty, proceed to verification without a commit. Otherwise, commit once from that index with normal commit validation. Before updating the shared index, confirm the expected HEAD transition and that the shared index and unrelated workspace state stayed exact. Sync only the committed owned paths to the new HEAD, removing deleted paths from the shared index and retaining unrelated staged entries. Do not push.
3. Verify that every pending owned hunk and exact control-owned artifact was committed, that no owned changes remain uncommitted, and that unrelated staged entries and worktree bytes survived. On mismatch use the ownership-drift HALT path.

HALT with the final status.
