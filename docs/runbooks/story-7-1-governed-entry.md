# Story 7.1 governed entry for the Folder-first merge

26 December 2026 · **Historical / Completed for `ea27e0ac`** — Sections 1–5 completed on 2026-12-20 in commit `3bd8401a` (owner-accepted [G-6 run 50646958446](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-g6-sign-off-50646958446.json) and [source-only P1R](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-p1r-source-only-ea27e0ac.json) for `ea27e0ac`, preserving `d29c3433` and `5a42aabc`). Section 6 Q-4 and Q-6 fixes landed in commit `50ce40b0` and were reconciled in [deferred-work.md](../../_bmad-output/initiative-projects/deferred-work.md). On 2026-12-26, Story 7.1 closed for the bounded non-shipped SDK-writer source slice ([7.1-source-closure-receipt.json](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-source-closure-receipt.json)); G-4 persisted TRX rows (`6.1-P0`/Epic 8), live Story 7.16 FR-25 selection integration, Story 7.17 writer cutover, Story 7.2 upstream owner contracts, `NOT_READY`, and Story 8.11 release remain separate open gates. The original 19 December 2026 runbook text is preserved below for reference.

19 December 2026 · **Blocked** · Entry only. The next task is to prepare the persisted source fixture for review. No execution, owner acceptance or authority change follows from this runbook.

## What changed

