#!/usr/bin/env python3
"""Own the scheduled ordinary AppHost, retaining only allowlisted phase facts."""
from __future__ import annotations

import json
import os
from pathlib import Path
import re
import secrets
import shutil
import signal
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request

import run_live_project_fixtures as live
import run_supported_project_reads as support

ROOT = support.ROOT
E2E = ROOT / "tests/e2e"
PREFIX = "Projects__DevelopmentRouteCatalog__"
HOST = support.APPHOST.parent / "bin/Release/net11.0/Hexalith.Projects.AppHost.dll"
DRIVER = ROOT / "tests/Hexalith.Projects.PackageFixtures/bin/Release/net11.0/Hexalith.Projects.PackageFixtures.dll"
PACKAGE_HOST = ROOT / "tests/Hexalith.Projects.PackageFixtures.AppHost/bin/Release/net11.0/Hexalith.Projects.PackageFixtures.AppHost.dll"
NATIVE = support.TEST_PROJECT.parent / "bin/Release/net11.0/Hexalith.Projects.Integration.Tests.dll"
PHASES = {
    "smoke": ["specs/live-apphost-startup.spec.ts", "specs/projects-authentication.spec.ts"],
    "full": [],
    "repeat": ["specs/live-fixtures-lifecycle.spec.ts", "--repeat-each", "2", "--retries", "0"],
    "retry": ["specs/live-fixtures-retry.spec.ts", "--repeat-each", "2", "--retries", "1"],
    "actual-owner": [],
}
ENDPOINTS = {
    "BASE_URL": "projects-ui", "EVENTSTORE_API_URL": "eventstore", "API_URL": "projects",
    "KEYCLOAK_URL": "security", "FIXTURE_API_URL": "live-fixtures",
}
APPLICATIONS = (*live.APPS, "projects-ui", "conversations", "folders", "memories", "live-fixtures")
ROLES = ("security", *APPLICATIONS, *(app + "-dapr-cli" for app in live.APPS), *support.MTLS_RESOURCES)


def retain(directory, name, document):
    with (directory / (name + ".json")).open("x", encoding="utf-8") as output:
        json.dump(document, output, indent=2)
        output.write("\n")


def browser_result(path, phase, exit_code, evidence):
    """Reconstruct output from numbers and fixed values, not the reporter's raw file."""
    verdict = {"phase": phase, "status": "incomplete", "collected": 0, "passed": 0, "skipped": 0}
    try:
        result = json.loads(path.read_text(encoding="utf-8"))
        for key in ("collected", "passed", "skipped"):
            if type(result[key]) is not int or result[key] < 0:
                raise ValueError("Invalid browser counters.")
        if result["passed"] > result["collected"] or result["skipped"] > result["collected"]:
            raise ValueError("Browser counters do not match collection.")
        passed = (exit_code == 0 and result["status"] == "passed" and result["collected"] > 0
                  and result["collected"] == result["passed"] and result["skipped"] == 0)
        verdict.update(status="passed" if passed else "failed",
                       **{key: result[key] for key in ("collected", "passed", "skipped")})
        flaky = result.get("flaky", 0)
        if type(flaky) is int and 0 < flaky <= result["passed"]:
            verdict["flaky"] = flaky
        failures = result.get("failures", [])
        if isinstance(failures, list):
            locations = {(item["file"], item["line"]) for item in failures if isinstance(item, dict)
                         and isinstance(item.get("file"), str)
                         and re.fullmatch(r"[a-z0-9-]+\.spec\.ts", item["file"])
                         and (E2E / "specs" / item["file"]).is_file()
                         and type(item.get("line")) is int and 0 < item["line"] <= 100_000}
            if locations:
                verdict["failingSpecs"] = [{"file": name, "line": line} for name, line in sorted(locations)]
    except (OSError, ValueError, TypeError, KeyError):
        pass
    retain(evidence, phase, verdict)
    if verdict["status"] != "passed":
        raise RuntimeError("Browser phase did not prove a nonempty passing result with zero skips.")


