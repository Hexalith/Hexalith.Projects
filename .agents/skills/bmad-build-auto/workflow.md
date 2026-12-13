{% if workflow.route not in ("oneshot", "full", "auto") %}{{ halt("workflow.route must be oneshot, full, or auto, not " ~ workflow.route) }}{% endif %}
{% if workflow.review not in ("none", "quick", "thorough", "auto") %}{{ halt("workflow.review must be none, quick, thorough, or auto, not " ~ workflow.review) }}{% endif %}
# Build Auto Workflow

**Goal:** Turn intent into a hardened, reviewable artifact, without human interaction.

**CRITICAL:** If a step directs you to another snapshot file, read it fully and follow it. No exceptions.

## Workspace Ownership

Keep the implementation writes within this invocation's `live_ownership_session`. A VCS-backed session begins with the clean-entry gate in step 01. If Git is genuinely unavailable, use `NO_VCS` and finalize without staging, committing, or attempting a Git rollback. A failed Git observation in a Git worktree is ownership drift.

- `baseline_revision` is the plan's immutable historical review base. `expected_workspace` is the live, exact checkpoint. A committed follow-up starts from a fresh clean checkpoint and retains its historical base.
- To capture a checkpoint, make at most two complete read-only observations and require them to match byte for byte. Include canonical HEAD, exact index bytes and the shared-index bytes it actually references, NUL-delimited porcelain-v2 and raw path classes, binary full-index tracked and staged hunks, and stable no-follow identities (type, mode, content or symlink target) for tracked and untracked paths, even when Git flags mask their changes. Recursively observe initialized gitlinks, including their HEAD, index, nested gitlinks, and worktree identities. A symlink or non-directory at a gitlink is uninitialized. Name and observe control paths (plan, sidecar, result, patch, ticket note, ledger, and any other bookkeeping) even if ignored. Use read-only Git commands with optional locks disabled and clear inherited Git routing variables before targeting the intended worktree or a private index.
- `owned_delta` is the binary full-index implementation patch built from stable preimages and the implementation path allowlist, including mode-only changes. Its control-owned `{plan_file}.owned-delta` sidecar stores the patch digest, modes, rename pairs, and path/type/preimage evidence. Verify it on load and rewrite it after authorized repairs. Keep the plan's exact body, including a same-run creation, and other declared control edits with the sidecar for finalization and outside implementation rollback.
- A `declared_mutation` has an exact preimage and a known permitted change. Revalidate `expected_workspace` immediately before the write, then capture again and replace the checkpoint only after verifying that exactly the permitted change occurred. Use this rule for planning, ticket notes, status, result, sidecar, and triage writes as well as implementation repairs. For an in-flight implementation or repair, verify all state outside its explicit write set before accepting the allowed delta. Never absorb unexplained changes into a checkpoint.

A missing, unreadable, unstable, unsupported, or mismatching observation or failed ownership preflight is `workspace ownership drift: <differing class>`. Use the no-mutation HALT path. Keep activation hooks read-only in the repository before entry, and keep terminal instructions read-only there after finalization.

## HALT

To HALT with a final status and optional blocking condition. The halts `blocked plan supplied` and `dropped plan supplied` write nothing, so the plan keeps its first reason or its `dropped` status: go straight to 3.

0. **Ownership-drift no-mutation path.** For ownership drift, report status `blocked`, the differing class, and the intended result path (when known) in the terminal response and stop. Skip all write-back and **On Complete**. Construct no review diff and perform no restoration, repair, staging, or commit after detecting drift. Before any other HALT write in Git, require a live checkpoint (run the read-only step-01 entry gate if routing halted early), then revalidate it and check the exact destination, including the absence of a proposed new file. A mismatch takes the same no-mutation path. Apply `mark` and result writes as declared mutations. After successful finalization, report the verified on-disk result and go straight to 3 to avoid leaving another plan edit behind.

