#!/usr/bin/env python3
"""Run native Projects read-cutover receipts and observe the actual Web selector."""

import argparse
import copy
import hashlib
import json
import os
import queue
import re
import subprocess
import sys
import tempfile
import threading
import time
import xml.etree.ElementTree as ET
from datetime import datetime, timezone
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
REVISION = "story67-read-normalization-2026-11-22-v4"
OPERATIONS = ("list", "open", "conversation-start", "context", "explain", "resolve-conversation", "resolve-attachments")
SCENARIOS = (
    "complete", "partial", "unavailable", "absent-denied", "foreign-tenant", "stale-authority",
    "historical-pending-folderless", "cursor-scope-continuation-expiry", "descriptive-audit",
    "conversation-binding", "no-domain-writes",
)
MATRIX_CHECKS = ("canonicalOutput", "independentKeys", "exactPositions", "cursorScope", "isolation",
                 "supportedOnlyAssertions", "noDomainWrites", "transportCorrelation", "causeSourceProof", "missingTargetProof", "auditFailureDenied")
SECURITY_CHECKS = ("currentAuthority", "safeMetadata", "safeDenial", "noDomainWrites")
SETUP_SUCCESS = ("complete", "partial", "cursor-scope-continuation-expiry", "descriptive-audit", "no-domain-writes")
FIXTURE = "Hexalith.Projects.Server.Tests.Queries.SupportedProjectGatewayHttpTests"
HOST = "Hexalith.Projects.Server.Tests.Queries.ReadCutoverTests.EveryDeclaredSupportedQueryHasTheSameTypedResultInTheHost"
CLIENT = (
    "Hexalith.Projects.Client.Tests.ClientGenerationTests.FingerprintVerifiesCurrentForCheckedInArtifacts",
    "Hexalith.Projects.Client.Tests.ReadClientCompatibilityTests.AdditiveMetadataMethodsHaveDefaultBodiesForExistingClientImplementers",
    "Hexalith.Projects.Client.Tests.ReadClientCompatibilityTests.ExistingConstructorsAndDeconstructorsRemainCallable",
)
HISTORY = "Hexalith.Projects.Tests.SchemaEvolution.ReadCutoverHistoryTests.HistoricalPendingEventAndOpaqueIdentityRemainReadable"
ULID = "Hexalith.Projects.Contracts.Tests.Identifiers.ProjectIdTests.ConstructorAcceptsValidUlidShapedValue"
ASSEMBLIES = ("Hexalith.Projects.UI", "Hexalith.Projects.Client", "Hexalith.Projects.Contracts",
              "Hexalith.EventStore.Client", "Hexalith.EventStore.Contracts")
ENTRY_ASSEMBLIES = {
    "web": "Hexalith.Projects.UI", "server": "Hexalith.Projects.Server.Tests",
    "client": "Hexalith.Projects.Client.Tests", "projects": "Hexalith.Projects.Tests",
    "contracts": "Hexalith.Projects.Contracts.Tests",
}
REQUIRED_PROJECT_REFERENCES = {
    "Hexalith.Projects.UI": ("Hexalith.Projects.Client", "Hexalith.Projects.Contracts", "Hexalith.EventStore.Client"),
    "Hexalith.Projects.Server.Tests": ("Hexalith.Projects.Server", "Hexalith.Projects.Client", "Hexalith.EventStore.Gateway", "Hexalith.EventStore.Testing"),
    "Hexalith.Projects.Client.Tests": ("Hexalith.Projects.Client", "Hexalith.Projects"),
    "Hexalith.Projects.Tests": ("Hexalith.Projects",),
    "Hexalith.Projects.Contracts.Tests": ("Hexalith.Projects.Contracts",),
    "Hexalith.Projects.Server": ("Hexalith.Projects.Contracts", "Hexalith.EventStore.Client", "Hexalith.EventStore.Contracts", "Hexalith.EventStore.DomainService"),
    "Hexalith.Projects.Client": ("Hexalith.Projects.Contracts", "Hexalith.EventStore.Client"),
    "Hexalith.Projects": ("Hexalith.Projects.Contracts",),
    "Hexalith.Projects.Contracts": ("Hexalith.EventStore.Contracts",),
    "Hexalith.EventStore.Client": ("Hexalith.EventStore.Contracts",),
}
DW48 = "DW-48 requires EventStore scoped first-owner publication at an exact ordinary checkpoint, qualification, activation, and signed selected-receipt readback."