def ordinary_browser(phase, evidence, scratch, environment, timeout):
    output = scratch / (phase + "-result.json")
    environment = dict(environment, E2E_RUN_ID=scratch.name + "-" + phase,
                       E2E_BROWSER_RESULT_FILE=str(output), E2E_PACKAGE_OUTPUT=str(scratch / (phase + "-output")),
                       E2E_BROWSER_SESSION_FILE=str(scratch / (phase + "-session.json")),
                       E2E_FIXTURE_RETRY_DIRECTORY=str(scratch / "retry-probes"),
                       E2E_FIXTURE_RETRY_PROBE="1" if phase == "retry" else "0")
    code = None
    try:
        code = support.run_test_process(
            ["node", str(E2E / "node_modules/@playwright/test/cli.js"), "test", "--project", "chromium",
             "--workers", "2", *PHASES[phase]],
            env=environment, timeout=timeout, cleanup=[], cwd=E2E).returncode
    finally:
        browser_result(output, phase, code, evidence)


def actual_owner_browser(evidence, scratch, timeout):
    """Give the fixture driver a graceful signal and its own cleanup bound."""
    output = scratch / "actual-owner-result.json"
    log = scratch / "actual-owner.log"
    proc = None
    environment = {key: value for key, value in os.environ.items()
                   if not key.startswith(live.ENROLLMENT_PREFIX) and key != "SSL_CERT_FILE"}
    environment["E2E_BROWSER_RESULT_FILE"] = str(output)
    try:
        with log.open("wb") as stream:
            proc = subprocess.Popen(
                ["dotnet", str(DRIVER), "--root", str(ROOT), "--actual-owner-browser-only"], cwd=ROOT,
                env=environment, start_new_session=True,
                stdout=stream, stderr=subprocess.STDOUT)
            try:
                proc.wait(timeout=timeout)
            except BaseException:
                proc.terminate()
                try:
                    proc.wait(timeout=240)
                except subprocess.TimeoutExpired:
                    os.killpg(proc.pid, signal.SIGKILL)
                    proc.wait(timeout=10)
                raise
    finally:
        lines = log.read_text(encoding="utf-8", errors="replace").splitlines() if log.exists() else []
        ready = "[package-fixtures] phase-ready=browser" in lines
        activated = "[package-fixtures] phase-activation=browser" in lines
        cleaned = ("[package-fixtures] phase-cleanup-verified=browser" in lines
                   and proc is not None and not support.test_group_members(proc.pid))
        retain(evidence, "actual-owner-lifecycle", {
            "startup": "ready" if ready else "failed" if activated else "not-started",
            "teardown": "verified" if cleaned else "unverified" if proc is not None else "not-needed",
        })
        browser_result(output, "actual-owner", proc.returncode if proc and ready and cleaned else None, evidence)


def stop_ordinary(evidence, session, configuration, isolation, run, ready, attempted):
    outcome = {"startup": "ready" if ready else "failed" if attempted else "not-started", "teardown": "not-needed"}
    try:
        if attempted:
            outcome["teardown"] = "unverified"
            session["apphost"] = session["apphost"] or support.find_owned_apphost(configuration, isolation)
            cleanup = {"cleanup": [], "result": "passed"}
            if session["apphost"] is None:
                if support.exact_apphost_sessions():
                    raise RuntimeError("AppHost session identity is unverified.")
                live.record_unstarted_ordinary_session(session, configuration, isolation, run, cleanup)
                outcome["startup"] = "not-started"
            else:
                live.cleanup_session(session, isolation, run, cleanup)
            outcome.update(
                sessionAbsent=(session["apphost"] is None or support.owned_apphost_gone(session["apphost"])),
                applicationsAbsent=session["applicationsAbsent"],
                sidecarsAbsent=session["ownedSidecarsAbsent"],
                containersAbsent=session["absenceVerified"] if session["apphost"] is None
                    else session.get("remainingContainers") == [],
            )
            if cleanup["result"] != "passed" or not session["absenceVerified"] or not all(
                    outcome[key] for key in ("sessionAbsent", "applicationsAbsent", "sidecarsAbsent", "containersAbsent")):
                raise RuntimeError("The exact AppHost and its resources did not prove absence.")
            outcome["teardown"] = "verified" if session["apphost"] else "no-activation-verified"
    finally:
        retain(evidence, "ordinary-lifecycle", outcome)


