---
id: T108
title: Implement Android statistics and progress screens
milestone: M9
status: partial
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

This increment consumes T107's independently verified local snapshot shape (`StatisticsStore.snapshot(): StatisticsData`) and calculator on `27773f2`. T107 is partial; no live usage coverage or UsageStats lifecycle, recorder/OS delivery, Android rest-history/live-floor adoption, user-facing clear, emulator or physical-device checks are consumed. An injected fake or the detached adapter over an in-memory T107 fixture supplies reads in tests; no application/runtime or navigation binding is added.

Implement the read-only ViewModel/presentation model and detached Compose panels with dedicated EN/RU resources for the four views. The composable consumes a supplied view state, not a store, Activity, runtime permission or Settings binding. Coverage evidence is explicit in the synthetic input: absent, revoked, denied and incomplete coverage never produce numerical usage values; a fully covered empty interval may show zero. Do not fetch or persist data beside the supplied reader result. Filtered date ranges affect the view only. Keep the existing calculator's protected elapsed-time, recorded-zone and per-period rounding semantics; its rare historical civil-date re-entry caveat carries forward.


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

The initial read-only model increment projects supplied local snapshots into four read-only view states: day/week usage with independent current and previous periods, selected-date session history, app blocked attempts, and total/current/best progress. In tests an injected fake matches T107's snapshot method. No app entry constructs the ViewModel or a reader, and this work neither writes nor observes a live store. A known covered empty interval has zero usage; denied, revoked, unknown or incomplete coverage has no numerical total. A missing day cannot pass for a complete weekly comparison. Stored totals do not establish coverage. Website and other unsupported measured categories are not shown or inferred.

History retains the four recorded outcomes, nullable planned and actual durations, and permits the provided 91-day-old fixture to be selected without rewriting the read snapshot or moving progress evaluation. An unknown profile name is not replaced with the raw internal ID. Rounding, recorded-zone boundaries, overlap and streak credit remain with the T107 calculator. Its rare historical civil-date re-entry caveat is unchanged. Before mounting this slice for real, measure large retained histories and run the projection off the UI thread without changing precision or cancellation; this slice exercises neither live data nor rendering performance.

- **AC1:** fake-reader ViewModel tests cover the four panes using named shared statistics vectors and synthetic coverage/precision/race states, including known-empty rather than error. A failed read yields a generic unavailable state without exposing failure data.
- **AC2:** synthetic denied/revoked/unknown/incomplete states have no numeric usage total; EN/RU labels distinguish Usage Access. The actual permission-to-view path is not verified.
- **AC3:** isolated EN/RU files cover all 12 semantic labels. Both the new locale test and unchanged T009 localization test ran successfully.
- **Initial AC4 evidence:** the model increment added no Statistics destination, charts or navigation. AC4 still needs the seeded airplane-mode emulator run; no device or AVD was used. Range defaults, clear action, rest preference controls and permission prompts remain open. Physical-device validation remains T156.
- **AC5:** the model increment was confined to read/presentation. The detached adapter below uses only the existing T107 snapshot read; no network, telemetry, runtime permission, collection or clear.

Exact Android source tree `f7001a8fdb34f2b0d7cebb5a964523557373a391` passed `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'` in 4m59s, exit 0. Debug and Release each passed 439/439 in 52 suites, including all 13 new tests, zero skips/failures/errors; lint 0 errors and 6 baseline warnings.


**Detached Compose increment (2026-12-17).** The four read-only panels render the
existing supplied view state. Usage shows independent current and previous totals
and daily bars on the same duration scale. Missing days show the evidence-specific
text and no numerical total, bar or app rows; an observed zero remains visible.
The screen does not recalculate periods or compare partial totals. History shows
the recorded completion date, display-name fallback, planned/actual duration and
distinct outcomes. Attempts show the supplied target and count; progress shows
the union duration and current/best streak. EN/RU copy, dates and quantity formats
use the presentation locale. The host still owns the date filter, state refresh
and navigation. No rest-day editor, clearing action, permission/OEM flow, live
reader, recorder, network or telemetry is added. Airplane-mode rendering and
on-device accessibility remain unverified.


- Isolated build from `src/Android` with the offline one-worker Gradle command
  above completed in 4m48s. Debug and Release each passed 479/479 tests (62 suites,
  no failures, errors or skips); lint had zero errors and six existing warnings.
  Six new tests cover synthetic chart data and durations plus resource/quantity
  formatting in EN/RU. Thirty-four strings and two plural resource keys have
  locale parity; 24 are new. These checks cover model and resources, not mounted
  screen rendering or a device/emulator, so AC4 remains open.


**Detached T107 snapshot reader increment (2026-12-17).** The named read-only
port can adapt the existing single-transaction T107 snapshot without rewriting
recorded dates, outcomes, zones or duration. Only an authorized caller's explicit
per-day query evidence can mark usage covered; neither a successful transaction
nor a stored row, an empty table or a receipt can imply coverage. A failed
snapshot remains a generic unavailable view, not an empty or repaired history.
The synthetic in-memory fixtures do not use installed app data, native permissions,
UsageStats, live collector/lifecycle events, rest-history/live-floor adoption,
clearing, account/network or an emulator. This is not a host hookup. The existing
off-main projection and large-retained-history checks are still required before
runtime adoption.


- Isolated build with the same offline one-worker Gradle command completed in
  4m53s. Debug and Release each passed 507/507 (67 suites, no failures, errors
  or skips; lint zero errors and six existing warnings). Three new in-memory
  Room-to-model tests exercise retained recorded dates and offsets, explicit
  coverage of measured and empty days, and a malformed stored outcome that
  returns generic unavailability without rewriting data. This is snapshot and
  model verification only, not a mounted UI, capture, or device run.

**Detached range and projection increment (2026-12-17).** The supplied ready snapshot can expose Day/Week, previous/next and an explicit civil date, including historical dates. Controls emit only a view intent against the range actually rendered; they do not change query coverage, runtime settings or stored data. The view model sends only the pure projection to an injectable worker by default. Delayed reads use the original coverage/profile-name maps, and a superseded projection cannot publish. This does not benchmark large retained histories or imply interruption of already-running CPU work. No Statistics route or real chart interaction was mounted. The exact focused offline Debug check passed 29 statistics tests as part of the 58-test batch recorded in [S61](../docs/spec/decisions.md#s61-verify-the-detached-android-range-and-site-guards).

**Retained-history projection (2026-12-18).** The detached presentation now
indexes the sessions, usage and app attempts needed by the displayed periods
instead of requesting a full-history calculation for every day. Explicit
coverage, recorded-zone fallback, globally first app attempt before date
filtering, raw period rounding and the canonical full-history progress
calculation are preserved. Two direct JVM parity tests passed. A warmed
synthetic host-JVM comparison on 400 days of input returned equal projections
and reduced median week projection time from 58.71/60.62 ms to 2.19/2.34 ms
for the older/recent week respectively. This is not Android device timing.
Sixteen focused statistics Debug cases passed in [S70](../docs/spec/decisions.md#s70-check-the-own-notice-adapter-and-retained-statistics-projection).
The screen is not mounted; actual history collection and native rendering
remain unverified.

**Superseded history scan cancellation (2026-12-18).** The existing
off-main reader's ViewModel can stop an obsolete projection at bounded row
and stage checkpoints; the published Ready state still belongs to the newest
request. The complete canonical progress calculator is not made interruptible.
The [S79](../docs/spec/decisions.md#s79-stop-superseded-android-statistics-history-scans)
checks verify exact projection parity, cancellation after scanning starts
and the 18 focused Android Debug cases. No statistics route, device or live
collection was verified.
