---
id: T134
title: Define the profile, session and default-exception IPC contract
milestone: M5
status: planned
depends_on: ["T021", "T047"]
area: ["contracts/ui-agent-ipc.schema.json", "contracts/generated/**", "contracts/README.md", "src/Windows/FocusManager.Contracts/**", "tests/Windows/FocusManager.Agent.Tests/IpcContract*.cs", "tasks/T134-define-profile-and-session-ipc-contract.md"]
---

# T134 — Define the profile, session and default-exception IPC contract

## Goal

Add versioned UI-agent messages for profile management, manual sessions, Default Exceptions, installed-application discovery and the startup selection, with generated C# and TypeScript types.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [SM-007](../docs/spec/study-mode.md#sm-007-agent-status-in-the-ui), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications)
- Owner decisions [K1 Q7/Q9](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) `ProfileDocument` and `StartupProfileSelection`, [T047](T047-add-contract-versioning-and-agent-info.md) protocol versioning and error codes, [contracts/README.md](../contracts/README.md), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

In scope:
1. Additive commands: list, get, create, update and delete profiles carrying the T021 `ProfileDocument`; start a manual session for one or more profile IDs; end a session by ID; list active sessions; list Default Exceptions and Protected System Components with classification, reason, identity and enabled state; enable or remove an ordinary default; list installed applications; get and set `StartupProfileSelection`.
2. An error code for a rejected write to an active profile, and validation errors for a nonexistent or duplicate application and an invalid site or folder entry, following T047's error rules.
3. Retirement plan for `SetStudyMode`, `GetWhitelist` and `SaveWhitelist` under T047's compatibility rules.
4. Regenerated types and schema tests.

Out of scope: agent handlers (T135), UI (T136, T137), early-exit challenges for ending a session (T100, T101), trigger and protection editor messages (T092, T101), synchronization, Linux transport (J1).

## Acceptance Criteria

1. `contracts/ui-agent-ipc.schema.json` defines every command and response in scope with examples; `node contracts/generate.mjs --check` reports no drift.
2. Schema tests accept valid examples, reject malformed profile, session and override messages, and confirm the active-profile rejection error code.
3. `contracts/README.md` documents the new commands, error codes and the legacy-command retirement plan.

## Checks

- `node contracts/generate.mjs` then `node contracts/generate.mjs --check`; `node contracts/validate-profile-model.mjs`.
- `dotnet test FocusManager.Windows.slnf` (contract tests).
- `git diff --check`.

## Open Questions

None.

## Result

Not started.
