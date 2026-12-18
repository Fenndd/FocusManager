---
id: T107
title: Implement Android local statistics store and collection
milestone: M9
status: partial
depends_on: ["T104", "T009", "T031", "T111", "T115", "T152", "T103"]
area: ["tasks/T107-implement-android-local-statistics-store-and-collection.md", "src/Android/app/src/main/java/com/focusmanager/android/statistics/**", "src/Android/app/src/test/java/com/focusmanager/android/statistics/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/ProfileStorageMigrationTest.kt", "src/Android/app/schemas/com.focusmanager.android.data.FocusManagerDatabase/7.json"]
---

# T107 — Implement Android local statistics store and collection

## Goal

Give the Android app a Room-backed local statistics store that runs the shared aggregation vectors, collects application usage time through the usage-access mechanism, and records session history and blocked attempts supplied by the session and enforcement code.

## Sources

- [Statistics specification](../docs/spec/stats.md) (`STAT-001`–`STAT-005`, Android lines) and its `T036 S1`–`S3`, `S5`, `S6`, `S8` answers
- [Android platform specification](../docs/spec/platforms/android.md) (mechanisms table: `UsageStatsManager` with the Usage access permission; Room storage) and proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md)
- [Owner decisions](../docs/spec/decisions.md) `E9`, `K2` (disclose limits; permissions have approval gates), `L2` (offline, independent sessions), `M1`
- [Shared test-vector rules](../test-vectors/README.md) and `test-vectors/statistics-aggregation.json` from [T104](T104-implement-shared-local-statistics-store-and-aggregation.md); [T009](T009-bootstrap-android-projects.md) skeleton; [T031](T031-plan-android-enforcement.md) enforcement and permission tasks

## Scope

Accepted AC1 remains synthetic. This slice checks the local Room v7 store, additive migration from T103 v6, simulated app-only usage and explicit all-statistics clearing. T111 is accepted under S81 and T115 is provisionally accepted under S91 for own-app permission guidance and diagnostics. T103 is still partial. Consume only the checked interfaces and data/migration surfaces, not unverified permission/native capture, session lifecycle, enforcement, recovery or device behavior. No live UsageStatsManager, new permission, Gradle configuration, app/service/UI wiring, website capture, sync, emulator or physical-device claim. Android lacks a contemporary profile-rest-history input here; keep progress derived and do not fabricate that history or a live observation floor. The original scope below remains the target for later slices.

In scope:
1. Room entities, DAOs and a migration (database version bump from the T009 schema) for usage, session history, blocked attempts and daily progress, under `statistics/`.
2. Kotlin aggregation (day/week, previous period, focused time, streak) that passes every case of `statistics-aggregation.json`, loaded from `test-vectors/` through the Gradle test configuration.
3. A recorder API for sessions and blocked attempts, called from the session lifecycle and the enforcement code delivered by the T031 child tasks; wire the existing `FocusSessionService` start/stop if that remains the lifecycle entry point.
4. Application usage collection with `UsageStatsManager` under the answered scope and idle rules (`S1`, `S2`), reporting an explicit unavailable state when Usage access is not granted. Permission onboarding itself is owned by the T031 permission child task.
5. Apply the answered retention and clearing behavior (`S8`).

Out of scope: Compose screens (T108), website usage and website blocked attempts (no accepted Android mechanism yet; T044 research, `S3`), cloud sync (T037/T038), telemetry, iOS and Linux.

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Verify that a 91-day-old record survives restart and aggregation. A rest day preserves a streak without adding credit unless it qualifies. Technical cleanup must never delete personal statistics.

T123 update under P2. Test all-day coverage, permission loss and all distinct attempts, including rapid repeats. Match T104 rest-day and overlap cases.

1. A Kotlin unit test runs every case of `test-vectors/statistics-aggregation.json` and all pass with the same expected values the C# implementation uses.
2. Recording usage, a session and a blocked attempt, then closing and reopening the Room database, returns the same aggregates; a test opens a database at the T009 schema version and migrates it without losing session state.
3. A simulated `UsageStatsManager` event stream, including a stream with no events and a revoked permission, produces the expected usage totals or the unavailable state without a crash.
4. Starting and ending a session through the app lifecycle writes a history entry with profile, planned duration (null when open-ended), actual duration and the `S5` outcome; a blocked-attempt call increments the count as `S6` defines.
5. No statistics code uses network or telemetry APIs, and explicit clearing removes only the selected personal data without automatic age-based deletion.
6. On at least one emulator, a manual run with Usage access granted shows usage rows for apps actually used. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): the same run on one physical device (K2).

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (criteria 1–5; requires JDK 17/21 and the Android SDK).
- Source search of `statistics/` for `java.net`, `okhttp`, Firebase and telemetry classes (criterion 5; manual).
- Manual emulator runs for criterion 6 (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)). No instrumented-test or connected-device Gradle command exists in the repository yet; do not claim one.

## Open Questions

1. [G1–G9](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) settle collection outside sessions, outcomes, overlap, attempts and streaks. Apply the settled STAT measurement and retention rules under P5. T126 owns website coverage.
2. Integrate the recorder with T111 and T115 and verify session and permission lifecycle behavior.
3. The Android profile identity and planned-duration sources depend on the T032 profile planning and T093 runtime work. Confirm the integration ports before readiness.
4. The shared `build.gradle.kts` and `FocusManagerDatabase.kt` are edited by other Android tasks; run this task sequentially with them.

## Result

