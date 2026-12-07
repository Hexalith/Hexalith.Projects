"""Install exact current G6 tools from the pinned producer's verified archive identities."""
from __future__ import annotations

import hashlib
import io
import json
from pathlib import Path
import re
import subprocess
import tarfile
import urllib.request


VERSION = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+")
SHA256 = re.compile(r"[0-9a-f]{64}")
CURRENT_DAPR_PAIRS = {("1.19.1", "1.19.1"), ("1.19.1", "1.19.2")}


def install_current_tools(scratch: Path, policy: dict, builds: Path, environment: dict[str, str]) -> None:
    """Verify selected archives before writing only their sole regular executable."""
    pins = policy["tuple"]
    if (pins["daprCli"], pins["daprRuntime"]) not in CURRENT_DAPR_PAIRS:
        raise RuntimeError("Current G-6 installer has no pinned archive route for the selected Dapr pair")
    identity = json.loads((builds / "Props/dapr-toolchain-sha256.json").read_text(encoding="utf-8"))
    if identity.get("schema") != "hexalith.builds.dapr-toolchain-sha256.v1":
        raise RuntimeError("Unsupported producer Dapr archive identity schema")
    tools = scratch / "tools"
    runtime = scratch / "runtime"
    for kind, repository, binary, field, destination in (
        ("cli", "dapr/cli", "dapr", "daprCli", tools),
        ("runtime", "dapr/dapr", "daprd", "daprRuntime", runtime),
    ):
        version = pins[field]
        if not VERSION.fullmatch(version):
            raise RuntimeError("Current G6 Dapr version must be exact and stable")
        name = binary + "_linux_amd64.tar.gz"
        expected = identity.get(kind, {}).get(version, {}).get(name)
        if not isinstance(expected, str) or not SHA256.fullmatch(expected):
            raise RuntimeError("Pinned producer has no exact archive identity for " + name)
        url = f"https://github.com/{repository}/releases/download/v{version}/{name}"
        with urllib.request.urlopen(url, timeout=60) as response:
            data = response.read(100 * 1024 * 1024 + 1)
        if len(data) > 100 * 1024 * 1024 or hashlib.sha256(data).hexdigest() != expected:
            raise RuntimeError("Official Dapr archive identity mismatch for " + name)
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
            files = [member for member in archive.getmembers() if Path(member.name).name == binary]
            if len(files) != 1 or not files[0].isfile() or files[0].size > 256 * 1024 * 1024:
                raise RuntimeError("Official Dapr archive must contain exactly one regular " + binary)
            executable = archive.extractfile(files[0])
            if executable is None:
                raise RuntimeError("Official Dapr archive executable is unavailable")
            content = executable.read()
        destination.mkdir(parents=True, exist_ok=True)
        target = destination / binary
        if target.exists():
            raise RuntimeError("Refusing to overwrite an existing isolated tool: " + binary)
        target.write_bytes(content)
        target.chmod(0o755)
    observed_runtime = subprocess.run([str(runtime / "daprd"), "--version"], check=True,
                                      capture_output=True, text=True, env=environment, timeout=30).stdout.strip()
    observed_cli = subprocess.run([str(tools / "dapr"), "--version"], check=True,
                                  capture_output=True, text=True, env=environment, timeout=30).stdout
    if observed_runtime != pins["daprRuntime"] or not re.search(
            r"(?m)^CLI version:\s*" + re.escape(pins["daprCli"]) + r"\s*$", observed_cli):
        raise RuntimeError("Installed current G6 executables do not report the exact selected versions")
    subprocess.run(["dotnet", "tool", "install", "Aspire.Cli", "--tool-path", str(tools),
                    "--version", pins["aspireCli"]], check=True, env=environment)


# This is an archive-only authority. Never import or execute the producer's tools.
ARCHIVE_ORIGIN = "https://github.com/Hexalith/Hexalith.Builds.git"
ARCHIVE_COMMIT = "66bafeb09d3c2871118887e5e2fae842335201c2"
ARCHIVE_PATH = "Props/dapr-toolchain-sha256.json"
ARCHIVE_SHA256 = "ad8f86ad6530b2eac937d14dba0764a9a31d06d2b4dad91054466b753b696095"
ARCHIVE_PLATFORM = "linux/amd64"
DAPR_RUNTIME_ROOT = "runtime"
DAPRD_INSTALL_DIR = "runtime/.dapr/bin"
SUCCESSOR_PAIR = ("1.19.1", "1.19.3")
SUCCESSOR_BINARIES = {
    "dapr": ("cli", "dapr/cli", SUCCESSOR_PAIR[0], "tools"),
    "daprd": ("runtime", "dapr/dapr", SUCCESSOR_PAIR[1], DAPRD_INSTALL_DIR),
    "placement": ("runtime", "dapr/dapr", SUCCESSOR_PAIR[1], "runtime"),
    "scheduler": ("runtime", "dapr/dapr", SUCCESSOR_PAIR[1], "runtime"),
}
ARCHIVE_AUTHORITY = {"origin": ARCHIVE_ORIGIN, "commit": ARCHIVE_COMMIT, "path": ARCHIVE_PATH,
                     "sha256": ARCHIVE_SHA256, "platform": ARCHIVE_PLATFORM}
