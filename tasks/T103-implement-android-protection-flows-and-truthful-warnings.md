---
id: T103
title: Implement Android protection flows, storage and truthful limit warnings
milestone: M7
status: planned
depends_on: ["T102", "T093", "T030", "T031"]
area: ["tasks/T103-implement-android-protection-flows-and-truthful-warnings.md", "src/Android/app/src/main/java/com/focusmanager/android/protection/ui/**", "src/Android/app/src/main/java/com/focusmanager/android/protection/data/**", "src/Android/app/src/main/java/com/focusmanager/android/protection/platform/**", "src/Android/app/src/main/java/com/focusmanager/android/service/FocusSessionService.kt", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/main/res/values/strings_protection.xml", "src/Android/app/src/main/res/values-ru/strings_protection.xml", "src/Android/app/src/test/java/com/focusmanager/android/protection/data/**", "src/Android/app/src/androidTest/java/com/focusmanager/android/protection/**"]
---

# T103 — Implement Android protection flows, storage and truthful limit warnings

## Goal

Connect the Android protection domain to the app: persist protection state in Room, supply the Android time and visibility inputs, show the exit and emergency-exit screens, and present only truthful strict-mode limitations under the K2 policy-compliance rules.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels)–[PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [AND-001](../docs/spec/platforms/android.md), [AND-007](../docs/spec/platforms/android.md), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state).
- [K2](../docs/spec/decisions.md#k2-android-protection-and-validation): Google Play compliant model; no promise to prevent uninstalling or disabling without technical and policy evidence; Accessibility is not blanket authorization for anti-disable behavior; settings, Play Store and installers are not exempt or blocked wholesale; mechanism acceptance needs emulator coverage; the physical-device check moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository). [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection) (exit wait only while the waiting screen is visible; display-off and device lock pause it).
- [T102](T102-implement-android-protection-domain-logic.md) (domain logic), [T093](T093-implement-android-trigger-runtime.md) (Kotlin protected clock and shared-vector tests), [T030](T030-research-android-advanced-capabilities.md) (strict-mode uninstall/settings evidence; owns any accepted anti-disable mechanism's own implementation task), [T031](T031-plan-android-enforcement.md) (session service and recovery tasks), proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md).
- Owner questions [P3 and P4](../docs/spec/protection.md#prot-002-friction), [P5](../docs/spec/protection.md#prot-004-strict-level), [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), [P9](../docs/spec/protection.md#prot-005-emergency-exit) (missing or tampered local records, which Android clear-data and reinstall can cause).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. Room entities, DAO and migration for protection state: the allowance ledger, the started-with protection (as P1(c) requires) and any resumable wait (P4(b)), with the P9 outcome for missing or corrupt records; state survives process death and `BOOT_COMPLETED` recovery.
2. Android adapters for the T102 ports (the protected clock itself comes from T093): visibility signals from the Compose lifecycle, display-off and device-lock broadcasts, and picture-in-picture or split-screen state as P4 defines.
3. Compose screens: protection level and parameter settings (mounted in the existing settings area; profile editors are T032 children), friction waiting screen with visible-time progress, code entry, strict state with emergency exit, and blocked-edit messages. English and Russian strings in the new resource files.
4. Gating of end-session, protection change and rule edit entry points in the existing session service by the T102 decision function.
5. A capability status that reports each strict-mode path as supported, partial, unsupported or unverified according to T030 evidence, with warning text that states limits truthfully (PROT-009, K2). Any anti-disable or settings-screen mechanism that T030 accepts is implemented by its own task, not here; until then the status is unverified or unsupported and no promise is shown.

Out of scope: the domain logic (T102); implementing uninstall protection or settings-screen blocking (T030 children, only if policy-compliant); profile/list editors and session recovery implementations (T031, T032 children); accountability partner (PROT-011); cloud sync of protection state; iOS; Linux.

## Acceptance Criteria

1. Instrumented or Robolectric tests show protection state and the allowance ledger survive process recreation and a simulated boot, and that the Room migration from the previous schema version preserves existing session state.
2. A friction, password and strict session each present the correct exit path in the UI; the waiting screen progresses only while resumed and the display is on and the device is unlocked, and resumes from the accumulated amount.
3. Device date changes select the correct quota ledger and rollback restores prior usage. Clock edits never shorten elapsed timers or exit waits.
4. The capability status and warnings match the T030 evidence: no text claims uninstall or disable resistance, or blocks an entire Settings, Play Store or installer, that T030 has not verified and accepted.
5. All strings exist in `values` and `values-ru`; `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android`.
6. Emulator checks are recorded as run or explicitly not verified (K2). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- From `src/Android`: `.\gradlew.bat build testDebugUnitTest --no-daemon` (existing command; requires Android SDK and JDK 17/21).
- Instrumented test command: not yet created for this project; do not invent it. Record the actual command used once `T009`/`T031` tooling provides one.
- Manual on an emulator (K2) (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): run each level, hide and restore the waiting screen, switch the display off, change the date and time, kill and restart the app, and reboot. Not verified until performed.

## Open Questions

- [P3/P4](../docs/spec/protection.md#prot-002-friction) (what counts as visible; resumable waits), [P5](../docs/spec/protection.md#prot-004-strict-level) (strict without an end time), [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention) (disclosure and acknowledgement) and [P9](../docs/spec/protection.md#prot-005-emergency-exit) (tampered records) gate the affected parts. T030 must first record which strict-mode mechanisms are policy-compliant.

## Result

Not started. Created by T034. No implementation or checks have been completed.
