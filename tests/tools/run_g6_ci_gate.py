#!/usr/bin/env python3
"""Audit G-6 on every CI checkout; run OQ8 when selected runtime inputs changed."""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/qualification"))
from check_conversations_toolkit import CONVERSATIONS_APPHOST, toolkit_issue
import g6_successor as successor
from install_g6_current_tools import SUCCESSOR_PAIR

POLICY = Path("tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json")
AUDIT_POLICY = Path("tools/qualification/g6-current-policy-2026-12-24-dapr-runtime-1193.json")
AUDITOR = Path("references/Hexalith.Builds/Tools/g6_current.py")
RUNNER = Path("tools/qualification/run_g6_current.py")

SHA = re.compile(r"[0-9a-f]{40}")
BUILDS_REFERENCE = re.compile(r"uses:\s*Hexalith/Hexalith\.Builds/[^\s@]+@(?P<sha>[^\s#]+)")


def git(*args: str) -> subprocess.CompletedProcess[str]:
    return subprocess.run(["git", "-C", str(ROOT), *args], capture_output=True, text=True, check=False)


def builds_execution_pins() -> list[str]:
    active = "\n".join(line for line in (ROOT / ".github/workflows/ci.yml").read_text().splitlines()
                       if not line.lstrip().startswith("#"))
    pins = sorted({entry["sha"] for entry in BUILDS_REFERENCE.finditer(active)})
    if len(pins) != 1 or not SHA.fullmatch(pins[0]):
        raise RuntimeError("Direct ci.yml references must use one immutable Builds execution SHA")
    return pins


