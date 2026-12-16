---
id: T115
title: Implement Android permission onboarding and battery guidance
milestone: M3
status: planned
depends_on: ["T008", "T009", "T111", "T114"]
area: ["tasks/T115-implement-android-permission-onboarding-and-battery-guide.md", "src/Android/app/src/main/java/com/focusmanager/android/permissions/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/onboarding/**", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/permissions/**"]
---

# T115 — Implement Android permission onboarding and battery guidance

## Goal

Implement the Android first-launch permission onboarding flow, live missing-permission capability diagnostics (`AND-004`), and battery-optimization / OEM power-saving guidance (`AND-007`) across English and Russian UI resources.

## Sources

- [Android platform](../docs/spec/platforms/android.md) (`AND-004`, `AND-006`, `AND-007`)
- [Product localization](../docs/spec/product.md) (`GEN-002`, `GEN-005`)
- [Owner decisions](../docs/spec/decisions.md) (`K2` persistent FGS notification, per-feature Accessibility disclosure/consent, honest limits, emulator validation; physical-device validation moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository))
- Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`UsageStats` + `SYSTEM_ALERT_WINDOW` BAL gate on API 29+, `ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` instead of unapproved `ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS`, optional Accessibility + Android 17 Advanced Protection Mode detection)
- Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) (Accessibility site-filtering disclosure)
- [T008](T008-research-android-enforcement-and-ui.md), [T009](T009-bootstrap-android-projects.md), [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T114](T114-implement-android-browser-accessibility-site-filtering.md)

## Scope

In scope:
1. Centralized `AndroidPermissionChecker` inspecting live grant/availability state for: Usage Access (`AppOpsManager.OPSTR_GET_USAGE_STATS`), Display Over Other Apps (`Settings.canDrawOverlays()`, flagged required on API 29+ when Accessibility is not active per `ADR-0010`), Notifications (`POST_NOTIFICATIONS` on API 33+), optional `AccessibilityService` (including Android 17+ `AdvancedProtectionManager` detection when available), and Battery Optimization exemption (`PowerManager.isIgnoringBatteryOptimizations()`).
2. First-launch onboarding flow and persistent **Permissions & Protection Status** diagnostics screen (`AND-004`, `EN`/`RU` in `values/` and `values-ru/`) that:
   - Guides the user step-by-step only through permissions needed for enabled features (`AND-004`).
   - Shows prominent in-app disclosures before opening Accessibility consent (`K2`, `ADR-0010`, `ADR-0012`), plus guidance for Android 13+ Restricted Settings when testing non-Play builds.
   - Explicitly lists every missing permission alongside which FocusManager features are unavailable or degraded as a result (`AND-004`).
3. `AND-007` battery-optimization resilience UI: detects restricted battery status (`!isIgnoringBatteryOptimizations`), launches `Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` (never `ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS` unless Play-approved per `ADR-0010`), and provides localized (`EN`/`RU`) manufacturer-specific instructions (Samsung, Xiaomi/HyperOS, Oppo/Realme, Huawei, Vivo, Stock Android), noting honest OEM/force-stop limits (`K2`).

Out of scope: location / background-location / nearby-Wi-Fi permission flows for geofence and Wi-Fi triggers (owned by `T094` in M6), `NotificationListenerService` onboarding (`T070` in M8), telemetry consent prompts (`T074` in M10), `T083` release bilingual/TalkBack acceptance audit. Note: edits to shared `strings.xml` must run sequentially with `T110`–`T114`.

## Acceptance Criteria

1. Unit tests verify the capability-degradation mapping (`AndroidPermissionChecker` / status mapper) across combinations of missing Usage Access, missing `SYSTEM_ALERT_WINDOW` on API 26 vs API 29+, denied `POST_NOTIFICATIONS`, inactive Accessibility, and active battery optimization.
2. On first launch on API 26, API 29, and API 36 emulators, the onboarding flow guides through required permissions, honors prominent disclosures before Accessibility intents, and can be revisited from settings/status.
3. Denying any permission immediately surfaces the missing permission and the exact disabled/degraded feature in both English and Russian (`AND-004`, `GEN-002`).
4. When battery optimization restricts the app, `AND-007` flags the restriction, opens `ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` cleanly, and displays localized OEM instructions; once exempted, the restriction warning clears.
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device (`K2`) verification on at least one OEM phone, confirming real battery-settings intent resolution and OEM behavior.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`).
- Emulator walkthrough in `en` and `ru` locales on API 26, API 29, and API 36 testing first-launch onboarding, toggling each permission off/on, and verifying battery-optimization settings intent launch. Instrumented Gradle UI test commands do not exist yet; record exact `adb` and manual steps.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): verify settings intents (`USAGE_ACCESS_SETTINGS`, `MANAGE_OVERLAY_PERMISSION`, `ACCESSIBILITY_SETTINGS`, `IGNORE_BATTERY_OPTIMIZATION_SETTINGS`) and OEM instruction accuracy on real hardware (`K2`).

## Open Questions

Update 2026-12-16: ADR-0010 and ADR-0012 are accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)); physical devices are checked in T156 (Q5).

1. **Owner gates (`ADR-0010` & `ADR-0012`):** Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) and [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner before `T115` moves to `done` (physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md)).
2. **Release gate (`T083`):** Bilingual EN/RU and TalkBack accessibility verification of this onboarding flow is audited at release in `T083`.

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
