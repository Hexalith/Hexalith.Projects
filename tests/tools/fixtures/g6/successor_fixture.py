"""Owner-approved *synthetic* hosted inputs. Never a production selection."""
from __future__ import annotations

import base64
import json
from pathlib import Path
import subprocess

import g6_successor as s
import install_g6_current_tools as installer
from check_conversations_toolkit import CONVERSATIONS_APPHOST, TOOLKIT_PACKAGE


PROJECT = Path(__file__).resolve().parents[4]
SELECTION = "tools/qualification/selections/synthetic-successor.json"
POLICY = "tools/qualification/g6-current-policy-synthetic-1193.json"
BASE = "debian@sha256:" + "d" * 64
APPROVER = {"decision": "approved", "approvedBy": "Synthetic Owner",
            "approvedAtUtc": "2026-12-07T08:00:00Z", "reference": "Synthetic reviewed policy, not production authority"}


def raw(value: dict) -> bytes:
    return (json.dumps(value, sort_keys=True) + "\n").encode()


def fake_archive_selection() -> dict:
    return {"authority": installer.ARCHIVE_AUTHORITY, "binaries": {
        name: {"archive": f"{name}_linux_amd64.tar.gz", "archiveSha256": s.sha(name.encode()),
               "executableSha256": s.sha((name + "-exe").encode())} for name in installer.SUCCESSOR_BINARIES}}


def git(root, *args, data=None):
    return subprocess.run(["git", "-C", str(root), *args], input=data, capture_output=True, check=True).stdout


def repo(root):
    root.mkdir(exist_ok=True, parents=True)
    git(root, "init", "-q")
    git(root, "config", "user.name", "Synthetic Fixture")
    git(root, "config", "user.email", "fixture@example.invalid")


def record(root):
    git(root, "add", ".")
    git(root, "commit", "-q", "--allow-empty", "-m", "Synthetic fixture")
    return git(root, "rev-parse", "HEAD").decode().strip()


def link(root, relative, revision):
    git(root, "update-index", "--add", "--cacheinfo", "160000," + revision + "," + relative)


