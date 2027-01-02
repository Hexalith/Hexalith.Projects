"""Focused tests for production authority and prerequisite acceptance."""

from __future__ import annotations

import copy
import gzip
import hashlib
import importlib.util
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from typing import Any
from unittest import mock


PROJECT_ROOT = Path(__file__).resolve().parents[2]
GUARD_PATH = PROJECT_ROOT / "tools" / "planning" / "validate_production_authority.py"
SPEC = importlib.util.spec_from_file_location("validate_production_authority", GUARD_PATH)
if SPEC is None or SPEC.loader is None:
    raise RuntimeError(f"Cannot load scheduling guard from {GUARD_PATH}")
GUARD = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GUARD)
_FAST_YAML_LOADER = getattr(GUARD.yaml, "CSafeLoader", GUARD.yaml.SafeLoader)
_FAST_YAML_DUMPER = getattr(GUARD.yaml, "CSafeDumper", GUARD.yaml.SafeDumper)


def _load_yaml_fast(text: str) -> Any:
    return GUARD.yaml.load(text, Loader=_FAST_YAML_LOADER)


def _dump_yaml_fast(data: Any) -> str:
    return GUARD.yaml.dump(data, Dumper=_FAST_YAML_DUMPER, sort_keys=False)


class ProductionAuthorityGuardTests(unittest.TestCase):
    """Cover the open gate, acceptance record, and scheduling authority."""

    @classmethod
    def setUpClass(cls) -> None:
        def seed_open_field(
            text: str,
            section_start: str,
            section_end_prefix: str,
            field: str,
        ) -> str:
            lines = text.splitlines(keepends=True)
            section_starts = [
                index
                for index, line in enumerate(lines)
                if line.rstrip("\r\n") == section_start
            ]
            if len(section_starts) != 1:
                raise AssertionError(
                    f"expected one fixture section marker: {section_start}"
                )
            start = section_starts[0] + 1
            section_ends = [
                index
                for index in range(start, len(lines))
                if lines[index].rstrip("\r\n").startswith(section_end_prefix)
            ]
            if not section_ends:
                raise AssertionError(
                    f"missing fixture section boundary: {section_end_prefix}"
                )
            end = section_ends[0]
            open_value = f"{field}: open"
            accepted_value = f"{field}: done"
            matches = [
                index
                for index in range(start, end)
                if lines[index].rstrip("\r\n") in (open_value, accepted_value)
            ]
            if len(matches) != 1:
                raise AssertionError(
                    f"expected one complete fixture field line: {field}"
                )
            field_index = matches[0]
            current_value = lines[field_index].rstrip("\r\n")
            if current_value == open_value:
                return text
            line_ending = lines[field_index][len(current_value) :]
            lines[field_index] = open_value + line_ending
            return "".join(lines)

        sprint = GUARD.DEFAULT_SPRINT_STATUS.read_text(encoding="utf-8")
        before, marker, after = sprint.partition("\nstory_7_1_entry:\n")
        if marker:
            _, separator, remaining = after.partition("\n\n")
            if not separator:
                raise AssertionError("expected a boundary after the Story 7.1 entry fixture")
            sprint = before + "\n\n" + remaining
        sprint = seed_open_field(
            sprint,
            '    id: "6.1-P1R"',
            "  - epic:",
            "    status",
        )
        sprint = seed_open_field(
            sprint,
            '    id: "6.1-P0"',
            "  - epic:",
            "      stage_1_p1r_baseline",
        )
        sprint = seed_open_field(sprint, '    id: "7.1-P2"', "  - epic:", "    status")
        before, marker, after = sprint.partition('    id: "7.1-P2"\n')
        action, next_item, rest = after.partition("\n  - epic:")
        cls.sprint = before + marker + "".join(
            line for line in action.splitlines(keepends=True)
            if not line.startswith("    projects_evidence_pin:")
        ) + next_item + rest
        # Keep historical open/accepted fixtures independent of active feature progress.
        index = GUARD._load_yaml_text(cls.sprint, "feature fixture")
        lines = cls.sprint.splitlines(keepends=True)
        baselines = {
            GUARD.STORY_6_1_KEY: "blocked",
            GUARD.STORY_6_5_KEY: "blocked",
            GUARD.STORY_6_6_KEY: "backlog",
            GUARD.STORY_6_8_KEY: "backlog",
            GUARD.STORY_6_7_KEY: "backlog",
            GUARD.STORY_7_1_KEY: "blocked",
            GUARD.STORY_8_1_KEY: "backlog",
            "epic-8": "backlog",
        }
        for key, baseline in baselines.items():
            current = f"  {key}: {index['development_status'][key]}"
            matches = [number for number, line in enumerate(lines) if line.startswith(current)]
            if len(matches) != 1:
                raise AssertionError(f"expected one fixture status line: {key}")
            # Drop any trailing closure comment so fixtures see the bare baseline line.
            lines[matches[0]] = f"  {key}: {baseline}\n"
        cls.sprint = "".join(lines)
        cls.accepted_revalidation_status = GUARD._load_yaml_text(
            cls.sprint, "fixture"
        )["p1r_current_revalidation"]["status"]
        cls.sprint = cls.sprint.replace(
            f"  status: {cls.accepted_revalidation_status}\n",
            "  status: pending-candidate\n",
            1,
        )
        revalidation_lines = cls.sprint.split("p1r_current_revalidation:\n", 1)[1]
        role_lines = revalidation_lines.split("  role_decisions:\n", 1)[1].split(
            "  owner_decisions:", 1
        )[0]
        timestamp_line = next(
            line for line in revalidation_lines.splitlines(keepends=True)
            if line.startswith("  accepted_at_utc:")
        )
        cls.accepted_summary = "  role_decisions:\n" + role_lines + timestamp_line
        cls.sprint = cls.sprint.replace("  role_decisions:\n" + role_lines, "", 1)
        cls.sprint = cls.sprint.replace(timestamp_line, "", 1)
        cls.sprint = cls.sprint.replace("  usable_as_prerequisite: true\n", "  usable_as_prerequisite: false\n", 1)
        cls.sprint = cls.sprint.replace("    current_candidate_usable: true\n", "    current_candidate_usable: false\n", 1)

        cls.p1r_artifacts = {
            name: (PROJECT_ROOT / GUARD.ACCEPTANCE_RECORD_RELATIVE_PATH.parent / name).read_bytes()
            for name in (GUARD.P1R_OWNER_PACKET, GUARD.P1R_V1_ARCHIVE)
        }

        deferred = GUARD.DEFAULT_DEFERRED_WORK.read_text(encoding="utf-8")
        deferred_sections = (
            "### DW-1: Deliver and accept Story 6.5 supported-read prerequisites",
            "### DW-55: Create the standalone Hexalith.Projects.UI.Contracts split story "
            "and land it before Stories 6.6, 8.4 and 8.5.",
            "### DW-35: Accept the selected P1R baseline through the minimal gate.",
            "### DW-68: Keep the P1R coordinate qualification open until "
            "the minimal record is accepted.",
        )
        for section_start in deferred_sections:
            deferred = seed_open_field(
                deferred,
                section_start,
                "### DW-",
                "status",
            )
        cls.deferred = deferred

        p0 = GUARD.DEFAULT_P0_ARTIFACT.read_text(encoding="utf-8")
        cls.p0 = seed_open_field(
            p0,
            "p1r_stage_1:",
            "capability_status:",
            "  status",
        )
        cls.p0 = cls.p0.replace("blocked_by: [approved-g6-tuple", "blocked_by: [usable-p1r, approved-g6-tuple", 1)

    def replace_once(self, text: str, old: str, new: str) -> str:
        self.assertEqual(1, text.count(old), old)
        return text.replace(old, new, 1)

    def replace_after(self, text: str, marker: str, old: str, new: str) -> str:
        self.assertEqual(1, text.count(marker), marker)
        before, separator, after = text.partition(marker)
        self.assertIn(old, after)
        return before + separator + after.replace(old, new, 1)

    def accepted_sprint(self) -> str:
        result = self.replace_after(
            self.sprint,
            '    id: "6.1-P1R"',
            "    status: open",
            "    status: done",
        )
        result = self.replace_once(
            result,
            "      stage_1_p1r_baseline: open",
            "      stage_1_p1r_baseline: done",
        )
        result = self.replace_after(
            result, '    id: "6.1-P1R"', "    current_candidate_usable: false", "    current_candidate_usable: true"
        )
        result = self.replace_after(
            result, "p1r_current_revalidation:", "  usable_as_prerequisite: false", "  usable_as_prerequisite: true"
        )
        return self.replace_once(
            result,
            "  status: pending-candidate\n",
            f"  status: {self.accepted_revalidation_status}\n" + self.accepted_summary,
        )

    def accepted_deferred(self) -> str:
        result = self.deferred
        for entry_id in (35, 68):
            result = self.replace_after(
                result,
                f"### DW-{entry_id}:",
                "status: open",
                "status: done",
            )
        return result

    def accepted_p0(self) -> str:
        return self.replace_once(
            self.p0.replace("blocked_by: [usable-p1r, ", "blocked_by: [", 1),
            "p1r_stage_1:\n  status: open",
            "p1r_stage_1:\n  status: done",
        )

    def acceptance_record(self) -> dict[str, object]:
        return {
            "schema": GUARD.ACCEPTANCE_SCHEMA,
            "selected": dict(GUARD.SELECTED_TUPLE),
            "rollback": None,
            "timestamp_utc": "2026-11-30T19:00:06Z",
            "decisions": {
                role: {
                    "decision": "accept",
                    "approver": "Jérôme Piquot",
                    "decided_at_utc": "2026-11-30T19:00:06Z",
                    "decision_reference": (
                        f"{GUARD.ACCEPTANCE_RECORD_RELATIVE_PATH.parent}/{GUARD.P1R_OWNER_PACKET}"
                        "#/owner_decision_evidence"
                    ),
                    "record": GUARD.ACCEPTANCE_RECORD_RELATIVE_PATH.as_posix(),
                    "selected": GUARD.SELECTED_REFERENCE,
                }
                for role in GUARD.ACCEPTED_ROLES
            },
        }

    def validate_boundary(
        self,
        *,
        sprint: str | bytes | None = None,
        deferred: str | bytes | None = None,
        p0: str | bytes | None = None,
        record: dict[str, object] | bytes | None = None,
        symlink_record: bool = False,
        p1r_artifacts: dict[str, bytes | None] | None = None,
        p2_pin: dict[str, object] | bytes | None = None,
        p2_artifacts: dict[str, bytes] | None = None,
        p2_symlink: str | None = None,
    ) -> tuple[int, ...]:
        with tempfile.TemporaryDirectory() as directory:
            workspace = Path(directory)
            sprint_path = workspace / "sprint-status.yaml"
            deferred_path = workspace / "deferred-work.md"
            p0_path = workspace / "p0.md"

            for path, value in (
                (sprint_path, self.sprint if sprint is None else sprint),
                (deferred_path, self.deferred if deferred is None else deferred),
                (p0_path, self.p0 if p0 is None else p0),
            ):
                if isinstance(value, bytes):
                    path.write_bytes(value)
                else:
                    path.write_text(value, encoding="utf-8")
            if record is not None:
                record_path = workspace / GUARD.ACCEPTANCE_RECORD_RELATIVE_PATH
                record_path.parent.mkdir(parents=True)
                payload = record if isinstance(record, bytes) else json.dumps(record).encode()
                if symlink_record:
                    target_path = record_path.with_name("acceptance-target.json")
                    target_path.write_bytes(payload)
                    record_path.symlink_to(target_path.name)
                else:
                    record_path.write_bytes(payload)
            artifacts_root = workspace / "_bmad-output/implementation-artifacts"
            if record is not None:
                for name, data in {**self.p1r_artifacts, **(p1r_artifacts or {})}.items():
                    if data is not None:
                        path = artifacts_root / name
                        path.parent.mkdir(parents=True, exist_ok=True)
                        path.write_bytes(data)
            if p2_pin is not None:
                pin_path = artifacts_root / GUARD.P2_PIN_PATH
                pin_path.parent.mkdir(parents=True, exist_ok=True)
                pin_path.write_bytes(
                    p2_pin if isinstance(p2_pin, bytes) else json.dumps(p2_pin).encode()
                )
            for relative, data in (p2_artifacts or {}).items():
                artifact_path = artifacts_root / relative
                artifact_path.parent.mkdir(parents=True, exist_ok=True)
                if relative == p2_symlink:
                    target_path = artifact_path.with_suffix(".retained")
                    target_path.write_bytes(data)
                    artifact_path.symlink_to(target_path.name)
                else:
                    artifact_path.write_bytes(data)
            return GUARD.validate_index(
                sprint_path,
                deferred_path,
                p0_path,
                workspace_root=workspace,
            )

    def test_selected_baseline_matches_the_explicit_current_owner_decision(self) -> None:
        self.assertEqual(
            {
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
            },
            GUARD.SELECTED_TUPLE,
        )

    def test_historical_or_mixed_selected_tuple_cannot_accept_the_current_baseline(self) -> None:
        historical = {
            "eventstore_version": "3.106.0",
            "eventstore_tag": "v3.106.0",
            "eventstore_revision": "76051c70cbf868c40edc00ca0344fa5bd8879b69",
            "builds_revision": "ad52f350a2f0bc47849179ae17b4594dafff5363",
        }
        candidates = [("historical tuple", historical)]
        candidates.extend(
            (coordinate, {**GUARD.SELECTED_TUPLE, coordinate: value})
            for coordinate, value in historical.items()
        )
        candidates.append(
            (
                "later source checkout",
                {
                    **GUARD.SELECTED_TUPLE,
                    "eventstore_revision": "6dededdecd62dd6dc6d1f15810108d860ec70c8f",
                },
            )
        )
        for name, selected in candidates:
            with self.subTest(name=name):
                record = self.acceptance_record()
                record["selected"] = selected
                with self.assertRaisesRegex(GUARD.GuardViolation, "selected coordinate mismatch"):
                    self.validate_boundary(
                        sprint=self.accepted_sprint(),
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=record,
                    )

    def test_accepted_p1r_satisfies_only_its_prerequisite(self) -> None:
        sprint = self.accepted_sprint()
        self.assertEqual(
            GUARD.EXPECTED_PRODUCTION_EPICS,
            self.validate_boundary(
                sprint=sprint,
                deferred=self.accepted_deferred(),
                p0=self.accepted_p0(),
                record=self.acceptance_record(),
            ),
        )
        index = GUARD._load_yaml_text(sprint, "accepted current P1R fixture")
        self.assertIs(index["p1r_current_revalidation"]["usable_as_prerequisite"], True)
        self.assertIs(index["qualification_gates"]["G-6"]["current_candidate_usable"], False)
        self.assertEqual(
            {"status": "gated", "matching_g6": "pending", "dapr_runtime_version": "1.19.2"},
            index["story_7_1_governed"],
        )
        action = next(item for item in index["action_items"] if item.get("id") == "6.1-P1R")
        self.assertIs(action["current_candidate_usable"], True)
        self.assertEqual("NOT_READY", index["readiness_provenance"]["current_result"])
        self.assertEqual("blocked", index["development_status"][GUARD.STORY_6_1_KEY])

    def test_optional_usability_flags_must_match_their_prerequisite(self) -> None:
        for accepted in (False, True):
            baseline = self.accepted_sprint() if accepted else self.sprint
            for field_path in (
                ("p1r_current_revalidation", "usable_as_prerequisite"),
                ("qualification_gates", "G-6", "current_candidate_usable"),
                ("qualification_gates", "G-6", "current_checkout_usable"),
                ("action_items", "6.1-P1R", "current_candidate_usable"),
                ("action_items", "6.1-P1R-remediation", "current_candidate_usable"),
            ):
                expected = accepted and field_path in (
                    ("p1r_current_revalidation", "usable_as_prerequisite"),
                    ("action_items", "6.1-P1R", "current_candidate_usable"),
                )
                for value in (not expected, 1, "false", None):
                    with self.subTest(accepted=accepted, path=field_path, value=value):
                        index = GUARD._load_yaml_text(baseline, "fixture")
                        parent = index
                        for key in field_path[:-1]:
                            parent = (next(item for item in parent if item.get("id") == key)
                                      if isinstance(parent, list) else parent[key])
                        parent[field_path[-1]] = value
                        with self.assertRaisesRegex(GUARD.GuardViolation, field_path[-1]):
                            self.validate_boundary(
                                sprint=_dump_yaml_fast(index),
                                deferred=self.accepted_deferred() if accepted else None,
                                p0=self.accepted_p0() if accepted else None,
                                record=self.acceptance_record() if accepted else None,
                            )

    def test_accepted_revalidation_metadata_must_match_the_fixed_record(self) -> None:
        for status in ("accepted", self.accepted_revalidation_status):
            for field in ("candidate", "accepted_at_utc", "role_decisions"):
                with self.subTest(status=status, field=field):
                    index = GUARD._load_yaml_text(self.accepted_sprint(), "fixture")
                    metadata = index["p1r_current_revalidation"]
                    metadata["status"] = status
                    if field == "candidate":
                        metadata[field]["eventstore_version"] = "9.0.0"
                    elif field == "accepted_at_utc":
                        metadata[field] = "2026-10-02T06:17:01Z"
                    else:
                        metadata[field]["EventStore Owner"] = "accept; unrelated owner"
                    with self.assertRaisesRegex(GUARD.GuardViolation, field):
                        self.validate_boundary(
                            sprint=_dump_yaml_fast(index),
                            deferred=self.accepted_deferred(), p0=self.accepted_p0(),
                            record=self.acceptance_record(),
                        )

    def test_present_revalidation_requires_an_explicit_supported_status(self) -> None:
        for status in (None, "", "done", "approved", "Accepted", "accepted-", 1):
            with self.subTest(status=status):
                index = GUARD._load_yaml_text(self.accepted_sprint(), "fixture")
                metadata = index["p1r_current_revalidation"]
                if status is None:
                    del metadata["status"]
                else:
                    metadata["status"] = status
                metadata["candidate"]["eventstore_version"] = "9.0.0"
                with self.assertRaisesRegex(GUARD.GuardViolation, "revalidation.status"):
                    self.validate_boundary(
                        sprint=_dump_yaml_fast(index),
                        deferred=self.accepted_deferred(), p0=self.accepted_p0(),
                        record=self.acceptance_record(),
                    )

    def test_pending_candidate_requires_a_complete_string_coordinate_mapping(self) -> None:
        cases = [None, ["not a candidate"], {}, {**GUARD.SELECTED_TUPLE, "extra": "value"}]
        for key in GUARD.SELECTED_TUPLE:
            cases.append({k: v for k, v in GUARD.SELECTED_TUPLE.items() if k != key})
            cases.extend({**GUARD.SELECTED_TUPLE, key: value} for value in (None, 1, False, "", " "))
        for candidate in cases:
            with self.subTest(candidate=candidate):
                index = GUARD._load_yaml_text(self.sprint, "fixture")
                index["p1r_current_revalidation"]["candidate"] = candidate
                with self.assertRaisesRegex(GUARD.GuardViolation, "revalidation.candidate"):
                    self.validate_boundary(sprint=_dump_yaml_fast(index))

    def test_pending_candidate_cannot_fabricate_historical_acceptance_summaries(self) -> None:
        for accepted in (False, True):
            for field in ("accepted_at_utc", "role_decisions"):
                with self.subTest(accepted=accepted, field=field):
                    index = GUARD._load_yaml_text(
                        self.accepted_sprint() if accepted else self.sprint, "fixture"
                    )
                    metadata = index["p1r_current_revalidation"]
                    metadata["status"] = "pending"
                    metadata["usable_as_prerequisite"] = False
                    metadata[field] = ("2099-01-01T00:00:00Z" if field == "accepted_at_utc"
                                       else {"EventStore Owner": "accept; unrelated owner"})
                    with self.assertRaisesRegex(
                        GUARD.GuardViolation, field if accepted else "fixed acceptance record"
                    ):
                        self.validate_boundary(
                            sprint=_dump_yaml_fast(index),
                            deferred=self.accepted_deferred() if accepted else None,
                            p0=self.accepted_p0() if accepted else None,
                            record=self.acceptance_record() if accepted else None,
                        )

    def test_pending_future_candidate_can_differ_from_historical_acceptance(self) -> None:
        for accepted in (False, True):
            with self.subTest(accepted=accepted):
                index = GUARD._load_yaml_text(
                    self.accepted_sprint() if accepted else self.sprint, "fixture"
                )
                metadata = index["p1r_current_revalidation"]
                metadata["status"] = "pending-candidate"
                metadata["usable_as_prerequisite"] = False
                metadata["candidate"]["eventstore_version"] = "9.0.0"
                self.assertEqual(
                    GUARD.EXPECTED_PRODUCTION_EPICS,
                    self.validate_boundary(
                        sprint=_dump_yaml_fast(index),
                        deferred=self.accepted_deferred() if accepted else None,
                        p0=self.accepted_p0() if accepted else None,
                        record=self.acceptance_record() if accepted else None,
                    ),
                )

    def test_accepted_revalidation_requires_the_fixed_acceptance_record(self) -> None:
        index = GUARD._load_yaml_text(self.sprint, "fixture")
        index["p1r_current_revalidation"]["status"] = "accepted"
        with self.assertRaisesRegex(GUARD.GuardViolation, "accepted P1R revalidation"):
            self.validate_boundary(sprint=_dump_yaml_fast(index))

    def test_optional_readiness_metadata_can_be_absent(self) -> None:
        index = GUARD._load_yaml_text(self.accepted_sprint(), "fixture")
        del index["p1r_current_revalidation"]
        del index["qualification_gates"]
        for action in index["action_items"]:
            action.pop("current_candidate_usable", None)
        self.assertEqual(
            GUARD.EXPECTED_PRODUCTION_EPICS,
            self.validate_boundary(
                sprint=_dump_yaml_fast(index),
                deferred=self.accepted_deferred(), p0=self.accepted_p0(),
                record=self.acceptance_record(),
            ),
        )

    def test_remediation_cannot_advance_or_replace_accepted_p1r(self) -> None:
        sprint = self.accepted_sprint()
        self.assertEqual(
            GUARD.EXPECTED_PRODUCTION_EPICS,
            self.validate_boundary(
                sprint=sprint,
                deferred=self.accepted_deferred(),
                p0=self.accepted_p0(),
                record=self.acceptance_record(),
            ),
        )
        for status in ("done", "in-progress", "blocked-external"):
            candidate = self.replace_after(
                sprint,
                '    id: "6.1-P1R-remediation"',
                "    status: open",
                "    status: " + status,
            )
            with self.subTest(status=status):
                with self.assertRaisesRegex(GUARD.GuardViolation, "6.1-P1R-remediation"):
                    self.validate_boundary(
                        sprint=candidate,
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=self.acceptance_record(),
                    )
        renamed = self.replace_once(
            sprint,
            '    id: "6.1-P1R-remediation"',
            '    id: "6.1-P1R-replacement"',
        )
        with self.assertRaisesRegex(GUARD.GuardViolation, "inventory must remain exact"):
            self.validate_boundary(sprint=renamed)

    def test_open_gate_passes_without_acceptance_record(self) -> None:
        self.assertEqual(GUARD.EXPECTED_PRODUCTION_EPICS, self.validate_boundary())
        with self.assertRaisesRegex(GUARD.GuardViolation, "6.1-P1R"):
            self.validate_boundary(sprint=self.accepted_sprint())

    def test_current_p0_handoff_preserves_implemented_but_unaccepted_boundary(self) -> None:
        fields = GUARD._p0_fields(self.p0, "P0 fixture")
        self.assertEqual(
            {
                "manifest_contract": "implemented-unaccepted",
                "evidence_validator": "implemented-unaccepted",
                "persisted_runner": "source-implemented-historically-qualified-unaccepted",
                "published_tools": "released-6.12.1",
                "supported_composition": "source-implemented-historically-qualified-unaccepted",
                "published_consumer_pin": "cli-pair-6.12.1-pinned-durable-suite-pending",
                "persisted_qualification": "historical-local-only-current-approved-tuple-not-run",
                "acceptance_record": "absent",
                "owner_acceptance": "absent",
            },
            fields["capability_status"],
        )
        self.assertEqual(
            (
                "usable-p1r",
                "approved-g6-tuple",
                "selected-p0-tool-runtime-tuple",
                "consumer-adoption",
                "current-persisted-qualification",
                "acceptance-record",
                "owner-acceptance",
            ),
            fields["blocked_by"],
        )
        self.assertEqual(GUARD.EXPECTED_PRODUCTION_EPICS, self.validate_boundary())

    def test_valid_acceptance_closes_only_the_four_authorized_items(self) -> None:
        self.assertEqual(
            GUARD.EXPECTED_PRODUCTION_EPICS,
            self.validate_boundary(
                sprint=self.accepted_sprint(),
                deferred=self.accepted_deferred(),
                p0=self.accepted_p0(),
                record=self.acceptance_record(),
            ),
        )

    def test_missing_or_rejected_role_fails_closed_and_names_role(self) -> None:
        for role, mutation in (
            (role, mutation)
            for role in GUARD.ACCEPTED_ROLES
            for mutation in ("missing", "reject")
        ):
            with self.subTest(role=role, mutation=mutation):
                record = self.acceptance_record()
                decisions = record["decisions"]
                assert isinstance(decisions, dict)
                if mutation == "missing":
                    del decisions[role]
                else:
                    decisions[role]["decision"] = "reject"
                with self.assertRaisesRegex(GUARD.GuardViolation, role):
                    self.validate_boundary(
                        sprint=self.accepted_sprint(),
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=record,
                    )

    def test_every_selected_coordinate_is_bound_to_the_owner_decision(self) -> None:
        for coordinate in GUARD.SELECTED_TUPLE:
            with self.subTest(coordinate=coordinate):
                record = self.acceptance_record()
                record["selected"][coordinate] = "unexpected"
                with self.assertRaisesRegex(
                    GUARD.GuardViolation, "selected coordinate mismatch"
                ):
                    self.validate_boundary(
                        sprint=self.accepted_sprint(),
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=record,
                    )

    def test_fixed_record_requires_explicit_null_rollback(self) -> None:
        baseline = self.acceptance_record()
        historical = json.loads(self.p1r_artifacts[GUARD.P1R_V1_ARCHIVE])
        cases = [{key: value for key, value in baseline.items() if key != "rollback"}]
        cases.extend({**baseline, "rollback": value} for value in (historical["rollback"], {}, "null", False))
        for record in cases:
            with self.subTest(rollback=record.get("rollback")), self.assertRaisesRegex(
                GUARD.GuardViolation, "rollback"
            ):
                self.validate_boundary(**{**self.feature_snapshot(True), "record": record})

    def test_sprint_gate_requires_explicit_null_rollback(self) -> None:
        for replacement in ("", "  rollback:", "  rollback: ~", '  rollback: "null"', "  rollback: {}"):
            with self.subTest(replacement=replacement), self.assertRaisesRegex(
                GUARD.GuardViolation, "rollback"
            ):
                sprint = self.replace_once(self.accepted_sprint(), "  rollback: null", replacement)
                self.validate_boundary(**{**self.feature_snapshot(True), "sprint": sprint})

    def test_historical_v1_cannot_authorize_the_successor(self) -> None:
        with self.assertRaisesRegex(GUARD.GuardViolation, "schema"):
            self.validate_boundary(
                **{**self.feature_snapshot(True), "record": self.p1r_artifacts[GUARD.P1R_V1_ARCHIVE]}
            )

    def test_bound_p1r_archive_and_owner_packet_are_required(self) -> None:
        for name, context in (
            (GUARD.P1R_OWNER_PACKET, "P1R owner decision and qualification evidence"),
            (GUARD.P1R_V1_ARCHIVE, "historical P1R v1 acceptance"),
        ):
            for value in (None, self.p1r_artifacts[name] + b"\n"):
                with self.subTest(name=name, missing=value is None), self.assertRaisesRegex(
                    GUARD.GuardViolation, context
                ):
                    self.validate_boundary(**self.feature_snapshot(True), p1r_artifacts={name: value})

    def test_governed_story_requires_matching_g6_even_after_p1r_acceptance(self) -> None:
        for field, value in (("status", "ready"), ("matching_g6", "accepted"), ("dapr_runtime_version", "1.19.1")):
            with self.subTest(field=field), self.assertRaisesRegex(GUARD.GuardViolation, "requires matching G-6"):
                index = GUARD._load_yaml_text(self.accepted_sprint(), "fixture")
                index["story_7_1_governed"][field] = value
                self.validate_boundary(**{
                    **self.feature_snapshot(True),
                    "sprint": _dump_yaml_fast(index),
                })
        for field in ("status", "current_checkout_status"):
            with self.subTest(field=field), self.assertRaisesRegex(GUARD.GuardViolation, "matching G-6 pending"):
                index = GUARD._load_yaml_text(self.accepted_sprint(), "fixture")
                index["qualification_gates"]["G-6"][field] = "accepted"
                self.validate_boundary(**{
                    **self.feature_snapshot(True),
                    "sprint": _dump_yaml_fast(index),
                })

    def test_p0_stage_1_and_dw_closures_require_the_selected_manifest(self) -> None:
        for path, section, error in (
            ("p0", "p1r_stage_1:", "P0 Stage 1"),
            ("deferred", "### DW-35:", "DW-35"),
            ("deferred", "### DW-68:", "DW-68"),
        ):
            with self.subTest(section=section), self.assertRaisesRegex(GUARD.GuardViolation, error):
                snapshot = self.feature_snapshot(True)
                snapshot[path] = self.replace_after(
                    snapshot[path], section, GUARD.SELECTED_TUPLE["qualification_manifest_sha256"], "0" * 64
                )
                self.validate_boundary(**snapshot)

    def test_decision_metadata_and_timestamp_fail_closed(self) -> None:
        def mutate_decision(field: str, value: str) -> dict[str, object]:
            record = self.acceptance_record()
            decisions = record["decisions"]
            assert isinstance(decisions, dict)
            decisions["EventStore Owner"][field] = value
            return record

        cases = (
            ("rejected", mutate_decision("decision", "reject"), "EventStore Owner"),
            ("blank approver", mutate_decision("approver", " "), "EventStore Owner"),
            ("unapproved approver", mutate_decision("approver", "Another Owner"), "EventStore Owner"),
            ("wrong decision time", mutate_decision("decided_at_utc", "2026-11-30T19:00:07Z"), "EventStore Owner"),
            ("wrong decision evidence", mutate_decision("decision_reference", "#/selected"), "EventStore Owner"),
            ("wrong record", mutate_decision("record", "wrong.json"), "EventStore Owner"),
            ("wrong selected", mutate_decision("selected", "#/rollback"), "EventStore Owner"),
            (
                "noncanonical timestamp",
                {**self.acceptance_record(), "timestamp_utc": "2026-09-22T12:00:00+00:00"},
                "canonical UTC",
            ),
            (
                "unapproved timestamp",
                {**self.acceptance_record(), "timestamp_utc": "2026-11-30T19:00:07Z"},
                "differs from the owner decision",
            ),
        )
        for name, record, error in cases:
            with self.subTest(name=name):
                with self.assertRaisesRegex(GUARD.GuardViolation, error):
                    self.validate_boundary(
                        sprint=self.accepted_sprint(),
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=record,
                    )

    def test_each_required_closure_site_transitions_atomically(self) -> None:
        accepted_sprint = self.accepted_sprint()
        accepted_deferred = self.accepted_deferred()
        accepted_p0 = self.accepted_p0()
        cases = (
            (
                "P1R action",
                self.replace_after(
                    accepted_sprint,
                    '    id: "6.1-P1R"',
                    "    status: done",
                    "    status: open",
                ),
                accepted_deferred,
                accepted_p0,
                "6.1-P1R",
            ),
            (
                "sprint P0 Stage 1",
                self.replace_once(
                    accepted_sprint,
                    "      stage_1_p1r_baseline: done",
                    "      stage_1_p1r_baseline: open",
                ),
                accepted_deferred,
                accepted_p0,
                "Stage 1",
            ),
            (
                "P0 artifact Stage 1",
                accepted_sprint,
                accepted_deferred,
                self.replace_once(
                    accepted_p0,
                    "p1r_stage_1:\n  status: done",
                    "p1r_stage_1:\n  status: open",
                ),
                "Stage 1",
            ),
            (
                "DW-35",
                accepted_sprint,
                self.replace_after(
                    accepted_deferred, "### DW-35:", "status: done", "status: open"
                ),
                accepted_p0,
                "DW-35",
            ),
            (
                "DW-68",
                accepted_sprint,
                self.replace_after(
                    accepted_deferred, "### DW-68:", "status: done", "status: open"
                ),
                accepted_p0,
                "DW-68",
            ),
        )
        for name, sprint, deferred, p0, error in cases:
            with self.subTest(name=name):
                with self.assertRaisesRegex(GUARD.GuardViolation, error):
                    self.validate_boundary(
                        sprint=sprint,
                        deferred=deferred,
                        p0=p0,
                        record=self.acceptance_record(),
                    )

    def test_unauthorized_closure_fails_closed(self) -> None:
        story_7_2 = "  7-2-update-project-setup-idempotently"
        for status in ("blocked", "ready-for-dev", "in-progress", "review", "done"):
            with self.subTest(status=status):
                sprint = self.replace_once(
                    self.accepted_sprint(),
                    f"{story_7_2}: backlog",
                    f"{story_7_2}: {status}",
                )
                with self.assertRaisesRegex(GUARD.GuardViolation, "open boundary"):
                    self.validate_boundary(
                        sprint=sprint,
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=self.acceptance_record(),
                    )

    def test_approved_advisory_story_can_progress_without_opening_other_gates(self) -> None:
        sprint = _load_yaml_fast(self.sprint)
        for status in ("blocked", "backlog", "ready-for-dev", "in-progress", "review", "done"):
            with self.subTest(status=status):
                sprint["development_status"][GUARD.STORY_6_4_KEY] = status
                GUARD._validate_scheduling(sprint)
                self.assertEqual("blocked", sprint["development_status"][GUARD.STORY_6_1_KEY])
                self.assertEqual("NOT_READY", sprint["readiness_provenance"]["current_result"])

    def test_advisory_exception_rejects_missing_invalid_or_renamed_story(self) -> None:
        for value in (None, "released", "ready", "accepted"):
            with self.subTest(value=value):
                sprint = _load_yaml_fast(self.sprint)
                if value is None:
                    sprint["development_status"].pop(GUARD.STORY_6_4_KEY)
                else:
                    sprint["development_status"][GUARD.STORY_6_4_KEY] = value
                with self.assertRaisesRegex(GUARD.GuardViolation, "6.4 advisory status"):
                    GUARD._validate_scheduling(sprint)
        sprint = _load_yaml_fast(self.sprint)
        sprint["development_status"]["6-4-advisory-renamed"] = sprint["development_status"].pop(GUARD.STORY_6_4_KEY)
        with self.assertRaisesRegex(GUARD.GuardViolation, "6.4 advisory status"):
            GUARD._validate_scheduling(sprint)

    def test_each_downstream_category_remains_closed(self) -> None:
        accepted = self.accepted_sprint()
        story_6_5 = "  6-5-inspect-projects-through-an-authenticated-frontcomposer-read-surface"
        cases = (
            (
                "P0 action",
                self.replace_after(
                    accepted, '    id: "6.1-P0"', "    status: open", "    status: done"
                ),
                "6.1-P0",
            ),
            (
                "P0 remaining stages",
                self.replace_once(
                    accepted,
                    "      stages_2_through_7: open",
                    "      stages_2_through_7: done",
                ),
                "stages 2 through 7",
            ),
            (
                "P2",
                self.replace_after(
                    accepted, '    id: "6.1-P2"', "    status: open", "    status: done"
                ),
                "6.1-P2",
            ),
            (
                "P3",
                self.replace_after(
                    accepted, '    id: "6.1-P3"', "    status: open", "    status: done"
                ),
                "6.1-P3",
            ),
            (
                "P4",
                self.replace_after(
                    accepted, '    id: "6.1-P4"', "    status: superseded", "    status: done"
                ),
                "6.1-P4",
            ),
            (
                "readiness",
                self.replace_once(
                    accepted, "  current_result: NOT_READY", "  current_result: READY"
                ),
                "NOT_READY",
            ),
            (
                "Epic 6 completion",
                self.replace_once(accepted, "  epic-6: in-progress", "  epic-6: done"),
                "open boundary",
            ),
            (
                "Epic 6 regression",
                self.replace_once(accepted, "  epic-6: in-progress", "  epic-6: backlog"),
                "open boundary",
            ),
            (
                "Story 6.5 missing dependency",
                self.replace_once(
                    accepted, f"{story_6_5}: blocked", f"{story_6_5}: ready-for-dev"
                ),
                "6.1",
            ),
            (
                "Story 6.5 regression",
                self.replace_once(accepted, f"{story_6_5}: blocked", f"{story_6_5}: backlog"),
                "6.5 status",
            ),
            (
                "Epic 7",
                self.replace_once(accepted, "  epic-7: backlog", "  epic-7: in-progress"),
                "open boundary",
            ),
            (
                "Epic 8 opened with Story 8.1 still in backlog",
                self.replace_once(accepted, "  epic-8: backlog", "  epic-8: in-progress"),
                "Epic 8 status must match Story 8.1",
            ),
        )
        for name, sprint, error in cases:
            with self.subTest(name=name):
                with self.assertRaisesRegex(GUARD.GuardViolation, error):
                    self.validate_boundary(
                        sprint=sprint,
                        deferred=self.accepted_deferred(),
                        p0=self.accepted_p0(),
                        record=self.acceptance_record(),
                    )

    def feature_snapshot(self, accepted: bool) -> dict[str, object]:
        return {
            "sprint": self.accepted_sprint() if accepted else self.sprint,
            "deferred": self.accepted_deferred() if accepted else self.deferred,
            "p0": self.accepted_p0() if accepted else self.p0,
            "record": self.acceptance_record() if accepted else None,
        }

    def set_story(self, sprint: str, key: str, status: str) -> str:
        value = GUARD._load_yaml_text(sprint, "fixture")["development_status"][key]
        return self.replace_once(sprint, f"  {key}: {value}", f"  {key}: {status}")

    def test_read_feature_progression_preserves_open_qualification(self) -> None:
        approved_statuses = ("blocked", "ready-for-dev", "in-progress", "review", "done")
        self.assertEqual(set(approved_statuses), GUARD.READ_FEATURE_STATUSES)
        for accepted in (False, True):
            for status in approved_statuses:
                with self.subTest(accepted=accepted, status=status):
                    snapshot = self.feature_snapshot(accepted)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_1_KEY, status)
                    self.assertEqual((6, 7, 8), self.validate_boundary(**snapshot))
                    index = GUARD._load_yaml_text(snapshot["sprint"], "fixture")
                    self.assertEqual("NOT_READY", index["readiness_provenance"]["current_result"])
                    actions = GUARD._action_map(index)
                    for action in ("6.1-P0", "6.1-P2", "6.1-P3"):
                        self.assertEqual((8, "open"), (actions[action]["epic"], actions[action]["status"]))
                    self.assertEqual("superseded", actions["6.1-P4"]["status"])
                    self.assertIs(accepted, actions["6.1-P1R"]["current_candidate_usable"])

    def test_read_feature_keys_and_statuses_fail_closed(self) -> None:
        for key in (GUARD.STORY_6_1_KEY, GUARD.STORY_6_5_KEY):
            line = f"  {key}: blocked"
            candidates = [
                self.replace_once(self.sprint, line + "\n", ""),
                self.replace_once(self.sprint, line, line.replace(key, key + "-renamed")),
                self.replace_once(self.sprint, line, line + "\n" + line),
            ]
            candidates.extend(self.replace_once(self.sprint, line, f"  {key}: {status}")
                              for status in ("released", "accepted", "ready", "backlog", "null"))
            for candidate in candidates:
                with self.subTest(key=key, candidate=candidate[-100:]):
                    error = "duplicate YAML key" if candidate.count(line) == 2 else "."
                    with self.assertRaisesRegex(GUARD.GuardViolation, error):
                        self.validate_boundary(sprint=candidate)

    def test_web_progression_requires_accepted_reads_and_closed_dw1(self) -> None:
        approved_statuses = ("blocked", "ready-for-dev", "in-progress", "review", "done")
        self.assertEqual(set(approved_statuses), GUARD.READ_FEATURE_STATUSES)
        for accepted in (False, True):
            snapshot = self.feature_snapshot(accepted)
            snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_1_KEY, "done")
            for status in approved_statuses[1:]:
                with self.subTest(accepted=accepted, status=status):
                    candidate = dict(snapshot)
                    candidate["sprint"] = self.set_story(candidate["sprint"], GUARD.STORY_6_5_KEY, status)
                    with self.assertRaisesRegex(GUARD.GuardViolation, "DW-1"):
                        self.validate_boundary(**candidate)
                    candidate["deferred"] = self.replace_after(candidate["deferred"], "### DW-1:", "status: open", "status: done")
                    self.assertEqual((6, 7, 8), self.validate_boundary(**candidate))

    def test_web_or_dw1_cannot_advance_with_incomplete_read_dependency(self) -> None:
        dependencies = (
            GUARD.STORY_6_1_KEY,
            "6-2-retrieve-conversation-start-setup-with-admission-truth",
            "6-3-retrieve-assembled-project-context-through-supported-read-models",
            GUARD.STORY_6_4_KEY,
        )
        for accepted in (False, True):
            for key in dependencies:
                for web_advances in (False, True):
                    with self.subTest(accepted=accepted, key=key, web_advances=web_advances):
                        snapshot = self.feature_snapshot(accepted)
                        snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_1_KEY, "done")
                        snapshot["sprint"] = self.set_story(snapshot["sprint"], key, "blocked")
                        snapshot["deferred"] = self.replace_after(snapshot["deferred"], "### DW-1:", "status: open", "status: done")
                        if web_advances:
                            snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_5_KEY, "ready-for-dev")
                        with self.assertRaisesRegex(GUARD.GuardViolation, "requires done Story " + ".".join(key.split("-")[:2])):
                            self.validate_boundary(**snapshot)

    def test_missing_web_read_dependencies_fail_closed(self) -> None:
        for key in ("6-2-retrieve-conversation-start-setup-with-admission-truth",
                    "6-3-retrieve-assembled-project-context-through-supported-read-models"):
            for renamed in (False, True):
                with self.subTest(key=key, renamed=renamed):
                    sprint = self.set_story(self.sprint, GUARD.STORY_6_1_KEY, "done")
                    sprint = self.set_story(sprint, GUARD.STORY_6_5_KEY, "ready-for-dev")
                    line = f"  {key}: done"
                    sprint = self.replace_once(sprint, line, line.replace(key, key + "-renamed") if renamed else "")
                    deferred = self.replace_after(self.deferred, "### DW-1:", "status: open", "status: done")
                    with self.assertRaisesRegex(GUARD.GuardViolation, "requires done Story " + ".".join(key.split("-")[:2])):
                        self.validate_boundary(sprint=sprint, deferred=deferred)

    def test_reparented_actions_keep_exact_owner_and_status(self) -> None:
        for accepted in (False, True):
            for action in ("6.1-P0", "6.1-P1R-remediation", "6.1-P2", "6.1-P3", "6.1-P4"):
                for field, value in (("epic", 7), ("status", "done")):
                    with self.subTest(accepted=accepted, action=action, field=field):
                        snapshot = self.feature_snapshot(accepted)
                        index = GUARD._load_yaml_text(snapshot["sprint"], "fixture")
                        GUARD._action_map(index)[action][field] = value
                        snapshot["sprint"] = _dump_yaml_fast(index)
                        with self.assertRaisesRegex(GUARD.GuardViolation, action):
                            self.validate_boundary(**snapshot)

    def test_creation_contract_action_stays_done_without_opening_story_7_1(self) -> None:
        story_7_1 = "7-1-activate-a-project-with-exactly-one-authorized-folder"
        index = GUARD._load_yaml_text(self.sprint, "fixture")
        actions = GUARD._action_map(index)
        self.assertEqual((7, "done"), (actions["7.1-P1"]["epic"], actions["7.1-P1"]["status"]))
        self.assertEqual((7, "open"), (actions["7.1-P2"]["epic"], actions["7.1-P2"]["status"]))
        self.assertEqual("evidence/epic7/7.1-P1-creation-contract-pin.json", actions["7.1-P1"]["projects_evidence_pin"])
        self.assertEqual("blocked", index["development_status"][story_7_1])
        for accepted in (False, True):
            for status in ("open", "in-progress"):
                with self.subTest(accepted=accepted, status=status):
                    snapshot = self.feature_snapshot(accepted)
                    candidate = GUARD._load_yaml_text(snapshot["sprint"], "fixture")
                    GUARD._action_map(candidate)["7.1-P1"]["status"] = status
                    snapshot["sprint"] = _dump_yaml_fast(candidate)
                    with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P1"):
                        self.validate_boundary(**snapshot)
            with self.subTest(accepted=accepted, story="7.1"):
                snapshot = self.feature_snapshot(accepted)
                snapshot["sprint"] = self.set_story(snapshot["sprint"], story_7_1, "ready-for-dev")
                with self.assertRaises(GUARD.GuardViolation):
                    self.validate_boundary(**snapshot)

    def p2_sprint(
        self, *, status: str = "done", link: str | None = GUARD.P2_PIN_PATH
    ) -> str:
        candidate = GUARD._load_yaml_text(self.sprint, "fixture")
        action = GUARD._action_map(candidate)["7.1-P2"]
        action["status"] = status
        if link is not None:
            action["projects_evidence_pin"] = link
        return _dump_yaml_fast(candidate)

    def p2_fixture(
        self, *, durable_task_rollback_revisions: dict[str, str] | None = None
    ) -> tuple[dict[str, Any], dict[str, bytes]]:
        artifacts: dict[str, bytes] = {}
        if durable_task_rollback_revisions is None:
            durable_task_rollback_revisions = {"EventStore": "d" * 40, "Platform": "e" * 40}

        def artifact(name: str, data: bytes | None = None) -> dict[str, str]:
            path = f"evidence/epic7/7.1-P2-test/{name}.txt"
            if data is None:
                data = f"Synthetic guard fixture for {name}\n".encode()
            artifacts[path] = data
            return {"path": path, "sha256": hashlib.sha256(data).hexdigest()}

        def run(name: str) -> dict[str, Any]:
            return {
                "commands": [f"./qualification.sh {name}"],
                "result": "passed",
                "receipts": [artifact(name)],
            }

        def owner_record(owner: str, revision: str, **details: str) -> dict[str, Any]:
            record = {
                "owner": owner,
                "selectedRevision": revision,
                "scope": artifact(f"{owner}-scope"),
                **details,
            }
            return {"revision": revision, "record": artifact(owner, json.dumps(record).encode())}

        qualification = {
            "owners": {
                "EventStore": owner_record("EventStore", "a" * 40),
                "Platform": owner_record("Platform", "b" * 40),
                "Folders": owner_record("Folders", "c" * 40, contract="2.0.0"),
            },
            "contractVersions": {"durableTask": "1.0.0", "folderProvisioning": "2.0.0"},
            "persistedCases": {
                "admission": run("admission"),
                "recovery": run("recovery"),
                "provisioning": run("provisioning"),
                "compensation": {**run("compensation"), "disposition": "retain"},
            },
            "rollback": {
                "durableTask": {
                    **run("rollback-tasks"),
                    "revisions": durable_task_rollback_revisions,
                },
                "folderProvisioning": {
                    **run("rollback-folders"),
                    "revisions": {"Folders": "f" * 40},
                },
            },
        }
        approved_sha = hashlib.sha256(
            json.dumps(qualification, sort_keys=True, separators=(",", ":")).encode()
        ).hexdigest()
        decisions = {}
        for role in (
            "EventStore Owner", "Platform Owner", "Folders Owner",
            "Solution Architect", "Test Architect",
        ):
            decision = {
                "role": role,
                "decision": "accepted",
                "approver": f"Fixture {role}",
                "timestampUtc": "2026-11-25T07:00:00Z",
                "qualificationSha256": approved_sha,
            }
            decisions[role] = artifact(role, json.dumps(decision).encode())
        pin = {
            "schema": "hexalith.projects.7-1-p2-capability-pin.v1",
            "package": "7.1-P2",
            "qualification": qualification,
            "decisions": decisions,
        }
        return pin, artifacts

    def test_p2_closure_requires_its_fixed_link_and_local_pin(self) -> None:
        pin, artifacts = self.p2_fixture()
        for status, link, error in (
            ("done", None, "fixed capability pin link"),
            ("done", "evidence/another-pin.json", "fixed capability pin link"),
            ("open", GUARD.P2_PIN_PATH, "only when done"),
            ("in-progress", None, "status must be open or done"),
        ):
            with self.subTest(status=status, link=link):
                with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*" + error):
                    self.validate_boundary(
                        sprint=self.p2_sprint(status=status, link=link),
                        p2_pin=pin,
                        p2_artifacts=artifacts,
                    )
        with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2 capability pin"):
            self.validate_boundary(sprint=self.p2_sprint())
        with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*duplicate JSON key"):
            self.validate_boundary(
                sprint=self.p2_sprint(), p2_pin=b'{"package":"7.1-P2","package":"other"}'
            )

    def test_matching_p2_pin_closes_only_the_prerequisite(self) -> None:
        sprint = self.p2_sprint()
        pin, artifacts = self.p2_fixture()
        self.assertEqual(
            (6, 7, 8),
            self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts),
        )
        for key, status in (
            ("7-1-activate-a-project-with-exactly-one-authorized-folder", "ready-for-dev"),
            (GUARD.STORY_8_1_KEY, "review"),
            (GUARD.STORY_8_1_KEY, "done"),
        ):
            with self.subTest(story=key, status=status):
                with self.assertRaises(GUARD.GuardViolation):
                    self.validate_boundary(
                        sprint=self.set_story(sprint, key, status),
                        p2_pin=pin,
                        p2_artifacts=artifacts,
                    )

    def story_7_1_entry_fixture(self) -> tuple[dict[str, Any], dict[str, Any], dict[str, bytes]]:
        sprint = GUARD._load_yaml_text(self.p2_sprint(), "Story 7.1 entry fixture")
        sprint["development_status"][GUARD.STORY_6_7_KEY] = "done"
        sprint["development_status"][GUARD.STORY_7_1_KEY] = "ready-for-dev"
        sprint["story_7_1_entry"] = {
            "result": "READY",
            "record": (GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_ENTRY_PATH).as_posix(),
        }
        p2_pin, artifacts = self.p2_fixture()
        candidate = copy.deepcopy(GUARD.STORY_7_1_ENTRY_CANDIDATE)
        for name, receipt in candidate["prerequisite_receipts"].items():
            data = json.dumps(p2_pin).encode() if name == GUARD.P2_ACTION_ID else f"Accepted {name}\n".encode()
            artifacts[receipt["path"]] = data
            receipt["sha256"] = hashlib.sha256(data).hexdigest()
        overlay = b"Qualified fixture overlay\n"
        candidate["overlay_sha256"] = hashlib.sha256(overlay).hexdigest()
        for name, receipt in candidate["supplemental_receipts"].items():
            data = gzip.compress(overlay, mtime=0) if name == "overlay" else f"Qualified {name}\n".encode()
            artifacts[receipt["path"]] = data
            receipt["sha256"] = hashlib.sha256(data).hexdigest()
        entry = {
            "schema": GUARD.STORY_7_1_ENTRY_SCHEMA,
            "story": "7.1",
            "scope": GUARD.STORY_7_1_ENTRY_SCOPE,
            "result": "READY",
            "timestamp_utc": "2026-11-28T16:00:00Z",
            "candidate": candidate,
            "decisions": {
                role: {"decision": "accept", "approver": GUARD.STORY_7_1_ENTRY_APPROVER, "candidate": "#/candidate"}
                for role in GUARD.STORY_7_1_ENTRY_ROLES
            },
        }
        return sprint, entry, artifacts

    def story_7_1_entry_deferred(self, *, open_entry: int | None = None) -> str:
        result = self.deferred
        for entry_id in (63, 100):
            before, _, after = result.partition(f"### DW-{entry_id}:")
            _, boundary, rest = after.partition("\n### DW-")
            status = "open" if entry_id == open_entry else "done 2026-11-28"
            result = before + f"\n### DW-{entry_id}: Entry fixture\nstatus: {status}\n" + boundary + rest
        return result

    def validate_story_7_1_entry_fixture(
        self, sprint: dict[str, Any], entry: dict[str, Any] | None, artifacts: dict[str, bytes], *,
        deferred: str | None = None,
    ) -> tuple[int, ...]:
        selected = dict(artifacts)
        if entry is not None:
            selected[GUARD.STORY_7_1_ENTRY_PATH] = json.dumps(entry).encode()
        _, approved, _ = self.story_7_1_entry_fixture()
        with mock.patch.object(GUARD, "STORY_7_1_ENTRY_CANDIDATE", approved["candidate"]):
            return self.validate_boundary(
                sprint=_dump_yaml_fast(sprint),
                deferred=self.story_7_1_entry_deferred() if deferred is None else deferred,
                p2_artifacts=selected,
            )

    def test_approved_story_7_1_entry_opens_only_ready_for_dev(self) -> None:
        sprint, entry, artifacts = self.story_7_1_entry_fixture()
        self.assertEqual((6, 7, 8), self.validate_story_7_1_entry_fixture(sprint, entry, artifacts))
        cutover = "7-17-cut-over-project-writes-to-the-sdk-writer"
        for key, status in (
            (GUARD.STORY_7_1_KEY, "in-progress"),
            (GUARD.STORY_7_1_KEY, "done"),
            ("epic-7", "in-progress"),
            (cutover, "ready-for-dev"),
        ):
            with self.subTest(key=key, status=status):
                changed = copy.deepcopy(sprint)
                changed["development_status"][key] = status
                with self.assertRaisesRegex(GUARD.GuardViolation, "development statuses exceed"):
                    self.validate_story_7_1_entry_fixture(changed, entry, artifacts)
        sprint["readiness_provenance"]["current_result"] = "READY"
        with self.assertRaisesRegex(GUARD.GuardViolation, "implementation readiness must remain NOT_READY"):
            self.validate_story_7_1_entry_fixture(sprint, entry, artifacts)

    def test_story_7_1_entry_requires_each_owner_and_exact_evidence(self) -> None:
        sprint, entry, artifacts = self.story_7_1_entry_fixture()
        with self.assertRaisesRegex(GUARD.GuardViolation, "Story 7.1 entry.*cannot be resolved"):
            self.validate_story_7_1_entry_fixture(sprint, None, artifacts)
        for role in GUARD.STORY_7_1_ENTRY_ROLES:
            with self.subTest(role=role):
                changed = copy.deepcopy(entry)
                del changed["decisions"][role]
                with self.assertRaisesRegex(GUARD.GuardViolation, "Story 7.1 entry decisions"):
                    self.validate_story_7_1_entry_fixture(sprint, changed, artifacts)
                changed["decisions"][role] = {**entry["decisions"][role], "decision": "withhold"}
                with self.assertRaisesRegex(GUARD.GuardViolation, role):
                    self.validate_story_7_1_entry_fixture(sprint, changed, artifacts)
                changed["decisions"][role] = {**entry["decisions"][role], "approver": "Someone Else"}
                with self.assertRaisesRegex(GUARD.GuardViolation, "authorized approver"):
                    self.validate_story_7_1_entry_fixture(sprint, changed, artifacts)
        changed = copy.deepcopy(entry)
        changed["candidate"]["overlay_sha256"] = "0" * 64
        with self.assertRaisesRegex(GUARD.GuardViolation, "qualified candidate differs"):
            self.validate_story_7_1_entry_fixture(sprint, changed, artifacts)
        changed = {**entry, "timestamp_utc": "2026-11-28T15:55:26Z"}
        with self.assertRaisesRegex(GUARD.GuardViolation, "predates the qualified evidence"):
            self.validate_story_7_1_entry_fixture(sprint, changed, artifacts)
        dw63 = GUARD.STORY_7_1_PREREQUISITE_RECEIPTS["DW-63"]["path"]
        wrong_receipts = {**artifacts, dw63: b"Edited evidence"}
        with self.assertRaisesRegex(GUARD.GuardViolation, "DW-63 receipt.*SHA-256 differs"):
            self.validate_story_7_1_entry_fixture(sprint, entry, wrong_receipts)
        changed = copy.deepcopy(entry)
        changed["candidate"]["prerequisite_receipts"]["DW-63"]["sha256"] = hashlib.sha256(wrong_receipts[dw63]).hexdigest()
        with self.assertRaisesRegex(GUARD.GuardViolation, "qualified candidate differs"):
            self.validate_story_7_1_entry_fixture(sprint, changed, wrong_receipts)
        for name, receipt in entry["candidate"]["supplemental_receipts"].items():
            with self.subTest(receipt=name):
                missing = dict(artifacts)
                del missing[receipt["path"]]
                with self.assertRaisesRegex(GUARD.GuardViolation, f"{name} receipt.*cannot be resolved"):
                    self.validate_story_7_1_entry_fixture(sprint, entry, missing)

    def test_story_7_1_entry_requires_closed_prerequisites(self) -> None:
        sprint, entry, artifacts = self.story_7_1_entry_fixture()
        changed = copy.deepcopy(sprint)
        changed["development_status"][GUARD.STORY_6_7_KEY] = "backlog"
        with self.assertRaisesRegex(GUARD.GuardViolation, "requires Story 6.7 done"):
            self.validate_story_7_1_entry_fixture(changed, entry, artifacts)
        for package in ("7.1-P1", GUARD.P2_ACTION_ID):
            with self.subTest(package=package):
                changed = copy.deepcopy(sprint)
                GUARD._action_map(changed)[package]["status"] = "open"
                with self.assertRaisesRegex(GUARD.GuardViolation, f"requires {package} done"):
                    self.validate_story_7_1_entry_fixture(changed, entry, artifacts)
        for entry_id in (63, 100):
            with self.subTest(entry_id=entry_id):
                deferred = self.story_7_1_entry_deferred(open_entry=entry_id)
                with self.assertRaisesRegex(GUARD.GuardViolation, f"requires DW-{entry_id} done"):
                    self.validate_story_7_1_entry_fixture(sprint, entry, artifacts, deferred=deferred)

    def test_incomplete_p2_qualification_fails_closed(self) -> None:
        sprint = self.p2_sprint()
        for fields, error in (
            (("owners", "Platform"), "owners"),
            (("owners", "Folders", "record"), "Folders capability"),
            (("contractVersions", "folderProvisioning"), "contract versions"),
            (("persistedCases", "admission"), "persisted cases"),
            (("persistedCases", "recovery", "receipts"), "persisted recovery"),
            (("persistedCases", "provisioning", "commands"), "persisted provisioning"),
            (("persistedCases", "compensation", "disposition"), "persisted compensation"),
            (("rollback", "durableTask"), "rollback"),
            (("rollback", "folderProvisioning", "result"), "folderProvisioning rollback"),
        ):
            with self.subTest(fields=fields):
                pin, artifacts = self.p2_fixture()
                container = pin["qualification"]
                for field in fields[:-1]:
                    container = container[field]
                del container[fields[-1]]
                with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*" + error):
                    self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts)

    def test_p2_rollback_requires_platform_revision_even_with_matching_approvals(self) -> None:
        pin, artifacts = self.p2_fixture(durable_task_rollback_revisions={"EventStore": "d" * 40})
        with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*durableTask rollback revisions.*Platform"):
            self.validate_boundary(sprint=self.p2_sprint(), p2_pin=pin, p2_artifacts=artifacts)

    def test_missing_or_changed_p2_artifacts_fail_closed(self) -> None:
        sprint = self.p2_sprint()
        _, fixture = self.p2_fixture()
        for artifact_path in fixture:
            for present in (False, True):
                with self.subTest(path=artifact_path, present=present):
                    pin, artifacts = self.p2_fixture()
                    if present:
                        artifacts[artifact_path] += b"modified"
                    else:
                        del artifacts[artifact_path]
                    with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*artifact"):
                        self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts)

    def test_p2_recovery_receipt_symlink_fails_closed(self) -> None:
        pin, artifacts = self.p2_fixture()
        receipt = pin["qualification"]["persistedCases"]["recovery"]["receipts"][0]
        with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*recovery.*symlink"):
            self.validate_boundary(
                sprint=self.p2_sprint(),
                p2_pin=pin,
                p2_artifacts=artifacts,
                p2_symlink=receipt["path"],
            )

    def test_invalid_p2_evidence_values_fail_closed(self) -> None:
        sprint = self.p2_sprint()
        for section, key, field, value, error in (
            ("owners", "EventStore", "revision", "ae1143bd", "full commit revision"),
            ("owners", "Platform", "revision", "1" * 40, "record owner or revision differs"),
            ("persistedCases", "admission", "commands", [" "], "verification commands"),
            ("persistedCases", "compensation", "disposition", "delete", "compensation disposition"),
            ("rollback", "durableTask", "result", "failed", "passing result"),
            ("rollback", "folderProvisioning", "receipts", [], "native receipts"),
        ):
            with self.subTest(section=section, key=key, field=field):
                pin, artifacts = self.p2_fixture()
                pin["qualification"][section][key][field] = value
                with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*" + error):
                    self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts)

        pin, artifacts = self.p2_fixture()
        pin["qualification"]["owners"]["Folders"]["record"]["path"] = "../Folders.txt"
        with self.assertRaisesRegex(GUARD.GuardViolation, "Folders.*relative artifact path"):
            self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts)

    def test_p2_approvals_require_each_role_and_the_same_qualification(self) -> None:
        sprint = self.p2_sprint()
        pin, _ = self.p2_fixture()
        for role in pin["decisions"]:
            for field, value in (
                (None, None),
                ("role", "Unrelated Owner"),
                ("decision", "pending"),
                ("timestampUtc", "2026-11-25"),
                ("qualificationSha256", "0" * 64),
            ):
                with self.subTest(role=role, field=field):
                    candidate, artifacts = self.p2_fixture()
                    decisions = candidate["decisions"]
                    if field is None:
                        del decisions[role]
                    else:
                        reference = decisions[role]
                        path = reference["path"]
                        decision = json.loads(artifacts[path])
                        decision[field] = value
                        artifacts[path] = json.dumps(decision).encode()
                        reference["sha256"] = hashlib.sha256(artifacts[path]).hexdigest()
                    with self.assertRaisesRegex(GUARD.GuardViolation, "7.1-P2.*" + role):
                        self.validate_boundary(sprint=sprint, p2_pin=candidate, p2_artifacts=artifacts)

        pin, artifacts = self.p2_fixture()
        pin["qualification"]["persistedCases"]["recovery"]["commands"] = ["./other-replay.sh"]
        with self.assertRaisesRegex(GUARD.GuardViolation, "qualification SHA-256 differs"):
            self.validate_boundary(sprint=sprint, p2_pin=pin, p2_artifacts=artifacts)

    def test_dw1_status_and_inventory_fail_closed(self) -> None:
        for candidate in (
            self.replace_after(self.deferred, "### DW-1:", "status: open", "status: accepted"),
            self.deferred.replace("### DW-1:", "### DW-999:", 1),
            self.deferred + "\n### DW-1: Duplicate\nstatus: open\n",
        ):
            with self.subTest(candidate=candidate[-100:]):
                with self.assertRaisesRegex(GUARD.GuardViolation, "DW-1"):
                    self.validate_boundary(deferred=candidate)

    def test_conflicting_dw1_status_fields_fail_closed(self) -> None:
        for accepted in (False, True):
            for extra in ('status: "open"', 'status: open # conflicting status',
                          'status: "open" # conflicting status', '  status: open'):
                with self.subTest(accepted=accepted, extra=extra):
                    snapshot = self.feature_snapshot(accepted)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_1_KEY, "done")
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_5_KEY, "ready-for-dev")
                    snapshot["deferred"] = self.replace_after(
                        snapshot["deferred"], "### DW-1:", "status: open", "status: done\n" + extra)
                    with self.assertRaisesRegex(GUARD.GuardViolation, "DW-1 must contain exactly one status field"):
                        self.validate_boundary(**snapshot)

    def test_contracts_split_story_can_progress_without_opening_other_gates(self) -> None:
        approved_statuses = ("backlog", "blocked", "ready-for-dev", "in-progress", "review", "done")
        self.assertEqual(set(approved_statuses), GUARD.SCHEDULED_STORY_STATUSES)
        story_6_7 = "6-7-cut-over-supported-reads-while-preserving-compatibility-and-rollback"
        for accepted in (False, True):
            for status in approved_statuses:
                with self.subTest(accepted=accepted, status=status):
                    snapshot = self.feature_snapshot(accepted)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_8_KEY, status)
                    self.assertEqual((6, 7, 8), self.validate_boundary(**snapshot))
                    index = GUARD._load_yaml_text(snapshot["sprint"], "fixture")
                    development = index["development_status"]
                    self.assertEqual("backlog", development[GUARD.STORY_6_6_KEY])
                    self.assertEqual("backlog", development[story_6_7])
                    self.assertEqual("NOT_READY", index["readiness_provenance"]["current_result"])

    def test_cli_progression_requires_done_split_and_done_dw55(self) -> None:
        for accepted in (False, True):
            for status in ("blocked", "ready-for-dev", "in-progress", "review", "done"):
                with self.subTest(accepted=accepted, status=status):
                    snapshot = self.feature_snapshot(accepted)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_6_KEY, status)
                    for split_status in ("backlog", "review"):
                        snapshot["sprint"] = self.set_story(
                            snapshot["sprint"], GUARD.STORY_6_8_KEY, split_status)
                        with self.assertRaisesRegex(GUARD.GuardViolation, "requires done Story 6.8"):
                            self.validate_boundary(**snapshot)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_8_KEY, "done")
                    with self.assertRaisesRegex(GUARD.GuardViolation, "requires DW-55 done"):
                        self.validate_boundary(**snapshot)
                    snapshot["deferred"] = self.replace_after(
                        snapshot["deferred"], "### DW-55:", "status: open", "status: done")
                    self.assertEqual((6, 7, 8), self.validate_boundary(**snapshot))

    def test_read_cutover_story_can_progress_without_opening_other_gates(self) -> None:
        approved_statuses = ("backlog", "blocked", "ready-for-dev", "in-progress", "review", "done")
        self.assertEqual(set(approved_statuses), GUARD.SCHEDULED_STORY_STATUSES)
        story_7_1 = "7-1-activate-a-project-with-exactly-one-authorized-folder"
        for accepted in (False, True):
            for status in approved_statuses:
                with self.subTest(accepted=accepted, status=status):
                    snapshot = self.feature_snapshot(accepted)
                    snapshot["sprint"] = self.set_story(snapshot["sprint"], GUARD.STORY_6_7_KEY, status)
                    self.assertEqual((6, 7, 8), self.validate_boundary(**snapshot))
                    index = GUARD._load_yaml_text(snapshot["sprint"], "fixture")
                    self.assertEqual("blocked", index["development_status"][story_7_1])
                    self.assertEqual("NOT_READY", index["readiness_provenance"]["current_result"])

    def test_early_audit_development_keeps_acceptance_and_other_stories_gated(self) -> None:
        cases = (
            ("backlog", "backlog"), ("ready-for-dev", "backlog"),
            ("ready-for-dev", "in-progress"), ("in-progress", "in-progress"),
            ("blocked", "backlog"), ("blocked", "in-progress"),
        )
        for story, epic in cases:
            with self.subTest(story=story, epic=epic):
                index = _load_yaml_fast(self.sprint)
                status = index["development_status"]
                status.update({GUARD.STORY_8_1_KEY: story, "epic-8": epic})
                GUARD._validate_scheduling(index)

        for key, value in (
            (GUARD.STORY_8_1_KEY, "review"), (GUARD.STORY_8_1_KEY, "done"),
            (GUARD.STORY_8_1_KEY, "unknown"), (GUARD.STORY_8_1_KEY, None),
            ("epic-8", "backlog"), ("epic-8", "done"),
            ("8-2-create-a-bounded-safe-diagnostic-export", "in-progress"),
            ("7-1-activate-a-project-with-exactly-one-authorized-folder", "in-progress"),
        ):
            with self.subTest(key=key, value=value):
                index = _load_yaml_fast(self.sprint)
                status = index["development_status"]
                status.update({GUARD.STORY_8_1_KEY: "in-progress", "epic-8": "in-progress"})
                if value is None:
                    del status[key]
                else:
                    status[key] = value
                with self.assertRaises(GUARD.GuardViolation):
                    GUARD._validate_scheduling(index)

    def test_scheduled_story_keys_and_statuses_fail_closed(self) -> None:
        for key in (GUARD.STORY_6_6_KEY, GUARD.STORY_6_8_KEY, GUARD.STORY_6_7_KEY):
            line = f"  {key}: backlog"
            candidates = [
                self.replace_once(self.sprint, line + "\n", ""),
                self.replace_once(self.sprint, line, line.replace(key, key + "-renamed")),
                self.replace_once(self.sprint, line, line + "\n" + line),
            ]
            candidates.extend(self.replace_once(self.sprint, line, f"  {key}: {status}")
                              for status in ("released", "accepted", "ready", "null"))
            for candidate in candidates:
                with self.subTest(key=key, candidate=candidate[-100:]):
                    error = "duplicate YAML key" if candidate.count(line) == 2 else "scheduled status|must be a string"
                    with self.assertRaisesRegex(GUARD.GuardViolation, error):
                        self.validate_boundary(sprint=candidate)

    def test_retrospective_keeps_the_existing_action_inventory_and_scheduling_gates(self) -> None:
        sprint = GUARD._load_yaml_text(GUARD.DEFAULT_SPRINT_STATUS.read_text(), "active sprint")
        development = sprint["development_status"]
        self.assertEqual("done", development[GUARD.EPIC6_RETRO_KEY])
        self.assertEqual("in-progress", development["epic-6"])
        actions = GUARD._action_map(sprint)
        item = actions[GUARD.EPIC6_RETRO_ACTION_IDS[0]]
        for field, invalid in (("epic", 8), ("status", "released"), ("id", "unapproved-action")):
            with self.subTest(field=field):
                old = item[field]
                item[field] = invalid
                with self.assertRaises(GUARD.GuardViolation):
                    GUARD._action_map(sprint)
                item[field] = old

        development[GUARD.EPIC6_RETRO_KEY] = "optional"
        with self.assertRaisesRegex(GUARD.GuardViolation, "action inventory"):
            GUARD._action_map(sprint)
        sprint["action_items"] = [
            item for item in sprint["action_items"] if item.get("id") not in GUARD.EPIC6_RETRO_ACTION_IDS
        ]
        sprint.pop("story_7_1_entry", None)
        development[GUARD.STORY_7_1_KEY] = "blocked"
        GUARD._validate_scheduling(sprint)
        self.assertEqual(tuple(GUARD.ACTION_STATUSES), tuple(GUARD._action_map(sprint)))

    def test_active_repository_index_passes(self) -> None:
        self.assertEqual((6, 7, 8), GUARD.validate_index())

    def test_p0_capability_fields_cannot_advance_or_regress(self) -> None:
        capabilities = GUARD._p0_fields(self.p0, "P0 fixture")["capability_status"]
        cases = [(field, "accepted") for field in capabilities]
        cases.extend(
            (
                ("persisted_runner", "not-available"),
                ("published_tools", "published-stale-pin-not-supported"),
                ("published_tools", "released-6.12.2"),
                ("supported_composition", "not-implemented"),
                ("persisted_qualification", "not-run"),
            )
        )
        for field, value in cases:
            for accepted in (False, True):
                with self.subTest(field=field, value=value, p1r_accepted=accepted):
                    candidate = self.replace_once(
                        self.accepted_p0() if accepted else self.p0,
                        f"  {field}: {capabilities[field]}\n",
                        f"  {field}: {value}\n",
                    )
                    with self.assertRaisesRegex(GUARD.GuardViolation, "P0 capability_status"):
                        self.validate_boundary(
                            sprint=self.accepted_sprint() if accepted else None,
                            deferred=self.accepted_deferred() if accepted else None,
                            p0=candidate,
                            record=self.acceptance_record() if accepted else None,
                        )

    def test_each_p0_blocker_must_remain_in_the_recorded_order(self) -> None:
        for accepted in (False, True):
            baseline = self.accepted_p0() if accepted else self.p0
            blockers = GUARD._p0_fields(baseline, "P0 fixture")["blocked_by"]
            candidates = [blockers[:index] + blockers[index + 1 :] for index in range(len(blockers))]
            candidates.append(tuple(reversed(blockers)))
            for candidate_blockers in candidates:
                with self.subTest(blockers=candidate_blockers, p1r_accepted=accepted):
                    candidate = self.replace_once(
                        baseline,
                        f"blocked_by: [{', '.join(blockers)}]",
                        f"blocked_by: [{', '.join(candidate_blockers)}]",
                    )
                    with self.assertRaisesRegex(GUARD.GuardViolation, "P0 blocked_by"):
                        self.validate_boundary(
                            sprint=self.accepted_sprint() if accepted else None,
                            deferred=self.accepted_deferred() if accepted else None,
                            p0=candidate,
                            record=self.acceptance_record() if accepted else None,
                        )

    def test_p0_capability_inventory_must_remain_exact(self) -> None:
        line = "  published_tools: released-6.12.1\n"
        for replacement in ("", line + "  unknown_capability: accepted\n"):
            with self.subTest(replacement=replacement):
                candidate = self.replace_once(self.p0, line, replacement)
                with self.assertRaisesRegex(GUARD.GuardViolation, "P0 capability_status"):
                    self.validate_boundary(p0=candidate)

    def test_duplicate_p0_capability_fields_fail_closed(self) -> None:
        for field, value in (
            ("manifest_contract", "implemented-unaccepted"),
            ("published_tools", "released-6.12.1"),
        ):
            for duplicate_value in (value, "accepted"):
                with self.subTest(field=field, duplicate_value=duplicate_value):
                    line = f"  {field}: {value}\n"
                    candidate = self.replace_once(
                        self.p0, line, line + f"  {field}: {duplicate_value}\n"
                    )
                    with self.assertRaisesRegex(GUARD.GuardViolation, "unique named fields"):
                        self.validate_boundary(p0=candidate)

    def test_versioned_p0_capability_values_reject_trailing_content(self) -> None:
        for suffix in (" accepted", ": accepted", " # accepted", "\taccepted"):
            with self.subTest(suffix=suffix):
                line = "  published_tools: released-6.12.1"
                candidate = self.replace_once(self.p0, line + "\n", line + suffix + "\n")
                with self.assertRaisesRegex(GUARD.GuardViolation, "unique named fields"):
                    self.validate_boundary(p0=candidate)

    def test_acceptance_record_symlink_fails_closed(self) -> None:
        with self.assertRaisesRegex(GUARD.GuardViolation, "symlink"):
            self.validate_boundary(
                sprint=self.accepted_sprint(),
                deferred=self.accepted_deferred(),
                p0=self.accepted_p0(),
                record=self.acceptance_record(),
                symlink_record=True,
            )

    def test_malformed_json_fails_closed(self) -> None:
        with self.assertRaisesRegex(GUARD.GuardViolation, "malformed acceptance record"):
            self.validate_boundary(
                sprint=self.accepted_sprint(),
                deferred=self.accepted_deferred(),
                p0=self.accepted_p0(),
                record=b'{"schema":',
            )

    def test_invalid_utf8_fails_closed(self) -> None:
        with self.assertRaisesRegex(GUARD.GuardViolation, "cannot read sprint status"):
            self.validate_boundary(sprint=b"\xff")

    def test_current_production_epics_are_allowed(self) -> None:
        for epic, story in ((6, 1), (6, 4), (7, 15), (8, 11)):
            with self.subTest(epic=epic):
                self.assertEqual((epic, story), GUARD.validate_story_request(f"{epic}.{story}"))

    def test_story_mode_uses_all_supplied_paths_and_reads_sprint_once(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            workspace = Path(directory)
            sprint_path = workspace / "candidate-sprint.yaml"
            deferred_path = workspace / "candidate-deferred.md"
            p0_path = workspace / "candidate-p0.md"
            sprint_path.write_text(self.sprint, encoding="utf-8")
            deferred_path.write_text(self.deferred, encoding="utf-8")
            p0_path.write_text(self.p0, encoding="utf-8")

            with mock.patch.object(
                GUARD, "_read_text", wraps=GUARD._read_text
            ) as read_text:
                self.assertEqual(
                    (6, 1),
                    GUARD.validate_story_request(
                        "6.1",
                        sprint_path,
                        deferred_path,
                        p0_path,
                        workspace_root=workspace,
                    ),
                )

            read_paths = [call.args[0] for call in read_text.call_args_list]
            self.assertEqual(1, read_paths.count(sprint_path))
            self.assertEqual({sprint_path, deferred_path, p0_path}, set(read_paths))

    def test_historical_and_unknown_stories_are_rejected(self) -> None:
        for story_id in ("1.1", "5.12", "9.1", "6.1.2", "epic-6"):
            with self.subTest(story_id=story_id):
                with self.assertRaises(GUARD.GuardViolation):
                    GUARD.assert_story_allowed(story_id)
        with self.assertRaisesRegex(GUARD.GuardViolation, "exactly one"):
            GUARD.validate_story_request("6.999")

    def test_scheduling_authority_and_history_fail_closed(self) -> None:
        mutations = (
            self.replace_once(
                self.sprint,
                "production_authority_epics: [6, 7, 8]",
                "production_authority_epics: [5, 6, 7, 8]",
            ),
            self.replace_once(
                self.sprint,
                "  1-1-module-scaffold-build-ci-wiring: done",
                "  1-1-module-scaffold-build-ci-wiring: backlog",
            ),
            self.sprint + "\nproduction_authority_epics: [6, 7, 8]\n",
        )
        for candidate in mutations:
            with self.subTest(candidate=candidate[-80:]):
                with self.assertRaises(GUARD.GuardViolation):
                    self.validate_boundary(sprint=candidate)

    def test_command_line_exit_codes_enforce_the_boundary(self) -> None:
        environment = {**os.environ, "PYTHONDONTWRITEBYTECODE": "1"}
        for arguments, expected in (
            (("--validate-index",), 0),
            (("--story-id", "6.1"), 0),
            (("--story-id", "6.4"), 0),
            (("--story-id", "1.1"), 1),
        ):
            with self.subTest(arguments=arguments):
                completed = subprocess.run(
                    [sys.executable, str(GUARD_PATH), *arguments],
                    cwd=PROJECT_ROOT,
                    env=environment,
                    capture_output=True,
                    text=True,
                    check=False,
                )
                self.assertEqual(expected, completed.returncode, completed.stderr)



class V7ProductionAuthorityTests(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.workspace = Path(directory.name)
        self.initiative = self.workspace / GUARD.V7_INITIATIVE
        source = PROJECT_ROOT / GUARD.V7_INITIATIVE
        shutil.copytree(source, self.initiative)
        relative = Path("_bmad/method/scripts")
        for name in ("tickets.py", "frontmatter.py"):
            target = self.workspace / relative / name
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(PROJECT_ROOT / relative / name, target)
        artifacts = self.workspace / GUARD.P2_ARTIFACTS_DIR
        artifacts.mkdir(parents=True, exist_ok=True)
        for report in (PROJECT_ROOT / GUARD.P2_ARTIFACTS_DIR).glob("epic-?-retro-*.md"):
            shutil.copyfile(report, artifacts / report.name)
        self.legacy = artifacts / GUARD.DEFAULT_SPRINT_STATUS.name
        shutil.copyfile(GUARD.DEFAULT_SPRINT_STATUS, self.legacy)

    def plan(self, key: str) -> Path:
        name = f"story-{key.split('-', 2)[2]}-plan.md"
        return next(self.initiative.glob(f"tickets/*/tickets/{name}"))

    def replace(self, path: Path, old: str, new: str) -> None:
        before = path.read_text(encoding="utf-8")
        self.assertIn(old, before)
        path.write_text(before.replace(old, new, 1), encoding="utf-8")

    def index(self) -> dict[str, Any]:
        return GUARD._load_v7_index(self.workspace)

    def ready_7_1_index(self) -> dict[str, Any]:
        index = self.index()
        index.pop("story_7_1_source_closure", None)
        index["development_status"][GUARD.STORY_7_1_KEY] = "ready-for-dev"
        index["development_status"]["epic-7"] = "backlog"
        return index

    def test_v7_keeps_historical_status_and_order_immutable(self) -> None:
        entries = GUARD.parse_development_status(self.index())
        history = [pair for pair in entries if GUARD.tracking_key_epic(pair[0]) in GUARD.HISTORICAL_EPICS]
        self.assertTrue(all(status == "done" for _, status in history))
        self.assertEqual(38, sum(1 for key, _ in history if not key.startswith("epic-")))
        self.assertEqual(GUARD.EXPECTED_HISTORICAL_STATUS_SHA256, GUARD.historical_status_sha256(entries))

    def test_default_authority_does_not_read_altered_legacy_index(self) -> None:
        expected = self.index()
        self.legacy.write_text("invalid YAML [", encoding="utf-8")
        self.assertEqual(expected, self.index())
        with mock.patch.object(GUARD, "_load_v7_index", return_value=self.index()):
            self.assertEqual((6, 7, 8), GUARD.validate_index())
            with self.assertRaisesRegex(GUARD.GuardViolation, "cannot start from blocked"):
                GUARD.validate_story_start("8.1")

    def test_missing_v7_ledger_does_not_fall_back_to_valid_legacy(self) -> None:
        (self.initiative / "production-authority.yaml").unlink()
        with self.assertRaisesRegex(GUARD.GuardViolation, "v7 authority ledger"):
            GUARD.validate_index(workspace_root=self.workspace)

    def test_ledger_cannot_supply_a_second_status_source(self) -> None:
        ledger = self.initiative / "production-authority.yaml"
        with ledger.open("a", encoding="utf-8") as f:
            f.write("\ndevelopment_status: {}\n")
        with self.assertRaisesRegex(GUARD.GuardViolation, "duplicate status source"):
            self.index()

    def test_story_identity_cannot_drift_from_v6_key(self) -> None:
        original = self.plan(GUARD.STORY_6_1_KEY).parent / "tickets.toml"
        self.replace(original, f'v6_key = "{GUARD.STORY_6_1_KEY}"', 'v6_key = "6-2-wrong-story"')
        with self.assertRaisesRegex(GUARD.GuardViolation, "invalid or duplicate story id/v6_key"):
            self.index()

    def test_duplicate_entry_is_rejected_by_bmad_reader(self) -> None:
        original = self.plan(GUARD.STORY_6_1_KEY).parent / "tickets.toml"
        with original.open("a", encoding="utf-8") as f:
            f.write('\n[[entry]]\nid = 1\ntype = "story"\ntitle = "Duplicate"\n')
        with self.assertRaisesRegex(GUARD.GuardViolation, "two entries with id 1"):
            self.index()

    def test_orphan_plan_is_rejected_by_bmad_reader(self) -> None:
        self.replace(self.plan(GUARD.STORY_6_1_KEY), "ticket: 1", "ticket: 900")
        with self.assertRaisesRegex(GUARD.GuardViolation, "names no entry"):
            self.index()

    def test_duplicate_plan_is_rejected_by_bmad_reader(self) -> None:
        path = self.plan(GUARD.STORY_6_1_KEY)
        shutil.copyfile(path, path.with_name("story-duplicate-plan.md"))
        with self.assertRaisesRegex(GUARD.GuardViolation, "both plans for ticket"):
            self.index()

    def test_stale_plan_identity_is_rejected_even_when_bmad_joins_it(self) -> None:
        self.replace(self.plan(GUARD.STORY_6_1_KEY), GUARD.STORY_6_1_KEY, "6-1-stale-key")
        with self.assertRaisesRegex(GUARD.GuardViolation, "stale"):
            self.index()

    def test_duplicate_plan_status_is_rejected(self) -> None:
        self.replace(self.plan(GUARD.STORY_6_1_KEY), 'status: "done"', 'status: "blocked"\nstatus: "done"')
        with self.assertRaisesRegex(GUARD.GuardViolation, "duplicate YAML key"):
            self.index()

    def test_v7_dropped_status_requires_a_separate_policy_decision(self) -> None:
        self.replace(self.plan(GUARD.STORY_6_1_KEY), 'status: "done"', 'status: "dropped"')
        with self.assertRaisesRegex(GUARD.GuardViolation, "unsupported v7 plan status"):
            self.index()

    def test_v7_allowed_fixture_transition_is_observed_by_authority(self) -> None:
        path = self.plan(GUARD.STORY_6_5_KEY)
        current = GUARD._v7_frontmatter(path, "fixture")["status"]
        candidate = "in-progress" if current == "in-review" else "in-review"
        expected = GUARD.V7_PLAN_STATES[candidate]
        original_line = next(line for line in path.read_text().splitlines() if line.startswith("status: "))
        self.replace(path, original_line, f"status: {candidate}")
        observed = self.index()
        self.assertEqual(expected, observed["development_status"][GUARD.STORY_6_5_KEY])
        # Feed the candidate tree into the live evidence checks without duplicating
        # the accepted P1R, P0 and 7.1 evidence trees in each unit-test fixture.
        with mock.patch.object(GUARD, "_load_v7_index", return_value=observed):
            observed["development_status"]["epic-6"] = "in-progress"
            self.assertIn((GUARD.STORY_6_5_KEY, expected), GUARD._validated_index_entries())

            observed["development_status"]["epic-6"] = "done"
            with self.assertRaisesRegex(GUARD.GuardViolation, "all Epic 6 stories done"):
                GUARD.validate_index()

    def test_v7_plan_cannot_open_an_immutable_historical_story(self) -> None:
        key = "1-1-module-scaffold-build-ci-wiring"
        self.replace(self.plan(key), 'status: "done"', 'status: "ready-for-dev"')
        with mock.patch.object(GUARD, "_load_v7_index", return_value=self.index()):
            with self.assertRaisesRegex(GUARD.GuardViolation, "historical .* remain done"):
                GUARD.validate_index()

    def test_retrospective_rejection_cannot_be_promoted_on_board(self) -> None:
        retro = next(self.initiative.glob("tickets/epic-chatbot*/*-retrospective.md"))
        self.replace(retro, '"rejected"', '"accepted"')
        with self.assertRaisesRegex(GUARD.GuardViolation, "verdict differs"):
            self.index()

    def test_start_rejects_backlog_blocked_and_done_without_changing_membership(self) -> None:
        for story, status in (("7.1", "done"), ("7.2", "backlog"), ("8.1", "blocked"), ("8.8", "blocked"),
                              ("8.11", "blocked"), ("6.7", "done")):
            with self.subTest(story=story):
                self.assertEqual(GUARD.requested_story_parts(story), GUARD.validate_story_request(story))
                with self.assertRaisesRegex(GUARD.GuardViolation, f"cannot start from {status}"):
                    GUARD.validate_story_start(story)

    def test_story_7_1_pending_g6_allows_only_isolated_scope(self) -> None:
        index = self.ready_7_1_index()
        index["story_7_1_governed"] = {
            "status": "gated",
            "matching_g6": "pending",
            "dapr_runtime_version": "1.19.2",
        }
        g6 = index["qualification_gates"]["G-6"]
        g6["status"] = g6["current_checkout_status"] = "pending-matching-story-7-1"
        with mock.patch.object(GUARD, "_load_v7_index", return_value=index):
            with self.assertRaisesRegex(GUARD.GuardViolation, "pending matching G-6"):
                GUARD.validate_story_start("7.1")
            self.assertEqual((7, 1), GUARD.validate_story_start("7.1", GUARD.ISOLATED_ENTRY_SCOPE))

    def test_story_7_1_governed_acceptance_does_not_open_other_scopes(self) -> None:
        with mock.patch.object(GUARD, "_load_v7_index", return_value=self.ready_7_1_index()):
            self.assertEqual((7, 1), GUARD.validate_story_start("7.1", GUARD.ISOLATED_ENTRY_SCOPE))
            for story, scope in (("7.1", GUARD.ISOLATED_ENTRY_SCOPE), ("7.2", "governed")):
                with self.subTest(story=story, scope=scope), self.assertRaisesRegex(
                    GUARD.GuardViolation, "only supported for the governed Story 7.1"
                ):
                    GUARD.validate_story_start(story, scope, source_checkout=self.workspace)

    def test_story_7_1_requires_exact_governed_source(self) -> None:
        checkout = self.workspace.resolve()
        with mock.patch.object(GUARD, "_load_v7_index", return_value=self.ready_7_1_index()):
            for label, sign_off in (
                ("ea27e0ac merge", GUARD.STORY_7_1_G6_MERGE_SIGN_OFF),
                ("d29c3433 preserved", GUARD.STORY_7_1_G6_SUCCESSOR_SIGN_OFF),
                ("5a42aabc preserved", GUARD.STORY_7_1_G6_SIGN_OFF),
            ):
                with self.subTest(candidate=label):
                    path = PROJECT_ROOT / GUARD.P2_ARTIFACTS_DIR / sign_off["path"]
                    candidate = json.loads(path.read_bytes())["candidate"]
                    links = candidate["rootGitlinks"]
                    qualified = candidate["projectsRevision"]
                    revision_output = f"{checkout}\n{qualified}\n"
                    tree_output = "".join(f"160000 commit {commit}\t{name}\0" for name, commit in links.items())
                    submodule_output = "".join(f" {commit} {name} (tag)\n" for name, commit in links.items())
                    verified_checkouts = [revision_output, tree_output, submodule_output]
                    clean_indexes = [""] * (len(links) + 1)
                    with mock.patch.object(
                        GUARD, "_checkout_git", side_effect=[*verified_checkouts, *clean_indexes, ""]
                    ) as git:
                        self.assertEqual((7, 1), GUARD.validate_story_start("7.1", source_checkout=checkout))
                        self.assertEqual(checkout, git.call_args_list[0].args[0])

                    cases = (
                        ("checkout root", [f"{checkout.parent}\n{qualified}\n"]),
                        ("qualified Projects revision", [f"{checkout}\n{'0' * 40}\n"]),
                        ("committed root gitlinks", [revision_output, tree_output.replace(next(iter(links.values())), "0" * 40)]),
                        ("committed root gitlinks", [revision_output, tree_output.split("\0", 1)[1]]),
                        ("every root submodule", [revision_output, tree_output, submodule_output.split("\n", 1)[1]]),
                        ("every root submodule", [revision_output, tree_output, "+" + submodule_output[1:]]),
                        ("every root submodule", [revision_output, tree_output, "-" + submodule_output[1:]]),
                        ("skip-worktree or assume-unchanged", [*verified_checkouts, "S source\0"]),
                        ("skip-worktree or assume-unchanged", [*verified_checkouts, "", "h source\0"]),
                        ("clean qualified Projects checkout", [*verified_checkouts, *clean_indexes, " M source\n"]),
                        ("clean qualified Projects checkout", [*verified_checkouts, *clean_indexes, "?? local\n"]),
                    )
                    for error, outputs in cases:
                        with self.subTest(error=error, outputs=len(outputs)), mock.patch.object(
                            GUARD, "_checkout_git", side_effect=outputs
                        ), self.assertRaisesRegex(GUARD.GuardViolation, error):
                            GUARD.validate_story_start("7.1", source_checkout=checkout)
            with mock.patch.object(
                GUARD, "_checkout_git", return_value=f"{PROJECT_ROOT}\n{'0' * 40}\n"
            ) as git, self.assertRaisesRegex(GUARD.GuardViolation, "qualified Projects revision"):
                GUARD.validate_story_start("7.1")
            git.assert_called_once_with(PROJECT_ROOT, "rev-parse", "--show-toplevel", "HEAD")

    def test_story_7_1_source_closure_requires_exact_receipt_and_keeps_downstream_closed(self) -> None:
        index = self.index()
        self.assertEqual("done", index["development_status"][GUARD.STORY_7_1_KEY])
        self.assertEqual("in-progress", index["development_status"]["epic-7"])
        self.assertEqual("backlog", index["development_status"]["7-2-update-project-setup-idempotently"])
        with mock.patch.object(GUARD, "_load_v7_index", return_value=index):
            self.assertEqual((6, 7, 8), GUARD.validate_index())

        for label, mutate, error in (
            ("missing closure ledger", lambda i: i.pop("story_7_1_source_closure"), "Story 7.1 source closure"),
            ("wrong scope", lambda i: i["story_7_1_source_closure"].__setitem__("scope", "full-release"), "differs from the approved"),
            ("wrong sha256", lambda i: i["story_7_1_source_closure"].__setitem__("sha256", "0" * 64), "differs from the approved"),
            ("epic 7 closed", lambda i: i["development_status"].__setitem__("epic-7", "done"), "Epic 7 status must remain"),
            ("story 7.1 in-progress", lambda i: i["development_status"].__setitem__(GUARD.STORY_7_1_KEY, "in-progress"), "requires v7 Story 7.1 done"),
            ("story 7.2 opened", lambda i: i["development_status"].__setitem__("7-2-update-project-setup-idempotently", "ready-for-dev"), "exceed the open boundary"),
            ("ready-for-dev with closure ledger", lambda i: i["development_status"].__setitem__(GUARD.STORY_7_1_KEY, "ready-for-dev"), "requires v7 Story 7.1 done"),
        ):
            with self.subTest(case=label):
                mutated = copy.deepcopy(index)
                mutate(mutated)
                with mock.patch.object(GUARD, "_load_v7_index", return_value=mutated), self.assertRaisesRegex(
                    GUARD.GuardViolation, error
                ):
                    GUARD.validate_index()

        receipt_rel = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_SOURCE_CLOSURE_RECEIPT["path"]
        tampered_path = self.workspace / receipt_rel
        tampered_path.parent.mkdir(parents=True, exist_ok=True)
        tampered_path.write_bytes((PROJECT_ROOT / receipt_rel).read_bytes() + b"\n")
        with self.assertRaisesRegex(GUARD.GuardViolation, "SHA-256 differs"):
            GUARD._validate_story_7_1_source_closure(index, self.workspace)

    def test_story_7_1_governed_disallows_prerequisite_overrides(self) -> None:
        for override in ({"deferred_work_path": self.workspace / "deferred"},
                         {"p0_artifact_path": self.workspace / "p0"}):
            with self.subTest(override=override), self.assertRaisesRegex(
                GUARD.GuardViolation, "requires the live v7 prerequisite ledgers",
            ):
                GUARD.validate_story_start("7.1", source_checkout=self.workspace, **override)

    def test_story_7_1_governed_index_rejects_mismatched_metadata(self) -> None:
        for section, field, value, error in (
            ("governed", "status", "ready-for-dev", "differs from the accepted G-6 successor candidate"),
            ("governed", "release", True, "differs from the accepted G-6 successor candidate"),
            ("governed", "projects_revision", "0" * 40, "differs from the accepted G-6 successor candidate"),
            ("governed", "sign_off", {"path": "unreviewed.json"}, "requires matching G-6 sign-off"),
            ("governed", "dapr_runtime_version", "1.19.2", "differs from the accepted G-6 successor candidate"),
            ("governed", "selection", {"path": "tools/qualification/selections/wrong.json", "sha256": "0" * 64}, "successor selection"),
            ("governed", "matching_p1r", {"path": "evidence/epic7/wrong.json", "sha256": "0" * 64}, "matching source-only P1R"),
            ("governed", "preserved_candidates", [], "must preserve the accepted 5a42aabc"),
            ("p1r", "usable_as_prerequisite", False, "requires the accepted matching P1R"),
            ("g6", "current_checkout_usable", True, "current_checkout_usable must be false"),
            ("g6", "status", "accepted", "must record accepted-for-exact-story-7-1-candidate"),
        ):
            with self.subTest(section=section, field=field):
                index = self.index()
                sections = {
                    "governed": index["story_7_1_governed"],
                    "p1r": index["p1r_current_revalidation"],
                    "g6": index["qualification_gates"]["G-6"],
                }
                sections[section][field] = value
                with mock.patch.object(GUARD, "_load_v7_index", return_value=index), self.assertRaisesRegex(
                    GUARD.GuardViolation, error
                ):
                    GUARD.validate_index()

    def test_story_7_1_rejects_cross_candidate_substitutions(self) -> None:
        baseline = self.index()
        current = baseline["story_7_1_governed"]
        previous, legacy = current["preserved_candidates"]
        for field in ("projects_revision", "matching_p1r", "sign_off"):
            for preserved in (False, True):
                with self.subTest(field=field, preserved=preserved):
                    index = copy.deepcopy(baseline)
                    entry = index["story_7_1_governed"]
                    if preserved:
                        entry = entry["preserved_candidates"][0]
                    entry[field] = (current if preserved else previous)[field]
                    with self.assertRaises(GUARD.GuardViolation):
                        GUARD._validate_story_7_1_governed(
                            index, {"selected": GUARD.SELECTED_TUPLE}, PROJECT_ROOT, v7=True
                        )

        for entries in ([previous], [legacy], [legacy, previous], [previous, previous], [previous, legacy, legacy]):
            with self.subTest(preserved=[item["projects_revision"] for item in entries]):
                index = copy.deepcopy(baseline)
                index["story_7_1_governed"]["preserved_candidates"] = entries
                with self.assertRaises(GUARD.GuardViolation):
                    GUARD._validate_story_7_1_governed(
                        index, {"selected": GUARD.SELECTED_TUPLE}, PROJECT_ROOT, v7=True
                    )

    def test_story_7_1_earlier_ledgers_do_not_inherit_the_merge(self) -> None:
        index = self.index()
        previous, legacy = index["story_7_1_governed"]["preserved_candidates"]
        for entry, expected in (
            (legacy, [legacy]),
            ({**previous, "preserved_candidates": [legacy]}, [previous, legacy]),
        ):
            with self.subTest(revision=entry["projects_revision"]):
                index["story_7_1_governed"] = entry
                candidates = GUARD._validate_story_7_1_governed(
                    index, {"selected": GUARD.SELECTED_TUPLE}, PROJECT_ROOT, v7=True
                )
                self.assertEqual(
                    [item["projects_revision"] for item in expected],
                    [item["projectsRevision"] for item in candidates],
                )

    def test_story_7_1_requires_explicit_checkout_exclusion(self) -> None:
        index = self.index()
        del index["qualification_gates"]["G-6"]["current_checkout_usable"]
        with mock.patch.object(GUARD, "_load_v7_index", return_value=index), self.assertRaisesRegex(
            GUARD.GuardViolation, "current_checkout_usable must be false"
        ):
            GUARD.validate_index()

    def test_story_7_1_governed_requires_byte_exact_sign_off(self) -> None:
        index = self.index()
        p1r = {"selected": GUARD.SELECTED_TUPLE}
        merge_path = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_G6_MERGE_SIGN_OFF["path"]
        merge_p1r = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_G6_MERGE_P1R["path"]
        successor_path = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_G6_SUCCESSOR_SIGN_OFF["path"]
        p1r_path = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_G6_SUCCESSOR_P1R["path"]
        legacy_path = GUARD.P2_ARTIFACTS_DIR / GUARD.STORY_7_1_G6_SIGN_OFF["path"]
        selection_path = Path(GUARD.STORY_7_1_G6_SUCCESSOR_SELECTION["path"])
        selection_doc = json.loads((PROJECT_ROOT / selection_path).read_bytes())
        policy_path = Path(selection_doc["policy"]["path"])

        def seed_all() -> None:
            for rel in (merge_path, merge_p1r, successor_path, p1r_path, legacy_path, selection_path, policy_path):
                dst = self.workspace / rel
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(PROJECT_ROOT / rel, dst)

        with self.assertRaisesRegex(GUARD.GuardViolation, "successor G-6 sign-off artifact cannot be resolved"):
            GUARD._validate_story_7_1_governed(index, p1r, self.workspace, v7=True)

        seed_all()
        candidates = GUARD._validate_story_7_1_governed(index, p1r, self.workspace, v7=True)
        self.assertIsNotNone(candidates)
        assert candidates is not None
        self.assertEqual(
            [
                "ea27e0acf6fcee24c57e565d8c129f3187e80843",
                "d29c3433de107791df58eb703c5d7062fd4410fe",
                "5a42aabc6b35186d180b66dd04e0ca26a3cf3f1d",
            ],
            [candidate["projectsRevision"] for candidate in candidates],
        )

        for rel, error in (
            (merge_path, "successor G-6 sign-off .*SHA-256 differs"),
            (merge_p1r, "matching source-only P1R .*SHA-256 differs"),
            (successor_path, "successor G-6 sign-off .*SHA-256 differs"),
            (p1r_path, "matching source-only P1R .*SHA-256 differs"),
            (legacy_path, "preserved candidate G-6 sign-off .*SHA-256 differs"),
            (selection_path, "successor selection .*SHA-256 differs"),
            (policy_path, "successor policy .*SHA-256 differs"),
        ):
            with self.subTest(tampered=rel.name):
                seed_all()
                (self.workspace / rel).write_bytes((PROJECT_ROOT / rel).read_bytes() + b"\n")
                with self.assertRaisesRegex(GUARD.GuardViolation, error):
                    GUARD._validate_story_7_1_governed(index, p1r, self.workspace, v7=True)

        seed_all()
        mismatched = {"selected": {**GUARD.SELECTED_TUPLE, "dapr_runtime_version": "1.19.3"}}
        with self.assertRaisesRegex(GUARD.GuardViolation, "differs from the accepted P1R inputs"):
            GUARD._validate_story_7_1_governed(index, mismatched, self.workspace, v7=True)

        # Verify canonical source-only P1R decision binding fails closed on tampering.
        for receipt, candidate in ((merge_p1r, candidates[0]), (p1r_path, candidates[1])):
            raw_p1r = json.loads((PROJECT_ROOT / receipt).read_bytes())
            raw_p1r["decisions"]["testArchitect"]["subjectSha256"] = "0" * 64
            with self.subTest(receipt=receipt.name), self.assertRaisesRegex(
                GUARD.GuardViolation, "testArchitect subject digest differs"
            ):
                GUARD._validate_story_7_1_successor_p1r(
                    json.dumps(raw_p1r).encode("utf-8"), candidate, selection_doc, "governed Story 7.1"
                )

    def test_cli_rejects_legacy_as_a_start_input(self) -> None:
        result = subprocess.run(
            [sys.executable, str(GUARD_PATH), "--start-story", "7.1", "--sprint-status", str(self.legacy)],
            text=True, capture_output=True, check=False,
        )
        self.assertEqual(2, result.returncode)
        self.assertIn("requires the live v7 authority", result.stderr)


if __name__ == "__main__":
    unittest.main()
