"""Admission and retained-proof checks for the opt-in Dapr 1.19.3 G-6 lane."""
from __future__ import annotations

import base64
from dataclasses import dataclass
import datetime as dt
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess

from install_g6_current_tools import (
    ARCHIVE_AUTHORITY, ARCHIVE_PLATFORM, SHA256, SUCCESSOR_BINARIES, SUCCESSOR_PAIR,
    successor_archive_identities,
)

BUILDS = "references/Hexalith.Builds"
PLATFORM = "references/Hexalith.Platform"
EVENTSTORE = "references/Hexalith.EventStore"
RETIRED_EVENTSTORE_WORKFLOW_RELATIVE = ".github/workflows/integration.yml"
RETIRED_EVENTSTORE_WORKFLOW = f"{EVENTSTORE}/{RETIRED_EVENTSTORE_WORKFLOW_RELATIVE}"
EVENTSTORE_SUPPORT_ORACLE = (
    f"{EVENTSTORE}/tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/"
    "IdempotencyAdmissionOq8PostgresqlTests.cs"
)
HISTORICAL_POLICY = "tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json"
SELECTION_PATH = re.compile(r"tools/qualification/selections/[a-z0-9][a-z0-9-]*\.json")
POLICY_PATH = re.compile(r"tools/qualification/g6-current-policy-[a-z0-9-]+\.json")
GIT_SHA = re.compile(r"[0-9a-f]{40}")
OCI_IMAGE = re.compile(r"[a-z0-9][a-z0-9./:_-]*@sha256:([a-f0-9]{64})")
OLD_DAPR_DIGESTS = {
    "1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb",
    "19e777232b0e6e461d893a794d40e800447db75e657736e6341e80a5e4c84f3e",
    "bad0f85d4bcf62e76d995adca8dc460788f8bd60ec4b9dd4db0ccc77c935b928",
}
CATALOG_PATH = "Props/Directory.Packages.props"
CATALOG_RECEIPT = "source-mapping/catalog-acquisition.json"
ADMISSION_RECEIPT = "source-mapping/successor-admission.json"
P1R_RECEIPT = "source-mapping/successor-p1r.json"
PREPARATION_RECEIPT = "source-mapping/successor-preparation.json"
ARCHIVE_MANIFEST = "source-mapping/dapr-archive-manifest.json"
ARCHIVE_RECEIPT = "source-mapping/dapr-archive-acquisition.json"
RUNTIME_RECEIPT = "runtime-provenance.json"
PLATFORM_HOST = f"{PLATFORM}/apphost.cs"
PLATFORM_GRAPH_ROOT = "platform-apphost-graph"
PLATFORM_GRAPH = f"{PLATFORM_GRAPH_ROOT}/{PLATFORM}/obj/project.assets.json"
FIXTURE_RECEIPT = "fixture-observation-provenance.json"
ADMISSION_ENV = "G6_SUCCESSOR_ADMISSION"
P1R_ENV = "G6_SUCCESSOR_P1R_B64"
EXECUTION_EVENT = "workflow_dispatch"
# The selection digest binds each reviewed execution to one hosted event.
EXECUTION_JOBS = {
    ("ci", EXECUTION_EVENT): "g6-current",
    ("ci", "push"): "g6-current",
    ("ci", "schedule"): "g6-current",
    ("release", EXECUTION_EVENT): "release",
}
HOSTED_REF = "refs/heads/main"
HOSTED_REPOSITORY = "Hexalith/Hexalith.Projects"
ARTIFACT_NAME = "g6-current"
CONTROL_PLANE_PORTS = {"placement": 50005, "scheduler": 50006}
P1R_POSTGRES_IMAGE = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
P1R_REDIS_IMAGE = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
NATIVE_REPORTS = ("qualifier-ctrf.json", "support-ctrf.json")
CAPTURES = ("observations.json", "test-results.json", "deterministic-support.json")
RECEIPTS = (ADMISSION_RECEIPT, P1R_RECEIPT, CATALOG_RECEIPT, PREPARATION_RECEIPT, ARCHIVE_MANIFEST, ARCHIVE_RECEIPT,
            RUNTIME_RECEIPT, PLATFORM_GRAPH, FIXTURE_RECEIPT, "audit-before.json", "audit-after.json",
            *(f"native/{name}" for name in NATIVE_REPORTS), *(f"capture/{name}" for name in CAPTURES),
            "cleanup.json")


class AdmissionError(RuntimeError):
    """An input or proof was not eligible for governed qualification."""


def require(condition, message: str) -> None:
    if not condition:
        raise AdmissionError(message)