def selection(event: str, base: str, policy: dict) -> tuple[bool, str]:
    if event == "schedule":
        return True, "scheduled qualification"
    if event not in {"push", "pull_request"} or not SHA.fullmatch(base) or base == "0" * 40:
        return True, "change base unavailable"
    probe = git("cat-file", "-e", f"{base}^{{commit}}")
    if probe.returncode:
        return True, "change base is not available locally"
    changed = git("diff", "--name-only", "--no-ext-diff", base, "HEAD")
    if changed.returncode:
        return True, "changed paths could not be determined"
    paths = changed.stdout.splitlines()
    material = set(policy["materialFiles"])
    prefixes = tuple(policy["materialPrefixes"])
    for path in paths:
        if path.startswith("references/"):
            root = path.rstrip("/") + "/"
            if any(item.startswith(root) for item in material) or any(item.startswith(root) for item in prefixes):
                return True, f"runtime-owning submodule changed: {path}"
            continue
        if path == ".gitmodules" or path in material or path.startswith(prefixes):
            return True, f"material or submodule change: {path}"
    return False, "not required by this change"


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--event", required=True)
    parser.add_argument("--base-sha", default="")
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--policy", type=Path)
    parser.add_argument("--successor-selection")
    parser.add_argument("--execution-scope", choices=("ci", "release"), default="ci")
    parser.add_argument("--phase", choices=("prepare", "catalog", "audit", "qualify"), default="qualify")
    options = parser.parse_args(arguments)
    output = options.output.resolve()
    if not output.is_relative_to(ROOT):
        parser.error("G-6 CI output must be under the Projects workspace")
    admission = None
    try:
        if options.execution_scope == "release" and (
                options.phase not in {"prepare", "catalog", "audit"} or not options.successor_selection):
            raise RuntimeError("Release requires explicit admission and the dedicated live release runner")
        if options.successor_selection is not None or options.event == successor.EXECUTION_EVENT:
            from run_g6_current import CURRENT_API, SUCCESSOR_ERRORS

            try:
                admission = successor.load_admission(
                    ROOT, options.successor_selection, options.execution_scope, options.event, os.environ, CURRENT_API,
                    (ROOT / options.policy).resolve() if options.policy is not None else None)
            except SUCCESSOR_ERRORS as error:
                raise RuntimeError(str(error)) from error
            policy_path, policy = admission.policy_path, admission.policy
        else:
            policy_path = ROOT / (options.policy or POLICY)
            policy = json.loads(policy_path.read_text(encoding="utf-8"))
            if policy.get("tuple", {}).get("daprRuntime") == SUCCESSOR_PAIR[1] and options.policy != AUDIT_POLICY:
                raise RuntimeError("Dapr 1.19.3 requires an explicit reviewed successor selection")
        output.mkdir(parents=True, exist_ok=True)
        if options.phase == "prepare":
            if admission:
                admission.write_inputs(output)
            required = True if admission else selection(options.event, options.base_sha, policy)[0]
            values = {
                "policy": policy_path.relative_to(ROOT).as_posix(),
                "mode": "governed" if admission else "legacy",
                "required": "true" if required else "false",
            }
            github_output = os.environ.get("GITHUB_OUTPUT")
            if github_output:
                with Path(github_output).open("a", encoding="utf-8") as stream:
                    for key, value in values.items():
                        stream.write(f"{key}={value}\n")
            else:
                print(json.dumps(values))
            return 0
        if admission:
            successor.bind_preparation(ROOT, output, admission, create=options.phase == "catalog")
        if options.phase == "catalog":
            return 0
        execution_pins = [admission.selection["buildsExecutionSha"]] if admission else builds_execution_pins()
        audit_path = output / "current-audit.json"
        command = [sys.executable, str(ROOT / AUDITOR), "audit", "--workspace", str(ROOT),
                   "--policy", str(policy_path), "--out", str(audit_path)]
        subprocess.run(command, check=True)
        audit = json.loads(audit_path.read_text(encoding="utf-8"))
        issue = toolkit_issue(audit) if CONVERSATIONS_APPHOST in policy.get("resolvedProjects", []) else None
        if issue:
            audit["issues"].append(issue)
            audit["tupleApproved"] = False
        if admission:
            successor.require_green_audit(audit, admission)
            required, reason = True, "explicit owner-approved successor qualification"
        else:
            required, reason = selection(options.event, options.base_sha, policy)
        unselected_successor = not admission and (
            options.policy == AUDIT_POLICY or audit.get("effectiveTuple", {}).get("daprRuntime") == SUCCESSOR_PAIR[1])
        if required and unselected_successor:
            raise RuntimeError("The live Dapr 1.19.3 tuple requires an explicit reviewed successor selection")
        if options.phase == "audit":
            if admission:
                print("G6-SUCCESSOR-AUDIT-GREEN: verified exact source, policy and effective graph")
            if github_output := os.environ.get("GITHUB_OUTPUT"):
                with Path(github_output).open("a", encoding="utf-8") as stream:
                    stream.write(f"pull-legacy-postgres={'false' if admission or unselected_successor else 'true'}\n")
            return 0
        (output / "selection.json").write_text(json.dumps({"status": "required" if required else "not required by this change",
            "reason": reason, "source": audit["source"], "materialFingerprint": audit["materialInputs"]["fingerprint"],
            "tupleApproved": audit["tupleApproved"], "issues": audit["issues"],
            "buildsExecutionPins": execution_pins,
            **({"successor": admission.binding()} if admission else {})}, indent=2) + "\n", encoding="utf-8")
        if not required:
            print("G6-CURRENT-NOT-REQUIRED-BY-THIS-CHANGE: " + reason
                  + f"; current tuple approved={audit['tupleApproved']}; issues={len(audit['issues'])}")
            return 0
        if issue:
            raise RuntimeError(issue)
        print("G6-CURRENT-REQUIRED: " + reason, flush=True)
        runner = [sys.executable, str(ROOT / RUNNER), "--policy", str(policy_path),
                  "--output", str(output), "--execution-scope", "ci"]
        if admission:
            runner += ["--successor-selection", admission.selection_path]
        subprocess.run(runner, check=True)
        validation = ([*runner, "--validate-only"] if admission else
                      [sys.executable, str(ROOT / AUDITOR), "validate", "--workspace", str(ROOT),
                       "--policy", str(policy_path), "--evidence", str(output / "result.json")])
        subprocess.run(validation, check=True)
        return 0
    except (OSError, subprocess.CalledProcessError, RuntimeError, KeyError, ValueError) as error:
        print(f"G6-CURRENT-CI-FAILED: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
