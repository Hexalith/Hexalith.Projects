#!/usr/bin/env python3
"""Verify, build, and publish multi-architecture OCI container images for Hexalith.Projects."""

from __future__ import annotations

import argparse
from datetime import datetime, timezone
import inspect
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile


REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
REPOSITORY_SLUG = "Hexalith/Hexalith.Projects"
CONTAINERS: tuple[tuple[str, str], ...] = (
    ("src/Hexalith.Projects.Server/Hexalith.Projects.Server.csproj", "projects"),
    ("src/Hexalith.Projects.Workers/Hexalith.Projects.Workers.csproj", "projects/workers"),
    ("src/Hexalith.Projects.UI/Hexalith.Projects.UI.csproj", "projects/ui"),
)
PLATFORMS: tuple[tuple[str, dict[str, str]], ...] = (
    ("linux-musl-x64", {"os": "linux", "architecture": "amd64"}),
    ("linux-musl-arm64", {"os": "linux", "architecture": "arm64"}),
)
STABLE_VERSION = re.compile(r"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$")
FULL_SHA = re.compile(r"^[0-9a-f]{40}$")
CREATED_FORMAT = "%Y-%m-%dT%H:%M:%SZ"


def resolve_builds_root() -> Path:
    """Locate the approved Hexalith.Builds checkout supplying the OCI helpers."""
    for relative in (".hexalith/builds-execution", "references/Hexalith.Builds"):
        candidate = REPOSITORY_ROOT / relative
        if (candidate / "Github" / "lib" / "oci_archive.py").is_file():
            return candidate
    raise SystemExit("Unable to locate Hexalith.Builds OCI helpers.")


def load_oci_helpers() -> tuple[object, object, Path]:
    """Import oci_archive and oci_publish from the pinned Builds checkout."""
    builds_root = resolve_builds_root()
    lib_dir = str(builds_root / "Github" / "lib")
    if lib_dir not in sys.path:
        sys.path.insert(0, lib_dir)
    import oci_archive  # type: ignore[import-not-found]
    import oci_publish  # type: ignore[import-not-found]

    targets = builds_root / "Github" / "release-build" / "release.targets"
    if not targets.is_file():
        raise SystemExit(f"Missing Builds release targets at {targets}")
    return oci_archive, oci_publish, targets


def require_version(version: str) -> str:
    if not STABLE_VERSION.fullmatch(version):
        raise SystemExit(f"Release version must be stable major.minor.patch, got {version!r}.")
    return version


def resolve_source_sha() -> str:
    sha = os.environ.get("GITHUB_SHA", "").strip()
    if not sha:
        sha = subprocess.check_output(
            ["git", "rev-parse", "HEAD"], cwd=REPOSITORY_ROOT, text=True
        ).strip()
    if not FULL_SHA.fullmatch(sha):
        raise SystemExit(f"Expected full lowercase 40-hex commit SHA, got {sha!r}.")
    return sha


def require_registry_credentials() -> tuple[str, str]:
    username = os.environ.get("HEXALITH_REGISTRY_USERNAME", "")
    password = os.environ.get("HEXALITH_REGISTRY_PASSWORD", "")
    if not username or not password:
        raise SystemExit(
            "HEXALITH_REGISTRY_USERNAME and HEXALITH_REGISTRY_PASSWORD are required."
        )
    return username, password


def output_directory() -> Path:
    configured = os.environ.get("HEXALITH_CONTAINERS_OUTPUT", "").strip()
    return Path(configured) if configured else REPOSITORY_ROOT / "containers"


def safe_archive_filename(repository_name: str) -> str:
    return repository_name.replace("/", "__") + ".tar"


def run_dotnet(arguments: list[str]) -> None:
    env = os.environ.copy()
    env.update(DOTNET_CLI_UI_LANGUAGE="en-US", DOTNET_NOLOGO="1")
    result = subprocess.run(arguments, cwd=REPOSITORY_ROOT, env=env, check=False)
    if result.returncode != 0:
        raise SystemExit(result.returncode)


def verify_command(version: str) -> int:
    require_version(version)
    _, oci_publish, _ = load_oci_helpers()
    username, password = require_registry_credentials()
    for _, name in CONTAINERS:
        registry = oci_publish.Registry(name, username, password)
        if not registry.version_absent(version):
            raise SystemExit(f"Container image {name}:{version} already exists in registry.")
    return 0


