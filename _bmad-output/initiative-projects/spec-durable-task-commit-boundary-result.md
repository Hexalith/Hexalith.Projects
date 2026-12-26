---
title: "Reconcile Epic 7 Durable Task commit boundary with AD-12 and harden native Conversation membership check"
ticket: ""
source: "_bmad-output/initiative-projects/spec-durable-task-commit-boundary.md"
status: built
interactive: true
review: "medium"
baseline_revision: "562a3a1e8af348f48041eb3d8e5e3d0231e05219"
---

# Result: Durable Task commit boundary ADR and native Conversation membership hardening

## Summary

- Reconciled the Epic 7 Durable Task commit boundary to AD-12 (no cross-service 2PC), defined the minimal three-primitive `Hexalith.EventStore` capability contract for Stories `7.2–7.15`, recorded the landed Projects `completionRead` deliverable from commit `3fce28a9`, and codified the `Allowed | Denied | Unavailable` pre-commit sibling authorization contract in [docs/adr/durable-task-commit-boundary.md](../../docs/adr/durable-task-commit-boundary.md).
- Hardened [ProjectConversationMembershipDirectory.cs](../../src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs) to enforce ordinal exact `"Open"` lifecycle state (`Details.LifecycleState == "Open"`), reject missing required identity arguments, and propagate caller cancellation on both delegated and direct transport paths.
- Added 54 focused unit tests in [ProjectConversationMembershipDirectoryTests.cs](../../tests/Hexalith.Projects.Server.Tests/Conversations/ProjectConversationMembershipDirectoryTests.cs) with [StubMembershipConversationClient.cs](../../tests/Hexalith.Projects.Server.Tests/Conversations/StubMembershipConversationClient.cs) after confirming 21 non-`"Open"` cases failed pre-fix.

## Verification & AC Proof

