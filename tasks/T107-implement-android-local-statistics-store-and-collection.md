---
id: T107
title: Implement Android local statistics store and collection
milestone: M9
status: planned
depends_on: ["T104", "T009", "T031", "T111", "T115", "T152"]
area: ["tasks/T107-implement-android-local-statistics-store-and-collection.md", "src/Android/app/src/main/java/com/focusmanager/android/statistics/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/test/java/com/focusmanager/android/statistics/**", "src/Android/app/build.gradle.kts"]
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

Not started. Created by T036. No implementation or checks have been completed.
