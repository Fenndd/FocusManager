---
id: T100
title: Integrate the protection runtime into the Windows agent and IPC contract
milestone: M7
status: planned
depends_on: ["T096", "T097", "T098", "T099", "T088", "T091", "T003", "T047", "T048", "T050", "T051", "T052", "T151"]
area: ["tasks/T100-integrate-protection-runtime-into-windows-agent.md", "contracts/ui-agent-ipc.schema.json", "contracts/generated/**", "src/Windows/FocusManager.Contracts/**", "src/Windows/FocusManager.Agent/Protection/**", "src/Windows/FocusManager.Agent/Services/AgentHostedService.cs", "src/Windows/FocusManager.Platform.Windows/Protection/**", "tests/Windows/FocusManager.Agent.Tests/Protection/**", "tests/Windows/FocusManager.Platform.Windows.Tests/Protection/**"]
---

# T100 — Integrate the protection runtime into the Windows agent and IPC contract

## Goal

Make the Windows agent enforce the four protection levels with the shared runtime: protected-session end, weakening and emergency-exit checks, persisted state in the user's partition, and an IPC surface the UI uses to run the exit challenges, scoped to the caller's own Windows session.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels)–[PROT-006](../docs/spec/protection.md#prot-006-weakening-protection), [PROT-009](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), [PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [WIN-002, WIN-003, WIN-007, WIN-010](../docs/spec/platforms/windows.md).
- [K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) (Q4 ending a session follows the level check and a controlled stop enforces it first; Q8 and Q15 user and session isolation; Q10 helper loss is a technical degraded state, not a punitive reaction; Q16 cleanup), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) (offline operation).
- Shared engines and storage: [T096](T096-implement-shared-protection-levels-and-exit-challenges.md), [T097](T097-implement-shared-emergency-exit-allowance.md), [T098](T098-implement-shared-sqlite-protection-state-store.md); protected clock and timers: [T088](T088-implement-shared-protected-clock-and-session-timers.md) with its Windows clock adapter in [T091](T091-implement-windows-trigger-runtime-and-adapters.md). Capability list: [T099](T099-research-windows-strict-circumvention-paths.md).
- Windows service foundation, reserved for the owner and used only as prerequisites here: [T003](T003-extract-study-mode-orchestration-to-shared.md), [T047](T047-add-contract-versioning-and-agent-info.md), [T048](T048-make-windows-enforcement-session-aware.md), [T050](T050-move-windows-storage-to-service-owned-partitions.md), [T051](T051-harden-agent-ipc-authorization.md), [T052](T052-host-windows-agent-as-service.md); proposed [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) D4, D5, D6, D8.2.
- Owner questions P1–P9 in [protection.md](../docs/spec/protection.md): a rule that depends on an unanswered question is not implemented.

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. IPC contract additions in `contracts/ui-agent-ipc.schema.json` (regenerated artifacts): query protection state for the caller's sessions; start and cancel an exit challenge; report waiting-screen visibility; submit phrase or code; request emergency exit and read its wait and allowance; protection-capability status. Contract versioning follows T047.
2. A `Protection` component in the agent that hosts the shared engines per OS-user partition and stores state through the T098 store in the user's service-owned partition (T050). Every request is authorized against the caller's own Windows user and session; a caller cannot read or advance another user's challenge (WIN-002, K1 Q8).
3. Gating of the existing agent operations: ending a session, changing profile rules or protection, and the controlled service stop path from T052 call the shared decision function first; at the strict level they are refused except through emergency exit (PROT-004, PROT-006, PROT-001 stop note).
4. Wiring of the protected clock from T088/T091 into the engines, and agent-side pause signals for session lock and display-off where Windows exposes them (in `Platform.Windows/Protection`); where a signal is unavailable the status says so rather than assuming visibility.
5. A capability report based on T099: each strict-mode path reports supported, partial, unsupported or unverified, so that the UI warning is truthful (PROT-009). Capabilities that T099 does not prove are reported unverified; this task does not implement uninstall or process protection itself.
6. Session-start validation of strict sessions with no scheduled end according to P5, and restoration of started-with protection and resumable waits after agent restart (SM-002).

Out of scope: any Tauri UI (T101); Android (T102, T103); uninstall, Task Manager or service-stop protection mechanisms (children of T099 after owner acceptance); the account-switch mechanism (T059; this task only honors the shared grant flag so that a future restriction is released with the session); the Windows clock adapter itself (T091); the service host (T052); Linux (J1 hold).

## Acceptance Criteria

1. `node contracts/generate.mjs --check` passes and the new messages appear in the generated C# and TypeScript types.
2. Agent tests with fake clocks and fake stores show: friction, password and strict sessions refuse an unauthorized end; a correct challenge ends only the requesting session; all levels refuse active rule and protection changes; emergency exit grants once per the configured allowance and ends only that session; a wrong caller (another user or session) is refused.
3. Tests show a wall-clock change during an active strict session or exit wait does not shorten it, and that the allowance, started-with protection and any resumable wait are restored from SQLite after restarting the agent.
4. A test shows the controlled service stop path requests the allowed-exit decision before stopping and is refused at the strict level (the stop handler comes from T052).
5. The capability report returns the T099 states, and every state not proved by T099 is `unverified`; no operation claims uninstall or process protection.
6. Behavior that depends on P1–P9 matches the recorded owner answers.
7. `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` pass on Windows.

## Checks

- `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (existing commands).
- `dotnet test FocusManager.Shared.slnf`; `dotnet test FocusManager.Windows.slnf` on Windows.
- Manual on Windows after T052: start a friction, password and strict session, attempt to end it from the UI process, restart the agent, and move the system clock forward and back; record observed results. A second Windows user must not be able to see or end the first user's session. These manual checks are not verified until performed on a service-hosted agent.
- The waiting-screen UI itself is checked in T101; the real UI-to-agent path is not verified here without the Tauri UI.

## Open Questions

- [P1](../docs/spec/protection.md#prot-006-weakening-protection), [P2](../docs/spec/protection.md#prot-003-password), [P3 and P4](../docs/spec/protection.md#prot-002-friction), [P5](../docs/spec/protection.md#prot-004-strict-level), [P6 and P9](../docs/spec/protection.md#prot-005-emergency-exit), [P7](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted) and [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention) apply through the shared tasks and the capability list. The service-foundation prerequisites (T047, T048, T050, T051, T052) are owned by the owner; do not start them from this task.
- Size guard: if the contract, agent gating and signals do not fit one session, report the split to the orchestrator for new task IDs before starting; do not ship a partial protection runtime.

## Result

Not started. Created by T034. No implementation or checks have been completed.