def require_ordinary_compatibility_ready(environment, report):
    probes = report["httpReadiness"] = {}
    with urllib.request.urlopen(environment["API_URL"] + "/ready", timeout=10) as response:
        probes["projects"] = response.status
        if response.status != 200:
            raise RuntimeError("Projects did not prove readiness.")
    try:
        with urllib.request.urlopen(environment["EVENTSTORE_API_URL"] + "/ready", timeout=10) as response:
            probes["eventstore"] = response.status
            if response.status != 200:
                raise RuntimeError("EventStore did not prove readiness.")
    except urllib.error.HTTPError as error:
        probes["eventstore"] = error.code
        if error.code != 503:
            raise
        result = json.load(error)["results"]
        statuses = {name: check["status"] for name, check in result.items()}
        failed = {name for name, status in statuses.items() if status == "Unhealthy"}
        # The retained compatibility lane starts EventStore under V1Only and
        # uses its Aspire liveness and functional browser checks. The actual-owner
        # package phase separately proves the authenticated writer cutover.
        if (failed != {"projection-delivery-writer-protocol"} or statuses.get("route-catalog") != "Healthy"
                or result["projection-delivery-writer-protocol"].get("description") != "Projection delivery writer protocol v2 is not active."
                or any(status != "Healthy" and name not in ("projection-delivery-writer-protocol", "dapr-configstore")
                       for name, status in statuses.items())):
            raise
        probes["eventstoreCompatibilityFinding"] = "writer-protocol-v2-not-active"


def seed_browser_tenant(environment, tenant, password, catalog, graph, timeout, report, certificate):
    """Make the isolated browser tenant and initial journal through supported authenticated commands."""
    deadline = time.monotonic() + min(timeout, 180)
    endpoint = environment["EVENTSTORE_API_URL"].rstrip("/")
    report["seedStep"] = "ordinary-human-token"
    token = live.ordinary_human_token(environment["KEYCLOAK_URL"], password, tenant, certificate)
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), live.NoRedirect())

    def request(path, scope, payload=None):
        body = json.dumps(payload).encode() if payload is not None else None
        headers = {"Authorization": "Bearer " + token, "Content-Type": "application/json"}
        if scope.startswith("platform:"):
            headers["X-Hexalith-Scope"] = scope
        elif payload is None:
            # EventStore status uses this header, unlike the retained Projects API.
            headers["X-Hexalith-Tenant"] = scope
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise TimeoutError("The scheduled seed deadline elapsed.")
        return opener.open(urllib.request.Request(endpoint + path, body, headers), timeout=min(remaining, 5))

    def completion(message, scope, correlation):
        while time.monotonic() < deadline:
            try:
                with request("/api/v1/commands/status/" + message, scope) as response:
                    value = json.load(response)
            except urllib.error.HTTPError as error:
                if error.code != 404:
                    raise
            else:
                status = value.get("status")
                if status == "Completed" and value.get("correlationId") == correlation:
                    return
                if status in ("Completed", "Rejected", "TimedOut", "PublishFailed"):
                    raise RuntimeError("The scheduled seed did not reach matching durable completion.")
            time.sleep(.25)
        raise TimeoutError("The scheduled seed did not reach durable completion.")

    def fresh_ulid():
        digits = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"
        value = (int(time.time() * 1000) << 80) | int.from_bytes(secrets.token_bytes(10), "big")
        return "".join(digits[(value >> offset) & 31] for offset in range(125, -1, -5))

    def submit(scope, domain, aggregate, operation, payload):
        message = fresh_ulid()
        report["seedRequest"] = "submit"
        with request("/api/v1/commands", scope, {
            "messageId": message, "tenant": scope, "domain": domain, "aggregateId": aggregate,
            "commandType": operation, "payload": payload, "correlationId": message,
        }) as accepted:
            if accepted.status != 202:
                raise RuntimeError("Scheduled fixture seed was not accepted.")
        report["seedRequest"] = "status"
        completion(message, scope, message)
        report.pop("seedRequest")
        return message

    report["seedStep"] = "tenants-bootstrap-completion"
    receipt = Path(catalog["catalogDirectory"]) / "tenants.bootstrap.json"
    while not receipt.exists() and time.monotonic() < deadline:
        time.sleep(.25)
    binding = json.loads(receipt.read_text(encoding="utf-8"))
    if (binding.get("RootDigest") != catalog["rootDigest"] or binding.get("PrincipalId") != live.ORDINARY_OWNER
            or any(not re.fullmatch(r"[0-9A-HJKMNP-TV-Z]{26}", binding.get(key, ""))
                   for key in ("MessageId", "CorrelationId"))):
        raise RuntimeError("The hosted bootstrap receipt does not bind this fixture.")
    completion(binding["MessageId"], "platform:global-administrators", binding["CorrelationId"])
    report["seedStep"] = "create-tenant"
    submit("platform:tenants", "tenants", tenant, "CreateTenant",
           {"tenantId": tenant, "name": "Scheduled fixture", "description": None})
    report["seedStep"] = "add-tenant-owner"
    submit("platform:tenants", "tenants", tenant, "AddUserToTenant",
           {"tenantId": tenant, "userId": live.ORDINARY_OWNER, "role": "TenantOwner"})
    report["seedStep"] = "tenant-access-projection"
    dapr = support.resource_endpoint(graph, "projects-dapr-cli")
    key = urllib.parse.quote("projects:tenant-access:" + tenant, safe="")
    while time.monotonic() < deadline:
        with opener.open(dapr + "/v1.0/state/statestore/" + key, timeout=5) as response:
            if response.status == 200:
                projection = json.load(response)["projection"]
                principal = projection["principals"].get(live.ORDINARY_OWNER, {})
                if (projection["tenantId"] == tenant and projection["enabled"] is True
                        and principal.get("role") == "TenantOwner"):
                    break
        time.sleep(.25)
    else:
        raise TimeoutError("The scheduled tenant-access projection did not converge.")
    report["seedStep"] = "create-baseline-project"
    submit(tenant, "projects", fresh_ulid(), "Hexalith.Projects.Commands.CreateProject",
           {"name": "Compatibility baseline"})
    report["seedStep"] = "complete"


