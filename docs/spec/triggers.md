# Ways to start blocking (TRG)

Current owner decisions: [2026-12-14](decisions.md#oc-triggers).

Users choose the ways that suit them; a profile can have several (decision E2).

### TRG-001 Manual
The user manually starts a session under a profile — for a specified duration (timer) or until manually ended.
Ending it early depends on the protection level (`protection.md`).

Platforms: Android — planned · Windows — partial (on/off without a timer) · Linux — planned · iOS — deferred
C1. Sleep and shutdown count toward duration. Use monotonic elapsed time while running, reconcile trustworthy evidence across boot, optionally check online. A suspicious jump must not shorten protection. If elapsed time is unverifiable retain the remaining duration and explain. Waiting screens follow B3.
C2. Timer range 1 minute to 7 days. Allow extensions, with explicit confirmation for protected sessions including strict. Shortening or pausing requires the applicable early-exit check. No strict pause or ordinary early end. Offer +5, +15 and +30 minutes.

#### Timed session behavior (C1, C2; T088)

This is how the shared timer engine and `test-vectors/trigger-timers.json` apply C1 and C2:

- Within one boot, elapsed time comes only from a monotonic clock that includes sleep. Wall-clock changes, including daylight-saving shifts, never change remaining time or expiry. Remaining time is never computed from `plannedEndAtUtc` or any other wall-clock timestamp.
- Downtime after a reboot counts only when the platform reports a trusted wall clock both at the last saved checkpoint and now. A negative difference counts as zero. The same applies whenever continuity with the last checkpoint cannot be shown. Otherwise the remaining duration is kept and the timer reports unverified elapsed time so the UI can explain.
- A timer that expired while FocusManager was not running is reported once on recovery. Only a crash between reporting and saving can repeat the report, so consumers end sessions idempotently.
- Durations range from 1 minute to 7 days inclusive. Owner clarification of C2 (2026-12-14, [OC](decisions.md#oc-triggers)): the whole manual timer duration, including all extensions, cannot exceed 7 days, and elapsed time does not free capacity. For example, after 1 day of a 7-day timer, a 1-day extension is rejected. Extensions are positive. Friction, password and strict sessions need explicit confirmation to extend.
- Pausing and shortening need the applicable early-exit check: none at normal, the friction or password check at those levels. Both are refused at strict. Shortening cannot leave less than 1 minute; ending early is a separate session action.
- Resuming needs no check. A paused timer consumes no time, including across a reboot.
- Timer state is device-local and never synchronized (PROT-010). A stored timer that is unreadable or written by a newer format is kept unchanged and reported as unavailable. It is never reset or expired.

### TRG-002 Scheduled
A session starts and ends automatically according to a schedule: days of the week and time intervals
(for example, weekdays 9:00–13:00).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
C3. Schedules use the device clock and time zone. No fixed profile time-zone selector. Do not impose extra clock defenses on calendar selection. C1 applies to elapsed timers.
C4. On missed start, run only the remaining open window. Skip an expired window. C5. After authorized manual end suppress the current occurrence until the next window, genuine reconnection or re-entry.
[C3.1](decisions.md#p1-protection-and-calendar). Monday 22:00–06:00 runs into Tuesday. Offer an explicit all-day option for equal endpoints. Merge overlaps. After a clock jump start only within an open interval. A repeated hour does not start a duplicate session.

### TRG-003 Time limit
A daily time limit is set for an application, website, or group. After the limit is exhausted, they
are blocked until the end of the day (or until the limit resets).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: iOS has limits in the Screen Time API, but they work unreliably (see `platforms/ios.md`).
C9 overrides the earlier anti-reset proposal. Use midnight on the device (phone clock on Android). Reconcile counters by device date, including on clock rollback. Moving from an exhausted Monday to Tuesday and back restores Monday’s consumed allowance. No cross-device live control or requirement for a phone connection.
C7. Immediately block only the exhausted target or group, including an already open target. Pool group usage. Measure per device, foreground only, excluding minimized, background audio and locked time. Count reliably observed picture-in-picture and avoid treating video as idle solely because there is no mouse input. Website budgets require reliable active-tab measurement.
C10. Keep consumption across edits. A change from 30 to 60 minutes after using 30 leaves 30. B1 requires deactivation before changing an active profile.

### TRG-004 Launch count limit
A maximum daily launch count is set for an application; after it is reached, the application is blocked until the end of the day.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — n/a (no system mechanism)
C8. Count deliberate main-window opens or Android foreground entries. Coalesce rapid repeats over 10 seconds. Ignore helpers and technical restarts. Allow launch N, block N+1 and record denied attempts separately.

### TRG-005 Location or network
A session is active while the device is in a specified location (geofence) or connected to a specified Wi-Fi network
(for example, “at university”).

Platforms: Android — planned · Windows — planned (Wi-Fi only) · Linux — planned (Wi-Fi only) · iOS — deferred
C11. Exact Wi-Fi name by default, optional access-point binding, continuous roaming within the selected network, 60-second disconnect grace. Report unavailable on permission or observation loss. Keep strict protection until confirmed departure or deadline. Store network identifiers locally by default.
C12. Use current device location without spoof detection. Default radius 200 m, minimum 100 m, enter after one minute and exit after two. Keep coordinates local. Report unavailable if permissions or capabilities are missing. Validate on devices.
Local identifiers and coordinates are excluded from automatic account transfer. Align the future storage and sync contract before use.

### TRG-006 Combining methods
A profile can have several ways to start; the profile is active if any of them triggers.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
C6. One profile, concurrent activation reasons. Continue while any remains. Show remaining reasons. Losing Wi-Fi leaves an unexpired timer active and timer expiry leaves connected Wi-Fi active. A manual end covers the current occurrences. B5 still bounds strict sessions.
Active profiles are read-only under SM-005. A timer action changes a session only.

## Planning ownership (T033)

[T033](../../tasks/T033-plan-triggers-and-timers.md) decomposed this file into bounded tasks. This is a navigation map, not a statement of implementation status; the questions above gate the listed tasks, and Linux adapters stay on the [J1 hold](decisions.md#j1-linux-development-hold) (shared code keeps no OS APIs, no Linux task is created).

| Layer | Requirements | Task |
| --- | --- | --- |
| Shared C# — protected clock and timed/manual sessions | TRG-001, PROT-010 | [T088](../../tasks/T088-implement-shared-protected-clock-and-session-timers.md) |
| Shared C# — schedules, network matching, trigger combination | TRG-002, TRG-005, TRG-006 | [T089](../../tasks/T089-implement-shared-schedule-network-and-trigger-combination.md) |
| Shared C# — time budgets and launch-count limits | TRG-003, TRG-004 | [T090](../../tasks/T090-implement-shared-time-budget-and-launch-limit-engines.md) |
| Windows runtime and adapters | TRG-001–TRG-006 (Wi-Fi only for TRG-005) | [T091](../../tasks/T091-implement-windows-trigger-runtime-and-adapters.md) |
| Desktop UI and IPC | TRG-001–TRG-006 (Wi-Fi only for TRG-005) | [T092](../../tasks/T092-implement-desktop-trigger-editors-and-status.md) |
| Android runtime (Kotlin, vectors) | TRG-001–TRG-004, TRG-006 | [T093](../../tasks/T093-implement-android-trigger-runtime.md) |
| Android usage, launch, Wi-Fi and geofence adapters | TRG-003–TRG-005 | [T094](../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) |
| Android trigger editors | TRG-001–TRG-006 | [T095](../../tasks/T095-implement-android-trigger-editors.md) |
