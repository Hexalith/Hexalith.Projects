#!/usr/bin/env python3
# /// script
# requires-python = ">=3.10"
# ///
"""Hermetic tests for legacy cleanup path safety and quarantine failures."""

import csv
import hashlib
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ENTRY_ROOT = Path(__file__).resolve().parents[4]
PROJECT_ROOT = Path(__file__).resolve().parents[5]
LOCAL_SCRIPTS = [
    ENTRY_ROOT / "skills" / "bmad-bmb-setup" / "scripts" / "cleanup-legacy.py",
    ENTRY_ROOT
    / "skills"
    / "bmad-module-builder"
    / "assets"
    / "setup-skill-template"
    / "scripts"
    / "cleanup-legacy.py",
]
ENTRY_POINTS = [PROJECT_ROOT / name for name in (".agents", ".claude")]
ALL_SCRIPTS = [
    path
    for entry_point in ENTRY_POINTS
    for path in (
        entry_point
        / "skills"
        / "bmad-bmb-setup"
        / "scripts"
        / "cleanup-legacy.py",
        entry_point
        / "skills"
        / "bmad-module-builder"
        / "assets"
        / "setup-skill-template"
        / "scripts"
        / "cleanup-legacy.py",
    )
]
ALL_TESTS = [
    entry_point
    / "skills"
    / "bmad-module-builder"
    / "scripts"
    / "tests"
    / "test-cleanup-legacy.py"
    for entry_point in ENTRY_POINTS
]
MANIFEST = PROJECT_ROOT / "_bmad" / "_config" / "files-manifest.csv"
CI_WORKFLOW = PROJECT_ROOT / ".github" / "workflows" / "ci.yml"

FAULT_RUNNER = r"""
import os
import runpy
import shutil
import sys
from pathlib import Path

separator = sys.argv.index("--")
script, mode, failed_stage, failed_restore = sys.argv[1:separator]
cli_args = sys.argv[separator + 1:]
bmad_root = Path(cli_args[cli_args.index("--bmad-dir") + 1]).resolve()
original_rename = Path.rename
original_rmtree = shutil.rmtree
original_exists = Path.exists
original_stderr = sys.stderr

def injected_rename(source, target):
    source = Path(source)
    target = Path(target)
    if mode == "crash-staging" and source.parent == bmad_root and source.name == failed_stage:
        os._exit(137)
    if source.parent == bmad_root and source.name == failed_stage:
        raise OSError("injected staging failure")
    if (
        mode == "crash-rollback"
        and source.parent.parent == bmad_root
        and source.parent.name.startswith(".legacy-cleanup-")
        and target.parent == bmad_root
        and target.name == failed_restore
    ):
        os._exit(137)
    if (
        mode == "rollback"
        and source.parent.parent == bmad_root
        and source.parent.name.startswith(".legacy-cleanup-")
        and target.parent == bmad_root
        and target.name == failed_restore
    ):
        raise OSError("injected rollback failure")
    return original_rename(source, target)

def injected_rmtree(path, *args, **kwargs):
    path = Path(path)
    is_staged_target = (
        path.parent.parent == bmad_root
        and path.parent.name.startswith(".legacy-cleanup-")
    )
    if mode == "partial-final" and is_staged_target and path.name == "0001":
        raise OSError("injected partial final cleanup failure")
    if mode == "partial-unlink-final" and is_staged_target and path.name == "0001":
        sentinel = path / "sentinel.bin"
        if sentinel.exists():
            sentinel.unlink()
        raise OSError("injected mid-directory partial unlink failure")
    if mode in ("final", "probe") and is_staged_target and path.name == "0000":
        raise OSError("injected final cleanup failure")
    return original_rmtree(path, *args, **kwargs)

def injected_exists(path):
    path = Path(path)
    if (
        mode == "probe"
        and path.parent.name.startswith(".legacy-cleanup-")
        and path.name == "0000"
    ):
        raise OSError("injected recovery probe failure")
    return original_exists(path)

class FailingStderr:
    def __init__(self):
        self.failed = False

    def write(self, text):
        fail_staging = mode == "verbose-staging" and "Staging " in text and f"{bmad_root / 'core'} (" in text
        fail_rollback = mode == "verbose-rollback" and "Restored " in text and f"{bmad_root / 'core'} from" in text
        if not self.failed and (fail_staging or fail_rollback):
            self.failed = True
            raise OSError("injected verbose stderr failure")
        return original_stderr.write(text)

    def flush(self):
        return original_stderr.flush()

Path.rename = injected_rename
shutil.rmtree = injected_rmtree
Path.exists = injected_exists
if mode.startswith("verbose-"):
    sys.stderr = FailingStderr()
sys.argv = [script, *cli_args]
runpy.run_path(script, run_name="__main__")
"""


def write_target(bmad_root: Path, name: str, sentinel: bytes, extra_files: int = 0) -> Path:
    """Create a cleanup target with a byte-level sentinel."""
    target = bmad_root / name
    target.mkdir()
    (target / "sentinel.bin").write_bytes(sentinel)
    for index in range(extra_files):
        nested = target / "nested"
        nested.mkdir(exist_ok=True)
        (nested / f"extra-{index}.bin").write_bytes(sentinel + bytes([index]))
    return target


def run_cleanup(
    script: Path,
    bmad_root: Path,
    also_remove: list[str] | None = None,
    mode: str = "none",
    failed_stage: str = "",
    failed_restore: str = "",
    verbose: bool = False,
) -> tuple[int, dict]:
    """Run a cleanup copy with optional injected filesystem failures."""
    cli_args = [
        "--bmad-dir",
        str(bmad_root),
        "--module-code",
        "first",
    ]
    for dirname in also_remove or []:
        cli_args.extend(["--also-remove", dirname])
    if verbose:
        cli_args.append("--verbose")

    if mode == "none":
        command = [sys.executable, str(script), *cli_args]
    else:
        command = [
            sys.executable,
            "-c",
            FAULT_RUNNER,
            str(script),
            mode,
            failed_stage,
            failed_restore,
            "--",
            *cli_args,
        ]

    result = subprocess.run(command, capture_output=True, text=True, timeout=10)
    try:
        data = json.loads(result.stdout)
    except json.JSONDecodeError as error:
        raise AssertionError(
            f"{script} returned non-JSON stdout: {result.stdout!r}; stderr={result.stderr!r}"
        ) from error
    return result.returncode, data


def transaction_directories(bmad_root: Path) -> list[Path]:
    """Return cleanup transaction directories still present under _bmad."""
    return sorted(bmad_root.glob(".legacy-cleanup-*"))