def prepare_command(version: str) -> int:
    require_version(version)
    sha = resolve_source_sha()
    created = datetime.now(timezone.utc).strftime(CREATED_FORMAT)
    oci_archive, _, release_targets = load_oci_helpers()
    supports_created = "created" in inspect.signature(oci_archive.combine_archives).parameters

    out_dir = output_directory().resolve()
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)

    commons_root = str(REPOSITORY_ROOT / "references" / "Hexalith.Commons")
    common_flags = [
        "-noAutoResponse",
        "-p:Configuration=Release",
        "-p:UseHexalithProjectReferences=false",
        f"-p:HexalithCommonsRoot={commons_root}",
        f"-p:Version={version}",
        f"-p:PackageVersion={version}",
        f"-p:RepositoryCommit={sha}",
        f"-p:SourceRevisionId={sha}",
        f"-p:RepositoryUrl=https://github.com/{REPOSITORY_SLUG}",
        "-p:RepositoryType=git",
        "-p:PublishRepositoryUrl=true",
        "-p:ContinuousIntegrationBuild=true",
        "-p:GeneratePackageOnBuild=false",
        "-p:IncludeSymbols=false",
        "-p:IncludeSource=false",
        f"-p:CustomAfterMicrosoftCommonTargets={release_targets}",
        f"-p:CustomAfterMicrosoftCommonCrossTargetingTargets={release_targets}",
        f"-p:ContainerImageTag={version}",
        "-p:ContainerImageTags=",
        "-p:AutoGenerateImageTag=false",
        "-p:EnableSdkContainerSupport=true",
        "-p:ContainerImageFormat=OCI",
        "-p:ContainerGenerateLabelsImageSource=false",
        "-p:ContainerGenerateLabelsImageRevision=false",
        "-p:ContainerGenerateLabelsImageVersion=false",
        "-p:ContainerGenerateLabelsImageCreated=false",
        f"-p:ContainerProvenanceCreated={created}",
    ]
    rids_value = ";".join(rid for rid, _ in PLATFORMS)
    entries: list[dict[str, object]] = []

    with tempfile.TemporaryDirectory(prefix="hexalith-projects-containers-") as temporary:
        work = Path(temporary)
        for index, (project_rel, repo_name) in enumerate(CONTAINERS):
            project_path = REPOSITORY_ROOT / project_rel
            if not project_path.is_file():
                raise SystemExit(f"Container project not found: {project_rel}")

            run_dotnet([
                "dotnet", "restore", str(project_path),
                *common_flags,
                f'-p:RuntimeIdentifiers="{rids_value}"',
            ])

            archives: list[tuple[Path, dict[str, str]]] = []
            for rid, platform in PLATFORMS:
                archive_path = work / f"container-{index}-{rid}.tar.gz"
                run_dotnet([
                    "dotnet", "publish", str(project_path),
                    "--no-restore",
                    "-t:PublishContainer",
                    "--runtime", rid,
                    "-p:TargetFramework=net11.0",
                    "-p:ContainerRuntimeIdentifiers=",
                    f"-p:ContainerRuntimeIdentifier={rid}",
                    f"-p:ContainerArchiveOutputPath={archive_path}",
                    *common_flags,
                ])
                archives.append((archive_path, platform))

            destination = out_dir / safe_archive_filename(repo_name)
            combine_kwargs: dict[str, object] = {
                "revision": sha,
                "version": version,
                "repository": REPOSITORY_SLUG,
                "name": repo_name,
            }
            if supports_created:
                combine_kwargs["created"] = created
            oci_archive.combine_archives(archives, destination, **combine_kwargs)

            inspect_kwargs: dict[str, object] = {
                "revision": sha,
                "version": version,
                "repository": REPOSITORY_SLUG,
                "name": repo_name,
                "platforms": [f"{p['os']}/{p['architecture']}" for _, p in PLATFORMS],
            }
            if supports_created:
                inspect_kwargs["created"] = created
            graph = oci_archive.inspect_archive(destination, **inspect_kwargs)
            entries.append({
                "name": repo_name,
                "project": project_rel,
                "archive": destination.name,
                "root": graph["root"],
                "platforms": graph["platforms"],
            })

    manifest = {
        "schemaVersion": 1,
        "repository": REPOSITORY_SLUG,
        "sha": sha,
        "version": version,
        "created": created,
        "containers": entries,
    }
    (out_dir / "containers-manifest.json").write_text(
        json.dumps(manifest, indent=2) + "\n", encoding="utf-8"
    )
    return 0


def publish_command(version: str) -> int:
    require_version(version)
    sha = resolve_source_sha()
    username, password = require_registry_credentials()
    oci_archive, oci_publish, _ = load_oci_helpers()
    supports_created = "created" in inspect.signature(oci_archive.inspect_archive).parameters

    out_dir = output_directory().resolve()
    manifest_path = out_dir / "containers-manifest.json"
    if not manifest_path.is_file():
        raise SystemExit(f"Prepared container manifest not found: {manifest_path}")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if manifest.get("version") != version or manifest.get("sha") != sha:
        raise SystemExit("Prepared container manifest version/SHA does not match release.")

    expected_names = [name for _, name in CONTAINERS]
    actual_entries = manifest.get("containers", [])
    if [entry.get("name") for entry in actual_entries] != expected_names:
        raise SystemExit("Prepared container inventory differs from expected Projects images.")

    for entry in actual_entries:
        name = entry["name"]
        archive = out_dir / entry["archive"]
        inspect_kwargs: dict[str, object] = {
            "revision": sha,
            "version": version,
            "repository": REPOSITORY_SLUG,
            "name": name,
            "platforms": [f"{p['os']}/{p['architecture']}" for _, p in PLATFORMS],
        }
        if supports_created:
            inspect_kwargs["created"] = manifest["created"]
        graph = oci_archive.inspect_archive(archive, **inspect_kwargs)
        oci_publish.publish(archive, name, version, graph, username, password)
        print(f"Published {name}:{version} ({graph['root']})")
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("verify", "prepare", "publish"))
    parser.add_argument("version")
    args = parser.parse_args(argv)
    if args.action == "verify":
        return verify_command(args.version)
    if args.action == "prepare":
        return prepare_command(args.version)
    return publish_command(args.version)


if __name__ == "__main__":
    raise SystemExit(main())
