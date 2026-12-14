# Ways to start blocking (TRG)

Users choose the ways that suit them; a profile can have several (decision E2).

### TRG-001 Manual
The user manually starts a session under a profile — for a specified duration (timer) or until manually ended.
Ending it early depends on the protection level (`protection.md`).

Platforms: Android — planned · Windows — partial (on/off without a timer) · Linux — planned · iOS — deferred
> ❓ Question (T033, TRG-Q1): how is a timed session's elapsed time defined across suspend, hibernation, power-off and reboot (PROT-010)? A monotonic clock cannot be adjusted by the user, but it generally restarts at boot, may or may not advance during sleep depending on the source, and no unadjustable time reference exists while the device is off and offline (L2 requires local timers to work offline). Options, not decisions: (a) time spent off counts, measured by a wall-clock reference accepted only when plausible; (b) powered-off time does not count and the timer resumes after boot; (c) a trusted network time reference is used when reachable, with (a) or (b) as the offline fallback. State separately whether sleep/suspend time counts. Whatever is chosen must keep "changing the system clock does not shorten a session" (PROT-010). Gates T088 and the platform clock adapters (T091, T093).
> ❓ Question (T033, TRG-Q2): may an active timed session be extended, paused or restarted, and what is the maximum duration? The profile format currently bounds a default timer to 1–10080 minutes; that bound is a data-format limit, not an owner decision. Shortening or ending early follows the protection level (PROT-006); whether extending is always allowed is not specified. Gates T088, T092, T095.