MAX_ARCHIVE_BYTES = 100 * 1024 * 1024
MAX_EXECUTABLE_BYTES = 256 * 1024 * 1024


def acquire_successor_manifest(scratch: Path) -> tuple[bytes, str]:
    """Fetch only the locked commit in a private partial object store, with no checkout."""
    import os

    store = scratch / "archive-git"
    store.mkdir(mode=0o700)
    env = {key: value for key, value in os.environ.items() if not key.startswith("GIT_")}
    env.update(GIT_CONFIG_NOSYSTEM="1", GIT_CONFIG_GLOBAL=os.devnull, GIT_NO_REPLACE_OBJECTS="1",
               GIT_TERMINAL_PROMPT="0", GIT_ALLOW_PROTOCOL="https")

    def git(*args: str) -> bytes:
        try:
            return subprocess.run(
                ["git", "-c", "submodule.recurse=false", "-c", "http.followRedirects=false",
                 "-C", str(store), *args], env=env, stdin=subprocess.DEVNULL,
                capture_output=True, check=True, timeout=180,
            ).stdout
        except (OSError, subprocess.SubprocessError) as error:
            raise RuntimeError("Could not read the locked Builds archive Git object") from error

    git("init", "--bare", "--template=")
    git("config", "remote.origin.url", ARCHIVE_ORIGIN)
    git("config", "remote.origin.promisor", "true")
    git("config", "remote.origin.partialclonefilter", "tree:0")
    git("fetch", "--no-recurse-submodules", "--no-tags", "--depth=1", "--filter=tree:0",
        "--no-write-fetch-head", "--refmap=", "--no-auto-maintenance", "origin", ARCHIVE_COMMIT)
    if git("cat-file", "-t", ARCHIVE_COMMIT) != b"commit\n":
        raise RuntimeError("Locked Builds archive producer is not a commit")
    entry = git("ls-tree", "-z", ARCHIVE_COMMIT, "--", ARCHIVE_PATH)
    match = re.fullmatch(rb"100(?:644|755) blob ([0-9a-f]{40})\t" + re.escape(ARCHIVE_PATH.encode()) + rb"\0", entry)
    if match is None:
        raise RuntimeError("Locked Builds archive manifest is not a regular Git blob")
    blob = match[1].decode("ascii")
    raw = git("cat-file", "blob", blob)
    if hashlib.sha256(raw).hexdigest() != ARCHIVE_SHA256:
        raise RuntimeError("Locked Builds archive blob SHA-256 mismatch")
    return raw, blob


def successor_archive_identities(raw: bytes, selection: dict) -> dict:
    """Compare every selected archive identity before fetching any release asset."""
    if selection.get("authority") != ARCHIVE_AUTHORITY:
        raise RuntimeError("Unsupported successor archive authority")
    if hashlib.sha256(raw).hexdigest() != ARCHIVE_SHA256:
        raise RuntimeError("Locked Builds archive blob SHA-256 mismatch")
    manifest = json.loads(raw)
    if manifest.get("schema") != "hexalith.builds.dapr-toolchain-sha256.v1":
        raise RuntimeError("Unsupported producer Dapr archive identity schema")
    archives = selection.get("binaries")
    if not isinstance(archives, dict) or set(archives) != set(SUCCESSOR_BINARIES):
        raise RuntimeError("Successor requires exactly CLI, daprd, Placement and Scheduler")
    for binary, (kind, _, version, _) in SUCCESSOR_BINARIES.items():
        name = f"{binary}_linux_amd64.tar.gz"
        item = archives[binary]
        if (not isinstance(item, dict) or set(item) != {"archive", "archiveSha256", "executableSha256"}
                or item["archive"] != name or not isinstance(item["archiveSha256"], str)
                or not SHA256.fullmatch(item["archiveSha256"])
                or item["archiveSha256"] != manifest.get(kind, {}).get(version, {}).get(name)
                or not isinstance(item["executableSha256"], str) or not SHA256.fullmatch(item["executableSha256"])):
            raise RuntimeError("Successor archive identity differs from locked Builds blob: " + name)
    return archives


