# FocusManager Android (`src/Android`)

Single-module Kotlin + Jetpack Compose Android application (`com.focusmanager.android`) with local Room storage and a `specialUse` foreground service scaffold (`ADR-0005`, `ADR-0006`, `ADR-0010`, `AND-001`, `AND-006`, `GEN-002`).

> **Scope note (T009 bootstrap):** This project provides the buildable Android skeleton, Room-persisted session state, English (`values`) and Russian (`values-ru`) string resources, and the `FocusSessionService` foreground-service scaffold. App/website blocking and Firebase sync are intentionally out of scope until later M3 tasks.
>
> **T110 (partial):** The installed-app picker, protected system components, and removable default exceptions are implemented. An API 36 emulator check confirmed that a removed default SMS exception remains removed after `force-stop` and relaunch. Owner-only K2 physical-device verification, ADR-0010 acceptance, and independent batch review remain open; see [T110](../../tasks/T110-implement-android-installed-app-picker-and-exceptions.md).
>
> **T112 (in progress):** Adds Kotlin website rule normalization (`SITE-003`) and matching (`SITE-002`, `SITE-004`) verified against the shared `test-vectors/`, Room storage of website patterns and list mode (database version 2 with migration `1 → 2`), and a localized **Website rules** editor reached from the session screen. Rules are read-only while the session is active (`SM-005`, owner decision B1). Websites are **not** blocked yet: browser enforcement belongs to T114. Per owner decision D3 there is no VPN, DNS tunnel or filtering-method selector.

**Battery settings for FocusManager:** [English guide](BATTERY_GUIDE.md#english) · [Руководство на русском](BATTERY_GUIDE.md#русский). The guide is a manual reference, not an in-app setting, a permission prompt, or proof that background operation is active.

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

# Unit tests only (Room persistence and migration, shared website vectors, EN/RU localization checks)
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

Website unit tests read `site-matching.json`, `site-normalization.json` and `empty-lists.json` in place from the repository's `test-vectors/` directory; Gradle passes its path as the `focusmanager.testVectorsDir` system property and the tests fail if a file is missing or has an unknown version. Do not copy the vector files into `src/Android/`. Room schemas are exported to `app/schemas/` for future migrations.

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

5. Verify the website rule editor (T112) with synthetic patterns only:
   - With the session OFF, open **Website rules**. Confirm the status card says website blocking is not active, the empty-list warning is shown and there is no VPN or method selector.
   - Add `https://Docs.Example.Com:8443/guide` and confirm it is stored as `docs.example.com`. Add `exa mple.com` (rejected as invalid) and `DOCS.EXAMPLE.COM/` (rejected as a duplicate).
   - Switch between **Allowlist** and **Blocklist**, force-stop and relaunch the app, and confirm the patterns and mode persist.
   - Turn the session ON and confirm the editor shows the read-only notice with input, mode and delete controls disabled. Turn it OFF and confirm editing works again.
   - Switch the device language to Russian and confirm every editor text is translated.

## Project Layout

- `app/src/main/java/com/focusmanager/android/data/` — Room database (`FocusManagerDatabase`, migrations), `SessionStateEntity`, `SessionStateDao`, and `SessionStateRepository`.
- `app/src/main/java/com/focusmanager/android/sites/` — `SiteInputNormalizer`, `SiteRuleMatcher`, website Room entities and DAO, and `SiteRuleRepository` (read-only while the session is active).
- `app/src/main/java/com/focusmanager/android/ui/sites/` — Compose `SiteRulesScreen` and `SiteRulesViewModel`.
- `app/schemas/` — exported Room schemas.
- `app/src/main/java/com/focusmanager/android/service/FocusSessionService.kt` — `specialUse` foreground-service scaffold with persistent localized notification.
- `app/src/main/java/com/focusmanager/android/ui/` — Jetpack Compose `FocusSessionScreen`, `FocusSessionViewModel`, and Material 3 theme.
- `app/src/main/res/values/strings.xml` and `app/src/main/res/values-ru/strings.xml` — English and Russian localized strings (`GEN-002`).
- `app/src/test/java/com/focusmanager/android/` — JVM/Robolectric unit tests for Room persistence, migration, shared website vectors and localization coverage.

## Related Documents

- Platform specification: [docs/spec/platforms/android.md](../../docs/spec/platforms/android.md)
- Mechanisms ADR: [ADR-0010](../../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md)
- Bootstrap task: [T009](../../tasks/T009-bootstrap-android-projects.md)
- Website rules task: [T112](../../tasks/T112-implement-android-site-vectors-and-method-selector.md); shared vectors: [test-vectors/README.md](../../test-vectors/README.md)
