# ADR-0010: Android Application-Blocking Foundation Mechanisms

> **Owner update, 2026-12-14 (T121).** D1/D2 select the foundation direction and immediate foreground blocking. K2 still applies. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-11

## Context

FocusManager on Android is a single Kotlin + Jetpack Compose application with local Room storage (`AND-001`, `ADR-0005`, `ADR-0006`) supporting Android 8.0+ (`minSdk 26`, `AND-006`) and distributed exclusively through Google Play (`H1`). [Owner decision K2](../../spec/decisions.md#k2-android-protection-and-validation) (2026-11-18) established the product direction:

- Follow a Google Play compliant self-control model; do not promise prevention of disabling or uninstalling without validated, policy-compliant evidence.
- Evaluate `AccessibilityService` per concrete feature purpose with policy review, disclosure, consent, and Play Console approval; no blanket anti-disable/anti-uninstall authorization.
- A persistent foreground-service notification is acceptable.
- Preserve functional phone operation and emergency access (`AND-003`) without automatically exempting all Settings, Play Store, or package installers.
- K2 item 6 asked for both emulator and real-device prototype evidence before owner acceptance. Decision Q5 of 2026-12-16 replaces that timing: the ADR is accepted on emulator evidence, and real-device and aggressive-OEM evidence is collected in one final validation task, [T156](../../../tasks/T156-validate-on-physical-android-devices.md), not as a precondition of individual tasks (see "Unverified / deferred" below).

`T008` prototyped the foundational app-detection, blocking-screen, essential-exception, `specialUse` foreground-service lifecycle, and optional `AccessibilityService` layers on Android API 26, API 29, and API 36 emulators (`targetSdk 36`). Website filtering (`T044`) and advanced content/triggers/protection (`T030`) remain separate research gates.

## Decision

The owner accepted these decisions on 2026-12-16 ([decisions R2](../../spec/decisions.md#r2-android-adrs)), on emulator evidence and with the device rule in item 7.

1. **Tiered application-detection architecture (owner decisions D1/D2):** a foreground service with a persistent notification, usage events, a blocking screen and, where justified for a concrete purpose, an optional Accessibility service.
   - **Baseline (Play-safe, required):** `specialUse` foreground service (`FOREGROUND_SERVICE_SPECIAL_USE` + `android.app.PROPERTY_SPECIAL_USE_FGS_SUBTYPE` manifest property + Play Console declaration/video) polling `UsageStatsManager.queryEvents` (`ACTIVITY_RESUMED` on API 29+, `MOVE_TO_FOREGROUND` on API 26–28) at ~250 ms while a session is active.
   - **Optional layer (graceful degradation):** `AccessibilityService` (`TYPE_WINDOW_STATE_CHANGED`) enabled only when the user opts in for Accessibility-dependent features (or lower-latency / no-overlay blocking), gated by Google Play's Accessibility declaration, separate prominent in-app disclosure/consent, and fallback to the UsageStats baseline if refused, OEM-disabled, or blocked by Android 17+ Advanced Protection Mode.
2. **Blocking presentation (`BlockingActivity`, not `TYPE_APPLICATION_OVERLAY`):**
   - Present a full-screen Jetpack Compose `BlockingActivity` (with `performGlobalAction(GLOBAL_ACTION_HOME)` as an additional helper when Accessibility is active).
   - Do **not** rely on `TYPE_APPLICATION_OVERLAY` windows as the blocking surface: API 36 hides non-system overlays over `com.android.settings` (`mForceHideNonSystemOverlayWindow=true`).
   - **BAL permission gate:** On API 29+, launching `BlockingActivity` from the FGS without `AccessibilityService` requires `SYSTEM_ALERT_WINDOW` (`Settings.canDrawOverlays()`). The app must check `Settings.canDrawOverlays()` before calling `startActivity()` from the FGS (calling it blindly when denied queues a stale intent on API 29/36) and surface missing-permission status in `AND-004`. When `AccessibilityService` is active, it can launch `BlockingActivity` without `SYSTEM_ALERT_WINDOW`.
3. **Package visibility (`<queries>`, no `QUERY_ALL_PACKAGES`):**
   - Declare narrow manifest `<queries>` entries (`ACTION_MAIN`/`CATEGORY_LAUNCHER`, `CATEGORY_HOME`, `ACTION_DIAL`, `android.view.InputMethod`, emergency dialer intents) instead of `QUERY_ALL_PACKAGES`. Essential system exceptions (`AND-003`: launcher, dialer, emergency dialer, IMEs, `com.android.systemui`) and launchable user apps resolve cleanly under `<queries>` on API 26, 29, and 36.
4. **Power management and boot recovery:**
   - Use `BOOT_COMPLETED` to restart the `specialUse` FGS when an active session needs recovery (`SM-002`); verified allowed on API 26, 29, and 36 (`targetSdk 36`).
   - For `AND-007`, use the general [battery optimization Settings list](https://developer.android.com/reference/android/provider/Settings#ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS) only on an explicit user action. Do not send an app-specific exemption request (`ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS`) without explicit Google Play approval. The list supplies no result; returning from it or changing an OEM setting does not establish an exemption. Clear only the standard advisory after a fresh positive observation for FocusManager; an unreadable observation remains unverified. If there is no matching screen, keep the manual guidance available.
   - The [Android battery guide](../../../src/Android/BATTERY_GUIDE.md) provides optional per-app, model-specific instructions in English and Russian. Avoid global toggles or unrelated autostart settings, fall back to a manual search when the matching menu is unavailable, and do not infer background survival or active blocking. The guide is documentation only; native integration remains in [T115](../../../tasks/T115-implement-android-permission-onboarding-and-battery-guide.md) and real-device evidence in [T156](../../../tasks/T156-validate-on-physical-android-devices.md).
5. **Strict-mode / anti-uninstall / settings blocking (`PROT-007`, `PROT-008`):**
   - Not promoted by this ADR. Google Play's Accessibility policy explicitly prohibits using the Accessibility API to *"prevent the ability for users to disable or uninstall any app or service unless authorized by a parent or guardian through a parental control app or by authorized administrators through enterprise management software"*.
   - Emulators confirmed `am force-stop` permanently stops both the FGS and `AccessibilityService` (clearing `enabled_accessibility_services`). `PROT-007`/`PROT-008` remain in `research` under `T030`, with truthful UI warnings (`PROT-009`).
6. **Build baseline for `T009`:**
   - Single Gradle application module (`src/Android/`, `AND-001`), `minSdk 26`, `compileSdk`/`targetSdk 36`+, Kotlin + Jetpack Compose + Room. Specific DI/library choices beyond `ADR-0005`/`ADR-0006` require their own ADR or `T009` record.
7. **Immediate blocking and device evidence (owner decisions OD D1/D2, Q5, R2):**
   - On activation of a profile, access to forbidden applications is denied immediately, including the application that is in the foreground at that moment (OD D1/D2). Essential exceptions (`AND-003`) and the default exceptions (`L6`) are retained.
   - K2 device evidence stays required, but it is collected on physical devices only in the final validation task [T156](../../../tasks/T156-validate-on-physical-android-devices.md) (Q5). Until then, emulator testing by agents is sufficient. If a mechanism fails on physical devices (for example a firmware that kills the foreground service), this ADR is revisited.

## Evidence

### Verified on Android Emulators (2026-12-11, throwaway APK `com.focusmanager.proto`, `minSdk 26`, `targetSdk 36`)

Tested on headless `google_apis` `x86_64` AVDs: API 26 (Android 8.0.0), API 29 (Android 10), and API 36 (Android 16), outside `src/`:

- **UsageStats polling (`queryEvents`):** 250 ms poll achieved 2–212 ms (API 26), 149–247 ms steady (API 29), and 183–211 ms (API 36) detection latency; 500 ms poll achieved 79–518 ms steady. Polling continued during screen-off (`KEYCODE_SLEEP`), Deep Doze (`dumpsys deviceidle force-idle`), and App Standby (`am set-inactive true`).
- **BAL from FGS:** Without `SYSTEM_ALERT_WINDOW`, `BlockingActivity` was **allowed** on API 26 and **blocked** on API 29 and API 36 (queuing a deferred intent). With `SYSTEM_ALERT_WINDOW`, `BlockingActivity` launched and took focus on API 26, 29, and 36 (~24–51 ms).
- **Overlay visibility:** `TYPE_APPLICATION_OVERLAY` was visible on Home across API 26/29/36 and over `com.android.settings` on API 26/29, but **hidden by the OS** over `com.android.settings` on API 36 (`mForceHideNonSystemOverlayWindow=true`).
- **`specialUse` FGS on cold `BOOT_COMPLETED` (`adb reboot`):** **Allowed** on API 26, 29, and API 36 (`getFgsAllowStart=BOOT_COMPLETED`, `types=0x40000000`, `isForeground=true`, running >82s without `ForegroundServiceStartNotAllowedException`).
- **`<queries>` package visibility (no `QUERY_ALL_PACKAGES`):** Resolved default launcher, default dialer, emergency dialer (`com.android.phone` / `com.android.server.telecom`), enabled IMEs, `com.android.systemui`, and 20–25 launchable apps on API 26, 29, and 36.
- **Optional `AccessibilityService`:** `BlockingActivity` BAL **without** `SYSTEM_ALERT_WINDOW` (`canDrawOverlays=false`) was **allowed** on API 26, 29, and 36. `performGlobalAction(GLOBAL_ACTION_HOME)` succeeded (`result=true`) on all three APIs. `am force-stop` terminated both FGS and AccessibilityService and cleared `enabled_accessibility_services` on all three APIs.

### Documented (Official Policy / Platform Sources, verified 2026-11-18 & 2026-12-11)

- Google Play Accessibility API policy: prohibits preventing users from disabling or uninstalling apps/services outside parental-control or enterprise management contexts (`support.google.com/googleplay/android-developer/answer/16558241`, `answer/9888170`, `answer/13986130`).
- Google Play `specialUse` FGS policy: requires `FOREGROUND_SERVICE_SPECIAL_USE`, manifest `PROPERTY_SPECIAL_USE_FGS_SUBTYPE`, and Play Console declaration + demonstration video (`developer.android.com/develop/background-work/services/fgs/service-types`, `support.google.com/googleplay/android-developer/answer/13392821`).
- Package visibility `<queries>` guidance (`developer.android.com/training/package-visibility/declaring`).

### Unverified / deferred (not a condition of accepting this ADR)

- **Physical Android devices and aggressive OEM power managers** (Samsung One UI, Xiaomi MIUI/HyperOS, Oppo/Realme ColorOS, Huawei, Vivo): FGS/Accessibility survival, `BOOT_COMPLETED` autostart restrictions, and OEM-specific essential package names. Collected in the final validation task T156 (Q5); the ADR is revisited if a mechanism fails there.
- **Browser/session sideloaded APK `ACCESS_RESTRICTED_SETTINGS` UI gate** on Android 13–16 (`adb install` is exempt from restricted-settings enforcement).
- **Android 17 (API 37) Advanced Protection Mode** behavior on non-tool `AccessibilityService` (no API 37 emulator image tested).
- **Google Play Console actual review outcome** for `specialUse` FGS and optional `AccessibilityService` declarations. This is a release condition owned by [T082](../../../tasks/T082-prepare-android-signed-builds-and-play-release.md), not a condition of this ADR.

## Alternatives Considered

1. **`AccessibilityService` as sole primary detector:** Rejected because Play Store review rejection, OEM Accessibility disabling, or Android 17 Advanced Protection Mode would break all app blocking with no fallback.
2. **`TYPE_APPLICATION_OVERLAY` as primary blocking screen:** Rejected because API 36 hides non-system overlays over Settings (`mForceHideNonSystemOverlayWindow=true`) and Compose-in-Service overlay windows require fragile manual lifecycle/saved-state wiring.
3. **`QUERY_ALL_PACKAGES` permission:** Rejected because `<queries>` empirically resolves all `AND-003` essential packages and launchable user apps on API 26–36 without triggering Play's high-scrutiny `QUERY_ALL_PACKAGES` declaration.
4. **Device Admin / Device Owner for `PROT-007`/`PROT-008`:** Rejected for consumer Google Play distribution (`H1`); consumer Device Admin lacks removal protection since Android 7, and Device Owner requires unprovisioned/factory-reset provisioning.

## Consequences

- **Easier:** `T009` can bootstrap a Play-aligned `minSdk 26` / `targetSdk 36` single-module app with `<queries>` and a `specialUse` FGS scaffold; `T031` can decompose enforcement cleanly into UsageStats + `BlockingActivity` baseline, optional Accessibility layer with fallback, and `AND-004`/`AND-007` permission/battery onboarding.
- **Harder:** On API 29+, the UsageStats baseline requires both Usage Access and `SYSTEM_ALERT_WINDOW` (unless Accessibility is granted), which increases first-launch permission steps (`AND-004`). Real-device OEM testing (T156) and the Play Console declaration review (T082) remain required before shipping, but they are not conditions of this ADR.
- **Tasks arising / affected:** `T009`, `T031`, `T044`, and `T030` align to this foundation, accepted by the owner on 2026-12-16 on emulator evidence (the `K2` device evidence is collected in T156).
