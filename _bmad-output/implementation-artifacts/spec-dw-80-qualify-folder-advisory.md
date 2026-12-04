---
title: 'Qualify the supported Folder advisory within the existing request budget'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent">

## Intent

Qualify DW-80 against the unchanged managed Debug/source application. Require a complete one-candidate response for the single Folder, a complete two-candidate response for multiple Folders, actual native OIDC seeding and the authenticated browser journey. Keep the two-second server budget and authority-observation order unchanged.

</frozen-after-approval>

## Implementation Notes

The passing run used a clean, disposable Projects checkout at `6dc424f3c19b6aa1e81aaedd8a57f151c50c8f71` with all fourteen committed gitlinks, including EventStore `a196c7df30df527d8ea316c5661fd5dc27b3b6fe` and Folders `caf0e468d297a1f09dd5fdb611f14b4359982870`. It used .NET SDK 11.0.100, Aspire 17.0.0, locked Playwright 1.65.1 and Chromium 159.0.8154.6 (revision 1255). The source mapper, application, positive assertions and browser fixture were unchanged.

```bash
npm --prefix tests/e2e ci --ignore-scripts
run-with-temp env E2E_SUPPORTED_READS_ONLY=1 E2E_SUPPORTED_EVIDENCE="$evidence" \
  MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 DOTNET_PROCESSOR_COUNT=2 \
  npm --prefix tests/e2e run test:live:managed
```

The Debug build passed with zero warnings and errors. The exact native seed and Chromium journey each passed 1/1 with zero skips. Each positive native advisory case passed on its first attempt with HTTP 200, complete coverage and the expected one or two candidates. The browser independently checked both ranked, unselected results through real OIDC. The committed source graph and test assembly remained stable, all six owned cleanup checks passed and preexisting resources were preserved.

The first attempt also passed its native and browser assertions, but the launcher rejected it because shared working-tree inputs changed. It is not acceptance evidence. The qualifying retry proves the named managed case under the existing server budget. It does not measure isolated server dwell time, set a general latency bound, or qualify Release/package mode or Story 8.9.

Sanitized receipts are retained under `~/.local/state/hexalith-projects/deferred-seven-dw80-immutable-20261204T102657Z/evidence/`.

| Receipt | SHA-256 |
| --- | --- |
| `run.json` | `741af97edd2c358d09d38256c79a98d997281ec521e125875b6a315144063083` |
| `browser-seed.xml` | `31f8cf8ef15a3890f8d597e0484715e7c3b329eefa63b8437b42b48d712b11a4` |
| `browser.xml` | `49173ebdde7d2ff606d5d613906e3f5745e837927979ac6ceddeeda127373b6b` |
| `browser-advisory-seed-readiness.jsonl` | `210d77e8615e18261893bc0dcd1ad51f82a0196f8cb49b0233329945045e88ed` |
| `supported-read-folder-suggestions.json` | `213d90d4e21b32d5efc6931d7e54ae925288ceb49fb0cc70da9506c35b6d1c81` |
