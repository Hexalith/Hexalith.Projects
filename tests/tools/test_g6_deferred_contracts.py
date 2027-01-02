"""Keep five superseded G-6 obligations covered by the real v2 contracts."""

from __future__ import annotations

import copy
import hashlib
import importlib.util
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from contextlib import contextmanager
from pathlib import Path
from unittest.mock import patch


ROOT = Path(__file__).resolve().parents[2]
TOOLS = ROOT / "references/Hexalith.Builds/Tools"
SPEC = importlib.util.spec_from_file_location("g6_deferred_fixture", Path(__file__).with_name("fixtures") / "g6/historical_v2_fixture.py")
assert SPEC is not None and SPEC.loader is not None
FIXTURE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(FIXTURE)
CURRENT = FIXTURE.CURRENT
API = FIXTURE.API

# Test-owned expectations must not shrink when the validator's classifications do.
BOUND_ARTIFACTS = (
    "limitations", "source-state", "apphost-outcomes", "resolved-packages", "consumer-audit", "cleanup",
)
LEGACY_COMMANDS = (
    "managed restart smoke credential preflight",
    "broad package-exception inventory outside G-6 affected set",
)
RESTART = "real PostgreSQL two-sidecar stop/restart qualifier"
PACKAGE_VERSIONS = {
    "Dapr.Actors": "1.18.10",
    "Dapr.Actors.AspNetCore": "1.18.10",
    "Dapr.AspNetCore": "1.18.10",
    "Aspire.Hosting": "13.6.0",
    "Aspire.Hosting.AppHost": "13.6.0",
    "Hexalith.EventStore.Contracts": "3.110.0",
    "Hexalith.EventStore.Client": "3.110.0",
}


# Keep this independent from the historical validator's CATALOG_TUPLE_FIELDS.
HISTORICAL_CATALOG = {
    "CommunityToolkit.Aspire.Hosting.Dapr": "communityToolkitAspireDapr",
    "Dapr.Client": "daprDotnetPackages",
    "Dapr.Workflow": "daprDotnetPackages",
    "Microsoft.FluentUI.AspNetCore.Components": "fluentUi",
    "NSubstitute": "nSubstitute",
    "Fluxor": "fluxor",
}


@contextmanager
def restored_files(workspace: Path, packet_path: Path, packet: dict):
    """Restore exact fixture bytes even when a subtest fails unexpectedly."""
    paths = {packet_path, *(workspace / item["path"] for item in packet["artifacts"])}
    originals = {path: path.read_bytes() for path in paths}
    try:
        yield
    finally:
        for path, data in originals.items():
            path.write_bytes(data)


def edit_artifact(workspace: Path, packet: dict, kind: str, edit) -> None:
    binding = next(item for item in packet["artifacts"] if item["kind"] == kind)
    path = workspace / binding["path"]
    document = API.read_json(path)
    edit(document)
    FIXTURE.write(path, document)
    binding["sha256"] = API.sha256(path)


def _nearest_build_props_digest(path: Path) -> str:
    for directory in (path.parent, *path.parents[1:]):
        candidate = directory / "Directory.Build.props"
        if candidate.is_file():
            return hashlib.sha256(candidate.read_bytes()).hexdigest()
    return ""


