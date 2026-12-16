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

## Schedule, network and combination behavior (T089)

This section records how the shared evaluators and `test-vectors/trigger-schedule.json`, `trigger-network.json` and `trigger-combination.json` apply the owner answers. The original planning questions map to the answers as follows: TRG-Q4 to C3/C3.1, TRG-Q5 to C4, TRG-Q6 to C5/C6, TRG-Q7 to C6/B5, TRG-Q11 to B1/C10 and TRG-Q12 to C11. Each rule below is a direct reading of those answers unless it is listed under "Open questions (T089)".

### Schedules (TRG-002; C3, C3.1, C4)

- A schedule window has days of the week, a start and an end wall-clock time, and an explicit all-day option. Times are read in the device time zone that applies when the window is evaluated. A time zone stored on a schedule is not used (C3: no fixed profile time-zone selector).
- A window belongs to the day it starts on. Monday 22:00-06:00 runs from Monday 22:00 to Tuesday 06:00 and does not apply on Monday between 00:00 and 06:00.
- Equal start and end times describe no window. The all-day option covers the whole local day, 00:00 to 24:00, and is the only way to select a full day.
- A disabled schedule contributes nothing. All enabled windows of one profile are united: windows that overlap or touch form one continuous occurrence, which has one identity (its start instant) and one end.
- Local times convert to instants with one rule, "the earliest instant at which the device clock reads the time or later". A start that does not exist on a spring-forward day therefore begins when the clock skips past it, and only if the window is still open then; a window that lies entirely inside the skipped hour never starts. Provisional (pending owner question below): an end that does not exist ends when the clock skips past it, and a repeated end time uses its first occurrence. A repeated start time on a fall-back day uses its first occurrence, so the repeated hour never starts a second session and a window that already ended does not reopen.
- Whether a window is open is decided from the current device time alone. A window is entered only while it is open: if the clock, the process or the device skipped its start, it starts late and runs only for the part that remains. A window that is already over is skipped (C4). Moving the clock does not need extra defenses (C3), so setting it into an open window starts that window.
- A session that a window started keeps its remaining duration from that moment. The remaining wall-clock length (end instant minus start instant) becomes a protected duration and later wall-clock changes, daylight-saving changes and device time-zone changes do not change it (PROT-010). The window occurrence that ran does not start again, even if the clock is set back into it.
- After an authorized manual end, the current occurrence stays suppressed until the next occurrence begins (C5).
- A session that was lost with the process restarts only inside an open window, with the remaining part of that window. Persisting the remaining duration across restart and reboot is owned by the platform runtimes (T091, T093).

### Wi-Fi matching (TRG-005; C11)

- A network matches when its name equals the configured name exactly: the comparison is ordinal, so case, spaces and Unicode forms all matter. If an access-point list is configured, the connected access point must also be in the list (hardware addresses compare ignoring case and the `:` or `-` separator). Without a list any access point of the network matches, and roaming between access points does not interrupt the match.
- Provisional (pending owner question below): a connection that is not Wi-Fi (wired, mobile data, VPN only) or no connection means no match.
- When a match is lost, the session reason stays active for the grace period of 60 seconds and is then inactive (confirmed departure). Reconnecting inside the grace period continues the same connection. After a confirmed departure, connecting again is a new connection and starts a new occurrence, which lifts a C5 suppression.
- If the connection cannot be observed (location permission missing, observation lost, not supported) or the network name cannot be read, the result is unavailable. It is neither a match nor a departure. The grace period does not run while the observation is unavailable; it starts at the first observation that shows the network is no longer matched.
- The geofence evaluation (C12) belongs to the Android adapter (T094); it reports through the same activation contract.

### Combining activation reasons (TRG-006; C5, C6, B1, B5, C11)

- A profile has at most one session at a time. Every enabled trigger is an activation source. The profile starts a session when the first source becomes active and ends it only when no source is active any more, whatever the order of events. The session keeps its identity while sources join and leave.
- The trigger kind recorded on the session is the kind of the reason that started it. If several reasons become active together, manual comes before schedule, schedule before network or location and these before limits. The same inputs always give the same result, whatever the order in which sources report.
- A timer that ends leaves other active reasons running, and losing the Wi-Fi network leaves a timer running (C6). The remaining reasons are available to be shown.
- An authorized early end, including an emergency exit, ends the session and suppresses every reason that was active at that moment, until its next occurrence (C5): the next window, a new Wi-Fi connection after confirmed departure, or a new manual start.
- Reasons that cannot be observed never start a session. Under strict protection, a session whose reason becomes unavailable keeps that reason until departure is confirmed or the deadline passes (C11). Provisional (pending owner question below): below strict protection, an unavailable reason does not keep the session. A strict session still needs a finite deadline (B5); the combiner does not set it.
- Active profiles are read-only (B1). Removing, disabling or editing a trigger while the profile has a session is refused and changes nothing, at every protection level. After the session ends the new trigger set applies, and sources that were removed no longer count. Usage counters survive edits (C10, owned by T090).
- Several profiles whose triggers are active together are composed only by PRF-005. The combiner reports per-profile results and does not read profile rules.