| Record | Scope and consequence |
| --- | --- |
| [PR #15](https://github.com/Hexalith/Hexalith.Projects/pull/15) | Protected main was `ea27e0ac` at review. Its first parent is `d29c3433`. Its tree equals the PR tip `0b6824e7`. The ten changed files cover the non-shipped SDK writer and its tests. The merge has its own identity. Its embedded authority still lists only `5a42aabc`. |
| Local `61d216d8` | Separate child of `d29c3433` with the [ledger](../../_bmad-output/initiative-projects/production-authority.yaml#L233), validator, tests, byte protections, receipts and board context. Keep this authority workspace separate from the source under test. Neither branch contains the other's work. Leave the local changes and divergent submodule checkouts alone. |
| [Legacy sign-off](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-g6-sign-off-47255679907.json) | Only `5a42aabc`, Dapr 1.19.2, run 47255679907 attempt 1. Keep the fixed [P1R acceptance](../../_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json) and its historical scope intact. |
| [Successor sign-off](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-g6-sign-off-50488262090.json) | Only `d29c3433`, Dapr 1.19.3. [Run 50488262090, attempt 1, job 155789765737](https://github.com/Hexalith/Hexalith.Projects/actions/runs/50488262090/job/155789765737), artifact 17310669647. Downloaded ZIP, result, execution admission and P1R receipt hashes match the sign-off. Preserve it. |
| [Merge push job](https://github.com/Hexalith/Hexalith.Projects/actions/runs/50533899441/job/155927639821) | Exit 1 during audit. Default November policy requires retired EventStore `.github/workflows/integration.yml`. The P1R replay job passed. Neither job supplies the merge's required successor evidence. No manual dispatch found for this SHA at review. Do not retry the push to qualify it. |

**Provenance finding for the owners.** The [accepted successor receipt](../../_bmad-output/implementation-artifacts/evidence/epic7/7.1-p1r-source-only-d29c3433.json) names `d29c3433`. Its evidence digest `56215af4d2996864fe555deab98d4bddbbf6fb12acf76f15a70425e5644f75ce` matches the retained attempt 02 below. Both the candidate and source record say `887e17f4`. Its coordinator reports SDK 11.0.100. The guard checks the receipt against the sign-off without reopening that campaign. Ask the four P1R reviewers to explain the earlier decision and record its limits. Preserve the formal acceptance. Never describe that packet as a fresh run on either later commit.

**Shortest route.** Keep protected main at the target through dispatch. Reuse verified inputs from the [December 19 selection](../../tools/qualification/selections/2026-12-19-dapr-runtime-1193.json) and [policy](../../tools/qualification/g6-current-policy-2026-12-19-dapr-runtime-1193.json). All 14 root pins and both files match the signed predecessor. The [December 8 plan](../../_bmad-output/initiative-projects/plan-7-1-g6-dapr-1-19-3-successor.md) prepared a different Platform pin and catalog pair. Do not repeat its pin changes, reuse stale graphs or assume its old restore blocker applies. The merged files fall outside the listed material prefixes, but reuse is disabled and the [admission check](../../tools/qualification/g6_successor.py#L273) requires the exact source. A new persisted result, four-role P1R acceptance, two-role execution approval, fresh hosted G-6, result acceptance and separate Projects enrollment are all required here.

**Feasibility decision now.** The [local validator](../../tools/planning/validate_production_authority.py#L616) fixes the successor sign-off, selection and P1R paths and digests, and permits exactly one preserved legacy candidate. No data-only transition can admit a third revision. Confirm the Projects authority owner can separately provide reviewed support for the third exact candidate before spending on live runs. The current restriction forbids changing this validator. Without an owner-supplied successor validator, stop at evidence handoff even if everything passes. Do not replace a receipt, relax a check, combine the branches first or move the target to an authority commit.

## 1. Freeze and verify

Use Bash from the original Projects authority root. Keep the variables and shell functions for later blocks. Run each block only at its stated checkpoint. Use a new durable directory per attempt and keep it outside scratch. The commands below assume an unmodified local authority baseline for the evidence and validator from `61d216d8`. The sibling evidence path is local to this workstation. On another host obtain the same verified packet. Stop on any discrepancy, ambiguous result, failed command or missing prerequisite. Retain safe metadata only, including failures.

```bash
set -euo pipefail
unset PYTHONOPTIMIZE
export A="$PWD" R=Hexalith/Hexalith.Projects
export SHA=ea27e0acf6fcee24c57e565d8c129f3187e80843
export SEL=tools/qualification/selections/2026-12-19-dapr-runtime-1193.json
export POL=tools/qualification/g6-current-policy-2026-12-19-dapr-runtime-1193.json
export V=tools/planning/validate_production_authority.py
export ES=23acd54c4203144349dd2f1420439092823d0eb9
export KEEP="$A/../qualification-evidence/projects-p1r-887e17f4-20261218"
export H=_bmad-output/implementation-artifacts/evidence/epic7
export PYTHONDONTWRITEBYTECODE=1
umask 077
E=$(mktemp -d "$A/../qualification-evidence/projects-7.1-ea27e0ac.XXXXXXXX")
export E
printf 'Evidence directory %s\n' "$E"
python3 "$V" --story-id 7.1
python3 "$V" --validate-index
git status --short --branch
git log -4 --oneline --graph HEAD origin/main
sha256sum "$KEEP/attempt-02/candidate-result.json" "$KEEP/attempt-02-runner.patch"
jq .projectsRevision "$KEEP/attempt-02/"{candidate-result,source}.json
jq .sdk "$KEEP/attempt-02/coordinator.json"
jq .evidenceSha256 "$H/7.1-p1r-source-only-d29c3433.json"
check_projects_main() {
  test "$(gh api "repos/$R/branches/main" --jq 'select(.protected==true)|.commit.sha')" = "$SHA"
  test "$(gh api "repos/$R/actions/workflows/ci.yml" --jq .state)" = active
}
check_projects_main
cat > "$E/freeze.sh" <<'FREEZE'
S="$TMPDIR/projects"
git clone -q --local --no-checkout --no-recurse-submodules "$A" "$S"
cd "$S"
git checkout -q --detach --no-recurse-submodules "$SHA"
git submodule init -q
while read -r key path; do
  [[ "$path" == references/* && "$path" != references/*/* ]]
  git clone -q --local --no-checkout --no-recurse-submodules "$A/$path" "$path"
  git -C "$path" checkout -q --detach --no-recurse-submodules "$(git rev-parse "HEAD:$path")"
  test ! -s "$path/.git/objects/info/alternates"
done < <(git config -f .gitmodules --get-regexp '^submodule\..*\.path$')
test ! -s .git/objects/info/alternates
test "$(git rev-parse HEAD)" = "$SHA"
test "$(git rev-parse HEAD:.github/workflows/ci.yml)" = 3f7adb3d66836a8627607b740c779353d38b6ea4
git diff --exit-code d29c3433 HEAD -- references .gitmodules global.json .github tools/qualification
git submodule status
git -C references/Hexalith.Builds cat-file -e 53b8ac80c4758a8df5f472be36ec87771a4a5cef:Props/Directory.Packages.props
git -C references/Hexalith.Builds cat-file -e 66bafeb09d3c2871118887e5e2fae842335201c2:Props/dapr-toolchain-sha256.json
python3 -B - <<'PY'
import os, sys, json, pathlib
sys.path.insert(0,"tools/qualification")
import g6_successor as gate
P = pathlib.Path
s = gate.frozen_source(P.cwd())
c = json.loads((P(os.environ["A"])/os.environ["H"]/"7.1-g6-sign-off-50488262090.json").read_bytes())["candidate"]
assert len(s["rootGitlinks"]) == 14 and s["rootGitlinks"] == c["rootGitlinks"]
assert s["rootSha"] == os.environ["SHA"]
for k in ("policy","selection"):
    assert gate.sha(P(c[k+"Path"]).read_bytes()) == c[k+"Sha256"]
print("Verified checkout, root map, policy and selection")
PY
FREEZE
run-with-temp bash -euo pipefail -c 'source "$E/freeze.sh"' | tee "$E/source.txt"
```

The disposable copies use local Git objects from the owning workspace. No nested repositories are initialized. If a local object is unavailable, obtain a complete verified object source. Keep all 14 pins. A clean checkout built this way already reproduced exit 1 from `python3 "$A/$V" --start-story 7.1 --scope governed --workspace-root "$A" --source-checkout "$S"`. The validator required `d29c3433` or `5a42aabc` and found `ea27e0ac`. Stop governed work there.

### Local checks before the live campaign

Run in a new disposable checkout. Use the exact restore block from the workflow blob verified above, including the Conversations mapper and McpCli wrapper. Check the Platform package graph independently in the hosted lane. Never supply simulated GitHub context as evidence.

```bash
run-with-temp bash -euo pipefail <<'JOB'
source "$E/freeze.sh"
test "$(dotnet --version)" = 11.0.101
python3 -B -m unittest tests/tools/test_*g6*.py tests/tools/test_run_ci_workflow_gates.py
pwsh -NoProfile -File ./tests/tools/run-ci-workflow-gates.ps1
export RUNNER_TEMP="$TMPDIR" G6_OUTPUT="$TMPDIR/local" G6_POLICY="$POL"
sed -n '269,333p' .github/workflows/ci.yml | sed 's/^          //' > "$TMPDIR/restore.sh"
bash -euo pipefail "$TMPDIR/restore.sh"
python3 -B references/Hexalith.Builds/Tools/g6_current.py audit \
  --workspace . --policy "$POL" --out .g6-current-evidence/local/audit.json
cp .g6-current-evidence/local/audit.json "$E/audit.json"
jq -e --arg sha "$SHA" '.source.rootSha==$sha and .tupleApproved==true and .issues==[]' "$E/audit.json"
JOB
```

Verify all 11 resolved projects and the effective tuple including SDK 11.0.101, Aspire 17.0.1, the approved Toolkit preview, Dapr CLI/packages 1.19.1 and runtime 1.19.3. Record the measured fingerprint. Keep Projects Builds `3dd0b297` and Platform-selected Builds `53b8ac80` distinct despite identical catalog bytes. Verify Platform `c65df3ff`, workflow execution `6ad5854a`, archive producer `66bafeb0`, four binary hashes and the digest-pinned base against the selection. No new tuple approval is needed if every reviewed input still matches. Stop for owner review on drift.

## 2. Obtain a fresh persisted source-only P1R

Follow the [qualification design](../../_bmad-output/planning-artifacts/architecture/solution-design-story-7-1-main-qualification.md) with the current pins. The EventStore runner at `23acd54c` demands Projects `86e6c0f4`. The retained runner patch (SHA-256 `d34d256199735e5b456f93365facfb0030075cf2dc0c381eaaed1295c527a851`) demands `887e17f4`. Neither can run unchanged. The retained admission helper also hardcodes December 18.

Use this read-only rehearsal to verify the starting fixture. It applies the old patch in scratch and reproduces the **old** audit only. Retain its output separately from the fresh campaign.

```bash
run-with-temp bash -euo pipefail <<'JOB'
git clone -q --local --no-checkout --no-recurse-submodules "$A/references/Hexalith.EventStore" "$TMPDIR/review"
cd "$TMPDIR/review"
git checkout -q --detach --no-recurse-submodules "$ES"
P=tools/p1r-source-qualification
printf '%s  %s\n' d34d256199735e5b456f93365facfb0030075cf2dc0c381eaaed1295c527a851 "$KEEP/attempt-02-runner.patch" | sha256sum -c -
git apply --check "$KEEP/attempt-02-runner.patch"
git apply "$KEEP/attempt-02-runner.patch"
git grep -nE '887e17f4|11[.]0[.]100|sdk_image=' -- "$P"
python3 -B "$P/audit.py" "$KEEP/attempt-02" --output "$E/historical-replay.json"
cmp "$E/historical-replay.json" "$KEEP/attempt-02/candidate-result.json"
JOB
```

1. In a disposable standalone EventStore clone at the source pin, have the EventStore owner and Test Architect review a complete fixture-only patch against that pin. Use the retained patch as a reference. Bind `run.sh`, `source.py`, `audit.py`, tests and the embedded `fixture.patch` to the merge. Verify all hashes, predecessor inputs and unchanged case map. Review the SDK image, installed SDK and runtime assertions explicitly. The historical fixture checks 11.0.100. Obtain an explicit compatibility disposition or a reviewed fixture using 11.0.101. Never relabel observations or change dependency pins. Save the reviewed delta as `$E/runner.patch` and its independently approved digest in `$E/runner.sha256` in sha256sum format for `runner.patch`.
2. Verify Linux amd64, non-root Docker access, private engine and SDK images at reviewed digests, archive access and source objects. Both fresh Debug cohorts must compile EventStore `23acd54c`. Keep PackageMode `dd6675c3` in the map and out of compilation. Verify project edges, assembly hashes, both catalog blobs and nested provenance by Git object only.
3. **After separate live campaign authorization**, run once. Use a fresh directory for a new attempt. Preserve all earlier packets.

```bash
check_projects_main
run-with-temp bash -euo pipefail <<'JOB'
source "$E/freeze.sh"
(cd "$E" && sha256sum -c runner.sha256)
git clone -q --local --no-checkout --no-recurse-submodules "$S/references/Hexalith.EventStore" "$TMPDIR/fixture"
cd "$TMPDIR/fixture"
git checkout -q --detach --no-recurse-submodules "$ES"
git cat-file -e cd940f7da2ec8f4bb2f9c965ccb8e891ebd78508:deploy/dapr/qualification/runtime-lock-1.19.3.json
git apply --check "$E/runner.patch"
git apply "$E/runner.patch"
P=tools/p1r-source-qualification
D=_bmad-output/implementation-artifacts/evidence/p1r-story-7-1-20261130/private-engine-03/run
mkdir -p "$D"
cp "$KEEP/attempt-02/predecessor-fixture.patch" "$D/candidate-fixture.patch"
cp "$KEEP/attempt-02/predecessor-case-disposition.json" "$D/support-boundary-disposition.json"
cmp "$P/case-map.json" "$KEEP/attempt-02/case-map.json"
python3 -B -m unittest discover -s "$P" -p 'test_*.py'
run-with-temp bash "$P/run.sh" "$SHA" "$E/attempt-01" "$S" "$S/references/Hexalith.Builds"
python3 -B "$P/audit.py" "$E/attempt-01" --output "$E/replay.json"
cmp "$E/attempt-01/candidate-result.json" "$E/replay.json"
jq -e --arg sha "$SHA" --arg es "$ES" '
 .projectsRevision==$sha and .eventStoreRevision==$es and
 .status=="technical-pass-owner-acceptance-pending" and .candidate==true and
 .resultAccepted==false and .p1rUsable==false and .authorityEffect=="none" and
 has("writableRollback") and .writableRollback==null' "$E/replay.json"
jq -e --arg sha "$SHA" --slurpfile prev "$A/$H/7.1-g6-sign-off-50488262090.json" \
 '.projectsRevision==$sha and .rootGitlinks==$prev[0].candidate.rootGitlinks' "$E/attempt-01/source.json"
sha256sum "$E/attempt-01/candidate-result.json" "$E/replay.json"
JOB
```

Retain the complete sanitized packet with native XML, case map, fixture delta, source, graph, runtime and cleanup receipts, command outcomes and checksums. Independently audit all bound files. Compare to 104 cases (100 supported, two containment, two refusals), 17,953 assertions and 159 profiles. Investigate any delta. Require zero missing, failed or skipped cases, authenticated two-peer Redis/Dapr with mTLS and independently verified Sentry, denial and isolation, replay and projections, both fenced fresh restores through head 13 at floor 5, injected failures, unchanged sentinel and complete cleanup. Writable rollback stays null.

## 3. Obtain decisions in order

Use the [receipt contract](../../tools/qualification/selections/README.md) and [role checks](../../tools/qualification/g6_successor.py#L192). The previous approver's name alone grants nothing. Keep owner confirmations and unapproved drafts outside the source.

| Order | Required decision and binding |
| --- | --- |
| 1 | EventStore Owner, Builds Owner, Solution Architect and Test Architect each approve the exact persisted result. Form `hexalith.projects.g6-source-only-p1r-acceptance.v1` with proposed status `accepted`, source root SHA and all gitlinks, raw policy digest, both catalog identities, Dapr identities and archive authority, and `evidenceSha256` of the new raw candidate file. Save only the completed receipt as `$E/p1r.json`. |
| 2 | Builds Owner and named G-6 Policy Owner (Jérôme Piquot) separately approve `hexalith.projects.g6-successor-admission.v1` for `executionScope=ci`, exact `sourceRevision`, raw `selectionSha256` and `p1rSha256` of the final decoded receipt bytes, including any newline. Preserve approved admission JSON without a terminal newline as `$E/admission.json`. |
| 3 | Obtain explicit repository variable write permission, then separate authorization for one manual dispatch. Neither approval follows from the six technical decisions. |
| 4 | After evidence review, G-6 Policy Owner, Builds Owner, Platform Owner and Test Architect explicitly accept the exact hosted result. Record each name, role, UTC date, decision and review reference. Then seek a distinct Projects authority decision for entry only and preservation of both predecessors. |

Each pre-run decision needs `decision=approved`, full `approvedBy`, whole-second UTC `approvedAtUtc`, distinct `reference` and `subjectSha256`. Use six distinct references separate from both policy approvals. For each unsigned JSON subject (without decisions), run this from a frozen checkout with `FILE` set to the absolute draft path. A changed subject invalidates its approvals and all downstream bindings.

```bash
PYTHONPATH=references/Hexalith.Builds/Tools:tools/qualification python3 -B - "$FILE" <<'PY'
import sys, pathlib, g6_current as api, g6_successor as gate
subject = gate.json_object(pathlib.Path(sys.argv[1]).read_bytes(), "draft")
subject.pop("decisions", None)
roles = gate.P1R_ROLES if "evidenceSha256" in subject else gate.EXECUTION_ROLES
for role in sorted(roles):
    print(role, api.digest({"role": role, "subject": subject}))
PY
```

## 4. Hosted qualification only after authorization

Check both completed records against the frozen inputs before provisioning. The job repeats these checks and seals the receipts. Use repository-level variables. Have the operator preserve prior values privately and agree on restoration before changing either. Keep the approved pair stable throughout the job. Stop on partial writes, concurrent writers, drift or uncertain dispatch. Do not retry automatically.

```bash
check_projects_main
run-with-temp bash -euo pipefail <<'JOB'
source "$E/freeze.sh"
PYTHONPATH=references/Hexalith.Builds/Tools:tools/qualification python3 -B - <<'PY'
import os, pathlib, g6_current as api, g6_successor as gate
P = pathlib.Path
d = P(os.environ["E"])
p = gate.json_object((d/"p1r.json").read_bytes(), "P1R")
a = gate.json_object((d/"admission.json").read_bytes(), "execution")
s = gate.json_object(P(os.environ["SEL"]).read_bytes(), "selection")
policy = api.policy_document(P(os.environ["POL"]))
refs = gate.role_decisions(p, gate.P1R_ROLES, "P1R", api)
refs |= gate.role_decisions(a, gate.EXECUTION_ROLES, "execution", api)
assert len(refs)==6 and refs.isdisjoint({policy["approval"]["reference"],
    api.policy_document(P(gate.HISTORICAL_POLICY))["approval"]["reference"]})
assert a["decisions"]["g6PolicyOwner"]["approvedBy"]==policy["approval"]["approvedBy"]
assert a["executionScope"]=="ci" and p["status"]=="accepted"
assert p["source"]==gate.frozen_source(P.cwd()) and p["policySha256"]==s["policy"]["sha256"]
assert p["catalogs"]=={k:s["catalogs"][k] for k in ("projects","platform")}
assert p["dapr"]==dict(cli="1.19.1",runtime="1.19.3",dotnetPackages="1.19.1",
                      archiveAuthority=s["archives"]["authority"])
PY
JOB
sha256sum "$A/$SEL" "$A/$POL" "$E/p1r.json" "$E/admission.json"
test "$(jq -r .source.rootSha "$E/p1r.json")" = "$SHA"
test "$(jq -r .evidenceSha256 "$E/p1r.json")" = "$(sha256sum "$E/replay.json" | cut -d' ' -f1)"
test "$(jq -r .sourceRevision "$E/admission.json")" = "$SHA"
test "$(jq -r .p1rSha256 "$E/admission.json")" = "$(sha256sum "$E/p1r.json" | cut -d' ' -f1)"
test "$(jq -r .selectionSha256 "$E/admission.json")" = "$(sha256sum "$A/$SEL" | cut -d' ' -f1)"
base64 -w0 "$E/p1r.json" > "$E/p1r.b64"
check_projects_dispatch() {
  check_projects_main
  gh api "repos/$R/actions/workflows/ci.yml/runs?event=workflow_dispatch&branch=main&per_page=100" \
    --paginate --jq '.workflow_runs[] | select(.status!="completed") | .id' | jq -se 'length==0'
}
check_projects_dispatch
# Only with variable-write permission
gh variable set G6_SUCCESSOR_P1R_B64 -R "$R" < "$E/p1r.b64"
gh variable set G6_SUCCESSOR_ADMISSION -R "$R" < "$E/admission.json"
gh api "repos/$R/actions/variables/G6_SUCCESSOR_P1R_B64" | jq -ej .value | cmp - "$E/p1r.b64"
gh api "repos/$R/actions/variables/G6_SUCCESSOR_ADMISSION" | jq -ej .value | cmp - "$E/admission.json"
```

**Only after a separate dispatch decision**, repeat the readbacks and verify the active workflow and protected tip. The workflow accepts the selection path as its sole input. A branch race must fail closed.

```bash
check_projects_dispatch
gh workflow run ci.yml -R "$R" --ref main -f "g6-successor-selection=$SEL"
gh run list -R "$R" --workflow ci.yml --branch main --event workflow_dispatch \
  --json databaseId,headSha,createdAt,status,url
```

Set `RUN` and `ATT` to the uniquely identified dispatch ID and attempt. Wait for completion. Record the URL, attempt, workflow and job IDs, conclusions and summary hashes. Save failure diagnostics separately on any failure. A skipped gate or missing artifact blocks acceptance.

```bash
: "${RUN:?confirmed dispatch ID}" "${ATT:?confirmed attempt}"
URL="repos/$R/actions/runs/$RUN"
gh api "$URL/attempts/$ATT" > "$E/run.json"
jq -e --arg sha "$SHA" '.event=="workflow_dispatch" and .head_branch=="main" and
 .head_sha==$sha and .path==".github/workflows/ci.yml" and .conclusion=="success"' "$E/run.json"
gh api "$URL/attempts/$ATT/jobs?per_page=100" > "$E/jobs.json"
jq -e '.total_count==(.jobs|length) and
 ([.jobs[]|select(.name=="Validate workflow policy")|.conclusion]==["success"])' "$E/jobs.json"
JOB=$(jq -er --arg sha "$SHA" '[.jobs[]|select(.name=="G-6 current runtime qualification"
 and .head_sha==$sha and .conclusion=="success")]|select(length==1)|.[0].id' "$E/jobs.json")
export NAME="g6-current-$SHA-$RUN-$ATT"
gh api "$URL/artifacts?per_page=100" > "$E/artifacts.json"
jq -e --arg n "$NAME" '.artifacts|map(select(.name==$n and .expired==false))|
 select(length==1)|.[0]' "$E/artifacts.json" > "$E/artifact.json"
ID=$(jq -er .id "$E/artifact.json")
gh api "repos/$R/actions/artifacts/$ID/zip" > "$E/g6.zip"
test "sha256:$(sha256sum "$E/g6.zip" | cut -d' ' -f1)" = "$(jq -er .digest "$E/artifact.json")"
printf 'Job %s, artifact %s\n' "$JOB" "$ID"
python3 -B - <<'PY'
import os, json, hashlib, zipfile
from pathlib import Path
p = Path(os.environ["E"])
with zipfile.ZipFile(p/"g6.zip") as z:
    assert len(set(z.namelist())) == len(z.namelist()) and z.testzip() is None
    raw = z.read("result.json")
    r = json.loads(raw)
    q = r["qualification"]
    b = q["environment"]["successor"]
    assert b["hosted"]["artifactName"] == os.environ["NAME"]
    assert b["source"]["rootSha"] == r["audit"]["source"]["rootSha"] == os.environ["SHA"]
    assert z.read("source-mapping/successor-p1r.json") == (p/"p1r.json").read_bytes()
    assert z.read("source-mapping/successor-admission.json") == (p/"admission.json").read_bytes()
    for name, digest in q["environment"]["governedReceiptSha256"].items():
        assert hashlib.sha256(z.read(name)).hexdigest() == digest
    for phase in ("before", "after"):
        assert json.loads(z.read(f"audit-{phase}.json")) == r["audit"]
    assert q["status"] == "qualified" and all(q["cleanup"].values())
    for name, n in (("support",33),("qualifier",1)):
        assert q["tests"][name] == dict(total=n, passed=n, failed=0, skipped=0)
    print("result.json", hashlib.sha256(raw).hexdigest(), "internal", r["artifactSha256"])
    print(r["audit"]["materialInputs"])
PY
```

Compare both raw hashes and all IDs to the job summary. Retain the ZIP before its 30-day expiry. Verify `GITHUB_SHA`, workflow SHA, checkout, receipt, full map and run against the frozen SHA. Require successful Builds compact validation and [retained evidence validation](../../tools/qualification/g6_successor.py#L678) in the governed job. Inspect the complete graph including Platform, before/after audits, current fingerprint, internal digest, 10 AppHost builds, fresh binaries, 21 selectors yielding 33/33 support cases, 1/1 real PostgreSQL two-sidecar stop/restart, native CTRF and all three capture documents, pinned images and launched tool identities, Redis version and PONG, zero skips or failures and all cleanup proofs. An upload or green local test alone establishes none of this. Restore variables only under the agreed operator authorization after the job ends.

## 5. Authority handoff and validation

1. After result acceptance, deliver the exact new receipt bytes, admission, evidence packet and owner decisions to Projects. Use new paths under `_bmad-output/implementation-artifacts/evidence/epic7/` for `7.1-p1r-source-only-ea27e0ac.json` and `7.1-g6-sign-off-<run>.json`. Bind the same fields as the predecessor sign-off, including raw SHA-256 values, source, full root map, tuple, policy, selection, both catalogs, archive and execution identities, fingerprint, run, attempt, job, artifact, results and scope exclusions. Protect raw bytes from line-ending conversion.
2. **External dependency.** A separately authorized authority maintainer must supply a reviewed validator and tests supporting the exact new candidate alongside both existing candidates. No such path exists in either current checkout. No validator edit is authorized here. Require rejection of later SHAs, receipt and source substitutions, missing roots, dirty or hidden files, scope expansion and prerequisite overrides. Keep the approved baseline and both prior candidates usable only on their own exact inputs.
3. In a separate authority workspace carrying forward all eight files of `61d216d8`, the owner stages the complete reviewed candidate on disk. Include the v7 tree, BMad reader, `_bmad-output/test-artifacts/` (including Story 6.7 source closure), fixed P0/P1R and `_bmad-output/implementation-artifacts/deferred-work.md`, all pinned prerequisite receipts, dated policy and selection, new evidence and candidate-only governance metadata. Keep `current_checkout_usable: false`, existing ticket status, isolated acceptance, Story 6.7, P1/P2, DW-63, DW-100, frozen v6 and historical gates intact. Reconcile only the 7.1 qualification note and exact-source warning when authorized. Never copy authority files into the frozen source.
4. Only when that dependency is delivered, set `C` to the absolute staged authority workspace and `LIVE` to the authorized final authority root. Run the pre-publication checks below. Stop on any nonzero exit. The separate owner-controlled promotion requires its own permission. Run the live checks afterward.

```bash
: "${C:?owner-supplied authority candidate}"
python3 "$C/$V" --validate-index --workspace-root "$C"
(cd "$C" && run-with-temp python3 -B -m unittest tests/tools/test_production_authority_guard.py)
```

```bash
: "${LIVE:?approved live authority workspace}"
export LIVE
(cd "$LIVE" && python3 "$V" --validate-index && python3 "$V" --story-id 7.1)
run-with-temp bash -euo pipefail <<'JOB'
source "$E/freeze.sh"
python3 "$LIVE/$V" --start-story 7.1 --scope governed \
  --workspace-root "$LIVE" --source-checkout "$S"
JOB
```

The live authority can advance independently of the frozen source. Use its own validator even if the historical checkout contains an older copy. The required result is exit 0 and `PASS: Story 7.1 entry scope governed` for exactly the merge. Index success, generic BMad readiness, isolated scope or either old checkout cannot replace it. Repeat the check on the clean intended checkout immediately before any separately authorized build. A future commit needs its own authority assessment.

## 6. Build and closure remain separate

Only after the live pass, resume the original prompt for Q-4 (omit TaskId on changed-request conflicts) and Q-6 (abandonment checks task step before message identity and enforces optional expected version). Preserve the [deferred findings](../../_bmad-output/initiative-projects/deferred-work.md) and local build record. Its earlier guard checked `d29c3433`. No re-slice, rollback, product or UX change is indicated.

Then assess [Story 7.1 closure](../../_bmad-output/planning-artifacts/epics.md#story-71-activate-a-project-with-exactly-one-authorized-folder) separately. Reconcile all acceptance and persisted restart, replay, fencing, authorization and audit evidence, G-4 persisted rows and live positive Story 7.16 selection integration. Whole-story 7.16 completion is no entry prerequisite. Do not start 7.2. Story 7.17 owns fenced writer cutover with G-5 and its own prerequisites. Story 8.11 owns release. Entry grants neither.

## Next BMad prompt

```text
$bmad-build — Prepare Story 7.1 qualification evidence only, as a standalone
fixture task. Read docs/runbooks/story-7-1-governed-entry.md from the local
Projects authority workspace. Follow AGENTS.md. Run section 1 and stop on
drift. Target protected main ea27e0acf6fcee24c57e565d8c129f3187e80843.
Preserve 61d216d8, all local changes, both earlier acceptances and all pins.
Reconcile the 56215af4 evidence discrepancy and document the SDK decision
needed from EventStore and Test Architecture. Prepare and test only the
section 2 fixture-only delta in disposable storage. Retain a reviewable patch,
hashes, exact commands, preflight results and owner questions outside scratch.
Do not start a story, edit the validator, ledger, tickets, product or pins,
or claim approval. Stop for fixture review and explicit live-run permission.
No live campaign, variable writes, hosted dispatch, commits, pushes or merges.
No Q-4/Q-6 implementation, 7.2, closure or cutover. Report the next authorized
command and any blocker. Later sections require their own decisions.
```