def sha(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest()


def matches(pattern, value) -> bool:
    return isinstance(value, str) and pattern.fullmatch(value) is not None


def fields(value, expected: set[str], label: str) -> None:
    require(isinstance(value, dict) and set(value) == expected, f"Invalid {label} fields")


def json_object(raw: bytes, label: str) -> dict:
    def unique(pairs):
        result = {}
        for key, value in pairs:
            require(key not in result, f"Duplicate field in {label}")
            result[key] = value
        return result

    def invalid_constant(_value):
        raise AdmissionError(f"Invalid JSON constant in {label}")

    require(0 < len(raw) <= 2 * 1024 * 1024, f"Invalid {label} byte length")
    value = json.loads(raw.decode("utf-8"), object_pairs_hook=unique, parse_constant=invalid_constant)
    require(isinstance(value, dict), f"Invalid {label} JSON object")
    return value


def file_bytes(root: Path, relative: str) -> bytes:
    path = root / relative
    require(path.is_file() and path.resolve() == path, f"Missing or nonregular proof input: {relative}")
    with path.open("rb") as stream:
        raw = stream.read(2 * 1024 * 1024 + 1)
    require(len(raw) <= 2 * 1024 * 1024, f"Proof input exceeds its byte limit: {relative}")
    return raw


def retain_new(output: Path, relative: str, raw: bytes) -> None:
    path = output / relative
    path.parent.mkdir(parents=True, exist_ok=True)
    require(path.parent.resolve() == path.parent and not path.is_symlink(),
            f"Successor output path escapes this run: {relative}")
    with path.open("xb") as stream:
        stream.write(raw)


def git(repo: Path, *args: str) -> bytes:
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
    env.update(GIT_OPTIONAL_LOCKS="0", GIT_NO_REPLACE_OBJECTS="1", GIT_NO_LAZY_FETCH="1",
               GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1", GIT_TERMINAL_PROMPT="0")
    result = subprocess.run(["git", "-c", "core.fsmonitor=false", "-c", "status.submoduleSummary=false",
                             "-C", str(repo), *args], env=env, capture_output=True, timeout=30, check=False)
    require(result.returncode == 0, f"Could not inspect frozen Git input ({args[0]})")
    return result.stdout


def git_entries(data: bytes) -> dict:
    entries = {}
    for item in data.split(b"\0"):
        if item:
            meta, path = item.split(b"\t", 1)
            entries[path.decode("utf-8")] = meta.decode("ascii").split()
    return entries


def tree_entry(repo: Path, revision: str, relative: str) -> list:
    return git_entries(git(repo, "ls-tree", "-z", revision, "--", relative)).get(relative, [])


def git_blob(repo: Path, revision: str, relative: str) -> tuple[bytes, str]:
    entry = tree_entry(repo, revision, relative)
    require(len(entry) == 3 and entry[0] in {"100644", "100755"} and entry[1] == "blob"
            and matches(GIT_SHA, entry[2]), f"Frozen source is missing a regular Git blob: {relative}")
    return git(repo, "cat-file", "blob", entry[2]), entry[2]


def frozen_source(root: Path) -> dict:
    head = git(root, "rev-parse", "--verify", "HEAD^{commit}").decode("ascii").strip()
    require(matches(GIT_SHA, head), "Frozen Projects HEAD is not an exact commit")
    links = {path: meta[2] for path, meta in git_entries(git(root, "ls-tree", "-r", "-z", head)).items()
             if meta[:2] == ["160000", "commit"]}
    modules = git(root, "config", "--blob", f"{head}:.gitmodules", "--get-regexp", r"^submodule\..*\.path$")
    declared = [line.split(" ", 1)[1] for line in modules.decode("utf-8").splitlines()]
    require(len(declared) == len(set(declared)) and set(declared) == set(links)
            and {BUILDS, PLATFORM, EVENTSTORE, EVENTSTORE + ".PackageMode"} <= set(links),
            "Root gitlink and submodule declaration closure differs")
    for repo in (root, *(root / path for path in links)):
        relative = repo.relative_to(root).as_posix()
        require(repo.resolve() == repo and git(repo, "rev-parse", "--show-toplevel").decode().strip() == str(repo),
                f"Required direct checkout is unavailable: {relative}")
        actual = git(repo, "rev-parse", "--verify", "HEAD^{commit}").decode("ascii").strip()
        require(actual == (head if repo == root else links[relative]), f"Frozen checkout revision differs: {relative}")
        require(not git(repo, "status", "--porcelain=v1", "--untracked-files=normal", "--ignore-submodules=none"),
                f"Frozen checkout is dirty: {relative}")
        index = git(repo, "ls-files", "-v", "-z")
        require(all(entry.startswith(b"H ") for entry in index.split(b"\0") if entry),
                f"Frozen checkout has hidden or unresolved index entries: {relative}")
    return {"rootSha": head, "rootGitlinks": links}


def named_approval(value: dict, label: str) -> None:
    require(isinstance(value, dict), f"Missing named {label} approval")
    who, when, reference = (value.get(key) for key in ("approvedBy", "approvedAtUtc", "reference"))
    require(value.get("decision") == "approved" and isinstance(who, str) and len(who.strip().split()) >= 2
            and isinstance(reference, str) and len(reference.strip()) > 0
            and matches(re.compile(r"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z"), when),
            f"Missing named {label} approval")
    dt.datetime.fromisoformat(when)


EXECUTION_ROLES = {"buildsOwner", "g6PolicyOwner"}
P1R_ROLES = {"eventStoreOwner", "buildsOwner", "solutionArchitect", "testArchitect"}


def role_decisions(envelope: dict, roles: set[str], label: str, api) -> set[str]:
    """Check that each recorded role decision names and binds this exact subject."""
    decisions = envelope["decisions"]
    fields(decisions, roles, f"{label} role decisions")
    subject = {key: value for key, value in envelope.items() if key != "decisions"}
    references = set()
    for role, value in decisions.items():
        fields(value, {"decision", "approvedBy", "approvedAtUtc", "reference", "subjectSha256"}, f"{label} {role}")
        named_approval(value, f"{label} {role}")
        require(value["subjectSha256"] == api.digest({"role": role, "subject": subject}),
                f"{label} {role} decision is not bound to the reviewed subject")
        require(value["reference"] not in references, f"{label} role decisions must have distinct references")
        references.add(value["reference"])
    return references


def validate_base(image: str) -> None:
    match = OCI_IMAGE.fullmatch(image) if isinstance(image, str) else None
    require(match is not None and ":" not in image.split("@")[0].rsplit("/", 1)[-1]
            and match[1] not in OLD_DAPR_DIGESTS
            and not any(part in {"dapr", "daprio"} for part in image.split("@")[0].split("/")),
            "Control-plane base must be an approved digest-pinned non-Dapr image")


@dataclass(frozen=True)
class Admission:
    selection_path: str
    selection_sha: str
    selection: dict
    policy_path: Path
    policy: dict
    source: dict
    hosted: dict
    external_approval: bytes
    p1r: bytes

    def binding(self) -> dict:
        return {"selectionPath": self.selection_path, "selectionSha256": self.selection_sha,
                "policyPath": self.selection["policy"]["path"], "policySha256": self.selection["policy"]["sha256"],
                "source": self.source, "executionScope": self.selection["executionScope"],
                "buildsExecutionSha": self.selection["buildsExecutionSha"], "hosted": self.hosted}

    def write_inputs(self, output: Path) -> None:
        for name, raw in ((ADMISSION_RECEIPT, self.external_approval), (P1R_RECEIPT, self.p1r)):
            path = output / name
            path.parent.mkdir(parents=True, exist_ok=True)
            require(path.parent.resolve() == path.parent and not path.is_symlink(),
                    f"Successor input output path escapes this run: {name}")
            if path.exists():
                require(file_bytes(output, name) == raw, f"Successor input receipt changed: {name}")
            else:
                with path.open("xb") as stream:
                    stream.write(raw)

    def verify_inputs(self, output: Path) -> None:
        require(file_bytes(output, ADMISSION_RECEIPT) == self.external_approval, "External execution approval bytes changed")
        require(file_bytes(output, P1R_RECEIPT) == self.p1r, "External P1R receipt bytes changed")


def validate_catalog_selection(selection: dict, source: dict) -> None:
    catalogs = selection["catalogs"]
    fields(catalogs, {"projects", "platform", "review"}, "catalog selection")
    links = source["rootGitlinks"]
    for role in ("projects", "platform"):
        fields(catalogs[role], {"commit", "sha256"}, f"{role} catalog identity")
        require(matches(GIT_SHA, catalogs[role]["commit"]) and matches(SHA256, catalogs[role]["sha256"]),
                f"Invalid {role} catalog identity")
    require(catalogs["projects"]["commit"] == links[BUILDS], "Projects Builds catalog differs from the frozen gitlink")
    require(isinstance(catalogs["review"], str) and catalogs["review"].strip(), "Exact catalog pair needs a review rationale")


def validate_archive_selection(archives: dict) -> None:
    fields(archives, {"authority", "binaries"}, "archive selection")
    require(archives["authority"] == ARCHIVE_AUTHORITY, "Unsupported successor archive authority")
    fields(archives["binaries"], set(SUCCESSOR_BINARIES), "selected Dapr binaries")
    for binary, item in archives["binaries"].items():
        fields(item, {"archive", "archiveSha256", "executableSha256"}, f"{binary} archive selection")
        require(item["archive"] == f"{binary}_linux_amd64.tar.gz" and matches(SHA256, item["archiveSha256"])
                and matches(SHA256, item["executableSha256"]), f"Invalid selected archive or executable for {binary}")


def load_admission(root: Path, selection_path: str, scope: str, event: str, environment, api,
                   supplied_policy: Path | None = None) -> Admission:
    """The reviewed commit cannot contain its own SHA or an exact-source P1R receipt."""
    require(matches(SELECTION_PATH, selection_path), "Unknown or invalid successor selection path")
    job = EXECUTION_JOBS.get((scope, event))
    require(job is not None, "Unsupported successor execution scope or event")
    hosted = {"repository": environment.get("GITHUB_REPOSITORY"), "runId": environment.get("GITHUB_RUN_ID"),
              "runAttempt": environment.get("GITHUB_RUN_ATTEMPT"), "job": environment.get("GITHUB_JOB")}
    require(environment.get("GITHUB_ACTIONS") == "true" and environment.get("GITHUB_EVENT_NAME") == event
            and hosted["repository"] == HOSTED_REPOSITORY and hosted["job"] == job
            and environment.get("GITHUB_REF") == HOSTED_REF and environment.get("GITHUB_REF_PROTECTED") == "true"
            and environment.get("GITHUB_WORKFLOW_REF") == f"{HOSTED_REPOSITORY}/.github/workflows/{scope}.yml@{HOSTED_REF}"
            and all(matches(re.compile(r"[1-9][0-9]*"), hosted[key]) for key in ("runId", "runAttempt")),
            "Successor selection requires the protected Projects workflow and exact hosted job")
    raw_admission = environment.get(ADMISSION_ENV, "").encode("utf-8")
    external = json_object(raw_admission, "externally approved execution")
    fields(external, {"schema", "sourceRevision", "selectionSha256", "p1rSha256", "executionScope", "decisions"},
           "externally approved execution")
    require(external["schema"] == "hexalith.projects.g6-successor-admission.v1"
            and external["executionScope"] == scope, "External approval does not grant this execution scope")
    execution_references = role_decisions(external, EXECUTION_ROLES, "execution", api)
    p1r = base64.b64decode(environment.get(P1R_ENV, ""), validate=True)
    require(matches(SHA256, external["p1rSha256"]) and sha(p1r) == external["p1rSha256"],
            "External P1R receipt is missing or not the owner-approved bytes")
    source = frozen_source(root)
    head = source["rootSha"]
    require(head == external["sourceRevision"] == environment.get("GITHUB_SHA")
            == environment.get("GITHUB_WORKFLOW_SHA"), "Owner-reviewed execution is not on the frozen GitHub HEAD")

    raw_selection = file_bytes(root, selection_path)
    require(raw_selection == git_blob(root, head, selection_path)[0] and sha(raw_selection) == external["selectionSha256"],
            "Tracked successor selection differs from the owner-approved bytes")
    selection = json_object(raw_selection, "successor selection")
    keys = {"schema", "mode", "executionScope", "policy", "buildsExecutionSha", "catalogs",
            "archives", "controlPlaneBase"}
    if selection.get("schema") == "hexalith.projects.g6-successor-selection.v1":
        require((scope, event) == ("ci", EXECUTION_EVENT), "V1 selections authorize manual CI only")
    else:
        keys.add("executionEvent")
        require(selection.get("schema") == "hexalith.projects.g6-successor-selection.v2"
                and selection.get("executionEvent") == event, "Unknown selection schema or execution event")
    fields(selection, keys, "successor selection")
    require(selection["mode"] == "governed" and selection["executionScope"] == scope,
            "Unknown successor mode or execution scope")
    fields(selection["policy"], {"path", "sha256"}, "policy identity")
    relative = selection["policy"]["path"]
    require(matches(POLICY_PATH, relative) and relative != HISTORICAL_POLICY, "Successor policy must be a new tracked policy")
    policy_path = root / relative
    require(supplied_policy is None or supplied_policy == policy_path, "Explicit policy and reviewed successor selection differ")
    raw_policy = file_bytes(root, relative)
    require(raw_policy == git_blob(root, head, relative)[0] and sha(raw_policy) == selection["policy"]["sha256"],
            "Successor policy bytes differ from the full approved SHA-256")
    policy = api.policy_document(policy_path)
    pins = policy["tuple"]
    require((pins["daprCli"], pins["daprRuntime"]) == SUCCESSOR_PAIR and pins["daprDotnetPackages"] == SUCCESSOR_PAIR[0],
            "Unsupported successor CLI/runtime/package tuple")
    named_approval(policy["approval"], "policy")
    require(external["decisions"]["g6PolicyOwner"]["approvedBy"] == policy["approval"]["approvedBy"]
            and policy["approval"]["reference"] not in execution_references,
            "Successor execution needs separate approval from the named G-6 policy owner")
    legacy = api.policy_document(root / HISTORICAL_POLICY)
    require(policy["approval"]["reference"] != legacy["approval"]["reference"]
            and legacy["approval"]["reference"] not in execution_references,
            "Historical approval cannot authorize a successor")
    material_files = set(policy["materialFiles"])
    required_files = set(legacy["materialFiles"]) | {relative, selection_path}
    eventstore = root / EVENTSTORE
    eventstore_revision = source["rootGitlinks"][EVENTSTORE]
    retired_workflow = eventstore / RETIRED_EVENTSTORE_WORKFLOW_RELATIVE
    if (RETIRED_EVENTSTORE_WORKFLOW not in material_files
            and EVENTSTORE_SUPPORT_ORACLE in material_files
            and not tree_entry(eventstore, eventstore_revision, RETIRED_EVENTSTORE_WORKFLOW_RELATIVE)
            and all(tree_entry(eventstore, eventstore_revision, ancestor)[:2] in ([], ["040000", "tree"])
                    and not (eventstore / ancestor).is_symlink()
                    for ancestor in (".github", ".github/workflows"))
            and not retired_workflow.exists()
            and not retired_workflow.is_symlink()):
        required_files.discard(RETIRED_EVENTSTORE_WORKFLOW)
    require(set(legacy["resolvedProjects"]) == set(policy["resolvedProjects"])
            and set(legacy["materialPrefixes"]) <= set(policy["materialPrefixes"])
            and required_files <= material_files,
            "Successor policy cannot narrow the audited graph or omit its selection and policy bytes")
    require(matches(GIT_SHA, selection["buildsExecutionSha"])
            and selection["buildsExecutionSha"] == api.builds_execution_sha(root, scope),
            "Builds workflow execution SHA differs from the reviewed selection")
    validate_catalog_selection(selection, source)
    validate_archive_selection(selection["archives"])
    validate_base(selection["controlPlaneBase"])
    accepted = json_object(p1r, "matching source-only P1R")
    fields(accepted, {"schema", "status", "source", "policySha256", "catalogs", "dapr", "evidenceSha256",
                      "decisions"}, "matching source-only P1R")
    p1r_references = role_decisions(accepted, P1R_ROLES, "P1R", api)
    require(accepted["schema"] == "hexalith.projects.g6-source-only-p1r-acceptance.v1"
            and accepted["status"] == "accepted" and accepted["source"] == source
            and accepted["policySha256"] == selection["policy"]["sha256"]
            and accepted["catalogs"] == {role: selection["catalogs"][role] for role in ("projects", "platform")}
            and accepted["dapr"] == {"cli": pins["daprCli"], "runtime": pins["daprRuntime"],
                                    "dotnetPackages": pins["daprDotnetPackages"], "archiveAuthority": ARCHIVE_AUTHORITY}
            and matches(SHA256, accepted["evidenceSha256"])
            and p1r_references.isdisjoint(execution_references | {policy["approval"]["reference"],
                                                                  legacy["approval"]["reference"]}),
            "Accepted P1R does not match the frozen Projects source, policy, catalogs and runtime")
    prefix = "g6-release" if scope == "release" else ARTIFACT_NAME
    hosted["artifactName"] = f"{prefix}-{head}-{hosted['runId']}-{hosted['runAttempt']}"
    return Admission(selection_path, sha(raw_selection), selection, policy_path, policy, source, hosted,
                     raw_admission, p1r)


def verify_catalog(root: Path, output: Path, admission: Admission) -> str:
    links = admission.source["rootGitlinks"]
    selected = admission.selection["catalogs"]
    platform_entry = tree_entry(root / PLATFORM, links[PLATFORM], BUILDS)
    require(platform_entry == ["160000", "commit", selected["platform"]["commit"]],
            "Platform-declared Builds catalog revision differs from the selection")
    projects, _ = git_blob(root / BUILDS, links[BUILDS], CATALOG_PATH)
    platform, blob = git_blob(root / BUILDS, selected["platform"]["commit"], CATALOG_PATH)
    require(sha(projects) == selected["projects"]["sha256"] and sha(platform) == selected["platform"]["sha256"],
            "A reviewed catalog Git blob differs from the selected identity")
    raw = file_bytes(output, CATALOG_RECEIPT)
    data = json_object(raw, "canonical catalog acquisition")
    expected = {"schema": "hexalith.g6-catalog-acquisition.v1", "status": "prepared",
                "source_revision": admission.source["rootSha"], "platform_revision": links[PLATFORM],
                "builds_revision": links[BUILDS], "catalog_commit": selected["platform"]["commit"],
                "catalog_path": CATALOG_PATH, "catalog_blob": blob, "catalog_sha256": sha(platform),
                "catalog_bytes": len(platform), "origin": ARCHIVE_AUTHORITY["origin"]}
    require(set(data) == {*expected, "preserved", "acquired"} and type(data["acquired"]) is bool
            and all(data.get(key) == value for key, value in expected.items())
            and raw == (json.dumps(data, sort_keys=True) + "\n").encode(),
            "Catalog acquisition does not match the frozen source and raw catalog blob")
    preserved = data.get("preserved")
    require(isinstance(preserved, dict) and all(isinstance(preserved.get(key), dict)
                and preserved[key].get("head") == revision for key, revision in
                (("workspace", admission.source["rootSha"]), ("builds", links[BUILDS]), ("platform", links[PLATFORM])))
            and preserved["workspace"].get("gitlinks") == links,
            "Catalog acquisition did not preserve the exact source closure")
    return sha(raw)


def bind_preparation(root: Path, output: Path, admission: Admission, *, create: bool = False) -> str:
    """Bind the byte-exact acquired catalog and approved inputs before restore."""
    admission.verify_inputs(output)
    catalog_sha = verify_catalog(root, output, admission)
    expected = {"schema": "hexalith.projects.g6-successor-preparation.v1",
                "binding": admission.binding(), "catalogReceiptSha256": catalog_sha,
                "admissionSha256": sha(admission.external_approval), "p1rSha256": sha(admission.p1r)}
    raw = (json.dumps(expected, sort_keys=True) + "\n").encode()
    if create:
        retain_new(output, PREPARATION_RECEIPT, raw)
    else:
        require(file_bytes(output, PREPARATION_RECEIPT) == raw, "Prepared successor receipt bytes changed")
    return catalog_sha


def require_green_audit(audit: dict, admission: Admission) -> None:
    require(audit.get("schema") == "hexalith.g6-current-audit.v1"
            and audit.get("policySha256") == admission.selection["policy"]["sha256"]
            and audit.get("effectiveTuple") == admission.policy["tuple"]
            and audit.get("tupleApproved") is True and audit.get("issues") == [],
            "Successor requires a clean Builds audit of the exact approved tuple and graph")
    source = audit.get("source", {})
    links = source.get("gitlinks", [])
    require(source.get("rootSha") == admission.source["rootSha"] and isinstance(links, list)
            and len(links) == len(admission.source["rootGitlinks"])
            and {item["path"]: item["sha"] for item in links} == admission.source["rootGitlinks"],
            "Builds audit source differs from the frozen HEAD or complete root map")
    material = audit.get("materialInputs", {})
    require(matches(SHA256, material.get("fingerprint")) and type(material.get("fileCount")) is int
            and material["fileCount"] > 0, "Builds audit material fingerprint is missing")


def retain_platform_graph(root: Path, scratch: Path, output: Path, admission: Admission, api) -> None:
    """Validate the actual file host's fresh package-mode restore, not its direct pins."""
    path = "platform-artifacts/obj/apphost.cs/project.assets.json"
    raw = file_bytes(scratch, path)
    assets = json_object(raw, "fresh Platform file AppHost restore")
    restore = assets.get("project", {}).get("restore", {})
    require(restore.get("projectPath") == str(root / (PLATFORM_HOST + ".csproj")),
            "Restored graph is not from the Platform file AppHost")
    libraries = assets.get("libraries")
    require(isinstance(libraries, dict) and libraries, "Platform file AppHost resolved graph is missing")
    # Keep every package identity, without private NuGet/checkout paths or other
    # machine data in the native restore file.
    receipt = {"schema": "hexalith.projects.g6-platform-file-host-graph.v1", "binding": admission.binding(),
               "dependencyMode": "packages", "assetsSha256": sha(raw),
               "libraries": {identity: {"type": "package"} for identity, metadata in libraries.items()
                             if metadata.get("type") == "package"}}
    retain_new(output, PLATFORM_GRAPH, (json.dumps(receipt, sort_keys=True) + "\n").encode())
    validate_platform_graph(output, admission, api)


def validate_platform_graph(output: Path, admission: Admission, api) -> None:
    receipt = json_object(file_bytes(output, PLATFORM_GRAPH), "Platform file AppHost package graph")
    fields(receipt, {"schema", "binding", "dependencyMode", "assetsSha256", "libraries"}, "Platform graph")
    require(receipt["schema"] == "hexalith.projects.g6-platform-file-host-graph.v1"
            and receipt["binding"] == admission.binding() and receipt["dependencyMode"] == "packages"
            and matches(SHA256, receipt["assetsSha256"]) and isinstance(receipt["libraries"], dict)
            and all("/" in identity and metadata == {"type": "package"} for identity, metadata in receipt["libraries"].items()),
            "Platform file AppHost package graph receipt does not match the governed run")
    _, issues = api.resolved_graph(output / PLATFORM_GRAPH_ROOT, {"resolvedProjects": [PLATFORM_HOST]}, admission.policy["tuple"])
    require(not issues, "Platform file AppHost package graph rejected by Builds: " + "; ".join(issues))


def archive_receipt(raw: bytes, blob: str, admission: Admission) -> dict:
    archives = successor_archive_identities(raw, admission.selection["archives"])
    require(matches(GIT_SHA, blob) and hashlib.sha1(f"blob {len(raw)}\0".encode() + raw).hexdigest() == blob,
            "Archive acquisition is not the Git blob of its retained bytes")
    return {"schema": "hexalith.projects.g6-dapr-archive-acquisition.v1", "status": "verified",
            "binding": admission.binding(), "producer": ARCHIVE_AUTHORITY, "gitBlob": blob,
            "manifestBytes": len(raw), "binaries": archives}


def scheduler_arguments(port: int) -> list[str]:
    return ["--port", "50006", "--etcd-data-dir", "/tmp/g6-scheduler",
            "--etcd-client-listen-address", "0.0.0.0", "--override-broadcast-host-port", f"127.0.0.1:{port}"]


def receipt_path(output: Path, purpose: str) -> Path:
    return output / "logs" / (re.sub(r"[^a-z0-9]+", "-", purpose.lower()).strip("-") + ".log")


def read_log(output: Path, purpose: str) -> str:
    name = receipt_path(output, purpose).relative_to(output).as_posix()
    return file_bytes(output, name).decode("utf-8").strip()


def base_observation(output: Path, image: str) -> dict:
    purpose = "inspect reviewed control-plane base"
    data = json_object(read_log(output, purpose).encode(), "control-plane base inspection")
    fields(data, {"Id", "Os", "Architecture", "RepoDigests"}, "control-plane base inspection")
    require(matches(re.compile(r"sha256:[0-9a-f]{64}"), data["Id"])
            and (data["Os"], data["Architecture"]) == ("linux", "amd64"),
            "Control-plane base has the wrong OS or architecture")
    # Docker familiarizes Docker Hub names (docker.io/library/debian -> debian).
    def normalize(value):
        return value.removeprefix("docker.io/").removeprefix("library/")

    require(isinstance(data["RepoDigests"], list) and all(isinstance(item, str) for item in data["RepoDigests"])
            and normalize(image) in {normalize(item) for item in data["RepoDigests"]},
            "Docker did not resolve the reviewed control-plane base digest")
    return {"image": image, "id": data["Id"], "platform": ARCHIVE_PLATFORM}


def startup_versions(role: str, logs: str) -> list[str]:
    return re.findall(rf"Starting Dapr {role.capitalize()} Service -- version ([^ ]+) -- commit ", logs)


def launch_observation(output: Path, role: str, base: dict) -> dict:
    purpose = f"inspect verified {role} launch"
    data = json_object(read_log(output, purpose).encode(), f"{role} container inspection")
    fields(data, {"Id", "Name", "Image", "Path", "Args", "Mounts", "Ports"}, f"{role} launch")
    entrypoint = f"/g6-verified-{role}"
    internal_port = CONTROL_PLANE_PORTS[role]
    require(matches(SHA256, data["Id"]) and matches(re.compile(f"/g6-oq8-[0-9a-f]{{32}}-{role}"), data["Name"])
            and data["Image"] == base["id"] and data["Path"] == entrypoint,
            f"{role} did not launch the verified entrypoint on the reviewed base")
    mounts = data["Mounts"]
    require(isinstance(mounts, list) and len(mounts) == 1 and isinstance(mounts[0], dict)
            and all(mounts[0].get(key) == value for key, value in {
                "Type": "bind", "Source": f"[scratch]/runtime/{role}", "Destination": entrypoint, "RW": False}.items())
            and mounts[0]["RW"] is False, f"{role} executable is not the verified read-only bind mount")
    require(isinstance(data["Ports"], dict) and isinstance(data["Ports"].get(f"{internal_port}/tcp"), list),
            f"Missing {role} loopback binding")
    loopback = data["Ports"][f"{internal_port}/tcp"]
    require(len(loopback) == 1 and loopback[0].get("HostIp") == "127.0.0.1"
            and matches(re.compile(r"[1-9][0-9]{0,4}"), loopback[0].get("HostPort")),
            f"Invalid {role} loopback binding")
    port = int(loopback[0]["HostPort"])
    require(port <= 65535 and data["Args"] == (
        ["--port", str(internal_port)] if role == "placement" else scheduler_arguments(port)
    ), f"Incorrect {role} launch arguments or port")
    logs = read_log(output, f"observe verified {role} startup")
    versions = startup_versions(role, logs)
    require(versions and set(versions) == {SUCCESSOR_PAIR[1]}, f"{role} did not report Dapr {SUCCESSOR_PAIR[1]} at startup")
    return {"id": data["Id"], "name": data["Name"][1:], "baseId": data["Image"], "entrypoint": entrypoint,
            "arguments": data["Args"], "loopbackPort": port, "readOnly": True, "observedVersion": versions[0]}


def log_versions(output: Path, policy: dict) -> dict:
    text = read_log(output, "observe exact tool versions")
    pins = policy["tuple"]
    # CLI and daprd report different formats. Keep per-tool exact observations,
    # including the CLI's direct check against the private --runtime-path.
    for field in ("dotnetSdk", "aspireCli", "daprRuntime"):
        require(any(line.strip() == pins[field] or
                    (field == "aspireCli" and re.fullmatch(re.escape(pins[field]) + r"\+[0-9a-f]{7,40}", line.strip()))
                    for line in text.splitlines()), f"Exact successor {field} was not observed")
    for title, field in (("CLI", "daprCli"), ("Runtime", "daprRuntime")):
        require(re.findall(rf"(?m)^{title} version:[ \t]*(\S+)[ \t]*$", text) == [pins[field]],
                f"Exact successor {field} was not observed through the CLI")
    return {field: pins[field] for field in ("dotnetSdk", "aspireCli", "daprCli", "daprRuntime")}


def runtime_observation(output: Path, admission: Admission, acquisition_sha: str) -> dict:
    base = base_observation(output, admission.selection["controlPlaneBase"])
    control = {role: launch_observation(output, role, base) for role in CONTROL_PLANE_PORTS}
    require(len({value["id"] for value in control.values()}) == len(control),
            "Placement and Scheduler must have separate container identities")
    hash_log = read_log(output, "hash verified Dapr executables").splitlines()
    expected_hashes = {f"{item['executableSha256']}  [scratch]/{SUCCESSOR_BINARIES[binary][3]}/{binary}"
                       for binary, item in admission.selection["archives"]["binaries"].items()}
    require(len(hash_log) == len(expected_hashes) and set(hash_log) == expected_hashes,
            "The four verified Dapr executable hashes were not observed together")
    postgres = read_log(output, "verify pinned PostgreSQL fixture image")
    postgres_id, _, repo_digests = postgres.partition(" ")
    require(matches(re.compile(r"sha256:[0-9a-f]{64}"), postgres_id)
            and P1R_POSTGRES_IMAGE in repo_digests, "Pinned PostgreSQL image proof is missing")
    redis_version = read_log(output, "observe pinned Redis version")
    require(re.fullmatch(r"Redis server v=[0-9]+\.[0-9]+\.[0-9]+ [^\n]+", redis_version) is not None
            and read_log(output, "observe owned Redis PING") == "PONG", "Pinned Redis version or PONG proof is missing")
    return {"schema": "hexalith.projects.g6-runtime-provenance.v1", "binding": admission.binding(),
            "archiveAcquisitionSha256": acquisition_sha, "binaries": admission.selection["archives"]["binaries"],
            "versions": log_versions(output, admission.policy), "controlPlaneBase": base,
            "controlPlane": control, "redis": {"image": P1R_REDIS_IMAGE, "version": redis_version, "ping": "PONG"},
            "postgresql": {"image": P1R_POSTGRES_IMAGE, "imageId": postgres_id}}


def receipt_hashes(output: Path) -> dict:
    return {name: sha(file_bytes(output, name)) for name in RECEIPTS}


def validate_fixture_observations(root: Path, output: Path, admission: Admission, runtime: dict, cleanup: dict,
                                  owned_postgres: dict) -> None:
    """Bind the pinned fixture's fresh observation to its native result and cleanup."""
    receipt = json_object(file_bytes(output, FIXTURE_RECEIPT), "fresh fixture observation receipt")
    fields(receipt, {"schema", "binding", "namespace", "observationsSha256", "qualifierSha256",
                     "postgresContainerId", "captureDates"}, "fresh fixture receipt")
    namespace = runtime["controlPlane"]["placement"]["name"].removesuffix("-placement")
    observations = file_bytes(output, "capture/observations.json")
    require(receipt["schema"] == "hexalith.projects.g6-fixture-observations.v1"
            and receipt["binding"] == admission.binding()
            and receipt["namespace"] == namespace == cleanup.get("daprNamespace")
            and runtime["controlPlane"]["scheduler"]["name"] == namespace + "-scheduler"
            and matches(SHA256, owned_postgres.get("id")) and receipt["postgresContainerId"] == owned_postgres["id"]
            and receipt["observationsSha256"] == sha(observations)
            and receipt["qualifierSha256"] == sha(file_bytes(output, f"native/{NATIVE_REPORTS[0]}")),
            "Fixture observations are not from this run's fresh capture, qualifier and PostgreSQL instance")
    capture = json_object(observations, "native fixture observations")
    fields(capture, {"schemaVersion", "captureKind", "capturedOn", "topology", "profile", "runtime",
                     "executionConfiguration", "artifacts", "diagnostics", "observations"}, "native fixture observations")
    dates = receipt["captureDates"]
    require(isinstance(dates, list) and len(dates) == 2
            and all(matches(re.compile(r"\d{4}-\d{2}-\d{2}"), date) for date in dates)
            and (dt.date.fromisoformat(dates[1]) - dt.date.fromisoformat(dates[0])).days in {0, 1}
            and capture.get("capturedOn") in dates, "Stale fixture observations date")
    require(type(capture.get("schemaVersion")) is int and capture["schemaVersion"] == 1
            and capture.get("captureKind") == "debug-entry-binaries-test-seams-sidecar-postgresql"
            and capture.get("topology") == {"eventStoreProcessCount": 2, "eventStoreSidecarCount": 2,
                "sampleProcessCount": 1, "sampleSidecarCount": 1, "independentProcessIdentities": True}
            and capture["topology"]["independentProcessIdentities"] is True,
            "Fixture observation schema or exact independent topology differs")
    configuration = capture["executionConfiguration"]
    require(configuration.get("environmentName") == "Testing"
            and configuration.get("shadowCopiedBeforeLaunch") is True
            and configuration.get("testOnlyHostingStartup") is True
            and configuration.get("shippedReleaseEntryAssemblies") is False,
            "Fixture observations are not from the intended fresh Debug binaries")
    profile = capture["profile"]
    require(profile.get("name") == "oq8-postgresql-v1" and profile.get("stateStoreType") == "state.postgresql"
            and profile.get("stateComponentSha256") == sha(file_bytes(root / EVENTSTORE, "deploy/dapr/statestore-postgresql.yaml"))
            and profile.get("resiliencySha256") == sha(file_bytes(root / EVENTSTORE, "deploy/dapr/resiliency.yaml")),
            "Fixture PostgreSQL profile differs from the frozen source")
    observed = capture["runtime"]
    fields(observed, {"dotnet", "dapr", "postgresImage", "postgresImageIdentity"}, "native fixture runtime")
    require(observed.get("dapr") == runtime["versions"]["daprRuntime"] == admission.policy["tuple"]["daprRuntime"]
            and observed.get("postgresImage") == runtime["postgresql"]["image"] == P1R_POSTGRES_IMAGE
            and observed.get("postgresImageIdentity") == runtime["postgresql"]["imageId"],
            "Fixture did not observe the selected Dapr runtime and exact PostgreSQL image")
    writers = capture.get("observations", {}).get("writers_failover", {})
    require(all(writers.get(key) is True for key in ("durableFencePositive", "ownerStoppedAtTerminalBoundary",
                                                      "failoverReplayExact", "restartedNodeReplayExact"))
            and writers.get("canonicalExecutionIdentities") == writers.get("sampleExecutions") == 1
            and writers.get("nonExecuteAdditionalWork") == 0,
            "Fixture did not observe exact stopped-owner, survivor and restarted-node replay")
    sidecars = cleanup.get("sidecarNamespaceObservations", [])
    known_nodes = {"sample", "eventstore-1", "eventstore-2"}
    require(isinstance(sidecars, list) and len(sidecars) >= 4
            and [sidecar.get("node") for sidecar in sidecars[:3]] == ["sample", "eventstore-1", "eventstore-2"]
            and sidecars[3].get("node") in {"eventstore-1", "eventstore-2"}
            and all(isinstance(sidecar, dict) and sidecar.get("node") in known_nodes
                    and sidecar.get("daprNamespace") == namespace and sidecar.get("nameResolver") == "sqlite"
                    and sidecar.get("privateDiscoveryRegistryObserved") is True
                    and type(sidecar.get("processId")) is int and sidecar["processId"] > 0
                    and matches(SHA256, sidecar.get("discoveryRegistryIdentitySha256"))
                    and matches(SHA256, sidecar.get("discoveryConfigurationSha256")) for sidecar in sidecars)
            and all(len({sidecar[key] for sidecar in sidecars}) == count for key, count in
                    (("processId", len(sidecars)), ("discoveryRegistryIdentitySha256", 1),
                     ("discoveryConfigurationSha256", 1))),
            "Fixture cleanup lacks fresh sidecar identities for the owned namespace and restart")


def validate_native(output: Path, qualifier: str, selectors: list[str]) -> None:
    require(len(selectors) == len(set(selectors)) == 21, "Exact deterministic support selector inventory changed")
    for name, count in zip(NATIVE_REPORTS, (1, 33)):
        retained = json_object(file_bytes(output, f"native/{name}"), f"native {name}")["results"]
        summary, cases = retained["summary"], retained["tests"]
        require({key: summary.get(key) for key in ("tests", "passed", "failed", "skipped")}
                == {"tests": count, "passed": count, "failed": 0, "skipped": 0}
                and isinstance(cases, list) and len(cases) == count
                and all(case.get("status") == "passed" and isinstance(case.get("name"), str) for case in cases),
                f"Incomplete, failed or skipped native proof: {name}")
        names = [case["name"] for case in cases]
        if count == 1:
            require(names == [qualifier], "Native PostgreSQL stop/restart fixture identity differs")
        else:
            require(len(set(names)) == count, "Native support must retain 33 distinct case identities")
            observed = set()
            for case in names:
                selected = [selector for selector in selectors if case == selector or case.startswith(selector + "(")]
                require(len(selected) == 1, "Native support contains an unexpected case")
                observed.add(selected[0])
            require(observed == set(selectors), "A required native support selector is missing")


def validate_retained(root: Path, output: Path, admission: Admission, result: dict, qualifier: str,
                      selectors: list[str], api) -> None:
    """Augment, never replace, strict Builds compact evidence validation."""
    require(frozen_source(root) == admission.source, "Successor source changed during qualification")
    bind_preparation(root, output, admission)
    environment = result["qualification"]["environment"]
    require(environment.get("successor") == admission.binding()
            and environment.get("governedReceiptSha256") == receipt_hashes(output),
            "Governed successor receipt bindings are missing or changed")
    validate_platform_graph(output, admission, api)
    qualification = result["qualification"]
    logged = {item["purpose"]: item for item in qualification["receipts"]["logs"]}
    runtime_logs = {"observe exact tool versions", "inspect reviewed control-plane base", "hash verified Dapr executables",
                    "verify pinned PostgreSQL fixture image", "observe pinned Redis version", "observe owned Redis PING"}
    runtime_logs.update(f"{phase} verified {role} {suffix}" for role in CONTROL_PLANE_PORTS
                        for phase, suffix in (("inspect", "launch"), ("observe", "startup")))
    for purpose in runtime_logs:
        path = receipt_path(output, purpose)
        require(purpose in logged and logged[purpose].get("path") == path.relative_to(root).as_posix()
                and logged[purpose].get("sha256") == sha(file_bytes(output, path.relative_to(output).as_posix())),
                "Missing or changed runtime command log: " + purpose)
    before, after = (json_object(file_bytes(output, f"audit-{phase}.json"), f"{phase} Builds audit")
                     for phase in ("before", "after"))
    require_green_audit(before, admission)
    require_green_audit(after, admission)
    require(before == after == result["audit"], "Builds tuple, graph or source changed during qualification")
    raw_archive = file_bytes(output, ARCHIVE_RECEIPT)
    acquired = json_object(raw_archive, "archive acquisition receipt")
    require(acquired == archive_receipt(file_bytes(output, ARCHIVE_MANIFEST), acquired.get("gitBlob"), admission),
            "Dapr archive acquisition receipt differs from the frozen source or producer Git blob")
    runtime = json_object(file_bytes(output, RUNTIME_RECEIPT), "runtime provenance receipt")
    require(runtime == runtime_observation(output, admission, sha(raw_archive)),
            "Runtime receipt differs from the approved archives, base or launch evidence")
    cleanup = json_object(file_bytes(output, "cleanup.json"), "resource cleanup")
    resources = cleanup.get("ownedContainers")
    require(isinstance(resources, list) and len(resources) == 4, "Missing owned resource cleanup identities")
    owned = {item["role"]: item for item in resources}
    require(set(owned) == {"redis", "postgresql", *CONTROL_PLANE_PORTS}
            and owned["redis"]["image"] == P1R_REDIS_IMAGE and owned["postgresql"]["image"] == P1R_POSTGRES_IMAGE,
            "Cleanup does not cover the exact runtime and provider identities")
    for role, item in runtime["controlPlane"].items():
        require(owned[role]["name"] == item["name"] and owned[role]["id"] == item["id"]
                and owned[role]["image"] == runtime["controlPlaneBase"]["image"],
                f"Cleanup does not bind the exact {role} container")
    validate_fixture_observations(root, output, admission, runtime, cleanup, owned["postgresql"])
    validate_native(output, qualifier, selectors)
