#!/usr/bin/env python3
# /// script
# requires-python = ">=3.9"
# dependencies = []
# ///
"""Remove legacy module directories from _bmad/ after config migration.

After merge-config.py and merge-help-csv.py have migrated config data and
deleted individual legacy files, this script removes the now-redundant
directory trees. These directories contain skill files that are already
installed at .claude/skills/ (or equivalent) — only the config files at
_bmad/ root need to persist.

Every requested target is validated as a direct child of the resolved _bmad
root before target contents are inspected. Skill-bearing directories are
removed only when every skill has a distinct external replacement containing
a regular SKILL.md. Directories without skills (like _config/) are removed
directly once all validation succeeds.

Exit codes: 0=success (including nothing to remove), 1=validation error, 2=runtime error
"""

from __future__ import annotations

import argparse
import errno
import hashlib
import json
import os
import shutil
import stat
import sys
import tempfile
from pathlib import Path

JOURNAL_FILENAME = ".cleanup-journal.json"
TRANSACTION_PREFIX = ".legacy-cleanup-"
JOURNAL_SCHEMA_VERSION = 1
VALID_JOURNAL_PHASES = ("staging", "rolling-back", "finalizing")


def parse_args():
    parser = argparse.ArgumentParser(
        description="Remove legacy module directories from _bmad/ after config migration."
    )
    parser.add_argument(
        "--bmad-dir",
        required=True,
        help="Path to the _bmad/ directory",
    )
    parser.add_argument(
        "--module-code",
        required=False,
        help="Module code being cleaned up (e.g. 'bmb'); required unless --recover is used",
    )
    parser.add_argument(
        "--also-remove",
        action="append",
        default=[],
        help="Additional directory names under _bmad/ to remove (repeatable)",
    )
    parser.add_argument(
        "--skills-dir",
        help="Path to .claude/skills/ — required when a cleanup target contains "
        "legacy skills",
    )
    parser.add_argument(
        "--recover",
        action="store_true",
        help="Inspect and recover interrupted legacy cleanup transactions under --bmad-dir",
    )
    parser.add_argument(
        "--purge",
        action="store_true",
        help="With --recover, idempotently purge post-commit finalizing transactions",
    )
    parser.add_argument(
        "--verbose",
        action="store_true",
        help="Print detailed progress to stderr",
    )
    return parser.parse_args()


def validation_error(error: str, **details) -> None:
    """Emit a validation error as JSON and stop before cleanup begins."""
    result = {"status": "error", "error": error}
    result.update(details)
    print(json.dumps(result, indent=2))
    sys.exit(1)


def runtime_error(error: str, **details) -> None:
    """Emit a runtime error as JSON using the documented exit code."""
    result = {"status": "error", "error": error}
    result.update(details)
    print(json.dumps(result, indent=2))
    sys.exit(2)


def file_mode(path: Path, follow_symlinks: bool = True) -> int:
    """Read metadata without suppressing access and other unexpected errors."""
    try:
        return (path.stat() if follow_symlinks else path.lstat()).st_mode
    except (FileNotFoundError, NotADirectoryError):
        return 0


def scan_files(root: Path):
    """Walk regular files without following directory links or hiding scan errors."""
    pending = [root]
    while pending:
        with os.scandir(pending.pop()) as entries:
            for entry in entries:
                if entry.is_dir(follow_symlinks=False):
                    pending.append(Path(entry.path))
                elif entry.is_file():
                    yield Path(entry.path)


def resolve_cleanup_targets(bmad_dir: str, directory_names: list) -> tuple:
    """Resolve and validate all cleanup targets before inspecting any target.

    Each requested value must be one relative path component whose resolved
    target has the resolved _bmad root as its parent.

    Returns:
        (resolved_bmad_root, [(requested_name, resolved_target), ...]) tuple

    Raises SystemExit(1) if any requested value is unsafe, or SystemExit(2)
    if a filesystem error occurs while inspecting a target.
    """
    try:
        bmad_root = Path(bmad_dir).resolve()
    except (OSError, RuntimeError) as error:
        validation_error(
            "The _bmad root could not be resolved",
            bmad_dir=bmad_dir,
            reason=str(error),
        )
    targets = []
    rejected = []

    for directory_name in directory_names:
        requested = Path(directory_name)
        requested_entry = bmad_root / requested
        reason = None
        resolved_target = None

        if not directory_name or requested.is_absolute() or len(requested.parts) != 1:
            reason = "target must be one relative directory name"
        else:
            try:
                target_is_symlink = stat.S_ISLNK(file_mode(requested_entry, False))
            except (OSError, RuntimeError) as error:
                runtime_error(
                    "Failed to inspect cleanup target entry",
                    directory=directory_name,
                    path=str(requested_entry),
                    reason=str(error),
                )
            if target_is_symlink:
                reason = "cleanup target entry must not be a symlink"

        if reason is None:
            try:
                resolved_target = requested_entry.resolve()
            except (OSError, RuntimeError) as error:
                reason = f"target could not be resolved: {error}"
            else:
                if resolved_target.parent != bmad_root:
                    reason = "resolved target is not a direct child of the _bmad root"

        if reason:
            rejected.append(
                {
                    "directory": directory_name,
                    "resolved_path": (
                        str(resolved_target) if resolved_target is not None else None
                    ),
                    "reason": reason,
                }
            )
        else:
            targets.append((directory_name, resolved_target))

    target_names = {}
    for directory_name, resolved_target in targets:
        target_names.setdefault(resolved_target, []).append(directory_name)
    collisions = {
        resolved_target: names
        for resolved_target, names in target_names.items()
        if len(names) > 1
    }
    if collisions:
        targets = [
            (directory_name, resolved_target)
            for directory_name, resolved_target in targets
            if resolved_target not in collisions
        ]
        for resolved_target, names in collisions.items():
            for directory_name in names:
                rejected.append(
                    {
                        "directory": directory_name,
                        "resolved_path": str(resolved_target),
                        "reason": (
                            "multiple requested names resolve to the same cleanup target: "
                            + ", ".join(names)
                        ),
                    }
                )

    if rejected:
        validation_error(
            "Cleanup targets must resolve to direct children of the _bmad root",
            bmad_dir=str(bmad_root),
            rejected_targets=[item["directory"] for item in rejected],
            target_errors=rejected,
        )

    return bmad_root, targets


