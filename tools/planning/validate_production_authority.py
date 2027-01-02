#!/usr/bin/env python3
"""Fail-closed scheduling and prerequisite acceptance guard."""

from __future__ import annotations

import argparse
import gzip
import hashlib
import importlib.util
import json
import os
import re
import subprocess
import sys
from datetime import datetime
from pathlib import Path
from typing import Any

import yaml


V7_INITIATIVE = Path("_bmad-output/initiative-projects")
V7_AUTHORITY_SCHEMA = "hexalith.projects.production-authority.v7"
ISOLATED_ENTRY_SCOPE = "isolated-sdk-writer-entry"
V7_PLAN_STATES = {
    "draft": "backlog", "ready-for-dev": "ready-for-dev", "in-progress": "in-progress",
    "in-review": "review", "built": "review", "done": "done", "blocked": "blocked",
}

EXPECTED_PRODUCTION_EPICS = (6, 7, 8)
HISTORICAL_EPICS = (1, 2, 3, 4, 5)
EXPECTED_HISTORICAL_STATUS_SHA256 = (
    "ce120516809be4a3814565f67c7a1e648650b3b9f0547ed9a4135a78eba0bbaf"
)
STORY_6_1_KEY = "6-1-list-and-open-projects-through-supported-authenticated-paths"
STORY_6_5_KEY = "6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface"
# Approved 2026-11-02 entry correction: feature progression grants no qualification.
READ_FEATURE_STATUSES = {"blocked", "ready-for-dev", "in-progress", "review", "done"}
STORY_6_4_KEY = "6-4-resolve-projects-with-transient-current-explanations"
# User-approved advisory scope reset, 2026-10-21: ordinary story progress is allowed.
# This exception grants no P1R, other-story or production-release acceptance.
STORY_6_4_STATUSES = {"blocked", "backlog", "ready-for-dev", "in-progress", "review", "done"}
STORY_6_6_KEY = "6-6-inspect-projects-through-an-authenticated-cli-read-surface"
STORY_6_8_KEY = "6-8-split-hexalith-projects-ui-contracts-from-contracts"
# Approved 2026-11-15 scheduling exception (D1/D2): 6.8 may progress; 6.6 may leave backlog
# only after 6.8 and DW-55 are done. Grants no readiness, P1R, 6.7, Epic 7/8 or release acceptance.
SCHEDULED_STORY_STATUSES = {"backlog", "blocked", "ready-for-dev", "in-progress", "review", "done"}
STORY_6_7_KEY = "6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback"
# Approved 2026-11-16 unpin: 6.7 may progress like 6.8. Grants no readiness, P1R, Epic 7/8
# or release acceptance.
STORY_7_1_KEY = "7-1-activate-a-project-with-exactly-one-authorized-folder"
STORY_8_1_KEY = "8-1-inspect-task-audit-and-reconciliation-truth"
# Story 8.1 may start before the Epic 7 workflows and Epic 8 evidence are accepted.
# Its parent can open at story creation or at the first BMAD implementation sync.
STORY_8_1_EPIC_STATUSES = {
    "backlog": {"backlog"},
    "ready-for-dev": {"backlog", "in-progress"},
    "in-progress": {"in-progress"},
    "blocked": {"backlog", "in-progress"},
}
ACCEPTANCE_SCHEMA = "hexalith.projects.p1r-acceptance.v2"
ACCEPTANCE_RECORD_RELATIVE_PATH = Path(
    "_bmad-output/implementation-artifacts/6-1-p1r-acceptance.json"
)
P1R_OWNER_PACKET = "6-1-p1r-story-7-1-exact-result-acceptance-draft-20261130.json"
P1R_OWNER_PACKET_SHA256 = "d5a1a5d8556c884a0179d981d723960febbe1d7ef69e9fd5fcd3dbb2f0303ff1"
P1R_V1_ARCHIVE = "evidence/6-1-p1r-acceptance-20261001-3.110.0.json"
P1R_V1_ARCHIVE_SHA256 = "37e2532154319cc030b9559f3cfee4bfb0853a4e50d47dcc0196f89e448a4eb7"
SELECTED_TUPLE = {
    "eventstore_version": "5.8.0",
    "eventstore_tag": "v5.8.0",
    "eventstore_revision": "b100b81c756c257dd3b58fe21a465890323d1680",
    "eventstore_tag_builds_revision": "e66d782a769ac98afca6ee347171de2df1137198",
    "builds_cli_pair_version": "6.12.1",
    "builds_tag": "v6.12.1",
    "builds_revision": "dd4b4864bc44cdde05e9273b1654eeaef56befde",
    "builds_catalog_sha256": "d25b71e2f55c3bf2afd5e78424516831d933b2f3f550c4120597d9b56ca91519",
    "dapr_runtime_version": "1.19.2",
    "dapr_runtime_revision": "66efc169ba72dca18ab73394c98381d68cda88f0",
    "dapr_cli_version": "1.19.1",
    "dapr_dotnet_packages_version": "1.19.1",
    "qualification_manifest_sha256": "bfaee39a5751cc5b7033dd12e9c3dfab9c0c82a21f7efda4226a793afd033c97",
}
P0_CAPABILITY_STATUS = {
    "manifest_contract": "implemented-unaccepted",
    "evidence_validator": "implemented-unaccepted",
    "persisted_runner": "source-implemented-historically-qualified-unaccepted",
    "published_tools": "released-6.12.1",
    "supported_composition": "source-implemented-historically-qualified-unaccepted",
    "published_consumer_pin": "cli-pair-6.12.1-pinned-durable-suite-pending",
    "persisted_qualification": "historical-local-only-current-approved-tuple-not-run",
    "acceptance_record": "absent",
    "owner_acceptance": "absent",
}
P0_BLOCKED_BY = (
    "approved-g6-tuple",
    "selected-p0-tool-runtime-tuple",
    "consumer-adoption",
    "current-persisted-qualification",
    "acceptance-record",
    "owner-acceptance",
)
ACCEPTED_ROLES = (
    "EventStore Owner",
    "Builds Owner",
    "Solution Architect",
    "Test Architect",
)
SELECTED_REFERENCE = "#/selected"

P2_ACTION_ID = "7.1-P2"
P2_PIN_SCHEMA = "hexalith.projects.7-1-p2-capability-pin.v1"
P2_PIN_PATH = "evidence/epic7/7.1-P2-capability-pin.json"
P2_ARTIFACTS_DIR = Path("_bmad-output/implementation-artifacts")
P2_CONTRACT_OWNERS = {
    "durableTask": ("EventStore", "Platform"),
    "folderProvisioning": ("Folders",),
}
P2_OWNERS = ("EventStore", "Platform", "Folders")
P2_APPROVAL_ROLES = (
    "EventStore Owner", "Platform Owner", "Folders Owner",
    "Solution Architect", "Test Architect",
)
P2_PERSISTED_CASES = (
    "admission", "recovery", "provisioning", "compensation",
)
STORY_7_1_ENTRY_SCHEMA = "hexalith.projects.7-1-entry-acceptance.v1"
STORY_7_1_ENTRY_SCOPE = ISOLATED_ENTRY_SCOPE
STORY_7_1_ENTRY_PATH = "evidence/epic7/7.1-entry-acceptance.json"
STORY_7_1_G6_SIGN_OFF = {
    "path": "evidence/epic7/7.1-g6-sign-off-47255679907.json",
    "sha256": "d8e3656d9f966369c8e6c593c7fa5a9e9d1fa6cc534fba5a705d7ae91949e155",
}
STORY_7_1_G6_SUCCESSOR_SIGN_OFF = {
    "path": "evidence/epic7/7.1-g6-sign-off-50488262090.json",
    "sha256": "493e44dc0db1b59779f81a0f32d88bc2c84e5a43ae245b3dcdccacb35b004a6d",
}
STORY_7_1_G6_SUCCESSOR_SELECTION = {
    "path": "tools/qualification/selections/2026-12-19-dapr-runtime-1193.json",
    "sha256": "2892e4b9d230fad531df74ef0accc53b8f460a0b9a5d5dcb36b5c7408688b340",
}
STORY_7_1_G6_SUCCESSOR_P1R = {
    "path": "evidence/epic7/7.1-p1r-source-only-d29c3433.json",
    "sha256": "2d2b26a58ec695c0b6796a0ad821539dfffe658e912736509f0147d0753a1028",
}
STORY_7_1_G6_MERGE_SIGN_OFF = {
    "path": "evidence/epic7/7.1-g6-sign-off-50646958446.json",
    "sha256": "16af93c50f8e45b2b26d726a946233eac7e11f20e1b2e487875b172c262a5354",
}
STORY_7_1_G6_MERGE_P1R = {
    "path": "evidence/epic7/7.1-p1r-source-only-ea27e0ac.json",
    "sha256": "74cc944acf4f26cfc45154217304ed74db0ab8a6a47cc7d32289f744d85d1fb8",
}
STORY_7_1_SOURCE_CLOSURE_RECEIPT = {
    "path": "evidence/epic7/7.1-source-closure-receipt.json",
    "sha256": "470c98360fa718c23093347603f6fbae75abcd142e99538d28148caaeab2f64a",
}
STORY_7_1_G6_SUCCESSOR_P1R_ROLES = (
    "eventStoreOwner",
    "buildsOwner",
    "solutionArchitect",
    "testArchitect",
)
STORY_7_1_ENTRY_ROLES = ("Projects Owner", "Solution Architect", "Test Architect")
STORY_7_1_ENTRY_APPROVER = "Jérôme Piquot"
STORY_7_1_EVIDENCE_COMPLETED_UTC = "2026-11-28T15:55:27Z"
STORY_7_1_PREREQUISITE_RECEIPTS = {
    "7.1-P1": {
        "path": "evidence/epic7/7.1-P1-creation-contract-pin.json",
        "sha256": "af4aeb35d0f628163ab36a9b09bed0521258ede61eaac9fc56b07064aed50f1a",
    },
    P2_ACTION_ID: {
        "path": P2_PIN_PATH,
        "sha256": "c33c4b121a69f2d11f3e0eaf51d58a33dbbe1fd654989c36aabbd03602d1b243",
    },
    "isolated_writer": {
        "path": "evidence/epic7/7.1-folder-first-writer-capability.json",
        "sha256": "d8912fd8d02952fb976437c84cadf2246b62acd0ed4bdd15c9cc0ea9ab8852ee",
    },
    "DW-63": {
        "path": "evidence/epic7/dw-63-acceptance-2026-11-27.md",
        "sha256": "73d9da14f12ede7706e2891b3c2fde96768dff3ac92c1fcd61261a9f14df97ef",
    },
}
STORY_7_1_ENTRY_CANDIDATE = {
    "projects_revision": "a3f6f5add1dab72da3140b0d43b00c69b84d03be",
    "isolated_writer_revision": "540f3f65ecbd43b561e429fbb48ec6aac5d35833",
    "overlay_sha256": "de9829ea40938cb3310d66c86ba3d98ca0bb7666fe5decfb732c64fad082cdf5",
    "prerequisite_receipts": STORY_7_1_PREREQUISITE_RECEIPTS,
    "supplemental_receipts": {
        "overlay": {
            "path": "evidence/epic7/7.1-AD35/candidate.patch.gz",
            "sha256": "1f28286eae3d930a811b7cd5a38ba3ccc1c27f3b01b097164bf4f17638caa4ed",
        },
        "inputs": {
            "path": "evidence/epic7/7.1-AD35/inputs.txt",
            "sha256": "12dbc2c24e1579110968b8e534c6ad6955dce2c9a074d5e3e78f4256435e968b",
        },
        "integration": {
            "path": "evidence/epic7/7.1-AD35/integration.xml",
            "sha256": "14131291ec3a9635adf5a4a1fb35c5ae5415d6ae98c2ae21f98b296e056af437",
        },
        "unit": {
            "path": "evidence/epic7/7.1-AD35/unit.xml",
            "sha256": "1a407a07b5041a568c1d3377d737a00aa9fd3817646abcda09229fc064bc00c1",
        },
    },
}