### Open questions (T089)

> ❓ Question (T089, schedule time zone): the profile data model stores an optional IANA `timeZone` on each schedule trigger, while C3 says there is no fixed profile time-zone selector. The shared evaluator ignores the stored value and uses the device zone. Should the field be removed from the data model, or does it keep a meaning?
> ❓ Question (T089, all-day): P1 C3.1 requires a distinct all-day option for equal endpoints, but `ScheduleTrigger` has no such field. The evaluator takes an all-day flag in its own model and treats equal endpoints without it as an empty window. The data model needs the option, and the stored form of equal endpoints needs a decision, before the editors (T092, T095) are built.
> ❓ Question (T089, repeated and skipped hours — provisional): C3.1 says a repeated hour must not duplicate a session and a skipped start activates only when still inside the window. The rule above for a skipped or repeated end (the clock skipping past it, or its first occurrence) is a provisional worker interpretation pending owner confirmation. Is it the intended behavior, or should a repeated end use its second occurrence?
> ❓ Question (T089, unavailable below strict — provisional): C11 keeps a strict session while a network reason is unavailable. For normal, friction and password protection the combiner provisionally treats an unavailable reason as not contributing, so the session ends if it was the only reason. Should those levels also keep the session, so that revoking a permission cannot end it?
> ❓ Question (T089, wired and VPN — provisional): C11 selects a Wi-Fi network by name. A device that is connected only by wired Ethernet, mobile data or VPN is provisionally treated as not connected to the Wi-Fi network. Confirm, or decide whether a wired connection can satisfy a Wi-Fi trigger.

## Daily time budgets and launch limits (T090)

This section records how the shared engines and `test-vectors/trigger-budgets.json` and `test-vectors/trigger-launches.json` apply C7, C8, C9, C10 and B1 to TRG-003 and TRG-004. The original planning questions map as follows: TRG-Q3 to C9, TRG-Q8 to C7 and C8, TRG-Q9 to C7 (target kinds), TRG-Q10 to C8, and TRG-Q11 to C10 and B1. Items under "Open questions (T090)" are provisional.

### Daily period (C9)

- Every daily counter is kept per device calendar date (the device midnight rule of C9). The date comes from the device calendar at the moment of the usage or launch, not from elapsed time.
- Usage that crosses device midnight is split at the device midnight instant, which is found from the UTC readings, so each part is charged to the date on which it happened. A 23-hour or 25-hour local day has the same rule: the allowance is not scaled by the length of the day.
- Counters are never cleared by a clock change. Moving the clock back to an earlier date makes that date's recorded consumption active again. This restores Monday's consumed allowance after Tuesday (C9).
- Elapsed usage comes from the suspend-inclusive monotonic reading of the protected clock (PROT-010). Wall-clock changes, including daylight-saving shifts, never change measured durations.

### Time budgets (TRG-003; C7, C9, C10)

- Usage arrives as foreground intervals from a usage-event port. Each interval has a target identifier, a kind (`app`, `website` or `group`), and a start and end reading from the protected clock.
- An interval is measured only when its start and end share one boot identifier and the monotonic reading does not decrease. Other intervals count nothing and are reported as unmeasurable. Foreground time that spans a reboot therefore counts only up to the moment the platform closes the interval (provisional, see questions).
- The platform reports an interval that ends when the device sleeps, shuts down or locks. The engine does not infer sleep from the time between intervals; time between two intervals is never counted.
- Overlapping intervals of one target count once (their union). A group limit has member targets and counts the union of its members' intervals, so time in which any member is in use counts once (provisional, see questions).
- Overlap counts once whenever the overlapping intervals are delivered: in one tick, in different ticks, in either order, and across a process restart. The engine stores the spans it has already charged for each limit (per boot, because monotonic readings of different boots are not comparable) and charges a new interval only for the part outside them. A span of another boot with the same monotonic values is not overlap. The stored spans are bounded without the wall clock, so editing the clock can neither drop nor keep them (C9): a span of the current boot is dropped when it ended more than two days of monotonic time ago, and only the four most recently extended boots keep their spans. Usage delivered after its span was dropped is charged in full, which can only count more, never less; this is the limit of the rule, and it needs two days of uptime or more than four reboots between the overlapping deliveries.
- An interval drained from the port is kept for its limit until a tick has stored it. A storage failure, an exception or an unreadable row never discards it, and the next tick applies it exactly once.
- Consumption reaches the allowance: consumed equal to or greater than the allowance is exhausted, and the target is blocked immediately, including when it is already open (C7).
- Kinds that the running platform cannot measure are reported as `unsupported` and accumulate nothing. Which kinds a platform supports is given to the engine by the platform, so shared code does not decide platform support.
- Changing an allowance or the members of a limit keeps the consumed time (C10). A limit keeps its consumption while its identifier is unchanged.
- Limits do not change while a session of their profile is active (B1). The engine only reads the profile's limits when it is evaluated.

