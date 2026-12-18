---
id: T104
title: Implement shared local statistics store and aggregation rules
milestone: M9
status: done
depends_on: ["T021", "T022", "T029"]
area: ["tasks/T104-implement-shared-local-statistics-store-and-aggregation.md", "docs/spec/stats.md", "test-vectors/statistics-aggregation.json", "test-vectors/README.md", "src/Shared/FocusManager.Core/Statistics/**", "src/Shared/FocusManager.Persistence.Sqlite/Statistics/**", "tests/Shared/FocusManager.Core.Tests/Statistics/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Statistics/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/FocusManager.Persistence.Sqlite.Tests.csproj"]
---

# T104 — Implement shared local statistics store and aggregation rules

## Goal

Provide the desktop-shared, offline, device-local statistics model: recorder and reader ports in Core, SQLite tables, and the day/week, comparison, session-outcome, attempt, focused-time and streak aggregation rules, with shared vectors that Android can also run.

## Sources

- [Statistics specification](../docs/spec/stats.md) (`STAT-001`–`STAT-005`) and its original `T036 S1`–`S10` questions
- [Profile data model and sync format](../docs/architecture/profile-data-model-and-sync.md) and [schema](../contracts/profile-data-model.schema.json) (`StatisticsDocument`, `UsageEntry`, `SessionHistoryEntry`, `BlockedAttemptEntry`, `DailyProgressSummary`; example `contracts/examples/profile-model/valid/statistics-daily-windows.json`)
- [Telemetry specification](../docs/spec/telemetry.md) (`TEL-004`; statistics are not telemetry) and [owner decisions](../docs/spec/decisions.md) `E9`, `K1` Q2 (per-user data), `L2` (offline, independent sessions), `M1`
- [Architecture placement rules](../docs/architecture/README.md), [test-vector rules](../test-vectors/README.md), [T036](T036-plan-statistics-and-progress.md)
- Storage and migration mechanism established by [T029](T029-migrate-whitelists-to-profiles.md)

## Scope

Prerequisite check (`T022` is `done`): `T104` does not consume `T022`'s Linux-host execution item, which moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1); all shared vector conventions and Windows/shared checks in `T022` are verified.