EPIC6_RETRO_KEY = "epic-6-retrospective"
EPIC6_RETRO_ACTION_IDS = (
    "epic-6-retro-requalify-v4",
    "epic-6-retro-correct-cutover-runbook",
    "epic-6-retro-reconcile-context-scope",
    "epic-6-retro-handle-web-auth-unavailability",
)

# Story 6.7 / NFR-10 PASS, non-container Debug Web only. The signed Projects
# commit 04ddbbc33ad592b7c71ab4ad209989cb6ad58da8 fixes all 14 root gitlinks.
# Pin the reviewed records, independent of the current checkout or archive location.
EPIC6_SOURCE_EVIDENCE = {
    "source-qualification-sign-off-story-projects--e6-s7.md":
        "4e753192fefce8a4ac2b701aa5175e3abf1dfcda79dde076199b4115959e1083",
    "gate-decision-story-projects--e6-s7.json":
        "481af82413f7cea8c64129ddf42923f35cb65fdd79f2322ac3b9f994573f386d",
    "traceability-matrix-story-projects--e6-s7.md":
        "1b1fb305674739e224a088229e85f397f35a856c27f40e47d7b7f3f82cc3384a",
}
EPIC6_DEVELOPMENT_STATUSES = {
    "epic-6": "in-progress",
    "6-2-retrieve-conversation-start-setup-with-admission-truth": "done",
    "6-3-retrieve-assembled-project-context-through-supported-read-models": "done",
    EPIC6_RETRO_KEY: "optional",
}
TRANSITIVE_EPIC_STATUSES = {
    "epic-7": "backlog",
    STORY_7_1_KEY: "blocked",
    "7-2-update-project-setup-idempotently": "backlog",
    "7-3-link-an-unassigned-conversation": "backlog",
    "7-4-move-a-conversation-between-projects": "backlog",
    "7-5-unlink-a-conversation": "backlog",
    "7-6-replace-a-project-folder": "backlog",
    "7-7-link-an-authorized-file-reference": "backlog",
    "7-8-unlink-a-file-reference": "backlog",
    "7-9-link-an-authorized-memory": "backlog",
    "7-10-unlink-a-memory": "backlog",
    "7-11-confirm-an-ambiguous-project-choice": "backlog",
    "7-12-confirm-a-proposed-new-project": "backlog",
    "7-13-archive-an-active-project": "backlog",
    "7-14-restore-an-archived-project": "backlog",
    "7-15-reconcile-legacy-and-interrupted-workflows": "backlog",
    "7-16-select-an-association-target": "backlog",
    "7-17-cut-over-project-writes-to-the-sdk-writer": "backlog",
    "epic-7-retrospective": "optional",
    "8-2-create-a-bounded-safe-diagnostic-export": "backlog",
    "8-3-integrate-conformant-project-maintenance-in-the-web-console": "backlog",
    "8-4-operate-projects-through-a-deterministic-cli-contract": "backlog",
    "8-5-operate-projects-through-agent-safe-mcp-contracts": "backlog",
    "8-6-observe-truthful-dependency-and-projection-health": "backlog",
    "8-7-consume-reproducible-packages-and-supply-chain-evidence": "backlog",
    "8-8-integrate-authenticated-isolation-privacy-parity-and-accessibility-evidence": "blocked",
    "8-9-meet-bounded-performance-and-back-pressure-objectives": "backlog",
    "8-10-prove-cross-workflow-resilience": "backlog",
    "8-11-record-the-terminal-production-release-decision": "blocked",
    "epic-8-retrospective": "optional",
}
ACTION_STATUSES = {
    "6.1-P0": (8, "open"),
    "6.1-P1": (6, "done"),
    "6.1-P1R": (6, None),
    "6.1-P1R-remediation": (8, "open"),
    "6.1-P2": (8, "open"),
    "6.1-P3": (8, "open"),
    "6.1-P4": (6, "superseded"),
    "7.1-P1": (7, "done"),
    P2_ACTION_ID: (7, None),
    "8.3-P1": (8, "open"),
    "8.3-P2": (8, "open"),
    "8.3-P3": (8, "open"),
    "8.8-P1": (8, "open"),
    "8.8-P2": (8, "open"),
    "8.8-P3": (8, "blocked-external"),
    "8.11-P1": (8, "open"),
    "8.11-P2": (8, "open"),
    "8.11-P3": (8, "open"),
}

PROJECT_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_SPRINT_STATUS = (
    PROJECT_ROOT / "_bmad-output" / "implementation-artifacts" / "sprint-status.yaml"
)
DEFAULT_DEFERRED_WORK = (
    PROJECT_ROOT / "_bmad-output" / "implementation-artifacts" / "deferred-work.md"
)
DEFAULT_P0_ARTIFACT = PROJECT_ROOT / (
    "_bmad-output/implementation-artifacts/"
    "6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md"
)


class GuardViolation(ValueError):
    """Raised when a scheduling request or acceptance state fails closed."""


_BASE_YAML_LOADER = getattr(yaml, "CSafeLoader", yaml.SafeLoader)


class UniqueKeyLoader(_BASE_YAML_LOADER):
    """PyYAML safe loader that rejects duplicate mapping keys."""


def _construct_unique_mapping(
    loader: UniqueKeyLoader,
    node: yaml.MappingNode,
    deep: bool = False,
) -> dict[Any, Any]:
    mapping: dict[Any, Any] = {}
    for key_node, value_node in node.value:
        key = loader.construct_object(key_node, deep=deep)
        try:
            duplicate = key in mapping
        except TypeError as error:
            raise GuardViolation("YAML mapping keys must be scalar") from error
        if duplicate:
            raise GuardViolation(f"duplicate YAML key: {key!r}")
        if key == "rollback" and value_node.tag == "tag:yaml.org,2002:null" and value_node.value != "null":
            raise GuardViolation("rollback must use explicit null")
        mapping[key] = loader.construct_object(value_node, deep=deep)
    return mapping


UniqueKeyLoader.add_constructor(
    yaml.resolver.BaseResolver.DEFAULT_MAPPING_TAG,
    _construct_unique_mapping,
)


def _load_yaml_text(text: str, source: str) -> dict[str, Any]:
    try:
        loaded = yaml.load(text, Loader=UniqueKeyLoader)
    except (yaml.YAMLError, GuardViolation) as error:
        raise GuardViolation(f"invalid YAML in {source}: {error}") from error
    if not isinstance(loaded, dict):
        raise GuardViolation(f"{source} must contain a YAML mapping")
    return loaded


def _read_text(path: Path, label: str) -> str:
    try:
        return path.read_text(encoding="utf-8")
    except (OSError, UnicodeError) as error:
        raise GuardViolation(f"cannot read {label} {path}: {error}") from error


def _mapping(value: Any, context: str) -> dict[str, Any]:
    if not isinstance(value, dict) or not all(
        isinstance(key, str) for key in value
    ):
        raise GuardViolation(f"{context} must be a mapping with string keys")
    return value


def _exact_keys(value: dict[str, Any], keys: tuple[str, ...], context: str) -> None:
    if set(value) != set(keys):
        raise GuardViolation(
            f"{context} keys must be exactly {list(keys)}; found {list(value)}"
        )


def tracking_key_epic(key: str) -> int | None:
    """Return the epic number for an epic, story, or retrospective key."""

    epic_match = re.fullmatch(r"epic-(\d+)(?:-retrospective)?", key)
    if epic_match:
        return int(epic_match.group(1))
    story_match = re.fullmatch(r"(\d+)-(\d+)-[a-z0-9]+(?:-[a-z0-9]+)*", key)
    return int(story_match.group(1)) if story_match else None


def historical_status_sha256(entries: list[tuple[str, str]]) -> str:
    """Hash the complete ordered Epic 1-5 tracking inventory and statuses."""

    payload = "".join(
        f"{key}:{status}\n"
        for key, status in entries
        if tracking_key_epic(key) in HISTORICAL_EPICS
    )
    return hashlib.sha256(payload.encode("utf-8")).hexdigest()


def parse_development_status(sprint: dict[str, Any]) -> list[tuple[str, str]]:
    """Return the ordered development-status mapping after shape validation."""

    development = _mapping(sprint.get("development_status"), "development_status")
    entries: list[tuple[str, str]] = []
    for key, status in development.items():
        if not isinstance(status, str):
            raise GuardViolation(f"development_status.{key} must be a string")
        epic = tracking_key_epic(key)
        if epic is None or epic not in HISTORICAL_EPICS + EXPECTED_PRODUCTION_EPICS:
            raise GuardViolation(f"unrecognized development_status key: {key}")
        entries.append((key, status))
    return entries


def _validate_scheduling(
    sprint: dict[str, Any],
    deferred_work: str | None = None,
    *,
    workspace_root: Path = PROJECT_ROOT,
    v7: bool = False,
) -> list[tuple[str, str]]:
    if sprint.get("production_authority_epics") != list(EXPECTED_PRODUCTION_EPICS):
        raise GuardViolation("production_authority_epics must remain exactly [6, 7, 8]")
    if (
        sprint.get("historical_development_status_sha256")
        != EXPECTED_HISTORICAL_STATUS_SHA256
    ):
        raise GuardViolation("historical development-status digest is not approved")

    entries = parse_development_status(sprint)
    if any(
        status != "done"
        for key, status in entries
        if tracking_key_epic(key) in HISTORICAL_EPICS
    ):
        raise GuardViolation("all historical Epic 1-5 statuses must remain done")
    if historical_status_sha256(entries) != EXPECTED_HISTORICAL_STATUS_SHA256:
        raise GuardViolation("Epic 1-5 inventory differs from immutable history")

    production = {
        key: status
        for key, status in entries
        if tracking_key_epic(key) in EXPECTED_PRODUCTION_EPICS
    }
    expected = {**EPIC6_DEVELOPMENT_STATUSES, **TRANSITIVE_EPIC_STATUSES}
    if v7 and production.get("epic-6") == "done":
        if any(status != "done" for key, status in production.items() if key.startswith("6-")):
            raise GuardViolation("Epic 6 source closure requires all Epic 6 stories done")
        for name, digest in EPIC6_SOURCE_EVIDENCE.items():
            _read_digest_bound_artifact(
                {"path": f"_bmad-output/test-artifacts/trace/{name}", "sha256": digest},
                workspace_root.resolve(),
                f"Epic 6 source closure requires approved Story 6.7 / NFR-10 evidence: {name}",
            )
        expected["epic-6"] = "done"
    if production.get(EPIC6_RETRO_KEY) == "done":
        expected[EPIC6_RETRO_KEY] = "done"
    for key, story in ((STORY_6_1_KEY, "6.1"), (STORY_6_5_KEY, "6.5")):
        status = production.get(key)
        if status not in READ_FEATURE_STATUSES:
            raise GuardViolation(f"Story {story} status is missing or invalid")
        expected[key] = status
    advisory_status = production.get(STORY_6_4_KEY)
    if advisory_status not in STORY_6_4_STATUSES:
        raise GuardViolation("Story 6.4 advisory status is missing or invalid")
    expected[STORY_6_4_KEY] = advisory_status
    for key, story in ((STORY_6_8_KEY, "6.8"), (STORY_6_6_KEY, "6.6"), (STORY_6_7_KEY, "6.7")):
        status = production.get(key)
        if status not in SCHEDULED_STORY_STATUSES:
            raise GuardViolation(f"Story {story} scheduled status is missing or invalid")
        expected[key] = status
    if "story_7_1_entry" in sprint:
        _validate_story_7_1_entry(sprint, production, deferred_work, workspace_root)
        if v7 and production.get(STORY_7_1_KEY) == "done":
            _validate_story_7_1_source_closure(sprint, workspace_root)
            if production.get("epic-7") not in ("backlog", "in-progress"):
                raise GuardViolation("Epic 7 status must remain backlog or in-progress after Story 7.1 source closure")
            expected[STORY_7_1_KEY] = "done"
            expected["epic-7"] = production["epic-7"]
        else:
            if "story_7_1_source_closure" in sprint:
                raise GuardViolation("story_7_1_source_closure requires v7 Story 7.1 done")
            expected[STORY_7_1_KEY] = "ready-for-dev"
    audit_status = production.get(STORY_8_1_KEY)
    if audit_status not in STORY_8_1_EPIC_STATUSES:
        raise GuardViolation("Story 8.1 exceeds its early development scheduling boundary")
    if production.get("epic-8") not in STORY_8_1_EPIC_STATUSES[audit_status]:
        raise GuardViolation("Epic 8 status must match Story 8.1 development")
    expected[STORY_8_1_KEY] = audit_status
    expected["epic-8"] = production["epic-8"]
    if deferred_work is not None:
        _validate_read_dependencies(sprint, deferred_work)
        _validate_cli_read_dependencies(sprint, deferred_work)
    if production != expected:
        raise GuardViolation("Epic 6-8 development statuses exceed the open boundary")

    readiness = _mapping(sprint.get("readiness_provenance"), "readiness_provenance")
    if readiness.get("current_result") != "NOT_READY":
        raise GuardViolation("implementation readiness must remain NOT_READY")
    return entries