class Refusal(Exception):
    """An incomplete or inconsistent qualification invocation."""


def require(condition, reason):
    if not condition:
        raise Refusal(reason)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def file_digest(path):
    return digest(path.read_bytes())


def now():
    return datetime.now(timezone.utc).isoformat()


def write_json(path, value):
    with path.open("x", encoding="utf-8") as output:
        output.write(json.dumps(value, indent=2, sort_keys=True) + "\n")


def unique_fields(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "duplicate JSON property")
        result[key] = value
    return result


def read_json(path):
    return json.loads(path.read_bytes(), object_pairs_hook=unique_fields)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, text=True).rstrip("\n")


def project_coordinate(value):
    path = Path(value).resolve()
    return path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else f"<external>/{path.name}"


def expected_project_path(name):
    if name.startswith("Hexalith.EventStore."):
        location = Path("references/Hexalith.EventStore/src")
    else:
        location = Path("tests" if name.endswith(".Tests") else "src")
    return (location / name / (name + ".csproj")).as_posix()


def restore_graph(assets_root):
    graph = {}
    if assets_root is None:
        return graph
    for path in sorted(assets_root.rglob("project.assets.json")):
        contents = path.read_bytes()
        restore = json.loads(contents)["project"]["restore"]
        name = path.relative_to(assets_root).as_posix()
        frameworks = {
            framework: sorted(project_coordinate(reference["projectPath"]) for reference in details.get("projectReferences", {}).values())
            for framework, details in restore["frameworks"].items()
        }
        graph[name] = {"sha256": digest(contents), "project": project_coordinate(restore["projectPath"]), "projectReferences": frameworks}
    require(graph, "the evaluated restore graph is empty")
    return graph


def coordinates(web, assets_root):
    contract_source = ROOT / "src/Hexalith.Projects.Client/Generated/HexalithProjectsIdempotencyHelpers.g.cs"
    contract_match = re.search(r'ContractSpineSha256 = "([0-9a-f]{64})"', contract_source.read_text(encoding="utf-8"))
    require(contract_match is not None, "generated contract spine digest is unavailable")
    pins = {}
    for line in git("submodule", "status").splitlines():
        revision, path, *_ = line[1:].split()
        pins[path] = {"revision": revision, "atGitlink": line[0] == " "}
    return {
        "sourceRevision": git("rev-parse", "HEAD"),
        "contractHash": contract_match[1],
        "dependencyFingerprints": {name: file_digest(web.with_name(name + ".dll")) for name in ASSEMBLIES},
        "gitlinks": pins,
        "restoreGraph": restore_graph(assets_root),
        "dotnetSdk": subprocess.check_output(["dotnet", "--version"], cwd=ROOT, text=True).strip(),
    }


def native_names(method, matrix=False):
    if matrix:
        return {
            (operation, scenario): rf'{FIXTURE}.{method}(operation: \"{operation}\", scenario: \"{scenario}\")'
            for operation in OPERATIONS for scenario in SCENARIOS
        }
    return {(operation,): rf'{FIXTURE}.{method}(operation: \"{operation}\")' for operation in OPERATIONS}


def inspect_xml(contents, expected):
    require(len(contents) <= 16_777_216 and b"<!DOCTYPE" not in contents, "invalid native XML size or DTD")
    root = ET.fromstring(contents)
    assemblies = root.findall("assembly")
    require(root.tag == "assemblies" and len(assemblies) == 1, "expected one native xUnit assembly")
    assembly = assemblies[0]
    tests = assembly.findall(".//test")
    names = {test.get("name") for test in tests}
    counts = {key: assembly.get(key) for key in ("total", "passed", "failed", "skipped", "not-run", "errors")}
    require(len(tests) == len(names) and names == expected, "native test names differ from the requested cases")
    passing = all(test.get("result") == "Pass" for test in tests) and counts == {
        "total": str(len(expected)), "passed": str(len(expected)), "failed": "0", "skipped": "0", "not-run": "0", "errors": "0",
    }
    return passing, counts, {test.get("name"): test.get("result") for test in tests}



