---
id: T111
title: Implement Android baseline app enforcement and session recovery
milestone: M3
status: planned
depends_on: ["T008", "T009", "T110"]
area: ["tasks/T111-implement-android-baseline-app-enforcement-and-recovery.md", "src/Android/app/src/main/java/com/focusmanager/android/enforcement/**", "src/Android/app/src/main/java/com/focusmanager/android/service/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/**", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/enforcement/**"]
---

# T111 — Implement Android baseline app enforcement and session recovery

## Goal

Implement the Android application-blocking runtime in `FocusSessionService` (`specialUse` FGS + `UsageStatsManager` 250 ms polling + full-screen `BlockingActivity` + API 29+ `SYSTEM_ALERT_WINDOW` BAL gate + optional `AccessibilityService` fallback + `BOOT_COMPLETED` session recovery) aligned with proposed `ADR-0010` and `SM-002`–`SM-005`.

## Sources

- [Applications](../docs/spec/apps.md) (`APP-001`, `APP-002`, `APP-004`, `APP-005`, `APP-007`)
- [Sessions](../docs/spec/study-mode.md) (`SM-001`–`SM-006`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-001`, `AND-003`, `AND-006`)
- [Owner decisions](../docs/spec/decisions.md) (`K2` no automatic desktop background-app snapshot on Android; policy-compliant self-control limits; real-device + emulator evidence; `L2` offline operation)
- Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md), [T008](T008-research-android-enforcement-and-ui.md), [T009](T009-bootstrap-android-projects.md), [T110](T110-implement-android-installed-app-picker-and-exceptions.md), [test-vectors/README.md](../test-vectors/README.md) (`empty-lists.json`)

## Scope

In scope:
1. Kotlin `AppRuleEvaluator` matching exact package names (`APP-002`, no filename fallback), supporting allowlist/blocklist modes (`APP-001`), empty-list no-restriction (`APP-004`, consuming app cases in `test-vectors/empty-lists.json` via Gradle test configuration), and always exempting `T110` Protected System Components plus enabled ordinary Default Exceptions (`AND-003`, `APP-005`, `APP-007`), plus `SM-006` empty-category warning for the app list.
2. `FocusSessionService` (`specialUse` FGS) app-launch detector polling `UsageStatsManager.queryEvents` at ~250 ms (`ACTIVITY_RESUMED`/`PAUSED` on API 29+, `MOVE_TO_FOREGROUND`/`BACKGROUND` on API 26–28) while an Android session is active.
3. Full-screen Jetpack Compose `BlockingActivity` (`EN`/`RU` resources, showing blocked app and reason, returning home safely; **never** using `TYPE_APPLICATION_OVERLAY` per `ADR-0010`). On API 29+, check `Settings.canDrawOverlays()` before launching `BlockingActivity` from the FGS so denied overlay permission surfaces a degraded state rather than queuing stale intents (`ADR-0010`).
4. Optional `AccessibilityService` app-launch path (`TYPE_WINDOW_STATE_CHANGED`, `isAccessibilityTool` omitted, launching `BlockingActivity` without `SYSTEM_ALERT_WINDOW` and optionally invoking `GLOBAL_ACTION_HOME`) with automatic graceful fallback to the `UsageStatsManager` baseline whenever Accessibility is disabled, terminated (`am force-stop`), or blocked by Android 17+ Advanced Protection Mode.
5. `BOOT_COMPLETED` broadcast receiver (`RECEIVE_BOOT_COMPLETED`) restarting `FocusSessionService` if Room reports an active session (`SM-002`), live rule/exception updates without restarting the session (`SM-005`), clean restriction removal on session end (`SM-004`), `SM-003` foreground-app handling as resolved by the owner gate, and a `BlockedAttemptRecorder` / session lifecycle callback interface for downstream `T093`, `T103`, and `T107`.

Out of scope: installed-app picker & exception resolution (`T110`); website filtering (`T112`–`T114`); first-launch onboarding & OEM battery guides (`T115`); multi-profile composition (`T032`); strict-mode uninstall/settings blocking (`T030`, `T103`); cloud sync (`T038`). Note: edits to shared `AndroidManifest.xml`, `build.gradle.kts`, and `strings.xml` must run sequentially with `T110`/`T112`–`T115`.

## Acceptance Criteria

1. Unit tests verify `AppRuleEvaluator` across allowlist, blocklist, Protected System Components, enabled/removed ordinary Default Exceptions, and all `"app"` cases in `test-vectors/empty-lists.json`.
2. On API 26, API 29, and API 36 emulators, starting an offline session blocks forbidden app launches via `UsageStatsManager` + `BlockingActivity` (with `SYSTEM_ALERT_WINDOW` on API 29+) and leaves allowed apps plus Protected System Components reachable; when `SYSTEM_ALERT_WINDOW` is denied on API 29+ (and Accessibility is off), FGS does not queue stale `BlockingActivity` intents and reports degraded status.
3. Enabling the optional `AccessibilityService` blocks forbidden app launches without `SYSTEM_ALERT_WINDOW`, and disabling it falls back seamlessly to the `UsageStatsManager` baseline.
4. Editing app rules or ordinary exceptions during an active session takes effect on subsequent launches without restarting (`SM-005`); ending the session removes app blocking (`SM-004`); rebooting with an active session restarts `FocusSessionService` via `BOOT_COMPLETED` and resumes enforcement (`SM-002`).
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`; physical-device (`K2`) verification (including `UsageStats` latency, reboot recovery, and OEM background behavior) is recorded or explicitly marked `not verified`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`; requires Android SDK and JDK 17/21).
- Emulator verification on API 26, API 29, and API 36: test allowlist/blocklist blocking, `SYSTEM_ALERT_WINDOW` granted vs denied BAL behavior on API 29+/36, optional Accessibility fallback, mid-session rule edits (`SM-005`), session-end cleanup (`SM-004`), and `adb reboot` `BOOT_COMPLETED` recovery (`SM-002`). Instrumented/connected Gradle test commands do not exist yet; record exact `adb` commands.
- Physical-device verification (`K2`): verify on at least one physical Android device before accepting the enforcement mechanism.

## Open Questions

1. **Owner gate (`SM-003`):** Per [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) and [study-mode.md](../docs/spec/study-mode.md#sm-003-already-open-items-are-not-blocked), desktop running-app snapshots do not carry over to Android background apps; the owner must decide whether a forbidden app already in the foreground at session start is blocked immediately or receives a single foreground-only exception until backgrounded (`> ❓ Question:` proposed for `study-mode.md`).
2. **Owner gate (`ADR-0010`):** Requires owner acceptance of proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) and `K2` real-device validation; Play Console `specialUse` FGS and optional `AccessibilityService` declarations remain release gates (`T082`).

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