Partial. AC1 (the frozen v1 statistics suite, 21 cases/39 query expectations) remains covered. AC2 and AC3 now have local Room and synthetic-only evidence; this is not live Android statistics adoption.

- Room v7 adds only sessions, app usage totals, app attempt IDs and opaque positive-batch receipt IDs. Generated 7.json retains all 17 v6 entity definitions unchanged; the actual migration adds four empty tables with no legacy rewrites or inferred history. The Android production database builder registers the additive chain; it does not call the recorder. The v1, v2, v3, v4, v5 and T103 v6 fixtures migrate, with all 17 v6 rows and definitions unchanged, including session state, startup and overrides, claimed boot, protected waits and emergency settings/uses. A reopened synthetic database preserves usage, attempts, outcomes, nullable plan, completed history and its totals at 91 days. Session ID preserves its original profile/start/zone/offset; conflicting identity gets no write. A compatible recovery can update elapsed duration, raw end, plan and outcome without rebucketing the record. Each distinct app-attempt ID counts, including ten rapid attempts; replay retains the first attempt.
- AC3 synthetic observer admits only attested app package foreground or visible picture-in-picture state during a bounded, fully covered batch in one monotonic epoch/zone, with both grant checks and uninterrupted evidence. Lock/minimized/background contribute nothing; idle after five minutes is excluded unless visible media is verified. Covered empty is separate from missing proof, denied or revoked access. A known grant loss rejects the whole batch even if restored. Captured wall time only places monotonic time on a date. Usage precision survives short batches/zone stamps, and an admitted nonempty capture's opaque ID and totals commit together; duplicate IDs and failed writes cannot add usage. A future adopter must prove nonoverlapping captures, use a stable ID on each retry and invalidate in-flight captures at an explicit clear. We do not persist raw usage/access events, detailed receipts, URLs, folder/content payloads or website data.
- AC5 subset: no network, telemetry or age-based purge. Explicit all-local-statistics clear is atomic across the four statistics tables only; it does not remove profile, protection or active-session data. That historical clear check did not test a UI, cloud/account deletion or across-clear replay protection. Progress is calculated from valid records; unavailable contemporary Android rest history and a live date floor are not synthesized.
- Calendar caveat: calculator parity remains limited for rare historical date-reentry transitions (America/Goose_Bay, 2009-11-01). The new usage observer detects and refuses a captured interval crossing such a backward civil date before persisting anything; ordinary DST gaps/folds remain supported for the tested cases.
- Exact evidence: single-worker offline Gradle `testDebugUnitTest build` in `history-3.txt` on tree `e7836ad9e3eb0a34613a6c2a0fea0defb2beb2a9`, `BUILD SUCCESSFUL` in 3m 16s. Both test tasks executed: 426 Debug and 426 Release, 29 scoped in each, zero failures/errors/skips. Lint analyzers ran and retained the unchanged report (six warnings, no errors). Raw suites and lint XML with hashes are archived in `history-3-raw`. Generated Room v7 SHA-256 `b519014f3129f0aaa1cfaaf8f6d8855630012a2f31890158dea9e7f46fb79e4b`; separate in-memory SQLite check matched migrated/fresh columns, indexes and foreign keys for all 21 entities. The previous unchanged-tree `history-2` attempt had a one-test Debug failure in the separate protection two-handle fixture (its final ledger read returned unavailable; the suite logged SQLite lock warnings). All 29 scoped statistics/migration tests passed then, but Release had not run. That attempt's raw Debug XML is retained separately and is not final pass evidence. No production collection, permissions or blocking were exercised.
- Open: AC4 lifecycle/recorder wiring and accepted recorder inputs from session/enforcement sources; operational UsageStatsManager evidence/on-device permission and event behavior; Android profile rest-history/live-floor adoption; user-facing clearing and AC6 owned emulator then T156 physical run. No connected-device or end-to-end runtime pass is claimed.

**In-flight app-usage fencing (2026-12-17).** The unmounted store issues an opaque in-memory generation before capture. Stores using the same Room instance serialize app-usage persistence and explicit clear: the clear rotates the generation before one atomic four-table erase, and delayed or retried old work cannot create totals or receipts. Work already committed is subject to that clear; future valid capture uses a new lease. Failed or cancelled clear after entry is not reported as success; no real collection, production caller, secured overwrite or cross-process/reopened-handle guarantee is added. A future caller must bind the original lease to its capture, not obtain a new one for old work. One exact offline selected Debug suite passed all nine synthetic store cases, including cross-store late replay and a foreign generation. See [S63](../docs/spec/decisions.md#s63-fence-local-android-usage-captures-across-clear).

### Repeated civil midnight in Android statistics (S116)

The calendar calculator now splits focus time at a historical rollback crossing midnight and rounds only after summing the matching segments. Two regressions failed before and all eleven focused JVM cases passed after the change. No Room, collector, UI or device verification was performed; T107 stays partial. See [S116](../docs/spec/decisions.md#s116-split-android-focus-time-at-a-rollback-into-the-preceding-date).

### Repeated civil date in measured Android usage (S118)

The existing unmounted usage calculation retains fully proven time across an offset change and assigns it to the civil date actually in effect, including repeated or skipped dates. Two baseline cases reproduced the prior refusal; ten focused JVM cases passed. The attached runtime usage source and device checks remain out of scope. See [S118](../docs/spec/decisions.md#s118-keep-proven-android-usage-across-a-repeated-civil-date).

The earlier conservative refusal recorded above is superseded only for captures with complete trusted evidence. The separate session aggregation change is recorded in S116.