def safe_native_xml(contents, assembly_name):
    root = ET.fromstring(contents)
    for attribute in ("computer", "user"):
        root.attrib.pop(attribute, None)
    for assembly in root.findall("assembly"):
        assembly.set("name", assembly_name)
        assembly.attrib.pop("config-file", None)
        for test in assembly.findall(".//test"):
            test.attrib.pop("source-file", None)
            for output in test.findall("output"):
                test.remove(output)
    return ET.tostring(root, encoding="utf-8", xml_declaration=True)


def native_lane(output, scratch, name, assembly, filters, expected, environment, timeout):
    target = scratch / f"{name}.xml"
    command = ["dotnet", str(assembly), *[value for selector in filters for value in ("-method", selector)], "-xml", str(target)]
    result = {"startedAt": now(), "assembly": assembly.name, "assemblySha256": file_digest(assembly), "filters": list(filters)}
    try:
        process = subprocess.run(command, cwd=assembly.parent, env=environment, timeout=timeout,
                                 stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, check=False)
        result["exitCode"] = process.returncode
        require(target.is_file(), "native xUnit did not emit XML")
        contents = target.read_bytes()
        result["nativeXmlSha256"] = digest(contents)
        passed, result["counts"], result["nativeOutcomes"] = inspect_xml(contents, expected)
        require(passed and process.returncode == 0, "native xUnit reported failed, skipped or unexecuted tests")
        receipt = safe_native_xml(contents, assembly.name)
        require(inspect_xml(receipt, expected) == (passed, result["counts"], result["nativeOutcomes"]),
                "native receipt sanitization changed case results")
        destination = output / "native" / target.name
        with destination.open("xb") as stream:
            stream.write(receipt)
        result["receipt"] = {"path": destination.relative_to(output).as_posix(), "sha256": digest(receipt)}
    except (Refusal, ET.ParseError, subprocess.TimeoutExpired) as error:
        result["reason"] = "native lane timed out" if isinstance(error, subprocess.TimeoutExpired) else str(error)
    result["finishedAt"] = now()
    return result


def bind_observations(directory, prefix, names, flags, native_receipt, packet_sha=None):
    require(native_receipt is not None, f"{prefix} native lane did not pass")
    expected_paths = {directory / (prefix + "-" + "-".join(keys) + ".json") for keys in names}
    require(set(directory.glob(prefix + "-*.json")) == expected_paths, f"{prefix} observations are incomplete or unexpected")
    claims = []
    for keys, test_name in names.items():
        path = directory / (prefix + "-" + "-".join(keys) + ".json")
        data = read_json(path)
        require(data.get("operation") == keys[0] and (len(keys) == 1 or data.get("scenario") == keys[1])
                and all(data.get(field) is True for field in ("executed", "passed", *flags))
                and (prefix != "comparison" or data.get("skipped") is False), f"{path.stem} failed its observations")
        if prefix == "comparison" and keys[0] == "conversation-start" and keys[1] in SETUP_SUCCESS:
            legacy = data.get("legacyConversationStartHeaders") or {}
            signed = data.get("signedConversationStartProof") or {}
            require(legacy.get("freshness") == "Stale" and signed.get("freshness") == "Fresh"
                    and signed.get("selectedReceiptCurrent") is True
                    and signed.get("projectVersion") == signed.get("expectedAggregateVersion")
                    and str(legacy.get("expectedOriginalGlobalPosition")) == legacy.get("projectionWatermark"), DW48)
        if packet_sha is not None:
            require(data.get("packetSha256") == packet_sha, "rollback observation names a different packet")
        claim = {key: data[key] for key in ("operation", "executed", "passed", *flags)}
        if prefix == "comparison":
            claim.update(scenario=data["scenario"], skipped=data["skipped"])
        claim.update(nativeTestName=test_name, nativeXmlHash=native_receipt["sha256"],
                     observationPath="observations/" + path.name, observationSha256=file_digest(path))
        claims.append(claim)
    return claims


