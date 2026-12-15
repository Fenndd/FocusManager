---
id: T135
title: Serve profile, session and default-exception IPC in the Windows agent
milestone: M5
status: planned
depends_on: ["T051", "T130", "T131", "T132", "T134"]
area: ["src/Windows/FocusManager.Agent/Services/AgentHostedService.cs", "src/Windows/FocusManager.Agent/Ipc/**", "src/Windows/FocusManager.Agent/Program.cs", "tests/Windows/FocusManager.Agent.Tests/**", "tasks/T135-serve-profile-and-session-ipc-in-windows-agent.md"]
---

# T135 — Serve profile, session and default-exception IPC in the Windows agent

## Goal

Answer the T134 commands in the Windows agent for the authenticated caller's partition, enforcing validation and active-profile read-only rules at the agent boundary.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles), [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [SITE-003](../docs/spec/sites.md#site-003-input-normalization), [FLD-002](../docs/spec/folders.md#fld-002-folder-matching), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed)
- Owner decisions [K1 Q2/Q9](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T051](T051-harden-agent-ipc-authorization.md) caller authorization, [T130](T130-implement-shared-session-set-and-startup-selection.md), [T131](T131-implement-windows-app-discovery-and-exception-resolver.md), [T132](T132-adopt-multi-profile-runtime-in-windows-agent.md), [T134](T134-define-profile-and-session-ipc-contract.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

In scope:
1. Handlers for every T134 command, routed to the caller's partition under T051's authorization table.
2. Validation before storage: Windows application entries must be existing `.exe` files and unique by normalized path (APP-006); website entries use the Core SITE-003 normalizer; folder entries follow FLD-002 normalization and cannot remove the FLD-004 root; profile names are required.
3. Writes, replacement and deletion of an active profile are rejected with the T134 error code at every protection level (B1). Ending a session through IPC is allowed for the `normal` level, which may end at any time (PROT-001); other levels are rejected with a defined error until T100 supplies their challenges.
4. Default Exceptions listing merges T131 entries with T130 overrides; Protected System Components cannot be removed.
5. Legacy whitelist and study-mode commands follow the T134 retirement plan.

Integration batch (from the T132 constraint, 2026-12-15): integrate the T132 branch into `main` together with T134, this task and the profile-capable desktop UI (T136 with T017/T018) in one batch, so `main` never has desktop controls or a tray that cannot operate the agent. Record the batch commits in Result.

Out of scope: protection challenges and strict exit (T100), automatic blocking on launch (T138), UI (T136, T137), service host (T052), Linux (J1).

## Acceptance Criteria

1. Handler tests cover create, rename, mode change, list edits and deletion of inactive profiles; a fresh partition lists zero profiles (N3).
2. Every write, replacement and deletion of an active profile is rejected for all four protection levels with stored data unchanged.
3. Invalid, nonexistent and duplicate application, website and folder entries are rejected with the T134 validation errors; the FLD-004 root cannot be removed.
4. Starting two profiles, listing sessions and ending one session by ID produce the T132 enforcement changes; ending a protected session is rejected until T100.
5. Removing and re-enabling an ordinary default changes the listed state and persists across agent restart; removing a Protected System Component is rejected.
6. `dotnet test FocusManager.Windows.slnf` passes; a manual run in a disposable Windows VM exercises the commands through the named pipe, or the live part is reported as not verified.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows; `node contracts/generate.mjs --check`.
- Manual named-pipe exercise in a disposable Windows VM.
- `git diff --check`.

## Open Questions

None.

## Result

Not started.