def _action_map(sprint: dict[str, Any]) -> dict[str, dict[str, Any]]:
    actions = sprint.get("action_items")
    if not isinstance(actions, list):
        raise GuardViolation("action_items must be a list")
    protected: dict[str, dict[str, Any]] = {}
    for action in actions:
        if not isinstance(action, dict):
            raise GuardViolation("each action item must be a mapping")
        epic = action.get("epic")
        item_id = action.get("id")
        if not isinstance(epic, int) or epic < 6:
            continue
        if not isinstance(item_id, str):
            raise GuardViolation(f"Epic {epic} action is missing a string id")
        if item_id in protected:
            raise GuardViolation(f"duplicate action item id {item_id}")
        protected[item_id] = action
    retro_done = sprint["development_status"].get(EPIC6_RETRO_KEY) == "done"
    retro_ids = EPIC6_RETRO_ACTION_IDS if retro_done else ()
    if tuple(protected) != (*ACTION_STATUSES, *retro_ids):
        raise GuardViolation("Epic 6-8 action inventory must remain exact")
    for item_id in retro_ids:
        action = protected[item_id]
        if action.get("epic") != 6 or action.get("status") not in ("open", "in-progress", "done"):
            raise GuardViolation(f"invalid Epic 6 retrospective action: {item_id}")
    return protected


def _validate_gate_coordinates(sprint: dict[str, Any]) -> None:
    gate = _mapping(sprint.get("p1r_acceptance_gate"), "p1r_acceptance_gate")
    _exact_keys(gate, ("record_path", "selected", "rollback"), "p1r_acceptance_gate")
    if gate["record_path"] != ACCEPTANCE_RECORD_RELATIVE_PATH.as_posix():
        raise GuardViolation("P1R acceptance record path differs from the fixed path")
    selected = _mapping(gate["selected"], "p1r_acceptance_gate.selected")
    if selected != SELECTED_TUPLE:
        raise GuardViolation("sprint-selected tuple differs from the approved coordinates")
    if gate["rollback"] is not None:
        raise GuardViolation("sprint rollback must be null under AD-17 forward recovery")


def _canonical_json_sha256(value: Any) -> str:
    payload = json.dumps(
        value, sort_keys=True, separators=(",", ":"), ensure_ascii=True
    ).encode("utf-8")
    return hashlib.sha256(payload).hexdigest()


def _validate_story_7_1_legacy_candidate(
    entry: dict[str, Any],
    p1r: dict[str, Any] | None,
    artifacts_root: Path,
    context: str,
) -> dict[str, Any]:
    if entry.get("sign_off") != STORY_7_1_G6_SIGN_OFF:
        raise GuardViolation(f"{context} requires matching G-6 on Dapr runtime 1.19.2")
    receipt = _read_digest_bound_artifact(entry["sign_off"], artifacts_root, f"{context} G-6 sign-off")
    # The reviewed digest binds the owner decisions, checkout, tuple and exact hosted result.
    candidate = json.loads(receipt, object_pairs_hook=_unique_json_object)["candidate"]
    if entry != {
        "status": "candidate-only",
        "matching_g6": "accepted-exact-candidate",
        "dapr_runtime_version": SELECTED_TUPLE["dapr_runtime_version"],
        "projects_revision": candidate["projectsRevision"],
        "sign_off": STORY_7_1_G6_SIGN_OFF,
    }:
        raise GuardViolation(f"{context} ledger differs from the accepted G-6 candidate")
    if p1r is None:
        raise GuardViolation(f"{context} requires the accepted matching P1R result")
    selected = p1r["selected"]
    matching_inputs = {
        "builds_revision": candidate["platformSelectedBuildsCatalogRevision"],
        "builds_catalog_sha256": candidate["platformSelectedBuildsCatalogSha256"],
        "dapr_runtime_version": candidate["daprRuntime"],
        "dapr_cli_version": candidate["daprCli"],
        "dapr_dotnet_packages_version": candidate["daprDotnetPackages"],
    }
    if any(selected[key] != value for key, value in matching_inputs.items()) or any(
        candidate["rootGitlinks"][f"references/{module}"] != selected["eventstore_revision"]
        for module in ("Hexalith.EventStore", "Hexalith.EventStore.PackageMode")
    ):
        raise GuardViolation(f"{context} G-6 candidate differs from the accepted P1R inputs")
    return candidate


def _validate_story_7_1_successor_p1r(
    receipt_bytes: bytes,
    candidate: dict[str, Any],
    selection: dict[str, Any],
    context: str,
) -> None:
    try:
        p1r = json.loads(receipt_bytes.decode("utf-8"), object_pairs_hook=_unique_json_object)
    except (UnicodeError, json.JSONDecodeError, GuardViolation) as error:
        raise GuardViolation(f"{context} matching source-only P1R is malformed: {error}") from error
    p1r = _mapping(p1r, f"{context} matching source-only P1R")
    if p1r.get("schema") != "hexalith.projects.g6-source-only-p1r-acceptance.v1" or p1r.get("status") != "accepted":
        raise GuardViolation(f"{context} matching source-only P1R must be an accepted v1 receipt")
    if p1r.get("source") != {
        "rootSha": candidate["projectsRevision"],
        "rootGitlinks": candidate["rootGitlinks"],
    }:
        raise GuardViolation(f"{context} matching source-only P1R source differs from G-6 candidate")
    if p1r.get("policySha256") != candidate["policySha256"]:
        raise GuardViolation(f"{context} matching source-only P1R policy digest differs from G-6 candidate")
    expected_catalogs = {
        "projects": {
            "commit": candidate["projectsBuildsCatalogRevision"],
            "sha256": candidate["projectsBuildsCatalogSha256"],
        },
        "platform": {
            "commit": candidate["platformSelectedBuildsCatalogRevision"],
            "sha256": candidate["platformSelectedBuildsCatalogSha256"],
        },
    }
    if p1r.get("catalogs") != expected_catalogs:
        raise GuardViolation(f"{context} matching source-only P1R catalogs differ from G-6 candidate")
    expected_dapr = {
        "cli": candidate["daprCli"],
        "runtime": candidate["daprRuntime"],
        "dotnetPackages": candidate["daprDotnetPackages"],
        "archiveAuthority": selection["archives"]["authority"],
    }
    if p1r.get("dapr") != expected_dapr:
        raise GuardViolation(f"{context} matching source-only P1R Dapr inputs differ from G-6 candidate")
    if p1r.get("evidenceSha256") != candidate["matchingP1r"]["evidenceSha256"]:
        raise GuardViolation(f"{context} matching source-only P1R evidence digest differs from G-6 candidate")
    decisions = _mapping(p1r.get("decisions"), f"{context} matching source-only P1R decisions")
    _exact_keys(decisions, STORY_7_1_G6_SUCCESSOR_P1R_ROLES, f"{context} matching source-only P1R decisions")
    subject = {key: value for key, value in p1r.items() if key != "decisions"}
    for role in STORY_7_1_G6_SUCCESSOR_P1R_ROLES:
        decision = _mapping(decisions[role], f"{context} matching source-only P1R {role}")
        _exact_keys(
            decision,
            ("decision", "approvedBy", "approvedAtUtc", "reference", "subjectSha256"),
            f"{context} matching source-only P1R {role}",
        )
        if decision["decision"] != "approved" or not (
            isinstance(decision["approvedBy"], str) and decision["approvedBy"].strip()
        ) or not (isinstance(decision["reference"], str) and decision["reference"].strip()):
            raise GuardViolation(f"{context} matching source-only P1R {role} requires named approval")
        _validate_utc_timestamp(decision["approvedAtUtc"], f"{context} matching source-only P1R {role}")
        expected_digest = _canonical_json_sha256({"role": role, "subject": subject})
        if decision["subjectSha256"] != expected_digest:
            raise GuardViolation(f"{context} matching source-only P1R {role} subject digest differs")


def _validate_story_7_1_governed(
    sprint: dict[str, Any], p1r: dict[str, Any] | None, workspace_root: Path, *, v7: bool
) -> tuple[dict[str, Any], ...] | None:
    """Validate candidate-only G-6 acceptance without qualifying this checkout."""

    context = "governed Story 7.1"
    governed = _mapping(sprint.get("story_7_1_governed"), context)
    if governed == {
        "status": "gated",
        "matching_g6": "pending",
        "dapr_runtime_version": SELECTED_TUPLE["dapr_runtime_version"],
    }:
        return None
    if not v7:
        raise GuardViolation(f"{context} requires matching G-6 on Dapr runtime 1.19.2")
    p1r_metadata = _mapping(sprint.get("p1r_current_revalidation"), "p1r_current_revalidation")
    if p1r is None or p1r_metadata.get("usable_as_prerequisite") is not True:
        raise GuardViolation(f"{context} requires the accepted matching P1R result")
    if "story_7_1_entry" not in sprint:
        raise GuardViolation(f"{context} requires the accepted isolated entry prerequisites")

    resolved_root = workspace_root.resolve()
    artifacts_root = resolved_root / P2_ARTIFACTS_DIR
    if governed.get("sign_off") == STORY_7_1_G6_SIGN_OFF:
        return (_validate_story_7_1_legacy_candidate(governed, p1r, artifacts_root, context),)

    # Bind each revision to its own receipts, even when the selection and gitlinks match.
    primary = dict(governed)
    preserved = primary.pop("preserved_candidates", None)
    if primary.get("sign_off") == STORY_7_1_G6_MERGE_SIGN_OFF:
        if not isinstance(preserved, list) or len(preserved) != 2:
            raise GuardViolation(f"{context} must preserve the accepted 5a42aabc and d29c3433 G-6 candidates")
        previous, legacy = preserved
        merge = _validate_story_7_1_successor_candidate(
            primary, STORY_7_1_G6_MERGE_SIGN_OFF, STORY_7_1_G6_MERGE_P1R, resolved_root, context
        )
        candidates = [merge]
    elif primary.get("sign_off") == STORY_7_1_G6_SUCCESSOR_SIGN_OFF:
        # The previous ledger can still authorize its two original revisions only.
        if not isinstance(preserved, list) or len(preserved) != 1:
            raise GuardViolation(f"{context} must preserve the accepted 5a42aabc G-6 candidate")
        previous, legacy = primary, preserved[0]
        candidates = []
    else:
        raise GuardViolation(f"{context} requires matching G-6 sign-off for an accepted candidate")

    candidates.append(_validate_story_7_1_successor_candidate(
        _mapping(previous, f"{context} d29c3433 candidate"),
        STORY_7_1_G6_SUCCESSOR_SIGN_OFF, STORY_7_1_G6_SUCCESSOR_P1R, resolved_root, context,
    ))
    candidates.append(_validate_story_7_1_legacy_candidate(
        _mapping(legacy, f"{context} preserved candidate"), p1r, artifacts_root, f"{context} preserved candidate"
    ))
    return tuple(candidates)