def find_skill_dirs(base_path: Path) -> list:
    """Find directories that contain a SKILL.md file.

    Walks the directory tree and returns each directory containing a SKILL.md.
    These are considered legacy skill directories.

    Returns:
        List of resolved skill directory paths.
    """
    skills = []
    try:
        if not stat.S_ISDIR(file_mode(base_path)):
            return skills
        for skill_md in scan_files(base_path):
            if skill_md.name == "SKILL.md":
                skills.append(skill_md.parent.resolve())
    except (OSError, RuntimeError) as error:
        runtime_error(
            "Failed to scan cleanup target for legacy skills",
            path=str(base_path),
            reason=str(error),
        )
    return sorted(set(skills), key=str)


def protect_live_migration_data(targets: list) -> None:
    """Reject cleanup when any target still contains live migration files."""
    protected = []
    for directory_name, target in targets:
        try:
            if not stat.S_ISDIR(file_mode(target)):
                continue
            live_files = []
            for marker_name in ("config.yaml", "module-help.csv"):
                marker = target / marker_name
                if file_mode(marker, False):
                    live_files.append(marker_name)
        except (OSError, RuntimeError) as error:
            runtime_error(
                "Failed to inspect cleanup target for live migration data",
                directory=directory_name,
                path=str(target),
                reason=str(error),
            )
        if live_files:
            protected.append(
                {
                    "directory": directory_name,
                    "path": str(target),
                    "live_migration_files": live_files,
                }
            )

    if protected:
        validation_error(
            "Cleanup targets still contain live migration data",
            protected_directories=protected,
        )


def verify_skills_installed(targets: list, skills_dir, verbose: bool = False) -> list:
    """Verify distinct, external replacement copies for every legacy skill.

    Scans each validated target for skill folders, then checks that a matching
    directory exists under skills_dir, resolves outside every cleanup target,
    differs from the legacy skill directory, and contains a regular SKILL.md.
    Directories that contain no skills (like _config/) are silently skipped.

    Returns:
        List of verified skill names.

    Raises SystemExit(1) if skills_dir cannot be resolved, or if any skill
    replacement is missing or unsafe, or SystemExit(2) if a filesystem error
    occurs while inspecting a target or replacement.
    """
    all_verified = []
    missing = []
    unsafe = []
    cleanup_paths = [target for _, target in targets]
    if skills_dir:
        try:
            resolved_skills_dir = Path(skills_dir).resolve()
        except (OSError, RuntimeError) as error:
            validation_error(
                "The skills directory could not be resolved",
                skills_dir=skills_dir,
                reason=str(error),
            )
    else:
        resolved_skills_dir = None

    for directory_name, legacy_path in targets:
        try:
            legacy_is_dir = stat.S_ISDIR(file_mode(legacy_path))
        except (OSError, RuntimeError) as error:
            runtime_error(
                "Failed to inspect cleanup target for legacy skills",
                directory=directory_name,
                path=str(legacy_path),
                reason=str(error),
            )
        if not legacy_is_dir:
            continue

        legacy_skill_dirs = find_skill_dirs(legacy_path)
        if not legacy_skill_dirs:
            if verbose:
                print(
                    f"No skills found in {directory_name}/ — skipping verification",
                    file=sys.stderr,
                )
            continue

        for legacy_skill_dir in legacy_skill_dirs:
            skill_name = legacy_skill_dir.name
            if resolved_skills_dir is None:
                missing.append(
                    {
                        "skill": skill_name,
                        "legacy_path": str(legacy_skill_dir),
                        "reason": "--skills-dir is required for skill-bearing targets",
                    }
                )
                if verbose:
                    print(
                        f"MISSING: {skill_name} — --skills-dir is required for skill-bearing targets",
                        file=sys.stderr,
                    )
                continue

            unresolved_installed_path = resolved_skills_dir / skill_name
            try:
                installed_path = unresolved_installed_path.resolve()
            except (OSError, RuntimeError) as error:
                unsafe.append(
                    {
                        "skill": skill_name,
                        "legacy_path": str(legacy_skill_dir),
                        "replacement_path": str(unresolved_installed_path),
                        "reason": f"replacement could not be resolved: {error}",
                    }
                )
                if verbose:
                    print(
                        f"UNSAFE: {skill_name} — replacement could not be resolved: {error}",
                        file=sys.stderr,
                    )
                continue
            installed_skill_md = installed_path / "SKILL.md"
            unsafe_reason = None

            if installed_path == legacy_skill_dir:
                unsafe_reason = "replacement aliases the legacy skill directory"
            elif any(
                installed_path == cleanup_path or cleanup_path in installed_path.parents
                for cleanup_path in cleanup_paths
            ):
                unsafe_reason = "replacement is inside a cleanup target"
            else:
                try:
                    installed_is_dir = stat.S_ISDIR(file_mode(installed_path))
                    skill_md_mode = file_mode(installed_skill_md, False)
                    skill_md_is_file = stat.S_ISREG(skill_md_mode)
                    skill_md_is_symlink = stat.S_ISLNK(skill_md_mode)
                except (OSError, RuntimeError) as error:
                    if isinstance(error, OSError) and error.errno == errno.ELOOP:
                        unsafe.append(
                            {
                                "skill": skill_name,
                                "legacy_path": str(legacy_skill_dir),
                                "replacement_path": str(installed_path),
                                "reason": "replacement contains a symlink loop",
                            }
                        )
                        continue
                    runtime_error(
                        "Failed to inspect a legacy skill replacement",
                        skill=skill_name,
                        path=str(installed_path),
                        reason=str(error),
                    )

            if unsafe_reason:
                unsafe.append(
                    {
                        "skill": skill_name,
                        "legacy_path": str(legacy_skill_dir),
                        "replacement_path": str(installed_path),
                        "reason": unsafe_reason,
                    }
                )
                if verbose:
                    print(
                        f"UNSAFE: {skill_name} — {unsafe_reason} at {installed_path}",
                        file=sys.stderr,
                    )
            elif not installed_is_dir:
                missing.append(
                    {
                        "skill": skill_name,
                        "legacy_path": str(legacy_skill_dir),
                        "replacement_path": str(installed_path),
                        "reason": "replacement directory is missing",
                    }
                )
                if verbose:
                    print(
                        f"MISSING: {skill_name} not found at {installed_path}",
                        file=sys.stderr,
                    )
                continue
            elif not skill_md_is_file or skill_md_is_symlink:
                missing.append(
                    {
                        "skill": skill_name,
                        "legacy_path": str(legacy_skill_dir),
                        "replacement_path": str(installed_path),
                        "reason": "replacement does not contain a regular SKILL.md",
                    }
                )
                if verbose:
                    print(
                        f"MISSING: {skill_name} at {installed_path} does not contain a regular SKILL.md",
                        file=sys.stderr,
                    )
                continue

            else:
                all_verified.append(skill_name)
                if verbose:
                    print(
                        f"Verified: {skill_name} has a safe replacement at {installed_path}",
                        file=sys.stderr,
                    )

    if missing or unsafe:
        validation_error(
            "Legacy skills do not have proven safe replacements",
            missing_skills=missing,
            unsafe_skills=unsafe,
            skills_dir=str(resolved_skills_dir) if resolved_skills_dir else None,
        )

    return sorted(set(all_verified))


