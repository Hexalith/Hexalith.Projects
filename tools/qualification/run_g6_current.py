#!/usr/bin/env python3
"""Run the current G-6 proof and retain one compact, source-bound result.

Historical v2 packet creation stays in run_g6_qualification.py. This runner reuses
its isolated process/container ownership controls and writes v3 evidence only.
"""

from __future__ import annotations

import argparse
import datetime as dt
import hashlib
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import uuid
from pathlib import Path

import run_g6_qualification as historical
import g6_successor as successor
from check_conversations_toolkit import toolkit_issue
from install_g6_current_tools import (
    CURRENT_DAPR_PAIRS, DAPRD_INSTALL_DIR, SUCCESSOR_BINARIES, SUCCESSOR_PAIR, acquire_successor_manifest,
    install_current_tools, install_successor_tools, verify_successor_executable,
)


ROOT = historical.ROOT
EVENTSTORE = historical.EVENTSTORE
BUILDS = historical.BUILDS
POLICY = ROOT / "tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json"
AUDITOR = BUILDS / "Tools/g6_current.py"
DEFAULT_OUTPUT = ROOT / ".g6-current-evidence/current"
CURRENT_API = historical.module("g6_compact_validator", AUDITOR)
CONVERSATIONS_PREFIX = "references/Hexalith.Conversations/"
MODULE_CLI = BUILDS / "src/libraries/Hexalith.Builds.Module.Cli/Hexalith.Builds.Module.Cli.csproj"
# The live fixture writes observations.json; this runner projects the two test documents.
CAPTURE_FILES = ("observations.json", "test-results.json", "deterministic-support.json")
P1R_RECORD = "_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json"
EXECUTION_CATALOG_OVERRIDE = "tools/qualification/g6-execution-catalog-override-2026-12-03.json"
CATALOG_RECEIPT = "source-mapping/catalog-acquisition.json"
CATALOG_PATH = "Props/Directory.Packages.props"
P1R_REDIS_IMAGE = "redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf"
P1R_POSTGRES_IMAGE = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636"
NATIVE_REPORTS = ("qualifier-ctrf.json", "support-ctrf.json")


def support_coverage_issues(path: Path) -> list[str]:
    """Every selected support method must be observed and pass; unknown cases are failures."""
    document = json.loads(path.read_text(encoding="utf-8"))
    issues = []
    if document.get("unrecognizedCases"):
        issues.append("Deterministic support produced cases outside the selected methods")
    if any(item["observedCases"] < 1 or item["passedCases"] != item["observedCases"] for item in document["methods"]):
        issues.append("A deterministic support selector was not observed passing")
    return issues


def conversations_source_mapping(run: historical.Qualification, scratch: Path) -> list[str]:
    """Prepare the Platform tool-selected source mapping that Conversations builds require.

    Mirrors the CI G-6 restore: Conversations projects build with this mapping while every
    other selected project keeps Conversations on packages.
    """
    prepared = scratch / "conversations-source-mapping.json"
    # Compile with Builds' SDK before executing in the consumer's global.json context.
    code = run.run("build Conversations source mapper",
                   ["dotnet", "build", str(MODULE_CLI), "--configuration", "Release", "/nr:false"],
                   BUILDS)
    if code != 0:
        raise RuntimeError(f"Conversations source mapper build failed (exit {code})")
    assembly = MODULE_CLI.parent / "bin/Release/net11.0/Hexalith.Builds.Module.Cli.dll"
    command = ["dotnet", str(assembly), "prepare-build",
               "--manifest", "module/hexalith.module-manifest.v2.json", "--mode", "source",
               "--workspace", str(scratch / "conversations-source-mapping"), "--output", "json"]
    # The raw JSON names unsanitized scratch paths, so it stays in scratch, not in the log.
    code = run.run("prepare Conversations source mapping",
                   ["sh", "-c", 'out="$1"; shift; exec "$@" > "$out"', "sh", str(prepared), *command],
                   ROOT / CONVERSATIONS_PREFIX)
    if code != 0:
        raise RuntimeError(f"Conversations source mapping could not be prepared (exit {code})")
    data = json.loads(prepared.read_text(encoding="utf-8"))
    if data.get("status") != "prepared":
        raise RuntimeError("Conversations source mapping was not prepared")
    environment = data["buildPreparation"]["environment"]
    assignments = []
    for key in sorted(environment):
        value = environment[key]
        if not isinstance(value, str) or any(ord(character) < 32 for character in value):
            raise RuntimeError(f"invalid Conversations mapping environment value for {key}")
        assignments.append(f"{key}={value}")
    return assignments


def audit(output: Path, policy: Path) -> dict:
    command = [sys.executable, str(AUDITOR), "audit", "--workspace", str(ROOT),
               "--policy", str(policy), "--out", str(output)]
    result = subprocess.run(command, text=True, capture_output=True, check=False)
    if result.returncode != 0 or not output.is_file():
        raise RuntimeError(f"Current G-6 audit failed (exit {result.returncode}): {result.stdout}{result.stderr}")
    return json.loads(output.read_text(encoding="utf-8"))