def _validate_story_7_1_successor_candidate(
    entry: dict[str, Any],
    sign_off: dict[str, str],
    matching_p1r: dict[str, str],
    resolved_root: Path,
    context: str,
) -> dict[str, Any]:
    artifacts_root = resolved_root / P2_ARTIFACTS_DIR
    if entry.get("sign_off") != sign_off:
        raise GuardViolation(f"{context} requires matching G-6 sign-off for an accepted candidate")
    if entry.get("selection") != STORY_7_1_G6_SUCCESSOR_SELECTION:
        raise GuardViolation(f"{context} successor selection differs from the accepted input")
    if entry.get("matching_p1r") != matching_p1r:
        raise GuardViolation(f"{context} matching source-only P1R differs from the accepted input")

    receipt = _read_digest_bound_artifact(sign_off, artifacts_root, f"{context} successor G-6 sign-off")
    candidate = json.loads(receipt, object_pairs_hook=_unique_json_object)["candidate"]
    selection_bytes = _read_digest_bound_artifact(
        STORY_7_1_G6_SUCCESSOR_SELECTION, resolved_root, f"{context} successor selection"
    )
    selection = json.loads(selection_bytes, object_pairs_hook=_unique_json_object)
    policy_bytes = _read_digest_bound_artifact(
        selection.get("policy"), resolved_root, f"{context} successor policy"
    )
    policy = json.loads(policy_bytes, object_pairs_hook=_unique_json_object)
    successor_p1r_bytes = _read_digest_bound_artifact(
        matching_p1r, artifacts_root, f"{context} matching source-only P1R"
    )
    if entry != {
        "status": "candidate-only",
        "matching_g6": "accepted-exact-candidate",
        "dapr_runtime_version": candidate["daprRuntime"],
        "projects_revision": candidate["projectsRevision"],
        "selection": STORY_7_1_G6_SUCCESSOR_SELECTION,
        "matching_p1r": matching_p1r,
        "sign_off": sign_off,
    }:
        raise GuardViolation(f"{context} ledger differs from the accepted G-6 successor candidate")

    if (
        selection.get("schema") != "hexalith.projects.g6-successor-selection.v1"
        or selection.get("mode") != "governed"
        or selection.get("executionScope") != "ci"
        or selection.get("policy") != {"path": candidate["policyPath"], "sha256": candidate["policySha256"]}
        or selection.get("buildsExecutionSha") != candidate["buildsExecutionSha"]
        or selection.get("controlPlaneBase") != candidate["controlPlaneBase"]
        or selection.get("catalogs", {}).get("projects")
        != {"commit": candidate["projectsBuildsCatalogRevision"], "sha256": candidate["projectsBuildsCatalogSha256"]}
        or selection.get("catalogs", {}).get("platform")
        != {
            "commit": candidate["platformSelectedBuildsCatalogRevision"],
            "sha256": candidate["platformSelectedBuildsCatalogSha256"],
        }
        or selection.get("archives", {}).get("authority", {}).get("commit") != candidate["archiveAuthorityCommit"]
        or selection.get("archives", {}).get("authority", {}).get("sha256") != candidate["archiveAuthoritySha256"]
        or candidate.get("selectionPath") != STORY_7_1_G6_SUCCESSOR_SELECTION["path"]
        or candidate.get("selectionSha256") != STORY_7_1_G6_SUCCESSOR_SELECTION["sha256"]
        or candidate.get("matchingP1r", {}).get("path") != matching_p1r["path"]
        or candidate.get("matchingP1r", {}).get("sha256") != matching_p1r["sha256"]
        or policy.get("approval", {}).get("tupleSha256") != candidate["tupleSha256"]
        or policy.get("tuple", {}).get("daprRuntime") != candidate["daprRuntime"]
        or policy.get("tuple", {}).get("daprCli") != candidate["daprCli"]
        or policy.get("tuple", {}).get("daprDotnetPackages") != candidate["daprDotnetPackages"]
    ):
        raise GuardViolation(f"{context} successor G-6 candidate differs from its selection or policy")

    _validate_story_7_1_successor_p1r(successor_p1r_bytes, candidate, selection, context)
    return candidate


def _checkout_git(checkout: Path, *args: str) -> str:
    try:
        result = subprocess.run(
            ["git", "-C", str(checkout), "-c", "core.fsmonitor=false", *args],
            check=True,
            capture_output=True,
            text=True,
            env={**os.environ, "GIT_NO_REPLACE_OBJECTS": "1", "GIT_OPTIONAL_LOCKS": "0"},
        )
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        raise GuardViolation(f"governed Story 7.1 cannot verify source checkout with git {args[0]}") from error
    return result.stdout


def _validate_story_7_1_checkout(checkout: Path, candidates: tuple[dict[str, Any], ...]) -> None:
    """Check a real source checkout, independently of the v7 authority workspace."""

    context = "governed Story 7.1"
    checkout = checkout.resolve()
    root, revision = _checkout_git(checkout, "rev-parse", "--show-toplevel", "HEAD").splitlines()
    if Path(root).resolve() != checkout:
        raise GuardViolation(f"{context} requires a Projects checkout root")
    by_revision = {candidate["projectsRevision"]: candidate for candidate in candidates}
    candidate = by_revision.get(revision)
    if candidate is None:
        expected = ", ".join(by_revision)
        raise GuardViolation(f"{context} requires qualified Projects revision {expected}; checkout is {revision}")

    expected_links = candidate["rootGitlinks"]
    gitlinks = {}
    for entry in _checkout_git(checkout, "ls-tree", "-rz", "HEAD").split("\0"):
        if entry.startswith("160000 commit "):
            metadata, path = entry.split("\t", 1)
            gitlinks[path] = metadata.split()[2]
    if gitlinks != expected_links:
        raise GuardViolation(f"{context} committed root gitlinks differ from the qualified candidate")

    checked_out = {}
    for line in _checkout_git(checkout, "submodule", "status").splitlines():
        if line.startswith(" "):
            commit, path, *_ = line.split()
            checked_out[path] = commit
    if checked_out != expected_links:
        mismatches = ", ".join(sorted(path for path in expected_links if checked_out.get(path) != expected_links[path]))
        raise GuardViolation(f"{context} requires every root submodule checked out at its qualified gitlink: {mismatches}")
    # These index flags can hide source changes from Git status.
    for repository in (checkout, *(checkout / path for path in expected_links)):
        files = _checkout_git(repository, "ls-files", "-vz").split("\0")
        if any(entry.startswith("S ") or entry[:1].islower() for entry in files):
            raise GuardViolation(f"{context} cannot use skip-worktree or assume-unchanged source files")
    if _checkout_git(checkout, "status", "--porcelain=v1", "--untracked-files=all", "--ignore-submodules=none"):
        raise GuardViolation(f"{context} requires a clean qualified Projects checkout and root submodules")


def _unique_json_object(pairs: list[tuple[str, Any]]) -> dict[str, Any]:
    result: dict[str, Any] = {}
    for key, value in pairs:
        if key in result:
            raise GuardViolation(f"duplicate JSON key: {key}")
        result[key] = value
    return result


def _load_acceptance_record(
    path: Path, *, label: str = "acceptance record"
) -> dict[str, Any] | None:
    if not os.path.lexists(path):
        return None
    if path.is_symlink():
        raise GuardViolation(f"{label} path must not be a symlink")
    if not path.is_file():
        raise GuardViolation(f"{label} path is not a regular file")
    try:
        with path.open(encoding="utf-8") as stream:
            value = json.load(stream, object_pairs_hook=_unique_json_object)
    except (OSError, UnicodeError, json.JSONDecodeError, GuardViolation) as error:
        raise GuardViolation(f"malformed {label}: {error}") from error
    if not isinstance(value, dict):
        raise GuardViolation(f"malformed {label}: root must be an object")
    return value


def _validate_utc_timestamp(timestamp: Any, context: str) -> None:
    if not isinstance(timestamp, str):
        raise GuardViolation(f"{context} must be a string")
    try:
        parsed = datetime.strptime(timestamp, "%Y-%m-%dT%H:%M:%SZ")
    except ValueError as error:
        raise GuardViolation(f"{context} is not canonical UTC") from error
    if parsed.strftime("%Y-%m-%dT%H:%M:%SZ") != timestamp:
        raise GuardViolation(f"{context} is not canonical UTC")


def _validate_acceptance_record(record: dict[str, Any], workspace_root: Path) -> None:
    _exact_keys(
        record,
        ("schema", "selected", "rollback", "timestamp_utc", "decisions"),
        "acceptance record",
    )
    if record["schema"] != ACCEPTANCE_SCHEMA:
        raise GuardViolation("acceptance record schema is unsupported")
    selected = _mapping(record["selected"], "acceptance record selected")
    if selected != SELECTED_TUPLE:
        raise GuardViolation("acceptance record selected coordinate mismatch")
    if record["rollback"] is not None:
        raise GuardViolation("acceptance record rollback must be null under AD-17 forward recovery")

    _validate_utc_timestamp(record["timestamp_utc"], "acceptance record timestamp_utc")

    artifacts_root = workspace_root.resolve() / ACCEPTANCE_RECORD_RELATIVE_PATH.parent
    packet = _read_digest_bound_artifact(
        {"path": P1R_OWNER_PACKET, "sha256": P1R_OWNER_PACKET_SHA256},
        artifacts_root,
        "P1R owner decision and qualification evidence",
    )
    approved = json.loads(packet, object_pairs_hook=_unique_json_object)["proposed_fixed_record"]
    if selected != approved["selected"]:
        raise GuardViolation("acceptance record selected coordinates differ from the owner packet")
    if record["timestamp_utc"] != approved["timestamp_utc"]:
        raise GuardViolation("acceptance record timestamp_utc differs from the owner decision")

    decisions = _mapping(record["decisions"], "acceptance record decisions")
    _exact_keys(decisions, ACCEPTED_ROLES, "acceptance record decisions")
    for role in ACCEPTED_ROLES:
        decision = _mapping(decisions[role], f"decision for {role}")
        _exact_keys(
            decision,
            ("decision", "approver", "decided_at_utc", "decision_reference", "record", "selected"),
            f"decision for {role}",
        )
        if decision["decision"] != "accept":
            raise GuardViolation(f"invalid decision for {role}: expected accept")
        if decision["approver"] != approved["decisions"][role]["approver"]:
            raise GuardViolation(f"invalid approver for {role}")
        if decision["decided_at_utc"] != approved["decisions"][role]["decided_at_utc"]:
            raise GuardViolation(f"invalid decision timestamp for {role}")
        if decision["decision_reference"] != approved["decisions"][role]["decision_reference"]:
            raise GuardViolation(f"invalid decision evidence reference for {role}")
        if decision["record"] != ACCEPTANCE_RECORD_RELATIVE_PATH.as_posix():
            raise GuardViolation(f"invalid record path for {role}")
        if decision["selected"] != SELECTED_REFERENCE:
            raise GuardViolation(f"invalid selected tuple reference for {role}")

    _read_digest_bound_artifact(
        {"path": P1R_V1_ARCHIVE, "sha256": P1R_V1_ARCHIVE_SHA256},
        artifacts_root,
        "historical P1R v1 acceptance",
    )


