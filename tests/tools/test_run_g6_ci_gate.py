"""Hermetic change selection controls for the current G-6 CI gate."""

from __future__ import annotations

import importlib.util
import json
import os
import re
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch


SCRIPT = Path(__file__).resolve().with_name("run_g6_ci_gate.py")
SPEC = importlib.util.spec_from_file_location("g6_ci_gate", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
GATE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GATE)
BASE = "a" * 40
POLICY = {"materialFiles": ["global.json", "references/Hexalith.Builds/Props/Directory.Packages.props"],
          "materialPrefixes": ["src/", "references/Hexalith.EventStore/src/"]}


class G6ChangeSelectionTests(unittest.TestCase):
    def test_default_and_explicit_policy_reach_audit_runner_and_validation(self) -> None:
        policy_relative = Path("tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json")
        with tempfile.TemporaryDirectory() as temporary, patch.object(GATE, "ROOT", Path(temporary)):
            root = Path(temporary)
            selected_policy = root / policy_relative
            selected_policy.parent.mkdir(parents=True)
            selected_policy.write_text(json.dumps(POLICY), encoding="utf-8")
            custom_policy = root / "policy.json"
            custom_policy.write_text(json.dumps(POLICY), encoding="utf-8")
            for name, arguments, expected in (
                ("default", [], selected_policy),
                ("explicit", ["--policy", str(custom_policy.relative_to(GATE.ROOT))], custom_policy),
            ):
                with self.subTest(name=name):
                    calls = []

                    def fake_run(command, **_kwargs):
                        calls.append(command)
                        if "audit" in command:
                            Path(command[command.index("--out") + 1]).write_text(json.dumps({
                                "source": {}, "materialInputs": {"fingerprint": "a" * 64},
                                "tupleApproved": True, "issues": [],
                            }), encoding="utf-8")
                        return subprocess.CompletedProcess(command, 0)

                    with patch.object(GATE, "builds_execution_pins", return_value=["b" * 40]), \
                         patch.object(GATE, "selection", return_value=(True, "controlled material change")), \
                         patch.object(GATE.subprocess, "run", side_effect=fake_run):
                        result = GATE.main(["--event", "push", "--output", str(root / name), *arguments])
                    self.assertEqual(0, result)
                    self.assertEqual(3, len(calls))
                    self.assertEqual("audit", calls[0][2])
                    self.assertEqual(str(GATE.ROOT / GATE.RUNNER), calls[1][1])
                    self.assertEqual("validate", calls[2][2])
                    for command in calls:
                        self.assertEqual(str(expected), command[command.index("--policy") + 1])

    def select(self, changed: str, event: str = "push", base: str = BASE, policy: dict = POLICY) -> tuple[bool, str]:
        def fake_git(*arguments):
            if arguments[0] == "cat-file":
                return subprocess.CompletedProcess(arguments, 0, "", "")
            self.assertEqual("diff", arguments[0])
            return subprocess.CompletedProcess(arguments, 0, changed, "")
        with patch.object(GATE, "git", side_effect=fake_git):
            return GATE.selection(event, base, policy)

    def test_manifest_only_push_requires_live_proof(self) -> None:
        manifest = "module/hexalith.module-manifest.v2.json"
        policy = json.loads((GATE.ROOT / "tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json").read_text())
        required, reason = self.select(manifest + "\n", policy=policy)
        self.assertTrue(required)
        self.assertIn(manifest, reason)

    def test_unrelated_root_gitlink_does_not_require_live_proof(self) -> None:
        self.assertEqual((False, "not required by this change"),
                         self.select("references/Hexalith.AI.Tools\n"))

    def test_runtime_owner_gitlink_requires_live_proof(self) -> None:
        required, reason = self.select("references/Hexalith.EventStore\n")
        self.assertTrue(required)
        self.assertIn("runtime-owning submodule", reason)

    def test_root_material_requires_live_proof(self) -> None:
        self.assertTrue(self.select("src/Hexalith.Projects.AppHost/Program.cs\n")[0])
        self.assertTrue(self.select("global.json\n")[0])

    def test_unrelated_root_document_is_not_required(self) -> None:
        self.assertEqual((False, "not required by this change"), self.select("docs/guide.md\n"))

    def test_schedule_or_uncertain_base_is_fail_closed(self) -> None:
        self.assertTrue(GATE.selection("schedule", "", POLICY)[0])
        self.assertTrue(GATE.selection("push", "0" * 40, POLICY)[0])

    def test_docs_only_change_reports_not_required_even_with_unapproved_audit(self) -> None:
        (GATE.ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=GATE.ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            policy = root / "policy.json"
            policy.write_text(json.dumps(POLICY), encoding="utf-8")
            output = root / "result"
            audit = {"source": {"rootSha": "b" * 40, "gitlinks": []},
                     "materialInputs": {"fingerprint": "c" * 64},
                     "tupleApproved": False, "issues": ["owner approval is pending"]}
            calls = []

            def fake_run(command, **_kwargs):
                calls.append(command)
                Path(command[command.index("--out") + 1]).write_text(json.dumps(audit), encoding="utf-8")
                return subprocess.CompletedProcess(command, 0)

            with patch.object(GATE, "builds_execution_pins", return_value=["d" * 40]), \
                 patch.object(GATE, "selection", return_value=(False, "not required by this change")), \
                 patch.object(GATE.subprocess, "run", side_effect=fake_run):
                result = GATE.main(["--event", "push", "--base-sha", BASE,
                                    "--policy", str(policy), "--output", str(output)])
            self.assertEqual(0, result)
            self.assertEqual(1, len(calls), "the live runner must not start")
            selected = json.loads((output / "selection.json").read_text(encoding="utf-8"))
            self.assertEqual("not required by this change", selected["status"])
            self.assertFalse(selected["tupleApproved"])
            self.assertEqual(["owner approval is pending"], selected["issues"])





    def test_prepare_emits_required_verdict_from_change_selection(self) -> None:
        with tempfile.TemporaryDirectory() as temporary, patch.object(GATE, "ROOT", Path(temporary)):
            root = Path(temporary)
            policy_path = root / "policy.json"
            policy_path.write_text(json.dumps(POLICY), encoding="utf-8")
            for label, event, base_sha, selected, expected_required in (
                ("docs-only push", "push", BASE, (False, "not required by this change"), "false"),
                ("material push", "push", BASE, (True, "material or submodule change: src/a.cs"), "true"),
                ("missing base", "push", "", (True, "change base unavailable"), "true"),
                ("scheduled", "schedule", "", (True, "scheduled qualification"), "true"),
            ):
                with self.subTest(label=label):
                    outputs_file = root / f"{label.replace(' ', '_')}.out"
                    output_dir = root / f"{label.replace(' ', '_')}.dir"
                    with patch.object(GATE, "selection", return_value=selected), \
                         patch.dict(os.environ, {"GITHUB_OUTPUT": str(outputs_file)}):
                        rc = GATE.main([
                            "--event", event, "--base-sha", base_sha,
                            "--policy", "policy.json", "--output", str(output_dir),
                            "--phase", "prepare",
                        ])
                    self.assertEqual(0, rc)
                    outputs = dict(line.split("=", 1) for line in outputs_file.read_text().splitlines())
                    self.assertEqual(
                        {"policy": "policy.json", "mode": "legacy", "required": expected_required},
                        outputs,
                    )

    def test_unselected_live_1193_preserves_docs_only_but_refuses_required_proof(self):
        with tempfile.TemporaryDirectory() as temporary, patch.object(GATE, "ROOT", Path(temporary)):
            root = Path(temporary)
            path = root / GATE.POLICY
            path.parent.mkdir(parents=True)
            path.write_text(json.dumps(POLICY))
            calls = []

            def audit(command, **_kwargs):
                self.assertIn("audit", command)
                calls.append(command)
                Path(command[command.index("--out") + 1]).write_text(json.dumps({
                    "effectiveTuple": {"daprRuntime": "1.19.3"}, "tupleApproved": False, "issues": [],
                    "source": {}, "materialInputs": {"fingerprint": "a" * 64},
                }))
                return subprocess.CompletedProcess(command, 0)

            with patch.object(GATE, "builds_execution_pins", return_value=["b" * 40]), \
                 patch.object(GATE.subprocess, "run", side_effect=audit), \
                 patch.dict(os.environ, {"GITHUB_OUTPUT": str(root / "outputs")}):
                for required in (True, False):
                    with patch.object(GATE, "selection", return_value=(required, "test change selection")):
                        for phase in ("audit", "qualify"):
                            output = root / f"{required}-{phase}"
                            self.assertEqual(int(required), GATE.main(["--event", "push", "--output", str(output), "--phase", phase]))
                            if not required and phase == "qualify":
                                selected = json.loads((output / "selection.json").read_bytes())
                                self.assertEqual("not required by this change", selected["status"])
                            else:
                                self.assertFalse((output / "selection.json").exists())
            self.assertEqual(4, len(calls))
            self.assertEqual("pull-legacy-postgres=false", (root / "outputs").read_text().strip())


class GovernedCISelectionTests(unittest.TestCase):
    def setUp(self):
        from run_g6_current import CURRENT_API
        from tests.tools.fixtures.g6.successor_fixture import HostedFixture, POLICY, SELECTION

        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.fixture = HostedFixture(Path(temporary.name), CURRENT_API)
        self.policy, self.selector = POLICY, SELECTION
        self.options = ["--event", "workflow_dispatch", "--output", str(self.fixture.output),
                        "--successor-selection", self.selector]
        for manager in (patch.object(GATE, "ROOT", self.fixture.root), patch.dict(os.environ, self.fixture.env)):
            manager.start()
            self.addCleanup(manager.stop)

    def hosted_route(self, scope, event):
        from run_g6_current import CURRENT_API
        from tests.tools.fixtures.g6.successor_fixture import HostedFixture

        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        f = HostedFixture(Path(temporary.name), CURRENT_API, selection_edit=lambda data: data.update(
            schema="hexalith.projects.g6-successor-selection.v2", executionScope=scope, executionEvent=event))
        f.external["executionScope"] = scope
        f.env.update(GITHUB_EVENT_NAME=event, GITHUB_JOB="release" if scope == "release" else "g6-current",
                     GITHUB_WORKFLOW_REF=f"Hexalith/Hexalith.Projects/.github/workflows/{scope}.yml@refs/heads/main")
        f.reencode()
        return f

    def test_automatic_ci_and_release_seal_separate_inputs(self):
        for scope, event in (("ci", "push"), ("ci", "schedule"), ("release", "workflow_dispatch")):
            with self.subTest(scope=scope, event=event):
                f = self.hosted_route(scope, event)
                admission = f.admit(scope=scope, event=event)
                self.assertEqual(scope, admission.binding()["executionScope"])
                prefix = "g6-release" if scope == "release" else "g6-current"
                self.assertEqual(f"{prefix}-{f.head}-42-1", admission.hosted["artifactName"])
                args = ["--event", event, "--execution-scope", scope, "--output", str(f.output),
                        "--policy", self.policy, "--successor-selection", self.selector]
                with patch.object(GATE, "ROOT", f.root), patch.dict(os.environ, f.env):
                    for phase in ("prepare", "catalog"):
                        self.assertEqual(0, GATE.main([*args, "--phase", phase]))
                    GATE.successor.bind_preparation(f.root, f.output, admission)
                    if scope == "release":
                        real_run = subprocess.run

                        def audit(command, **kwargs):
                            if command[0] == "git":
                                return real_run(command, **kwargs)
                            self.assertIn("audit", command)
                            f.write("current-audit.json", f.audit)
                            return subprocess.CompletedProcess(command, 0)

                        with patch.object(GATE.subprocess, "run", side_effect=audit):
                            self.assertEqual(0, GATE.main([*args, "--phase", "audit"]))
                            f.audit.update(tupleApproved=False, issues=["dependency mismatch"])
                            self.assertEqual(1, GATE.main([*args, "--phase", "audit"]))
                        self.assertEqual(1, GATE.main(args), "release must use the dedicated runner")

    def test_manual_approval_cannot_authorize_push_and_push_cannot_authorize_schedule(self):
        for f, event in ((self.fixture, "push"), (self.hosted_route("ci", "push"), "schedule")):
            f.env["GITHUB_EVENT_NAME"] = event
            with self.subTest(event=event), self.assertRaises(GATE.successor.AdmissionError):
                f.admit(event=event)

    def test_release_refuses_ci_approval_or_wrong_host(self):
        f = self.hosted_route("release", "workflow_dispatch")
        for field, value in (("GITHUB_JOB", "g6-current"), ("GITHUB_EVENT_NAME", "push"),
                             ("GITHUB_REF_PROTECTED", "false"),
                             ("GITHUB_WORKFLOW_REF", self.fixture.env["GITHUB_WORKFLOW_REF"])):
            with self.subTest(field=field), patch.dict(f.env, {field: value}), self.assertRaises(GATE.successor.AdmissionError):
                f.admit(scope="release")
        f.external["executionScope"] = "ci"
        f.reencode()
        with self.assertRaisesRegex(GATE.successor.AdmissionError, "does not grant"):
            f.admit(scope="release")

    def test_release_validation_requires_fresh_release_evidence(self):
        import run_g6_current as runner

        f = self.hosted_route("release", "workflow_dispatch")
        admission = f.admit(scope="release")
        f.write("result.json", {"synthetic": True})
        with patch.object(runner, "ROOT", f.root), patch.object(runner.CURRENT_API, "validate") as pinned, \
             patch.object(runner, "support_selectors", return_value=[]), patch.object(runner.successor, "validate_retained") as retained:
            runner.validate_successor(f.output, admission)
        pinned.assert_called_once_with(f.root, admission.policy_path, f.output / "result.json", release=True)
        retained.assert_called_once()

    def test_prepare_restore_catalog_audit_run_and_validate_share_one_policy(self):
        f = self.fixture
        job_outputs = f.output / "step-outputs"
        with patch.dict(os.environ, {"GITHUB_OUTPUT": str(job_outputs)}):
            self.assertEqual(0, GATE.main([*self.options, "--phase", "prepare"]))
        outputs = dict(line.split("=", 1) for line in job_outputs.read_text().splitlines())
        self.assertEqual({"policy": self.policy, "mode": "governed", "required": "true"}, outputs)
        policy = json.loads((f.root / outputs["policy"]).read_bytes())
        self.assertEqual(f.policy["resolvedProjects"], policy["resolvedProjects"])
        self.assertEqual(0, GATE.main([*self.options, "--phase", "catalog", "--policy", outputs["policy"]]))
        calls = []
        real_run = subprocess.run

        def invoke(command, **kwargs):
            if command[0] == "git":
                return real_run(command, **kwargs)
            calls.append(command)
            if "audit" in command:
                Path(command[command.index("--out") + 1]).write_text(json.dumps(f.audit))
            return subprocess.CompletedProcess(command, 0)

        with patch.object(GATE.subprocess, "run", side_effect=invoke), \
             patch.object(GATE, "selection", side_effect=AssertionError("governed cannot use change-based legacy path")):
            self.assertEqual(0, GATE.main([*self.options, "--policy", outputs["policy"], "--phase", "audit"]))
            self.assertEqual(1, len(calls), "pre-resource audit must not run or validate live evidence")
            self.assertEqual(0, GATE.main([*self.options, "--policy", outputs["policy"]]))
        self.assertEqual(4, len(calls))
        self.assertTrue(all(c[c.index("--policy") + 1] == str(f.root / self.policy) for c in calls))
        self.assertIn("audit", calls[0])
        self.assertIn("audit", calls[1])
        self.assertIn(self.selector, calls[2])
        self.assertNotIn("--validate-only", calls[2])
        self.assertIn(self.selector, calls[3])
        self.assertIn("--validate-only", calls[3])
        record = json.loads((f.output / "selection.json").read_bytes())
        self.assertEqual("required", record["status"])
        self.assertEqual(f.head, record["successor"]["source"]["rootSha"])

    def test_no_default_invalid_and_omitted_1193_inputs_are_refusals(self):
        for args in (
            self.options[:-2],
            [*self.options[:-1], "../../../untracked.json"],
            ["--event", "push", "--output", str(self.fixture.output), "--policy", self.policy],
            [*self.options, "--policy", GATE.POLICY.as_posix()],
        ):
            with self.subTest(args=args), patch.object(GATE, "builds_execution_pins", side_effect=AssertionError("invalid input audited")):
                self.assertEqual(1, GATE.main([*args, "--phase", "prepare"]))

    def test_non_green_builds_graph_refuses_before_live_runner_or_not_required(self):
        f = self.fixture
        self.assertEqual(0, GATE.main([*self.options, "--phase", "prepare"]))
        self.assertEqual(0, GATE.main([*self.options, "--phase", "catalog"]))
        f.audit.update(tupleApproved=False, issues=[
            "direct controlled package differs from effective tuple: Aspire.Hosting.Docker 17.0.0 != 17.0.1"])
        calls = []
        real_run = subprocess.run

        def invoke(command, **kwargs):
            if command[0] == "git":
                return real_run(command, **kwargs)
            self.assertIn("audit", command)
            calls.append(command)
            Path(command[command.index("--out") + 1]).write_text(json.dumps(f.audit))
            return subprocess.CompletedProcess(command, 0)

        with patch.object(GATE.subprocess, "run", side_effect=invoke):
            self.assertEqual(1, GATE.main(self.options))
        self.assertEqual(1, len(calls))
        self.assertFalse((f.output / "selection.json").exists())


if __name__ == "__main__":
    unittest.main()