def p1r_source_issues(workspace: Path, output: Path, policy: dict, audit_result: dict) -> list[str]:
    """Verify the governed runtime and catalog receipt before starting owned resources."""
    if policy["approval"]["decision"] != "approved":
        return ["Story 7.1 G-6 requires named source-closure and execution approval"]
    try:
        selected = json.loads((workspace / P1R_RECORD).read_text(encoding="utf-8"))["selected"]
        pins = policy["tuple"]
        if (pins["daprRuntime"], pins["daprCli"], pins["daprDotnetPackages"]) != (
            selected["dapr_runtime_version"], selected["dapr_cli_version"], selected["dapr_dotnet_packages_version"]
        ):
            return ["G-6 Dapr pins differ from the fixed P1R record"]
        source = audit_result["source"]
        links = {item["path"]: item["sha"] for item in source["gitlinks"]}
        if links.get("references/Hexalith.EventStore") != selected["eventstore_revision"]:
            return ["G-6 EventStore checkout differs from the fixed P1R revision"]
        platform = workspace / "references/Hexalith.Platform"
        catalog_revision = subprocess.check_output(
            ["git", "-C", str(platform), "rev-parse", "HEAD:references/Hexalith.Builds"],
            text=True, stderr=subprocess.PIPE,
        ).strip()
        if catalog_revision != selected["builds_revision"]:
            return ["G-6 Platform catalog gitlink differs from the fixed P1R revision"]
        acquisition = json.loads((output / CATALOG_RECEIPT).read_text(encoding="utf-8"))
        expected = {
            "schema": "hexalith.g6-catalog-acquisition.v1",
            "status": "prepared",
            "source_revision": source["rootSha"],
            "platform_revision": links["references/Hexalith.Platform"],
            "builds_revision": links["references/Hexalith.Builds"],
            "catalog_commit": selected["builds_revision"],
            "catalog_path": CATALOG_PATH,
            "catalog_sha256": selected["builds_catalog_sha256"],
            "origin": "https://github.com/Hexalith/Hexalith.Builds.git",
        }
        if not isinstance(acquisition, dict) or any(acquisition.get(key) != value for key, value in expected.items()):
            return ["G-6 catalog acquisition differs from the tested source or fixed P1R catalog"]
        expected_execution_catalog_sha = selected["builds_catalog_sha256"]
        override_path = workspace / EXECUTION_CATALOG_OVERRIDE
        if override_path.is_file():
            override = json.loads(override_path.read_text(encoding="utf-8"))
            if (
                not isinstance(override, dict)
                or override.get("schema") != "hexalith.g6-execution-catalog-override.v1"
                or override.get("base_p1r_builds_revision") != selected["builds_revision"]
                or override.get("base_p1r_catalog_sha256") != selected["builds_catalog_sha256"]
                or override.get("builds_revision") != links["references/Hexalith.Builds"]
                or not isinstance(override.get("builds_catalog_sha256"), str)
                or not re.fullmatch(r"[0-9a-f]{64}", override["builds_catalog_sha256"])
                or not isinstance(override.get("approved_by"), str)
                or len(override["approved_by"].strip().split()) < 2
            ):
                return ["G-6 execution catalog override differs from the tested Builds revision or fixed P1R baseline"]
            expected_execution_catalog_sha = override["builds_catalog_sha256"]
        catalog = workspace / "references/Hexalith.Builds" / CATALOG_PATH
        # Builds checks this file out as CRLF. P1R hashes the canonical Git blob.
        catalog_sha = hashlib.sha256(catalog.read_bytes().replace(b"\r\n", b"\n")).hexdigest()
        if catalog_sha != expected_execution_catalog_sha:
            return ["G-6 execution catalog bytes differ from the fixed P1R catalog"]
    except (OSError, subprocess.CalledProcessError, ValueError, KeyError, TypeError) as error:
        return [f"G-6 P1R source or catalog acquisition is incomplete ({type(error).__name__})"]
    return []


def support_selectors(eventstore: Path) -> list[str]:
    """Return the deterministic Server.Tests methods the support proof must run.

    The historical integration workflow carried this inventory. The live OQ8
    test provides the inventory after the workflow is removed or stops listing
    the methods. The qualification runner still requires 21 distinct selectors.
    """
    try:
        workflow = (eventstore / ".github/workflows/integration.yml").read_text(encoding="utf-8")
    except FileNotFoundError:
        workflow = ""
    selectors = re.findall(r"-method (Hexalith\.EventStore\.Server\.Tests\.\S+)", workflow)
    if selectors:
        return selectors
    oracle = eventstore / "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors/IdempotencyAdmissionOq8PostgresqlTests.cs"
    text = oracle.read_text(encoding="utf-8")
    match = re.search(r"deterministicSupportOracles = new\[\]\s*\{(?P<body>.*?)\},", text, re.DOTALL)
    if match is None:
        return []
    return re.findall(r'"(Hexalith\.EventStore\.Server\.Tests\.[^"]+)"', match.group("body"))