def test_successful_batch_preserves_order_and_file_count():
    """Stage and delete every existing directory while preserving result semantics."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first")
            write_target(bmad_root, "core", b"core", extra_files=1)
            write_target(bmad_root, "third", b"third")
            (bmad_root / "plain-file").write_bytes(b"keep")

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third", "missing", "plain-file"],
            )

            assert code == 0, data
            assert data["status"] == "success"
            assert data["directories_removed"] == ["first", "core", "third"]
            assert data["directories_not_found"] == ["missing", "plain-file"]
            assert data["files_removed_count"] == 4
            assert (bmad_root / "plain-file").read_bytes() == b"keep"
            assert not transaction_directories(bmad_root)


def test_staging_failure_restores_every_target_byte_for_byte():
    """A failure on target N restores all previously staged targets."""
    sentinels = {"first": b"\x00first\xff", "core": b"\x00core\xfe", "third": b"\x00third\xfd"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel)

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="staging",
                failed_stage="third",
            )

            assert code == 2, data
            assert data["phase"] == "staging"
            assert data["directories_failed"] == "third"
            assert data["directories_removed"] == []
            assert data["directories_restored"] == ["core", "first"]
            assert data["rollback_complete"] is True
            assert data["recovery_directory"] is None
            assert data["recovery_targets"] == []
            for name, sentinel in sentinels.items():
                assert (bmad_root / name / "sentinel.bin").read_bytes() == sentinel
            assert not transaction_directories(bmad_root)


def test_incomplete_rollback_retains_exact_recovery_mapping():
    """Rollback continues after an error and reports each unrestored target."""
    sentinels = {"first": b"first-data", "core": b"core-data", "third": b"third-data"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel)

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="rollback",
                failed_stage="third",
                failed_restore="core",
            )

            assert code == 2, data
            assert data["phase"] == "staging"
            assert data["directories_restored"] == ["first"]
            assert data["rollback_complete"] is False
            assert [item["directory"] for item in data["rollback_errors"]] == ["core"]
            assert len(data["recovery_targets"]) == 1
            mapping = data["recovery_targets"][0]
            assert mapping["directory"] == "core"
            assert Path(mapping["original_path"]) == bmad_root / "core"
            assert (Path(mapping["staged_path"]) / "sentinel.bin").read_bytes() == sentinels["core"]
            assert Path(data["recovery_directory"]) == Path(mapping["staged_path"]).parent
            assert (bmad_root / "first" / "sentinel.bin").read_bytes() == sentinels["first"]
            assert not (bmad_root / "core").exists()
            assert (bmad_root / "third" / "sentinel.bin").read_bytes() == sentinels["third"]


def test_final_cleanup_failure_retains_recoverable_staged_contents():
    """A post-commit delete failure leaves originals absent and reports recovery data."""
    sentinels = {"first": b"first-final", "core": b"core-final", "third": b"third-final"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel)

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="final",
            )

            assert code == 2, data
            assert data["phase"] == "final-cleanup"
            assert data["directories_removed"] == ["first", "core", "third"]
            assert all(not (bmad_root / name).exists() for name in sentinels)
            assert Path(data["recovery_directory"]).is_dir()
            assert [item["directory"] for item in data["recovery_targets"]] == [
                "first",
                "core",
                "third",
            ]
            for mapping in data["recovery_targets"]:
                assert (Path(mapping["staged_path"]) / "sentinel.bin").read_bytes() == sentinels[
                    mapping["directory"]
                ]


def test_partial_final_cleanup_reports_only_surviving_targets():
    """Recovery mappings exclude a target physically removed before finalization fails."""
    sentinels = {"first": b"first-partial", "core": b"core-partial", "third": b"third-partial"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel)

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="partial-final",
            )

            assert code == 2, data
            assert data["phase"] == "final-cleanup"
            assert [item["directory"] for item in data["recovery_targets"]] == [
                "core",
                "third",
            ]
            assert data["recovery_probe_errors"] == []
            for mapping in data["recovery_targets"]:
                assert (Path(mapping["staged_path"]) / "sentinel.bin").read_bytes() == sentinels[
                    mapping["directory"]
                ]


def test_recovery_probe_failure_preserves_original_error_json():
    """An unreadable staged-path probe is reported conservatively without hiding recovery."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first-probe")
            write_target(bmad_root, "core", b"core-probe")

            code, data = run_cleanup(script, bmad_root, mode="probe")

            assert code == 2, data
            assert data["phase"] == "final-cleanup"
            assert [item["directory"] for item in data["recovery_targets"]] == [
                "first",
                "core",
            ]
            assert len(data["recovery_probe_errors"]) == 1
            assert data["recovery_probe_errors"][0]["directory"] == "first"
            assert "injected recovery probe failure" in data["recovery_probe_errors"][0]["error"]


def test_verbose_diagnostic_failures_do_not_change_transaction_state():
    """Staging and rollback continue when best-effort stderr diagnostics fail."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first-verbose")
            write_target(bmad_root, "core", b"core-verbose")

            code, data = run_cleanup(
                script,
                bmad_root,
                mode="verbose-staging",
                verbose=True,
            )

            assert code == 0, data
            assert data["directories_removed"] == ["first", "core"]
            assert not transaction_directories(bmad_root)

        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first-rollback-verbose")
            write_target(bmad_root, "core", b"core-rollback-verbose")
            write_target(bmad_root, "third", b"third-rollback-verbose")

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="verbose-rollback",
                failed_stage="third",
                verbose=True,
            )

            assert code == 2, data
            assert data["rollback_complete"] is True
            assert data["recovery_targets"] == []
            assert all((bmad_root / name / "sentinel.bin").is_file() for name in ("first", "core", "third"))
            assert not transaction_directories(bmad_root)


def test_empty_batch_creates_no_transaction_state():
    """Missing and non-directory entries retain the idempotent success contract."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            (bmad_root / "first").write_bytes(b"not-a-directory")

            code, data = run_cleanup(script, bmad_root, also_remove=["missing"])

            assert code == 0, data
            assert data["directories_removed"] == []
            assert data["directories_not_found"] == ["first", "core", "missing"]
            assert data["files_removed_count"] == 0
            assert (bmad_root / "first").read_bytes() == b"not-a-directory"
            assert not transaction_directories(bmad_root)


def test_agent_entry_points_are_byte_identical():
    """All installed/template scripts and peer tests remain synchronized."""
    script_bytes = [path.read_bytes() for path in ALL_SCRIPTS]
    test_bytes = [path.read_bytes() for path in ALL_TESTS]
    assert all(content == script_bytes[0] for content in script_bytes[1:])
    assert all(content == test_bytes[0] for content in test_bytes[1:])


def test_manifest_hashes_match_canonical_files():
    """The installed-file manifest records every changed canonical file hash."""
    expected_paths = {
        "bmb/bmad-bmb-setup/scripts/cleanup-legacy.py": LOCAL_SCRIPTS[0],
        "bmb/bmad-module-builder/assets/setup-skill-template/scripts/cleanup-legacy.py": LOCAL_SCRIPTS[1],
        "bmb/bmad-module-builder/scripts/tests/test-cleanup-legacy.py": PROJECT_ROOT
        / ".agents"
        / "skills"
        / "bmad-module-builder"
        / "scripts"
        / "tests"
        / "test-cleanup-legacy.py",
    }
    with MANIFEST.open(newline="") as manifest_file:
        rows = {row["path"]: row for row in csv.DictReader(manifest_file)}

    for manifest_path, source_path in expected_paths.items():
        assert manifest_path in rows
        assert rows[manifest_path]["hash"] == hashlib.sha256(source_path.read_bytes()).hexdigest()


def test_ci_runs_canonical_suite_as_blocking_no_bytecode_gate():
    """The normal workflow policy job blocks on the canonical cleanup suite."""
    workflow = CI_WORKFLOW.read_text(encoding="utf-8").replace("\r\n", "\n")
    expected_step = """      - name: Validate BMAD legacy cleanup atomicity
        env:
          PYTHONDONTWRITEBYTECODE: '1'
        run: python3 .agents/skills/bmad-module-builder/scripts/tests/test-cleanup-legacy.py"""
    assert workflow.count(expected_step) == 1
    workflow_gates = workflow.split("  ci:\n", maxsplit=1)[0]
    assert expected_step in workflow_gates
    assert workflow_gates.index(expected_step) < workflow_gates.index("      - name: Validate CI/CD invariants")


def run_safety_cleanup(
    script: Path,
    bmad_dir: Path,
    module_code: str = "bmb",
    also_remove: tuple = (),
    skills_dir: Path = None,
) -> tuple[int, dict]:
    """Run a cleanup copy and return its exit code and JSON result."""
    command = [
        sys.executable,
        str(script),
        "--bmad-dir",
        str(bmad_dir),
        "--module-code",
        module_code,
    ]
    for directory_name in also_remove:
        command.extend(["--also-remove", str(directory_name)])
    if skills_dir is not None:
        command.extend(["--skills-dir", str(skills_dir)])

    result = subprocess.run(command, capture_output=True, text=True, timeout=10)
    try:
        data = json.loads(result.stdout)
    except json.JSONDecodeError as error:
        raise AssertionError(
            f"{script} did not return JSON: stdout={result.stdout!r}, "
            f"stderr={result.stderr!r}"
        ) from error
    return result.returncode, data