def count_files(path: Path) -> int:
    """Count all files recursively in a directory."""
    count = 0
    for item in scan_files(path):
        count += 1
    return count


def print_verbose(verbose: bool, message: str) -> None:
    """Write a best-effort diagnostic that cannot affect cleanup state."""
    if not verbose:
        return
    try:
        print(message, file=sys.stderr)
    except Exception:
        pass


def fsync_directory(dir_path: Path) -> None:
    """Flush directory metadata to durable storage when supported by the OS."""
    o_directory = getattr(os, "O_DIRECTORY", 0)
    if not o_directory:
        return
    fd = None
    try:
        fd = os.open(dir_path, os.O_RDONLY | o_directory)
        os.fsync(fd)
    except OSError as error:
        if error.errno not in (errno.EINVAL, errno.EBADF, errno.EPERM):
            raise
    finally:
        if fd is not None:
            os.close(fd)


def write_journal_atomic(transaction_dir: Path, journal: dict) -> Path:
    """Atomically write and fsync the transaction journal inside transaction_dir."""
    journal_path = transaction_dir / JOURNAL_FILENAME
    tmp_path = transaction_dir / f"{JOURNAL_FILENAME}.tmp.{os.getpid()}"
    payload = (json.dumps(journal, indent=2, sort_keys=True) + "\n").encode("utf-8")
    fd = os.open(tmp_path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600)
    try:
        with os.fdopen(fd, "wb") as handle:
            fd = None
            handle.write(payload)
            handle.flush()
            os.fsync(handle.fileno())
    finally:
        if fd is not None:
            os.close(fd)
    os.replace(tmp_path, journal_path)
    fsync_directory(transaction_dir)
    return journal_path


def hash_regular_file(path: Path) -> tuple[str, int]:
    """Compute SHA-256 digest and byte size of a regular file without following links."""
    digest = hashlib.sha256()
    total_size = 0
    o_nofollow = getattr(os, "O_NOFOLLOW", 0)
    fd = os.open(path, os.O_RDONLY | o_nofollow)
    try:
        with os.fdopen(fd, "rb") as handle:
            fd = None
            while True:
                chunk = handle.read(65536)
                if not chunk:
                    break
                digest.update(chunk)
                total_size += len(chunk)
    finally:
        if fd is not None:
            os.close(fd)
    return digest.hexdigest(), total_size


def snapshot_directory(root: Path) -> dict:
    """Build a deterministic SHA-256 inventory of a directory tree without following symlinks."""
    entries = []
    regular_file_count = 0
    pending = [root]
    while pending:
        current = pending.pop()
        with os.scandir(current) as iterator:
            children = sorted(iterator, key=lambda entry: entry.name)
        for entry in children:
            entry_path = Path(entry.path)
            rel_path = entry_path.relative_to(root).as_posix()
            if entry.is_symlink():
                entries.append(
                    {
                        "path": rel_path,
                        "kind": "symlink",
                        "link_target": os.readlink(entry.path),
                    }
                )
            elif entry.is_dir(follow_symlinks=False):
                entries.append({"path": rel_path, "kind": "dir"})
                pending.append(entry_path)
            elif entry.is_file(follow_symlinks=False):
                file_hash, file_size = hash_regular_file(entry_path)
                entries.append(
                    {
                        "path": rel_path,
                        "kind": "file",
                        "size": file_size,
                        "sha256": file_hash,
                    }
                )
                regular_file_count += 1
            else:
                mode = entry.stat(follow_symlinks=False).st_mode
                entries.append({"path": rel_path, "kind": "other", "mode": mode})

    entries.sort(key=lambda item: item["path"])
    canonical = json.dumps(entries, sort_keys=True, separators=(",", ":")).encode(
        "utf-8"
    )
    return {
        "tree_sha256": hashlib.sha256(canonical).hexdigest(),
        "regular_file_count": regular_file_count,
        "entries": entries,
    }


