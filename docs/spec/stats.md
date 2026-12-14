# User statistics (STAT)

Detailed statistics that show the user their progress (decisions D4, E9).
Technical analytics for the developer are separate, in `telemetry.md`.

### STAT-001 Usage time
Time spent in applications and on websites by day and week, with charts and comparisons against previous periods.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred (system report only, no access to data)
> ❓ Question (T036 S1): is usage time recorded (a) only while a profile session is active, or (b) continuously whenever the
> device is in use, as in StayFree-style trackers? The choice changes permissions, battery cost and what the local database
> holds; either way the data stays on the device and out of telemetry (`telemetry.md`, TEL-004). Gates T104–T108.
> ❓ Question (T036 S2): what counts as time "in" an application: foreground time only? Is idle time, a locked screen, a
> switched-off display or a sleeping device excluded, and after what idle threshold? Gates the collection tasks T105 and T107.
> ❓ Question (T036 S3): how is time on websites observed and at what granularity? The Windows agent currently applies browser
> policies and does not read page addresses; Android address-bar reading and VPN/DNS filtering are still under research
> ([T044](../../tasks/T044-research-android-site-filtering.md)). Should website time be (a) required on every primary platform,
> (b) provided only where an accepted, privacy-reviewed mechanism exists, or (c) limited to host names rather than full
> addresses? Until answered, website usage time has no collection task and applications are the only STAT-001 usage target.
> ❓ Question (T036 S4): which day boundary and week start define "by day and week": device-local midnight? Monday, Sunday or the
> locale default? How are time-zone changes, daylight-saving shifts and system-clock changes handled (compare the
> emergency-exit reset question in [protection.md](protection.md#prot-005-emergency-exit))? Gates T104 and every consumer.

### STAT-002 Session history
A list of sessions: profile, planned and actual duration, whether the session
was completed in full or ended early.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T036 S5): define the recorded outcome of a session. The data model offers `completed`, `endedEarly`,
> `emergencyExit` and `interrupted` ([schema](../../contracts/profile-data-model.schema.json)). What is "completed in full" for a
> session with no planned duration (manual open-ended)? Is a session cut off by a crash, reboot or device shutdown
> `interrupted`, and does it count toward focused time and streaks? Is there one history entry per profile when several
> profiles are active at once (PRF-005), or one per combined period? Gates T104, T105 and T107.

### STAT-003 Attempts to open blocked items
How many times and what the user tried to open during sessions.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T036 S6): what is one "attempt"? Is every blocked event counted, or are repeats of the same target within a short
> window merged (notification repeat suppression, NTF-002, is a separate rule)? Windows blocks websites through browser
> policies, so the agent cannot observe blocked website attempts there; should STAT-003 on Windows cover applications and
> folders only, with that limit shown to the user, or is a new observation mechanism required? Gates T104, T105 and T107.

### STAT-004 Progress
Aggregate progress metrics: total focused work time, streaks of days with completed
sessions. A foundation for gamification (the “Gamification” direction in `product.md`).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T036 S7): define "total focused work time" and "streak". Is focused time the actual duration of completed
> sessions only, or of every session that ran (including ended early / emergency exit)? Is overlapping time of simultaneous
> profiles counted once? A day extends a streak when it has at least one completed session: is a minimum duration required, to
> which day does a session crossing midnight belong, and may a streak survive a missed day (grace)? Gates T104.
> ❓ Question (T036 S10): achievements and exam mode are named in `product.md` (A3 options a and f) but have no defined
> behavior. Which achievements exist, what earns them, where are they shown, and what does exam mode change? No task is
> created for them; daily streaks (STAT-004) are the only gamification rule specified.

### STAT-005 Where statistics are stored
Statistics are stored on the device. When synchronization is enabled, they are combined across all the user's
devices (`sync.md`).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T036 S8): retention and user control of local statistics. How long are daily and per-session records kept? Can
> the user clear statistics, and may statistics collection be switched off? Windows data is per user (K1 Q2). When an account
> exists, does clearing propagate to the cloud copy? Gates T104 and the UI tasks T106/T108.
> ❓ Question (T036 S9): the data model carries application names/paths and site hosts inside synchronized statistics. May those
> targets be stored in the user's own cloud account (this is user data, not telemetry; TEL-004 and M1 forbid using them for
> analytics or data sale), or should synchronized statistics hold only totals? Owned by T037/T038; it does not gate the
> local-only tasks T104–T108, which must keep all statistics on the device.