def counts(path: Path) -> dict:
    if not path.is_file():
        return {"total": 0, "passed": 0, "failed": 1, "skipped": 0}
    summary = json.loads(path.read_text(encoding="utf-8")).get("results", {}).get("summary", {})
    return {"total": summary.get("tests", 0), "passed": summary.get("passed", 0),
            "failed": summary.get("failed", 1), "skipped": summary.get("skipped", 0)}


def passed(summary: dict, minimum: int) -> bool:
    return (summary["total"] >= minimum and summary["passed"] == summary["total"]
            and summary["failed"] == 0 and summary["skipped"] == 0)


def digest(value: dict) -> str:
    source = {key: item for key, item in value.items() if key != "artifactSha256"}
    return hashlib.sha256(json.dumps(source, sort_keys=True, separators=(",", ":"),
                                     ensure_ascii=False).encode("utf-8")).hexdigest()


SUCCESSOR_ERRORS = (OSError, RuntimeError, ValueError, KeyError, TypeError, subprocess.SubprocessError,
                    CURRENT_API.G6Error)


def validate_successor(output: Path, admission: successor.Admission) -> None:
    result_path = output / "result.json"
    CURRENT_API.validate(ROOT, admission.policy_path, result_path,
                         release=admission.selection["executionScope"] == "release")
    result = successor.json_object(successor.file_bytes(output, "result.json"), "G-6 result")
    successor.validate_retained(ROOT, output, admission, result, historical.QUALIFIER,
                                support_selectors(EVENTSTORE), CURRENT_API)


def control_plane_base(run: historical.Qualification, admission: successor.Admission) -> dict:
    image = admission.selection["controlPlaneBase"]
    successor.validate_base(image)
    if run.run("pull reviewed control-plane base", ["docker", "pull", "--platform", "linux/amd64", image], timeout=300):
        raise RuntimeError("Could not pull the reviewed control-plane base")
    template = '{"Id":{{json .Id}},"Os":{{json .Os}},"Architecture":{{json .Architecture}},"RepoDigests":{{json .RepoDigests}}}'
    if run.run("inspect reviewed control-plane base", ["docker", "image", "inspect", "--format", template, image], timeout=30):
        raise RuntimeError("Could not inspect the reviewed control-plane base")
    return successor.base_observation(run.output, image)


def observe_control_plane(run: historical.Qualification, role: str, identity: str, port: int, base: dict) -> None:
    # Wait only for this owned loopback publication. The actual OQ8 fixture still
    # proves readiness and restart behavior rather than relying on a socket alone.
    deadline = time.monotonic() + 30
    while time.monotonic() < deadline:
        try:
            with socket.create_connection(("127.0.0.1", port), timeout=1):
                pass
            # Docker can publish its loopback proxy before the process has
            # emitted its version. Poll without creating duplicate proof logs.
            logs = subprocess.run(["docker", "logs", identity], capture_output=True, text=True, timeout=3, check=False)
            if logs.returncode == 0 and successor.startup_versions(role, logs.stdout + logs.stderr):
                break
        except (OSError, subprocess.TimeoutExpired):
            pass
        time.sleep(0.25)
    else:
        raise RuntimeError(f"Verified {role} did not start or report its version on the expected port")
    template = ('{"Id":{{json .Id}},"Name":{{json .Name}},"Image":{{json .Image}},"Path":{{json .Path}},'
                '"Args":{{json .Args}},"Mounts":{{json .Mounts}},"Ports":{{json .NetworkSettings.Ports}}}')
    if run.run(f"inspect verified {role} launch", ["docker", "inspect", "--format", template, identity], timeout=30):
        raise RuntimeError(f"Could not inspect the verified {role} launch")
    if run.run(f"observe verified {role} startup", ["docker", "logs", identity], timeout=30):
        raise RuntimeError(f"Could not observe verified {role} startup")
    observed = successor.launch_observation(run.output, role, base)
    if (observed["id"], observed["loopbackPort"]) != (identity, port):
        raise RuntimeError(f"Verified {role} differs from the owned launch identity")