def run_lane(evidence, scratch, report):
    env = os.environ.copy()
    session = live.new_session("ordinary", APPLICATIONS)
    ready = attempted = False
    configuration = None
    isolation = "sched-" + secrets.token_hex(8)
    tenant = isolation + "-tenant"
    directory = scratch / "ordinary"
    enrollment = material = None
    owned = []

    def run(command, *, timeout=60):
        return support.execute(command, env=env, timeout=timeout)

    try:
        report["stage"] = "preflight"
        missing = [key for key in (live.ENROLLMENT_PREFIX + "RECEIPT", live.ENROLLMENT_PREFIX + "CAPABILITY", "SSL_CERT_FILE")
                   if not env.get(key, "").strip()]
        report["missingInputs"] = missing
        report["missingTools"] = [name for name in ("aspire", "docker", "dotnet", "node") if shutil.which(name) is None]
        report["missingBuildOutputs"] = [
            label for label, path in (("ordinary-apphost", HOST), ("package-driver", DRIVER),
                ("package-fixture-apphost", PACKAGE_HOST), ("package-native-assertions", NATIVE),
                ("playwright-install", E2E / "node_modules/@playwright/test/cli.js"))
            if not path.is_file()
        ]
        if missing or report["missingTools"] or report["missingBuildOutputs"]:
            raise RuntimeError("Scheduled package prerequisites are missing.")
        timeout = int(env.get("E2E_RESOURCE_TIMEOUT_SECONDS", "600"))
        if timeout <= 0 or env.get("CI") != "true":
            raise ValueError("Scheduled package mode requires CI=true and a positive resource timeout.")
        env.update(Configuration="Release", UseHexalithProjectReferences="false", UseNuGetDeps="true",
                   DOTNET_WATCH="false", NAMESPACE=isolation, EnableKeycloak="true", KeycloakPersistent="false",
                   Projects__E2E__LiveFixtures="true", Projects__IsolatedLiveFixtures__Enabled="false",
                   Projects__SupportedReads__Enabled="false", Projects__E2E__SupportedReads="false",
                   E2E_SUPPORTED_READ_APPHOST="0", E2E_LIVE_APPHOST="1", E2E_PACKAGE_FIXTURES="1")
        env[PREFIX + "Qualification__ScheduledCompatibility"] = "true"
        for key in ("TEST_TENANT_ID", "TEST_PRINCIPAL_ID"):
            env.pop(key, None)
        if support.exact_apphost_sessions():
            raise RuntimeError("The ordinary AppHost already has an active session.")

        report["stage"] = "disposable-enrollment"
        directory.mkdir(mode=0o700)
        enrollment = live.ProjectsEnrollment(os.environ)
        configuration, ordinary, password, _ = live.prepare_ordinary_inputs(directory, isolation, tenant, enrollment, owned, run, [])
        env.update(ordinary, KEYCLOAK_CLIENT_ID="hexalith-eventstore", KEYCLOAK_REALM="hexalith",
                   TEST_USER_USERNAME=live.ORDINARY_OWNER, TEST_USER_PASSWORD=password, TEST_TENANT_ID=tenant)
        report["stage"] = "ordinary-startup"
        attempted = True
        session["apphost"] = support.start_owned_apphost(
            lambda command: run([*command, "--no-build"], timeout=timeout), configuration, isolation)
        if not support.runs_project_assembly(Path("/proc") / str(session["apphost"]["appHostPid"]), HOST):
            raise RuntimeError("The exact ordinary AppHost did not start its prepared Release assembly.")
        report["stage"] = "ordinary-readiness"
        deadline = time.monotonic() + timeout
        for role in ROLES:
            report["waitingFor"] = role
            remaining = max(1, int(deadline - time.monotonic()))
            run(["aspire", "wait", role, "--apphost", str(support.APPHOST), "--timeout", str(remaining),
                 "--non-interactive"], timeout=remaining + 10)
        report.pop("waitingFor")
        graph = support.resource_graph(run)
        live.capture_session(session, graph)
        if not session["captureVerified"]:
            raise RuntimeError("The ordinary AppHost resource identities are unverified.")
        env.update({key: support.resource_endpoint(graph, role) for key, role in ENDPOINTS.items()})
        require_ordinary_compatibility_ready(env, report)
        ready = True
        material = live.capture_ordinary_material(directory, isolation)
        report["stage"] = "ordinary-browser-seed"
        certificate = None
        if urllib.parse.urlsplit(env["KEYCLOAK_URL"]).scheme == "https":
            report["seedStep"] = "ordinary-human-issuer-trust"
            certificate = directory / "aspire-development.pem"
            run(["dotnet", "dev-certs", "https", "--export-path", str(certificate), "--format", "PEM"])
        seed_browser_tenant(env, tenant, password, material, graph, timeout, report, certificate)
        report["stage"] = "ordinary-compatibility"
        run(["node", str(E2E / "node_modules/typescript/bin/tsc"), "--project", str(E2E / "tsconfig.json"), "--noEmit"])
        for phase in ("smoke", "full", "repeat", "retry"):
            ordinary_browser(phase, evidence, scratch, env, timeout)
    finally:
        try:
            stop_ordinary(evidence, session, configuration, isolation, run, ready, attempted)
        finally:
            cleanup = {"cleanup": [], "result": "passed"}
            support.cleanup_resources(None, owned, isolation, run, cleanup)
            try:
                material_absent = not attempted or live.ordinary_material_absent(directory, isolation, session, material)
            finally:
                if enrollment is not None:
                    enrollment.release()
            report["ordinaryInfrastructureCleanupVerified"] = cleanup["result"] == "passed" and material_absent
            if not report["ordinaryInfrastructureCleanupVerified"]:
                raise RuntimeError("The ordinary AppHost's disposable infrastructure cleanup is unverified.")

    report["stage"] = "actual-owner"
    actual_owner_browser(evidence, scratch, timeout)