def _artifact_path(artifacts_root: Path, value: Any, context: str) -> Path:
    if not isinstance(value, str) or not value or "\\" in value:
        raise GuardViolation(f"{context} requires a relative artifact path")
    relative = Path(value)
    if relative.anchor or ".." in relative.parts or relative.as_posix() != value:
        raise GuardViolation(f"{context} requires a relative artifact path")
    path = artifacts_root / relative
    try:
        resolved = path.resolve(strict=True)
    except (OSError, RuntimeError, ValueError) as error:
        raise GuardViolation(f"{context} artifact cannot be resolved: {error}") from error
    if resolved != path or not path.is_file():
        raise GuardViolation(f"{context} requires a regular file without symlinks")
    return path


def _read_digest_bound_artifact(value: Any, artifacts_root: Path, context: str) -> bytes:
    artifact = _mapping(value, context)
    _exact_keys(artifact, ("path", "sha256"), context)
    path = _artifact_path(artifacts_root, artifact["path"], context)
    try:
        data = path.read_bytes()
    except OSError as error:
        raise GuardViolation(f"{context} artifact cannot be read: {error}") from error
    if not data or hashlib.sha256(data).hexdigest() != artifact["sha256"]:
        raise GuardViolation(f"{context} artifact is empty or its SHA-256 differs")
    return data


def _validate_p2_revision(revision: Any, context: str) -> None:
    if not isinstance(revision, str) or not re.fullmatch(r"[0-9a-f]{40}", revision):
        raise GuardViolation(f"{context} requires a full commit revision")


def _validate_p2_run(run: dict[str, Any], artifacts_root: Path, context: str) -> None:
    commands = run["commands"]
    if not isinstance(commands, list) or not commands or not all(
        isinstance(command, str) and command.strip() for command in commands
    ):
        raise GuardViolation(f"{context} requires recorded verification commands")
    if run["result"] != "passed":
        raise GuardViolation(f"{context} requires a passing result")
    receipts = run["receipts"]
    if not isinstance(receipts, list) or not receipts:
        raise GuardViolation(f"{context} requires retained native receipts")
    for receipt in receipts:
        _read_digest_bound_artifact(receipt, artifacts_root, f"{context} receipt")


def _validate_p2_pin(pin: dict[str, Any], artifacts_root: Path) -> None:
    context = "7.1-P2 capability pin"
    _exact_keys(pin, ("schema", "package", "qualification", "decisions"), context)
    if pin["schema"] != P2_PIN_SCHEMA or pin["package"] != P2_ACTION_ID:
        raise GuardViolation(f"{context} has an unsupported schema or package")

    qualification = _mapping(pin["qualification"], f"{context} qualification")
    _exact_keys(
        qualification, ("owners", "contractVersions", "persistedCases", "rollback"),
        f"{context} qualification",
    )
    versions_context = f"{context} contract versions"
    contracts = _mapping(qualification["contractVersions"], versions_context)
    _exact_keys(contracts, tuple(P2_CONTRACT_OWNERS), versions_context)
    for contract, version in contracts.items():
        if not isinstance(version, str) or not version.strip():
            raise GuardViolation(f"{context} {contract} requires a contract version")

    owners = _mapping(qualification["owners"], f"{context} owners")
    _exact_keys(owners, P2_OWNERS, f"{context} owners")
    for owner in P2_OWNERS:
        owner_context = f"{context} {owner} capability"
        source = _mapping(owners[owner], owner_context)
        _exact_keys(source, ("revision", "record"), owner_context)
        _validate_p2_revision(source["revision"], owner_context)
        data = _read_digest_bound_artifact(source["record"], artifacts_root, f"{owner_context} record")
        try:
            record = json.loads(data.decode("utf-8"), object_pairs_hook=_unique_json_object)
        except (UnicodeError, json.JSONDecodeError, GuardViolation) as error:
            raise GuardViolation(f"malformed {owner_context} record: {error}") from error
        record = _mapping(record, f"{owner_context} record")
        if record.get("owner") != owner or record.get("selectedRevision") != source["revision"]:
            raise GuardViolation(f"{owner_context} record owner or revision differs")
        if owner == "Folders" and record.get("contract") != contracts["folderProvisioning"]:
            raise GuardViolation(f"{owner_context} record contract differs")
        _read_digest_bound_artifact(record.get("scope"), artifacts_root, f"{owner_context} scope")
        for field, reference in record.items():
            if field != "scope" and isinstance(reference, dict) and set(reference) == {"path", "sha256"}:
                _read_digest_bound_artifact(reference, artifacts_root, f"{owner_context} {field}")

    cases = _mapping(qualification["persistedCases"], f"{context} persisted cases")
    _exact_keys(cases, P2_PERSISTED_CASES, f"{context} persisted cases")
    for case, value in cases.items():
        case_context = f"{context} persisted {case}"
        run = _mapping(value, case_context)
        fields = ("commands", "result", "receipts")
        if case == "compensation":
            fields += ("disposition",)
        _exact_keys(run, fields, case_context)
        if case == "compensation" and run["disposition"] not in (
            "retain", "approved-idempotent-command",
        ):
            raise GuardViolation(f"{case_context} requires an explicit compensation disposition")
        _validate_p2_run(run, artifacts_root, case_context)

    rollbacks = _mapping(qualification["rollback"], f"{context} rollback")
    _exact_keys(rollbacks, tuple(P2_CONTRACT_OWNERS), f"{context} rollback")
    for contract, contract_owners in P2_CONTRACT_OWNERS.items():
        rollback_context = f"{context} {contract} rollback"
        run = _mapping(rollbacks[contract], rollback_context)
        _exact_keys(run, ("revisions", "commands", "result", "receipts"), rollback_context)
        revisions = _mapping(run["revisions"], rollback_context)
        _exact_keys(revisions, contract_owners, f"{rollback_context} revisions")
        for owner, revision in revisions.items():
            _validate_p2_revision(revision, f"{rollback_context} {owner}")
        _validate_p2_run(run, artifacts_root, rollback_context)

    # Bind all approvals to the same owner revisions, contract versions, and evidence bytes.
    approved_bytes = json.dumps(
        qualification, sort_keys=True, separators=(",", ":"), ensure_ascii=True
    ).encode("ascii")
    qualification_sha256 = hashlib.sha256(approved_bytes).hexdigest()
    decisions = _mapping(pin["decisions"], f"{context} decisions")
    _exact_keys(decisions, P2_APPROVAL_ROLES, f"{context} decisions")
    for role in P2_APPROVAL_ROLES:
        decision_context = f"{context} decision for {role}"
        data = _read_digest_bound_artifact(decisions[role], artifacts_root, decision_context)
        try:
            record = json.loads(data.decode("utf-8"), object_pairs_hook=_unique_json_object)
        except (UnicodeError, json.JSONDecodeError, GuardViolation) as error:
            raise GuardViolation(f"malformed {decision_context}: {error}") from error
        decision = _mapping(record, decision_context)
        _exact_keys(
            decision,
            ("role", "decision", "approver", "timestampUtc", "qualificationSha256"),
            decision_context,
        )
        if decision["role"] != role:
            raise GuardViolation(f"{decision_context} role differs")
        approver = decision["approver"]
        if decision["decision"] != "accepted" or not (
            isinstance(approver, str) and approver.strip()
        ):
            raise GuardViolation(f"{decision_context} requires named acceptance")
        _validate_utc_timestamp(decision["timestampUtc"], f"{decision_context} timestampUtc")
        if decision["qualificationSha256"] != qualification_sha256:
            raise GuardViolation(f"{decision_context} qualification SHA-256 differs")


def _validate_p2_action(
    action: dict[str, Any], expected_epic: int, workspace_root: Path
) -> None:
    if action.get("epic") != expected_epic:
        raise GuardViolation(f"7.1-P2 must remain an Epic {expected_epic} action item")
    status = action.get("status")
    if status == "open":
        if "projects_evidence_pin" in action:
            raise GuardViolation("7.1-P2 can link its capability pin only when done")
        return
    if status != "done":
        raise GuardViolation("7.1-P2 status must be open or done")
    if action.get("projects_evidence_pin") != P2_PIN_PATH:
        raise GuardViolation("7.1-P2 done requires the fixed capability pin link")
    artifacts_root = workspace_root.resolve() / P2_ARTIFACTS_DIR
    context = "7.1-P2 capability pin"
    path = _artifact_path(artifacts_root, P2_PIN_PATH, context)
    pin = _load_acceptance_record(path, label=context)
    if pin is None:
        raise GuardViolation(f"{context} is missing")
    _validate_p2_pin(pin, artifacts_root)


def _frontmatter_lines(text: str, source: str) -> list[str]:
    """Return the delimited frontmatter lines without parsing Markdown as YAML."""

    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        raise GuardViolation(f"{source} is missing YAML frontmatter")
    try:
        end = next(index for index, line in enumerate(lines[1:], 1) if line.strip() == "---")
    except StopIteration as error:
        raise GuardViolation(f"{source} has unterminated YAML frontmatter") from error
    return lines[1:end]


def _named_markdown_field(
    lines: list[str], field: str, context: str, *, indent: int = 0
) -> str:
    prefix = f"{' ' * indent}{field}:"
    matches = [line[len(prefix) :].strip() for line in lines if line.startswith(prefix)]
    if len(matches) != 1 or not matches[0]:
        raise GuardViolation(f"{context} must contain exactly one non-empty {field} field")
    return matches[0]


def _markdown_section(lines: list[str], section: str, source: str) -> list[str]:
    starts = [index for index, line in enumerate(lines) if line == f"{section}:"]
    if len(starts) != 1:
        raise GuardViolation(f"{source} must contain exactly one {section} section")
    start = starts[0]
    end = next(
        (
            index
            for index in range(start + 1, len(lines))
            if lines[index] and not lines[index].startswith(" ")
        ),
        len(lines),
    )
    return lines[start + 1 : end]


def _markdown_mapping(lines: list[str], context: str) -> dict[str, str]:
    result: dict[str, str] = {}
    for line in lines:
        match = re.fullmatch(r"  ([a-z][a-z0-9_]*): ([A-Za-z0-9][A-Za-z0-9.-]*)", line)
        if match is None or match.group(1) in result:
            raise GuardViolation(f"{context} must contain only unique named fields")
        result[match.group(1)] = match.group(2)
    return result


def _markdown_inline_list(value: str, context: str) -> tuple[str, ...]:
    match = re.fullmatch(r"\[([^\[\]]+)\]", value)
    if match is None:
        raise GuardViolation(f"{context} must be an inline list")
    items = tuple(item.strip() for item in match.group(1).split(","))
    if not all(items) or len(items) != len(set(items)):
        raise GuardViolation(f"{context} must contain unique non-empty items")
    return items


