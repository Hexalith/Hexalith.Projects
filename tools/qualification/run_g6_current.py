#!/usr/bin/env python3
"""Run the current G-6 proof and retain one compact, source-bound result.

Historical v2 packet creation stays in run_g6_qualification.py. This runner reuses
its isolated process/container ownership controls and writes v3 evidence only.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import uuid
from pathlib import Path

import run_g6_qualification as historical
from check_conversations_toolkit import toolkit_issue
from install_g6_current_tools import CURRENT_DAPR_PAIRS, install_current_tools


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
                   ["dotnet", "build", str(MODULE_CLI), "--configuration", "Release", "-m:1", "/nr:false"],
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

    The integration workflow used to carry this inventory. When it no longer
    lists those methods, the live OQ8 test retains the same names as
    deterministicSupportOracles. Either source must still be exactly 21 unique
    selectors; an empty or drifted inventory stays a failure.
    """
    workflow = (eventstore / ".github/workflows/integration.yml").read_text(encoding="utf-8")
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


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--policy", type=Path, default=POLICY)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--execution-scope", choices=("ci", "release"), default="ci")
    options = parser.parse_args(arguments)
    policy_path = options.policy.resolve()
    output = options.output.resolve()
    if not output.is_relative_to(ROOT):
        parser.error("Output must be under the Projects workspace for sanitized command logs")
    if (output / "result.json").exists():
        parser.error("Refusing to overwrite a retained G-6 result")
    policy = json.loads(policy_path.read_text(encoding="utf-8"))
    output.mkdir(parents=True, exist_ok=True)
    before = audit(output / "audit-before.json", policy_path)
    execution_sha = CURRENT_API.builds_execution_sha(ROOT, options.execution_scope)
    governed = policy.get("tuple", {}).get("daprRuntime") == "1.19.2"
    pending_candidate = (policy.get("approval", {}).get("decision") == "pending"
                         and before.get("effectiveTuple") == policy.get("tuple"))
    fatal_prefixes = ("controlled tuple changed:", "current checkout differs from root gitlink:")
    if not pending_candidate:
        fatal_prefixes += ("Platform file host pin differs from effective tuple:",
                           "direct controlled package differs from effective tuple:")
    preflight_issues = [issue for issue in before.get("issues", []) if issue.startswith(fatal_prefixes)]
    if governed:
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
    catalog_receipt_sha = historical.API.sha256(output / CATALOG_RECEIPT) if governed else None
    scratch = Path(tempfile.mkdtemp(prefix="hexalith-g6-current-"))
    run = historical.Qualification(output, scratch, policy)
    errors: list[str] = []
    apphosts: list[dict] = []
    live_count = {"total": 0, "passed": 0, "failed": 1, "skipped": 0}
    support_count = dict(live_count)
    cleanup: dict = {}
    try:
        dapr_pair = (policy["tuple"].get("daprCli"), policy["tuple"].get("daprRuntime"))
        if dapr_pair in CURRENT_DAPR_PAIRS:
            install_current_tools(scratch, policy, BUILDS, run.env)
        elif dapr_pair == ("1.18.0", "1.18.2"):
            historical.install(scratch, policy, environment=run.env)
        else:
            raise RuntimeError("No explicit G6 installation route for the selected Dapr pair")
        tools = scratch / "tools"
        daprd = next((scratch / "runtime").rglob("daprd"))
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
        suffix = uuid.uuid4().hex
        placement = f"g6-oq8-{suffix}-placement"
        scheduler = f"g6-oq8-{suffix}-scheduler"
        # Each explicitly selected Linux amd64 registry manifest is part of this qualifier's
        # material source closure. A mutable tag cannot substitute a different image.
        runtime_image = {
            "1.18.2": "daprio/dapr@sha256:1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb",
            "1.19.1": "daprio/dapr@sha256:19e777232b0e6e461d893a794d40e800447db75e657736e6341e80a5e4c84f3e",
            "1.19.2": "daprio/dapr@sha256:bad0f85d4bcf62e76d995adca8dc460788f8bd60ec4b9dd4db0ccc77c935b928",
        }[policy["tuple"]["daprRuntime"]]
        if governed:
            run.run("verify pinned PostgreSQL fixture image", ["docker", "image", "inspect",
                "--format", "{{.Id}} {{json .RepoDigests}}", P1R_POSTGRES_IMAGE])
            run.run("hash verified Dapr executables", ["sha256sum", str(tools / "dapr"), str(daprd)])
        run.start_container(placement, runtime_image, ["./placement", "--port", "50005"], 50005)
        with socket.socket() as connection:
            connection.bind(("127.0.0.1", 0))
            scheduler_port = connection.getsockname()[1]
        run.start_container(scheduler, runtime_image, ["./scheduler", "--port", "50006",
            "--etcd-data-dir", "/tmp/g6-scheduler", "--etcd-client-listen-address", "0.0.0.0",
            "--override-broadcast-host-port", f"127.0.0.1:{scheduler_port}"], 50006, scheduler_port)
        redis_image = P1R_REDIS_IMAGE if governed else "redis:7.4"
        redis_id, redis_port = run.start_container(f"g6-oq8-{suffix}-redis", redis_image, [], 6379)
        capture = output / "capture"
        capture.mkdir()
        run.env.update(HEXALITH_OQ8_DAPRD_PATH=str(daprd), HEXALITH_OQ8_CONFIGURATION="Debug",
            HEXALITH_OQ8_PLACEMENT_CONTAINER=placement, HEXALITH_OQ8_SCHEDULER_CONTAINER=scheduler,
            HEXALITH_OQ8_NAMESPACE=f"g6-oq8-{suffix}", HEXALITH_OQ8_REDIS_ENDPOINT=f"127.0.0.1:{redis_port}",
            HEXALITH_OQ8_EVIDENCE_DIRECTORY=str(capture),
            HEXALITH_OQ8_CLEANUP_PATH=str(scratch / "fixture-cleanup.json"),
            HEXALITH_OQ8_DIAGNOSTICS_PATH=str(scratch / "fixture-diagnostics.json"))
        build = ["--configuration", "Debug", "--no-incremental", "-m:1",
                 "-p:UseHexalithProjectReferences=true", "-v:minimal"]
        live_project = "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Hexalith.EventStore.Server.LiveSidecar.Tests.csproj"
        support_project = "tests/Hexalith.EventStore.Server.Tests/Hexalith.EventStore.Server.Tests.csproj"
        live_build = run.run("fresh EventStore qualifier build", ["dotnet", "build", live_project, *build], EVENTSTORE)
        support_build = run.run("fresh EventStore support build", ["dotnet", "build", support_project, *build], EVENTSTORE)
        live_dll = EVENTSTORE / "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.LiveSidecar.Tests.dll"
        support_dll = EVENTSTORE / "tests/Hexalith.EventStore.Server.Tests/bin/Debug/net11.0/Hexalith.EventStore.Server.Tests.dll"
        historical.run_fixture_controls(run, live_build, live_dll)
        if live_build == 0:
            run.run("real PostgreSQL two-sidecar stop/restart qualifier", ["dotnet", str(live_dll),
                "-method", historical.QUALIFIER, "-noColor", "-result-ctrf", str(scratch / "qualifier-ctrf.json")], EVENTSTORE, 900)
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
                command = ["dotnet", "build", str(project), *build, "-p:HexalithConversationsFromSource=false"]
            code = run.run("AppHost build " + project.parent.name, command, project.parent)
            apphosts.append({"path": item["path"], "exitCode": code, "dependencyMode": "source"})
        platform = ROOT / "references/Hexalith.Platform/apphost.cs"
        # A shared BaseIntermediateOutputPath collapses every project onto one assets
        # file and stops excluding each project's obj tree. Artifacts output keeps a
        # directory per project outside the repository.
        code = run.run("AppHost build Hexalith.Platform", ["dotnet", "build", str(platform),
            "--configuration", "Debug", "--no-incremental", "-v:minimal",
            "-p:UseHexalithProjectReferences=true",
            f"--artifacts-path={scratch / 'platform-artifacts'}"], platform.parent)
        apphosts.append({"path": platform.relative_to(ROOT).as_posix(), "exitCode": code, "dependencyMode": "source"})
        mcp = ROOT / "references/Hexalith.McpCli/src/Hexalith.McpCli/Hexalith.McpCli.csproj"
        mcpcli_dotnet = ROOT / "tools/qualification/g6_mcpcli_dotnet.sh"
        run.run("McpCli transitive Dapr consumer", ["bash", str(mcpcli_dotnet), "build", str(mcp), *build], mcp.parent)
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
    after = audit(output / "audit-after.json", policy_path)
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
    if governed:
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
                **({"governedReceiptSha256": governed_receipts} if governed else {})},
            "limitations": ["Checkout-source proof; published EventStore archives, G-4/G-5, P1R and release readiness are separate.", *errors],
        },
        "approval": policy.get("approval", {}),
    }
    receipt["artifactSha256"] = digest(receipt)
    historical.write(output / "result.json", receipt)
    print(f"G6-CURRENT-{status.upper().replace(' ', '-')}: {output / 'result.json'}")
    return 0 if qualified else 1


if __name__ == "__main__":
    raise SystemExit(main())