def main():
    # AppHost qualification locators and browser state must be private from creation.
    os.umask(0o077)

    def interrupt(_signum, _frame):
        signal.signal(signal.SIGTERM, signal.SIG_IGN)
        signal.signal(signal.SIGINT, signal.SIG_IGN)
        raise KeyboardInterrupt

    signal.signal(signal.SIGTERM, interrupt)
    signal.signal(signal.SIGINT, interrupt)

    evidence_root = Path(os.environ.get("E2E_SCHEDULED_EVIDENCE_ROOT", E2E / "scheduled-package-evidence")).resolve()
    temporary_root = Path(tempfile.gettempdir()).resolve()
    if evidence_root.is_relative_to(temporary_root) and os.environ.get("TMPDIR"):
        raise ValueError("Scheduled evidence must be outside private job scratch.")
    evidence_root.mkdir(parents=True, exist_ok=True)
    evidence = Path(tempfile.mkdtemp(prefix="attempt-", dir=evidence_root))
    report = {"result": "failed", "stage": "preflight"}
    try:
        with tempfile.TemporaryDirectory(prefix="projects-scheduled-") as private:
            run_lane(evidence, Path(private), report)
        report.update(result="passed", stage="complete")
    except (Exception, KeyboardInterrupt) as failure:
        report["failureType"] = type(failure).__name__
        if isinstance(failure, urllib.error.HTTPError):
            report["httpStatus"] = failure.code
        elif isinstance(failure, urllib.error.URLError) and isinstance(failure.reason, OSError):
            report["transportFailureType"] = type(failure.reason).__name__
    finally:
        report["incompleteBrowserPhases"] = [phase for phase in PHASES if not (evidence / (phase + ".json")).exists()]
        retain(evidence, "summary", report)
        print(f"[scheduled-package] result={report['result']} stage={report['stage']} evidence={evidence.name}")
    return 0 if report["result"] == "passed" else 1


if __name__ == "__main__":
    raise SystemExit(main())
