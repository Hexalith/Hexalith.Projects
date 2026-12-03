"""The current runner must reject an impossible tuple before starting Docker."""

from __future__ import annotations

import hashlib
import importlib.util
import json
import sys
import tempfile
import types
import unittest
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / "tools/qualification/run_g6_current.py"
SPEC = importlib.util.spec_from_file_location("g6_current_runner", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
sys.path.insert(0, str(SCRIPT.parent))
RUNNER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(RUNNER)


class CurrentRunnerPreflightTests(unittest.TestCase):
    def test_runner_defaults_to_approved_story_71_successor_policy(self) -> None:
        expected = ROOT / "tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json"
        self.assertEqual(expected, RUNNER.POLICY)
        policy = json.loads(RUNNER.POLICY.read_text(encoding="utf-8"))
        self.assertEqual("approved", policy["approval"]["decision"])
        self.assertEqual("1.19.1", policy["tuple"]["daprCli"])
        self.assertEqual("1.19.2", policy["tuple"]["daprRuntime"])
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            output = Path(temporary) / "result"
            audit = {"issues": [], "effectiveTuple": policy["tuple"], "source": {"rootSha": "a" * 40, "gitlinks": []}}
            with patch.object(RUNNER, "audit", return_value=audit) as audited, \
                 patch.object(RUNNER, "p1r_source_issues", return_value=["G-6 Platform catalog gitlink differs from the fixed P1R revision"]), \
                 patch.object(RUNNER.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(RUNNER.historical, "Qualification", side_effect=AssertionError("Docker setup started")):
                self.assertEqual(1, RUNNER.main(["--output", str(output)]))
            self.assertEqual(expected.resolve(), audited.call_args.args[1])
            receipt = json.loads((output / "result.json").read_text(encoding="utf-8"))
            self.assertEqual("not verified", receipt["qualification"]["status"])
            self.assertIn("Platform catalog gitlink differs", receipt["qualification"]["limitations"][0])

    def test_story_71_pending_policy_refuses_live_run(self) -> None:
        policy = {"tuple": {"daprRuntime": "1.19.2"}, "approval": {"decision": "pending"}}
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            policy_path = root / "policy.json"
            policy_path.write_text(json.dumps(policy), encoding="utf-8")
            output = root / "result"
            audit = {"issues": [], "effectiveTuple": policy["tuple"]}
            with patch.object(RUNNER, "audit", return_value=audit), \
                 patch.object(RUNNER.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(RUNNER.historical, "Qualification", side_effect=AssertionError("Docker setup started")):
                self.assertEqual(1, RUNNER.main(["--policy", str(policy_path), "--output", str(output)]))
            receipt = json.loads((output / "result.json").read_text(encoding="utf-8"))
            self.assertEqual("not verified", receipt["qualification"]["status"])
            self.assertIn("requires named source-closure", receipt["qualification"]["limitations"][0])

    def test_story_71_requires_catalog_receipt_from_the_tested_platform_and_builds(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            catalog = root / "references/Hexalith.Builds" / RUNNER.CATALOG_PATH
            catalog.parent.mkdir(parents=True)
            catalog.write_bytes(b"fixture catalog\r\n")
            catalog_hash = hashlib.sha256(b"fixture catalog\n").hexdigest()
            policy = {"tuple": {"daprCli": "1.19.1", "daprRuntime": "1.19.2", "daprDotnetPackages": "1.19.1"},
                      "approval": {"decision": "approved"}}
            receipt = {"schema": "hexalith.g6-catalog-acquisition.v1", "status": "prepared",
                       "source_revision": "a" * 40, "platform_revision": "b" * 40, "builds_revision": "c" * 40,
                       "catalog_commit": "d" * 40, "catalog_sha256": catalog_hash,
                       "catalog_path": RUNNER.CATALOG_PATH, "origin": "https://github.com/Hexalith/Hexalith.Builds.git"}
            revisions = {"Hexalith.Platform": receipt["platform_revision"], "Hexalith.Builds": receipt["builds_revision"],
                         "Hexalith.EventStore": "e" * 40}
            audit = {"source": {"rootSha": receipt["source_revision"], "gitlinks": [
                {"path": "references/" + name, "sha": revision} for name, revision in revisions.items()
            ]}}
            acceptance = root / RUNNER.P1R_RECORD
            acceptance.parent.mkdir(parents=True)
            acceptance.write_text(json.dumps({"selected": {
                "dapr_cli_version": "1.19.1", "dapr_runtime_version": "1.19.2", "dapr_dotnet_packages_version": "1.19.1",
                "eventstore_revision": revisions["Hexalith.EventStore"], "builds_revision": receipt["catalog_commit"],
                "builds_catalog_sha256": catalog_hash,
            }}), encoding="utf-8")
            acquisition = root / RUNNER.CATALOG_RECEIPT
            acquisition.parent.mkdir(parents=True)
            with patch.object(RUNNER.subprocess, "check_output", return_value=receipt["catalog_commit"] + "\n") as git:
                self.assertIn("incomplete", RUNNER.p1r_source_issues(root, root, policy, audit)[0])
                acquisition.write_text(json.dumps(receipt), encoding="utf-8")
                self.assertEqual([], RUNNER.p1r_source_issues(root, root, policy, audit))
                catalog.write_bytes(b"different catalog\r\n")
                self.assertIn("execution catalog bytes differ", RUNNER.p1r_source_issues(root, root, policy, audit)[0])
                acquisition.write_text(json.dumps(receipt | {"platform_revision": "f" * 40}), encoding="utf-8")
                self.assertIn("acquisition differs", RUNNER.p1r_source_issues(root, root, policy, audit)[0])
                git.return_value = "f" * 40
                self.assertIn("Platform catalog gitlink differs", RUNNER.p1r_source_issues(root, root, policy, audit)[0])

    def test_story_71_execution_catalog_override_requires_exact_builds_revision_and_sha(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            catalog = root / "references/Hexalith.Builds" / RUNNER.CATALOG_PATH
            catalog.parent.mkdir(parents=True)
            catalog.write_bytes(b"execution catalog\r\n")
            exec_hash = hashlib.sha256(b"execution catalog\n").hexdigest()
            p1r_hash = hashlib.sha256(b"p1r catalog\n").hexdigest()
            policy = {"tuple": {"daprCli": "1.19.1", "daprRuntime": "1.19.2", "daprDotnetPackages": "1.19.1"},
                      "approval": {"decision": "approved"}}
            receipt = {"schema": "hexalith.g6-catalog-acquisition.v1", "status": "prepared",
                       "source_revision": "a" * 40, "platform_revision": "b" * 40, "builds_revision": "c" * 40,
                       "catalog_commit": "d" * 40, "catalog_sha256": p1r_hash,
                       "catalog_path": RUNNER.CATALOG_PATH, "origin": "https://github.com/Hexalith/Hexalith.Builds.git"}
            revisions = {"Hexalith.Platform": receipt["platform_revision"], "Hexalith.Builds": receipt["builds_revision"],
                         "Hexalith.EventStore": "e" * 40}
            audit = {"source": {"rootSha": receipt["source_revision"], "gitlinks": [
                {"path": "references/" + name, "sha": revision} for name, revision in revisions.items()
            ]}}
            acceptance = root / RUNNER.P1R_RECORD
            acceptance.parent.mkdir(parents=True)
            acceptance.write_text(json.dumps({"selected": {
                "dapr_cli_version": "1.19.1", "dapr_runtime_version": "1.19.2", "dapr_dotnet_packages_version": "1.19.1",
                "eventstore_revision": revisions["Hexalith.EventStore"], "builds_revision": receipt["catalog_commit"],
                "builds_catalog_sha256": p1r_hash,
            }}), encoding="utf-8")
            acquisition = root / RUNNER.CATALOG_RECEIPT
            acquisition.parent.mkdir(parents=True)
            acquisition.write_text(json.dumps(receipt), encoding="utf-8")
            override_path = root / RUNNER.EXECUTION_CATALOG_OVERRIDE
            override_path.parent.mkdir(parents=True)
            override = {
                "schema": "hexalith.g6-execution-catalog-override.v1",
                "builds_revision": receipt["builds_revision"],
                "builds_catalog_sha256": exec_hash,
                "base_p1r_builds_revision": receipt["catalog_commit"],
                "base_p1r_catalog_sha256": p1r_hash,
                "approved_by": "Jérôme Piquot",
            }
            override_path.write_text(json.dumps(override), encoding="utf-8")
            with patch.object(RUNNER.subprocess, "check_output", return_value=receipt["catalog_commit"] + "\n"):
                self.assertEqual([], RUNNER.p1r_source_issues(root, root, policy, audit))
                catalog.write_bytes(b"tampered catalog\r\n")
                self.assertIn("execution catalog bytes differ", RUNNER.p1r_source_issues(root, root, policy, audit)[0])
                catalog.write_bytes(b"execution catalog\r\n")
                override_path.write_text(json.dumps(override | {"builds_revision": "9" * 40}), encoding="utf-8")
                self.assertIn("override differs", RUNNER.p1r_source_issues(root, root, policy, audit)[0])
                override_path.write_text(json.dumps(override | {"base_p1r_catalog_sha256": "0" * 64}), encoding="utf-8")
                self.assertIn("override differs", RUNNER.p1r_source_issues(root, root, policy, audit)[0])

    def test_mismatched_tuple_retains_not_verified_without_starting_resources(self) -> None:
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            policy = root / "policy.json"
            policy.write_text(json.dumps({"tuple": {}, "approval": {"decision": "pending"}}), encoding="utf-8")
            result_dir = root / "result"
            audit = {"issues": ["controlled tuple changed: communityToolkitAspireDapr preview != beta"],
                     "source": {"rootSha": "a" * 40, "gitlinks": []}}
            with patch.object(RUNNER, "audit", return_value=audit), \
                 patch.object(RUNNER.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(RUNNER.historical, "Qualification", side_effect=AssertionError("Docker setup started")):
                result = RUNNER.main(["--policy", str(policy), "--output", str(result_dir)])
            self.assertEqual(1, result)
            receipt = json.loads((result_dir / "result.json").read_text(encoding="utf-8"))
            self.assertEqual("not verified", receipt["qualification"]["status"])
            self.assertEqual([], receipt["qualification"]["commands"])
            self.assertEqual("ci", receipt["qualification"]["environment"]["executionScope"])
            self.assertEqual("b" * 40, receipt["qualification"]["environment"]["buildsExecutionSha"])

    def test_failed_install_retains_normalized_build_controls_without_caller_secrets(self) -> None:
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            policy = root / "policy.json"
            policy.write_text(json.dumps({"tuple": {"daprCli": "1.18.0", "daprRuntime": "1.18.2"}, "approval": {"decision": "approved"}}))
            audit = {"issues": [], "tupleApproved": True, "source": {}, "materialInputs": {"fingerprint": "a" * 64}}
            output = root / "result"
            with patch.dict(RUNNER.os.environ, {"ci": "true", "idebuild": "true", "VSCODE_PID": "123", "CALLER_SECRET": "protected-marker"}), \
                 patch.object(RUNNER, "audit", return_value=audit), \
                 patch.object(RUNNER.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(RUNNER.tempfile, "mkdtemp", return_value=str(root / "scratch")), \
                 patch.object(RUNNER.historical, "shared_snapshot", return_value={}), \
                 patch.object(RUNNER.historical.Qualification, "cleanup", return_value={}), \
                 patch.object(RUNNER.historical, "install", side_effect=RuntimeError("install failed")) as install:
                self.assertEqual(1, RUNNER.main(["--policy", str(policy), "--output", str(output)]))
            environment = install.call_args.kwargs["environment"]
            self.assertEqual("true", environment["GITHUB_ACTIONS"])
            self.assertFalse(any(name.upper() in {"CI", "IDEBUILD"} or name.upper().startswith("VSCODE_") for name in environment))
            result_text = (output / "result.json").read_text()
            receipt = json.loads(result_text)
            self.assertEqual("failed", receipt["qualification"]["status"])
            self.assertTrue(all(value is False for value in receipt["qualification"]["cleanup"].values()))
            self.assertEqual("true", receipt["qualification"]["environment"]["buildControls"]["GITHUB_ACTIONS"])
            self.assertIsNone(receipt["qualification"]["environment"]["buildControls"]["CI"])
            self.assertNotIn("CALLER_SECRET", result_text)
            self.assertNotIn("protected-marker", result_text)

    def test_pending_selected_tuple_can_reach_live_runner_despite_consumer_pin_drift(self) -> None:
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            policy = root / "policy.json"
            tuple_values = {"communityToolkitAspireDapr": "preview"}
            policy.write_text(json.dumps({"tuple": tuple_values, "approval": {"decision": "pending"}}), encoding="utf-8")
            audit = {"effectiveTuple": tuple_values,
                     "issues": ["Platform file host pin differs from effective tuple: beta"]}
            with patch.object(RUNNER, "audit", return_value=audit), \
                 patch.object(RUNNER.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(RUNNER.tempfile, "mkdtemp", return_value=str(root / "scratch")), \
                 patch.object(RUNNER.historical, "Qualification", side_effect=RuntimeError("live setup reached")):
                with self.assertRaisesRegex(RuntimeError, "live setup reached"):
                    RUNNER.main(["--policy", str(policy), "--output", str(root / "result")])


class CurrentRunnerImageTests(unittest.TestCase):
    IMAGE = "daprio/dapr@sha256:1146cf75f6a900f098489f995bcb2145bf9b040f87ab70eb0de2db21000d01bb"

    def control_plane_launches(self, runner=RUNNER, version="1.18.2"):
        """Reach both real launch call sites without downloading tools or starting Docker."""
        (ROOT / ".g6-current-evidence").mkdir(exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT / ".g6-current-evidence") as temporary:
            root = Path(temporary)
            scratch = root / "scratch"
            (scratch / "runtime").mkdir(parents=True)
            (scratch / "runtime/daprd").touch()
            output = root / "output"
            if version == "1.19.2":
                acquisition = output / runner.CATALOG_RECEIPT
                acquisition.parent.mkdir(parents=True)
                acquisition.write_text("{}", encoding="utf-8")
            policy = root / "policy.json"
            policy.write_text(json.dumps({"tuple": {"daprCli": "1.18.0" if version == "1.18.2" else "1.19.1",
                                                    "daprRuntime": version},
                                          "approval": {"decision": "approved"}}))
            audit = {"issues": [], "tupleApproved": True, "source": {},
                     "materialInputs": {"fingerprint": "a" * 64}}
            with patch.object(runner, "audit", return_value=audit), \
                 patch.object(runner, "p1r_source_issues", return_value=[]), \
                 patch.object(runner.CURRENT_API, "builds_execution_sha", return_value="b" * 40), \
                 patch.object(runner.tempfile, "mkdtemp", return_value=str(scratch)), \
                 patch.object(runner.historical, "install"), \
                 patch.object(runner, "install_current_tools"), \
                 patch.object(runner.historical, "Qualification") as qualification:
                run = qualification.return_value
                run.env = {"PATH": "/controlled-tools"}
                run.commands = []
                run.run.return_value = 1
                run.sanitize.side_effect = str
                run.cleanup.return_value = {}
                run.build_controls.return_value = {}
                run.start_container.side_effect = [("placement-id", 15005), ("scheduler-id", 15006),
                                                   RuntimeError("controlled stop after control-plane launches")]
                self.assertEqual(1, runner.main(["--policy", str(policy), "--output", str(output)]))
                self.assertEqual(3, run.start_container.call_count)
                if version == "1.19.2":
                    self.assertEqual("redis@sha256:c35b83ce044bb6d148c484d36e059ad28e02d5714ba6731fb55b6421e2ed0ccf",
                                     run.start_container.call_args.args[1])
                calls = [call.args for call in run.start_container.call_args_list[:2]]
            self.assertEqual(["./placement", "./scheduler"], [call[2][0] for call in calls])
            self.assertEqual([50005, 50006], [call[3] for call in calls])
            self.assertTrue(calls[0][0].endswith("-placement"))
            self.assertTrue(calls[1][0].endswith("-scheduler"))
            return [call[1] for call in calls]

    def test_both_control_plane_launches_use_the_approved_manifest(self) -> None:
        self.assertEqual([self.IMAGE, self.IMAGE], self.control_plane_launches())

    def test_current_control_plane_launches_use_the_independently_measured_manifest(self) -> None:
        image = "daprio/dapr@sha256:19e777232b0e6e461d893a794d40e800447db75e657736e6341e80a5e4c84f3e"
        self.assertEqual([image, image], self.control_plane_launches(version="1.19.1"))

    def test_successor_control_plane_launches_use_the_runtime_1192_manifest(self) -> None:
        image = "daprio/dapr@sha256:bad0f85d4bcf62e76d995adca8dc460788f8bd60ec4b9dd4db0ccc77c935b928"
        self.assertEqual([image, image], self.control_plane_launches(version="1.19.2"))

    def test_successor_mutable_tag_substitution_is_detected_at_actual_launch_calls(self) -> None:
        image = "daprio/dapr@sha256:bad0f85d4bcf62e76d995adca8dc460788f8bd60ec4b9dd4db0ccc77c935b928"
        source = SCRIPT.read_text(encoding="utf-8")
        self.assertEqual(1, source.count(image))
        mutated = types.ModuleType("g6_successor_mutable_image_negative_control")
        exec(compile(source.replace(image, "daprio/dapr:1.19.2"), str(SCRIPT), "exec"), mutated.__dict__)
        images = self.control_plane_launches(mutated, version="1.19.2")
        self.assertEqual(["daprio/dapr:1.19.2"] * 2, images)
        self.assertNotEqual([image] * 2, images)

    def test_current_mutable_tag_substitution_is_detected_at_actual_launch_calls(self) -> None:
        image = "daprio/dapr@sha256:19e777232b0e6e461d893a794d40e800447db75e657736e6341e80a5e4c84f3e"
        source = SCRIPT.read_text(encoding="utf-8")
        self.assertEqual(1, source.count(image))
        mutated = types.ModuleType("g6_current_mutable_image_negative_control")
        exec(compile(source.replace(image, "daprio/dapr:1.19.1"), str(SCRIPT), "exec"), mutated.__dict__)
        images = self.control_plane_launches(mutated, version="1.19.1")
        self.assertEqual(["daprio/dapr:1.19.1"] * 2, images)
        self.assertNotEqual([image] * 2, images)

    def test_mutable_tag_substitution_is_detected_at_the_launch_call_sites(self) -> None:
        source = SCRIPT.read_text(encoding="utf-8")
        self.assertEqual(1, source.count(self.IMAGE))
        mutated = types.ModuleType("g6_mutable_image_negative_control")
        exec(compile(source.replace(self.IMAGE, "daprio/dapr:1.18.2"), str(SCRIPT), "exec"), mutated.__dict__)
        images = self.control_plane_launches(mutated)
        self.assertEqual(["daprio/dapr:1.18.2"] * 2, images)
        self.assertNotEqual([self.IMAGE] * 2, images)




class RetainedTestDocumentTests(unittest.TestCase):
    def test_capture_receipt_binds_only_documents_this_runner_can_produce(self) -> None:
        self.assertEqual(("observations.json", "test-results.json", "deterministic-support.json"), RUNNER.CAPTURE_FILES)

    def test_every_selected_support_method_must_be_observed_passing(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            ctrf = root / "support-ctrf.json"
            destination = root / "deterministic-support.json"
            selectors = ["Hexalith.EventStore.Server.Tests.One", "Hexalith.EventStore.Server.Tests.Two"]
            for label, tests, expected in (
                ("all observed", [{"name": selectors[0], "status": "passed"},
                                  {"name": selectors[1] + "(case: 1)", "status": "passed"}], []),
                ("selector unobserved", [{"name": selectors[0], "status": "passed"},
                                         {"name": selectors[0] + "(case: 2)", "status": "passed"}],
                 ["A deterministic support selector was not observed passing"]),
                ("unknown case", [{"name": selectors[0], "status": "passed"}, {"name": selectors[1], "status": "passed"},
                                  {"name": "Hexalith.EventStore.Server.Tests.Other", "status": "passed"}],
                 ["Deterministic support produced cases outside the selected methods"]),
            ):
                with self.subTest(label=label):
                    passed = sum(item["status"] == "passed" for item in tests)
                    RUNNER.historical.write(ctrf, {"results": {"summary": {"tests": len(tests), "passed": passed,
                                                                           "failed": 0, "skipped": 0}, "tests": tests}})
                    RUNNER.historical.retain_support_results(ctrf, destination, selectors)
                    self.assertEqual(expected, RUNNER.support_coverage_issues(destination))


if __name__ == "__main__":
    unittest.main()
