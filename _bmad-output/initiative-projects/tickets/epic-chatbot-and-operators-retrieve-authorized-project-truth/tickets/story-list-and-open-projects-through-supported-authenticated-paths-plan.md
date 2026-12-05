---
ticket: 1
type: "feature"
status: "done"
title: "List and open Projects through supported authenticated paths"
v6_key: "6-1-list-and-open-projects-through-supported-authenticated-paths"
---

# 6.1 · List and open Projects through supported authenticated paths

> **Projects v7 planning.** Ticket plans hold status. Story-start approval and release authority remain separate. Use the Projects production-authority guard before starting work.

## Status

At cutover, the final v6 index recorded **done**. The migration preserved that status without granting any new acceptance.

## Verification

Results are Tenant-scoped and authorization-filtered, carry the AD-32 snapshot (responseState, asOf, projectVersion, components, recoveryActions), page at default 50 / cap 200, and never select a resolution candidate.

The full original acceptance criteria, history and review findings remain in the sources below. Historical criteria describe their own baseline, not a new work order.

## References

- [Original acceptance criteria](../../../../planning-artifacts/epics.md#story-61-list-and-open-projects-through-supported-authenticated-paths)
- [Final v6 sprint index (historical)](../../../../implementation-artifacts/sprint-status.yaml)
- [6-1-list-and-open-projects-through-supported-authenticated-paths.md](../../../../implementation-artifacts/6-1-list-and-open-projects-through-supported-authenticated-paths.md) — source record status done.
- [6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md](../../../../implementation-artifacts/6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md) — source record status handed-off.
- [6-1-p1-normalize-eventstore-source-architecture-central-package-versions.md](../../../../implementation-artifacts/6-1-p1-normalize-eventstore-source-architecture-central-package-versions.md) — source record status done.
- [6-1-p1r-3108-exact-baseline-candidate.md](../../../../implementation-artifacts/6-1-p1r-3108-exact-baseline-candidate.md)
- [6-1-p1r-3109-exact-baseline-candidate.md](../../../../implementation-artifacts/6-1-p1r-3109-exact-baseline-candidate.md)
- [6-1-p1r-compatibility-scenarios.md](../../../../implementation-artifacts/6-1-p1r-compatibility-scenarios.md)
- [6-1-p1r-current-exact-baseline-candidate.md](../../../../implementation-artifacts/6-1-p1r-current-exact-baseline-candidate.md)
- [6-1-p1r-published-successor-decision-packet-2026-10-11.md](../../../../implementation-artifacts/6-1-p1r-published-successor-decision-packet-2026-10-11.md)
- [spec-6-1-fix-aspire-startup.md](../../../../implementation-artifacts/spec-6-1-fix-aspire-startup.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-10.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-10.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-11.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-11.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-12.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-12.md) — source record status in-progress.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-13.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-13.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-2.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-2.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-3.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-3.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-4.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-4.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-5.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-5.md) — source record status blocked.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-6.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-6.md) — source record status ready-for-dev.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-7.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-7.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-8.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-8.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths-9.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths-9.md) — source record status done.
- [spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md](../../../../implementation-artifacts/spec-6-1-list-and-open-projects-through-supported-authenticated-paths.md) — source record status done.
- [spec-6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md](../../../../implementation-artifacts/spec-6-1-p0-deliver-g4-persisted-runner-and-evidence-tooling.md) — source record status in-progress.
- [spec-6-1-p0-production-authority-handoff-validation.md](../../../../implementation-artifacts/spec-6-1-p0-production-authority-handoff-validation.md) — source record status done.
- [spec-6-1-p1r-2.md](../../../../implementation-artifacts/spec-6-1-p1r-2.md) — source record status done.
- [spec-6-1-p1r-3.md](../../../../implementation-artifacts/spec-6-1-p1r-3.md) — source record status done.
- [spec-6-1-p1r-3108-evidence-and-qualification.md](../../../../implementation-artifacts/spec-6-1-p1r-3108-evidence-and-qualification.md) — source record status done.
- [spec-6-1-p1r-31210-published-qualification.md](../../../../implementation-artifacts/spec-6-1-p1r-31210-published-qualification.md) — source record status done.
- [spec-6-1-p1r-31250-published-qualification-handoff.md](../../../../implementation-artifacts/spec-6-1-p1r-31250-published-qualification-handoff.md) — source record status draft.
- [spec-6-1-p1r-31251-published-qualification-handoff.md](../../../../implementation-artifacts/spec-6-1-p1r-31251-published-qualification-handoff.md) — source record status draft.
- [spec-6-1-p1r-4.md](../../../../implementation-artifacts/spec-6-1-p1r-4.md) — source record status done.
- [spec-6-1-p1r-5.md](../../../../implementation-artifacts/spec-6-1-p1r-5.md) — source record status done.
- [spec-6-1-p1r-accept-selected-baseline.md](../../../../implementation-artifacts/spec-6-1-p1r-accept-selected-baseline.md) — source record status done.
- [spec-6-1-p1r-compatibility-replay-and-rollback-verification.md](../../../../implementation-artifacts/spec-6-1-p1r-compatibility-replay-and-rollback-verification.md) — source record status done.
- [spec-6-1-p1r-current-baseline-acceptance.md](../../../../implementation-artifacts/spec-6-1-p1r-current-baseline-acceptance.md) — source record status done.
- [spec-6-1-p1r-minimal-acceptance-gate.md](../../../../implementation-artifacts/spec-6-1-p1r-minimal-acceptance-gate.md) — source record status done.
- [spec-6-1-p1r-pragmatic-qualification-storage.md](../../../../implementation-artifacts/spec-6-1-p1r-pragmatic-qualification-storage.md) — source record status done.
- [spec-6-1-p1r-remediation.md](../../../../implementation-artifacts/spec-6-1-p1r-remediation.md) — source record status handed-off.
- [spec-6-1-p1r-requalify-with-sibling-materialization.md](../../../../implementation-artifacts/spec-6-1-p1r-requalify-with-sibling-materialization.md) — source record status done.
- [spec-6-1-p1r-restore-receipt-command-attribution.md](../../../../implementation-artifacts/spec-6-1-p1r-restore-receipt-command-attribution.md) — source record status done.
- [spec-6-1-p1r-revalidate-baseline-3-102-0.md](../../../../implementation-artifacts/spec-6-1-p1r-revalidate-baseline-3-102-0.md) — source record status blocked.
- [spec-6-1-p1r-revalidate-current-3-108-1-baseline.md](../../../../implementation-artifacts/spec-6-1-p1r-revalidate-current-3-108-1-baseline.md) — source record status done.
- [spec-6-1-p1r-revalidate-platform-baseline-2.md](../../../../implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline-2.md) — source record status done.
- [spec-6-1-p1r-revalidate-platform-baseline.md](../../../../implementation-artifacts/spec-6-1-p1r-revalidate-platform-baseline.md) — source record status done.
- [spec-6-1-p1r-revalidation-owner-acceptance.md](../../../../implementation-artifacts/spec-6-1-p1r-revalidation-owner-acceptance.md) — source record status done.
- [spec-6-1-p1r-successor-decision-packet.md](../../../../implementation-artifacts/spec-6-1-p1r-successor-decision-packet.md) — source record status done.
- [spec-6-1-p1r-successor-enrollment-publication-readiness.md](../../../../implementation-artifacts/spec-6-1-p1r-successor-enrollment-publication-readiness.md) — source record status done.
- [spec-6-1-p1r-supported-blocker-repair.md](../../../../implementation-artifacts/spec-6-1-p1r-supported-blocker-repair.md) — source record status done.
- [spec-6-1-p1r-supported-successor-qualification.md](../../../../implementation-artifacts/spec-6-1-p1r-supported-successor-qualification.md) — source record status done.
- [spec-6-1-p1r.md](../../../../implementation-artifacts/spec-6-1-p1r.md) — source record status done.
- [spec-6-1-p2-supply-supported-query-security-projection-capabilities.md](../../../../implementation-artifacts/spec-6-1-p2-supply-supported-query-security-projection-capabilities.md) — source record status in-progress.
- [spec-6-1-p3-approve-production-identity-authentication-contract.md](../../../../implementation-artifacts/spec-6-1-p3-approve-production-identity-authentication-contract.md) — source record status in-review.
- [AD-30 evidence matrix](../../../../planning-artifacts/implementation-readiness-traceability-matrix.yaml) — fr-1, fr-2, fr-5, nfr-1, nfr-5, nfr-10.

## Provenance

- Local build records can report earlier or narrower status than the authoritative index. The migration carried the index status into this plan.
- Baseline not carried — competing explicitly recorded baselines. See the original build evidence.