def web_start(output, label, web, packet, configured_hash, mode, source, contract, expected, reason):
    packet_hash = file_digest(packet)
    started = now()
    command = ["dotnet", str(web), "--urls", "http://127.0.0.1:0", "--environment", "Production",
               f"--Projects:Reads:Mode={mode}", f"--Projects:Reads:EvidencePath={packet}",
               f"--Projects:Reads:EvidenceHash={configured_hash}", f"--Projects:Reads:SourceRevision={source}",
               f"--Projects:Reads:ContractHash={contract}", "--Logging:LogLevel:Default=Information",
               "--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information"]
    lines = queue.Queue()
    with subprocess.Popen(command, cwd=web.parent, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                          text=True, errors="replace") as process:
        def read_startup():
            for line in process.stdout:
                match = re.search(r"Project read route (Supported|LegacyRollback|Unavailable); refusal reason ([a-z0-9-]+)\.", line)
                if match:
                    lines.put(match.groups())
                elif "Now listening on: http://127.0.0.1:" in line:
                    lines.put("ready")
            lines.put("exited")

        reader = threading.Thread(target=read_startup)
        reader.start()
        try:
            deadline = time.monotonic() + 90
            ready, selections = False, []
            while not ready or not selections:
                remaining = deadline - time.monotonic()
                require(remaining > 0, f"Web startup did not complete for {label}")
                try:
                    event = lines.get(timeout=remaining)
                except queue.Empty as error:
                    raise Refusal(f"Web startup did not complete for {label}") from error
                require(event != "exited", f"Web exited before startup for {label}")
                if event == "ready":
                    ready = True
                else:
                    selections.append(event)
            require(selections == [(expected, reason or "none")], f"Web {label} selected {selections!r}")
            require(file_digest(packet) == packet_hash, f"packet changed during Web startup for {label}")
            write_json(output / f"web-{label}.json", {
                "kind": "actual-web-startup", "startedAt": started, "observedAt": now(),
                "requestedMode": mode, "selectedMode": selections[0][0], "refusalReason": reason,
                "packetSha256": packet_hash, "configuredSha256": configured_hash,
                "webAssemblySha256": file_digest(web), "sourceRevision": source, "contractHash": contract,
            })
        finally:
            if process.poll() is None:
                process.terminate()
            try:
                process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait()
            reader.join()


def controls(output, web, binding, packet=None):
    source, contract = binding["sourceRevision"], binding["contractHash"]
    stale = output / "control-stale.json"
    incomplete = output / "control-incomplete.json"
    incomplete_supported = output / "control-incomplete-supported.json"
    if packet is None:
        write_json(stale, {"normalizationRevision": "story67-read-normalization-2026-11-22-v3", "sourceRevision": source})
        write_json(incomplete, {"normalizationRevision": REVISION, "sourceRevision": source, "legacySecurity": []})
        write_json(incomplete_supported, {"normalizationRevision": REVISION, "sourceRevision": source,
                                          "contractHash": contract, "cases": []})
        web_start(output, "stale", web, stale, file_digest(stale), "Supported", source, contract,
                  "Unavailable", "supported-gate-rejected")
    else:
        candidate = read_json(packet)
        stale_candidate = copy.deepcopy(candidate)
        stale_candidate["sourceRevision"] = "0" * 40
        write_json(stale, stale_candidate)
        write_json(incomplete, {**candidate, "legacySecurity": candidate["legacySecurity"][:-1]})
        write_json(incomplete_supported, {**candidate, "cases": candidate["cases"][:-1]})
        web_start(output, "stale", web, stale, file_digest(stale), "Supported", "0" * 40, contract,
                  "Unavailable", "intrinsic-revision-mismatch")
    web_start(output, "incomplete-supported", web, incomplete_supported, file_digest(incomplete_supported),
              "Supported", source, contract, "Unavailable", "supported-gate-rejected")
    web_start(output, "incomplete", web, incomplete, file_digest(incomplete), "LegacyRollback", source, contract,
              "Unavailable", "legacy-security-rejected")
    web_start(output, "mismatched", web, packet or stale, "0" * 64, "Supported", source, contract,
              "Unavailable", "evidence-hash-mismatch")


