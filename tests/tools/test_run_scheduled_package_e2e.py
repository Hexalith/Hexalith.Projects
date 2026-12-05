"""Verify fail-closed scheduled evidence without starting an AppHost."""
import json
import io
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch
from urllib.error import HTTPError

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools/qualification"))
import run_scheduled_package_e2e as scheduled


class ScheduledEvidenceTests(unittest.TestCase):
    def setUp(self):
        private = tempfile.TemporaryDirectory()
        self.addCleanup(private.cleanup)
        self.root = Path(private.name)
        self.reporter = self.root / "private.json"

    def test_browser_retains_only_finite_counts(self):
        self.reporter.write_text(json.dumps({
            "collected": 2, "passed": 2, "skipped": 0, "status": "passed", "diagnostics": "not retained",
        }))
        scheduled.browser_result(self.reporter, "smoke", 0, self.root)
        self.assertEqual(json.loads((self.root / "smoke.json").read_text()), {
            "phase": "smoke", "status": "passed", "collected": 2, "passed": 2, "skipped": 0,
        })

    def test_missing_empty_skipped_failed_or_partial_results_fail(self):
        for i, (counts, code) in enumerate((
                (None, 0), ((0, 0, 0), 0), ((2, 1, 1), 0), ((2, 2, 0), 1), ((2, 1, 0), 0))):
            with self.subTest(counts=counts, code=code):
                if counts is not None:
                    self.reporter.write_text(json.dumps(dict(zip(("collected", "passed", "skipped"), counts), status="passed")))
                phase = "phase-" + str(i)
                with self.assertRaises(RuntimeError):
                    scheduled.browser_result(self.reporter, phase, code, self.root)
                self.assertNotEqual(json.loads((self.root / (phase + ".json")).read_text())["status"], "passed")

    def test_browser_retains_only_known_spec_basenames_and_lines(self):
        self.reporter.write_text(json.dumps({
            "collected": 2, "passed": 1, "skipped": 0, "status": "failed", "failures": [
                {"file": "live-apphost-startup.spec.ts", "line": 8, "title": "not retained"},
                {"file": "../live-apphost-startup.spec.ts", "line": 8},
                {"file": "not-a-known-spec.spec.ts", "line": 1},
            ],
        }))
        with self.assertRaises(RuntimeError):
            scheduled.browser_result(self.reporter, "smoke", 1, self.root)
        evidence = json.loads((self.root / "smoke.json").read_text())
        self.assertEqual(evidence["failingSpecs"], [{"file": "live-apphost-startup.spec.ts", "line": 8}])

    def test_failed_activation_with_no_session_is_distinguished_from_unverified_stop(self):
        session = scheduled.live.new_session("ordinary")
        with patch.object(scheduled.support, "find_owned_apphost", return_value=None), \
                patch.object(scheduled.support, "exact_apphost_sessions", return_value=[]), \
                patch.object(scheduled.live, "record_unstarted_ordinary_session",
                             side_effect=lambda state, *_: state.update(
                                 applicationsAbsent=True, ownedSidecarsAbsent=True, absenceVerified=True)):
            scheduled.stop_ordinary(self.root, session, self.root / "identity.json", "owned", None, False, True)
        receipt = self.root / "ordinary-lifecycle.json"
        self.assertEqual(json.loads(receipt.read_text())["teardown"], "no-activation-verified")
        receipt.unlink()
        with patch.object(scheduled.support, "find_owned_apphost", return_value=None), \
                patch.object(scheduled.support, "exact_apphost_sessions", return_value=[{}]):
            with self.assertRaises(RuntimeError):
                scheduled.stop_ordinary(self.root, session, self.root / "identity.json", "owned", None, False, True)
        self.assertEqual(json.loads(receipt.read_text())["teardown"], "unverified")

    def test_only_the_known_writer_marker_can_explain_ordinary_compatibility_503(self):
        environment = {"API_URL": "http://localhost:5000", "EVENTSTORE_API_URL": "http://localhost:5001"}

        class HealthyProject:
            status = 200

            def __enter__(self):
                return self

            def __exit__(self, *_):
                pass

        checks = {"route-catalog": {"status": "Healthy"},
                  "dapr-configstore": {"status": "Degraded"},
                  "projection-delivery-writer-protocol": {
                      "status": "Unhealthy", "description": "Projection delivery writer protocol v2 is not active.",
                  }}
        for extra in ({}, {"dapr-sidecar": {"status": "Unhealthy"}}, {
                "projection-delivery-writer-protocol": {"status": "Unhealthy", "description": "Verification failed"}}):
            with self.subTest(extra=extra):
                body = io.BytesIO(json.dumps({"results": {**checks, **extra}}).encode())
                unavailable = HTTPError(environment["EVENTSTORE_API_URL"], 503, "not ready", {}, body)
                report = {}
                with patch.object(scheduled.urllib.request, "urlopen", side_effect=[HealthyProject(), unavailable]):
                    if extra:
                        with self.assertRaises(HTTPError):
                            scheduled.require_ordinary_compatibility_ready(environment, report)
                    else:
                        scheduled.require_ordinary_compatibility_ready(environment, report)
                self.assertEqual(report["httpReadiness"]["eventstore"], 503)
                self.assertEqual("eventstoreCompatibilityFinding" in report["httpReadiness"], not extra)


if __name__ == "__main__":
    unittest.main()