1. **A ticket from the tree** (`{ticket_args}` is set) with final status `blocked`: run `uv run "{project-root}/_bmad/method/scripts/tickets.py" --project-root "{project-root}" mark {ticket_args} blocked --blocked <blocking condition>`, with each argument quoted for the shell, which writes `status`, `blocked_at`, and `blocked_reason` to `{plan_file}` and creates it when there is none. Then write or update `## Auto Run Result` in `{plan_file}` with `Status: blocked`, `Blocking condition: <blocking condition>`, and any run details not already recorded. If `mark` fails, follow 2 instead.
2. **Otherwise:**
   - If `{plan_file}` is known and exists, update `status` in frontmatter and write or update `## Auto Run Result` with `Status: <final status>` (plus `Blocking condition: <blocking condition>` when blocked) and any run details not already recorded.
   - If `{plan_file}` is unknown or missing, create `{{ initiative_folder }}/bmad-build-auto-result-<slug-or-timestamp>.md` with:
     ```markdown
     ---
     status: <final status>
     ---

     # BMad Build Auto Result

     Status: <final status>
     Blocking condition: <blocking condition, if any>
     ```
3. When this HALT wrote to `{plan_file}`, verify on disk that it holds the final `status` in frontmatter and a `## Auto Run Result` section whose `Status:` line matches it, so orchestrators reading either location agree. Follow **On Complete** below, then stop the workflow.

### On Complete

If anything appears below, follow it as the final terminal instruction before exiting; otherwise exit normally.

{{ workflow.on_complete }}

## Subagents

Using subagents when instructed is mandatory. If you cannot, HALT with status `blocked` and blocking condition `no subagents`.

Launch all the subagents a step calls for in **one message** — several **blocking** calls awaited together in the same turn — then wait for all their results before continuing; a step that calls for one subagent is that same message with one call. Never split a step's launches across messages, and never run one detached. Never run a subagent in the background / detached / async (e.g. `run_in_background: true`), and never end your turn to "await a completion notification." This workflow runs unattended: there is no event loop to resume a yielded turn, so a backgrounded subagent never hands control back and the run stalls. The only sanctioned way to end a turn is the HALT protocol above with an explicit terminal `status`.

## READY FOR DEVELOPMENT STANDARD

A oneshot plan is "Ready for Development" when its intent is clear, complete, coherent, and sufficient to implement and verify, its route choice and reason are recorded, and all template frontmatter fields are preserved.

A full plan is "Ready for Development" when:

- **Actionable**: Every task has a file path and specific action.
- **Logical**: Tasks ordered by dependency.
- **Testable**: All ACs use atomic EARS clauses, citing traced `REQ`, `INV`, and `OKR` IDs when the input supplies them (or preserving legacy Given/When/Then criteria when reading older stories), and each is a check the implementer can prove it met without pointing at code.
- **Surface-anchored**: ACs observe the outermost surface the intent references — never a more internal proxy for it.
- **Complete**: No placeholders or TBDs.
- **Sufficient**: No known requirement, acceptance, dependency, or implementation gaps remain unresolved.
- **Coherent**: No unresolved ambiguities or internal contradictions.

## Conventions

- Whenever this workflow captures or records a version-control revision, obtain the full canonical identifier directly from version control and preserve it verbatim.
- Pair any ID you cite with a short plain-English handle, leaving the ID out of chat when the user does not need the code, and give named files, headings, and URLs in chat as clickable links in the host's format. Plain paths in `{plan_file}` (Code Map, tasks, `context:`) stay relative to the project root, because the implementer resolves them from there; markdown links written into `{plan_file}` stay relative to `{plan_file}`'s directory.

## On Activation

### Step 1: Execute Prepend Steps

Execute each of these steps in order before proceeding (`_None._` means skip):

{{ workflow.activation_steps_prepend }}

### Step 2: Load Persistent Facts

Treat every entry below as foundational context you carry for the rest of the workflow run. Entries prefixed `file:` are paths or globs under `{project-root}` -- load the referenced contents as facts. All other entries are facts verbatim (`_None._` means none):

{{ workflow.persistent_facts }}

### Step 3: Execute Append Steps

Execute each of these steps in order (`_None._` means skip):

{{ workflow.activation_steps_append }}

Activation is complete after all activation steps have run.

## Workflow Execution

Follow the step files in order. Read one step fully, execute it, then load the next step only when directed. Do not skip, reorder, or pre-load steps.

## First Workflow Step

Read fully and follow: `{{ rendered("step-01-clarify-and-route.md") }}`.
