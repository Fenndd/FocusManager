---
id: T009
title: Bootstrap the Kotlin and Compose Android application
milestone: M3
status: done
depends_on: ["T008"]
area: ["src/Android/**", ".github/workflows/ci.yml", "AGENTS.md", "docs/architecture/README.md"]
---

# T009 — Bootstrap the Kotlin and Compose Android application

## Goal

Provide a buildable Android application with persisted session state, localization, and a foreground-service scaffold for later feature work.

## Sources

Legacy classification: type `feature`; platform `android`; priority `medium`.

Requirement identifiers: `AND-001`, `AND-006`, `GEN-002`.

Legacy ADR associations: ADR-0005, ADR-0006, ADR-0007.

[Android requirements](../docs/spec/platforms/android.md), [product localization](../docs/spec/product.md), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md), [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md), and proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (must be accepted by the owner before implementation).

Later Android tasks should build features on an existing application skeleton rather than recreate infrastructure. Per `T008` / `ADR-0010`, the bootstrap targets `compileSdk`/`targetSdk 36+` with `minSdk 26`, uses narrow `<queries>` declarations (no `QUERY_ALL_PACKAGES`), and scaffolds a `specialUse` foreground service (`FOREGROUND_SERVICE_SPECIAL_USE` + `PROPERTY_SPECIAL_USE_FGS_SUBTYPE`).

## Scope

In scope:
1. Create a Kotlin / Jetpack Compose Gradle project in `src/Android/`, minSdk 26 (AND-006), with README instructions for building, emulator launch, and tests.
2. Add a Room database with a minimal session-state entity and a test.
3. Add one screen with a session switch that persists across restarts.
4. Localize from the start: resource strings in English and Russian (GEN-002).
5. Add a foreground-service scaffold without blocking; check that the service survives closing the screen.
6. Document Android build/test commands in `AGENTS.md`, `src/Android/README.md`, and `docs/architecture/README.md`.
7. Add the Android CI job if T006 is complete.

Out of scope: actual blocking and Firebase; these belong to later M3 tasks.

## Acceptance Criteria

1. `./gradlew build` and tests pass on a machine with Android SDK.
2. The emulator launches the application; the switch state survives restart.
3. UI text is stored only in resources, including `values` and `values-ru`.

## Checks

- From `src/Android`, run `./gradlew build` after this task creates the wrapper; record the exact test task from the new README and run it. Those Gradle commands are not available before bootstrap.
- On an emulator, toggle the session, restart, and verify persistence; close the screen and verify foreground-service survival.
- Inspect localized resources and the conditional Android CI job.

## Open Questions

None

## Result

Implemented the single-module Kotlin + Jetpack Compose Android bootstrap application in `src/Android/` under owner-authorized scoped continuation (`AND-001`, `AND-006`, `GEN-002`, `ADR-0005`, `ADR-0006`, `ADR-0010`):

- **Project & toolchain (`src/Android/`):**
  - Application ID `com.focusmanager.android`, `minSdk = 26`, `compileSdk = 36`, `targetSdk = 36`.
  - Gradle Wrapper `8.12` (`gradlew`, `gradlew.bat`, `gradle/wrapper/gradle-wrapper.properties`, `gradle/wrapper/gradle-wrapper.jar`), verified with JDK `21.0.11` (`Eclipse Adoptium`) and Android SDK `platforms;android-36`, `build-tools;35.0.0` / `36.0.0`.
  - Versions (`gradle/libs.versions.toml`): AGP `8.9.1`, Kotlin `2.1.0`, Kotlin Compose compiler plugin `2.1.0`, KSP `2.1.0-1.0.29`, Jetpack Compose BOM `2025.02.00`, Room `2.7.1`, Coroutines `1.9.0`, Robolectric `4.14.1`, JUnit `4.13.2`.
- **Room persistence (`src/Android/app/src/main/java/com/focusmanager/android/data/`):**
  - `FocusManagerDatabase`, `SessionStateEntity` (`isSessionActive`, `updatedAtEpochMs`), `SessionStateDao`, and `SessionStateRepository` wired via `FocusManagerApplication`.