def assess_staged_target_integrity(
    dirname: str,
    original_path: Path,
    staged_path: Path,
    expected_sha256: str,
    expected_file_count: int,
) -> tuple[dict, dict | None]:
    """Classify a staged target as intact, partially_deleted, deleted, or unreadable."""
    report = {
        "directory": dirname,
        "original_path": str(original_path),
        "staged_path": str(staged_path),
        "expected_sha256": expected_sha256,
        "expected_file_count": expected_file_count,
        "actual_sha256": None,
        "actual_file_count": 0,
        "integrity": "deleted",
    }
    try:
        exists = staged_path.exists()
        if not exists and not staged_path.is_symlink():
            return report, None
        if staged_path.is_symlink() or not staged_path.is_dir():
            report["integrity"] = "partially_deleted"
            return report, None
        actual = snapshot_directory(staged_path)
        report["actual_sha256"] = actual["tree_sha256"]
        report["actual_file_count"] = actual["regular_file_count"]
        report["integrity"] = (
            "intact"
            if actual["tree_sha256"] == expected_sha256
            else "partially_deleted"
        )
        return report, None
    except (OSError, RuntimeError) as probe_error:
        report["integrity"] = "unreadable"
        return report, {
            "directory": dirname,
            "staged_path": str(staged_path),
            "error": str(probe_error),
        }


def find_leftover_transactions(bmad_root: Path) -> list[Path]:
    """Return sorted leftover transaction entries under bmad_root."""
    if not stat.S_ISDIR(file_mode(bmad_root)):
        return []
    found = []
    with os.scandir(bmad_root) as entries:
        for entry in entries:
            if entry.name.startswith(TRANSACTION_PREFIX):
                found.append(Path(entry.path))
    return sorted(found, key=lambda item: item.name)


def is_hex_sha256(value) -> bool:
    """Return True if value is a 64-character lowercase/uppercase hex SHA-256 string."""
    return (
        isinstance(value, str)
        and len(value) == 64
        and all(ch in "0123456789abcdefABCDEF" for ch in value)
    )


def load_and_validate_journal(bmad_root: Path, transaction_dir: Path) -> tuple[dict, Path]:
    """Load and strictly validate a transaction journal, exiting 2 on corruption or escape."""
    journal_path = transaction_dir / JOURNAL_FILENAME
    try:
        tx_mode = file_mode(transaction_dir, False)
    except (OSError, RuntimeError) as error:
        runtime_error(
            f"Failed to inspect leftover cleanup transaction at {transaction_dir}: {error}",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )
    if stat.S_ISLNK(tx_mode) or not stat.S_ISDIR(tx_mode):
        runtime_error(
            "Leftover cleanup transaction entry is not a regular directory",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            byte_complete_recovery=False,
        )

    try:
        journal_mode = file_mode(journal_path, False)
    except (OSError, RuntimeError) as error:
        runtime_error(
            f"Failed to inspect cleanup journal at {journal_path}: {error}",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )
    if not journal_mode or stat.S_ISLNK(journal_mode) or not stat.S_ISREG(journal_mode):
        runtime_error(
            f"Missing or invalid cleanup journal at {journal_path}",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )

    try:
        raw = journal_path.read_text(encoding="utf-8")
        journal = json.loads(raw)
    except (OSError, UnicodeDecodeError, json.JSONDecodeError) as error:
        runtime_error(
            f"Corrupt or unreadable cleanup journal at {journal_path}: {error}",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )

    if not isinstance(journal, dict):
        runtime_error(
            "Cleanup journal root must be a JSON object",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )

    if (
        journal.get("schema_version") != JOURNAL_SCHEMA_VERSION
        or journal.get("phase") not in VALID_JOURNAL_PHASES
        or journal.get("bmad_root") != str(bmad_root)
        or not isinstance(journal.get("targets"), list)
        or len(journal["targets"]) == 0
    ):
        runtime_error(
            "Cleanup journal failed schema or root-binding validation",
            phase="recovery",
            recovery_directory=str(transaction_dir),
            journal_path=str(journal_path),
            byte_complete_recovery=False,
        )

    seen_dirs = set()
    seen_staged = set()
    for target in journal["targets"]:
        if not isinstance(target, dict):
            runtime_error(
                "Cleanup journal contains a malformed target entry",
                phase="recovery",
                recovery_directory=str(transaction_dir),
                journal_path=str(journal_path),
                byte_complete_recovery=False,
            )
        dirname = target.get("directory")
        original_raw = target.get("original_path")
        staged_raw = target.get("staged_path")
        tree_sha256 = target.get("tree_sha256")
        file_count = target.get("file_count")
        regular_file_count = target.get("regular_file_count")
        if (
            not isinstance(dirname, str)
            or not dirname
            or Path(dirname).is_absolute()
            or len(Path(dirname).parts) != 1
            or dirname in (".", "..")
            or dirname.startswith(TRANSACTION_PREFIX)
            or dirname in seen_dirs
            or not isinstance(original_raw, str)
            or not isinstance(staged_raw, str)
            or Path(original_raw) != bmad_root / dirname
            or Path(staged_raw).parent != transaction_dir
            or Path(staged_raw).name in ("", ".", "..", JOURNAL_FILENAME)
            or Path(staged_raw).name in seen_staged
            or not is_hex_sha256(tree_sha256)
            or not isinstance(file_count, int)
            or isinstance(file_count, bool)
            or file_count < 0
            or (
                regular_file_count is not None
                and (
                    not isinstance(regular_file_count, int)
                    or isinstance(regular_file_count, bool)
                    or regular_file_count < 0
                )
            )
        ):
            runtime_error(
                "Cleanup journal target entry failed containment or integrity schema validation",
                phase="recovery",
                recovery_directory=str(transaction_dir),
                journal_path=str(journal_path),
                byte_complete_recovery=False,
            )
        seen_dirs.add(dirname)
        seen_staged.add(Path(staged_raw).name)

    return journal, journal_path