def _p0_fields(markdown: str, source: str) -> dict[str, Any]:
    """Extract only the explicitly guarded P0 fields from Markdown frontmatter."""

    lines = _frontmatter_lines(markdown, source)
    stage_lines = _markdown_section(lines, "p1r_stage_1", source)
    capability_lines = _markdown_section(lines, "capability_status", source)
    return {
        "source_action_status": _named_markdown_field(
            lines, "source_action_status", source
        ),
        "status": _named_markdown_field(lines, "status", source),
        "owner_execution_status": _named_markdown_field(
            lines, "owner_execution_status", source
        ),
        "capability_status": _markdown_mapping(
            capability_lines, f"{source} capability_status"
        ),
        "blocked_by": _markdown_inline_list(
            _named_markdown_field(lines, "blocked_by", source),
            f"{source} blocked_by",
        ),
        "p1r_stage_1": {
            "status": _named_markdown_field(
                stage_lines, "status", f"{source} p1r_stage_1", indent=2
            ),
            "acceptance_record": _named_markdown_field(
                stage_lines,
                "acceptance_record",
                f"{source} p1r_stage_1",
                indent=2,
            ),
            "qualification_manifest_sha256": _named_markdown_field(
                stage_lines, "qualification_manifest_sha256", f"{source} p1r_stage_1", indent=2
            ),
        },
    }


def _deferred_entry(markdown: str, entry_id: int) -> list[str]:
    lines = markdown.splitlines()
    heading = re.compile(rf"^### DW-{entry_id}:")
    starts = [index for index, line in enumerate(lines) if heading.match(line)]
    if len(starts) != 1:
        raise GuardViolation(f"deferred-work must contain exactly one DW-{entry_id}")
    start = starts[0]
    end = next(
        (index for index in range(start + 1, len(lines)) if lines[index].startswith("### DW-")),
        len(lines),
    )
    return lines[start + 1 : end]


def _deferred_status(markdown: str, entry_id: int, *, closure_date: str | None = None) -> str:
    """Read a DW status as Markdown fields without treating Markdown as YAML."""

    fields = [
        line for line in _deferred_entry(markdown, entry_id)
        if re.match(r"^\s*status\s*:", line)
    ]
    if len(fields) != 1:
        raise GuardViolation(f"DW-{entry_id} must contain exactly one status field")
    if closure_date is not None and fields[0] == f"status: done {closure_date}":
        return "done"
    match = re.fullmatch(r"status:\s*([A-Za-z][A-Za-z-]*)\s*", fields[0])
    if match is None:
        raise GuardViolation(f"DW-{entry_id} status field must have one canonical value")
    return match.group(1)


def _validate_story_7_1_entry(
    sprint: dict[str, Any],
    production: dict[str, str],
    deferred_work: str | None,
    workspace_root: Path,
) -> None:
    """Accept the owner-approved Story 7.1 entry transition at its qualified inputs."""

    context = "Story 7.1 entry"
    metadata = _mapping(sprint["story_7_1_entry"], context)
    if metadata != {"result": "READY", "record": (P2_ARTIFACTS_DIR / STORY_7_1_ENTRY_PATH).as_posix()}:
        raise GuardViolation(f"{context} requires READY and the fixed acceptance record link")
    artifacts_root = workspace_root.resolve() / P2_ARTIFACTS_DIR
    path = _artifact_path(artifacts_root, STORY_7_1_ENTRY_PATH, context)
    record = _load_acceptance_record(path, label=context)
    if record is None:
        raise GuardViolation(f"{context} acceptance record is missing")
    _exact_keys(
        record,
        ("schema", "story", "scope", "result", "timestamp_utc", "candidate", "decisions"),
        context,
    )
    if (record["schema"], record["story"], record["scope"], record["result"]) != (
        STORY_7_1_ENTRY_SCHEMA, "7.1", STORY_7_1_ENTRY_SCOPE, "READY"
    ):
        raise GuardViolation(f"{context} record must explicitly accept isolated SDK writer entry")
    if record["candidate"] != STORY_7_1_ENTRY_CANDIDATE:
        raise GuardViolation(f"{context} qualified candidate differs from the approved inputs")
    _validate_utc_timestamp(record["timestamp_utc"], f"{context} timestamp_utc")
    if record["timestamp_utc"] < STORY_7_1_EVIDENCE_COMPLETED_UTC:
        raise GuardViolation(f"{context} decision predates the qualified evidence")

    decisions = _mapping(record["decisions"], f"{context} decisions")
    _exact_keys(decisions, STORY_7_1_ENTRY_ROLES, f"{context} decisions")
    for role in STORY_7_1_ENTRY_ROLES:
        decision_context = f"{context} decision for {role}"
        decision = _mapping(decisions[role], decision_context)
        _exact_keys(decision, ("decision", "approver", "candidate"), decision_context)
        if decision["decision"] != "accept" or decision["candidate"] != "#/candidate":
            raise GuardViolation(f"{decision_context} must accept the exact candidate")
        if decision["approver"] != STORY_7_1_ENTRY_APPROVER:
            raise GuardViolation(f"{decision_context} requires the authorized approver")

    actions = _action_map(sprint)
    if production.get(STORY_6_7_KEY) != "done":
        raise GuardViolation(f"{context} requires Story 6.7 done")
    for package in ("7.1-P1", P2_ACTION_ID):
        if actions[package].get("status") != "done":
            raise GuardViolation(f"{context} requires {package} done")
        if actions[package].get("projects_evidence_pin") != STORY_7_1_PREREQUISITE_RECEIPTS[package]["path"]:
            raise GuardViolation(f"{context} requires the accepted {package} evidence pin")
    if deferred_work is None:
        raise GuardViolation(f"{context} requires the deferred-work ledger")
    for entry_id in (63, 100):
        if _deferred_status(deferred_work, entry_id, closure_date="2026-11-28") != "done":
            raise GuardViolation(f"{context} requires DW-{entry_id} done")

    candidate = record["candidate"]
    for name, receipt in candidate["prerequisite_receipts"].items():
        _read_digest_bound_artifact(receipt, artifacts_root, f"{context} {name} receipt")
    for name, receipt in candidate["supplemental_receipts"].items():
        data = _read_digest_bound_artifact(receipt, artifacts_root, f"{context} {name} receipt")
        if name == "overlay":
            try:
                overlay = gzip.decompress(data)
            except (OSError, EOFError) as error:
                raise GuardViolation(f"{context} overlay archive cannot be read") from error
            if hashlib.sha256(overlay).hexdigest() != candidate["overlay_sha256"]:
                raise GuardViolation(f"{context} overlay archive differs from the approved overlay")


def _validate_story_7_1_source_closure(
    sprint: dict[str, Any], workspace_root: Path
) -> None:
    """Verify bounded SDK-writer source closure for Story 7.1 without relaxing release gates."""

    context = "Story 7.1 source closure"
    metadata = _mapping(sprint.get("story_7_1_source_closure"), context)
    expected_record = (P2_ARTIFACTS_DIR / STORY_7_1_SOURCE_CLOSURE_RECEIPT["path"]).as_posix()
    if metadata != {
        "scope": "bounded-sdk-writer-source-slice",
        "status": "done",
        "record": expected_record,
        "sha256": STORY_7_1_SOURCE_CLOSURE_RECEIPT["sha256"],
    }:
        raise GuardViolation(f"{context} ledger differs from the approved source-closure receipt")
    artifacts_root = workspace_root.resolve() / P2_ARTIFACTS_DIR
    raw = _read_digest_bound_artifact(STORY_7_1_SOURCE_CLOSURE_RECEIPT, artifacts_root, context)
    try:
        receipt = json.loads(raw.decode("utf-8"), object_pairs_hook=_unique_json_object)
    except (UnicodeError, json.JSONDecodeError, GuardViolation) as error:
        raise GuardViolation(f"{context} receipt is malformed: {error}") from error
    receipt = _mapping(receipt, f"{context} receipt")
    decision = _mapping(receipt.get("decision"), f"{context} receipt decision")
    if (
        receipt.get("schema") != "hexalith.projects.7-1-source-closure.v1"
        or receipt.get("story") != "7.1"
        or receipt.get("scope") != "bounded-sdk-writer-source-slice"
        or decision.get("status") != "accepted"
        or decision.get("approver") != STORY_7_1_ENTRY_APPROVER
    ):
        raise GuardViolation(f"{context} receipt lacks approved bounded source-closure acceptance")


def _validate_read_dependencies(sprint: dict[str, Any], deferred_work: str) -> None:
    """Keep the Web consumer behind accepted reads and its ordinary prerequisites."""

    development = sprint["development_status"]
    dw1_status = _deferred_status(deferred_work, 1)
    if dw1_status not in {"open", "done"}:
        raise GuardViolation("DW-1 must remain open or done")
    web_advances = development[STORY_6_5_KEY] != "blocked"
    if dw1_status == "done" or web_advances:
        dependencies = (
            ("6.1", STORY_6_1_KEY),
            ("6.2", "6-2-retrieve-conversation-start-setup-with-admission-truth"),
            ("6.3", "6-3-retrieve-assembled-project-context-through-supported-read-models"),
            ("6.4", STORY_6_4_KEY),
        )
        missing = [story for story, key in dependencies if development.get(key) != "done"]
        if missing:
            raise GuardViolation("Story 6.5 / DW-1 requires done Story " + ", ".join(missing))
    if web_advances and dw1_status != "done":
        raise GuardViolation("Story 6.5 progression requires DW-1 done")


def _validate_cli_read_dependencies(sprint: dict[str, Any], deferred_work: str) -> None:
    """Keep the CLI read surface behind the landed Contracts split (2026-11-15 D1)."""

    development = sprint["development_status"]
    if development[STORY_6_6_KEY] == "backlog":
        return
    if development[STORY_6_8_KEY] != "done":
        raise GuardViolation("Story 6.6 progression requires done Story 6.8")
    if _deferred_status(deferred_work, 55) != "done":
        raise GuardViolation("Story 6.6 progression requires DW-55 done")


