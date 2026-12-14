# FocusManager Android (`src/Android`)

Single-module Kotlin + Jetpack Compose Android application (`com.focusmanager.android`) with local Room storage and a `specialUse` foreground service scaffold (`ADR-0005`, `ADR-0006`, `ADR-0010`, `AND-001`, `AND-006`, `GEN-002`).

> **Scope note (T009 bootstrap):** This project provides the buildable Android skeleton, Room-persisted session state, English (`values`) and Russian (`values-ru`) string resources, and the `FocusSessionService` foreground-service scaffold. App/website blocking and Firebase sync are intentionally out of scope until later M3 tasks.

## Prerequisites

- **JDK 17 or JDK 21** (`JAVA_HOME` configured)
- **Android SDK** (`ANDROID_HOME` or `ANDROID_SDK_ROOT` configured) with:
  - `platforms;android-36` (`compileSdk = 36`, `targetSdk = 36`, `minSdk = 26`)
  - `build-tools;36.0.0`
  - `platform-tools` (`adb`)
  - For emulator verification: `emulator` and a system image such as `system-images;android-36;google_apis;x86_64`

## Build and Unit Tests

Run all Gradle commands from `src/Android`:

### Windows (PowerShell)

```powershell
# Full build (assembles debug/release APKs, runs lint and unit tests)
.\gradlew.bat build

# Unit tests only (Room DAO/repository persistence + EN/RU localization checks)
.\gradlew.bat testDebugUnitTest

# Debug APK only
.\gradlew.bat assembleDebug
```

### Linux / macOS

```bash
./gradlew build
./gradlew testDebugUnitTest
./gradlew assembleDebug
```

## Emulator Launch and Verification

1. Create an Android 16 (API 36) emulator AVD if you do not have one:

```powershell
& "$env:ANDROID_HOME\cmdline-tools\latest\bin\avdmanager.bat" create avd `
  -n focusmanager_api36 `
  -k "system-images;android-36;google_apis;x86_64" `
  -d pixel_6
```

2. Start the emulator (headless example for automated verification; omit `-no-window` for interactive UI):

```powershell
& "$env:ANDROID_HOME\emulator\emulator.exe" -avd focusmanager_api36 `
  -no-window -no-audio -no-boot-anim -gpu swiftshader_indirect -no-snapshot-save
```

3. Wait for boot, install the debug APK, and launch `MainActivity`:

```powershell
& "$env:ANDROID_HOME\platform-tools\adb.exe" wait-for-device
& "$env:ANDROID_HOME\platform-tools\adb.exe" install -r app\build\outputs\apk\debug\app-debug.apk
& "$env:ANDROID_HOME\platform-tools\adb.exe" shell am start -n com.focusmanager.android/.MainActivity
```

4. Verify foreground service survival and persistence:
   - Toggle the **Focus session active** switch ON.
   - Confirm `FocusSessionService` is running in the foreground (`isForeground=true`):

```powershell
& "$env:ANDROID_HOME\platform-tools\adb.exe" shell dumpsys activity services com.focusmanager.android
```

   - Press Home or swipe the app screen away, then re-run `dumpsys activity services com.focusmanager.android` to confirm `FocusSessionService` stays active (`isForeground=true`).
   - Stop the process (`adb shell am force-stop com.focusmanager.android`) and relaunch `MainActivity` to confirm the switch restores its persisted ON state from Room.

## Project Layout

- `app/src/main/java/com/focusmanager/android/data/` — Room database (`FocusManagerDatabase`), `SessionStateEntity`, `SessionStateDao`, and `SessionStateRepository`.
- `app/src/main/java/com/focusmanager/android/service/FocusSessionService.kt` — `specialUse` foreground-service scaffold with persistent localized notification.
- `app/src/main/java/com/focusmanager/android/ui/` — Jetpack Compose `FocusSessionScreen`, `FocusSessionViewModel`, and Material 3 theme.
- `app/src/main/res/values/strings.xml` and `app/src/main/res/values-ru/strings.xml` — English and Russian localized strings (`GEN-002`).
- `app/src/test/java/com/focusmanager/android/` — JVM/Robolectric unit tests for Room persistence and localization coverage.

## Related Documents

- Platform specification: [docs/spec/platforms/android.md](../../docs/spec/platforms/android.md)
- Mechanisms ADR: [ADR-0010](../../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md)
- Bootstrap task: [T009](../../tasks/T009-bootstrap-android-projects.md)