def remove_transaction_metadata(
    transaction_dir: Path, bmad_root: Path, journal: dict | None = None
) -> None:
    """Remove journal and temporary journal files, then remove the empty transaction directory."""
    with os.scandir(transaction_dir) as entries:
        for entry in entries:
            if entry.name == JOURNAL_FILENAME or entry.name.startswith(
                f"{JOURNAL_FILENAME}.tmp."
            ):
                os.unlink(entry.path)
    try:
        transaction_dir.rmdir()
    except (OSError, RuntimeError):
        if (
            journal is not None
            and transaction_dir.exists()
            and not (transaction_dir / JOURNAL_FILENAME).exists()
        ):
            try:
                write_journal_atomic(transaction_dir, journal)
            except (OSError, RuntimeError):
                pass
        raise
    fsync_directory(bmad_root)


def purge_staged_targets_before_journal(
    bmad_root: Path,
    transaction_dir: Path,
    staged_paths: list[Path],
    journal: dict | None = None,
) -> None:
    """Remove every staged target tree before removing the journal and transaction directory."""
    for staged_path in staged_paths:
        staged_mode = file_mode(staged_path, False)
        if not staged_mode:
            continue
        if stat.S_ISLNK(staged_mode) or not stat.S_ISDIR(staged_mode):
            staged_path.unlink()
        else:
            shutil.rmtree(staged_path)
    remove_transaction_metadata(transaction_dir, bmad_root, journal)