def _validate_closure_boundary(
    sprint: dict[str, Any],
    deferred_work: str,
    p0_frontmatter: dict[str, Any],
    accepted: bool,
    workspace_root: Path,
) -> None:
    expected_gate_status = "done" if accepted else "open"
    actions = _action_map(sprint)
    for item_id, (expected_epic, configured_status) in ACTION_STATUSES.items():
        action = actions[item_id]
        if item_id == P2_ACTION_ID:
            _validate_p2_action(action, expected_epic, workspace_root)
            continue
        expected_status = expected_gate_status if item_id == "6.1-P1R" else configured_status
        if action.get("epic") != expected_epic or action.get("status") != expected_status:
            raise GuardViolation(
                f"action item {item_id} must remain Epic {expected_epic} / {expected_status}"
            )

    p0_stages = _mapping(actions["6.1-P0"].get("stage_status"), "6.1-P0.stage_status")
    _exact_keys(
        p0_stages,
        ("stage_1_p1r_baseline", "stages_2_through_7"),
        "6.1-P0.stage_status",
    )
    if p0_stages["stage_1_p1r_baseline"] != expected_gate_status:
        raise GuardViolation("6.1-P0 Stage 1 must transition atomically with P1R")
    if p0_stages["stages_2_through_7"] != "open":
        raise GuardViolation("6.1-P0 stages 2 through 7 must remain open")

    if p0_frontmatter.get("source_action_status") != "open":
        raise GuardViolation("P0 source action must remain open")
    if p0_frontmatter.get("status") != "handed-off":
        raise GuardViolation("P0 artifact must remain handed-off")
    if p0_frontmatter.get("owner_execution_status") != "in-progress":
        raise GuardViolation("P0 owner execution must remain in-progress")
    if p0_frontmatter.get("capability_status") != P0_CAPABILITY_STATUS:
        raise GuardViolation("P0 capability_status must remain at the current boundary")
    expected_blockers = P0_BLOCKED_BY if accepted else ("usable-p1r", *P0_BLOCKED_BY)
    if p0_frontmatter.get("blocked_by") != expected_blockers:
        raise GuardViolation("P0 blocked_by must remain at the current boundary")
    p0_stage = _mapping(p0_frontmatter.get("p1r_stage_1"), "P0 p1r_stage_1")
    if p0_stage.get("status") != expected_gate_status:
        raise GuardViolation("P0 artifact Stage 1 must transition atomically with P1R")
    if p0_stage.get("acceptance_record") != ACCEPTANCE_RECORD_RELATIVE_PATH.as_posix():
        raise GuardViolation("P0 artifact must name the fixed P1R acceptance record")
    manifest_sha256 = SELECTED_TUPLE["qualification_manifest_sha256"]
    if p0_stage["qualification_manifest_sha256"] != manifest_sha256:
        raise GuardViolation("P0 Stage 1 must bind the selected P1R qualification manifest")

    for entry_id in (35, 68):
        actual = _deferred_status(deferred_work, entry_id)
        if actual != expected_gate_status:
            raise GuardViolation(f"DW-{entry_id} must be {expected_gate_status}; found {actual}")
        if accepted:
            digest = _named_markdown_field(
                _deferred_entry(deferred_work, entry_id), "qualification_manifest_sha256", f"DW-{entry_id}"
            )
            if digest != manifest_sha256:
                raise GuardViolation(f"DW-{entry_id} must bind the selected P1R qualification manifest")


def _validate_optional_readiness_metadata(
    sprint: dict[str, Any], record: dict[str, Any] | None, *, governed_g6_accepted: bool = False
) -> None:
    """Keep optional planning summaries consistent without accepting future candidates."""

    def require_flag(metadata: dict[str, Any], field: str, expected: bool, context: str) -> None:
        if field in metadata and metadata[field] is not expected:
            raise GuardViolation(f"{context}.{field} must be {str(expected).lower()}")

    actions = _action_map(sprint)
    require_flag(actions["6.1-P1R"], "current_candidate_usable", record is not None, "6.1-P1R")
    require_flag(actions["6.1-P1R-remediation"], "current_candidate_usable", False, "6.1-P1R-remediation")

    if "qualification_gates" in sprint:
        gates = _mapping(sprint["qualification_gates"], "qualification_gates")
        if "G-6" in gates:
            g6 = _mapping(gates["G-6"], "qualification_gates.G-6")
            statuses = dict.fromkeys(("status", "current_checkout_status"), "pending-matching-story-7-1")
            if governed_g6_accepted:
                statuses = {
                    "status": "accepted-for-exact-story-7-1-candidate",
                    "current_checkout_status": "not-qualified-by-story-7-1-acceptance",
                }
            for field, expected in statuses.items():
                if (field in g6 or governed_g6_accepted) and g6.get(field) != expected:
                    disposition = expected if governed_g6_accepted else "matching G-6 pending"
                    raise GuardViolation(f"qualification_gates.G-6.{field} must record {disposition}")
            require_flag(g6, "current_candidate_usable", False, "qualification_gates.G-6")
            if governed_g6_accepted or "current_checkout_usable" in g6:
                if g6.get("current_checkout_usable") is not False:
                    raise GuardViolation("qualification_gates.G-6.current_checkout_usable must be false")

    if "p1r_current_revalidation" not in sprint:
        return
    metadata = _mapping(sprint["p1r_current_revalidation"], "p1r_current_revalidation")
    status = metadata.get("status")
    if not isinstance(status, str) or not re.fullmatch(
        r"(?:accepted|pending)(?:-[a-z0-9]+)*", status
    ):
        raise GuardViolation("p1r_current_revalidation.status must explicitly be accepted or pending")
    accepted = status == "accepted" or status.startswith("accepted-")
    require_flag(
        metadata, "usable_as_prerequisite", accepted and record is not None, "p1r_current_revalidation"
    )
    candidate = None
    if "candidate" in metadata:
        candidate = _mapping(metadata["candidate"], "p1r_current_revalidation.candidate")
        _exact_keys(candidate, tuple(SELECTED_TUPLE), "p1r_current_revalidation.candidate")
        for coordinate, value in candidate.items():
            if not isinstance(value, str) or not value.strip():
                raise GuardViolation(f"p1r_current_revalidation.candidate.{coordinate} must be a non-empty string")

    # Pending successor coordinates are independent of fixed-record approvals.
    if record is None:
        if accepted or "accepted_at_utc" in metadata or "role_decisions" in metadata:
            raise GuardViolation("accepted P1R revalidation metadata requires the fixed acceptance record")
        return
    if accepted and candidate is not None and candidate != record["selected"]:
        raise GuardViolation("accepted P1R revalidation candidate differs from the fixed record")
    if "accepted_at_utc" in metadata:
        timestamp = metadata["accepted_at_utc"]
        if isinstance(timestamp, datetime):
            timestamp = timestamp.isoformat().replace("+00:00", "Z")
        if timestamp != record["timestamp_utc"]:
            raise GuardViolation("accepted P1R revalidation accepted_at_utc differs from the fixed record")
    if "role_decisions" in metadata:
        expected = {
            role: "; ".join((decision["decision"], decision["approver"],
                             record["timestamp_utc"], decision["record"] + decision["selected"]))
            for role, decision in record["decisions"].items()
        }
        if metadata["role_decisions"] != expected:
            raise GuardViolation("accepted P1R revalidation role_decisions differ from the fixed record")


def _v7_file(path: Path, label: str) -> str:
    if path.is_symlink() or not path.is_file():
        raise GuardViolation(f"{label} must be a regular file: {path}")
    return _read_text(path, label)


def _v7_frontmatter(path: Path, label: str) -> dict[str, Any]:
    text = _v7_file(path, label)
    fields = re.match(r"\A---[ \t]*\n(.*?)\n---[ \t]*(?:\n|\Z)", text, re.S)
    if fields is None:
        raise GuardViolation(f"{label} has no complete frontmatter: {path}")
    return _load_yaml_text(fields[1], str(path))


def _v7_ticket_tree(workspace_root: Path, initiative: Path) -> tuple[Any, dict[str, Any]]:
    """Use the project's vendored BMad reader, without requiring uv or global configuration."""
    script = workspace_root / "_bmad" / "method" / "scripts" / "tickets.py"
    if not script.is_file():
        raise GuardViolation(f"missing BMad v7 ticket reader: {script}")
    try:
        spec = importlib.util.spec_from_file_location("projects_bmad_tickets", script)
        if spec is None or spec.loader is None:
            raise GuardViolation(f"cannot load BMad v7 ticket reader: {script}")
        tickets = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(tickets)
    except (ImportError, OSError, SyntaxError) as error:
        raise GuardViolation(f"cannot load BMad v7 ticket reader: {error}") from error
    try:
        tickets.load_shared(argparse.Namespace(project_root=workspace_root, no_workspace=True))
        tree = tickets.load_tree(initiative, validate_root=True)
    except (tickets.TicketError, OSError, ValueError) as error:
        raise GuardViolation(f"invalid BMad v7 ticket tree: {error}") from error
    if tree["problems"]:
        raise GuardViolation(f"invalid BMad v7 tickets: {'; '.join(tree['problems'])}")
    return tickets, tree


def _v7_epic_entries(
    tickets: Any, tree: dict[str, Any], folder: Path, epic: int,
) -> list[tuple[str, str]]:
    """Pair BMad's joined state with stable legacy keys, never leaf/tracker status."""
    if folder.is_symlink() or (folder / "tickets").is_symlink():
        raise GuardViolation(f"v7 Epic {epic} ticket directories must not be symlinks")
    breakdown = folder / "tickets" / "tickets.toml"
    if breakdown.is_symlink() or not breakdown.is_file():
        raise GuardViolation(f"missing regular v7 Epic {epic} breakdown: {breakdown}")
    identities: dict[int, str] = {}
    for entry in tickets.load_breakdown(folder).get("entry", []):
        number, key = entry["id"], entry.get("v6_key")
        if (
            type(number) is not int or number < 1 or number in identities
            or not isinstance(key, str)
            or not re.fullmatch(rf"{epic}-{number}-[a-z0-9]+(?:-[a-z0-9]+)*", key)
        ):
            raise GuardViolation(f"v7 Epic {epic} has an invalid or duplicate story id/v6_key: {number}")
        identities[number] = key

    plans: dict[int, tuple[str, str]] = {}
    for path in (folder / "tickets").glob("*.md"):
        metadata = _v7_frontmatter(path, "v7 ticket document")
        if path.name.endswith("-plan.md") or "ticket" in metadata:
            number = metadata.get("ticket")
            if (
                not path.name.endswith("-plan.md") or type(number) is not int
                or number not in identities or number in plans
                or metadata.get("type") not in {"feature", "bugfix", "refactor", "chore"}
                or metadata.get("v6_key", identities[number]) != identities[number]
            ):
                raise GuardViolation(f"invalid, stale, or duplicate v7 plan: {path.name}")
            status = metadata.get("status")
            if not isinstance(status, str) or status not in V7_PLAN_STATES:
                raise GuardViolation(f"unsupported v7 plan status in {path.name}: {status!r}")
            plans[number] = (path.name, status)
        elif metadata.get("status") or metadata.get("tracker_status"):
            raise GuardViolation(f"v7 story status belongs in a plan, not {path.name}")

    rows = {r["id"]: r for r in tree["tickets"] if r["epic"] == folder.name}
    if set(rows) != set(identities):
        raise GuardViolation(f"v7 Epic {epic} has an unlisted or missing ticket")
    result = []
    for number, key in identities.items():
        name, status = plans.get(number, (None, ""))
        row = rows[number]
        if (row.get("plan"), row["status"]) != (name, status):
            raise GuardViolation(f"BMad v7 plan join disagrees with source files for {epic}.{number}")
        result.append((key, V7_PLAN_STATES[status] if status else "backlog"))
    return result


