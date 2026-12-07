"""Prove current G6 archive refusal boundaries without executing synthetic tools."""
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import tarfile
import tempfile
import subprocess
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("install_g6_current_tools", ROOT / "tools/qualification/install_g6_current_tools.py")
INSTALL = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(INSTALL)


def archive(binary, symlink=False):
    output = io.BytesIO()
    with tarfile.open(fileobj=output, mode="w:gz") as tar:
        member = tarfile.TarInfo(binary)
        if symlink:
            member.type = tarfile.SYMTYPE
            member.linkname = "/untrusted/target"
            tar.addfile(member)
        else:
            data = ("synthetic " + binary).encode()
            member.size = len(data)
            tar.addfile(member, io.BytesIO(data))
        other = tarfile.TarInfo("../../escape")
        other.size = 1
        tar.addfile(other, io.BytesIO(b"x"))
    return output.getvalue()


class CurrentToolArchiveTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="g6-current-install-controls-")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.builds = self.root / "builds"
        (self.builds / "Props").mkdir(parents=True)
        self.scratch = self.root / "scratch"
        self.scratch.mkdir()
        self.policy = {"tuple": {"daprCli": "1.19.1", "daprRuntime": "1.19.2", "aspireCli": "17.0.0"}}
        self.archives = {"dapr": archive("dapr"), "daprd": archive("daprd")}
        self.identity = {"schema": "hexalith.builds.dapr-toolchain-sha256.v1", "cli": {}, "runtime": {}}
        self.write_identity()

    def write_identity(self):
        for kind, binary in (("cli", "dapr"), ("runtime", "daprd")):
            field = "daprCli" if kind == "cli" else "daprRuntime"
            self.identity[kind][self.policy["tuple"][field]] = {
                binary + "_linux_amd64.tar.gz": hashlib.sha256(self.archives[binary]).hexdigest()
            }
        (self.builds / "Props/dapr-toolchain-sha256.json").write_text(json.dumps(self.identity))

    def run_install(self, runtime_version="1.19.2", cli_version="1.19.1"):
        def download(url, timeout):
            self.assertEqual(60, timeout)
            binary = "daprd" if "/daprd_" in url else "dapr"
            repository = "dapr/dapr" if binary == "daprd" else "dapr/cli"
            field = "daprRuntime" if binary == "daprd" else "daprCli"
            version = self.policy["tuple"][field]
            self.assertEqual(f"https://github.com/{repository}/releases/download/v{version}/{binary}_linux_amd64.tar.gz", url)
            return io.BytesIO(self.archives[binary])
        def execute(args, **kwargs):
            if Path(args[0]).name == "daprd":
                return subprocess.CompletedProcess(args, 0, runtime_version + "\n", "")
            if Path(args[0]).name == "dapr":
                return subprocess.CompletedProcess(args, 0, "CLI version: " + cli_version + "\nRuntime version: n/a\n", "")
            return subprocess.CompletedProcess(args, 0, "", "")
        with patch.object(INSTALL.urllib.request, "urlopen", side_effect=download) as network, \
             patch.object(INSTALL.subprocess, "run", side_effect=execute) as command:
            INSTALL.install_current_tools(self.scratch, self.policy, self.builds, {"PATH": "/controlled-tools"})
        return network, command

    def test_verified_archives_write_only_exact_executables_and_pin_aspire(self):
        network, command = self.run_install()
        self.assertEqual(2, network.call_count)
        for folder, binary in (("tools", "dapr"), ("runtime", "daprd")):
            self.assertEqual(("synthetic " + binary).encode(), (self.scratch / folder / binary).read_bytes())
        self.assertFalse((self.root / "escape").exists())
        self.assertFalse((self.scratch / "escape").exists())
        self.assertEqual(["dotnet", "tool", "install", "Aspire.Cli", "--tool-path", str(self.scratch / "tools"), "--version", "17.0.0"], command.call_args.args[0])
        self.assertTrue(command.call_args.kwargs["check"])
        self.assertEqual({"PATH": "/controlled-tools"}, command.call_args.kwargs["env"])

    def test_actual_runtime_version_drift_is_refused(self):
        with self.assertRaisesRegex(RuntimeError, "exact selected versions"):
            self.run_install(runtime_version="1.19.1")

    def test_successor_downloads_runtime_1192_with_cli_1191(self):
        self.policy["tuple"]["daprRuntime"] = "1.19.2"
        self.write_identity()
        network, _ = self.run_install(runtime_version="1.19.2")
        self.assertEqual(2, network.call_count)
        self.assertEqual(b"synthetic daprd", (self.scratch / "runtime/daprd").read_bytes())

    def test_successor_rejects_runtime_1191_even_when_archive_hash_matches(self):
        self.policy["tuple"]["daprRuntime"] = "1.19.2"
        self.write_identity()
        with self.assertRaisesRegex(RuntimeError, "exact selected versions"):
            self.run_install(runtime_version="1.19.1")

    def test_actual_cli_version_drift_is_refused(self):
        with self.assertRaisesRegex(RuntimeError, "exact selected versions"):
            self.run_install(cli_version="1.19.2")

    def test_changed_archive_refuses_before_any_executable_is_written(self):
        self.archives["dapr"] += b"changed"
        with self.assertRaisesRegex(RuntimeError, "archive identity mismatch"):
            self.run_install()
        self.assertFalse((self.scratch / "tools/dapr").exists())

    def test_missing_identity_refuses_before_network_or_tool_execution(self):
        self.identity["cli"] = {}
        (self.builds / "Props/dapr-toolchain-sha256.json").write_text(json.dumps(self.identity))
        with patch.object(INSTALL.urllib.request, "urlopen") as network, \
             patch.object(INSTALL.subprocess, "run") as command, \
             self.assertRaisesRegex(RuntimeError, "no exact archive identity"):
            INSTALL.install_current_tools(self.scratch, self.policy, self.builds, {})
        network.assert_not_called()
        command.assert_not_called()

    def test_even_checksum_matching_symlink_is_refused(self):
        self.archives["dapr"] = archive("dapr", symlink=True)
        self.write_identity()
        with self.assertRaisesRegex(RuntimeError, "exactly one regular dapr"):
            self.run_install()
        self.assertFalse((self.scratch / "tools/dapr").exists())

    def test_unknown_pair_has_no_unverified_download_fallback(self):
        self.policy["tuple"]["daprRuntime"] = "1.19.3"
        with patch.object(INSTALL.urllib.request, "urlopen") as network, \
             patch.object(INSTALL.subprocess, "run") as command, \
             self.assertRaisesRegex(RuntimeError, "no pinned archive route"):
            INSTALL.install_current_tools(self.scratch, self.policy, self.builds, {})
        network.assert_not_called()
        command.assert_not_called()

    def test_existing_owned_path_is_preserved(self):
        tools = self.scratch / "tools"
        tools.mkdir()
        (tools / "dapr").write_bytes(b"previous owned bytes")
        with self.assertRaisesRegex(RuntimeError, "Refusing to overwrite"):
            self.run_install()
        self.assertEqual(b"previous owned bytes", (tools / "dapr").read_bytes())


class GovernedArchiveTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.scratch = Path(temporary.name)
        self.policy = {"tuple": {"daprCli": "1.19.1", "daprRuntime": "1.19.3", "aspireCli": "17.0.1"}}
        self.assets = {}
        self.executables = {}
        for binary in INSTALL.SUCCESSOR_BINARIES:
            header = bytearray(64)
            header[:6] = b"\x7fELF\x02\x01"
            header[18:20] = b"\x3e\x00"
            self.executables[binary] = bytes(header) + binary.encode()
            stream = io.BytesIO()
            with tarfile.open(fileobj=stream, mode="w:gz") as archive_file:
                for name, content in ((binary, self.executables[binary]), ("../../outside", b"do not extract")):
                    info = tarfile.TarInfo(name)
                    info.size = len(content)
                    archive_file.addfile(info, io.BytesIO(content))
            self.assets[binary] = stream.getvalue()
        self.authority = INSTALL.ARCHIVE_AUTHORITY
        self.selection = {"authority": self.authority, "binaries": {}}
        self.manifest = {"schema": "hexalith.builds.dapr-toolchain-sha256.v1", "cli": {}, "runtime": {}}
        for binary in self.assets:
            self.identity(binary)
        self.versions = {"daprd": "1.19.3", "dapr": "CLI version: 1.19.1\nRuntime version: 1.19.3"}

    def identity(self, binary):
        name = f"{binary}_linux_amd64.tar.gz"
        kind, _, version, _ = INSTALL.SUCCESSOR_BINARIES[binary]
        digest = hashlib.sha256(self.assets[binary]).hexdigest()
        self.manifest[kind].setdefault(version, {})[name] = digest
        self.selection["binaries"][binary] = {"archive": name, "archiveSha256": digest,
            "executableSha256": hashlib.sha256(self.executables[binary]).hexdigest()}

    def download(self, url, timeout):
        self.assertEqual(60, timeout)
        binary = url.rsplit("/", 1)[-1].split("_")[0]
        _, repository, version, _ = INSTALL.SUCCESSOR_BINARIES[binary]
        self.assertEqual(f"https://github.com/{repository}/releases/download/v{version}/{binary}_linux_amd64.tar.gz", url)
        return io.BytesIO(self.assets[binary])

    def execute(self, args, **kwargs):
        name = Path(args[0]).name
        self.assertEqual({"PATH": "/provided"}, kwargs["env"])
        if name == "dapr":
            self.assertEqual(["--runtime-path", str(self.scratch / "runtime"), "--version"], args[1:])
        return subprocess.CompletedProcess(args, 0, self.versions.get(name, ""), "")

    def verify_install(self, message=None, *, alter_raw=False):
        manifest = json.dumps(self.manifest).encode()
        with patch.object(INSTALL, "ARCHIVE_SHA256", hashlib.sha256(manifest).hexdigest()), \
             patch.object(INSTALL.urllib.request, "urlopen", side_effect=self.download) as network, \
             patch.object(INSTALL.subprocess, "run", side_effect=self.execute) as execute:
            if message:
                with self.assertRaisesRegex(RuntimeError, message):
                    INSTALL.install_successor_tools(self.scratch, self.policy, {"PATH": "/provided"},
                                                    manifest + (b" " if alter_raw else b""), self.selection)
            else:
                INSTALL.install_successor_tools(self.scratch, self.policy, {"PATH": "/provided"}, manifest, self.selection)
        return network, execute

    def test_exact_four_verified_archives_and_only_four_regular_executables(self):
        network, execute = self.verify_install()
        self.assertEqual(4, network.call_count)
        self.assertEqual(["daprd", "dapr", "dotnet"], [Path(c.args[0][0]).name for c in execute.call_args_list])
        self.assertEqual({name for name in self.assets}, {path.name for path in self.scratch.rglob("*") if path.is_file()})
        for name, (_, _, _, directory) in INSTALL.SUCCESSOR_BINARIES.items():
            path = self.scratch / directory / name
            self.assertEqual(self.executables[name], path.read_bytes())
            self.assertEqual(0o555, path.stat().st_mode & 0o777)
        daprd = self.scratch / INSTALL.DAPRD_INSTALL_DIR / "daprd"
        daprd.chmod(0o755)
        daprd.write_bytes(b"changed")
        daprd.chmod(0o555)
        with self.assertRaisesRegex(RuntimeError, "executable changed"):
            INSTALL.verify_successor_executable(daprd, self.selection["binaries"]["daprd"]["executableSha256"])

    def test_changed_locked_blob_refused_before_download_or_execution(self):
        network, execute = self.verify_install("blob SHA-256 mismatch", alter_raw=True)
        network.assert_not_called()
        execute.assert_not_called()

    def test_wrong_archive_selection_refused_before_download_or_execution(self):
        self.selection["binaries"]["scheduler"]["archiveSha256"] = "0" * 64
        network, execute = self.verify_install("archive identity differs")
        network.assert_not_called()
        execute.assert_not_called()

    def test_wrong_scheduler_archive_bytes_do_not_execute_earlier_verified_tools(self):
        self.assets["scheduler"] += b"modified archive"
        network, execute = self.verify_install("archive identity mismatch for scheduler")
        self.assertEqual(4, network.call_count)
        execute.assert_not_called()

    def test_wrong_executable_refused_before_any_archive_binary_executes(self):
        self.selection["binaries"]["placement"]["executableSha256"] = "0" * 64
        network, execute = self.verify_install("executable identity mismatch for placement")
        self.assertEqual(3, network.call_count)
        execute.assert_not_called()

    def test_checksum_matching_symlink_refused_before_execution(self):
        self.assets["scheduler"] = archive("scheduler", symlink=True)
        self.identity("scheduler")
        _, execute = self.verify_install("one regular scheduler")
        execute.assert_not_called()

    def test_cli_and_daprd_report_supported_exact_versions(self):
        self.versions["daprd"] = "1.19.2"
        network, execute = self.verify_install("does not report its exact version: daprd")
        self.assertEqual(4, network.call_count)
        self.assertEqual(1, execute.call_count)

    def test_acquisition_is_private_exact_commit_and_regular_blob_only(self):
        raw = json.dumps(self.manifest).encode()
        blob = "a" * 40
        entry = f"100644 blob {blob}\t{INSTALL.ARCHIVE_PATH}\0".encode()
        outputs = [b"", b"", b"", b"", b"", b"commit\n", entry, raw]
        calls = []
        def execute(command, **kwargs):
            calls.append(command)
            self.assertEqual(str(self.scratch / "archive-git"), command[command.index("-C") + 1])
            self.assertEqual("https", kwargs["env"]["GIT_ALLOW_PROTOCOL"])
            self.assertNotIn("GIT_CONFIG_COUNT", kwargs["env"])
            return subprocess.CompletedProcess(command, 0, outputs.pop(0), b"")
        with patch.dict("os.environ", {"GIT_CONFIG_COUNT": "9"}), \
             patch.object(INSTALL, "ARCHIVE_SHA256", hashlib.sha256(raw).hexdigest()), \
             patch.object(INSTALL.subprocess, "run", side_effect=execute):
            self.assertEqual((raw, blob), INSTALL.acquire_successor_manifest(self.scratch))
        self.assertTrue(any("fetch" in cmd and INSTALL.ARCHIVE_COMMIT in cmd and "--filter=tree:0" in cmd for cmd in calls))
        self.assertIn(INSTALL.ARCHIVE_ORIGIN, calls[1])
        self.assertNotIn("checkout", {word for cmd in calls for word in cmd})


if __name__ == "__main__":
    unittest.main()