class HostedFixture:
    def __init__(self, root: Path, api, *, policy_edit=None, selection_edit=None, eventstore_edit=None):
        self.root, self.api = root, api
        repo(root)
        self.output = root / ".g6-current-evidence/new"
        (root / ".gitignore").write_text(".g6-current-evidence/\n")
        workflow = root / ".github/workflows/ci.yml"
        workflow.parent.mkdir(parents=True)
        workflow.write_bytes((PROJECT / ".github/workflows/ci.yml").read_bytes())
        release = workflow.with_name("release.yml")
        release.write_bytes((PROJECT / ".github/workflows/release.yml").read_bytes())
        builds, platform = root / s.BUILDS, root / s.PLATFORM
        for path in (builds, platform, root / s.EVENTSTORE, root / (s.EVENTSTORE + ".PackageMode")):
            repo(path)
        # Platform's raw selected catalog and the Projects Builds catalog are different
        # commits in the same object store, with neither being the archive producer.
        catalog = builds / s.CATALOG_PATH
        catalog.parent.mkdir()
        catalog.write_bytes(b"<Project>fixture Platform selected catalog</Project>\n")
        self.platform_catalog_commit = record(builds)
        self.platform_catalog = catalog.read_bytes()
        catalog.write_bytes(b"<Project>fixture Projects Builds catalog</Project>\n")
        self.projects_catalog_commit = record(builds)
        (platform / s.BUILDS).mkdir(parents=True)
        link(platform, s.BUILDS, self.platform_catalog_commit)
        platform_commit = record(platform)
        deploy = root / s.EVENTSTORE / "deploy/dapr"
        deploy.mkdir(parents=True)
        for name in ("statestore-postgresql.yaml", "resiliency.yaml"):
            (deploy / name).write_text("synthetic: " + name + "\n")
        if eventstore_edit:
            eventstore_edit(root / s.EVENTSTORE)
        es = record(root / s.EVENTSTORE)
        # Separate root worktrees on the same EventStore commit.
        git(root / (s.EVENTSTORE + ".PackageMode"), "fetch", "-q", str(root / s.EVENTSTORE), es)
        git(root / (s.EVENTSTORE + ".PackageMode"), "checkout", "-q", "--detach", es)
        self.links = {s.BUILDS: self.projects_catalog_commit, s.PLATFORM: platform_commit,
                      s.EVENTSTORE: es, s.EVENTSTORE + ".PackageMode": es}
        (root / ".gitmodules").write_text("".join(
            f'[submodule "{name}"]\n    path = {name}\n    url = https://example.invalid/{name}.git\n'
            for name in self.links))
        for name, revision in self.links.items():
            link(root, name, revision)
        old = root / s.HISTORICAL_POLICY
        old.parent.mkdir(parents=True)
        old.write_bytes((PROJECT / s.HISTORICAL_POLICY).read_bytes())
        self.policy = json.loads(old.read_bytes())
        self.policy["tuple"].update(daprRuntime="1.19.3", aspireSdk="17.0.1", aspireCli="17.0.1")
        self.policy["approval"] = APPROVER | {"tupleSha256": api.digest(self.policy["tuple"])}
        self.policy["materialFiles"].extend((POLICY, SELECTION))
        if policy_edit:
            policy_edit(self.policy)
        (root / POLICY).write_bytes(raw(self.policy))
        catalogs = {"projects": {"commit": self.projects_catalog_commit, "sha256": s.sha(catalog.read_bytes())},
                    "platform": {"commit": self.platform_catalog_commit, "sha256": s.sha(self.platform_catalog)},
                    "review": "Synthetic exact pair of catalog identities"}
        self.selection = {"schema": "hexalith.projects.g6-successor-selection.v1", "mode": "governed", "executionScope": "ci",
                          "policy": {"path": POLICY, "sha256": s.sha(raw(self.policy))},
                          "buildsExecutionSha": api.builds_execution_sha(root, "ci"), "catalogs": catalogs,
                          "archives": fake_archive_selection(), "controlPlaneBase": BASE}
        if selection_edit:
            selection_edit(self.selection)
        (root / SELECTION).parent.mkdir()
        (root / SELECTION).write_bytes(raw(self.selection))
        self.head = record(root)
        self.source = {"rootSha": self.head, "rootGitlinks": self.links}
        pins = self.policy["tuple"]
        self.p1r = {"schema": "hexalith.projects.g6-source-only-p1r-acceptance.v1", "status": "accepted",
                   "source": self.source, "policySha256": s.sha(raw(self.policy)),
                   "catalogs": {key: catalogs[key] for key in ("projects", "platform")},
                   "dapr": {"cli": pins["daprCli"], "runtime": pins["daprRuntime"], "dotnetPackages": pins["daprDotnetPackages"],
                            "archiveAuthority": installer.ARCHIVE_AUTHORITY},
                   "evidenceSha256": "e" * 64, "decisions": {
                       role: APPROVER | {"approvedBy": "Fixture Reviewer", "reference": f"Synthetic P1R {role} decision"}
                       for role in s.P1R_ROLES}}
        self.external = {"schema": "hexalith.projects.g6-successor-admission.v1", "sourceRevision": self.head,
                         "selectionSha256": s.sha(raw(self.selection)), "executionScope": "ci", "decisions": {
                             role: APPROVER | {"reference": f"Synthetic execution {role} decision"}
                             for role in s.EXECUTION_ROLES}}
        self.env = {"GITHUB_ACTIONS": "true", "GITHUB_EVENT_NAME": "workflow_dispatch", "GITHUB_REPOSITORY": s.HOSTED_REPOSITORY,
                    "GITHUB_REF": s.HOSTED_REF, "GITHUB_WORKFLOW_REF": f"{s.HOSTED_REPOSITORY}/.github/workflows/ci.yml@{s.HOSTED_REF}",
                    "GITHUB_REF_PROTECTED": "true", "GITHUB_SHA": self.head, "GITHUB_WORKFLOW_SHA": self.head,
                    "GITHUB_RUN_ID": "42", "GITHUB_RUN_ATTEMPT": "1", "GITHUB_JOB": "g6-current"}
        self.reencode()
        self.catalog = {"schema": "hexalith.g6-catalog-acquisition.v1", "status": "prepared",
                        "source_revision": self.head, "platform_revision": platform_commit, "builds_revision": self.projects_catalog_commit,
                        "catalog_commit": self.platform_catalog_commit, "catalog_path": s.CATALOG_PATH,
                        "catalog_blob": git(builds, "rev-parse", f"{self.platform_catalog_commit}:{s.CATALOG_PATH}").decode().strip(),
                        "catalog_sha256": s.sha(self.platform_catalog), "catalog_bytes": len(self.platform_catalog),
                        "origin": installer.ARCHIVE_ORIGIN, "acquired": False,
                        "preserved": {"workspace": {"head": self.head, "gitlinks": self.links},
                                      "builds": {"head": self.projects_catalog_commit}, "platform": {"head": platform_commit}}}
        self.write(s.CATALOG_RECEIPT, self.catalog)
        self.audit = {"schema": "hexalith.g6-current-audit.v1", "policySha256": s.sha(raw(self.policy)),
                      "source": {"rootSha": self.head, "gitlinks": [{"path": name, "sha": rev} for name, rev in self.links.items()]},
                      "effectiveTuple": self.policy["tuple"], "materialInputs": {"fingerprint": "a" * 64, "fileCount": 17},
                      "tupleApproved": True, "issues": [], "resolvedPackages": [
                           {"path": CONVERSATIONS_APPHOST, "packages": [{"id": TOOLKIT_PACKAGE,
                               "version": pins["communityToolkitAspireDapr"]}]}]}

    def write(self, name, document):
        path = self.output / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(document if isinstance(document, bytes) else raw(document))

    def reencode(self, *, bind_p1r=True, bind_execution=True):
        def bind(receipt):
            subject = {key: value for key, value in receipt.items() if key != "decisions"}
            for role, value in receipt["decisions"].items():
                value["subjectSha256"] = self.api.digest({"subject": subject, "role": role})
        if bind_p1r:
            bind(self.p1r)
        self.external["p1rSha256"] = s.sha(raw(self.p1r))
        if bind_execution:
            bind(self.external)
        self.env.update({s.ADMISSION_ENV: raw(self.external).decode(), s.P1R_ENV: base64.b64encode(raw(self.p1r)).decode()})

    def admit(self, **kwargs):
        return s.load_admission(self.root, kwargs.get("selection", SELECTION), kwargs.get("scope", "ci"),
                                kwargs.get("event", "workflow_dispatch"), self.env, self.api)