def require_clean(binding):
    require(binding["sourceRevision"] == git("rev-parse", "refs/remotes/origin/main"),
            "qualification HEAD must match freshly fetched origin/main")
    require(not git("status", "--porcelain", "--untracked-files=normal", "--ignore-submodules=none")
            and all(pin["atGitlink"] for pin in binding["gitlinks"].values()),
            "qualification requires a clean source candidate and the exact checked-in dependency pins")


def bind_candidate_build(args, binding):
    assets = args.assets_root
    require(assets is not None and assets.name == "obj", "qualification requires the standard Debug artifacts obj directory")
    bin_root = assets.parent / "bin"
    test_hashes = {}
    for key, name in ENTRY_ASSEMBLIES.items():
        path = getattr(args, key)
        require(path == bin_root / name / "debug" / (name + ".dll"),
                f"{name} must come from the same standard Debug artifact tree as the restore graph")
        if key == "web":
            continue
        test_hashes[name] = file_digest(path)
        for shared, expected_hash in binding["dependencyFingerprints"].items():
            if shared == ENTRY_ASSEMBLIES["web"]:
                continue
            dependency = path.with_name(shared + ".dll")
            required = key in {"server", "client"} or shared in {"Hexalith.Projects.Contracts", "Hexalith.EventStore.Contracts"}
            if required or dependency.exists():
                require(dependency.is_file() and file_digest(dependency) == expected_hash,
                        f"{name} runtime {shared} differs from Web")

    projects = set(REQUIRED_PROJECT_REFERENCES)
    projects.update(reference for references in REQUIRED_PROJECT_REFERENCES.values() for reference in references)
    for name in sorted(projects):
        asset_path = f"{name}/project.assets.json"
        record = binding["restoreGraph"].get(asset_path)
        expected = expected_project_path(name)
        require(record is not None and (assets / asset_path).resolve() == assets / asset_path
                and record["project"] == expected and (ROOT / expected).is_file(),
                f"{name} requires its restore assets from the exact checkout project")
        expected_references = REQUIRED_PROJECT_REFERENCES.get(name, ())
        if expected_references:
            framework = record["projectReferences"].get("net11.0", [])
            require(all(expected_project_path(reference) in framework for reference in expected_references),
                    f"{name} restore is missing a required source ProjectReference")
    return test_hashes


def history_names():
    return {rf'{HISTORY}(projectId: \"{identity}\")' for identity in ("opaque-historical-project", "01HZ9K8YQ3W6V2N4R7T5P0X1AB")}


def assemble(output, binding, runs, matrix, security):
    by_lane = {lane: result.get("receipt") for lane, result in runs.items()}
    require(all(by_lane.values()), "every native lane must pass before packet assembly")
    require(len({receipt["sha256"] for receipt in by_lane.values()}) == len(by_lane), "duplicate native receipt digest")
    for receipt in by_lane.values():
        require(file_digest(output / receipt["path"]) == receipt["sha256"], "native receipt changed during the run")
    observations = output / "observations"
    return {
        "normalizationRevision": REVISION,
        **{key: binding[key] for key in ("sourceRevision", "contractHash", "dependencyFingerprints")},
        "execution": {"coordinatesSha256": file_digest(output / "coordinates.json"), "nativeRuns": runs},
        "contractParity": True,
        "contractParityProof": {
            "nativeXmlHash": by_lane["client-contract"]["sha256"], "nativeTests": list(CLIENT),
            "hostNativeXmlHash": by_lane["typed-host"]["sha256"], "hostNativeTest": HOST,
        },
        "identityCompatibility": True,
        "identityCompatibilityProof": {
            "nativeXmlHash": by_lane["historical-identity"]["sha256"], "nativeTests": sorted(history_names()),
            "currentUlidNativeXmlHash": by_lane["current-ulid"]["sha256"], "currentUlidNativeTest": ULID,
        },
        "cases": bind_observations(observations, "comparison", matrix, MATRIX_CHECKS, by_lane["comparison"]),
        "legacySecurity": bind_observations(observations, "legacy-security", security, SECURITY_CHECKS, by_lane["legacy-security"]),
        "nativeReceipts": list(by_lane.values()),
    }