def run_safety_runtime_failure(
    script: Path, target: Path, mode: str, extra: str = None
) -> tuple[int, dict]:
    """Inject one filesystem failure and return the subprocess JSON result."""
    harness = r'''
import importlib.util
import sys

spec = importlib.util.spec_from_file_location("cleanup_legacy", sys.argv[1])
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
target = module.Path(sys.argv[2])
mode = sys.argv[3]
extra = sys.argv[4] if len(sys.argv) > 4 else None

def fail(*args, **kwargs):
    raise OSError("simulated filesystem failure")

if mode == "live-marker":
    module.Path.stat = fail
    module.protect_live_migration_data([("bmb", target)])
elif mode == "skill-scan":
    module.os.scandir = fail
    module.find_skill_dirs(target)
elif mode == "resolve-target":
    module.Path.lstat = fail
    module.resolve_cleanup_targets(str(target.parent), [target.name])
elif mode == "verify-legacy-scan":
    module.Path.stat = fail
    module.verify_skills_installed([("bmb", target)], extra)
elif mode == "verify-replacement":
    skills_dir = module.Path(extra)
    real_stat = module.Path.stat

    def selective_fail(self, *args, **kwargs):
        if self == skills_dir or skills_dir in self.parents:
            raise OSError("simulated filesystem failure")
        return real_stat(self, *args, **kwargs)

    module.Path.stat = selective_fail
    module.verify_skills_installed([("bmb", target)], extra)
'''
    command = [sys.executable, "-c", harness, str(script), str(target), mode]
    if extra is not None:
        command.append(extra)
    result = subprocess.run(
        command,
        capture_output=True,
        text=True,
        timeout=10,
    )
    try:
        data = json.loads(result.stdout)
    except json.JSONDecodeError as error:
        raise AssertionError(
            f"{script} runtime failure did not return JSON: "
            f"stdout={result.stdout!r}, stderr={result.stderr!r}"
        ) from error
    return result.returncode, data



def make_skill(parent: Path, skill_name: str = "demo-skill") -> Path:
    """Create and return a regular skill directory."""
    skill_dir = parent / skill_name
    skill_dir.mkdir(parents=True)
    (skill_dir / "SKILL.md").write_text("# Demo skill\n", encoding="utf-8")
    return skill_dir



def assert_preserved(*paths: Path) -> None:
    """Assert that all safety sentinels still exist."""
    missing = [str(path) for path in paths if not path.exists()]
    assert not missing, f"cleanup changed protected paths: {missing}"



def test_verified_duplicate_removal():
    """Verified external skill replacements allow transactional cleanup."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as temp_dir:
            root = Path(temp_dir)
            bmad_dir = root / "_bmad"
            legacy_skill = make_skill(bmad_dir / "bmb" / "skills")
            core_sentinel = bmad_dir / "core" / "retired.txt"
            core_sentinel.parent.mkdir(parents=True)
            core_sentinel.write_text("retired", encoding="utf-8")
            extra_sentinel = bmad_dir / "_config" / "retired.txt"
            extra_sentinel.parent.mkdir(parents=True)
            extra_sentinel.write_text("retired", encoding="utf-8")
            skills_dir = root / ".claude" / "skills"
            replacement = make_skill(skills_dir, legacy_skill.name)

            code, data = run_safety_cleanup(
                script,
                bmad_dir,
                also_remove=("_config",),
                skills_dir=skills_dir,
            )

            assert code == 0, data
            assert data["status"] == "success"
            assert data["directories_removed"] == ["bmb", "core", "_config"]
            assert data["safety_checks"]["verified_skills"] == [legacy_skill.name]
            assert_preserved(replacement, replacement / "SKILL.md")
            assert not (bmad_dir / "bmb").exists()
            assert not (bmad_dir / "core").exists()
            assert not (bmad_dir / "_config").exists()



def test_escaping_targets_fail_before_any_cleanup():
    """Every unsafe path form and target collision preserves the whole batch."""
    cases = (
        "absolute-module",
        "absolute-also",
        "traversal-module",
        "traversal-also",
        "nested-module",
        "dotdot-module",
        "dotdot-also",
        "external-symlink",
        "internal-symlink",
        "collision",
    )
    for script in LOCAL_SCRIPTS:
        for escape_kind in cases:
            with tempfile.TemporaryDirectory() as temp_dir:
                root = Path(temp_dir)
                bmad_dir = root / "_bmad"
                safe_sentinel = bmad_dir / "safe" / "sentinel.txt"
                safe_sentinel.parent.mkdir(parents=True)
                safe_sentinel.write_text("safe", encoding="utf-8")
                core_sentinel = bmad_dir / "core" / "sentinel.txt"
                core_sentinel.parent.mkdir(parents=True)
                core_sentinel.write_text("core", encoding="utf-8")
                outside_sentinel = root / "outside" / "sentinel.txt"
                outside_sentinel.parent.mkdir(parents=True)
                outside_sentinel.write_text("outside", encoding="utf-8")
                sibling_sentinel = bmad_dir / "sibling" / "sentinel.txt"
                sibling_sentinel.parent.mkdir(parents=True)
                sibling_sentinel.write_text("sibling", encoding="utf-8")

                if escape_kind == "absolute-module":
                    module_code = str(outside_sentinel.parent)
                    also_remove = ("safe",)
                    rejected = module_code
                elif escape_kind == "absolute-also":
                    module_code = "safe"
                    also_remove = (str(outside_sentinel.parent),)
                    rejected = str(outside_sentinel.parent)
                elif escape_kind == "traversal-module":
                    module_code = "../outside"
                    also_remove = ("safe",)
                    rejected = module_code
                elif escape_kind == "traversal-also":
                    module_code = "safe"
                    also_remove = ("../outside",)
                    rejected = "../outside"
                elif escape_kind == "nested-module":
                    module_code = "nested/target"
                    also_remove = ("safe",)
                    rejected = module_code
                elif escape_kind == "dotdot-module":
                    module_code = ".."
                    also_remove = ("safe",)
                    rejected = ".."
                elif escape_kind == "dotdot-also":
                    module_code = "safe"
                    also_remove = ("..",)
                    rejected = ".."
                elif escape_kind == "external-symlink":
                    escape_link = bmad_dir / "escape"
                    escape_link.symlink_to(
                        outside_sentinel.parent, target_is_directory=True
                    )
                    module_code = "safe"
                    also_remove = ("escape",)
                    rejected = "escape"
                elif escape_kind == "internal-symlink":
                    escape_link = bmad_dir / "escape"
                    escape_link.symlink_to(
                        sibling_sentinel.parent, target_is_directory=True
                    )
                    module_code = "safe"
                    also_remove = ("escape",)
                    rejected = "escape"
                else:
                    module_code = "safe"
                    also_remove = ("safe/",)
                    rejected = "safe"

                code, data = run_safety_cleanup(
                    script,
                    bmad_dir,
                    module_code=module_code,
                    also_remove=also_remove,
                )

                assert code == 1, data
                assert data["status"] == "error"
                assert rejected in data["rejected_targets"]
                assert_preserved(
                    safe_sentinel,
                    core_sentinel,
                    outside_sentinel,
                    sibling_sentinel,
                )



def test_live_migration_data_protects_every_candidate():
    """Either live marker blocks deletion of the full target batch."""
    for script in LOCAL_SCRIPTS:
        for protected_name in ("bmb", "core", "extra"):
            for marker_name in ("config.yaml", "module-help.csv"):
                with tempfile.TemporaryDirectory() as temp_dir:
                    root = Path(temp_dir)
                    bmad_dir = root / "_bmad"
                    bmb_sentinel = bmad_dir / "bmb" / "sentinel.txt"
                    bmb_sentinel.parent.mkdir(parents=True)
                    bmb_sentinel.write_text("bmb", encoding="utf-8")
                    core_sentinel = bmad_dir / "core" / "sentinel.txt"
                    core_sentinel.parent.mkdir(parents=True)
                    core_sentinel.write_text("core", encoding="utf-8")
                    extra_sentinel = bmad_dir / "extra" / "sentinel.txt"
                    extra_sentinel.parent.mkdir(parents=True)
                    extra_sentinel.write_text("extra", encoding="utf-8")
                    live_marker = bmad_dir / protected_name / marker_name
                    live_marker.write_text("live", encoding="utf-8")

                    code, data = run_safety_cleanup(
                        script, bmad_dir, also_remove=("extra",)
                    )

                    assert code == 1, data
                    assert data["status"] == "error"
                    protected = data["protected_directories"]
                    evidence = next(
                        item
                        for item in protected
                        if item["directory"] == protected_name
                    )
                    assert marker_name in evidence["live_migration_files"]
                    assert_preserved(
                        live_marker, bmb_sentinel, core_sentinel, extra_sentinel
                    )



def test_late_skill_failure_protects_earlier_candidates():
    """A missing skill in core or also-remove blocks earlier removable targets."""
    for script in LOCAL_SCRIPTS:
        for failing_name in ("core", "extra"):
            with tempfile.TemporaryDirectory() as temp_dir:
                root = Path(temp_dir)
                bmad_dir = root / "_bmad"
                bmb_sentinel = bmad_dir / "bmb" / "sentinel.txt"
                bmb_sentinel.parent.mkdir(parents=True)
                bmb_sentinel.write_text("bmb", encoding="utf-8")
                core_sentinel = bmad_dir / "core" / "sentinel.txt"
                core_sentinel.parent.mkdir(parents=True)
                core_sentinel.write_text("core", encoding="utf-8")
                extra_sentinel = bmad_dir / "extra" / "sentinel.txt"
                extra_sentinel.parent.mkdir(parents=True)
                extra_sentinel.write_text("extra", encoding="utf-8")
                legacy_skill = make_skill(bmad_dir / failing_name / "legacy")
                skills_dir = root / ".claude" / "skills"
                skills_dir.mkdir(parents=True)

                code, data = run_safety_cleanup(
                    script,
                    bmad_dir,
                    also_remove=("extra",),
                    skills_dir=skills_dir,
                )

                assert code == 1, data
                assert any(
                    item["skill"] == legacy_skill.name
                    for item in data["missing_skills"]
                )
                assert_preserved(
                    bmb_sentinel, core_sentinel, extra_sentinel, legacy_skill
                )



def test_one_missing_replacement_blocks_multiple_legacy_skills():
    """One later missing replacement blocks a target with an earlier valid skill."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as temp_dir:
            root = Path(temp_dir)
            bmad_dir = root / "_bmad"
            valid_legacy = make_skill(bmad_dir / "bmb" / "legacy", "alpha-skill")
            missing_legacy = make_skill(bmad_dir / "bmb" / "legacy", "zeta-skill")
            core_sentinel = bmad_dir / "core" / "sentinel.txt"
            core_sentinel.parent.mkdir(parents=True)
            core_sentinel.write_text("core", encoding="utf-8")
            skills_dir = root / ".claude" / "skills"
            valid_replacement = make_skill(skills_dir, valid_legacy.name)

            code, data = run_safety_cleanup(script, bmad_dir, skills_dir=skills_dir)

            assert code == 1, data
            assert any(
                item["skill"] == missing_legacy.name
                for item in data["missing_skills"]
            )
            assert_preserved(
                valid_legacy,
                missing_legacy,
                valid_replacement,
                core_sentinel,
            )



