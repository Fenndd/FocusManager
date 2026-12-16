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

## T104 clarifications (local store and aggregation)

Recorded by T104 from the owner answers [G1–G9](decisions.md#p2-statistics-and-commercial-scope) and [P5](decisions.md#p5-final-clarifications-and-session-boundary) that resolve the `S4`–`S8` questions. These clarify the requirements above; the owner text above is unchanged. The executable rules are in `test-vectors/statistics-aggregation.json`.

- **Session records (G3, G4).** Each profile session is its own record with `completed`, `endedEarly`, `emergencyExit` or `interrupted` as its outcome. Only `completed` is a success. Every outcome keeps its actual focused duration.
- **Focused time (G4).** Overall focused time is the union of all session intervals across profiles and outcomes, so overlapping sessions count once. Example: 10:00–12:00 and 11:00–13:00 give 2 h each and 3 h overall.
- **Interval used for aggregation.** A session interval starts at `startedAtUtc` and lasts `actualDurationSeconds`. Aggregation does not use `endedAtUtc` when the two disagree, so a clock edit cannot change elapsed time. See the provisional question below.
- **Day boundaries (G6, P5).** Days follow the device date. Elapsed focused time is split at device midnight. A session belongs to the day in which it completes for success and session counts.
- **Week (G6).** Weeks start on Monday. Week comparison is against the previous Monday-to-Sunday week, and day comparison is against the previous day.
- **Qualifying day (G6).** One `completed` session with an actual duration of at least 15 minutes (900 seconds) qualifies its completion day. Several short sessions on one day do not add up to a qualifying day.
- **Streaks and personal best (G6, P5).** Streak counting walks the calendar day by day through the evaluated date. A qualifying day adds one. A designated rest day without a qualifying session leaves the streak unchanged and adds no credit. Any other day without a qualifying session ends the streak. The personal best is the highest streak value reached in the whole history. Ending a streak keeps its history.
- **Blocked attempts (G5).** Every real attempt counts, including fast repeats. Re-delivering the same recorded event (same platform event identifier) does not create a second attempt.
- **Retention and deletion (P5, STAT-005).** Personal history, sessions, attempts, usage, progress and streak history have no age-based expiry. A 91-day-old session remains visible. Technical cleanup never deletes personal statistics. Only an explicit user deletion removes local statistics.

> ❓ Question (T104, interval anchor): aggregation anchors each session at `startedAtUtc` plus `actualDurationSeconds` and ignores `endedAtUtc` when they disagree. This is provisional until the owner or T105 measurement rules confirm which instant the completion day uses after a clock change.

> ❓ Question (T104, time zone): day buckets are computed with the device time zone supplied when statistics are read. Whether a zone change re-buckets earlier history, or each record keeps the zone it was made in, is not specified. Provisional: read-time zone.

> ❓ Question (T104, end-early count): `DailyProgressSummary.endedEarlySessionCount` counts `endedEarly` only. `emergencyExit` and `interrupted` are reported in their own counts. Provisional, to keep the schema field name meaning.

> ❓ Question (T104, current streak): the streak is evaluated through a caller-supplied date. A non-rest day without a qualifying session breaks the streak even when that day is still in progress. Whether an in-progress day gets a grace period is not specified.

> ❓ Question (T104, rest-day setting): rest days are passed to the calculation as a parameter. Where the user designates them (profile or preferences) is not specified; a later task owns the setting.

> ❓ Question (T104, deletion scope): the store offers only deletion of all local statistics. Per-day, per-profile or per-target deletion, and the account-deletion handover, are not specified; a later task owns them.