def run_evidence(args, output, scratch, environment):
    # Each guarded row needs a separate sidecar, writer marker and backup. Keep one
    # native theory invocation for the complete matrix and its XML receipt.
    environment = dict(environment, DW48_MATRIX_ROOT=str(ROOT))
    matrix = native_names("CutoverComparison", matrix=True)
    security = native_names("CutoverLegacySecurity")
    lanes = (
        ("comparison", args.server, (f"{FIXTURE}.CutoverComparison",), set(matrix.values())),
        ("legacy-security", args.server, (f"{FIXTURE}.CutoverLegacySecurity",), set(security.values())),
        ("typed-host", args.server, (HOST,), {HOST}),
        ("client-contract", args.client, CLIENT, set(CLIENT)),
        ("historical-identity", args.projects, (HISTORY,), history_names()),
        ("current-ulid", args.contracts, (ULID,), {ULID}),
    )
    runs = {}
    for name, assembly, filters, expected in lanes:
        result = native_lane(output, scratch, name, assembly, filters, expected, environment, args.timeout)
        runs[name] = result
        count = result.get("counts", {})
        print(f"{name} {count.get('passed', 0)}/{count.get('total', 0)} passed" if "receipt" in result
              else f"{name} {result['reason']} ({count.get('passed', 0)}/{count.get('total', 0)} passed)", flush=True)
    write_json(output / "native-execution.json", runs)
    blocked = [path.stem for path in sorted((output / "observations").glob("comparison-*.json"))
               if read_json(path).get("dependency") == DW48]
    if blocked:
        print(f"{DW48} Affected rows: {', '.join(blocked)}", flush=True)
    return runs, matrix, security


def require_owned_dapr(environment):
    require(environment.get("STORY61_DAPR_HTTP_ENDPOINT") and environment.get("STORY61_DAPR_GRPC_ENDPOINT"),
            "native execution requires owned Dapr HTTP and gRPC endpoints with both state stores")


def run_rollback(args, output, scratch, environment):
    require(args.packet is not None and args.web_observation is not None, "rollback requires --packet and --web-observation")
    packet = args.packet
    packet_hash = file_digest(packet)
    packet_contents = read_json(packet)
    observation_digest = file_digest(args.web_observation)
    observation = read_json(args.web_observation)
    require(observation.get("kind") == "actual-web-startup" and observation.get("requestedMode") == "LegacyRollback"
            and observation.get("selectedMode") == "LegacyRollback" and observation.get("refusalReason", False) is None
            and observation.get("packetSha256") == observation.get("configuredSha256") == packet_hash
            and observation.get("sourceRevision") == packet_contents.get("sourceRevision")
            and observation.get("contractHash") == packet_contents.get("contractHash")
            and observation.get("webAssemblySha256") == packet_contents.get("dependencyFingerprints", {}).get("Hexalith.Projects.UI"),
            "Web observation does not select explicit LegacyRollback for this packet")
    require(file_digest(args.server) == packet_contents.get("execution", {}).get("nativeRuns", {}).get("legacy-security", {}).get("assemblySha256"),
            "rollback requires the candidate Server test assembly bound to the packet")
    require_owned_dapr(environment)
    environment.update(PROJECTS_CUTOVER_PACKET=str(packet), PROJECTS_CUTOVER_WEB_OBSERVATION=str(args.web_observation))
    names = native_names("CutoverRetainedRollbackDrill")
    result = native_lane(output, scratch, "rollback-drill", args.server, (f"{FIXTURE}.CutoverRetainedRollbackDrill",),
                         set(names.values()), environment, args.timeout)
    write_json(output / "native-execution.json", result)
    require(file_digest(packet) == packet_hash and file_digest(args.web_observation) == observation_digest,
            "packet or Web observation changed during rollback drill")
    reads = bind_observations(output / "observations", "rollback-drill", names, SECURITY_CHECKS, result.get("receipt"), packet_hash)
    write_json(output / "rollback-drill.json", {"packetSha256": packet_hash, "webObservationSha256": observation_digest,
                                                "nativeReceipt": result["receipt"], "reads": reads})