def recover_transactions(
    bmad_dir: str, purge: bool = False, verbose: bool = False
) -> dict:
    """Inspect and recover or purge interrupted legacy cleanup transactions under bmad_dir."""
    try:
        bmad_root = Path(bmad_dir).resolve()
    except (OSError, RuntimeError) as error:
        validation_error(
            "The _bmad root could not be resolved",
            bmad_dir=bmad_dir,
            reason=str(error),
        )

    try:
        bmad_mode = file_mode(bmad_root)
    except (OSError, RuntimeError) as error:
        runtime_error(
            f"Failed to inspect _bmad root {bmad_root}: {error}",
            phase="recovery",
            bmad_dir=str(bmad_root),
            byte_complete_recovery=False,
        )

    if not stat.S_ISDIR(bmad_mode):
        validation_error(
            "The _bmad root directory does not exist",
            bmad_dir=str(bmad_root),
        )

    try:
        tx_dirs = find_leftover_transactions(bmad_root)
    except (OSError, RuntimeError) as error:
        runtime_error(
            f"Failed to scan {bmad_root} for leftover cleanup transactions: {error}",
            phase="recovery",
            bmad_dir=str(bmad_root),
            byte_complete_recovery=False,
        )

    if not tx_dirs:
        return {
            "status": "success",
            "action": "none",
            "bmad_dir": str(bmad_root),
            "transactions_recovered": [],
            "byte_complete_recovery": True,
        }

    recovered_transactions = []
    for tx_dir in tx_dirs:
        journal, journal_path = load_and_validate_journal(bmad_root, tx_dir)
        phase = journal["phase"]
        targets = journal["targets"]

        if phase in ("staging", "rolling-back"):
            preflight_reports = []
            to_restore = []
            for target in targets:
                dirname = target["directory"]
                original_path = Path(target["original_path"])
                staged_path = Path(target["staged_path"])
                expected_sha256 = target["tree_sha256"]
                expected_count = target["file_count"]
                try:
                    orig_mode = file_mode(original_path, False)
                    staged_mode = file_mode(staged_path, False)
                except (OSError, RuntimeError) as error:
                    runtime_error(
                        f"Failed to inspect recovery target {dirname}: {error}",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        byte_complete_recovery=False,
                    )

                orig_present = bool(orig_mode)
                staged_present = bool(staged_mode)
                if orig_present and staged_present:
                    runtime_error(
                        f"Conflicting original and staged paths exist for target '{dirname}'",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directory=dirname,
                        byte_complete_recovery=False,
                    )
                if not orig_present and not staged_present:
                    runtime_error(
                        f"Target '{dirname}' is missing from both original and staged paths",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directory=dirname,
                        integrity="deleted",
                        byte_complete_recovery=False,
                    )

                active_path = staged_path if staged_present else original_path
                active_mode = staged_mode if staged_present else orig_mode
                if stat.S_ISLNK(active_mode) or not stat.S_ISDIR(active_mode):
                    runtime_error(
                        f"Recovery target '{dirname}' is not a regular directory",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directory=dirname,
                        integrity="partially_deleted",
                        byte_complete_recovery=False,
                    )
                try:
                    actual = snapshot_directory(active_path)
                except (OSError, RuntimeError) as error:
                    runtime_error(
                        f"Failed to verify SHA-256 for recovery target '{dirname}': {error}",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directory=dirname,
                        integrity="unreadable",
                        byte_complete_recovery=False,
                    )
                if actual["tree_sha256"] != expected_sha256:
                    runtime_error(
                        f"SHA-256 verification failed for recovery target '{dirname}'",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directory=dirname,
                        integrity="partially_deleted",
                        expected_sha256=expected_sha256,
                        actual_sha256=actual["tree_sha256"],
                        byte_complete_recovery=False,
                    )

                if staged_present:
                    to_restore.append((target, original_path, staged_path))
                preflight_reports.append(
                    {
                        "directory": dirname,
                        "original_path": str(original_path),
                        "staged_path": str(staged_path),
                        "expected_sha256": expected_sha256,
                        "verified_sha256": actual["tree_sha256"],
                        "file_count": expected_count,
                        "integrity": "intact",
                        "location_before_recovery": "staged" if staged_present else "original",
                    }
                )

            journal["phase"] = "rolling-back"
            try:
                write_journal_atomic(tx_dir, journal)
            except (OSError, RuntimeError) as error:
                runtime_error(
                    f"Failed to update cleanup journal before recovery restore: {error}",
                    phase="recovery",
                    recovery_directory=str(tx_dir),
                    journal_path=str(journal_path),
                    byte_complete_recovery=False,
                )

            restored_names = []
            for target, original_path, staged_path in reversed(to_restore):
                dirname = target["directory"]
                print_verbose(verbose, f"Recovering {original_path} from {staged_path}")
                try:
                    staged_path.rename(original_path)
                    fsync_directory(bmad_root)
                    verified = snapshot_directory(original_path)
                except (OSError, RuntimeError) as error:
                    runtime_error(
                        f"Failed to restore {original_path} from {staged_path}: {error}",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directories_restored=restored_names,
                        directory=dirname,
                        byte_complete_recovery=False,
                    )
                if verified["tree_sha256"] != target["tree_sha256"]:
                    runtime_error(
                        f"Post-restore SHA-256 verification failed for '{dirname}'",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directories_restored=restored_names,
                        directory=dirname,
                        expected_sha256=target["tree_sha256"],
                        actual_sha256=verified["tree_sha256"],
                        byte_complete_recovery=False,
                    )
                target["state"] = "restored"
                restored_names.append(dirname)
                try:
                    write_journal_atomic(tx_dir, journal)
                except (OSError, RuntimeError) as error:
                    runtime_error(
                        f"Target '{dirname}' restored and SHA-256 verified, but failed to persist cleanup journal: {error}",
                        phase="recovery",
                        recovery_directory=str(tx_dir),
                        journal_path=str(journal_path),
                        directories_restored=restored_names,
                        directory=dirname,
                        byte_complete_recovery=False,
                    )

            try:
                remove_transaction_metadata(tx_dir, bmad_root, journal)
            except (OSError, RuntimeError) as error:
                runtime_error(
                    f"Targets restored and SHA-256 verified, but failed to remove transaction directory {tx_dir}: {error}",
                    phase="recovery",
                    recovery_directory=str(tx_dir),
                    directories_restored=restored_names,
                    byte_complete_recovery=True,
                )

            recovered_transactions.append(
                {
                    "transaction_directory": str(tx_dir),
                    "initial_phase": phase,
                    "action": "restored",
                    "byte_complete_recovery": True,
                    "directories_restored": restored_names,
                    "targets": preflight_reports,
                }
            )
            continue

        # phase == "finalizing" (post-commit)
        target_reports = []
        probe_errors = []
        surviving_targets = []
        staged_paths = []
        for target in targets:
            dirname = target["directory"]
            original_path = Path(target["original_path"])
            staged_path = Path(target["staged_path"])
            staged_paths.append(staged_path)
            expected_regular_count = target.get("regular_file_count")
            report, probe_error = assess_staged_target_integrity(
                dirname,
                original_path,
                staged_path,
                target["tree_sha256"],
                expected_regular_count
                if expected_regular_count is not None
                else target["file_count"],
            )
            target_reports.append(report)
            if probe_error is not None:
                probe_errors.append(probe_error)
            if report["integrity"] != "deleted":
                surviving_targets.append(
                    {
                        "directory": dirname,
                        "original_path": str(original_path),
                        "staged_path": str(staged_path),
                        "integrity": report["integrity"],
                        "expected_sha256": report["expected_sha256"],
                        "actual_sha256": report["actual_sha256"],
                    }
                )

        if probe_errors:
            runtime_error(
                f"Failed to probe post-commit finalizing transaction at {tx_dir}",
                phase="finalizing",
                action="inspection-failed",
                recovery_directory=str(tx_dir),
                journal_path=str(journal_path),
                byte_complete_recovery=False,
                targets=target_reports,
                recovery_targets=surviving_targets,
                recovery_probe_errors=probe_errors,
            )

        if not purge:
            runtime_error(
                f"Post-commit finalizing transaction at {tx_dir} requires explicit --purge to complete deletion",
                phase="finalizing",
                action="inspection-only",
                recovery_directory=str(tx_dir),
                journal_path=str(journal_path),
                byte_complete_recovery=False,
                all_targets_intact=all(
                    item["integrity"] == "intact" for item in target_reports
                ),
                targets=target_reports,
                recovery_targets=surviving_targets,
                hint="Re-run with --recover --purge to idempotently complete post-commit deletion.",
            )

        try:
            purge_staged_targets_before_journal(bmad_root, tx_dir, staged_paths, journal)
        except (OSError, RuntimeError) as error:
            runtime_error(
                f"Failed to purge finalizing transaction at {tx_dir}: {error}",
                phase="finalizing",
                action="purge-failed",
                recovery_directory=str(tx_dir),
                journal_path=str(journal_path),
                byte_complete_recovery=False,
                targets=target_reports,
            )

        recovered_transactions.append(
            {
                "transaction_directory": str(tx_dir),
                "initial_phase": phase,
                "action": "purged",
                "byte_complete_recovery": False,
                "purged_directories": [item["directory"] for item in target_reports],
                "targets": target_reports,
            }
        )

    all_byte_complete = all(
        item["byte_complete_recovery"] for item in recovered_transactions
    )
    return {
        "status": "recovered",
        "action": (
            recovered_transactions[0]["action"]
            if len(recovered_transactions) == 1
            else "mixed"
        ),
        "bmad_dir": str(bmad_root),
        "byte_complete_recovery": all_byte_complete,
        "transactions_recovered": recovered_transactions,
    }