In scope:
1. Record the owner answers to `T036 S4`–`S8` in `docs/spec/stats.md` as clarifications next to the requirements (do not rewrite existing owner text). Add `statistics-aggregation.json` (and its `README.md` suite entry) covering day and week bucketing at the answered boundaries, previous-period comparison (day against the previous day, week against the previous week), session-outcome mapping, blocked-attempt counting, focused time, and streaks (consecutive days, gap, several sessions in one day, midnight crossing).
2. Add Core models and ports under `FocusManager.Core/Statistics` (an `IStatisticsRecorder` for usage, session and blocked-attempt events and an `IStatisticsReader` for day/week usage, history, attempts and progress) with pure aggregation logic and no OS or network APIs.
3. Add SQLite tables and a versioned migration under `FocusManager.Persistence.Sqlite/Statistics`, registered through the migration entry point named in the T029 Result (add that single file to this task's area as a recorded planning change when T029 closes). Include the per-device daily bucket mapping to the `StatisticsDocument` shape (`bucketId` = `{date}_{deviceId}`) as a local read/export function only.
4. Apply the answered retention/clear behavior (`S8`) in the store.

Out of scope: platform collection (T105, T107), IPC and UI (T106, T108), cloud upload and cross-device merging (T037/T038, M10), achievement awards (T124), telemetry (T072–T077) and Linux behavior (J1 hold; pure Unix-style fixtures are allowed only if they stay unchanged).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Verify that a 91-day-old record survives restart and aggregation. A rest day preserves a streak without adding credit unless it qualifies. Technical cleanup must never delete personal statistics.

T123 update under P2. Test separate session records, union duration for every outcome, midnight split, Monday weeks, 15-minute success, best streak, designated rest days and each real attempt including fast repeats.

1. `docs/spec/stats.md` records the owner answers for `S4`–`S8` and every dependent `> ❓ Question` is resolved or explicitly left to a named later task. If any is unanswered this task stays `planned`.
2. `test-vectors/statistics-aggregation.json` exists, is listed in `test-vectors/README.md` with its requirements and consumers, and contains at least one case for each aggregation area in Scope item 1.
3. A C# test runs every case in the vector file against the Core aggregation and all cases pass.
4. Recording a usage entry, a session and a blocked attempt through the recorder and reading them back returns the aggregates the vectors predict, including after the database is closed and reopened, without network access.
5. Applying the migration to a database created by the T029 schema preserves existing profile and whitelist data, and reopening an already migrated database is idempotent.
6. The `StatisticsDocument`-shaped export of a recorded day matches the field names, enums and required fields of `contracts/examples/profile-model/valid/statistics-daily-windows.json`.
7. `FocusManager.Core` and the statistics persistence code reference no network, telemetry or OS-specific API, confirmed by the source search below and by `FocusManager.Core` continuing to build with its existing BCL-only references.

## Checks

- `dotnet test FocusManager.Shared.slnf` (vector, aggregation, persistence, migration and reopen tests; criteria 3–6).
- `node contracts/validate-profile-model.mjs` (criterion 6; confirms the unchanged schema and example remain valid).
- Source search of `src/Shared/FocusManager.Core/Statistics` and `src/Shared/FocusManager.Persistence.Sqlite/Statistics` for `System.Net`, `HttpClient`, telemetry or OS namespaces (criterion 7; manual).
- Manual comparison of `docs/spec/stats.md` against the owner answers (criterion 1).
- Windows, Android and Linux checks are not part of this task; the Kotlin run of the vectors belongs to T107.

## Open Questions

1. [G1–G9](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) settle collection outside sessions, outcomes, overlap, attempts and streaks. Apply the settled STAT measurement and retention rules under P5. T126 owns website coverage.
2. If the vectors need a schema change (for example a new outcome or a retention field), the change goes through a versioned update of the T021 contract rather than being made here.
3. Which task finally owns session-history `profileId`/`plannedDurationSeconds` inputs depends on the T032 profile-runtime and T033 timer child tasks; add their IDs to `depends_on` when they exist.

Open items at review (see `docs/spec/stats.md` T104 clarifications): interval anchor and read-time time zone (provisional, vectors marked), end-early count, current-streak grace on the as-of day, rest-day setting owner, and deletion scope owner.

Start check (2026-12-15, L2-1216): dependencies `T021` (`done`), `T029` (`review`, no acceptance gate), and `T022` (its Linux-host execution item moved to [T155](T155-run-deferred-linux-work-after-j1.md) and is not consumed by `T104`) are satisfied. Gating questions `S4`–`S8` are settled by owner decisions `G1`–`G9` (`P2`) and `P5`. Any uncovered product detail must be marked provisional with a `> ❓ Question (T104, ...):` in `docs/spec/stats.md` and Open Questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Implemented in run `fm1214-dev` (L3 worker, claude-haiku-5-5). Status `review`. Independent batch review REVIEW-W2 (Codex gpt-6.1-sol high, 2026-12-16, at fb46997) found no findings for T104 or for the migration integration (versions 4–6). Not pushed; acceptance is the owner's.

**Planning change recorded (area).** The brief-authorized migration file and `SqliteProfileStoreTests.cs` are added to the area. `FocusManager.Persistence.Sqlite.Tests.csproj` is also added: the shared runner is linked and the vector and contract example are copied into the test output. No other existing test file changed.

**Clarifications.** `docs/spec/stats.md` gained a "T104 clarifications" section recording the G3–G6, G5 and P5 answers for S4–S8. The owner text above it is unchanged. Six silent details are marked `> ❓ Question (T104, ...)` there: interval anchor, read-time time zone, end-early count, current-streak grace on the as-of day, rest-day setting and deletion scope. The first two are also marked `"provisional": true` in the vectors. The rest-day setting and deletion scope have no named later task yet, so criterion 1 is met only with those provisional entries, which is for the owner to accept.

**Implementation.**
- Core `FocusManager.Core/Statistics/`: models, `IStatisticsRecorder`/`IStatisticsReader` ports, `DeviceCalendar` (device-date and local-midnight arithmetic with no clock read) and the pure `StatisticsCalculator`.
- SQLite `FocusManager.Persistence.Sqlite/Statistics/`: `SqliteStatisticsStore`, its options, and the `StatisticsDailyDocument` export (bucket `{date}_{deviceId}`). Schema version 6 is appended in `SqliteProfileStoreMigrations.cs` (renumbered from 4 at integration after T098 and T090). It creates four empty tables (`statistics_sessions`, `statistics_usage`, `statistics_blocked_attempts`, `statistics_state`); the state row is created on first write.
- Vectors: `test-vectors/statistics-aggregation.json`, 20 cases (2 provisional), documented in `test-vectors/README.md`.

**Criteria evidence.**
1. Spec clarifications written and provisional items marked (see above).
2. Vector file covers day and week bucketing, midnight split, DST days, outcomes, union focus, qualifying threshold, streaks, rest days, attempts with retries, previous-period comparisons, and a 91-day-old record.
3. `StatisticsVectorTests`: all 20 cases pass against the in-memory double; 2 file-coverage checks pass.
4. `StatisticsVectorSqliteTests`: all 20 cases are recorded through the store, the store is closed and reopened, and the aggregates are read back and match.
5. `MigrationFromVersionThree_PreservesProfiles_AndReopenIsIdempotent`: a schema-version-3 database keeps every non-statistics row and table line after upgrade, and a second open changes nothing.
6. `Export_MatchesStatisticsDailyWindowsExample_ExceptSyncRevision`: the export equals `statistics-daily-windows.json` as JSON, except `sync`, whose keys match and whose revision is local.
7. Source scan of both `Statistics/` folders: no `System.Net`, `HttpClient`, telemetry or OS namespaces. The only clock is an injected `TimeProvider` (default `TimeProvider.System`, a BCL clock) used for write and export stamps.

**Checks (in worktree `fm1214-t104`).**
- `dotnet test FocusManager.Shared.slnf`: Core 1121 passed, Persistence 180 passed, 0 failed, 0 warnings.
- `dotnet test FocusManager.Windows.slnf`: exit 0. Persistence 180, Agent 73, Core 1121, Platform.Windows 218; all passed.
- Statistics-filtered counts: Core 28 new tests (22 vector, 6 calendar); Persistence 28 new tests (20 vector, 8 store).
- Mutation check: one expected value changed in the vector file made exactly one test fail; the file was restored.
- `node contracts/validate-profile-model.mjs`: exit 0 (8 valid accepted, 8 invalid rejected).
- `node contracts/generate.mjs --check`: exit 0.
- `git diff --check`: clean.
- Source scan: see criterion 7.

**Limitations.** The Kotlin run of the vectors belongs to T107 (not verified). Reads load the full local data set (no paging). Only explicit deletion of all statistics is implemented; per-day or per-profile deletion is not. Revision and `updatedAtUtc` in the local export come from the store's write counter until T037 defines sync revisions. Windows and shared checks were run on Windows; Linux is out of scope under the J1 hold.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q3](../docs/spec/decisions.md#q3-statistics). [T152](T152-apply-owner-answers-to-statistics.md) owns the changes these answers require (record time zone, current-day streak grace, rest days in the profile).

### Consistent local daily export (S114)

The local export now identifies its daily rows and aggregates with the revision from their own SQLite snapshot even if a write or deletion overlaps. All 41 focused SQLite checks passed; no collection, UI or cloud integration is implied. See [S114](../docs/spec/decisions.md#s114-read-daily-statistics-and-their-write-revision-from-one-sqlite-snapshot).

### Repeated civil midnight (S115)

Shared statistics preserves both UTC pieces of a civil day when a historical clock rollback crosses midnight, without double-counting overlapping sessions. Thirty-nine Core and 41 SQLite checks passed. See [S115](../docs/spec/decisions.md#s115-count-both-occurrences-of-a-repeated-civil-midnight-in-local-statistics).