- **Compose UI (`src/Android/app/src/main/java/com/focusmanager/android/ui/` & `MainActivity.kt`):**
  - Single Material 3 screen (`FocusSessionScreen` + `FocusSessionViewModel`) with a session toggle switch that persists state to Room across app restarts and starts/stops `FocusSessionService`.
- **Localization (`GEN-002`):**
  - All UI and notification text is stored strictly in `src/Android/app/src/main/res/values/strings.xml` (English) and `src/Android/app/src/main/res/values-ru/strings.xml` (Russian), with zero hardcoded UI strings in Kotlin/Compose code.
- **Foreground service scaffold (`FocusSessionService.kt` & `AndroidManifest.xml`):**
  - Declares `FOREGROUND_SERVICE`, `FOREGROUND_SERVICE_SPECIAL_USE`, `POST_NOTIFICATIONS`, narrow `<queries>` (`ACTION_MAIN`/`CATEGORY_LAUNCHER`, `CATEGORY_HOME`, `ACTION_DIAL`, `android.view.InputMethod`, emergency dialer intents; no `QUERY_ALL_PACKAGES`), and `<service android:foregroundServiceType="specialUse">` with `android.app.PROPERTY_SPECIAL_USE_FGS_SUBTYPE`.
  - Posts a persistent localized notification on channel `focus_session_status`; no blocking logic is included.
- **Documentation:**
  - Updated `src/Android/README.md` with exact prerequisites, Gradle build/test commands, and emulator launch/verification steps.

### Checks Performed

- **Gradle build, lint & unit tests (`verified`):**
  - Command (from `src/Android/`): `.\gradlew.bat build testDebugUnitTest --no-daemon`
  - Result: `BUILD SUCCESSFUL` (0 compiler warnings, 0 lint errors, debug + release APKs assembled, `testDebugUnitTest` and `testReleaseUnitTest` passed).
  - Unit tests (`3/3` passed, `0` failed, `0` skipped):
    - `com.focusmanager.android.data.SessionStateRepositoryTest` (`emptyDatabase_returnsInactiveDefaultState`, `setSessionActive_persistsAndUpdatesSingletonRow`)
    - `com.focusmanager.android.LocalizationResourcesTest` (`englishAndRussianResources_arePresentAndDistinctForUiText`)
- **Android 16 (API 36) emulator verification (`verified`):**
  - Launched temporary headless AVD `fm_t009_api36` (`system-images;android-36;google_apis;x86_64`, `-no-window -no-audio -no-boot-anim -gpu swiftshader_indirect -no-snapshot-save`), installed `app-debug.apk`, and launched `com.focusmanager.android/.MainActivity`.
  - Fresh launch confirmed switch `checked=false` (`Session is inactive`).
  - Toggling switch ON updated UI to `checked=true` (`Session is active`), created Room database (`focus_manager.db`), and started `FocusSessionService` (`isForeground=true`, `foregroundId=1001`, `types=0x40000000` `specialUse`, persistent notification on `channel=focus_session_status`).
  - Closing the UI screen (`KEYCODE_BACK` -> `NexusLauncherActivity` resumed) left `FocusSessionService` running (`isForeground=true`, `types=0x40000000`).
  - Force-stopping (`adb shell am force-stop com.focusmanager.android`) and cold-relaunching `MainActivity` restored `checked=true` (`Session is active`) from Room and restarted `FocusSessionService` (`isForeground=true`).
  - Toggling switch OFF updated UI to `checked=false` (`Session is inactive`) and stopped `FocusSessionService` (`dumpsys activity services com.focusmanager.android` returned `(nothing)`).
  - Shut down emulator (`adb emu kill`) and deleted temporary AVD `fm_t009_api36`; existing `MedicalTests_API36` AVD was left untouched.

### Limitations / Deferred Items

- **Android CI job (`.github/workflows/ci.yml`):** Deferred (`not verified` / not added) because `T006` CI infrastructure does not exist yet.
- **Root docs (`AGENTS.md`, `docs/architecture/README.md`):** Updated separately by the orchestrator outside this worker's file boundary.
- **Physical device & older API emulator testing:** Verified on API 36 emulator and Robolectric SDK 34; physical Android devices and API 26–35 emulators were not run in `T009`.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