def cleanup_directories(
    bmad_root: Path, targets: list, verbose: bool = False
) -> tuple:
    """Remove validated cleanup targets as one logical batch.

    Returns:
        (removed, not_found, total_files_removed) tuple
    """
    not_found = []
    removable = []
    total_files = 0

    for dirname, target in targets:
        try:
            if not target.exists():
                not_found.append(dirname)
                print_verbose(verbose, f"Not found (skipping): {target}")
                continue

            if not target.is_dir():
                print_verbose(verbose, f"Not a directory (skipping): {target}")
                not_found.append(dirname)
                continue

            file_count = count_files(target)
            snapshot = snapshot_directory(target)
        except (OSError, RuntimeError) as e:
            error_result = {
                "status": "error",
                "error": f"Failed to preflight {target}: {e}",
                "phase": "preflight",
                "directories_removed": [],
                "directories_failed": dirname,
                "directories_restored": [],
                "recovery_directory": None,
                "recovery_targets": [],
            }
            print(json.dumps(error_result, indent=2))
            sys.exit(2)

        removable.append((dirname, target, file_count, snapshot))
        total_files += file_count

    if not removable:
        return [], not_found, 0

    transaction_dir = None
    try:
        transaction_dir = Path(
            tempfile.mkdtemp(prefix=TRANSACTION_PREFIX, dir=bmad_root)
        )
        journal_targets = []
        for index, (dirname, target, file_count, snapshot) in enumerate(removable):
            journal_targets.append(
                {
                    "directory": dirname,
                    "original_path": str(target),
                    "staged_path": str(transaction_dir / f"{index:04d}"),
                    "file_count": file_count,
                    "tree_sha256": snapshot["tree_sha256"],
                    "regular_file_count": snapshot["regular_file_count"],
                    "entries": snapshot["entries"],
                    "state": "pending",
                }
            )
        journal = {
            "schema_version": JOURNAL_SCHEMA_VERSION,
            "bmad_root": str(bmad_root),
            "phase": "staging",
            "targets": journal_targets,
        }
        journal_path = write_journal_atomic(transaction_dir, journal)
        fsync_directory(bmad_root)
    except (OSError, RuntimeError) as e:
        recovery_directory = None
        staging_cleanup_error = None
        if transaction_dir is not None:
            try:
                with os.scandir(transaction_dir) as entries:
                    for entry in entries:
                        if entry.name == JOURNAL_FILENAME or entry.name.startswith(
                            f"{JOURNAL_FILENAME}.tmp."
                        ):
                            os.unlink(entry.path)
                transaction_dir.rmdir()
                fsync_directory(bmad_root)
            except (OSError, RuntimeError) as cleanup_error:
                staging_cleanup_error = str(cleanup_error)
                recovery_directory = str(transaction_dir)
        failed_dirname, failed_target, _, _ = removable[0]
        error_result = {
            "status": "error",
            "error": f"Failed to create cleanup staging directory: {e}",
            "phase": "staging",
            "directories_removed": [],
            "directories_failed": failed_dirname,
            "failed_target": str(failed_target),
            "directories_restored": [],
            "recovery_directory": recovery_directory,
            "recovery_targets": [],
        }
        if staging_cleanup_error is not None:
            error_result["staging_cleanup_error"] = staging_cleanup_error
        print(json.dumps(error_result, indent=2))
        sys.exit(2)

    def rollback_staged_targets_and_exit(
        failed_dirname: str, failed_target: Path, error_message: str
    ) -> None:
        journal["phase"] = "rolling-back"
        try:
            write_journal_atomic(transaction_dir, journal)
        except (OSError, RuntimeError):
            pass
        restored = []
        rollback_errors = []
        recovery_targets = []

        for (
            staged_index,
            staged_dirname,
            original_path,
            prior_staged_path,
            _,
            prior_snapshot,
        ) in reversed(staged):
            try:
                prior_staged_path.rename(original_path)
                journal["targets"][staged_index]["state"] = "restored"
                try:
                    write_journal_atomic(transaction_dir, journal)
                except (OSError, RuntimeError):
                    pass
                restored.append(staged_dirname)
                print_verbose(
                    verbose,
                    f"Restored {original_path} from {prior_staged_path}",
                )
            except (OSError, RuntimeError) as rollback_error:
                rollback_errors.append(
                    {
                        "directory": staged_dirname,
                        "error": str(rollback_error),
                    }
                )
                recovery_targets.append(
                    {
                        "directory": staged_dirname,
                        "original_path": str(original_path),
                        "staged_path": str(prior_staged_path),
                        "expected_sha256": prior_snapshot["tree_sha256"],
                    }
                )

        staging_cleanup_error = None
        recovery_directory = None
        if not recovery_targets:
            try:
                remove_transaction_metadata(transaction_dir, bmad_root, journal)
            except (OSError, RuntimeError) as cleanup_error:
                staging_cleanup_error = str(cleanup_error)
                recovery_directory = str(transaction_dir)
        else:
            recovery_directory = str(transaction_dir)
        error_result = {
            "status": "error",
            "error": error_message,
            "phase": "staging",
            "directories_removed": [],
            "directories_failed": failed_dirname,
            "failed_target": str(failed_target),
            "directories_restored": restored,
            "rollback_complete": not recovery_targets,
            "rollback_errors": rollback_errors,
            "recovery_directory": recovery_directory,
            "recovery_targets": recovery_targets,
            "journal_path": str(journal_path) if recovery_directory else None,
        }
        if staging_cleanup_error is not None:
            error_result["staging_cleanup_error"] = staging_cleanup_error
        print(json.dumps(error_result, indent=2))
        sys.exit(2)

    def emit_finalizing_error_and_exit(error: Exception) -> None:
        recovery_targets = []
        recovery_probe_errors = []
        target_integrity = []
        for _, dirname, original_path, staged_path, _, snapshot in staged:
            report, probe_error = assess_staged_target_integrity(
                dirname,
                original_path,
                staged_path,
                snapshot["tree_sha256"],
                snapshot["regular_file_count"],
            )
            target_integrity.append(report)
            if probe_error is not None:
                recovery_probe_errors.append(probe_error)
            if report["integrity"] != "deleted":
                recovery_targets.append(
                    {
                        "directory": dirname,
                        "original_path": str(original_path),
                        "staged_path": str(staged_path),
                        "integrity": report["integrity"],
                        "expected_sha256": report["expected_sha256"],
                        "actual_sha256": report["actual_sha256"],
                    }
                )

        # Ensure the durable journal remains persisted if any failure happened during finalizing.
        if transaction_dir.exists() and not journal_path.exists():
            try:
                write_journal_atomic(transaction_dir, journal)
            except (OSError, RuntimeError):
                pass

        error_result = {
            "status": "error",
            "error": f"Failed to finalize cleanup at {transaction_dir}: {error}",
            "phase": "final-cleanup",
            "directories_removed": removed,
            "directories_failed": None,
            "directories_restored": [],
            "byte_complete_recovery": False,
            "recovery_directory": str(transaction_dir),
            "journal_path": str(journal_path),
            "recovery_targets": recovery_targets,
            "target_integrity": target_integrity,
            "recovery_probe_errors": recovery_probe_errors,
        }
        print(json.dumps(error_result, indent=2))
        sys.exit(2)

    staged = []
    for index, (dirname, target, file_count, snapshot) in enumerate(removable):
        staged_path = transaction_dir / f"{index:04d}"
        print_verbose(
            verbose,
            f"Staging {target} ({file_count} files) at {staged_path}",
        )

        try:
            target.rename(staged_path)
            staged.append((index, dirname, target, staged_path, file_count, snapshot))
            journal["targets"][index]["state"] = "staged"
            write_journal_atomic(transaction_dir, journal)
            fsync_directory(bmad_root)
        except (OSError, RuntimeError) as e:
            rollback_staged_targets_and_exit(
                dirname,
                target,
                f"Failed to stage {target}: {e}",
            )

    removed = [dirname for _, dirname, _, _, _, _ in staged]
    print_verbose(verbose, f"Finalizing removal from {transaction_dir}")

    journal["phase"] = "finalizing"
    try:
        write_journal_atomic(transaction_dir, journal)
    except (OSError, RuntimeError) as e:
        persisted_phase = None
        try:
            persisted_journal = json.loads(journal_path.read_text(encoding="utf-8"))
            if isinstance(persisted_journal, dict):
                persisted_phase = persisted_journal.get("phase")
        except (OSError, UnicodeDecodeError, json.JSONDecodeError):
            persisted_phase = None

        if persisted_phase == "staging":
            rollback_staged_targets_and_exit(
                staged[-1][1],
                staged[-1][2],
                f"Failed to persist finalizing commit journal at {transaction_dir}: {e}",
            )
        emit_finalizing_error_and_exit(e)

    try:
        purge_staged_targets_before_journal(
            bmad_root,
            transaction_dir,
            [staged_path for _, _, _, staged_path, _, _ in staged],
            journal,
        )
    except (OSError, RuntimeError) as e:
        emit_finalizing_error_and_exit(e)

    return removed, not_found, total_files


