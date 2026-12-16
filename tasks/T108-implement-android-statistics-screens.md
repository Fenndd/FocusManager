---
id: T108
title: Implement Android statistics and progress screens
milestone: M9
status: planned
depends_on: ["T107", "T009"]
area: ["tasks/T108-implement-android-statistics-screens.md", "src/Android/app/src/main/java/com/focusmanager/android/ui/statistics/**", "src/Android/app/src/main/res/values/statistics_strings.xml", "src/Android/app/src/main/res/values-ru/statistics_strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/ui/statistics/**"]
---

# T108 — Implement Android statistics and progress screens

## Goal

Show the Android user, in Jetpack Compose and with no account or internet, usage charts with previous-period comparison, session history, blocked attempts and progress including daily streaks.

## Sources

- [Statistics specification](../docs/spec/stats.md) (`STAT-001`–`STAT-005`) and its `T036 S3`, `S4`, `S7`, `S8` answers
- [Android platform specification](../docs/spec/platforms/android.md) and [Android project README](../src/Android/README.md) (EN/RU resource convention, Compose structure from T009)
- [Owner decisions](../docs/spec/decisions.md) `A5` (English and Russian at launch), `E9`, `L2`, `M1`
- [T107](T107-implement-android-local-statistics-store-and-collection.md) store and aggregation; [T009](T009-bootstrap-android-projects.md) skeleton and localization test

## Scope

In scope: a Statistics destination in the Compose UI with a usage view (day and week charts and comparison against the previous period), a session history list (profile, planned and actual duration, completed or ended early), a blocked-attempt view, a progress view (total focused time, current and longest streak), empty and permission-unavailable states, the platform limits answered in `S3`/`S6`, the clear-statistics action if `S8` allows it, and English and Russian strings in new resource files.

Out of scope: data collection and storage (T107), account-based cross-device views (T038), achievement awards (T124), navigation or onboarding redesign owned by other Android tasks, iOS and Linux.

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Keep older personal history accessible beyond 90 days. A date filter changes only the view.

T123 update under P2. Include rest-day controls and best streak at first delivery. Distinguish missing coverage from zero.

1. View-model unit tests with a faked T107 reader show each of the four views receives the values the T104 vectors predict, and empty data yields an empty state rather than an error.
2. When Usage access is unavailable the usage view shows an explicit state naming the missing access, not zeros.
3. Every new string exists in `values` and `values-ru`, and the existing localization resource test passes with the new files.
4. On an emulator in airplane mode with seeded data, the screens render all four views, the usage view shows the previous-period comparison, and a session row shows planned and actual duration and its completed or ended-early status.
5. The screens use no network or telemetry call.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (criteria 1, 3; requires JDK 17/21 and the Android SDK).
- Manual emulator check in airplane mode with seeded data for criteria 2 and 4, plus source search of the new package for network and telemetry classes (criterion 5). No automated Compose UI or instrumented-test command exists in the repository yet; do not claim one.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): rendering of the statistics screens on a physical device.

## Open Questions

1. [G1–G9](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) settle collection outside sessions, outcomes, overlap, attempts and streaks. Apply the settled STAT measurement and retention rules under P5. T126 owns website coverage.
2. Where the Statistics destination is reachable from depends on the navigation delivered by other Android tasks; register it with the smallest edit and add that file to `area` then.
3. Chart style and default ranges are implementation choices within the criteria unless the owner specifies them.

## Result

Not started. Created by T036. No implementation or checks have been completed.