| ID | Implementation (file:line) | Executed Test / Command | Observed Result |
| --- | --- | --- | --- |
| INV-1 | `docs/adr/durable-task-commit-boundary.md:26-46` | Independent two-pass review against `ARCHITECTURE-SPINE.md` (`AD-4`, `AD-9`, `AD-12`, `AD-14`, `AD-15`, `AD-20`) | Pass — explicitly rejects cross-service 2PC / cross-context serializable CAS across `EventStore`, `Folders`, `Conversations`, `Memories`, and `Tenants` |
| INV-2 | `docs/adr/durable-task-commit-boundary.md:111-118` | `python3 tools/planning/validate_production_authority.py --validate-index`; `git status --short`; `git submodule status` | Exit `0` (`PASS: production-authority index is [6, 7, 8]`); zero edits to `production-authority.yaml`, `validate_production_authority.py`, `module/hexalith.module-manifest.v2.json`, `openapi/hexalith.projects.v1.yaml`, `Hexalith.Projects.Contracts`, v7 board status, or all 14 root submodule gitlinks |
| INV-3 | `src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs:25-63` | Release & Debug `ProjectConversationMembershipDirectoryTests -failSkips` | Pass — `54/54` passed (`0` failed, `0` skipped) in both Release package mode (`-p:HexalithEventStoreVersion=7.6.0`) and Debug source mode |
| INV-4 | `docs/adr/durable-task-commit-boundary.md:1-125` | ADR relative-link check + independent two-pass review | Pass — `11/11` relative links resolve; zero secrets, bearer tokens, raw environment values, or unverified pass links |
| REQ-01 | `docs/adr/durable-task-commit-boundary.md:26-46` | Independent two-pass review against `ARCHITECTURE-SPINE.md` (`AD-4`, `AD-9`, `AD-12`, `AD-14`, `AD-15`, `AD-20`) | Pass — binds single-owner atomic EventStore admission/fenced commit paired with fresh original-actor rechecks at sibling owners (no 2PC) |
| REQ-02 | `docs/adr/durable-task-commit-boundary.md:48-69` | Independent two-pass verbatim symbol check against `references/Hexalith.EventStore/src/Hexalith.EventStore.DomainService/DurableTasks/` | Pass — specifies exact three primitives grounded verbatim in `DurableTaskAdmissionState`, `DurableTaskAdmission`, `DurableTaskExecution`, `DurableTaskStepBinding`, `DurableTaskEffectStep`, and `DurableTaskEffectLookup` |
| REQ-03 | `docs/adr/durable-task-commit-boundary.md:71-82` | `git merge-base --is-ancestor 3fce28a9 HEAD` + verbatim check against `ProjectReadQueryExecutor.cs`, `src/Hexalith.Projects/SetupCompletion/`, `spec-setup-completion-read.md`, `runner-handoff.txt`, `platform-owner-decision.json` | Pass — commit `3fce28a9ff02c60398fa61ae18b4a4e531857d6b` verified in `HEAD`; exact `expectedVersion + 1`, normalized `ProjectSetup` + typed `ReferencePolicy`, `SetupMetadata` SHA-256 digest, and `MetadataClassification` admission/digest-only ruling recorded |
| REQ-04 | `docs/adr/durable-task-commit-boundary.md:84-109` | Independent two-pass review against `ARCHITECTURE-SPINE.md`, `GetEffectivePermissionsGatewayQueryHandler.cs`, `ConversationQueryHandler.cs`, and `ProjectConversationMembershipDirectory.cs` | Pass — defines `Allowed \| Denied \| Unavailable` for Folders (`manage_folder_access` on incumbent Folder) and Conversations (`NativeMembershipOnly` active `"Open"` per named Conversation), `Denied -> Rejected`, `Unavailable -> WaitingForDependency`, and post-commit read-time/reconciliation enforcement |
| REQ-05 | `src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs:19,54-59` | `ProjectConversationMembershipDirectoryTests.DirectPathReturnsTrueForExactOpenLifecycleWithValidNativeMembership`, `DelegatedPathReturnsTrueForExactOpenLifecycleWithValidNativeMembership`, and Debug `NativeConversationMembershipTransportTests -failSkips` | Pass — `"Open"` returns `true` on both direct (`IConversationClient`) and delegated (`DelegatedOwnerQueryClient`) paths; `NativeConversationMembershipTransportTests` `1/1` passed |
| REQ-06 | `src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs:57` | Pre-fix TDD red run (`46 total, 21 failed`) -> post-fix Release & Debug `ProjectConversationMembershipDirectoryTests -failSkips` (`DirectPathReturnsFalseForNonOpenLifecycleState`, `DelegatedPathReturnsFalseForNonOpenLifecycleState`, `DelegatedPathReturnsFalseWhenLifecycleStatePropertyIsOmittedFromPayload`) | Pass — `null`, `""`, `"   "`, `"Archived"`, `"Closed"`, `"Deleted"`, `"Initializing"`, `"open"`, `"OPEN"`, `"Open "`, and omitted `lifecycleState` all return `false` without throwing on both paths |
| REQ-07 | `src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs:25,61` | Release & Debug `DirectPathPropagatesCallerCancellation`, `DirectPathPropagatesPreCancelledToken`, `DelegatedPathPropagatesCallerCancellation`, `DelegatedPathPropagatesPreCancelledToken`, plus unrelated-cancellation fail-closed cases | Pass — caller cancellation propagates `OperationCanceledException` on both paths; unrelated non-caller `OperationCanceledException` fails closed as `false` |
| Full Server suite (Release) | `src/Hexalith.Projects.Server/Conversations/ProjectConversationMembershipDirectory.cs` | `CI=true dotnet build tests/Hexalith.Projects.Server.Tests/Hexalith.Projects.Server.Tests.csproj -c Release -m:1 -p:HexalithEventStoreVersion=7.6.0 --no-restore && dotnet tests/Hexalith.Projects.Server.Tests/bin/Release/net11.0/Hexalith.Projects.Server.Tests.dll` | Exit `0` — `0` warnings, `0` errors; `1915` total, `1914` passed, `0` failed, `1` pre-existing environmental skip (`SupportedProjectReadHttpTests.ProtectedSdkDispatchAndReadsSurviveHostAndStoreClientRestart`: `"Requires the isolated Story 6.1 Dapr persistence lane."`) |
| Formatting | All edited/created files | `git diff --check` | Exit `0` (clean) |
| Live runtime boundary | N/A (no deployed route or host composition changed) | Not executed | `NOT VERIFIED` (real direct HTTP transport covered by `NativeConversationMembershipTransportTests` `1/1` in Debug source mode; governed Story 7.2 live runtime remains blocked on upstream owner seams) |

## Rulings

- `Ruling: Worked directly on main without cutting a feature branch - references/Hexalith.AI.Tools/hexalith-git-instructions.md (required by AGENTS.md) defaults to working on main unless a branch is genuinely needed, and target files had no uncommitted changes - Low (commit can be moved to a branch before push if requested).`
- `Ruling: Added entry cancellationToken.ThrowIfCancellationRequested() and null/whitespace identity checks in ProjectConversationMembershipDirectory.IsCurrentMemberAsync - Prevents null == null matching against unassigned Conversations (INV-3) and ensures pre-cancelled caller tokens propagate OperationCanceledException before early returns (REQ-07) - Low (valid callers always supply non-empty identity strings and active tokens).`

## Review

- **Executed level:** `medium`
- **Reviewer:** Independent read-only two-pass `research` subagent on the session model (`c047233b-b8e8-45b7-b7f6-c8a5a222c865`)
- **Verdict:** Pass (`0` defects found across Pass 1 cold diff and Pass 2 contract/standards/verbatim ADR audit)
- **Coverage gaps:** None (all modified/created files, shared callers, repo guides, spec requirements, and referenced EventStore/Projects/Conversations/Folders/Platform symbols and commit ancestry verified)
- **Rejected findings:** None
