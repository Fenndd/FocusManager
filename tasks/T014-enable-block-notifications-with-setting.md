---
id: T014
title: Enable configurable blocking notifications
milestone: M2
status: planned
depends_on: ["T016", "T017"]
area: ["contracts/**", "src/Windows/FocusManager.Agent/**", "src/Desktop/**", "tests/Windows/**", "docs/spec/notifications.md"]
---

# T014 — Enable configurable blocking notifications

## Goal

Show blocking notifications by default through the desktop UI, with a persisted off switch and repeat suppression.

## Sources

Legacy classification: type `change`; platform `windows`; priority `medium`.

Requirement identifiers: `NTF-001`, `NTF-002`.

Legacy ADR associations: ADR-0007.

[Notification requirements](../docs/spec/notifications.md) and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

NTF-001 / decision E8 enables notifications by default and lets users disable them in settings. The agent currently registers `SilentNotifier` and has no setting. As tray/UI move to Tauri (T016, T017), the UI shows notifications and the agent emits IPC blocking events.

## Scope

In scope:
1. Add an agent-to-UI “blocked” event with a contract in `contracts/`.
2. Show system notifications in the UI; persist a local “Blocking notifications” setting, enabled by default.
3. Suppress repeats (NTF-002) for applications and sites as well as folders.

Out of scope: Linux and Android delivery tasks are created through T035; T020 provides host/IPC only.

Planning note (T027, 2026-11-18; reconciled by T058 on 2026-12-11, from proposed ADR-0009; not accepted): the reserved event framing (`kind`, `requestId`) comes from T047 (through T017, which depends on it), and this task delivers the subscription, the `Blocked` event, the UI notification channel, and the persisted "Blocking notifications" setting. Under confirmed owner decision `K1 Q6`, enabled blocking notifications must still be delivered when the main Tauri UI window is closed; closed-UI user-session delivery (via `FocusManager.SessionHelper` without duplicate notifications when the UI is open) is assigned to [T068](T068-implement-windows-closed-ui-blocking-notifications.md).

## Acceptance Criteria

1. Application and folder blocking produce notifications; turning off the setting disables them.
2. Windows NTF-001 and NTF-002 statuses are `done`.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows for agent event and repeat-suppression behavior.
- Run the desktop test command documented by T017; that command is not established yet.
- Manually block an application and folder, change the setting, restart the UI, and verify persistence and repeat suppression for applications, sites, and folders.
- Inspect Windows notification requirement statuses.

## Open Questions

None for product scope: `K1 Q6` is confirmed (enabled blocking notifications must appear even when the main UI is closed; closed-UI delivery is tracked in [T068](T068-implement-windows-closed-ui-blocking-notifications.md)). Implementation remains gated by ADR-0009 acceptance (`T027`), `T016`, and `T017`.

## Result

Not started. No implementation or checks have been completed for this task.