@contextmanager
def memoized_catalog_evaluations():
    """Cache self-contained MSBuild evaluations by exact file bytes within a test class."""
    catalog_module = CURRENT._catalog_module
    real_evaluate = catalog_module.evaluate_catalog
    real_conditioned = catalog_module.conditioned_catalog_project_names
    real_sdk = catalog_module.apphost_sdk_versions
    evaluate_cache: dict[tuple, tuple[dict[str, str], dict[str, str]]] = {}
    conditioned_cache: dict[tuple, set[str]] = {}
    sdk_cache: dict[tuple, set[str]] = {}

    def file_digest(path: Path) -> str | None:
        resolved = Path(path).resolve()
        try:
            raw = resolved.read_bytes()
        except OSError:
            return None
        if b"<Import" in raw:
            return None
        return hashlib.sha256(raw).hexdigest()

    def cached_evaluate(
        path: Path,
        configuration: str = "Debug",
        target_framework: str = "net11.0",
        consumer_project_name: str | None = None,
    ):
        digest = file_digest(path)
        if digest is None:
            return real_evaluate(path, configuration, target_framework, consumer_project_name)
        key = (digest, configuration, target_framework, consumer_project_name)
        if key not in evaluate_cache:
            evaluate_cache[key] = real_evaluate(path, configuration, target_framework, consumer_project_name)
        props, versions = evaluate_cache[key]
        return dict(props), dict(versions)

    def cached_conditioned(path: Path):
        digest = file_digest(path)
        if digest is None:
            return real_conditioned(path)
        key = (digest,)
        if key not in conditioned_cache:
            conditioned_cache[key] = set(real_conditioned(path))
        return set(conditioned_cache[key])

    def cached_sdk(path: Path, properties: dict[str, str] | None = None):
        resolved = Path(path).resolve()
        digest = file_digest(resolved)
        if digest is None:
            return real_sdk(path, properties)
        sdk_default = (properties or {}).get("HexalithAspireAppHostSdkVersion")
        key = (digest, _nearest_build_props_digest(resolved), sdk_default)
        if key not in sdk_cache:
            sdk_cache[key] = set(real_sdk(path, properties))
        return set(sdk_cache[key])

    with patch.object(catalog_module, "evaluate_catalog", side_effect=cached_evaluate), \
         patch.object(catalog_module, "conditioned_catalog_project_names", side_effect=cached_conditioned), \
         patch.object(catalog_module, "apphost_sdk_versions", side_effect=cached_sdk):
        yield