def verify_successor_executable(path: Path, expected: str) -> None:
    if path.is_symlink() or not path.is_file() or path.stat().st_mode & 0o777 != 0o555:
        raise RuntimeError("Verified successor executable is not isolated: " + path.name)
    with path.open("rb") as stream:
        if hashlib.file_digest(stream, "sha256").hexdigest() != expected:
            raise RuntimeError("Verified successor executable changed: " + path.name)


def install_successor_tools(scratch: Path, policy: dict, environment: dict[str, str],
                            raw_manifest: bytes, selected_archives: dict) -> None:
    """Install verified Linux amd64 executable bytes without extracting archive paths."""
    import os
    import platform

    pins = policy["tuple"]
    if (pins.get("daprCli"), pins.get("daprRuntime")) != SUCCESSOR_PAIR:
        raise RuntimeError("Unsupported governed Dapr toolchain pair")
    if platform.system() != "Linux" or platform.machine() not in {"x86_64", "amd64"}:
        raise RuntimeError("Governed Dapr installation requires linux/amd64")
    archives = successor_archive_identities(raw_manifest, selected_archives)
    if scratch.is_symlink() or scratch.stat().st_mode & 0o777 != 0o700:
        raise RuntimeError("Governed Dapr installation requires private scratch")
    # CLI 1.19.1 interprets --runtime-path as the parent of .dapr/bin.
    for name in ("tools", DAPR_RUNTIME_ROOT, f"{DAPR_RUNTIME_ROOT}/.dapr", DAPRD_INSTALL_DIR):
        (scratch / name).mkdir(mode=0o700)
    for binary, (_, repository, version, directory) in SUCCESSOR_BINARIES.items():
        item = archives[binary]
        name = item["archive"]
        url = f"https://github.com/{repository}/releases/download/v{version}/{name}"
        with urllib.request.urlopen(url, timeout=60) as response:
            data = response.read(MAX_ARCHIVE_BYTES + 1)
        if len(data) > MAX_ARCHIVE_BYTES or hashlib.sha256(data).hexdigest() != item["archiveSha256"]:
            raise RuntimeError("Official Dapr archive identity mismatch for " + name)
        with tarfile.open(fileobj=io.BytesIO(data), mode="r:gz") as archive:
            members = [member for member in archive if Path(member.name).name == binary]
            if (len(members) != 1 or members[0].name not in {binary, "./" + binary}
                    or members[0].type not in {tarfile.REGTYPE, tarfile.AREGTYPE}
                    or not 0 < members[0].size <= MAX_EXECUTABLE_BYTES):
                raise RuntimeError("Official Dapr archive must contain exactly one regular " + binary)
            stream = archive.extractfile(members[0])
            if stream is None:
                raise RuntimeError("Official Dapr archive executable is unavailable")
            with stream:
                content = stream.read(MAX_EXECUTABLE_BYTES + 1)
        # ELF64, little endian, x86-64. Refuse scripts or substituted ELF architectures.
        if (len(content) < 64 or content[:6] != b"\x7fELF\x02\x01" or content[18:20] != b"\x3e\x00"
                or hashlib.sha256(content).hexdigest() != item["executableSha256"]):
            raise RuntimeError("Official Dapr executable identity mismatch for " + binary)
        target = scratch / directory / binary
        with os.fdopen(os.open(target, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o555), "wb") as stream:
            stream.write(content)
    for binary, (_, _, _, directory) in SUCCESSOR_BINARIES.items():
        verify_successor_executable(scratch / directory / binary, archives[binary]["executableSha256"])
    runtime = scratch / DAPRD_INSTALL_DIR / "daprd"
    cli = scratch / "tools/dapr"
    for path, version, pattern in ((runtime, SUCCESSOR_PAIR[1], r"{}"),
                                   (cli, SUCCESSOR_PAIR[0], r"(?m)^CLI version:[ \t]*{}[ \t]*$")):
        runtime_path = ["--runtime-path", str(scratch / DAPR_RUNTIME_ROOT)] if path == cli else []
        observed = subprocess.run([str(path), *runtime_path, "--version"], check=True, capture_output=True,
                                  text=True, env=environment, timeout=30).stdout.strip()
        matcher = re.search if path == cli else re.fullmatch
        if not matcher(pattern.format(re.escape(version)), observed) or (path == cli and not re.search(
                r"(?m)^Runtime version:[ \t]*" + re.escape(SUCCESSOR_PAIR[1]) + r"[ \t]*$", observed)):
            raise RuntimeError("Installed successor executable does not report its exact version: " + path.name)
    subprocess.run(["dotnet", "tool", "install", "Aspire.Cli", "--tool-path", str(cli.parent),
                    "--version", pins["aspireCli"]], check=True, env=environment)
