# FocusManager notifications (NTF)

Notifications displayed by FocusManager itself. Hiding other applications' notifications — CNT-003.

### NTF-001 Blocking notification
When something is blocked, the user receives a notification stating what was blocked and why.
Notifications are enabled by default and can be disabled in settings (decision E8).

Platforms: Android — planned · Windows — partial · Linux — planned · iOS — deferred
Note: on Windows, a tray icon notification exists (`TrayNotifier`), but the agent
registers `SilentNotifier` — notifications are disabled and there is no setting. A task of type `change` is required.
Owner decision [K1 Q6](decisions.md#k1-windows-service-and-session-behavior), 2026-11-18: when enabled,
blocking notifications must also appear with the main UI closed. Closing the main window does not disable
notification delivery or enforcement. Delivery is implemented in the user's session; the mechanism is not
established by this decision alone.
Planning pointers (T035): Windows UI/settings foundation [T014](../../tasks/T014-enable-block-notifications-with-setting.md) and closed-UI user-session delivery [T068](../../tasks/T068-implement-windows-closed-ui-blocking-notifications.md); Android [T070](../../tasks/T070-implement-android-notifications-and-blocked-inbox.md); Linux [T071](../../tasks/T071-implement-linux-content-and-notification-controls.md) (conserved on [J1](decisions.md#j1-linux-development-hold) hold).

### NTF-002 Suppressing repeats
Blocking the same item again within 2 seconds does not produce another notification/log entry.

Platforms: Android — planned · Windows — partial (folders only) · Linux — planned · iOS — deferred