class DeferredG6ContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        manager = memoized_catalog_evaluations()
        manager.__enter__()
        cls.addClassCleanup(manager.__exit__, None, None, None)
    def test_retained_fixture_writes_named_decisions_as_utf8_under_ascii_locale(self) -> None:
        helpers = Path(__file__).with_name("fixtures") / "g6"
        environment = dict(os.environ, LC_ALL="C", PYTHONUTF8="0", PYTHONCOERCECLOCALE="0")
        for filename, writer in (("historical_v1_fixture.py", "write_json"), ("historical_v2_fixture.py", "write")):
            with self.subTest(helper=filename), tempfile.TemporaryDirectory() as temporary:
                destination = Path(temporary) / "decision.json"
                code = ("import runpy,sys; from pathlib import Path; "
                        "helpers=runpy.run_path(sys.argv[1]); "
                        "helpers[sys.argv[2]](Path(sys.argv[3]), {'approvedBy': chr(233)})")
                result = subprocess.run([sys.executable, "-c", code, str(helpers / filename), writer, str(destination)],
                                        env=environment, capture_output=True)
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertEqual({"approvedBy": chr(233)}, json.loads(destination.read_text(encoding="utf-8")))

    def test_retained_source_controls_ignore_inherited_git_configuration_and_routing(self) -> None:
        environment = {"GIT_CONFIG_COUNT": "2", "GIT_CONFIG_KEY_0": "commit.gpgsign", "GIT_CONFIG_VALUE_0": "true",
                       "GIT_CONFIG_KEY_1": "gpg.program", "GIT_CONFIG_VALUE_1": "/nonexistent/fixture-signing-tool"}
        with tempfile.TemporaryDirectory() as temporary:
            unrelated = Path(temporary)
            FIXTURE.fixture_git(unrelated, "init", "-q")
            environment.update(GIT_DIR=str(unrelated / ".git"), GIT_WORK_TREE=str(unrelated),
                               GIT_INDEX_FILE=str(unrelated / "foreign-index"))
            before = {str(path.relative_to(unrelated)): path.read_bytes() for path in unrelated.rglob("*") if path.is_file()}
            with patch.dict(os.environ, environment):
                self.assertEqual(5, FIXTURE.run_source_controls())
            after = {str(path.relative_to(unrelated)): path.read_bytes() for path in unrelated.rglob("*") if path.is_file()}
            self.assertEqual(before, after)

    def test_historical_catalog_rejects_drift_in_every_independent_coordinate(self) -> None:
        specification = importlib.util.spec_from_file_location(
            "historical_catalog_fixture", Path(__file__).with_name("fixtures") / "g6/historical_v1_fixture.py")
        assert specification is not None and specification.loader is not None
        fixture = importlib.util.module_from_spec(specification)
        specification.loader.exec_module(fixture)
        fixture.assert_historical_baseline_bytes()
        validator = fixture.VALIDATOR
        for source in fixture.BASELINES:
            with self.subTest(baseline=source.name), tempfile.TemporaryDirectory() as temporary:
                workspace = Path(temporary)
                baseline = validator.read_json(source)
                self.assertEqual("hexalith.runtime-toolchain-baseline.v1", baseline["schema"])
                baseline_path = workspace / "baseline.json"
                fixture.write_json(baseline_path, baseline)
                versions = baseline["tuple"]
                for relative in baseline["pinAudit"]["globalJson"]:
                    fixture.write_json(workspace / relative, {"sdk": {"version": versions["dotnetSdk"]}})
                for item in baseline["pinAudit"]["appHostProjects"]:
                    fixture.write_text(workspace / item["path"],
                                       f'<Project Sdk="Aspire.AppHost.Sdk/{item["version"]}" />')
                pins = baseline["pinAudit"]["literalPins"]
                fixture.write_literal_pins(workspace, pins, fixture.fixture_pin_contexts(pins, versions))
                catalog = workspace / "references/Hexalith.Builds/Props/Directory.Packages.props"
                packages = {package: versions[field] for package, field in HISTORICAL_CATALOG.items()}

                def write_catalog(values):
                    fixture.write_text(catalog, "<Project><ItemGroup>" + "".join(
                        f'<PackageVersion Include="{package}" Version="{version}" />'
                        for package, version in values.items()) + "</ItemGroup></Project>\n")

                write_catalog(packages)
                self.assertEqual(baseline, validator.validate_baseline(workspace, baseline_path))
                for package in packages:
                    with self.subTest(package=package):
                        write_catalog(dict(packages, **{package: "0.0.0-drift"}))
                        with self.assertRaisesRegex(validator.ValidationError,
                                                    "Central package pin drift: " + re.escape(package)):
                            validator.validate_baseline(workspace, baseline_path)
                        write_catalog(packages)
                        self.assertEqual(baseline, validator.validate_baseline(workspace, baseline_path))

    def test_packet_obligations_reach_real_candidate_and_accepted_validation(self) -> None:
        real_validate = CURRENT.validate_packet
        observed = set()

        def observe(api, workspace, packet_path, baseline_path, baseline, candidate):
            # Existing fixture negatives must still reach its own real rejection checks.
            result = real_validate(api, workspace, packet_path, baseline_path, baseline, candidate)
            if candidate in observed:
                return result
            observed.add(candidate)
            packet = API.read_json(packet_path)

            def check(label, mutate, expected=None):
                # Capture unexpected errors here so the outer fixture cannot count them
                # as successful existing negative controls.
                with self.subTest(mode="candidate" if candidate else "accepted", case=label):
                    with restored_files(workspace, packet_path, packet):
                        changed = copy.deepcopy(packet)
                        mutate(changed)
                        FIXTURE.write(packet_path, changed)
                        if expected is None:
                            real_validate(api, workspace, packet_path, baseline_path, baseline, candidate)
                        else:
                            with self.assertRaisesRegex(api.ValidationError, expected):
                                real_validate(api, workspace, packet_path, baseline_path, baseline, candidate)

            if candidate:
                self.check_candidate_obligations(workspace, check)
            else:
                self.check_named_decisions(check)
            return result

        with patch.object(CURRENT, "validate_packet", side_effect=observe):
            self.assertEqual(103, FIXTURE.run_controls())
        self.assertEqual({True, False}, observed, "both real positive fixture modes must run")

    def check_candidate_obligations(self, workspace, check) -> None:
        for kind in BOUND_ARTIFACTS:
            def stale_bytes(packet, kind=kind):
                binding = next(item for item in packet["artifacts"] if item["kind"] == kind)
                path = workspace / binding["path"]
                path.write_bytes(path.read_bytes() + b"\n")

            check(f"{kind}: changed bytes", stale_bytes, "Current artifact hash mismatch")
            check(f"{kind}: omitted binding", lambda packet, kind=kind: packet.update(
                artifacts=[item for item in packet["artifacts"] if item["kind"] != kind]),
                "Current artifact set is incomplete")

        def changed_pin_audit(packet):
            binding = next(item for item in packet["artifacts"] if item["kind"] == "baseline-governance")
            path = workspace / binding["path"]
            document = API.read_json(path)
            document["pinAudit"]["appHostProjects"][0]["version"] = "9.9.9"
            FIXTURE.write(path, document)

        check("baseline pin audit: changed bytes", changed_pin_audit, "Current baseline hash mismatch")

        for purpose in LEGACY_COMMANDS:
            def append_command(packet, exit_code=0, purpose=purpose):
                def append(document):
                    command = dict(document["commands"][0], purpose=purpose,
                                   command="python3 fixture_probe.py", exitCode=exit_code,
                                   outcome="passed" if exit_code == 0 else "failed")
                    document["commands"].append(command)
                edit_artifact(workspace, packet, "command-record", append)

            check(f"{purpose}: success is permitted", append_command)
            check(f"{purpose}: failure contradicts claimed success", lambda packet, append=append_command: append(packet, 1),
                  "Technical validity contradicts actual command outcomes")

            def consistent_failure(packet, append=append_command):
                append(packet, 1)
                packet["technicalValidity"] = False

            check(f"{purpose}: consistent failed result cannot qualify", consistent_failure,
                  "Current technical qualification failed")

        check("restart qualifier remains required", lambda packet: edit_artifact(
            workspace, packet, "command-record", lambda document: document.update(
                commands=[item for item in document["commands"] if item["purpose"] != RESTART])),
            "Required qualification command is missing")

        def failed_restart(packet):
            edit_artifact(workspace, packet, "command-record", lambda document: next(
                item for item in document["commands"] if item["purpose"] == RESTART).update(exitCode=1))
            edit_artifact(workspace, packet, "attempts", lambda document: document["attempts"][-1].update(exitCode=1))

        check("failed restart contradicts claimed success", failed_restart,
              "Technical validity contradicts actual command outcomes")

        def consistent_restart_failure(packet):
            failed_restart(packet)
            packet["technicalValidity"] = False

        check("consistent failed restart cannot qualify", consistent_restart_failure,
              "Current technical qualification failed")

    def check_named_decisions(self, check) -> None:
        cases = (
            ("bare accepted status", lambda packet: packet.update(acceptance=None), "Named acceptance"),
            ("unknown approver", lambda packet: packet["acceptance"].update(approvedBy="Unknown Owner"),
             "Named packet decision is unapproved"),
            ("wrong decision", lambda packet: packet["acceptance"].update(decision="reject"),
             "Named packet decision is unapproved"),
            ("decision before capture", lambda packet: packet["acceptance"].update(approvedAtUtc="2026-10-01T11:59:59Z"),
             "Named decision does not bind this reviewed packet"),
            ("wrong reviewed hash", lambda packet: packet["acceptance"].update(reviewedPacketSha256="0" * 64),
             "Named decision does not bind this reviewed packet"),
            ("accepted but unusable", lambda packet: packet.update(usableAsPrerequisite=False),
             "Accepted packet usability contradicts acceptance"),
            ("missing owner role", lambda packet: packet["approval"]["ownerRoles"].pop(), "Run approval mismatch"),
            ("unknown owner role", lambda packet: packet["approval"].update(ownerRoles=["Unknown Owner"]),
             "Run approval mismatch"),
        )
        for label, mutate, expected in cases:
            check(label, mutate, expected)

    def test_real_inventory_checks_each_test_owned_package_family(self) -> None:
        baseline = {
            "tuple": {"daprDotnetPackages": "1.18.10", "aspireSdk": "13.6.0"},
            "qualification": {"eventStorePackageVersion": "3.110.0"},
            "consumerInventory": {"roots": [".", "references/Hexalith.Builds"],
                                  "unqualifiedExclusions": [], "fileBasedAppHosts": []},
        }
        with tempfile.TemporaryDirectory(prefix="g6-deferred-packages-") as temporary:
            workspace = Path(temporary)
            builds = workspace / "references/Hexalith.Builds"
            catalog_relative = "references/Hexalith.Builds/Props/Directory.Packages.props"
            catalog = workspace / catalog_relative
            catalog.parent.mkdir(parents=True)
            (workspace / ".gitmodules").write_text(
                '[submodule "Builds"]\n path = references/Hexalith.Builds\n'
                ' url = https://example.invalid/Hexalith.Builds.git\n', encoding="utf-8")
            project = workspace / "Consumer.csproj"
            project.write_text('<Project><ItemGroup>' + ''.join(
                f'<PackageReference Include="{package}" />' for package in PACKAGE_VERSIONS)
                + '</ItemGroup></Project>', encoding="utf-8")
            subprocess.run(["git", "init", "--quiet", str(workspace)], check=True, capture_output=True)
            subprocess.run(["git", "-C", str(workspace), "add", "Consumer.csproj", ".gitmodules"],
                           check=True, capture_output=True)
            subprocess.run(["git", "init", "--quiet", str(builds)], check=True, capture_output=True)

            def write_catalog(versions, eventstore_version="3.110.0"):
                catalog.write_text('<Project><PropertyGroup><HexalithEventStoreVersion>'
                    + eventstore_version + '</HexalithEventStoreVersion></PropertyGroup><ItemGroup>'
                    + ''.join(f'<PackageVersion Include="{package}" Version="{version}" />'
                        for package, version in versions.items()) + '</ItemGroup></Project>', encoding="utf-8")

            catalog_versions = dict(PACKAGE_VERSIONS, **{"Dapr.Client": "1.18.10"})
            aliased_versions = {
                package: "$(HexalithEventStoreVersion)" if package.startswith("Hexalith.EventStore") else version
                for package, version in catalog_versions.items()
            }
            write_catalog(aliased_versions)
            subprocess.run(["git", "-C", str(builds), "add", "Props/Directory.Packages.props"],
                           check=True, capture_output=True)
            expected = [{"path": path, "pins": [
                {"package": package, "version": version, "qualified": True}
                for package, version in sorted(versions.items())]}
                for path, versions in (("Consumer.csproj", PACKAGE_VERSIONS), (catalog_relative, catalog_versions))]
            self.assertEqual(expected, CURRENT.inventory(API, workspace, baseline))
            for package in PACKAGE_VERSIONS:
                with self.subTest(package=package):
                    versions = dict(aliased_versions, **{package: "9.9.9"})
                    write_catalog(versions)
                    with self.assertRaisesRegex(API.ValidationError, "Consumer pin drift:.*" + package.replace(".", r"\.")):
                        CURRENT.inventory(API, workspace, baseline)
                    write_catalog(aliased_versions)
                    self.assertEqual(expected, CURRENT.inventory(API, workspace, baseline))
            with self.subTest(package="unconsumed catalog Dapr.Client"):
                write_catalog(dict(aliased_versions, **{"Dapr.Client": "9.9.9"}))
                with self.assertRaisesRegex(API.ValidationError,
                    r"Consumer pin drift: references/Hexalith\.Builds/Props/Directory\.Packages\.props::Dapr\.Client"):
                    CURRENT.inventory(API, workspace, baseline)
                write_catalog(aliased_versions)
                self.assertEqual(expected, CURRENT.inventory(API, workspace, baseline))
            with self.subTest(package="HexalithEventStoreVersion property"):
                write_catalog(aliased_versions, eventstore_version="9.9.9")
                with self.assertRaisesRegex(API.ValidationError, r"Consumer pin drift:.*Hexalith\.EventStore"):
                    CURRENT.inventory(API, workspace, baseline)
                write_catalog(aliased_versions)
                self.assertEqual(expected, CURRENT.inventory(API, workspace, baseline))


if __name__ == "__main__":
    unittest.main()
