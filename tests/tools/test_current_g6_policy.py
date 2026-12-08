"""The owning source-only authorization follows the real published producer catalog."""

from __future__ import annotations

import copy
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/qualification"))
from check_conversations_toolkit import CONVERSATIONS_APPHOST, TOOLKIT_PACKAGE, toolkit_issue

BUILDS = ROOT / "references/Hexalith.Builds"
PRODUCER = "b80f3e85fc803f71bf7b2809965db0aceafdc3c5"
RELATIVE = "tools/qualification/g6-current-policy-2026-11-23-toolkit-preview.json"
SUCCESSOR = "tools/qualification/g6-current-policy-2026-11-30-dapr-runtime-1192.json"
SUCCESSOR_1193 = "tools/qualification/g6-current-policy-2026-12-08-dapr-runtime-1193.json"
SELECTION_1193 = "tools/qualification/selections/2026-12-08-dapr-runtime-1193.json"
P1R_RECORD = "_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json"
DAPR_ACTION = "references/Hexalith.Builds/Github/dapr-init/action.yml"
SPEC = importlib.util.spec_from_file_location("owning_g6_policy_contract", BUILDS / "Tools/g6_current.py")
assert SPEC is not None and SPEC.loader is not None
CURRENT = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(CURRENT)


class OwningCurrentPolicyTests(unittest.TestCase):
    def test_story_71_successor_keeps_scope_and_matches_fixed_p1r(self) -> None:
        legacy = CURRENT.policy_document(ROOT / RELATIVE)
        candidate = CURRENT.policy_document(ROOT / SUCCESSOR)
        p1r = json.loads((ROOT / P1R_RECORD).read_bytes())["selected"]
        catalog_revision = p1r["builds_revision"]
        catalog_bytes = subprocess.check_output(
            ["git", "-C", str(BUILDS), "show", f"{catalog_revision}:Props/Directory.Packages.props"])
        self.assertEqual(p1r["builds_catalog_sha256"], hashlib.sha256(catalog_bytes).hexdigest())
        catalog = ET.fromstring(catalog_bytes)
        self.assertEqual("1.19.2", p1r["dapr_runtime_version"])
        self.assertEqual(p1r["dapr_runtime_version"], catalog.findtext(".//HexalithDaprRuntimeVersion"))
        self.assertEqual("1.19.1", p1r["dapr_cli_version"])
        self.assertEqual(p1r["dapr_cli_version"], catalog.findtext(".//HexalithDaprCliVersion"))
        self.assertEqual("1.19.1", p1r["dapr_dotnet_packages_version"])
        packages = {item.attrib["Version"] for item in catalog.iter("PackageVersion")
                    if item.attrib.get("Include", "").startswith("Dapr.")}
        self.assertEqual({p1r["dapr_dotnet_packages_version"]}, packages)
        self.assertEqual(legacy["tuple"] | {"daprRuntime": p1r["dapr_runtime_version"]}, candidate["tuple"])
        self.assertEqual(legacy["resolvedProjects"], candidate["resolvedProjects"])
        self.assertEqual(legacy["materialPrefixes"], candidate["materialPrefixes"])
        self.assertLessEqual(set(legacy["materialFiles"]) | {P1R_RECORD, SUCCESSOR}, set(candidate["materialFiles"]))
        self.assertEqual(CURRENT.digest(candidate["tuple"]), candidate["approval"]["tupleSha256"])
        self.assertEqual("approved", candidate["approval"]["decision"])
        self.assertEqual("Jérôme Piquot", candidate["approval"]["approvedBy"])
        self.assertEqual("2026-12-01T08:40:35Z", candidate["approval"]["approvedAtUtc"])
        self.assertEqual("approved-prerelease-exception", candidate["exceptions"]["communityToolkitAspireDapr"])

    def test_exact_package_tuple_comes_from_the_unchanged_published_catalog(self) -> None:
        policy = CURRENT.policy_document(ROOT / RELATIVE)
        catalog = ET.fromstring(subprocess.check_output(
            ["git", "-C", str(BUILDS), "show", PRODUCER + ":Props/Directory.Packages.props"]))
        selected = {item.get("Include"): item.get("Version") for item in catalog.iter("PackageVersion")}
        packages = ("Dapr.Client", "Dapr.AspNetCore", "Dapr.Actors.AspNetCore",
                    "Dapr.Actors.Generators", "Dapr.Actors", "Dapr.Workflow")
        for package in packages:
            with self.subTest(package=package):
                self.assertEqual("1.19.1", selected[package])
                self.assertEqual(selected[package], policy["tuple"]["daprDotnetPackages"])
        toolkit_version = catalog.findtext(".//HexalithAspireHostingDaprVersion")
        self.assertEqual(toolkit_version, policy["tuple"]["communityToolkitAspireDapr"])
        self.assertEqual("Current user authorization", policy["approval"]["approvedBy"])
        self.assertTrue(policy["exceptions"]["sourceModeOnly"])
        self.assertFalse(policy["reuseEnabled"])

    def test_old_producer_policies_remain_exact_and_behavior_scope_cannot_shrink(self) -> None:
        for path, expected in (
            ("Tools/g6-current-policy-2026-10-20.json", "580c381e62996e2e59e1b670604396e17fa0f2627cff26695c17288aff8127cf"),
            ("Tools/g6-current-policy-2026-11-12.json", "8f56f843f5476d7e3a6a003b5839836218a6dee7e55593716e476910163c67cc"),
            ("Tools/g6-current-policy.json", "b322645318505aecbed54c14675c0d0117c4ec268c4c62547812414664ce7aa7"),
        ):
            original = subprocess.check_output(["git", "-C", str(BUILDS), "show", PRODUCER + ":" + path])
            self.assertEqual(expected, hashlib.sha256(original).hexdigest())
            self.assertEqual(original, (BUILDS / path).read_bytes())
        original = json.loads((BUILDS / "Tools/g6-current-policy-2026-11-12.json").read_text())
        policy = CURRENT.policy_document(ROOT / RELATIVE)
        self.assertEqual(original["resolvedProjects"], policy["resolvedProjects"])
        self.assertEqual(original["materialPrefixes"], policy["materialPrefixes"])
        self.assertEqual(original["materialFiles"] + ["tools/qualification/g6-current-policy-2026-11-12-dapr-net1191.json", RELATIVE, DAPR_ACTION, "module/hexalith.module-manifest.v2.json"], policy["materialFiles"])
        self.assertEqual(21, CURRENT.SUPPORT_SELECTORS)
        self.assertEqual(33, CURRENT.SUPPORT_CASES)
        expected = copy.deepcopy(original["tuple"])
        expected["aspireSdk"] = "17.0.0"
        expected["aspireCli"] = "17.0.0"
        expected["communityToolkitAspireDapr"] = "17.0.0-preview.1.261120-0454"
        expected["daprDotnetPackages"] = "1.19.1"
        expected["fluentUi"] = "5.1.0"
        self.assertEqual(expected, policy["tuple"])

    def test_conversations_apphost_restore_uses_catalog_toolkit_version(self) -> None:
        project = CONVERSATIONS_APPHOST
        toolkit = TOOLKIT_PACKAGE
        policy = CURRENT.policy_document(ROOT / RELATIVE)
        self.assertIn(project, policy["resolvedProjects"])
        version = policy["tuple"]["communityToolkitAspireDapr"]

        with tempfile.TemporaryDirectory() as directory:
            workspace = Path(directory)
            assets = (workspace / project).parent / "obj/project.assets.json"
            assets.parent.mkdir(parents=True)
            for resolved, accepted in ((version, True), ("13.6.0-beta.910", False)):
                with self.subTest(resolved=resolved):
                    assets.write_text(json.dumps({"libraries": {f"{toolkit}/{resolved}": {"type": "package"}}}))
                    graph, issues = CURRENT.resolved_graph(workspace, {"resolvedProjects": [project]}, policy["tuple"])
                    self.assertEqual([{"path": project, "packages": [{"id": toolkit, "version": resolved}]}], graph)
                    expected = [] if accepted else [
                        f"resolved package differs from effective communityToolkitAspireDapr: {project}::{toolkit} {resolved}"
                    ]
                    self.assertEqual(expected, issues)
                    audit = {"resolvedPackages": graph, "effectiveTuple": policy["tuple"]}
                    self.assertEqual(accepted, toolkit_issue(audit) is None)

            missing_toolkit = {"resolvedPackages": [{"path": project, "packages": []}],
                               "effectiveTuple": policy["tuple"]}
            self.assertIn("must restore", toolkit_issue(missing_toolkit))

    def test_dapr_action_defaults_are_material_to_current_qualification(self) -> None:
        policy = CURRENT.policy_document(ROOT / RELATIVE)
        self.assertIn(DAPR_ACTION, policy["materialFiles"])
        with tempfile.TemporaryDirectory() as directory:
            workspace = Path(directory)
            builds = workspace / "references/Hexalith.Builds"
            builds.mkdir(parents=True)
            for repository in (workspace, builds):
                subprocess.run(["git", "init", "-q", str(repository)], check=True, capture_output=True)
            (workspace / ".gitmodules").write_text('[submodule "Builds"]\n    path = references/Hexalith.Builds\n')
            action = workspace / DAPR_ACTION
            action.parent.mkdir(parents=True)
            action.write_bytes((ROOT / DAPR_ACTION).read_bytes())
            fixture = {"materialFiles": [DAPR_ACTION], "materialPrefixes": []}
            before = CURRENT.tracked_material(workspace, fixture)
            self.assertEqual(1, before["fileCount"])
            with action.open("ab") as stream:
                stream.write(b"\n# changed Dapr setup action\n")
            self.assertNotEqual(before["fingerprint"], CURRENT.tracked_material(workspace, fixture)["fingerprint"])
            action.unlink()
            with self.assertRaisesRegex(CURRENT.G6Error, "required material files are missing"):
                CURRENT.tracked_material(workspace, fixture)

    def test_changed_tuple_without_exact_new_authorization_is_refused(self) -> None:
        policy = CURRENT.policy_document(ROOT / RELATIVE)
        self.assertEqual(CURRENT.digest(policy["tuple"]), policy["approval"]["tupleSha256"])
        changed = copy.deepcopy(policy["tuple"])
        changed["daprDotnetPackages"] = "1.19.0"
        self.assertNotEqual(CURRENT.digest(changed), policy["approval"]["tupleSha256"])
        policy["tuple"] = changed
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "changed-policy.json"
            path.write_text(json.dumps(policy))
            with self.assertRaisesRegex(CURRENT.G6Error, "approval is not bound"):
                CURRENT.policy_document(path)
        self.assertIn("no Builds signature", policy["approval"]["reference"])
        self.assertIn("native/image acceptance", policy["approval"]["reference"])

    def test_tracked_1193_successor_policy_and_selection_bind_verified_inputs(self) -> None:
        import g6_successor as s
        import install_g6_current_tools as installer

        self.assertTrue(s.matches(s.POLICY_PATH, SUCCESSOR_1193))
        self.assertNotEqual(s.HISTORICAL_POLICY, SUCCESSOR_1193)
        self.assertTrue(s.matches(s.SELECTION_PATH, SELECTION_1193))

        legacy = CURRENT.policy_document(ROOT / SUCCESSOR)
        policy = CURRENT.policy_document(ROOT / SUCCESSOR_1193)
        self.assertEqual(CURRENT.effective_tuple(ROOT), policy["tuple"])
        self.assertEqual("d2e6f837e2d35c410414033d758efe93d2df9a5afc2f9b2a6a6a94ba58b38a0f",
                         policy["approval"]["tupleSha256"])
        self.assertEqual(CURRENT.digest(policy["tuple"]), policy["approval"]["tupleSha256"])
        s.named_approval(policy["approval"], "policy")
        self.assertEqual("approved", policy["approval"]["decision"])
        self.assertEqual("Jérôme Piquot", policy["approval"]["approvedBy"])
        self.assertEqual("2026-12-08T10:05:46Z", policy["approval"]["approvedAtUtc"])
        self.assertEqual("approved-prerelease-exception", policy["exceptions"]["communityToolkitAspireDapr"])
        self.assertNotEqual(legacy["approval"]["reference"], policy["approval"]["reference"])
        self.assertEqual(legacy["resolvedProjects"], policy["resolvedProjects"])
        self.assertEqual(legacy["materialPrefixes"], policy["materialPrefixes"])
        self.assertLessEqual(set(legacy["materialFiles"]) | {SUCCESSOR_1193, SELECTION_1193},
                             set(policy["materialFiles"]))

        raw_policy = s.file_bytes(ROOT, SUCCESSOR_1193)
        raw_selection = s.file_bytes(ROOT, SELECTION_1193)
        selection = s.json_object(raw_selection, "tracked successor selection")
        s.fields(selection, {"schema", "mode", "executionScope", "policy", "buildsExecutionSha",
                             "catalogs", "archives", "controlPlaneBase"}, "tracked successor selection")
        self.assertEqual("hexalith.projects.g6-successor-selection.v1", selection["schema"])
        self.assertEqual("governed", selection["mode"])
        self.assertEqual("ci", selection["executionScope"])
        self.assertEqual({"path": SUCCESSOR_1193, "sha256": s.sha(raw_policy)}, selection["policy"])
        self.assertEqual(CURRENT.builds_execution_sha(ROOT, "ci"), selection["buildsExecutionSha"])

        builds_head = subprocess.check_output(["git", "-C", str(BUILDS), "rev-parse", "HEAD"], text=True).strip()
        s.validate_catalog_selection(selection, {"rootGitlinks": {s.BUILDS: builds_head}})
        projects_catalog, _ = s.git_blob(BUILDS, builds_head, s.CATALOG_PATH)
        self.assertEqual(s.sha(projects_catalog), selection["catalogs"]["projects"]["sha256"])
        expected_platform_commit = "21de2beb1fc2980813f5781ac5d3a0e530300ba3"
        expected_platform_catalog = {
            "commit": "b8ef4c255318e08d0d18515541ce93885983cb74",
            "sha256": "4448f2fdf4c5eb926f526749ee21d47269a721d04dadebdcf261579e65750379",
        }
        self.assertEqual(expected_platform_catalog, selection["catalogs"]["platform"])
        self.assertEqual(4, len({
            selection["catalogs"]["projects"]["commit"],
            selection["catalogs"]["platform"]["commit"],
            selection["buildsExecutionSha"],
            selection["archives"]["authority"]["commit"],
        }))
        platform_root = ROOT / s.PLATFORM
        if (platform_root / ".git").exists():
            platform_head = subprocess.check_output(
                ["git", "-C", str(platform_root), "rev-parse", "HEAD"], text=True).strip()
            self.assertEqual(expected_platform_commit, platform_head)
            self.assertEqual(["160000", "commit", expected_platform_catalog["commit"]],
                             s.tree_entry(platform_root, platform_head, s.BUILDS))
            has_platform_catalog = subprocess.run(
                ["git", "-C", str(BUILDS), "cat-file", "-e",
                 expected_platform_catalog["commit"] + "^{commit}"],
                capture_output=True, check=False).returncode == 0
            if has_platform_catalog:
                platform_catalog, _ = s.git_blob(BUILDS, expected_platform_catalog["commit"], s.CATALOG_PATH)
                self.assertEqual(expected_platform_catalog["sha256"], s.sha(platform_catalog))
        else:
            self.assertEqual(["160000", "commit", expected_platform_commit],
                             s.tree_entry(ROOT, "HEAD", s.PLATFORM))

        s.validate_archive_selection(selection["archives"])
        self.assertEqual(installer.ARCHIVE_AUTHORITY, selection["archives"]["authority"])
        builds_toolchain = json.loads((BUILDS / "Props/dapr-toolchain-sha256.json").read_text(encoding="utf-8"))
        preflight = json.loads(
            (ROOT / "_bmad-output/implementation-artifacts/evidence/epic7/7.1-main-source-only-preflight-d826a810.json")
            .read_text(encoding="utf-8"))
        runtime_archives = preflight["completedPreflight"]["daprRuntimeArchives"]["verifiedLinuxAmd64Sha256"]
        manifest = {
            "schema": "hexalith.builds.dapr-toolchain-sha256.v1",
            "cli": {"1.19.1": {"dapr_linux_amd64.tar.gz": builds_toolchain["cli"]["1.19.1"]["dapr_linux_amd64.tar.gz"]}},
            "runtime": {
                "1.19.3": {
                    f"{binary}_linux_amd64.tar.gz": runtime_archives[f"{binary}_linux_amd64.tar.gz"]
                    for binary in ("daprd", "placement", "scheduler")
                }
            },
        }
        raw_manifest = json.dumps(manifest).encode("utf-8")
        with patch.object(installer, "ARCHIVE_SHA256", s.sha(raw_manifest)):
            self.assertEqual(selection["archives"]["binaries"],
                             installer.successor_archive_identities(raw_manifest, selection["archives"]))
            tampered = copy.deepcopy(selection["archives"])
            tampered["binaries"]["scheduler"]["archiveSha256"] = "0" * 64
            with self.assertRaisesRegex(RuntimeError, "archive identity differs"):
                installer.successor_archive_identities(raw_manifest, tampered)
        self.assertEqual({
            "dapr": "b651f5fcfe0b261ca6b26058dde31927efc8e17b12267d6743bdbeddca09bafd",
            "daprd": "eecfb131d22f815492a2e485bc07a2e90031d24dc73c99072d78686618c9ca85",
            "placement": "b9afea5d0bee785941693e8365d40301dd1abb2b3c4c19e18476f8a93ee2e05c",
            "scheduler": "e94f65d56f687d0a821652e4ec7b27f1a7ce0a287aad11353541286e41109a1c",
        }, {binary: item["executableSha256"] for binary, item in selection["archives"]["binaries"].items()})

        s.validate_base(selection["controlPlaneBase"])
        self.assertEqual(
            "gcr.io/distroless/static-debian13@sha256:89e00a7e78df216bcbf495e7f43135f03ddbd3e98024a4104731872d6c8cf3c6",
            selection["controlPlaneBase"],
        )


