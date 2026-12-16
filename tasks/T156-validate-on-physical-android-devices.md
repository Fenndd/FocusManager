---
id: T156
title: Validate on physical Android devices after main development
milestone: M12
status: blocked
depends_on: []
area: []
---

# T156 — Validate on physical Android devices after main development

## Goal

Collect every physical-device and OEM-device acceptance criterion and check that was separated from the Android tasks, so that real-device evidence is gathered once, after main development is complete.

## Sources

- [Owner decision K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (mechanism acceptance needs emulator coverage plus physical-device evidence) and [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository) (2026-12-16: real-device testing happens only after all tasks are closed and main development is complete; until then emulator testing by agents suffices).
- [Android platform requirements](../docs/spec/platforms/android.md), [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) and [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md).
- The source tasks named in Scope. Each keeps its emulator criteria, a pointer to this task and its own history.

## Scope

In scope: the physical-device and OEM-device criteria and checks listed below, each moved out of its source task unchanged in meaning. Run them together on a documented device set, which must include at least one aggressive-OEM phone (for example Samsung, Xiaomi, Oppo/Realme, Huawei or Vivo) and the Android versions the owner approves.

Moved items:

- From [T008](T008-research-android-enforcement-and-ui.md): Prototype run of the application/service sample (launch detection, blocking screen, essential exceptions, service restart, power management) on a physical Android device plus one aggressive-OEM phone (Samsung, Xiaomi, Oppo/Realme, Huawei, Vivo; K2 item 6); record commands, device versions, permissions, lifecycle results and limits.
- From [T069](T069-implement-android-keyword-and-section-filtering.md): AC4 and Checks — physical-device checks of section blocking, keyword matching and bypass resistance (deep links, back-stack reentry), recording Android and target-app versions.
- From [T070](T070-implement-android-notifications-and-blocked-inbox.md): AC4 and Checks — physical-device checks of `NotificationListenerService` permission handling, active-session inbox viewing, bypass resistance and `NTF-001`/`NTF-002` behavior, including OEM-specific listener behavior.
- From [T074](T074-implement-android-telemetry-consent-and-withdrawal.md): Checks — manual physical-device verification of consent and withdrawal (airplane mode without an account, register with neither/one/both toggles, withdraw in Settings, force-stop and relaunch to confirm persistence).
- From [T076](T076-instrument-android-crash-and-usage-telemetry.md): Checks — physical-device Firebase DebugView / Crashlytics test crash: zero transmission when unconsented, independent toggling per purpose, immediate stop on withdrawal.
- From [T082](T082-prepare-android-signed-builds-and-play-release.md): Scope 3 and AC3 — install and smoke-check the signed release `.aab` on at least one physical Android device (single-app foreground service, permissions guidance, battery-optimization guidance; AND-001, AND-004, AND-006, AND-007); confirm availability of at least one physical device. (Play Console closed testing stays in T082.)
- From [T083](T083-verify-bilingual-accessibility-and-onboarding.md): Checks — the bilingual/accessibility/onboarding walkthrough on a physical Android device (TalkBack, font scaling).
- From [T084](T084-verify-cross-platform-offline-and-feature-parity.md): AC3 and Checks — offline-without-account scenarios and walkthroughs on a physical Android device; the battery-optimization guidance check on a physical device.
- From [T093](T093-implement-android-trigger-runtime.md): AC5 and Checks — physical-device evidence required by K2 for the Android schedule/network trigger runtime (device model, Android version).
- From [T094](T094-implement-android-usage-network-and-geofence-adapters.md): AC5 and Checks — physical-device evidence for the Android usage/launch, Wi-Fi and geofence adapters, including devices without Google Play services.
- From [T095](T095-implement-android-trigger-editors.md): Checks — physical-device runs of the Android trigger editor/permission screens (criteria 3-5).
- From [T103](T103-implement-android-protection-flows-and-truthful-warnings.md): AC6 and Checks — physical-device run of each protection level: hide and restore the waiting screen, switch the display off, change date and time, kill and restart the app, reboot.
- From [T107](T107-implement-android-local-statistics-store-and-collection.md): AC6 and Checks — manual run on one physical device with Usage access granted shows usage rows for apps actually used (K2).
- From [T108](T108-implement-android-statistics-screens.md): Checks — rendering of the Android statistics screens on a physical device.
- From [T110](T110-implement-android-installed-app-picker-and-exceptions.md): AC6 and Checks — physical-device (K2) verification on at least one OEM phone (Samsung, Xiaomi or similar) of the OEM emergency dialer, default SMS, Contacts, Clock and Calculator package resolution; not claimable from emulator-only runs. (T110 status -> review.)
- From [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md): AC5 and Checks — physical-device (K2) verification of the baseline enforcement mechanism on at least one device: UsageStats latency, reboot recovery, OEM background behavior.
- From [T114](T114-implement-android-browser-accessibility-site-filtering.md): AC5 and Checks — physical-device (K2) verification: Accessibility disclosure flow, Chrome and OEM browsers, real OEM Accessibility behavior, survival/degradation.
- From [T115](T115-implement-android-permission-onboarding-and-battery-guide.md): AC5 and Checks — physical-device (K2) verification on at least one OEM phone: settings intents (`USAGE_ACCESS_SETTINGS`, `MANAGE_OVERLAY_PERMISSION`, `ACCESSIBILITY_SETTINGS`, `IGNORE_BATTERY_OPTIMIZATION_SETTINGS`) and OEM instruction accuracy.
- From [T142](T142-adopt-profile-composition-in-android-app-enforcement.md): AC4 and Checks — physical-device run of Android application enforcement with profile composition (K2).
- From [T143](T143-adopt-profile-composition-in-android-website-filtering.md): AC3 and Checks — physical-device run of Android website filtering with profile composition and one supported browser, both modes (K2).
- From [T145](T145-verify-windows-and-android-profile-parity.md): AC2 and Checks — the scripted parity scenario and manual runs on a physical Android device.

Out of scope: emulator checks, which stay in the source tasks; Play Console closed testing and other store work that is not a device test (T082); fixing defects found (new tasks); any device test before every other task is closed and main development is complete.

## Acceptance Criteria

1. After all other tasks are closed and main development is complete, every moved item above is run on physical devices, and its outcome (verified, not verified or failed) is recorded here with device model, Android version and evidence, and in the Result of its source task.
2. Every defect found has a linked follow-up task; no moved item is reported as verified from emulator-only evidence.
3. Until then no physical-device test is required of any other task, and emulator evidence by agents suffices.

## Checks

Each moved item carries its own procedure in the quoted wording of Scope. After the validation run, confirm criterion 1 by inspecting the recorded outcomes, device models and Android versions in this Result and in each source task, and criterion 2 by inspecting the linked follow-up tasks.

## Open Questions

Which physical devices and Android versions the owner will provide for the final validation, and when main development is considered complete (an owner decision). No agent may infer either.

## Result

Blocked until all other tasks are closed and main development is complete (owner, 2026-12-16, decisions Q5); emulator evidence suffices until then.