### TRG-002 Scheduled
A session starts and ends automatically according to a schedule: days of the week and time intervals
(for example, weekdays 9:00–13:00).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T033, TRG-Q4): which clock and time zone define a schedule? The profile format stores 24-hour local wall-clock times with an optional IANA time zone (null = device zone). Define: (a) device zone versus the profile's own zone after the user travels or changes zones; (b) daylight-saving transitions (a nonexistent local time in spring, a repeated hour in autumn — start late, skip, or run by elapsed time); (c) a window whose end is not after its start (overnight, or equal times) and which weekday owns it; (d) overlapping schedules in one profile; (e) whether protection against clock changes (PROT-010) must also cover a schedule's start — wall-clock schedules can be avoided by setting the clock before a window starts — or only the duration of an already-started session. Gates T089.
> ❓ Question (T033, TRG-Q5): what happens when a scheduled start or end is missed because the device is off, asleep, the user is not logged in (Windows), or the app/service is not running? Options, not decisions: start on recovery if the window is still open, skip the window, or start at next login/launch. Also decide whether such a late start is treated as a fresh session start (SM-003 snapshot) or as recovery of an active session (SM-002, K1 Q5); [ADR-0009 D8.1](../architecture/decisions/0009-windows-service-and-user-session-boundary.md#d81-active-rule-recovery-sweep-versus-initial-session-start-k1-q5-sm-002-sm-003) is Proposed and does not answer this. Gates T089, T091, T093.
> ❓ Question (T033, TRG-Q6): when a user ends a schedule-started session early (permitted by the protection level), does the same window start again, stay off until its next occurrence, or is the schedule disabled? The same question applies to sessions started by other triggers while their condition still holds (still on the Wi-Fi network, limit still exhausted). Gates T089 and the platform tasks.

### TRG-003 Time limit
A daily time limit is set for an application, website, or group. After the limit is exhausted, they
are blocked until the end of the day (or until the limit resets).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: iOS has limits in the Screen Time API, but they work unreliably (see `platforms/ios.md`).
> ❓ Question (T033, TRG-Q3): what is "the end of the day" for daily limits (TRG-003, TRG-004)? Define the reset instant (local midnight or a configurable hour), the time zone used (device zone, and what happens when it changes), 23- and 25-hour days at daylight-saving changes, and whether PROT-010 clock-change resistance applies to limit resets (otherwise moving the clock forward a day resets a limit). Keep consistent with the open daily-reset question for emergency exit in [PROT-005](protection.md#prot-005-emergency-exit) (owned by T034). Gates T090.
> ❓ Question (T033, TRG-Q8): when a limit is exhausted, what is blocked — only the limited target, or the whole profile as an active session (the profile format records trigger kinds on sessions)? Is an already-running instance of the target ended immediately, or only new launches blocked as in [SM-003](study-mode.md#sm-003-already-open-items-are-not-blocked)? Also state how this interacts with other active profiles (PRF-005 composition). Gates T090 and the platform tasks.
> ❓ Question (T033, TRG-Q9; updated with T030): what counts as used time, and which targets are supported? Define foreground-only versus screen-on/background audio, multi-window and picture-in-picture, and desktop idle time. The profile format allows `app`, `website` and `group` targets, but no group concept is specified, Windows has no specified way to measure per-website time, and Android `UsageStatsManager` (`T030` / proposed `ADR-0014`) tracks package-level foreground time only (not per-website time). Decide whether website/group limits are supported per platform (report unsupported ones truthfully rather than silently ignoring them) and whether usage is per device or combined across the account's devices (L2 forbids cross-device live session control and requires local offline function). Gates T090, T091, T094.

### TRG-004 Launch count limit
A maximum daily launch count is set for an application; after it is reached, the application is blocked until the end of the day.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — n/a (no system mechanism)
> ❓ Question (T033, TRG-Q10): what is a "launch"? Define it per platform (a new process on desktop, including relaunch after crash and child or helper processes; on Android a cold start versus returning an existing task to the foreground), whether an attempt that is blocked because the limit is reached is counted, and whether the Nth launch is allowed and the (N+1)th blocked. The reset day follows TRG-Q3 and the effect of reaching the limit follows TRG-Q8. Gates T090, T091, T094.

### TRG-005 Location or network
A session is active while the device is in a specified location (geofence) or connected to a specified Wi-Fi network
(for example, “at university”).

Platforms: Android — planned · Windows — planned (Wi-Fi only) · Linux — planned (Wi-Fi only) · iOS — deferred
> ❓ Question (T033, TRG-Q12; updated with T030): how is a Wi-Fi network identified and when does the session end? Define SSID-only versus also the access-point identifier, comparison rules (case, Unicode normalization, hidden networks), what to do when different networks share an SSID, how brief disconnects are treated (grace period before ending), and the behavior when the device uses wired Ethernet or a VPN. Also note `T030` / proposed `ADR-0014` found Android `WifiInfo.getSSID()` / `NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` may require `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` on API 33–36 (to be verified empirically in `T094`). Also define how a session that ends because the user left or disabled the network interacts with the protection level: for the strict level ("cannot be ended before its scheduled end", PROT-001) a network-defined session has no scheduled end. Gates T089, T091, T094.
> ❓ Question (T033, TRG-Q13; updated with T030): which geofence parameters and fallbacks apply on Android? Define the minimum radius and accuracy, enter/exit delay or hysteresis, behavior when location permission, background location or location services are unavailable (report the trigger as unavailable rather than assuming inside or outside), behavior on devices without Google Play services (`T030` / proposed `ADR-0014` recommends `GeofencingClient` `>= 100 m` on GMS and reporting `unavailable` on non-GMS unless `LocationManager.addProximityAlert` is explicitly chosen), and the stance on mock locations. Background location is subject to Google Play declaration, video, and policy review (K2 applies per purpose). Gates T094, T095.
> ❓ Question (T033, TRG-Q14; updated with T030): may Wi-Fi names and geofence coordinates, which are precise personal location data, be synchronized to the account (the current profile format places them in the synchronized profile document, and Play's Background Location / Data Safety disclosures in `T030` apply), or must they stay device-local? Their consent, retention and telemetry exclusion also need an owner statement under [TEL-004](telemetry.md). Gates T094, T095 and any sync of trigger definitions.

### TRG-006 Combining methods
A profile can have several ways to start; the profile is active if any of them triggers.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T033, TRG-Q7): how do several active triggers of one profile form a session? Options, not decisions: one session per profile with a set of activation reasons that ends when all reasons clear, or one session per trigger. Also define what the protection-level "scheduled end" means when the reasons are open-ended (manual without timer, Wi-Fi, geofence, limit) or overlap with a schedule, and what the user sees when a manual end leaves another trigger still active (see TRG-Q6). Multiple profiles continue to combine under PRF-005. Gates T089 and every platform task.
> ❓ Question (T033, TRG-Q11): what happens to counters and active sessions when a trigger is edited, disabled or deleted — for example raising a daily limit after it is exhausted, shortening a schedule, or removing a Wi-Fi trigger during its session? Decide whether these count as weakening protection under PROT-006 (a check at the profile's level; impossible at strict while the session is active) and whether counters reset or carry over. Gates T089, T090, T092, T095.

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