class GovernedPolicyAdmissionTests(unittest.TestCase):
    def fixture(self, **edits):
        from tests.tools.fixtures.g6.successor_fixture import HostedFixture

        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        return HostedFixture(Path(temporary.name), CURRENT, **edits)

    def test_only_exact_independent_approval_and_p1r_match_frozen_head(self):
        import g6_successor as successor

        f = self.fixture()
        admission = f.admit()
        self.assertEqual(f.source, admission.source)
        self.assertEqual(f.policy, admission.policy)
        self.assertEqual(f.selection["policy"]["sha256"], admission.binding()["policySha256"])
        self.assertEqual(f.external["selectionSha256"], admission.binding()["selectionSha256"])
        self.assertEqual(set(f.links), set(admission.binding()["source"]["rootGitlinks"]))
        self.assertEqual(f.catalog["catalog_sha256"], f.selection["catalogs"]["platform"]["sha256"])
        self.assertNotEqual(f.catalog["catalog_sha256"], f.selection["catalogs"]["projects"]["sha256"])
        admission.write_inputs(f.output)
        admission.verify_inputs(f.output)
        self.assertTrue(successor.verify_catalog(f.root, f.output, admission))
        successor.require_green_audit(f.audit, admission)

    def test_untracked_selection_dirty_checkout_and_wrong_execution_scope_fail_closed(self):
        import g6_successor as s

        f = self.fixture()
        for kwargs in ({"scope": "release"}, {"event": "pull_request"}, {"selection": "tools/qualification/selections/untracked.json"}):
            with self.subTest(kwargs=kwargs), self.assertRaises(s.AdmissionError):
                f.admit(**kwargs)
        (f.root / "different").write_text("dirty")
        with self.assertRaisesRegex(s.AdmissionError, "checkout is dirty"):
            f.admit()

    def test_changed_approval_policy_mode_and_invalid_base_fail_closed(self):
        import g6_successor as s

        for label, edits in (
            ("mode", {"selection_edit": lambda data: data.update(mode="pending")}),
            ("policy bytes", {"selection_edit": lambda data: data["policy"].update(sha256="0" * 64)}),
            ("workflow SHA", {"selection_edit": lambda data: data.update(buildsExecutionSha="0" * 40)}),
            ("mutable base", {"selection_edit": lambda data: data.update(controlPlaneBase="debian:latest")}),
            ("old image", {"selection_edit": lambda data: data.update(controlPlaneBase=
                "debian@sha256:" + next(iter(s.OLD_DAPR_DIGESTS)))}),
        ):
            with self.subTest(label=label), self.assertRaises(s.AdmissionError):
                self.fixture(**edits).admit()
        f = self.fixture()
        f.external["decisions"]["g6PolicyOwner"]["approvedBy"] = "Generic"
        f.reencode()
        with self.assertRaisesRegex(s.AdmissionError, "named execution"):
            f.admit()

    def test_pending_policy_and_historical_approval_cannot_be_inherited(self):
        import g6_successor as s

        def pending(data):
            data["approval"]["decision"] = "pending"
            data["exceptions"]["communityToolkitAspireDapr"] = "pending-prerelease-exception"

        with self.assertRaisesRegex(s.AdmissionError, "named policy"):
            self.fixture(policy_edit=pending).admit()

        def inherited(data):
            data["approval"]["reference"] = json.loads((ROOT / SUCCESSOR).read_bytes())["approval"]["reference"]

        with self.assertRaisesRegex(s.AdmissionError, "Historical approval"):
            self.fixture(policy_edit=inherited).admit()

    def test_cross_source_or_unaccepted_p1r_cannot_be_resealed_into_admission(self):
        import g6_successor as s

        for edit in (
            lambda p: p.update(status="candidate"),
            lambda p: p.update(source=p["source"] | {"rootSha": "0" * 40}),
            lambda p: p.update(source=p["source"] | {"rootGitlinks": {s.EVENTSTORE: "1" * 40}}),
            lambda p: p["catalogs"].update(platform=p["catalogs"]["projects"]),
            lambda p: p["dapr"].update(runtime="1.19.2"),
        ):
            f = self.fixture()
            edit(f.p1r)
            f.reencode()
            with self.assertRaisesRegex(s.AdmissionError, "does not match the frozen"):
                f.admit()

    def test_each_owner_role_requires_its_own_digest_bound_decision(self):
        import g6_successor as s

        f = self.fixture()
        f.external["decisions"].pop("buildsOwner")
        f.reencode()
        with self.assertRaisesRegex(s.AdmissionError, "execution role decisions"):
            f.admit()
        f = self.fixture()
        f.p1r["decisions"].pop("testArchitect")
        f.reencode()
        with self.assertRaisesRegex(s.AdmissionError, "P1R role decisions"):
            f.admit()
        f = self.fixture()
        f.p1r["evidenceSha256"] = "c" * 64
        f.reencode(bind_p1r=False)
        with self.assertRaisesRegex(s.AdmissionError, "P1R .* decision is not bound"):
            f.admit()
        f = self.fixture()
        f.external["decisions"]["buildsOwner"]["subjectSha256"] = f.external["decisions"]["g6PolicyOwner"]["subjectSha256"]
        f.reencode(bind_execution=False)
        with self.assertRaisesRegex(s.AdmissionError, "execution buildsOwner decision is not bound"):
            f.admit()


    def test_policy_must_keep_material_and_resolved_graph_closure(self):
        import g6_successor as s

        for edit in (lambda p: p["materialFiles"].pop(), lambda p: p["resolvedProjects"].pop()):
            with self.assertRaisesRegex(s.AdmissionError, "cannot narrow"):
                self.fixture(policy_edit=edit).admit()

    def test_retained_catalog_receipt_cannot_substitute_other_builds_identity(self):
        import g6_successor as s

        f = self.fixture()
        admission = f.admit()
        f.write(s.CATALOG_RECEIPT, f.catalog | {"catalog_commit": f.projects_catalog_commit})
        with self.assertRaisesRegex(s.AdmissionError, "raw catalog blob"):
            s.verify_catalog(f.root, f.output, admission)


if __name__ == "__main__":
    unittest.main()
