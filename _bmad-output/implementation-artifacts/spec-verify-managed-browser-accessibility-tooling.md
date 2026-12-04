---
title: 'Verify locked axe and Playwright in the managed Projects AppHost'
type: 'chore'
created: '2026-12-04'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context: []
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

Resolve the release-maintenance follow-up about updated axe and Playwright
compatibility. Verify the locked browser tooling against a real authenticated
Projects application and its live accessibility scans, not just a synthetic
document. Do not change the browser lock or reopen the separate legacy inspector
or release-acceptance obligations.

</frozen-after-approval>

## Implementation Notes

The [immutable DW-80 run](spec-dw-80-qualify-folder-advisory.md) supplies the
managed AppHost execution at Projects `6dc424f3c19b6aa1e81aaedd8a57f151c50c8f71`
with its recorded sibling revisions. This closure uses its independent
application and axe assertions, not the Folder candidate or latency probes.
The disposable checkout used `npm --prefix tests/e2e ci --ignore-scripts`.
The installed `@playwright/test` was 1.65.1 and `@axe-core/playwright` was
4.14.0. This qualifies the current lock, superseding the follow-up to the
original 1.64.1 update. The run selected Playwright's Chromium project.
The installed Playwright pins Chromium 159.0.8154.6 (revision 1255), a
toolchain identity rather than a separate browser-process observation.
All eleven retained browser scan receipts independently report axe-core 4.14.0.
The evaluated browser lock digest was
`bb77d9e45c2dadedfff00e11180671a7d6ee212f27b6200987dd88ecb21c3802`.

The live `projects-supported-read-browser.spec.ts` case used the managed
Debug/source AppHost, native fixture seed, real OIDC and live owners. The
browser exercised supported Inventory, Detail and Suggestions journeys with
stable persisted domain state and separate inspection audits. Eleven scans
checked real rendered main landmarks at desktop and 320px reflow, included a
640×450 viewport at scale factor 2 as a zoom simulation, and separately checked
CSS `zoom: 2`. The case also asserted keyboard navigation and retained
computed accessibility-tree reading order. Three scans reported an
indeterminate color-contrast rule and no scan reported a violation. This
qualifies the supported managed browser lane only. It does not qualify
`test:a11y`, ordinary managed smoke or the full application suite, the separate
legacy inspector, manual screen readers, or production release acceptance.

## Review Triage Log

- Medium, clarified the exact managed spec and omitted lanes. The live JUnit
  receipt names the single supported app case, not the standalone axe or
  ordinary full suites.
- Medium, clarified the browser scale factor, the CSS zoom scan and the three
  indeterminate contrast outcomes. Neither setup is claimed as a complete
  manual browser zoom or accessibility certification.
- Low, clarified the Chromium pin and the superseding Playwright version.
  The install and runner prove the checked-in dependency selection without
  claiming an independently sampled executable version.

## Verification

`E2E_SUPPORTED_READS_ONLY=1 npm --prefix tests/e2e run test:live:managed`
exited zero after the clean managed Debug build. Native fixture and Playwright
results each passed 1/1 with zero failures or skips. The launcher verified
unchanged inputs, owned cleanup and preserved preexisting resources.
The earlier run that observed source drift is not used.

The evidence location and source-bound command are recorded in the
[immutable qualification spec](spec-dw-80-qualify-folder-advisory.md#implementation-notes).
The managed `run.json` SHA-256 is
`741af97edd2c358d09d38256c79a98d997281ec521e125875b6a315144063083`,
the `browser.xml` SHA-256 is
`49173ebdde7d2ff606d5d613906e3f5745e837927979ac6ceddeeda127373b6b`,
and the install/launcher log SHA-256 is
`395b9cf62577ab9aca56990c19171b5697eae67f9e1ab83d1ce59025b5922fce`.

| Retained axe receipt | Rules passed | Indeterminate | SHA-256 |
| --- | ---: | --- | --- |
| `supported-read-a11y-inventory-1280.json` | 16 | — | `341b03fb65bdbc39ffa0dc913a13e19cb6edad3918ff02ce088502b45df2a23e` |
| `supported-read-a11y-inventory-320px.json` | 16 | — | `b76602d2efacd39c91fe9ac6b043ae143eecf12848d8ec5e635a80317f8958e0` |
| `supported-read-a11y-inventory-zoom-200.json` | 16 | — | `394e7b659b5b8a65277942894364566cf2654f9b4c9536845d634c8ab7826b10` |
| `supported-read-a11y-detail-1280.json` | 17 | color contrast | `8cfb0b01caa9ed62251466912fe02b721bbac5acb94a46bacef1bfe330832463` |
| `supported-read-a11y-detail-320px.json` | 17 | — | `554a5f91507010c1ade6704dc22d3bb06d779d96e0295bc3766425467c971eb4` |
| `supported-read-a11y-detail-zoom-200.json` | 17 | — | `e546c89e1fcf436116f7241392247514f83d2742e6b526ce4590bf19aaa62d74` |
| `supported-read-a11y-suggestions-1280.json` | 19 | color contrast | `b6d04e9fb2a8e4bbc64a471ff9180aaa0a6b638dddb2107a6fdedc7a09a526b4` |
| `supported-read-a11y-suggestions-320px.json` | 19 | — | `cbf3480c02d01406354b85ffcb6ba8a466041cb36885311de4d2a3f74ffec545` |
| `supported-read-a11y-suggestions-zoom-200.json` | 18 | — | `7087173de30de90a2b569b50161d3d5a3157a9f8a3147810029cf48345a6bbdc` |
| `supported-read-320px.json` | 19 | — | `73579b5debc22e2f1ff6e9013201ceab34054a38ab83c6e4d4db994600be39d8` |
| `supported-read-css-zoom-200.json` | 19 | color contrast | `e133977bb72375f092f82249dda6a9d8165eb714d21a9c75acfedd85eea8a7e9` |