def build_platform_host(run: historical.Qualification, scratch: Path, *, source: bool) -> int:
    platform = ROOT / successor.PLATFORM_HOST
    # Isolated artifacts preserve a separate assets file for the file-based
    # AppHost and each referenced project.
    return run.run("AppHost build Hexalith.Platform", ["dotnet", "build", str(platform),
        "--configuration", "Debug", "--no-incremental", "-v:minimal",
        f"-p:UseHexalithProjectReferences={'true' if source else 'false'}",
        f"--artifacts-path={scratch / 'platform-artifacts'}"], platform.parent)


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--policy", type=Path)
    parser.add_argument("--successor-selection")
    parser.add_argument("--validate-only", action="store_true")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--execution-scope", choices=("ci", "release"), default="ci")
    options = parser.parse_args(arguments)
    policy_path = (options.policy or POLICY).resolve()
    output = options.output.resolve()
    if not output.is_relative_to(ROOT):
        parser.error("Output must be under the Projects workspace for sanitized command logs")
    admission = None
    catalog_receipt_sha = None
    try:
        if options.successor_selection is not None:
            admission = successor.load_admission(
                ROOT, options.successor_selection, options.execution_scope,
                os.environ.get("GITHUB_EVENT_NAME", ""), os.environ, CURRENT_API,
                policy_path if options.policy is not None else None,
            )
            policy_path, policy = admission.policy_path, admission.policy
        else:
            policy = json.loads(policy_path.read_text(encoding="utf-8"))
            if policy.get("tuple", {}).get("daprRuntime") == SUCCESSOR_PAIR[1]:
                raise successor.AdmissionError("Dapr 1.19.3 requires an explicit reviewed successor selection")
        if options.validate_only:
            successor.require(admission is not None, "Validation-only requires the reviewed successor selection")
            validate_successor(output, admission)
            print("G6-SUCCESSOR-QUALIFIED: exact governed proof and retained receipts verified")
            return 0
        successor.require(not (output / "result.json").exists(), "Refusing to overwrite a retained G-6 result")
        output.mkdir(parents=True, exist_ok=True)
        if admission:
            catalog_receipt_sha = successor.bind_preparation(ROOT, output, admission)
        before = audit(output / "audit-before.json", policy_path)
        execution_sha = CURRENT_API.builds_execution_sha(ROOT, options.execution_scope)
        if admission:
            successor.require_green_audit(before, admission)
            if issue := toolkit_issue(before):
                raise successor.AdmissionError(issue)
            source_before = successor.frozen_source(ROOT)
            successor.require(source_before == admission.source, "Successor source changed during preflight audit")
    except SUCCESSOR_ERRORS as error:
        print(f"G6-CURRENT-NOT-VERIFIED: {error}", file=sys.stderr)
        return 1
    legacy_governed = policy.get("tuple", {}).get("daprRuntime") == "1.19.2"
    governed = legacy_governed or admission is not None
    pending_candidate = (policy.get("approval", {}).get("decision") == "pending"
                         and before.get("effectiveTuple") == policy.get("tuple"))
    fatal_prefixes = ("controlled tuple changed:", "current checkout differs from root gitlink:")
    if not pending_candidate:
        fatal_prefixes += ("Platform file host pin differs from effective tuple:",
                           "direct controlled package differs from effective tuple:")
    preflight_issues = [issue for issue in before.get("issues", []) if issue.startswith(fatal_prefixes)]
    if legacy_governed:
        preflight_issues = list(before["issues"]) + p1r_source_issues(ROOT, output, policy, before)
    if preflight_issues:
        historical.write(output / "cleanup.json", {"status": "not run", "reason": "preflight rejected source or tuple"})
        cleanup_receipt = {"path": (output / "cleanup.json").relative_to(ROOT).as_posix(),
                           "sha256": historical.API.sha256(output / "cleanup.json")}
        result = {"schema": "hexalith.g6-current-evidence.v1", "audit": before,
            "qualification": {"status": "not verified", "runner": "tools/qualification/run_g6_current.py",
                "fixture": historical.QUALIFIER, "commands": [],
                "tests": {"qualifier": {"total": 0, "passed": 0, "failed": 1, "skipped": 0},
                          "support": {"total": 0, "passed": 0, "failed": 1, "skipped": 0}},
                "receipts": {"captureDirectory": "", "files": [], "logs": [], "cleanup": cleanup_receipt},
                "cleanup": {"ownedProcessesStopped": False, "scratchRemoved": False,
                    "fixtureScratchRemoved": False, "sharedResourcesUnchanged": False,
                    "ownedContainersRemoved": False},
                "environment": {"configuration": "Debug", "dependencyMode": "source",
                    "executionScope": options.execution_scope, "buildsExecutionSha": execution_sha},
                "limitations": preflight_issues}, "approval": policy.get("approval", {})}
        result["artifactSha256"] = digest(result)
        historical.write(output / "result.json", result)
        print("G6-CURRENT-NOT-VERIFIED: " + "; ".join(preflight_issues), file=sys.stderr)
        return 1
    if legacy_governed:
        catalog_receipt_sha = historical.API.sha256(output / CATALOG_RECEIPT)
    scratch = Path(tempfile.mkdtemp(prefix="hexalith-g6-current-"))
    input_hashes = {}
    if admission:
        try:
            # Git acquisition/byte validation follows a green, exact Builds audit,
            # before any executable runs or Docker resources are created.
            raw_manifest, blob = acquire_successor_manifest(scratch)
            acquisition = successor.archive_receipt(raw_manifest, blob, admission)
            successor.retain_new(output, successor.ARCHIVE_MANIFEST, raw_manifest)
            successor.retain_new(output, successor.ARCHIVE_RECEIPT,
                                 (json.dumps(acquisition, indent=2) + "\n").encode())
            for name in (successor.ARCHIVE_RECEIPT, successor.ARCHIVE_MANIFEST, "audit-before.json"):
                input_hashes[name] = successor.sha(successor.file_bytes(output, name))
            successor.require(successor.bind_preparation(ROOT, output, admission) == catalog_receipt_sha,
                              "Catalog acquisition receipt changed during successor preflight")
            run = historical.Qualification(output, scratch, policy)
        except SUCCESSOR_ERRORS as error:
            shutil.rmtree(scratch)
            print(f"G6-CURRENT-NOT-VERIFIED: {error}", file=sys.stderr)
            return 1
    else:
        run = historical.Qualification(output, scratch, policy)
    errors: list[str] = []
    apphosts: list[dict] = []
    live_count = {"total": 0, "passed": 0, "failed": 1, "skipped": 0}
    support_count = dict(live_count)
    cleanup: dict = {}
    try:
        dapr_pair = (policy["tuple"].get("daprCli"), policy["tuple"].get("daprRuntime"))
        if admission:
            # GitHub's authorization input is not a build or fixture environment variable.
            for key in (successor.ADMISSION_ENV, successor.P1R_ENV):
                run.env.pop(key, None)
            code = build_platform_host(run, scratch, source=False)
            if code:
                raise RuntimeError("Package-mode Platform file AppHost build failed")
            apphosts.append({"path": successor.PLATFORM_HOST, "exitCode": code, "dependencyMode": "packages"})
            successor.retain_platform_graph(ROOT, scratch, output, admission, CURRENT_API)
            input_hashes[successor.PLATFORM_GRAPH] = successor.sha(successor.file_bytes(output, successor.PLATFORM_GRAPH))
            install_successor_tools(scratch, policy, run.env, raw_manifest, admission.selection["archives"])
        elif dapr_pair in CURRENT_DAPR_PAIRS:
            install_current_tools(scratch, policy, BUILDS, run.env)
        elif dapr_pair == ("1.18.0", "1.18.2"):
            historical.install(scratch, policy, environment=run.env)
        else:
            raise RuntimeError("No explicit G6 installation route for the selected Dapr pair")
        tools = scratch / "tools"
        daprd = scratch / DAPRD_INSTALL_DIR / "daprd" if admission else next((scratch / "runtime").rglob("daprd"))
        run.env["PATH"] = str(tools) + os.pathsep + run.env["PATH"]
        version_log = run.run("observe exact tool versions", ["python3", "-c",
            "import subprocess; [subprocess.run(c,check=True) for c in "
            "[['dotnet','--version'],['aspire','--version'],[" + repr(str(daprd)) + ",'--version'],['dapr','--runtime-path',"
            + repr(str(scratch / "runtime")) + ",'--version']]]"])
        if version_log != 0:
            errors.append("Selected SDK, Aspire, or Dapr version could not be observed")
        else:
            log = (output / "logs/observe-exact-tool-versions.log").read_text()
            for field in ("dotnetSdk", "aspireCli", "daprCli", "daprRuntime"):
                if policy["tuple"][field] not in log:
                    errors.append(f"Observed {field} differs from the policy")
        if admission:
            successor.log_versions(output, policy)
            if errors:
                raise RuntimeError("Governed tool version observation failed")
            successor.require(successor.frozen_source(ROOT) == admission.source
                              and successor.bind_preparation(ROOT, output, admission) == catalog_receipt_sha,
                              "Successor source or catalog changed before resources")
            for name, expected in input_hashes.items():
                successor.require(successor.sha(successor.file_bytes(output, name)) == expected,
                                  f"Successor input changed before resources: {name}")
            for binary, (_, _, _, directory) in SUCCESSOR_BINARIES.items():
                verify_successor_executable(scratch / directory / binary,
                                            admission.selection["archives"]["binaries"][binary]["executableSha256"])
        suffix = uuid.uuid4().hex
        placement = f"g6-oq8-{suffix}-placement"
        scheduler = f"g6-oq8-{suffix}-scheduler"
        if admission and run.run("pull pinned PostgreSQL fixture image", ["docker", "pull", P1R_POSTGRES_IMAGE], timeout=300):
            raise RuntimeError("Could not pull the pinned PostgreSQL fixture image")
        base = control_plane_base(run, admission) if admission else None
        # The old image table belongs to the historical path only.
        runtime_image = base["image"] if base else {
            "1.18.2": "daprio/dapr@sha256:1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb",
            "1.19.1": "daprio/dapr@sha256:19e777232b0e6e461d893a794d40e800447db75e657736e6341e80a5e4c84f3e",
            "1.19.2": "daprio/dapr@sha256:bad0f85d4bcf62e76d995adca8dc460788f8bd60ec4b9dd4db0ccc77c935b928",
        }[policy["tuple"]["daprRuntime"]]
        if governed:
            code = run.run("verify pinned PostgreSQL fixture image", ["docker", "image", "inspect",
                "--format", "{{.Id}} {{json .RepoDigests}}", P1R_POSTGRES_IMAGE])
            if admission and code != 0:
                raise RuntimeError("Could not inspect the pinned PostgreSQL fixture image")
            paths = [tools / "dapr", daprd]
            if admission:
                paths.extend(scratch / f"runtime/{role}" for role in successor.CONTROL_PLANE_PORTS)
            code = run.run("hash verified Dapr executables", ["sha256sum", *map(str, paths)])
            if admission and code != 0:
                raise RuntimeError("Could not verify the exact Dapr executable hashes before launch")
        placement_id, placement_port = run.start_container(
            placement, runtime_image, ["--port", "50005"] if base else ["./placement", "--port", "50005"], 50005,
            **({"executable": scratch / "runtime/placement"} if base else {}))
        if base:
            observe_control_plane(run, "placement", placement_id, placement_port, base)
        with socket.socket() as connection:
            connection.bind(("127.0.0.1", 0))
            scheduler_port = connection.getsockname()[1]
        scheduler_id, observed_scheduler_port = run.start_container(scheduler, runtime_image,
            ([] if base else ["./scheduler"]) + successor.scheduler_arguments(scheduler_port), 50006, scheduler_port,
            **({"executable": scratch / "runtime/scheduler"} if base else {}))
        if base:
            observe_control_plane(run, "scheduler", scheduler_id, observed_scheduler_port, base)
        redis_image = P1R_REDIS_IMAGE if governed else "redis:7.4"
        redis_id, redis_port = run.start_container(f"g6-oq8-{suffix}-redis", redis_image, [], 6379)
        capture = output / "capture"
        capture.mkdir()
        run.env.update(HEXALITH_OQ8_DAPRD_PATH=str(daprd), HEXALITH_OQ8_CONFIGURATION="Debug",
            HEXALITH_OQ8_PLACEMENT_CONTAINER=placement, HEXALITH_OQ8_SCHEDULER_CONTAINER=scheduler,
            HEXALITH_OQ8_NAMESPACE=f"g6-oq8-{suffix}", HEXALITH_OQ8_REDIS_ENDPOINT=f"127.0.0.1:{redis_port}",
            HEXALITH_OQ8_EVIDENCE_DIRECTORY=str(scratch / "fixture-controls" if admission else capture),
            HEXALITH_OQ8_CLEANUP_PATH=str(scratch / ("fixture-controls-cleanup.json" if admission else "fixture-cleanup.json")),
            HEXALITH_OQ8_DIAGNOSTICS_PATH=str(scratch / "fixture-diagnostics.json"))
        build = ["--configuration", "Debug", "--no-incremental",
                 "-p:UseHexalithProjectReferences=true", "-v:minimal"]
        incremental_build = ["--configuration", "Debug",
                             "-p:UseHexalithProjectReferences=true", "-v:minimal"]
        live_project = "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj"
        support_project = "tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj"
        live_dll = EVENTSTORE / "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll"
        support_dll = EVENTSTORE / "tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll"
        live_build = run.run("fresh EventStore qualifier build", ["dotnet", "build", live_project, *build], EVENTSTORE)
        support_dll.unlink(missing_ok=True)
        support_build = run.run("fresh EventStore support build", ["dotnet", "build", support_project, *incremental_build], EVENTSTORE)
        historical.run_fixture_controls(run, live_build, live_dll)
        if live_build == 0:
            if admission:
                fixture_capture = scratch / "oq8-capture"
                fixture_capture.mkdir()
                run.env["HEXALITH_OQ8_EVIDENCE_DIRECTORY"] = str(fixture_capture)
                successor.require(not (scratch / "fixture-cleanup.json").exists(), "Fixture cleanup evidence predates the qualifier")
                run.env["HEXALITH_OQ8_CLEANUP_PATH"] = str(scratch / "fixture-cleanup.json")
                started = dt.datetime.now(dt.timezone.utc).date().isoformat()
            live_code = run.run("real PostgreSQL two-sidecar stop/restart qualifier", ["dotnet", str(live_dll),
                "-method", historical.QUALIFIER, "-noColor", "-result-ctrf", str(scratch / "qualifier-ctrf.json")], EVENTSTORE, 900)
            if admission and live_code == 0:
                observed = successor.file_bytes(fixture_capture, "observations.json")
                fixture_cleanup = successor.json_object(successor.file_bytes(scratch, "fixture-cleanup.json"), "fixture cleanup")
                receipt = {"schema": "hexalith.projects.g6-fixture-observations.v1", "binding": admission.binding(),
                           "namespace": run.env["HEXALITH_OQ8_NAMESPACE"], "observationsSha256": successor.sha(observed),
                           "qualifierSha256": successor.sha(successor.file_bytes(scratch, "qualifier-ctrf.json")),
                           "postgresContainerId": fixture_cleanup["postgresContainerId"],
                           "captureDates": [started, dt.datetime.now(dt.timezone.utc).date().isoformat()]}
                successor.retain_new(output, "capture/observations.json", observed)
                successor.retain_new(output, successor.FIXTURE_RECEIPT, (json.dumps(receipt, indent=2) + "\n").encode())
                input_hashes[successor.FIXTURE_RECEIPT] = successor.sha(successor.file_bytes(output, successor.FIXTURE_RECEIPT))
        else:
            errors.append("Fresh qualifier build failed; old binaries were not executed")
        selectors = support_selectors(EVENTSTORE)
        if len(selectors) != len(set(selectors)) or len(selectors) != 21:
            errors.append("Deterministic support selector inventory changed")
        elif support_build == 0:
            run.run("21 exact deterministic support selectors", ["dotnet", str(support_dll),
                *[argument for selector in selectors for argument in ("-method", selector)], "-noColor",
                "-result-ctrf", str(scratch / "support-ctrf.json")], EVENTSTORE)
        else:
            errors.append("Fresh support build failed; old binaries were not executed")
        if governed:
            run.run("observe pinned Redis version", ["docker", "exec", redis_id, "redis-server", "--version"])
            redis_ping = run.run("observe owned Redis PING", ["docker", "exec", redis_id, "redis-cli", "PING"])
            if redis_ping != 0 or (output / "logs/observe-owned-redis-ping.log").read_text().strip() != "PONG":
                errors.append("Owned Redis did not return PONG")
            if admission:
                runtime = successor.runtime_observation(output, admission, input_hashes[successor.ARCHIVE_RECEIPT])
                successor.retain_new(output, successor.RUNTIME_RECEIPT, (json.dumps(runtime, indent=2) + "\n").encode())
                for binary, (_, _, _, directory) in SUCCESSOR_BINARIES.items():
                    verify_successor_executable(scratch / directory / binary,
                                                admission.selection["archives"]["binaries"][binary]["executableSha256"])
            native = output / "native"
            native.mkdir()
            for name in NATIVE_REPORTS:
                report = scratch / name
                if passed(counts(report), minimum=1):
                    shutil.copyfile(report, native / name)
        # EventStore retired its OQ8 capture validator; retain portable test documents from CTRF.
        if (scratch / "qualifier-ctrf.json").is_file():
            historical.retain_qualifier_result(scratch / "qualifier-ctrf.json", capture / "test-results.json")
        if (scratch / "support-ctrf.json").is_file():
            historical.retain_support_results(scratch / "support-ctrf.json", capture / "deterministic-support.json", selectors)
            errors.extend(support_coverage_issues(capture / "deterministic-support.json"))
        live_count = counts(scratch / "qualifier-ctrf.json")
        support_count = counts(scratch / "support-ctrf.json")
        # Compile every selected AppHost and a transitive consumer in Debug/source mode.
        # The file-based Platform host needs the source choice as a global property too.
        # FrontComposer resolves this workspace's root-declared Builds and Platform siblings itself.
        baseline = json.loads((BUILDS / "Tools/runtime-toolchain-baseline-2026-10-01.json").read_text())
        conversations_mapping = conversations_source_mapping(run, scratch)
        for item in baseline["pinAudit"]["appHostProjects"]:
            project = ROOT / item["path"]
            if item["path"].startswith(CONVERSATIONS_PREFIX):
                command = ["env", *conversations_mapping, "dotnet", "build", str(project), *build]
            else:
                shutil.rmtree(project.parent / "bin/Debug", ignore_errors=True)
                command = ["dotnet", "build", str(project), *incremental_build, "-p:HexalithConversationsFromSource=false"]
            code = run.run("AppHost build " + project.parent.name, command, project.parent)
            apphosts.append({"path": item["path"], "exitCode": code, "dependencyMode": "source"})
        if not admission:
            code = build_platform_host(run, scratch, source=True)
            apphosts.append({"path": successor.PLATFORM_HOST, "exitCode": code, "dependencyMode": "source"})
        mcp = ROOT / "references/Hexalith.McpCli/src/Hexalith.McpCli/Hexalith.McpCli.csproj"
        mcpcli_dotnet = ROOT / "tools/qualification/g6_mcpcli_dotnet.sh"
        shutil.rmtree(mcp.parent / "bin/Debug", ignore_errors=True)
        run.run("McpCli transitive Dapr consumer", ["bash", str(mcpcli_dotnet), "build", str(mcp), *incremental_build], mcp.parent)
    except Exception as error:
        errors.append(run.sanitize(str(error)))
        print("G6-CURRENT-FAILED: " + errors[-1], file=sys.stderr, flush=True)
    finally:
        try:
            cleanup = run.cleanup()
            historical.retain_cleanup_failure(cleanup, errors)
        except Exception as error:
            errors.append("Cleanup failed: " + run.sanitize(str(error)))
            cleanup = {}
    historical.write(output / "cleanup.json", cleanup)
    try:
        after = audit(output / "audit-after.json", policy_path)
    except SUCCESSOR_ERRORS as error:
        if not admission:
            raise
        errors.append("Builds audit after qualification failed: " + run.sanitize(str(error)))
        after = {}
    if issue := toolkit_issue(after):
        errors.append(issue)
    if before.get("materialInputs", {}).get("fingerprint") != after.get("materialInputs", {}).get("fingerprint"):
        errors.append("Material runtime inputs changed during qualification")
    if before.get("source") != after.get("source"):
        errors.append("Tested source changed during qualification")
    if any(item["exitCode"] != 0 for item in run.commands):
        errors.append("A required qualifier, support, consumer, or capture command failed")
    if not (live_count == {"total": 1, "passed": 1, "failed": 0, "skipped": 0}
            and support_count == {"total": 33, "passed": 33, "failed": 0, "skipped": 0}):
        errors.append("Critical runtime or support tests failed, skipped, or were unavailable")
    if len(apphosts) != 10 or any(item["exitCode"] != 0 for item in apphosts):
        errors.append("Selected AppHosts did not all compile")
    capture = output / "capture"
    receipt_files = []
    for name in CAPTURE_FILES:
        path = capture / name
        if path.is_file():
            receipt_files.append({"name": name, "sha256": historical.API.sha256(path)})
    if len(receipt_files) != len(CAPTURE_FILES):
        errors.append("The three required EventStore capture documents were not retained")
    governed_receipts = {}
    if admission:
        try:
            successor.require_green_audit(after, admission)
            successor.require(successor.bind_preparation(ROOT, output, admission) == catalog_receipt_sha,
                              "Catalog acquisition receipt changed during qualification")
            governed_receipts = successor.receipt_hashes(output)
            successor.require(all(governed_receipts[name] == expected for name, expected in input_hashes.items()),
                              "Archive acquisition or preflight audit bytes changed during qualification")
        except SUCCESSOR_ERRORS as error:
            errors.append(run.sanitize(str(error)))
    elif legacy_governed:
        for name in (CATALOG_RECEIPT, "audit-after.json", *(f"native/{name}" for name in NATIVE_REPORTS)):
            path = output / name
            if path.is_file():
                governed_receipts[name] = historical.API.sha256(path)
            else:
                errors.append(f"Required Story 7.1 G-6 evidence was not retained: {name}")
        if governed_receipts.get(CATALOG_RECEIPT) != catalog_receipt_sha:
            errors.append("Catalog acquisition receipt changed during qualification")
    qualified = not errors and after.get("tupleApproved") is True and not after.get("issues")
    status = "qualified" if qualified else "failed" if errors else "not verified"
    receipt_logs = [{"purpose": item["purpose"], "path": item["logPath"], "sha256": item["logSha256"]}
                    for item in run.commands]
    cleanup_receipt = {"path": (output / "cleanup.json").relative_to(ROOT).as_posix(),
                       "sha256": historical.API.sha256(output / "cleanup.json")}
    receipt = {
        "schema": "hexalith.g6-current-evidence.v1",
        "audit": after,
        "qualification": {
            "status": status,
            "runner": "tools/qualification/run_g6_current.py",
            "fixture": historical.QUALIFIER,
            "commands": [{key: item[key] for key in ("purpose", "command", "exitCode")} for item in run.commands],
            "tests": {"qualifier": live_count, "support": support_count},
            "receipts": {"captureDirectory": capture.relative_to(ROOT).as_posix(),
                         "files": receipt_files, "logs": receipt_logs, "cleanup": cleanup_receipt},
            "cleanup": {"ownedProcessesStopped": cleanup.get("ownedProcessesStopped") is True,
                "scratchRemoved": cleanup.get("scratchRemoved") is True,
                "fixtureScratchRemoved": cleanup.get("fixtureScratchRemoved") is True,
                "sharedResourcesUnchanged": cleanup.get("before") == cleanup.get("after") if cleanup else False,
                "ownedContainersRemoved": (sorted(item["id"] for item in cleanup.get("ownedContainers", []))
                    == sorted(cleanup.get("removedContainerIds", []))) if cleanup else False},
            "environment": {"configuration": "Debug", "dependencyMode": "source",
                "daprRuntime": policy["tuple"]["daprRuntime"], "platformAppHostDependencyMode": "packages",
                "executionScope": options.execution_scope, "buildsExecutionSha": execution_sha,
                "buildControls": run.build_controls(),
                **({"governedReceiptSha256": governed_receipts} if governed else {}),
                **({"successor": admission.binding()} if admission else {})},
            "limitations": ["Checkout-source proof; published EventStore archives, G-4/G-5, P1R and release readiness are separate.", *errors],
        },
        "approval": policy.get("approval", {}),
    }
    receipt["artifactSha256"] = digest(receipt)
    historical.write(output / "result.json", receipt)
    if admission and qualified:
        try:
            validate_successor(output, admission)
        except SUCCESSOR_ERRORS as error:
            qualified = False
            status = "failed"
            receipt["qualification"]["status"] = status
            receipt["qualification"]["limitations"].append(run.sanitize(str(error)))
            receipt["artifactSha256"] = digest(receipt)
            historical.write(output / "result.json", receipt)
    print(f"G6-CURRENT-{status.upper().replace(' ', '-')}: {output / 'result.json'}")
    return 0 if qualified else 1


if __name__ == "__main__":
    raise SystemExit(main())
