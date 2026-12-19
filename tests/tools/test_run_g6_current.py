"""The current runner must reject an impossible tuple before starting Docker."""

from __future__ import annotations

import hashlib
import importlib.util
import json
import os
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
    def test_removed_integration_workflow_uses_owned_support_selectors(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            eventstore = Path(temporary)
            oracle = (eventstore / "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Actors"
                      / "IdempotencyAdmissionOq8PostgresqlTests.cs")
            oracle.parent.mkdir(parents=True)
            expected = [f"Hexalith.EventStore.Server.Tests.Admission.Proof{i}" for i in range(21)]
            entries = ",\n".join(json.dumps(selector) for selector in expected)
            oracle.write_text(f"deterministicSupportOracles = new[] {{ {entries} }},", encoding="utf-8")

            self.assertEqual(expected, RUNNER.support_selectors(eventstore))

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


class GovernedRunnerTests(unittest.TestCase):
    def setUp(self):
        from tests.tools.fixtures.g6.successor_fixture import HostedFixture, SELECTION

        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.fixture = HostedFixture(Path(temporary.name), RUNNER.CURRENT_API)
        self.options = ["--successor-selection", SELECTION, "--output", str(self.fixture.output)]
        self.admission = self.fixture.admit()
        self.admission.write_inputs(self.fixture.output)
        RUNNER.successor.bind_preparation(self.fixture.root, self.fixture.output, self.admission, create=True)
        for manager in (patch.object(RUNNER, "ROOT", self.fixture.root), patch.dict(os.environ, self.fixture.env)):
            manager.start()
            self.addCleanup(manager.stop)

    def test_preflight_bad_receipts_refuse_before_archive_and_docker(self):
        s = RUNNER.successor
        for name in (s.P1R_RECEIPT, s.ADMISSION_RECEIPT, s.CATALOG_RECEIPT, s.PREPARATION_RECEIPT):
            with self.subTest(name=name):
                path = self.fixture.output / name
                original = path.read_bytes()
                for replacement in (None, b"{}"):
                    path.unlink()
                    if replacement is not None:
                        path.write_bytes(replacement)
                    try:
                        with patch.object(RUNNER, "audit") as audit, \
                             patch.object(RUNNER, "acquire_successor_manifest") as download, \
                             patch.object(RUNNER.historical, "Qualification") as resources:
                            self.assertEqual(1, RUNNER.main(self.options))
                        audit.assert_not_called()
                        download.assert_not_called()
                        resources.assert_not_called()
                    finally:
                        path.write_bytes(original)

    def test_audit_failure_refuses_before_tool_install_or_docker(self):
        f = self.fixture
        for audit in (f.audit | {"issues": ["Platform file host pin differs from effective tuple"], "tupleApproved": False},
                      f.audit | {"effectiveTuple": f.audit["effectiveTuple"] | {"aspireSdk": "17.0.0"}},
                      f.audit | {"policySha256": "0" * 64}):
            with self.subTest(audit=audit), patch.object(RUNNER, "audit", return_value=audit), \
                 patch.object(RUNNER, "acquire_successor_manifest") as download, \
                 patch.object(RUNNER.historical, "Qualification") as resources:
                self.assertEqual(1, RUNNER.main(self.options))
                download.assert_not_called()
                resources.assert_not_called()

    def write_platform_assets(self, scratch, extra=None):
        s = RUNNER.successor
        assets = scratch / "platform-artifacts/obj/apphost.cs/project.assets.json"
        assets.parent.mkdir(parents=True, exist_ok=True)
        libraries = {"Aspire.Hosting/17.0.1": {"type": "package"}, "Dapr.Client/1.19.1": {"type": "package"}}
        libraries.update(extra or {})
        assets.write_text(json.dumps({"project": {"restore": {"projectPath": str(self.fixture.root / (s.PLATFORM_HOST + ".csproj"))}},
                                      "libraries": libraries}))

    def test_unverified_archive_precedes_any_docker_use(self):
        f, s = self.fixture, RUNNER.successor

        def write_audit(path, _policy):
            path.write_text(json.dumps(f.audit))
            return f.audit

        with patch.object(RUNNER, "audit", side_effect=write_audit), \
             patch.object(RUNNER, "acquire_successor_manifest", return_value=(b"wrong", "f" * 40)), \
             patch.object(RUNNER.historical, "Qualification") as resources:
            self.assertEqual(1, RUNNER.main(self.options))
        resources.assert_not_called()

    def test_transitive_platform_drift_refuses_before_tool_install_or_image_pull(self):
        f, s = self.fixture, RUNNER.successor
        with tempfile.TemporaryDirectory() as temporary:
            scratch = Path(temporary)
            self.write_platform_assets(scratch, {"Dapr.Workflow/1.19.1": {"type": "package"}})

            def write_audit(path, _policy):
                path.write_text(json.dumps(f.audit))
                return f.audit

            with patch.object(RUNNER, "audit", side_effect=write_audit), \
                 patch.object(RUNNER, "acquire_successor_manifest", return_value=(b"fixture manifest", "f" * 40)), \
                 patch.object(s, "archive_receipt", return_value={"synthetic only": True}), \
                 patch.object(RUNNER.tempfile, "mkdtemp", return_value=temporary), \
                 patch.object(RUNNER, "install_successor_tools") as install, \
                 patch.object(RUNNER.historical, "Qualification") as qualification:
                run = qualification.return_value
                run.env, run.commands = {"PATH": "/tools"}, []
                run.sanitize.side_effect = str
                run.cleanup.return_value = {}
                run.build_controls.return_value = {}
                run.run.return_value = 0
                self.assertEqual(1, RUNNER.main(self.options))
            install.assert_not_called()
            self.assertEqual(["AppHost build Hexalith.Platform"], [call.args[0] for call in run.run.call_args_list])
            self.assertIn("-p:UseHexalithProjectReferences=false", run.run.call_args.args[1])
            run.start_container.assert_not_called()
            result = json.loads((f.output / "result.json").read_bytes())
            self.assertIn("unselected Dapr.Workflow activated", " ".join(result["qualification"]["limitations"]))

    def test_exact_input_reaches_archive_path_before_live_runtime(self):
        f, s = self.fixture, RUNNER.successor
        def write_audit(path, _policy):
            path.write_text(json.dumps(f.audit))
            return f.audit

        with patch.object(RUNNER, "audit", side_effect=write_audit) as audit, \
             patch.object(RUNNER, "acquire_successor_manifest", return_value=(b"fixture manifest", "f" * 40)), \
             patch.object(s, "archive_receipt", return_value={"synthetic only": True}), \
             patch.object(RUNNER, "install_successor_tools", side_effect=RuntimeError("controlled exit before any launch")) as install, \
             patch.object(RUNNER, "install_current_tools") as historical, \
             patch.object(RUNNER.historical, "Qualification") as qualification:
            run = qualification.return_value
            run.env, run.commands = {"PATH": "/tools"}, []
            run.sanitize.side_effect = str
            run.cleanup.return_value = {}
            run.build_controls.return_value = {}
            def build(purpose, arguments, _cwd):
                self.assertEqual("AppHost build Hexalith.Platform", purpose)
                self.write_platform_assets(Path(arguments[-1].split("=", 1)[1]).parent)
                return 0
            run.run.side_effect = build
            self.assertEqual(1, RUNNER.main(self.options))
        self.assertTrue(all(call.args[1] == self.admission.policy_path for call in audit.call_args_list))
        self.assertEqual((f.policy, {"PATH": "/tools"}, b"fixture manifest", f.selection["archives"]), install.call_args.args[1:])
        historical.assert_not_called()
        run.start_container.assert_not_called()
        run.cleanup.assert_called_once()

    def test_exact_hosted_inputs_route_both_owned_launches_to_verified_readonly_binaries(self):
        f, s = self.fixture, RUNNER.successor
        selected_base = f.selection["controlPlaneBase"]
        events = []

        def accept_archive(*_args):
            events.append("verified archive receipt")
            return {"synthetic only": True}

        def write_audit(path, _policy):
            path.write_text(json.dumps(f.audit))
            return f.audit

        def synthetic_install(scratch, *_args):
            for name, (_, _, _, folder) in s.SUCCESSOR_BINARIES.items():
                target = scratch / folder / name
                target.parent.mkdir(parents=True, exist_ok=True)
                target.write_bytes((name + "-exe").encode())
                target.chmod(0o555)

        def fake_command(purpose, args, *_cwd, **_kwargs):
            events.append(purpose)
            if purpose == "AppHost build Hexalith.Platform":
                self.write_platform_assets(Path(args[-1].split("=", 1)[1]).parent)
            if purpose == "observe exact tool versions":
                f.write(s.receipt_path(f.output, purpose).relative_to(f.output).as_posix(),
                        b"11.0.100\n17.0.1+abcd1234\n1.19.3\nCLI version: 1.19.1\nRuntime version: 1.19.3\n")
            if purpose == "inspect reviewed control-plane base":
                f.write(s.receipt_path(f.output, purpose).relative_to(f.output).as_posix(),
                        {"Id": "sha256:" + "b" * 64, "Os": "linux", "Architecture": "amd64",
                         "RepoDigests": [selected_base]})
            return 0

        with patch.object(RUNNER, "audit", side_effect=write_audit), \
             patch.object(RUNNER, "acquire_successor_manifest", return_value=(b"fixture manifest", "f" * 40)), \
             patch.object(s, "archive_receipt", side_effect=accept_archive), \
             patch.object(RUNNER, "install_successor_tools", side_effect=synthetic_install) as install, \
             patch.object(RUNNER, "observe_control_plane") as observe, \
             patch.object(RUNNER.historical, "Qualification") as qualification:
            run = qualification.return_value
            run.output = f.output
            run.env, run.commands = {"PATH": "/tools"}, []
            run.run.side_effect = fake_command
            run.sanitize.side_effect = str
            run.build_controls.return_value = {}
            run.cleanup.side_effect = lambda: (RUNNER.shutil.rmtree(install.call_args.args[0]) or {})
            run.start_container.side_effect = [("placement-id", 15005), ("scheduler-id", 15006),
                                               RuntimeError("controlled exit without launching Redis")]
            self.assertEqual(1, RUNNER.main(self.options))
        self.assertLess(events.index("verified archive receipt"), events.index("AppHost build Hexalith.Platform"))
        self.assertLess(events.index("AppHost build Hexalith.Platform"), events.index("pull pinned PostgreSQL fixture image"))
        self.assertLess(events.index("pull pinned PostgreSQL fixture image"), events.index("verify pinned PostgreSQL fixture image"))
        self.assertEqual(["placement", "scheduler"], [call.args[1] for call in observe.call_args_list])
        for (role, port), call in zip(s.CONTROL_PLANE_PORTS.items(), run.start_container.call_args_list):
            self.assertTrue(call.args[0].endswith("-" + role))
            self.assertEqual(selected_base, call.args[1])
            self.assertEqual(["--port", str(port)], call.args[2][:2])
            self.assertEqual(port, call.args[3])
            self.assertEqual(install.call_args.args[0] / "runtime" / role, call.kwargs["executable"])
        self.assertEqual(s.P1R_REDIS_IMAGE, run.start_container.call_args_list[2].args[1])

    def create_proof(self):
        f, s = self.fixture, RUNNER.successor
        from tests.tools.fixtures.g6.successor_fixture import raw

        manifest = {"schema": "hexalith.builds.dapr-toolchain-sha256.v1", "cli": {}, "runtime": {}}
        for binary, (kind, _, version, _) in s.SUCCESSOR_BINARIES.items():
            item = f.selection["archives"]["binaries"][binary]
            manifest[kind].setdefault(version, {})[item["archive"]] = item["archiveSha256"]
        manifest_bytes = raw(manifest)
        blob = hashlib.sha1(f"blob {len(manifest_bytes)}\0".encode() + manifest_bytes).hexdigest()
        import install_g6_current_tools as installer
        lock = patch.object(installer, "ARCHIVE_SHA256", s.sha(manifest_bytes))
        lock.start()
        self.addCleanup(lock.stop)
        acquired = s.archive_receipt(manifest_bytes, blob, self.admission)
        f.write(s.ARCHIVE_RECEIPT, acquired)
        f.write(s.ARCHIVE_MANIFEST, manifest_bytes)
        f.write("audit-before.json", f.audit)
        f.write("audit-after.json", f.audit)
        logs = []
        def log(purpose, data):
            path = s.receipt_path(f.output, purpose)
            data = raw(data) if isinstance(data, dict) else data.encode()
            f.write(path.relative_to(f.output).as_posix(), data)
            logs.append({"purpose": purpose, "path": path.relative_to(f.root).as_posix(), "sha256": s.sha(data)})
        image = f.selection["controlPlaneBase"]
        base_id = "sha256:" + "b" * 64
        log("inspect reviewed control-plane base", {"Id": base_id, "Os": "linux", "Architecture": "amd64", "RepoDigests": [image]})
        pins = f.policy["tuple"]
        log("observe exact tool versions", f"{pins['dotnetSdk']}\n{pins['aspireCli']}+abcdefff\n1.19.3\n"
                                         "CLI version: 1.19.1\nRuntime version: 1.19.3\n")
        log("hash verified Dapr executables", "\n".join(
            f"{item['executableSha256']}  [scratch]/{s.SUCCESSOR_BINARIES[binary][3]}/{binary}"
            for binary, item in f.selection["archives"]["binaries"].items()) + "\n")
        postgres_image_id = "sha256:" + "a" * 64
        log("verify pinned PostgreSQL fixture image", f'{postgres_image_id} ["{s.P1R_POSTGRES_IMAGE}"]')
        log("observe pinned Redis version", "Redis server v=7.4.0 sha=00000000:0")
        log("observe owned Redis PING", "PONG")
        owned = [{"role": "redis", "image": s.P1R_REDIS_IMAGE, "id": "e" * 64},
                 {"role": "postgresql", "image": s.P1R_POSTGRES_IMAGE, "id": "f" * 64}]
        for role, char, port in (("placement", "c", 15005), ("scheduler", "d", 15006)):
            name = "g6-oq8-" + "0" * 32 + "-" + role
            binder = {"Type": "bind", "Source": f"[scratch]/runtime/{role}", "Destination": f"/g6-verified-{role}", "RW": False}
            cmd = ["--port", "50005"] if role == "placement" else s.scheduler_arguments(port)
            log(f"inspect verified {role} launch", {"Id": char * 64, "Name": "/" + name, "Image": base_id,
                "Path": f"/g6-verified-{role}", "Args": cmd, "Mounts": [binder],
                "Ports": {f"{s.CONTROL_PLANE_PORTS[role]}/tcp": [{"HostIp": "127.0.0.1", "HostPort": str(port)}]}})
            log(f"observe verified {role} startup", f"Starting Dapr {role.capitalize()} Service -- version 1.19.3 -- commit fixture")
            owned.append({"role": role, "name": name, "image": image, "id": char * 64})
        namespace = "g6-oq8-" + "0" * 32
        sidecars = [{"node": node, "processId": i + 99, "daprNamespace": namespace,
                     "nameResolver": "sqlite", "privateDiscoveryRegistryObserved": True,
                     "discoveryRegistryIdentitySha256": "1" * 64, "discoveryConfigurationSha256": "2" * 64}
                    for i, node in enumerate(("sample", "eventstore-1", "eventstore-2", "eventstore-1"))]
        f.write("cleanup.json", {"ownedContainers": owned, "daprNamespace": namespace, "sidecarNamespaceObservations": sidecars})
        selectors = [f"Hexalith.EventStore.Server.Tests.Synthetic.Method{number}" for number in range(21)]
        cases = selectors + [name + "(case: 2)" for name in selectors[:12]]
        for name, names in zip(s.NATIVE_REPORTS, ([RUNNER.historical.QUALIFIER], cases)):
            f.write(f"native/{name}", {"results": {"summary": {"tests": len(names), "passed": len(names), "failed": 0, "skipped": 0},
                                                 "tests": [{"name": value, "status": "passed"} for value in names]}})
        for name in s.CAPTURES[1:]:
            f.write(f"capture/{name}", {"synthetic": True})
        deploy = f.root / s.EVENTSTORE / "deploy/dapr"
        observation = {"schemaVersion": 1, "captureKind": "debug-entry-binaries-test-seams-sidecar-postgresql",
                       "capturedOn": "2026-12-07",
                       "topology": {"eventStoreProcessCount": 2, "eventStoreSidecarCount": 2, "sampleProcessCount": 1,
                                    "sampleSidecarCount": 1, "independentProcessIdentities": True},
                       "profile": {"name": "oq8-postgresql-v1", "stateStoreType": "state.postgresql",
                                   "stateComponentSha256": s.sha((deploy / "statestore-postgresql.yaml").read_bytes()),
                                   "resiliencySha256": s.sha((deploy / "resiliency.yaml").read_bytes())},
                       "runtime": {"dotnet": "11.0.0", "dapr": "1.19.3", "postgresImage": s.P1R_POSTGRES_IMAGE,
                                   "postgresImageIdentity": postgres_image_id},
                       "executionConfiguration": {"environmentName": "Testing", "shadowCopiedBeforeLaunch": True,
                            "testOnlyHostingStartup": True, "shippedReleaseEntryAssemblies": False},
                       "artifacts": {}, "diagnostics": {}, "observations": {"writers_failover": {"durableFencePositive": True, "ownerStoppedAtTerminalBoundary": True,
                            "failoverReplayExact": True, "restartedNodeReplayExact": True, "canonicalExecutionIdentities": 1,
                            "sampleExecutions": 1, "nonExecuteAdditionalWork": 0}}}
        f.write("capture/observations.json", observation)
        f.write(s.FIXTURE_RECEIPT, {"schema": "hexalith.projects.g6-fixture-observations.v1", "binding": self.admission.binding(),
                                  "namespace": namespace, "observationsSha256": s.sha(raw(observation)),
                                  "qualifierSha256": s.sha((f.output / "native/qualifier-ctrf.json").read_bytes()),
                                  "postgresContainerId": "f" * 64, "captureDates": ["2026-12-07", "2026-12-07"]})
        with tempfile.TemporaryDirectory() as temporary:
            scratch = Path(temporary)
            self.write_platform_assets(scratch)
            s.retain_platform_graph(f.root, scratch, f.output, self.admission, RUNNER.CURRENT_API)
        f.write(s.RUNTIME_RECEIPT, s.runtime_observation(f.output, self.admission, s.sha(raw(acquired))))
        result = {"audit": f.audit, "qualification": {"environment": {"successor": self.admission.binding(),
            "governedReceiptSha256": s.receipt_hashes(f.output)}, "receipts": {"logs": logs}}}
        f.write("result.json", result)
        return result, selectors

    def test_validator_wraps_pinned_builds_and_checks_exact_successor_receipts(self):
        f, s = self.fixture, RUNNER.successor
        result, selectors = self.create_proof()
        with patch.object(RUNNER.CURRENT_API, "validate") as pinned, patch.object(RUNNER, "support_selectors", return_value=selectors):
            self.assertEqual(0, RUNNER.main([*self.options, "--validate-only"]))
            pinned.assert_called_once_with(f.root, self.admission.policy_path, f.output / "result.json", release=False)
        for name in (s.ARCHIVE_MANIFEST, s.ARCHIVE_RECEIPT, s.RUNTIME_RECEIPT, s.P1R_RECEIPT, "cleanup.json",
                     "native/qualifier-ctrf.json", "capture/observations.json"):
            with self.subTest(name=name):
                path = f.output / name
                original = path.read_bytes()
                path.write_bytes(original + b" ")
                try:
                    with self.assertRaises(s.AdmissionError):
                        s.validate_retained(f.root, f.output, self.admission, result, RUNNER.historical.QUALIFIER, selectors, RUNNER.CURRENT_API)
                finally:
                    path.write_bytes(original)
        (f.output / "native/support-ctrf.json").unlink()
        with self.assertRaisesRegex(s.AdmissionError, "support-ctrf"):
            s.validate_retained(f.root, f.output, self.admission, result, RUNNER.historical.QUALIFIER, selectors, RUNNER.CURRENT_API)

    def test_resealed_runtime_receipt_cannot_substitute_old_version_or_mount(self):
        f, s = self.fixture, RUNNER.successor
        result, selectors = self.create_proof()
        path = f.output / s.RUNTIME_RECEIPT
        runtime = json.loads(path.read_bytes())
        runtime["controlPlane"]["scheduler"]["observedVersion"] = "1.19.2"
        f.write(s.RUNTIME_RECEIPT, runtime)
        result["qualification"]["environment"]["governedReceiptSha256"] = s.receipt_hashes(f.output)
        with self.assertRaisesRegex(s.AdmissionError, "Runtime receipt differs"):
            s.validate_retained(f.root, f.output, self.admission, result, RUNNER.historical.QUALIFIER, selectors, RUNNER.CURRENT_API)
        launch_path = s.receipt_path(f.output, "inspect verified scheduler launch")
        launch = json.loads(launch_path.read_bytes())
        launch["Mounts"][0]["RW"] = True
        launch_path.write_text(json.dumps(launch))
        base = s.base_observation(f.output, f.selection["controlPlaneBase"])
        with self.assertRaisesRegex(s.AdmissionError, "read-only bind mount"):
            s.launch_observation(f.output, "scheduler", base)

    def test_resealed_stale_observations_and_duplicate_support_cases_are_refused(self):
        f, s = self.fixture, RUNNER.successor
        result, selectors = self.create_proof()
        observation_path = f.output / "capture/observations.json"
        fixture_path = f.output / s.FIXTURE_RECEIPT
        original_observation = observation_path.read_bytes()
        original_fixture = fixture_path.read_bytes()

        def validate():
            result["qualification"]["environment"]["governedReceiptSha256"] = s.receipt_hashes(f.output)
            s.validate_retained(f.root, f.output, self.admission, result, RUNNER.historical.QUALIFIER, selectors, RUNNER.CURRENT_API)

        for fragment, modify in (
            ("Stale fixture", lambda proof: proof.update(capturedOn="2026-12-06")),
            ("exact PostgreSQL image", lambda proof: proof["runtime"].update(postgresImageIdentity="sha256:" + "0" * 64)),
            ("exact PostgreSQL image", lambda proof: proof["runtime"].update(dapr="1.19.2")),
            ("exact independent topology", lambda proof: proof["topology"].update(eventStoreSidecarCount=1)),
            ("restarted-node replay", lambda proof: proof["observations"]["writers_failover"].update(restartedNodeReplayExact=False)),
        ):
            with self.subTest(fragment=fragment):
                proof = json.loads(original_observation)
                modify(proof)
                f.write("capture/observations.json", proof)
                updated = json.loads(original_fixture) | {"observationsSha256": s.sha(observation_path.read_bytes())}
                f.write(s.FIXTURE_RECEIPT, updated)
                with self.assertRaisesRegex(s.AdmissionError, fragment):
                    validate()

        observation_path.write_bytes(original_observation)
        fixture_path.write_bytes(original_fixture)
        report = json.loads((f.output / "native/support-ctrf.json").read_bytes())
        report["results"]["tests"][-1] = report["results"]["tests"][-2]
        f.write("native/support-ctrf.json", report)
        with self.assertRaisesRegex(s.AdmissionError, "33 distinct"):
            validate()

    def test_wrong_base_os_architecture_and_old_startup_are_rejected(self):
        f, s = self.fixture, RUNNER.successor
        self.create_proof()
        base_path = s.receipt_path(f.output, "inspect reviewed control-plane base")
        raw = base_path.read_bytes()
        base = json.loads(raw)
        base_path.write_text(json.dumps(base | {"Architecture": "arm64"}))
        with self.assertRaisesRegex(s.AdmissionError, "OS or architecture"):
            s.base_observation(f.output, f.selection["controlPlaneBase"])
        base_path.write_bytes(raw)
        base = s.base_observation(f.output, f.selection["controlPlaneBase"])
        startup = s.receipt_path(f.output, "observe verified placement startup")
        startup.write_text(startup.read_text().replace("1.19.3", "1.19.2"))
        with self.assertRaisesRegex(s.AdmissionError, "did not report"):
            s.launch_observation(f.output, "placement", base)

    def test_cleanup_accepts_full_oq8_matrix_sidecars_and_rejects_drift(self):
        f, s = self.fixture, RUNNER.successor
        result, selectors = self.create_proof()
        cleanup_path = f.output / "cleanup.json"
        base_cleanup = json.loads(cleanup_path.read_bytes())
        namespace = base_cleanup["daprNamespace"]

        def make_sidecars(nodes):
            return [{"node": node, "processId": i + 200, "daprNamespace": namespace,
                     "nameResolver": "sqlite", "privateDiscoveryRegistryObserved": True,
                     "discoveryRegistryIdentitySha256": "1" * 64, "discoveryConfigurationSha256": "2" * 64}
                    for i, node in enumerate(nodes)]

        def validate_cleanup(sidecars):
            f.write("cleanup.json", base_cleanup | {"sidecarNamespaceObservations": sidecars})
            result["qualification"]["environment"]["governedReceiptSha256"] = s.receipt_hashes(f.output)
            s.validate_retained(f.root, f.output, self.admission, result, RUNNER.historical.QUALIFIER, selectors, RUNNER.CURRENT_API)

        matrix_nodes = ("sample", "eventstore-1", "eventstore-2", "eventstore-1",
                        "eventstore-1", "eventstore-2", "sample",
                        "eventstore-1", "eventstore-2", "sample")
        validate_cleanup(make_sidecars(matrix_nodes))

        for label, bad_sidecars in (
            ("missing restart", make_sidecars(("sample", "eventstore-1", "eventstore-2"))),
            ("duplicate pid", make_sidecars(matrix_nodes[:-1]) + [make_sidecars(matrix_nodes)[-1] | {"processId": 200}]),
            ("unknown node", make_sidecars(matrix_nodes[:-1] + ("rogue",))),
            ("wrong namespace", make_sidecars(matrix_nodes[:-1]) + [make_sidecars(matrix_nodes)[-1] | {"daprNamespace": "default"}]),
            ("divergent registry", make_sidecars(matrix_nodes[:-1]) + [make_sidecars(matrix_nodes)[-1] | {"discoveryRegistryIdentitySha256": "9" * 64}]),
        ):
            with self.subTest(label=label), self.assertRaisesRegex(s.AdmissionError, "fresh sidecar identities"):
                validate_cleanup(bad_sidecars)


if __name__ == "__main__":
    unittest.main()
