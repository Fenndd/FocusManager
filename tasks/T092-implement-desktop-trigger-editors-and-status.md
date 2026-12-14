---
id: T092
title: Implement desktop trigger editors, IPC and status display
milestone: M6
status: planned
depends_on: ["T091", "T017", "T032", "T047"]
area: ["contracts/ui-agent-ipc.schema.json", "contracts/generated/**", "src/Windows/FocusManager.Contracts/**", "src/Windows/FocusManager.Agent/Ipc/Triggers/**", "src/Desktop/**/triggers/**", "tests/Windows/FocusManager.Agent.Tests/Ipc/Triggers/**", "tasks/T092-*"]
---

# T092 — Implement desktop trigger editors, IPC and status display

## Goal

Let a desktop user configure a profile's ways to start (manual timer, schedules, time and launch limits, Wi-Fi) in the Tauri UI and see truthful trigger status from the agent, over versioned IPC contracts.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`–`TRG-006`; questions `TRG-Q2`, `TRG-Q11`, plus the answers that fix wording and limits), [study-mode.md](../docs/spec/study-mode.md) (`SM-001`, `SM-007`), [profiles.md](../docs/spec/profiles.md) (`PRF-003`)
- Schema `ProfileTriggers` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json); [ui-agent-ipc.schema.json](../contracts/ui-agent-ipc.schema.json) and [contracts README](../contracts/README.md) (generation and drift check)
- Owner decisions [A5](../docs/spec/decisions.md) (English and Russian at launch) and [K1 Q9](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) (truthful per-capability states)
- [T091](T091-implement-windows-trigger-runtime-and-adapters.md) (runtime API), [T017](T017-bootstrap-tauri-desktop-ui.md), [T032](T032-plan-profile-runtime-and-editors.md) (its profile-editor children provide the host screen), [T047](T047-add-contract-versioning-and-agent-info.md)

## Scope

In scope:
1. Additive IPC contract messages for trigger configuration and status (remaining time of a timed session, next schedule transition, per-limit usage versus limit, Wi-Fi state, per-trigger capability state including `unavailable`/`unsupported`), regenerated C# and TypeScript, and agent-side handlers that adapt the T091 runtime. No change to existing message meaning.
2. A Tauri/React Triggers section for the profile editor and a session start control with timer duration, following the answered `TRG-Q2` (extend/pause rules) and `TRG-Q11` (weakening checks shown according to the profile's protection level; no bypass of the protection check in the UI).
3. Status display of active triggers and truthful unavailable states, with English and Russian strings.
4. Client-side validation using the same limits as the schema; times shown in the zone defined by the answered `TRG-Q4`.

Out of scope: runtime logic (T088–T091), protection check dialogs themselves (T034 children), Android UI (T095), account sync of trigger definitions (T038 children), Linux (J1 hold). Do not rely on the WinUI application.

## Acceptance Criteria

1. `node contracts/generate.mjs --check` reports no drift and the new messages validate against the schema in agent tests; an older client not knowing the new messages still gets a defined error rather than a crash.
2. A user can create, edit, disable and delete each trigger kind supported on Windows in the UI and the stored profile validates with `node contracts/validate-profile-model.mjs`; invalid input (empty days, end equal start when disallowed by the answered `TRG-Q4`, limits out of range) is rejected with a message in both languages.
3. Starting a timed session from the UI shows decreasing remaining time driven by the agent; closing and reopening the UI shows the same session (SM-007), and an unavailable agent shows `unknown` status with refresh.
4. Editing a trigger during an active session follows the answered `TRG-Q11` for each protection level and is enforced by the agent, not only by the UI.

## Checks

- `node contracts/generate.mjs --check`; `node contracts/validate-profile-model.mjs`; `dotnet test FocusManager.Windows.slnf` on Windows for the agent handlers.
- UI unit and end-to-end test commands do not exist yet (T017 introduces the Tauri toolchain); this task must name the exact commands it adds. Manual run of the desktop UI against the agent on Windows is required for criteria 2–4.
- No Linux check (J1 hold).

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Resolve remaining device-local schedule edge cases in TRG-002 before implementing those cases.

Confirm the desktop UI file layout and area against T017 and T032 editor tasks before readiness.

## Result

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
