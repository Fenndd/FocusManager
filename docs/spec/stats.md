# User statistics (STAT)

Detailed statistics that show the user their progress (decisions D4, E9).
Technical analytics for the developer are separate, in `telemetry.md`.

### STAT-001 Usage time
Time spent in applications and on websites by day and week, with charts and comparisons against previous periods.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred (system report only, no access to data)
[P2 G1/G2](decisions.md#p2-statistics-and-commercial-scope). Measure continuously while the device is used, including outside focus sessions, subject to permissions and applicable requirements. Surface unavailable measurement separately from zero use. Personal statistics do not confer permission to send technical or commercial data.

Measurement for S2/S3 under P5: reuse C7 foreground time and lock rules, exclude idle intervals after five minutes unless verified media is playing, count a host only for a reliably observed active tab. Otherwise show browser usage without inferred site time. Track day boundaries by device date, Monday week start and elapsed time independently of clock edits.

### STAT-002 Session history
A list of sessions: profile, planned and actual duration, whether the session
was completed in full or ended early.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
G3/G4. Record one session per profile. Timer or schedule expiry and ordinary completion of an open-ended manual session are `completed`. Distinguish `endedEarly`, `emergencyExit` and `interrupted` (irrecoverable loss). Successful recovery continues the same session. Preserve actual time across outcomes. Union intervals for combined focus time. Two sessions 10–12 and 11–13 yield two hours each and three overall.

### STAT-003 Attempts to open blocked items
How many times and what the user tried to open during sessions.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
G5. Count every genuine blocked attempt. Ten deliberate attempts in ten seconds count as ten. Retrying delivery of one recorded event does not create another attempt. The launch-limit coalescing rule in C8 has no effect on STAT-003.

### STAT-004 Progress
Aggregate progress metrics: total focused work time, streaks of days with completed
sessions. A foundation for gamification (the “Gamification” direction in `product.md`).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
G6. A successful session lasting at least 15 minutes qualifies its completion day. Split elapsed totals at device midnight. An unqualified ordinary day breaks the streak. Track the best streak. Provide a rest-day setting from initial delivery. A designated rest day preserves the streak. Scoring under P5: a rest day without a qualifying session adds no credit, a qualifying session adds one day even on a rest day.

G7. Provide a broad set of achievements without exam mode. See [candidate catalog](../planning/achievements.md).

### STAT-005 Where statistics are stored
Statistics are stored on the device. When synchronization is enabled, they are combined across all the user's
devices (`sync.md`).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
[P5](decisions.md#p5-final-clarifications-and-session-boundary) resolves G8/G9 and H6.1. Preserve usage history, session records, attempts, totals, personal bests, streak history and earned achievements without automatic expiry. The end of a streak changes its current value without erasing its history. A 91-day-old session remains visible. Technical log rotation does not affect personal records. Respect explicit deletion and mandatory limits. Account deletion covers associated statistics and achievements. Offline copies must not repopulate deleted account data.

T104 through T108 are local only. T037 owns synchronization of totals, outcomes, progress, attempts, profile names/IDs and eligible application and domain history under [SYNC-003](sync.md#sync-003-free-synchronization). Exclude raw URLs, local paths, queries and notifications from statistical uploads.
