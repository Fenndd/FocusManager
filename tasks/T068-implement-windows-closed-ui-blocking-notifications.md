---
id: T068
title: Deliver Windows FocusManager blocking notifications when UI is closed
milestone: M8
status: planned
depends_on: ["T014", "T049", "T058"]
area: ["tasks/T068-implement-windows-closed-ui-blocking-notifications.md", "src/Windows/FocusManager.Agent/**", "src/Windows/FocusManager.Platform.Windows/**", "src/Desktop/**", "tests/Windows/**", "docs/spec/notifications.md"]
---

# T068 — Deliver Windows FocusManager blocking notifications when UI is closed

## Goal

Ensure enabled Windows FocusManager blocking notifications (`NTF-001`) and 2-second repeat suppression (`NTF-002`) continue to work in the user's Windows session when the main Tauri UI window is closed, fulfilling owner decision `K1 Q6`.

## Sources

- [Notifications specification](../docs/spec/notifications.md) (`NTF-001`, `NTF-002`)
- [Owner decision K1 Q6](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) (enabled blocking notifications must appear even when the main UI is closed; delivery in user session)
- [Owner decision E8](../docs/spec/decisions.md#e8-blocking-notifications-) (enabled by default, disableable in settings)
- [T014](T014-enable-block-notifications-with-setting.md), [T049](T049-add-windows-session-helper.md), [T058](T058-reconcile-service-design-with-owner-decisions.md)

## Scope

In scope:
1. Implement user-session notification delivery (via the Windows session helper / background tray host reconciled by `T058` and `T049`) so blocking events from the Windows agent still display FocusManager blocking notifications (`NTF-001`) when the main Tauri UI window is closed.
2. Ensure the persisted "Blocking notifications" setting from `T014` governs closed-UI delivery identically (enabled by default; disabling suppresses notifications whether the main UI is open or closed), and prevent duplicate notifications when the main UI is open.
3. Verify 2-second repeat suppression (`NTF-002`) holds consistently across applications, websites, folders, and content blocks when the main UI is closed, and keep FocusManager notifications clearly distinct from `CNT-003` suppressed app notifications.

Out of scope:
- Initial Tauri UI notification channel and settings UI (owned by `T014`).
- Hiding third-party app notifications and the **Blocked notifications** tab (`CNT-003`, owned by `T117`/`T067`).
- Android (`T070`) and Linux (`T071`, on `J1` hold) notification delivery.

## Acceptance Criteria

1. With blocking notifications enabled and the main Tauri UI window closed, blocking an application, website, or folder on Windows still produces a FocusManager notification stating what was blocked and why (`NTF-001`, `K1 Q6`).
2. With the main Tauri UI open, only one notification is produced per block event (no duplicate delivery between UI and session helper).
3. Disabling blocking notifications in settings stops notifications both when the main UI is open and when it is closed; restarting the agent/UI preserves the setting.
4. Blocking the same item again within 2 seconds does not produce a duplicate notification or log entry (`NTF-002`) regardless of whether the main UI is open or closed.
5. `docs/spec/notifications.md` reflects verified Windows `NTF-001` and `NTF-002` compliance with `K1 Q6`.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows for closed-UI event dispatch, setting enforcement, and 2-second repeat suppression.
- Run the Desktop UI test/build command established by `T017`/`T018` (not yet created in the repository; verify exact command once `T017` lands).
- Manual Windows verification: start a blocking session, close the main Tauri window, trigger app/site/folder blocks, verify notification appears and repeats within 2 seconds are suppressed; reopen UI, disable notifications, close UI again, and verify notifications stay suppressed.

## Open Questions

Requires `T058` reconciliation to confirm the exact Windows user-session notification delivery host (session helper vs resident tray component).

## Result

Not started. Created by T035. No implementation or checks have been completed.