def test_replacement_inside_different_cleanup_target_is_rejected():
    """A replacement under core cannot justify deleting a bmb legacy skill."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as temp_dir:
            root = Path(temp_dir)
            bmad_dir = root / "_bmad"
            legacy_skill = make_skill(bmad_dir / "bmb" / "legacy")
            skills_dir = bmad_dir / "core" / "replacements"
            replacement = make_skill(skills_dir, legacy_skill.name)

            code, data = run_safety_cleanup(script, bmad_dir, skills_dir=skills_dir)

            assert code == 1, data
            assert data["unsafe_skills"]
            assert_preserved(legacy_skill, replacement)



def test_filesystem_failures_use_runtime_json_contract():
    """Live-marker and skill scan failures return JSON with exit code 2."""
    for script in LOCAL_SCRIPTS:
        for mode in ("live-marker", "skill-scan"):
            with tempfile.TemporaryDirectory() as temp_dir:
                target = Path(temp_dir) / "bmb"
                target.mkdir()
                (target / "sentinel.txt").write_text("safe", encoding="utf-8")

                code, data = run_safety_runtime_failure(script, target, mode)

                assert code == 2, (mode, data)
                assert data["status"] == "error"
                assert "simulated filesystem failure" in data["reason"]
                assert_preserved(target, target / "sentinel.txt")
                assert not transaction_directories(target.parent)



def test_target_and_skill_inspection_failures_use_runtime_json_contract():
    """resolve_cleanup_targets and verify_skills_installed also honor the exit-2 contract."""
    for script in LOCAL_SCRIPTS:
        for mode in ("resolve-target", "verify-legacy-scan", "verify-replacement"):
            with tempfile.TemporaryDirectory() as temp_dir:
                root = Path(temp_dir)
                bmad_dir = root / "_bmad"
                target = bmad_dir / "bmb"
                skills_dir = root / ".claude" / "skills"
                skills_dir.mkdir(parents=True)

                if mode == "resolve-target":
                    target.mkdir(parents=True)
                else:
                    make_skill(target, "demo-skill")

                code, data = run_safety_runtime_failure(script, target, mode, str(skills_dir))

                assert code == 2, (mode, data)
                assert data["status"] == "error"
                assert "simulated filesystem failure" in data["reason"]



def test_underlying_filesystem_errors_cannot_hide_protected_data():
    """Real CLI calls propagate low-level scan/stat faults before any staging."""
    harness = r'''
import importlib.util
import os
import sys

script, bmad_dir, fault_path, mode = sys.argv[1:]
spec = importlib.util.spec_from_file_location("cleanup_low_level_fault", script)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)
triggered = False

def inject(real, *args, **kwargs):
    global triggered
    if args and not isinstance(args[0], int) and os.fspath(args[0]) == fault_path:
        # Keep metadata faults active across both old predicate probes;
        # a scan fault is one-shot so a subsequent deletion could succeed.
        if mode != "scan" or not triggered:
            triggered = True
            raise PermissionError("simulated underlying filesystem failure")
    return real(*args, **kwargs)

real_stat, real_lstat, real_scandir = os.stat, os.lstat, os.scandir
if mode == "scan":
    os.scandir = lambda *a, **kw: inject(real_scandir, *a, **kw)
elif mode == "marker":
    os.stat = lambda *a, **kw: inject(real_stat, *a, **kw)
    os.lstat = lambda *a, **kw: inject(real_lstat, *a, **kw)
else:
    # Path.lstat delegates to os.stat(follow_symlinks=False) on Python 3.13.
    os.stat = lambda *a, **kw: inject(real_stat, *a, **kw) if kw.get("follow_symlinks") is False else real_stat(*a, **kw)
    os.lstat = lambda *a, **kw: inject(real_lstat, *a, **kw)
sys.argv = [script, "--bmad-dir", bmad_dir, "--module-code", "bmb"]
try:
    module.main()
finally:
    if not triggered:
        raise AssertionError("low-level fault was not exercised")
'''
    for script in LOCAL_SCRIPTS:
        for mode in ("scan", "marker", "target-link"):
            with tempfile.TemporaryDirectory() as temporary:
                bmad_dir = Path(temporary) / "_bmad"
                bmad_dir.mkdir()
                core = write_target(bmad_dir, "core", b"core must survive")
                if mode == "target-link":
                    target = write_target(bmad_dir, "sibling", b"sibling must survive")
                    fault_path = bmad_dir / "bmb"
                    fault_path.symlink_to(target, target_is_directory=True)
                else:
                    target = write_target(bmad_dir, "bmb", b"target must survive")
                    if mode == "scan":
                        fault_path = target / "secret"
                        make_skill(fault_path, "uninstalled-skill")
                    else:
                        fault_path = target / "config.yaml"
                        fault_path.write_text("live migration data", encoding="utf-8")
                before = {
                    path.relative_to(bmad_dir): path.read_bytes()
                    for path in bmad_dir.rglob("*") if path.is_file()
                }
                result = subprocess.run(
                    [sys.executable, "-c", harness, str(script), str(bmad_dir), str(fault_path), mode],
                    capture_output=True, text=True, timeout=10,
                )
                assert result.returncode == 2, (script, mode, result.stdout, result.stderr)
                assert not result.stderr, result.stderr
                data = json.loads(result.stdout)
                assert data["status"] == "error"
                assert "simulated underlying filesystem failure" in data["reason"]
                assert target.is_dir() and core.is_dir()
                for relative, contents in before.items():
                    assert (bmad_dir / relative).read_bytes() == contents
                if mode == "target-link":
                    assert fault_path.is_symlink()
                assert not transaction_directories(bmad_dir)


def test_missing_or_unsafe_replacement_protects_every_candidate():
    """Unproven, false, internal, and aliased replacements all fail closed."""
    variants = (
        "no-skills-dir",
        "missing-directory",
        "missing-skill-md",
        "symlink-skill-md",
        "symlink-loop",
        "inside-cleanup-target",
        "alias-to-legacy",
    )
    for script in LOCAL_SCRIPTS:
        for variant in variants:
            with tempfile.TemporaryDirectory() as temp_dir:
                root = Path(temp_dir)
                bmad_dir = root / "_bmad"
                legacy_skill = make_skill(bmad_dir / "bmb" / "legacy")
                core_sentinel = bmad_dir / "core" / "sentinel.txt"
                core_sentinel.parent.mkdir(parents=True)
                core_sentinel.write_text("core", encoding="utf-8")
                skills_dir = root / ".claude" / "skills"

                if variant == "no-skills-dir":
                    selected_skills_dir = None
                elif variant == "missing-directory":
                    skills_dir.mkdir(parents=True)
                    selected_skills_dir = skills_dir
                elif variant == "missing-skill-md":
                    (skills_dir / legacy_skill.name).mkdir(parents=True)
                    selected_skills_dir = skills_dir
                elif variant == "symlink-skill-md":
                    replacement = skills_dir / legacy_skill.name
                    replacement.mkdir(parents=True)
                    real_file = root / "shared-SKILL.md"
                    real_file.write_text("# Shared\n", encoding="utf-8")
                    (replacement / "SKILL.md").symlink_to(real_file)
                    selected_skills_dir = skills_dir
                elif variant == "symlink-loop":
                    skills_dir.mkdir(parents=True)
                    replacement = skills_dir / legacy_skill.name
                    replacement.symlink_to(replacement, target_is_directory=True)
                    selected_skills_dir = skills_dir
                elif variant == "inside-cleanup-target":
                    selected_skills_dir = bmad_dir / "bmb" / "replacements"
                    make_skill(selected_skills_dir, legacy_skill.name)
                else:
                    skills_dir.mkdir(parents=True)
                    (skills_dir / legacy_skill.name).symlink_to(
                        legacy_skill, target_is_directory=True
                    )
                    selected_skills_dir = skills_dir

                code, data = run_safety_cleanup(
                    script, bmad_dir, skills_dir=selected_skills_dir
                )

                assert code == 1, (variant, data)
                assert data["status"] == "error"
                assert data["missing_skills"] or data["unsafe_skills"]
                assert_preserved(legacy_skill, legacy_skill / "SKILL.md", core_sentinel)



def test_safe_non_skill_and_idempotent_cleanup():
    """Valid non-skill targets are removed and missing/non-directories remain benign."""
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as temp_dir:
            root = Path(temp_dir)
            bmad_dir = root / "_bmad"
            for directory_name in ("bmb", "core", "extra"):
                sentinel = bmad_dir / directory_name / "retired.txt"
                sentinel.parent.mkdir(parents=True)
                sentinel.write_text("retired", encoding="utf-8")
            non_directory = bmad_dir / "plain-file"
            non_directory.write_text("keep", encoding="utf-8")

            code, data = run_safety_cleanup(
                script,
                bmad_dir,
                also_remove=("extra", "plain-file", "missing", "extra"),
            )

            assert code == 0, data
            assert data["directories_removed"] == ["bmb", "core", "extra"]
            assert data["directories_not_found"] == ["plain-file", "missing"]
            assert_preserved(non_directory)

            code, data = run_safety_cleanup(
                script, bmad_dir, also_remove=("extra", "plain-file", "missing")
            )
            assert code == 0, data
            assert data["directories_removed"] == []
            assert data["directories_not_found"] == [
                "bmb",
                "core",
                "extra",
                "plain-file",
                "missing",
            ]
            assert_preserved(non_directory)



def test_unresolved_project_root_guard_is_preserved():
    """Filesystem path arguments still reject a literal project-root token."""
    for script in LOCAL_SCRIPTS:
        code, data = run_safety_cleanup(script, Path("{project-root}") / "_bmad")
        assert code == 1, data
        assert "Unresolved '{project-root}' token" in data["error"]

        with tempfile.TemporaryDirectory() as temp_dir:
            bmad_dir = Path(temp_dir) / "_bmad"
            sentinel = bmad_dir / "bmb" / "sentinel.txt"
            sentinel.parent.mkdir(parents=True)
            sentinel.write_text("safe", encoding="utf-8")
            code, data = run_safety_cleanup(
                script,
                bmad_dir,
                skills_dir=Path("{project-root}") / ".claude" / "skills",
            )
            assert code == 1, data
            assert "Unresolved '{project-root}' token" in data["error"]
            assert_preserved(sentinel)



def run_recover(
    script: Path, bmad_root: Path, purge: bool = False
) -> tuple[int, dict]:
    """Run cleanup-legacy.py in --recover mode and return exit code and parsed JSON."""
    command = [
        sys.executable,
        str(script),
        "--bmad-dir",
        str(bmad_root),
        "--recover",
    ]
    if purge:
        command.append("--purge")
    result = subprocess.run(command, capture_output=True, text=True, timeout=10)
    try:
        data = json.loads(result.stdout)
    except json.JSONDecodeError as error:
        raise AssertionError(
            f"{script} --recover returned non-JSON stdout: {result.stdout!r}; stderr={result.stderr!r}"
        ) from error
    return result.returncode, data


def run_crash(
    script: Path,
    bmad_root: Path,
    mode: str,
    also_remove: list[str] | None = None,
    failed_stage: str = "",
    failed_restore: str = "",
) -> int:
    """Run cleanup-legacy.py with an injected abrupt termination (os._exit)."""
    cli_args = ["--bmad-dir", str(bmad_root), "--module-code", "first"]
    for dirname in also_remove or []:
        cli_args.extend(["--also-remove", dirname])
    result = subprocess.run(
        [
            sys.executable,
            "-c",
            FAULT_RUNNER,
            str(script),
            mode,
            failed_stage,
            failed_restore,
            "--",
            *cli_args,
        ],
        capture_output=True,
        text=True,
        timeout=10,
    )
    return result.returncode


def test_abrupt_crash_during_staging_blocks_new_cleanup_and_recovers_byte_exact():
    """Abrupt termination mid-staging persists journal, blocks new runs, and restores via SHA-256."""
    sentinels = {
        "first": b"\x00first-crash\xff",
        "core": b"\x01core-crash\xfe",
        "third": b"\x02third-crash\xfd",
    }
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel, extra_files=2)

            crash_code = run_crash(
                script,
                bmad_root,
                mode="crash-staging",
                also_remove=["third"],
                failed_stage="third",
            )
            assert crash_code == 137

            tx_dirs = transaction_directories(bmad_root)
            assert len(tx_dirs) == 1
            journal_path = tx_dirs[0] / ".cleanup-journal.json"
            assert journal_path.is_file()
            journal = json.loads(journal_path.read_text(encoding="utf-8"))
            assert journal["phase"] == "staging"
            assert not (bmad_root / "first").exists()
            assert not (bmad_root / "core").exists()
            assert (bmad_root / "third").is_dir()

            # A fresh normal cleanup must fail closed while leftover transaction exists.
            blocked_code, blocked_data = run_cleanup(
                script, bmad_root, also_remove=["third"]
            )
            assert blocked_code == 2, blocked_data
            assert blocked_data["phase"] == "startup-check"
            assert blocked_data["byte_complete_recovery"] is False
            assert str(tx_dirs[0]) in blocked_data["leftover_transactions"]

            # --recover restores staged targets byte-for-byte with SHA-256 verification.
            recover_code, recover_data = run_recover(script, bmad_root)
            assert recover_code == 0, recover_data
            assert recover_data["status"] == "recovered"
            assert recover_data["action"] == "restored"
            assert recover_data["byte_complete_recovery"] is True
            tx_report = recover_data["transactions_recovered"][0]
            assert tx_report["directories_restored"] == ["core", "first"]
            for name, sentinel in sentinels.items():
                assert (bmad_root / name / "sentinel.bin").read_bytes() == sentinel
                assert (bmad_root / name / "nested" / "extra-0.bin").read_bytes() == sentinel + b"\x00"
                assert (bmad_root / name / "nested" / "extra-1.bin").read_bytes() == sentinel + b"\x01"
            assert not transaction_directories(bmad_root)

            # Re-running --recover is idempotent once clean.
            repeat_code, repeat_data = run_recover(script, bmad_root)
            assert repeat_code == 0, repeat_data
            assert repeat_data["action"] == "none"


def test_abrupt_crash_during_rollback_recovers_remaining_targets_byte_exact():
    """Abrupt termination mid-rollback leaves a valid rolling-back journal that --recover finishes."""
    sentinels = {"first": b"rb-first", "core": b"rb-core", "third": b"rb-third"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel, extra_files=1)

            crash_code = run_crash(
                script,
                bmad_root,
                mode="crash-rollback",
                also_remove=["third"],
                failed_stage="third",
                failed_restore="first",
            )
            assert crash_code == 137

            tx_dirs = transaction_directories(bmad_root)
            assert len(tx_dirs) == 1
            journal = json.loads((tx_dirs[0] / ".cleanup-journal.json").read_text(encoding="utf-8"))
            assert journal["phase"] == "rolling-back"
            assert not (bmad_root / "first").exists()
            assert (bmad_root / "core").is_dir()
            assert (bmad_root / "third").is_dir()

            recover_code, recover_data = run_recover(script, bmad_root)
            assert recover_code == 0, recover_data
            assert recover_data["action"] == "restored"
            assert recover_data["byte_complete_recovery"] is True
            assert recover_data["transactions_recovered"][0]["directories_restored"] == ["first"]
            for name, sentinel in sentinels.items():
                assert (bmad_root / name / "sentinel.bin").read_bytes() == sentinel
            assert not transaction_directories(bmad_root)


def test_partial_final_delete_reports_exact_integrity_and_purges_idempotently():
    """Post-commit partial unlink reports intact/partially_deleted/deleted and never claims byte-complete recovery."""
    sentinels = {"first": b"pf-first", "core": b"pf-core", "third": b"pf-third"}
    for script in LOCAL_SCRIPTS:
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            for name, sentinel in sentinels.items():
                write_target(bmad_root, name, sentinel, extra_files=1)

            code, data = run_cleanup(
                script,
                bmad_root,
                also_remove=["third"],
                mode="partial-unlink-final",
            )
            assert code == 2, data
            assert data["phase"] == "final-cleanup"
            assert data["byte_complete_recovery"] is False
            integrity_by_dir = {
                item["directory"]: item["integrity"] for item in data["target_integrity"]
            }
            assert integrity_by_dir == {
                "first": "deleted",
                "core": "partially_deleted",
                "third": "intact",
            }
            assert Path(data["journal_path"]).is_file()

            # --recover without --purge fails closed with exact per-target integrity and never claims byte-complete recovery.
            inspect_code, inspect_data = run_recover(script, bmad_root, purge=False)
            assert inspect_code == 2, inspect_data
            assert inspect_data["phase"] == "finalizing"
            assert inspect_data["byte_complete_recovery"] is False
            assert inspect_data["all_targets_intact"] is False
            inspect_integrity = {
                item["directory"]: item["integrity"] for item in inspect_data["targets"]
            }
            assert inspect_integrity == {
                "first": "deleted",
                "core": "partially_deleted",
                "third": "intact",
            }
            assert len(transaction_directories(bmad_root)) == 1

            # --recover --purge idempotently finishes deletion and reports pre-purge integrity.
            purge_code, purge_data = run_recover(script, bmad_root, purge=True)
            assert purge_code == 0, purge_data
            assert purge_data["status"] == "recovered"
            assert purge_data["action"] == "purged"
            assert purge_data["byte_complete_recovery"] is False
            purge_integrity = {
                item["directory"]: item["integrity"]
                for item in purge_data["transactions_recovered"][0]["targets"]
            }
            assert purge_integrity == {
                "first": "deleted",
                "core": "partially_deleted",
                "third": "intact",
            }
            assert not transaction_directories(bmad_root)

            # Re-running --recover --purge is idempotent.
            repeat_code, repeat_data = run_recover(script, bmad_root, purge=True)
            assert repeat_code == 0, repeat_data
            assert repeat_data["action"] == "none"


def test_corrupt_missing_escape_and_tampered_recovery_fail_closed():
    """Missing journal, corrupt JSON, escaping paths, and SHA-256 mismatch all exit 2 without corrupting state."""
    for script in LOCAL_SCRIPTS:
        # 1. Missing journal
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            tx_dir = bmad_root / ".legacy-cleanup-missing"
            tx_dir.mkdir(parents=True)
            code, data = run_recover(script, bmad_root)
            assert code == 2, data
            assert data["byte_complete_recovery"] is False

        # 2. Corrupt journal JSON
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            tx_dir = bmad_root / ".legacy-cleanup-corrupt"
            tx_dir.mkdir(parents=True)
            (tx_dir / ".cleanup-journal.json").write_text("{truncated", encoding="utf-8")
            code, data = run_recover(script, bmad_root)
            assert code == 2, data
            assert data["byte_complete_recovery"] is False

        # 3. Escaping original_path in journal
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            bmad_root = root / "_bmad"
            tx_dir = bmad_root / ".legacy-cleanup-escape"
            tx_dir.mkdir(parents=True)
            outside = root / "outside"
            journal = {
                "schema_version": 1,
                "bmad_root": str(bmad_root.resolve()),
                "phase": "staging",
                "targets": [
                    {
                        "directory": "../outside",
                        "original_path": str(outside),
                        "staged_path": str(tx_dir / "0000"),
                        "file_count": 0,
                        "tree_sha256": "a" * 64,
                        "state": "staged",
                    }
                ],
            }
            (tx_dir / ".cleanup-journal.json").write_text(json.dumps(journal), encoding="utf-8")
            code, data = run_recover(script, bmad_root)
            assert code == 2, data
            assert data["byte_complete_recovery"] is False
            assert not outside.exists()

        # 4. Tampered bytes in pre-commit staged directory fail SHA-256 verification
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"original-bytes")
            write_target(bmad_root, "core", b"core-bytes")
            write_target(bmad_root, "third", b"third-bytes")
            crash_code = run_crash(
                script,
                bmad_root,
                mode="crash-staging",
                also_remove=["third"],
                failed_stage="third",
            )
            assert crash_code == 137
            tx_dir = transaction_directories(bmad_root)[0]
            (tx_dir / "0000" / "sentinel.bin").write_bytes(b"tampered-bytes")
            code, data = run_recover(script, bmad_root)
            assert code == 2, data
            assert data["byte_complete_recovery"] is False
            assert data["integrity"] == "partially_deleted"
            assert not (bmad_root / "first").exists()


def test_journal_and_metadata_error_paths_and_symlink_count_consistency():
    """Post-restore journal write failure, staging-init cleanup, rmdir journal restore, and symlink counts."""
    harness = r'''
import importlib.util
import json
import sys
from pathlib import Path

script, scenario, bmad_dir = sys.argv[1:4]
extra = sys.argv[4:]
spec = importlib.util.spec_from_file_location("cleanup_review_fault", script)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

if scenario == "recover-post-restore-write-fail":
    real_write = module.write_journal_atomic
    calls = {"count": 0}
    def flaky_write(tx_dir, journal):
        calls["count"] += 1
        if calls["count"] >= 2:
            raise OSError("simulated post-restore journal write failure")
        return real_write(tx_dir, journal)
    module.write_journal_atomic = flaky_write
    sys.argv = [script, "--bmad-dir", bmad_dir, "--recover"]
elif scenario in ("staging-init-write-fail", "staging-init-write-and-rmdir-fail"):
    def fail_write(tx_dir, journal):
        (tx_dir / ".cleanup-journal.json.tmp.99999").write_text("partial", encoding="utf-8")
        raise OSError("simulated staging-init journal write failure")
    module.write_journal_atomic = fail_write
    if scenario == "staging-init-write-and-rmdir-fail":
        real_rmdir = Path.rmdir
        def fail_rmdir(self):
            if self.name.startswith(".legacy-cleanup-"):
                raise OSError("simulated rmdir failure")
            return real_rmdir(self)
        Path.rmdir = fail_rmdir
    sys.argv = [script, "--bmad-dir", bmad_dir, "--module-code", "first", *extra]
elif scenario == "purge-rmdir-fail-restores-journal":
    real_rmdir = Path.rmdir
    def fail_rmdir(self):
        if self.name.startswith(".legacy-cleanup-"):
            raise OSError("simulated rmdir failure")
        return real_rmdir(self)
    Path.rmdir = fail_rmdir
    sys.argv = [script, "--bmad-dir", bmad_dir, "--recover", "--purge"]
elif scenario == "final-rmtree-fail-symlink":
    def fail_rmtree(path, *args, **kwargs):
        raise OSError("simulated final rmtree failure")
    module.shutil.rmtree = fail_rmtree
    sys.argv = [script, "--bmad-dir", bmad_dir, "--module-code", "first"]
else:
    raise AssertionError(f"Unknown scenario: {scenario}")

module.main()
'''
    for script in LOCAL_SCRIPTS:
        # 1. Post-restore write_journal_atomic failure emits structured JSON exit 2 with restored target recorded.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first-bytes")
            write_target(bmad_root, "core", b"core-bytes")
            assert (
                run_crash(
                    script,
                    bmad_root,
                    mode="crash-staging",
                    failed_stage="core",
                )
                == 137
            )
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "recover-post-restore-write-fail", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            assert not result.stderr, result.stderr
            data = json.loads(result.stdout)
            assert data["status"] == "error"
            assert data["phase"] == "recovery"
            assert data["byte_complete_recovery"] is False
            assert data["directories_restored"] == ["first"]
            assert (bmad_root / "first" / "sentinel.bin").read_bytes() == b"first-bytes"

        # 2a. Staging-init write failure removes empty transaction dir so future runs are not wedged.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"init-first")
            write_target(bmad_root, "core", b"init-core")
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "staging-init-write-fail", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            data = json.loads(result.stdout)
            assert data["recovery_directory"] is None
            assert not transaction_directories(bmad_root)
            ok_code, ok_data = run_cleanup(script, bmad_root)
            assert ok_code == 0, ok_data

        # 2b. Staging-init write failure when rmdir also fails reports recovery_directory honestly.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"init-first-2")
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "staging-init-write-and-rmdir-fail", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            data = json.loads(result.stdout)
            tx_dirs = transaction_directories(bmad_root)
            assert len(tx_dirs) == 1
            assert data["recovery_directory"] == str(tx_dirs[0])
            assert "staging_cleanup_error" in data

        # 3. Failing rmdir during remove_transaction_metadata restores .cleanup-journal.json for idempotent retry.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"rmdir-first")
            write_target(bmad_root, "core", b"rmdir-core")
            code, _ = run_cleanup(script, bmad_root, mode="partial-unlink-final")
            assert code == 2
            tx_dir = transaction_directories(bmad_root)[0]
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "purge-rmdir-fail-restores-journal", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            assert (tx_dir / ".cleanup-journal.json").is_file()
            retry_code, retry_data = run_recover(script, bmad_root, purge=True)
            assert retry_code == 0, retry_data
            assert retry_data["action"] == "purged"
            assert not transaction_directories(bmad_root)

        # 4. File symlinks inside a target keep expected_file_count consistent with regular_file_count.
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            bmad_root = root / "_bmad"
            bmad_root.mkdir()
            external = root / "external.txt"
            external.write_text("external", encoding="utf-8")
            target = write_target(bmad_root, "first", b"regular-file")
            (target / "linked.txt").symlink_to(external)
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "final-rmtree-fail-symlink", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            data = json.loads(result.stdout)
            integrity = data["target_integrity"][0]
            assert integrity["integrity"] == "intact"
            assert integrity["expected_file_count"] == 1
            assert integrity["actual_file_count"] == 1
            inspect_code, inspect_data = run_recover(script, bmad_root, purge=False)
            assert inspect_code == 2, inspect_data
            inspect_target = inspect_data["targets"][0]
            assert inspect_target["expected_file_count"] == 1
            assert inspect_target["actual_file_count"] == 1


def test_purge_non_directory_finalizing_transition_and_recovery_permission_errors():
    """Verify --recover --purge handles symlink/file staged entries, pre-commit finalizing journal errors roll back consistently, and --recover permission errors emit JSON exit 2."""
    harness = r'''
import importlib.util
import os
import sys
from pathlib import Path

script, scenario, bmad_dir = sys.argv[1:4]
spec = importlib.util.spec_from_file_location("cleanup_edge_cases", script)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

if scenario in ("finalizing-journal-write-fail", "finalizing-journal-write-and-rollback-fail"):
    real_write = module.write_journal_atomic
    def fail_on_finalizing(tx_dir, journal):
        if journal.get("phase") == "finalizing":
            raise OSError("simulated ENOSPC on finalizing transition")
        return real_write(tx_dir, journal)
    module.write_journal_atomic = fail_on_finalizing
    if scenario == "finalizing-journal-write-and-rollback-fail":
        real_rename = Path.rename
        def fail_rollback_rename(self, target):
            if self.parent.name.startswith(module.TRANSACTION_PREFIX):
                raise OSError("simulated rollback rename failure")
            return real_rename(self, target)
        Path.rename = fail_rollback_rename
    sys.argv = [script, "--bmad-dir", bmad_dir, "--module-code", "first"]
elif scenario == "recover-bmad-root-permission-error":
    real_file_mode = module.file_mode
    resolved_root = Path(bmad_dir).resolve()
    def fail_root_mode(path, follow_symlinks=True):
        if Path(path) == resolved_root:
            raise PermissionError("simulated bmad_root permission denied")
        return real_file_mode(path, follow_symlinks)
    module.file_mode = fail_root_mode
    sys.argv = [script, "--bmad-dir", bmad_dir, "--recover"]
elif scenario == "recover-tx-dir-permission-error":
    real_file_mode = module.file_mode
    def fail_journal_mode(path, follow_symlinks=True):
        if Path(path).name == module.JOURNAL_FILENAME:
            raise PermissionError("simulated journal lstat permission denied")
        return real_file_mode(path, follow_symlinks)
    module.file_mode = fail_journal_mode
    sys.argv = [script, "--bmad-dir", bmad_dir, "--recover"]
else:
    raise AssertionError(f"Unknown scenario: {scenario}")

module.main()
'''
    for script in LOCAL_SCRIPTS:
        # 1. --recover --purge unlinks symlink and regular-file staged entries without touching symlink targets.
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            bmad_root = root / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"first-bytes")
            write_target(bmad_root, "core", b"core-bytes")
            external_dir = root / "external-keep"
            external_dir.mkdir()
            external_file = external_dir / "precious.txt"
            external_file.write_text("must survive purge", encoding="utf-8")

            code, _ = run_cleanup(script, bmad_root, mode="partial-unlink-final")
            assert code == 2
            tx_dir = transaction_directories(bmad_root)[0]
            staged_0 = tx_dir / "0000"
            staged_1 = tx_dir / "0001"
            if staged_0.exists():
                shutil.rmtree(staged_0)
            if staged_1.exists():
                shutil.rmtree(staged_1)
            staged_0.symlink_to(external_dir, target_is_directory=True)
            staged_1.write_text("replaced by regular file", encoding="utf-8")

            inspect_code, inspect_data = run_recover(script, bmad_root, purge=False)
            assert inspect_code == 2, inspect_data
            assert inspect_data["action"] == "inspection-only"
            assert [t["integrity"] for t in inspect_data["targets"]] == [
                "partially_deleted",
                "partially_deleted",
            ]

            purge_code, purge_data = run_recover(script, bmad_root, purge=True)
            assert purge_code == 0, purge_data
            assert purge_data["action"] == "purged"
            assert not transaction_directories(bmad_root)
            assert external_file.read_text(encoding="utf-8") == "must survive purge"

        # 2a. Pre-commit finalizing journal write failure rolls back staged targets cleanly.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"commit-fail-first")
            write_target(bmad_root, "core", b"commit-fail-core")
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "finalizing-journal-write-fail", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            assert not result.stderr, result.stderr
            data = json.loads(result.stdout)
            assert data["status"] == "error"
            assert data["phase"] == "staging"
            assert data["directories_removed"] == []
            assert data["rollback_complete"] is True
            assert sorted(data["directories_restored"]) == ["core", "first"]
            assert (bmad_root / "first" / "sentinel.bin").read_bytes() == b"commit-fail-first"
            assert (bmad_root / "core" / "sentinel.bin").read_bytes() == b"commit-fail-core"
            assert not transaction_directories(bmad_root)

        # 2b. Pre-commit finalizing journal write failure + rollback rename failure stays consistent with --recover.
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"commit-fail-rb-first")
            write_target(bmad_root, "core", b"commit-fail-rb-core")
            result = subprocess.run(
                [sys.executable, "-c", harness, str(script), "finalizing-journal-write-and-rollback-fail", str(bmad_root)],
                capture_output=True, text=True, timeout=10,
            )
            assert result.returncode == 2, (result.stdout, result.stderr)
            assert not result.stderr, result.stderr
            data = json.loads(result.stdout)
            assert data["phase"] == "staging"
            assert data["directories_removed"] == []
            assert data["rollback_complete"] is False
            assert data["recovery_directory"] is not None
            rec_code, rec_data = run_recover(script, bmad_root, purge=False)
            assert rec_code == 0, rec_data
            assert rec_data["action"] == "restored"
            assert rec_data["byte_complete_recovery"] is True
            assert (bmad_root / "first" / "sentinel.bin").read_bytes() == b"commit-fail-rb-first"
            assert (bmad_root / "core" / "sentinel.bin").read_bytes() == b"commit-fail-rb-core"

        # 3. PermissionError in file_mode during --recover emits structured JSON exit 2 (never exit 1 traceback).
        with tempfile.TemporaryDirectory() as tmp:
            bmad_root = Path(tmp) / "_bmad"
            bmad_root.mkdir()
            write_target(bmad_root, "first", b"perm-first")
            assert run_crash(script, bmad_root, mode="crash-staging", failed_stage="first") == 137

            for scenario in ("recover-bmad-root-permission-error", "recover-tx-dir-permission-error"):
                result = subprocess.run(
                    [sys.executable, "-c", harness, str(script), scenario, str(bmad_root)],
                    capture_output=True, text=True, timeout=10,
                )
                assert result.returncode == 2, (scenario, result.stdout, result.stderr)
                assert not result.stderr, (scenario, result.stderr)
                data = json.loads(result.stdout)
                assert data["status"] == "error"
                assert data["phase"] == "recovery"
                assert data["byte_complete_recovery"] is False


if __name__ == "__main__":
    tests = [
        test_verified_duplicate_removal,
        test_escaping_targets_fail_before_any_cleanup,
        test_live_migration_data_protects_every_candidate,
        test_late_skill_failure_protects_earlier_candidates,
        test_one_missing_replacement_blocks_multiple_legacy_skills,
        test_replacement_inside_different_cleanup_target_is_rejected,
        test_filesystem_failures_use_runtime_json_contract,
        test_target_and_skill_inspection_failures_use_runtime_json_contract,
        test_underlying_filesystem_errors_cannot_hide_protected_data,
        test_missing_or_unsafe_replacement_protects_every_candidate,
        test_safe_non_skill_and_idempotent_cleanup,
        test_unresolved_project_root_guard_is_preserved,
        test_successful_batch_preserves_order_and_file_count,
        test_staging_failure_restores_every_target_byte_for_byte,
        test_incomplete_rollback_retains_exact_recovery_mapping,
        test_final_cleanup_failure_retains_recoverable_staged_contents,
        test_partial_final_cleanup_reports_only_surviving_targets,
        test_recovery_probe_failure_preserves_original_error_json,
        test_verbose_diagnostic_failures_do_not_change_transaction_state,
        test_empty_batch_creates_no_transaction_state,
        test_abrupt_crash_during_staging_blocks_new_cleanup_and_recovers_byte_exact,
        test_abrupt_crash_during_rollback_recovers_remaining_targets_byte_exact,
        test_partial_final_delete_reports_exact_integrity_and_purges_idempotently,
        test_corrupt_missing_escape_and_tampered_recovery_fail_closed,
        test_journal_and_metadata_error_paths_and_symlink_count_consistency,
        test_purge_non_directory_finalizing_transition_and_recovery_permission_errors,
        test_agent_entry_points_are_byte_identical,
        test_manifest_hashes_match_canonical_files,
        test_ci_runs_canonical_suite_as_blocking_no_bytecode_gate,
    ]
    passed = 0
    failed = 0
    for test in tests:
        try:
            test()
            print(f"  PASS: {test.__name__}")
            passed += 1
        except AssertionError as error:
            print(f"  FAIL: {test.__name__}: {error}")
            failed += 1
        except Exception as error:
            print(f"  ERROR: {test.__name__}: {error}")
            failed += 1
    print(f"\n{passed} passed, {failed} failed")
    sys.exit(1 if failed else 0)