### Launch limits (TRG-004; C8, C9, C10)

- Only deliberate main-window opens count. Helper processes and technical restarts are ignored and never count or deny.
- Repeated opens of the same target are coalesced when they occur less than 10 seconds after the first open of their group (monotonic time, same boot). A coalesced repeat counts nothing and is not recorded as a denied attempt. A new group starts at the first open that is 10 seconds or more after the anchor (provisional, see questions).
- Launch N is allowed and counted; launch N+1 and later are denied. Denied attempts are recorded in their own counter for the date and never change the launch count (C8).
- The limit is reached when the launch count for the date equals the limit. While it is reached, the exhaustion report is active, so further launch attempts are blocked until the device date changes (TRG-004).
- Changing the limit keeps the counted launches (C10).

### Persistence and synchronization

- Daily counters are stored per limit identifier and device date, and the last deliberate open per limit and target is stored as the coalescing anchor. This state is device-local and is never synchronized (L2, PROT-010). No synchronized document type references it.
- A stored row that is corrupt or was written by a newer format makes its limit unavailable for that date. Such a row is left unchanged and never reset, as for timers (TRG-001). Unavailable is neither exhausted nor clear.
- One engine step per limit is one atomic read-decide-write transaction on the store: counters, anchor and charged spans are read, the decision is made and every row is written under one write lock, all together or not at all. If any row the step needs is unreadable, or storage fails, no row of that step changes.
- Two handles on the same database (two store instances or processes) therefore cannot lose each other's usage or both pass the last allowed launch: the second handle waits for the first step and reads its result. Launch events drained from the port are kept for their limit until a tick has stored them, and are decided in the order they were reported.
- The charged spans are stored in a third device-local table (schema version 7; counters and anchors are version 5) next to the counters and anchors, are deleted with the limit and are left unchanged when a row is corrupt or newer (the limit is then unavailable).

### Activation contract (T089)

- Each limit implements `IActivationSource` with kind `TimeLimit` (time budget) or `LaunchLimit` (launch limit). The report is `Active` while the limit is exhausted or reached, `Inactive` when it is not, and `Unavailable` when its stored state cannot be read.
- The contract has no reason code for limit exhaustion, so the report reason is `Unspecified`. The engine's own status carries the detail (see questions).

### Open questions (T090)

> ❓ Question (T090, group pooling — provisional): a group limit is charged with the union of its members' usage, so time in which two members are both in use counts once. C7 says "pool group usage" without saying whether simultaneous use adds up. Should the group be charged the sum of member durations instead?
> ❓ Question (T090, target-only blocking — provisional): C7 blocks only the exhausted target, but an `ActivationReport` asks the combiner to start the whole profile session (TRG-006). The contract cannot express a target-only block. Which runtime action (T091, T093) enforces the target block, and should exhaustion of a target start a session of its profile at all?
> ❓ Question (T090, reason code — provisional): `ActivationReasonCode` has no limit members, and adding them changes the T089 contract. Add `TimeLimitExhausted` and `LaunchLimitReached` in a T089 change, or keep `Unspecified`?
> ❓ Question (T090, suspend and reboot — provisional): the engine cannot see sleep inside an interval. Adapters must end intervals at sleep, shutdown and lock (T091, T093). Confirm this, or decide whether foreground time before an unreported shutdown should count.
> ❓ Question (T090, coalescing window — provisional): the window is "less than 10 seconds after the first open of the group", with no sliding extension, and the boundary at exactly 10 seconds is a new open. Confirm the boundary and anchor.
> ❓ Question (T090, denied attempts — provisional): denied attempts are coalesced like launches. G5 counts every real blocked attempt for statistics, which is a separate consumer (T036). Confirm that the launch engine's denied counter should stay coalesced.
> ❓ Question (T090, removed limits — provisional): when a limit is removed, its counters are deleted in this design. C10 says counters survive edits, and removal may or may not count as an edit. Should counters survive removal and reinstatement under the same identifier?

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
