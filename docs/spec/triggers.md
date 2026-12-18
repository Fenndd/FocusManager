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

Platforms: Android — partial · Windows — planned · Linux — planned · iOS — deferred
Android: finite schedule windows are reconciled on resumed entry; a private inexact wake can recheck an existing schedule-only lease for expiry. Background start and native alarm delivery are not verified. See [T093](../../tasks/T093-implement-android-trigger-runtime.md).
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
C8. Count deliberate main-window opens or Android foreground entries. Count every separate deliberate open ([Q1](decisions.md#q1-limits-and-triggers)); only redelivery of the same captured attempt ID is deduplicated. Ignore helpers and technical restarts. Allow launch N, block N+1 and record denied attempts separately.

### TRG-005 Location or network
A session is active while the device is in a specified location (geofence) or connected to a specified Wi-Fi network
(for example, “at university”).

Platforms: Android — planned · Windows — planned (Wi-Fi only) · Linux — planned (Wi-Fi only) · iOS — deferred
C11. Exact Wi-Fi name by default, optional access-point binding, continuous roaming within the selected network, 60-second disconnect grace. Report unavailable on permission or observation loss. At friction, password and strict, preserve only an already-running session that the network reason supported, until confirmed departure or the existing deadline (Q1). Store network identifiers locally by default.
C12. Use current device location without spoof detection. Default radius 200 m, minimum 100 m, enter after one minute and exit after two. Keep coordinates local. Report unavailable if permissions or capabilities are missing. Validate on devices.
Local identifiers and coordinates are excluded from automatic account transfer. Align the future storage and sync contract before use.

### TRG-006 Combining methods
A profile can have several session-starting reasons; it is active while any of them applies. Under Q1 a daily usage or launch limit blocks only its own targets and does not compose as a session reason.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
C6. One profile, concurrent activation reasons. Continue while any remains. Show remaining reasons. Losing Wi-Fi leaves an unexpired timer active and timer expiry leaves connected Wi-Fi active. A manual end covers the current occurrences. B5 still bounds strict sessions.
Active profiles are read-only under SM-005. A timer action changes a session only.

## Schedule, network and combination behavior (T089)

This section records how the shared evaluators and `test-vectors/trigger-schedule.json`, `trigger-network.json` and `trigger-combination.json` apply the owner answers. The original planning questions map to the answers as follows: TRG-Q4 to C3/C3.1, TRG-Q5 to C4, TRG-Q6 to C5/C6, TRG-Q7 to C6/B5, TRG-Q11 to B1/C10 and TRG-Q12 to C11. Each rule below is a direct reading of those answers unless it is listed under "Open questions (T089)".

### Schedules (TRG-002; C3, C3.1, C4)

- A schedule window has days of the week, a start and an end wall-clock time, and an explicit all-day option. Times are read in the device time zone that applies when the window is evaluated. A time zone stored on a schedule is not used (C3: no fixed profile time-zone selector).
- A window belongs to the day it starts on. Monday 22:00-06:00 runs from Monday 22:00 to Tuesday 06:00 and does not apply on Monday between 00:00 and 06:00.
- Equal start and end times describe no window. The all-day option covers the whole local day, 00:00 to 24:00, and is the only way to select a full day.
- A disabled schedule contributes nothing. All enabled windows of one profile are united: windows that overlap or touch form one continuous occurrence, which has one identity (its start instant) and one end.
- Local times convert to instants with one rule, "the earliest instant at which the device clock reads the time or later". A start that does not exist on a spring-forward day therefore begins when the clock skips past it, and only if the window is still open then; a window that lies entirely inside the skipped hour never starts. Under Q1, a skipped end closes when the clock first skips past it and a repeated end closes at its first occurrence. A repeated start time on a fall-back day uses its first occurrence, so the repeated hour never starts a second session and a window that already ended does not reopen.
- Whether a window is open is decided from the current device time alone. A window is entered only while it is open: if the clock, the process or the device skipped its start, it starts late and runs only for the part that remains. A window that is already over is skipped (C4). Moving the clock does not need extra defenses (C3), so setting it into an open window starts that window.
- A session that a window started keeps its remaining duration from that moment. The remaining wall-clock length (end instant minus start instant) becomes a protected duration and later wall-clock changes, daylight-saving changes and device time-zone changes do not change it (PROT-010). The window occurrence that ran does not start again, even if the clock is set back into it.
- After an authorized manual end, the current occurrence stays suppressed until the next occurrence begins (C5).
- A session that was lost with the process restarts only inside an open window, with the remaining part of that window. Persisting the remaining duration across restart and reboot is owned by the platform runtimes (T091, T093).

### Wi-Fi matching (TRG-005; C11)

- A network matches when its name equals the configured name exactly: the comparison is ordinal, so case, spaces and Unicode forms all matter. If an access-point list is configured, the connected access point must also be in the list (hardware addresses compare ignoring case and the `:` or `-` separator). Without a list any access point of the network matches, and roaming between access points does not interrupt the match.
- Ethernet-only, mobile-only, VPN-only and a confirmed disconnect never match a Wi-Fi trigger (Q1). A disconnect grace may hold an existing reason, but it never starts a session.
- When a match is lost, the session reason stays active for the grace period of 60 seconds and is then inactive (confirmed departure). Reconnecting inside the grace period continues the same connection. After a confirmed departure, connecting again is a new connection and starts a new occurrence, which lifts a C5 suppression.
- If the connection cannot be observed (location permission missing, observation lost, not supported) or the network name or a required access-point identifier cannot be read, the result is unavailable. It is neither a match nor a departure. The grace period starts at the first observation that confirms the match was lost. Unavailability neither starts grace nor pauses, restarts or widens an existing grace. At its original protected deadline that reason is cleared, even if the current network is still unreadable; this is expiry of the earlier confirmed loss, not a new departure inferred from missing data.
- The geofence evaluation (C12) belongs to the Android adapter (T094); it reports through the same activation contract.

### Combining activation reasons (TRG-006; C5, C6, B1, B5, C11)

- A profile has at most one session at a time. Every enabled trigger is an activation source. The profile starts a session when the first source becomes active and ends it only when no source is active any more, whatever the order of events. The session keeps its identity while sources join and leave.
- The trigger kind recorded on the session is the kind of the reason that started it. If several reasons become active together, manual comes before schedule, schedule before network or location and these before limits. The same inputs always give the same result, whatever the order in which sources report.
- A timer that ends leaves other active reasons running, and losing the Wi-Fi network leaves a timer running (C6). The remaining reasons are available to be shown.
- An authorized early end, including an emergency exit, ends the session and suppresses every reason that was active at that moment, until its next occurrence (C5): the next window, a new Wi-Fi connection after confirmed departure, or a new manual start.
- An unavailable network/location reason holds only the running friction, password or strict session it already supported. An unknown source never starts or revives a session, changes its trigger kind, or extends a known deadline. An explicit different occurrence cannot keep the previously owned reason; a missing identifier is not evidence of a match or of a new occurrence. At normal, the session ends if no other reason remains. Suppression and independent manual reasons remain in force. A strict session still needs a finite deadline (B5); the combiner does not set, replace or extend it.
- Active profiles are read-only (B1). Removing, disabling or editing a trigger while the profile has a session is refused and changes nothing, at every protection level. After the session ends the new trigger set applies, and sources that were removed no longer count. Usage counters survive edits (C10, owned by T090).
- Several profiles whose triggers are active together are composed only by PRF-005. The combiner reports per-profile results and does not read profile rules.

### Owner answers (T089)

The T089 questions were answered on 2026-12-16 ([Q1](decisions.md#q1-limits-and-triggers)): minimum Windows 10 22H2 (19045) and Windows 11 for IANA identifiers; remove the per-schedule `timeZone` field; add an explicit all-day option and reject equal endpoints without it; a skipped or repeated end uses its first occurrence; an unavailable network reason keeps the session at friction and password as at strict; wired, mobile data or VPN never satisfy a Wi-Fi trigger. Implementation and evidence are tracked by [T150](../../tasks/T150-apply-owner-answers-to-schedules-and-combination.md).

## Daily time budgets and launch limits (T090)

These rules apply C7–C10 and the owner's [Q1 answers](decisions.md#q1-limits-and-triggers). Profiles retain their own policies; a budget/launch rule does not activate a profile. Actual measurement, foreground control and enforcing a targeted block are platform work (T091, T093, T094).

### Owner answers (T090)

The owner-approved Q1 behavior below supersedes the former rule-owned counters and coalescing in T090. [T149](../../tasks/T149-apply-owner-answers-to-limit-engines.md) changes the shared engine and storage, not the platform adapters.

### Foreground time and device dates

- A usage observation carries a canonical typed app or website identity, start and end clock readings, and the zone captured for that observation. Measure only a positive monotonic interval in one identified boot with wall readings for date attribution. Adapters close intervals at sleep, lock or ordered shutdown, and use a new capture context after a zone change. Unclosed time across an unexpected shutdown is not counted. Do not infer use, including sleep, from a gap between intervals.
- Charge the date on which use was recorded, splitting at device midnight. DST does not scale the allowance. A backwards-wall interval follows the end-date fallback in the device calendar rule, but measured duration still comes from the protected monotonic clock. Moving the clock or time zone does not rewrite saved dates; returning to an earlier date restores that date's history (C9).
- Store dated half-open monotonic spans keyed by target and boot regardless of configured limits, compacting overlap and touching spans. Replayed overlapping time does not count again. Separate boots are disjoint, even if monotonic numbers match. The date assigned to a charged span does not change on replay.
- A single-target rule reads that target's history. A group rule unions the dated spans of all current members per boot and sums the resulting durations; overlap costs once, not once per app. A new member's previously observed usage is eligible without fabricating a group history. Removing or editing a rule changes the policy, not the history.
- A limit is exhausted at its allowance or above. Exhaustion blocks only the individual target or exactly the group's configured members. Independent applicable blocks are additive in scope: an individual exhausted rule cannot block another member when the group remains below its allowance. Unsupported target kinds remain unsupported, not measured by guesswork.

### Deliberate opens

- Attribute a deliberate attempt to its captured device date. Every separate open has a unique opaque event ID, even at the same clock reading as another attempt. Re-delivery of that same ID is the same decision, not a new event; no time-based coalescing. Helpers and technical restarts are ignored.
- Store admitted launches and denied attempts separately, once per application and date. An admitted open counts even without a configured limit; N is allowed and N+1 is separately denied. A known target-only block can also record a denial without charging an admitted launch. Multiple launch limits on one app use the strictest, not multiple charges. Adding, relaxing or removing a limit neither erases nor reassigns previous counts.

### Persistence and compatibility

- Target geometry, launch counts and opaque receipt IDs are device-local. Compact exact spans but keep the historical geometry needed to restore a previously recorded device date. Do not apply the old two-day/four-boot pruning rule to live target history. No raw window, tab or process stream is retained or synchronized.
- Each ledger step runs under a single SQLite write transaction; receipt and counters change together. Failed writes are retried without losing retained observations. Unreadable/newer history cannot be overwritten by routine accounting and is neither exhausted nor a fresh allowance.
- Migration v10 leaves the old v7 limit-owned counters, anchors and coverage intact. A unique attributable legacy app launch series can carry forward without summing overlapping opaque series. Old time coverage lacks member provenance, so a group union must never be copied into every individual target. If archived evidence is nonzero but cannot be attributed exactly, the affected limit is unavailable unless new exact usage by itself proves exhaustion, rather than relabelling the legacy pool or silently resetting the allowance. Missing historical events that were never recorded or were previously coalesced cannot be recreated.

### Activation boundary

- Limits publish a target-only effect and exact target set with the reason codes TimeLimitExhausted or LaunchLimitReached. The session combiner ignores limit sources as profile reasons even if an old caller labels one Active. Limit exhaustion applies none of the profile's other rules and never starts or holds a profile session. Closing the already-open target or denying the actual launch remains adapter work.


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