def reject_unresolved_paths(named_paths: list[tuple[str, str]]) -> None:
    """Exit with a clear error if any path argument still contains the literal
    ``{project-root}`` token. That token is meaningful only inside config
    values; filesystem path arguments must be resolved by the caller. Failing
    loudly here prevents silently operating on a junk ``{project-root}/`` directory.
    """
    for name, value in named_paths:
        if value and "{project-root}" in value:
            print(
                json.dumps(
                    {
                        "status": "error",
                        "error": (
                            f"Unresolved '{{project-root}}' token in {name} path: {value!r}. "
                            "Resolve '{project-root}' to the actual project root before running "
                            "this script — it is a filesystem path, not a config value."
                        ),
                    },
                    indent=2,
                )
            )
            sys.exit(1)


def main():
    args = parse_args()

    reject_unresolved_paths(
        [("--bmad-dir", args.bmad_dir), ("--skills-dir", args.skills_dir)]
    )

    if args.recover:
        result = recover_transactions(
            args.bmad_dir, purge=args.purge, verbose=args.verbose
        )
        print(json.dumps(result, indent=2))
        return

    if args.purge:
        validation_error("--purge may only be used together with --recover")

    if not args.module_code:
        validation_error("--module-code is required unless --recover is specified")

    module_code = args.module_code

    # Build the list of directories to remove
    dirs_to_remove = [module_code, "core"] + args.also_remove
    # Deduplicate while preserving order
    seen = set()
    unique_dirs = []
    for d in dirs_to_remove:
        if d not in seen:
            seen.add(d)
            unique_dirs.append(d)
    dirs_to_remove = unique_dirs

    bmad_root, cleanup_targets = resolve_cleanup_targets(
        args.bmad_dir, dirs_to_remove
    )

    # Fail closed if a prior cleanup transaction left durable state under _bmad/.
    try:
        leftovers = find_leftover_transactions(bmad_root)
    except (OSError, RuntimeError) as error:
        runtime_error(
            f"Failed to check {bmad_root} for leftover cleanup transactions: {error}",
            phase="startup-check",
            bmad_dir=str(bmad_root),
            byte_complete_recovery=False,
        )
    if leftovers:
        runtime_error(
            "Pending or interrupted legacy cleanup transaction detected; run with --recover before starting a new cleanup",
            phase="startup-check",
            bmad_dir=str(bmad_root),
            leftover_transactions=[str(item) for item in leftovers],
            byte_complete_recovery=False,
        )

    if args.verbose:
        print(f"Directories to remove: {dirs_to_remove}", file=sys.stderr)

    # Batch safety checks must all pass before any directory is removed.
    protect_live_migration_data(cleanup_targets)
    if args.skills_dir and args.verbose:
        print(
            f"Verifying skills installed at {args.skills_dir}",
            file=sys.stderr,
        )
    verified_skills = verify_skills_installed(
        cleanup_targets, args.skills_dir, args.verbose
    )

    if args.skills_dir:
        if args.verbose:
            print("All skill replacements verified", file=sys.stderr)

    # Remove directories
    removed, not_found, total_files = cleanup_directories(
        bmad_root, cleanup_targets, args.verbose
    )

    # Build result
    result = {
        "status": "success",
        "bmad_dir": str(bmad_root),
        "directories_removed": removed,
        "directories_not_found": not_found,
        "files_removed_count": total_files,
    }

    if args.skills_dir:
        result["safety_checks"] = {
            "skills_verified": True,
            "skills_dir": str(Path(args.skills_dir).resolve()),
            "verified_skills": verified_skills,
        }
    else:
        result["safety_checks"] = None

    print(json.dumps(result, indent=2))



if __name__ == "__main__":
    main()