def absolute_path(value):
    return Path(value).resolve()


def arguments():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=("verify", "qualify", "controls", "rollback"))
    parser.add_argument("--output", type=absolute_path, required=True, help="New directory for evidence and measurements")
    parser.add_argument("--timeout", type=int, default=900, help="Timeout per native test lane in seconds")
    for key, name, test in (
        ("web", "Hexalith.Projects.UI", False), ("server", "Hexalith.Projects.Server.Tests", True),
        ("client", "Hexalith.Projects.Client.Tests", True), ("projects", "Hexalith.Projects.Tests", True),
        ("contracts", "Hexalith.Projects.Contracts.Tests", True),
    ):
        location = ROOT / ("tests" if test else "src") / name / "bin/Debug/net11.0" / (name + ".dll")
        parser.add_argument(f"--{key}", type=absolute_path, default=location, help=f"Path to source-mode {name}.dll")
    parser.add_argument("--assets-root", type=absolute_path, help="Build obj directory containing the evaluated project.assets.json files")
    parser.add_argument("--packet", type=absolute_path, help="Packet input for the separate rollback drill")
    parser.add_argument("--web-observation", type=absolute_path, help="Explicit LegacyRollback startup observation")
    return parser.parse_args()


def main():
    args = arguments()
    output = args.output
    require(args.timeout > 0, "native lane timeout must be positive")
    binding = coordinates(args.web, args.assets_root) if args.mode != "rollback" else None
    if args.mode == "qualify":
        require(not output.is_relative_to(ROOT), "qualification observations require an output directory outside the source checkout")
        require_clean(binding)
        binding["testAssemblyFingerprints"] = bind_candidate_build(args, binding)
    output.mkdir(parents=True, exist_ok=False)
    (output / "observations").mkdir()
    (output / "native").mkdir()
    if args.mode == "controls":
        controls(output, args.web, binding)
        return
    environment = dict(os.environ, PROJECTS_CUTOVER_OBSERVATIONS=str(output / "observations"))
    with tempfile.TemporaryDirectory(prefix="projects-read-cutover-") as temporary:
        scratch = Path(temporary)
        if args.mode == "rollback":
            run_rollback(args, output, scratch, environment)
            return
        require_owned_dapr(environment)
        write_json(output / "coordinates.json", binding)
        runs, matrix, security = run_evidence(args, output, scratch, environment)
        if args.mode == "verify":
            controls(output, args.web, binding)
            require(all("receipt" in run for run in runs.values()), "native verification remains incomplete")
            return
        require_clean(binding)
        final_binding = coordinates(args.web, args.assets_root)
        final_binding["testAssemblyFingerprints"] = bind_candidate_build(args, final_binding)
        require(final_binding == binding, "runtime binding changed during qualification")
        require(all(lane["assemblySha256"] == binding["testAssemblyFingerprints"][Path(lane["assembly"]).stem]
                    for lane in runs.values()), "native test assembly changed during qualification")
        packet = output / "packet-under-test.json"
        write_json(packet, assemble(output, binding, runs, matrix, security))
        try:
            packet_hash = file_digest(packet)
            for mode in ("Supported", "LegacyRollback"):
                web_start(output, mode, args.web, packet, packet_hash, mode, binding["sourceRevision"], binding["contractHash"], mode, None)
            controls(output, args.web, binding, packet)
            require(file_digest(packet) == packet_hash, "packet changed during qualification")
            packet.rename(output / "read-cutover-v4.json")
        finally:
            packet.unlink(missing_ok=True)


if __name__ == "__main__":
    try:
        main()
    except (Refusal, ValueError, OSError, subprocess.SubprocessError) as error:
        print(f"Read cutover refused: {error}", file=sys.stderr)
        sys.exit(1)