def _load_v7_index(workspace_root: Path) -> dict[str, Any]:
    initiative = workspace_root / V7_INITIATIVE
    if initiative.is_symlink() or (initiative / "tickets").is_symlink():
        raise GuardViolation("v7 initiative and tickets directories must not be symlinks")
    ledger = initiative / "production-authority.yaml"
    index = _load_yaml_text(_v7_file(ledger, "v7 authority ledger"), str(ledger))
    if index.pop("schema", None) != V7_AUTHORITY_SCHEMA or "development_status" in index:
        raise GuardViolation("invalid v7 authority ledger schema or duplicate status source")
    for field in ("story_7_1_entry", "story_7_1_governed", "p1r_current_revalidation", "qualification_gates"):
        _mapping(index.get(field), field)
    _mapping(index["qualification_gates"].get("G-6"), "qualification_gates.G-6")
    retrospective = _mapping(index.pop("retrospectives", None), "v7 retrospectives")
    _exact_keys(retrospective, tuple(f"epic-{e}" for e in (*HISTORICAL_EPICS, *EXPECTED_PRODUCTION_EPICS)),
                "v7 retrospectives")

    root_metadata = _v7_frontmatter(initiative / f"{initiative.name}.md", "v7 initiative")
    if root_metadata.get("type") != "initiative":
        raise GuardViolation("v7 authority root is not an initiative")
    if (initiative / "tickets" / "tickets.toml").is_symlink():
        raise GuardViolation("v7 initiative breakdown must not be a symlink")
    tickets, tree = _v7_ticket_tree(workspace_root, initiative)
    epics = tree["epic_ids"]
    if (
        set(epics) != set(tree["containers"]) or set(epics) != {r for r in tree["folders"] if r != initiative.name}
        or tuple(epics.values()) != (*HISTORICAL_EPICS, *EXPECTED_PRODUCTION_EPICS)
        or any(type(epic) is not int for epic in epics.values())
        or any(row["epic"] == initiative.name for row in tree["tickets"])
    ):
        raise GuardViolation("v7 epic inventory must be exactly Epics 1-8 in order")
    development: dict[str, str] = {}
    for slug, epic in epics.items():
        folder = initiative / "tickets" / slug
        container = tree["containers"][slug]
        if container["type"] != "epic":
            raise GuardViolation(f"v7 Epic {epic} is not an epic container")
        status = container["status"] or "backlog"
        development[f"epic-{epic}"] = status
        try:
            development.update(_v7_epic_entries(tickets, tree, folder, epic))
        except (tickets.TicketError, OSError, ValueError) as error:
            raise GuardViolation(f"invalid BMad v7 Epic {epic}: {error}") from error

        record = _mapping(retrospective[f"epic-{epic}"], f"Epic {epic} retrospective")
        _exact_keys(record, ("status", "source", "verdict"), f"Epic {epic} retrospective")
        expected = "done" if epic <= 6 else "optional"
        if record["status"] != expected:
            raise GuardViolation(f"Epic {epic} retrospective disposition must remain {expected}")
        if expected == "done":
            source = record["source"]
            if not isinstance(source, str) or not re.fullmatch(rf"epic-{epic}-retro-\d{{4}}-\d{{2}}-\d{{2}}\.md", source):
                raise GuardViolation(f"invalid Epic {epic} retrospective source")
            source_path = workspace_root / P2_ARTIFACTS_DIR / source
            if epic <= 5:
                report_text = _v7_file(source_path, "original retrospective")
                if not report_text.startswith(f"# Epic {epic} Retrospective"):
                    raise GuardViolation(f"unrecognized Epic {epic} historical retrospective")
                report = {}
            else:
                report = _v7_frontmatter(source_path, "original retrospective")
                if report.get("epic") != epic:
                    raise GuardViolation(f"wrong epic in original retrospective {source}")
            router = _v7_frontmatter(folder / f"{slug}-retrospective.md", "v7 retrospective index")
            if (
                router.get("epic") != epic or router.get("verdict") != record["verdict"]
                or report.get("verdict") != record["verdict"]
                or (epic == 6 and record["verdict"] != "rejected")
            ):
                raise GuardViolation(f"Epic {epic} retrospective verdict differs from recorded evidence")
        elif record["source"] is not None or record["verdict"] is not None:
            raise GuardViolation(f"unapproved Epic {epic} retrospective evidence")
        development[f"epic-{epic}-retrospective"] = record["status"]
    index["development_status"] = development
    return index


def _validated_index_entries(
    sprint_status_path: Path | None = None,
    deferred_work_path: Path | None = None,
    p0_artifact_path: Path | None = None,
    *,
    workspace_root: Path = PROJECT_ROOT,
    governed_checkout: Path | None = None,
) -> list[tuple[str, str]]:
    """Validate one parsed scheduling and acceptance snapshot."""

    if sprint_status_path is None:
        sprint = _load_v7_index(workspace_root)
    else:
        sprint_text = _read_text(sprint_status_path, "sprint status")
        sprint = _load_yaml_text(sprint_text, str(sprint_status_path))
    deferred_work_path = deferred_work_path or workspace_root / DEFAULT_DEFERRED_WORK.relative_to(PROJECT_ROOT)
    p0_artifact_path = p0_artifact_path or workspace_root / DEFAULT_P0_ARTIFACT.relative_to(PROJECT_ROOT)
    deferred = _read_text(deferred_work_path, "deferred-work ledger")
    p0_text = _read_text(p0_artifact_path, "P0 artifact")
    p0_frontmatter = _p0_fields(p0_text, str(p0_artifact_path))

    entries = _validate_scheduling(
        sprint, deferred, workspace_root=workspace_root, v7=sprint_status_path is None
    )
    _validate_gate_coordinates(sprint)
    record_path = workspace_root / ACCEPTANCE_RECORD_RELATIVE_PATH
    record = _load_acceptance_record(record_path)
    if record is not None:
        _validate_acceptance_record(record, workspace_root)
    _validate_closure_boundary(
        sprint, deferred, p0_frontmatter, record is not None, workspace_root
    )
    candidate = _validate_story_7_1_governed(sprint, record, workspace_root, v7=sprint_status_path is None)
    _validate_optional_readiness_metadata(sprint, record, governed_g6_accepted=candidate is not None)
    if governed_checkout is not None and sprint["development_status"].get(STORY_7_1_KEY) == "ready-for-dev":
        if candidate is None:
            raise GuardViolation("governed Story 7.1 is gated pending matching G-6; isolated SDK-writer entry only")
        _validate_story_7_1_checkout(governed_checkout, candidate)
    return entries


def validate_index(
    sprint_status_path: Path | None = None,
    deferred_work_path: Path | None = None,
    p0_artifact_path: Path | None = None,
    *,
    workspace_root: Path = PROJECT_ROOT,
) -> tuple[int, ...]:
    """Validate scheduling and evidence required for prerequisite closures."""

    _validated_index_entries(
        sprint_status_path,
        deferred_work_path,
        p0_artifact_path,
        workspace_root=workspace_root,
    )
    return EXPECTED_PRODUCTION_EPICS


def requested_story_parts(story_id: str) -> tuple[int, int]:
    """Parse a story identifier accepted by BMad entry points."""

    numeric = re.fullmatch(
        r"[ \t]*(?:story[ \t]+)?(\d+)\.(\d+)[ \t]*",
        story_id,
        flags=re.IGNORECASE,
    )
    tracking = re.fullmatch(
        r"[ \t]*(\d+)-(\d+)-[a-z0-9]+(?:-[a-z0-9]+)*[ \t]*",
        story_id,
        flags=re.IGNORECASE,
    )
    match = numeric or tracking
    if match is None:
        raise GuardViolation(f"invalid story identifier {story_id!r}")
    return int(match.group(1)), int(match.group(2))


def assert_story_allowed(story_id: str) -> tuple[int, int]:
    """Reject stories outside the approved production-authority epics."""

    epic, story = requested_story_parts(story_id)
    if epic in HISTORICAL_EPICS:
        raise GuardViolation(
            f"Story {epic}.{story} belongs to immutable implementation history"
        )
    if epic not in EXPECTED_PRODUCTION_EPICS:
        raise GuardViolation(
            f"Story {epic}.{story} is outside production authority {list(EXPECTED_PRODUCTION_EPICS)}"
        )
    return epic, story


def validate_story_request(
    story_id: str,
    sprint_status_path: Path | None = None,
    deferred_work_path: Path | None = None,
    p0_artifact_path: Path | None = None,
    *,
    workspace_root: Path = PROJECT_ROOT,
) -> tuple[int, int]:
    """Validate both the current index and a requested production story."""

    entries = _validated_index_entries(
        sprint_status_path,
        deferred_work_path,
        p0_artifact_path,
        workspace_root=workspace_root,
    )
    epic, story = assert_story_allowed(story_id)
    matches = [key for key, _ in entries if key.startswith(f"{epic}-{story}-")]
    if len(matches) != 1:
        raise GuardViolation(
            f"Story {epic}.{story} must resolve to exactly one development_status key"
        )
    return epic, story


def validate_story_start(
    story_id: str,
    scope: str = "governed",
    deferred_work_path: Path | None = None,
    p0_artifact_path: Path | None = None,
    *,
    workspace_root: Path = PROJECT_ROOT,
    source_checkout: Path | None = None,
) -> tuple[int, int]:
    """Authorize a scoped entry check against v7, without mutating or dispatching a ticket."""
    epic, story = assert_story_allowed(story_id)
    governed_7_1 = (epic, story) == (7, 1) and scope == "governed"
    if source_checkout is not None and not governed_7_1:
        raise GuardViolation("a separate source checkout is only supported for the governed Story 7.1 entry check")
    if governed_7_1 and (deferred_work_path is not None or p0_artifact_path is not None):
        raise GuardViolation("governed Story 7.1 requires the live v7 prerequisite ledgers")
    entries = _validated_index_entries(
        None, deferred_work_path, p0_artifact_path, workspace_root=workspace_root,
        governed_checkout=(source_checkout or workspace_root) if governed_7_1 else None,
    )
    matches = [(key, status) for key, status in entries if key.startswith(f"{epic}-{story}-")]
    if len(matches) != 1:
        raise GuardViolation(f"Story {epic}.{story} must resolve to exactly one v7 ticket")
    key, status = matches[0]
    if status != "ready-for-dev":
        raise GuardViolation(f"Story {epic}.{story} cannot start from {status}")
    if scope != "governed" and not (key == STORY_7_1_KEY and scope == ISOLATED_ENTRY_SCOPE):
        raise GuardViolation(f"{scope!r} is not approved for Story {epic}.{story}")
    return epic, story


def build_parser() -> argparse.ArgumentParser:
    """Build the command-line parser."""

    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument("--validate-index", action="store_true")
    group.add_argument("--story-id")
    group.add_argument("--start-story", help="check approved v7 story entry without dispatch")
    parser.add_argument("--scope", choices=("governed", ISOLATED_ENTRY_SCOPE))
    parser.add_argument("--sprint-status", type=Path, help="explicit legacy validation input; not a scheduling source")
    parser.add_argument("--deferred-work", type=Path)
    parser.add_argument("--p0-artifact", type=Path)
    parser.add_argument("--workspace-root", type=Path, default=PROJECT_ROOT)
    parser.add_argument(
        "--source-checkout", type=Path,
        help="separate clean Git checkout for the governed Story 7.1 check (defaults to --workspace-root)",
    )
    return parser


def main() -> int:
    """Run the requested fail-closed validation."""

    parser = build_parser()
    arguments = parser.parse_args()
    if arguments.start_story is not None and arguments.sprint_status is not None:
        parser.error("--start-story requires the live v7 authority, not --sprint-status")
    if arguments.scope is not None and arguments.start_story is None:
        parser.error("--scope requires --start-story")
    if arguments.source_checkout is not None and arguments.start_story is None:
        parser.error("--source-checkout requires --start-story")
    try:
        if arguments.validate_index:
            authority = validate_index(
                arguments.sprint_status,
                arguments.deferred_work,
                arguments.p0_artifact,
                workspace_root=arguments.workspace_root,
            )
            print(f"PASS: production-authority index is {list(authority)}")
        elif arguments.start_story is not None:
            scope = arguments.scope or "governed"
            epic, story = validate_story_start(
                arguments.start_story, scope, arguments.deferred_work, arguments.p0_artifact,
                workspace_root=arguments.workspace_root,
                source_checkout=arguments.source_checkout,
            )
            print(f"PASS: Story {epic}.{story} entry scope {scope}")
        else:
            epic, story = validate_story_request(
                arguments.story_id,
                arguments.sprint_status,
                arguments.deferred_work,
                arguments.p0_artifact,
                workspace_root=arguments.workspace_root,
            )
            print(f"PASS: Story {epic}.{story} is within production authority (membership only)")
    except GuardViolation as error:
        print(f"BLOCKED: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
