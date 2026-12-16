---
id: T142
title: Adopt profile composition in Android application enforcement
milestone: M5
status: planned
depends_on: ["T111", "T140"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/enforcement/**", "src/Android/app/src/main/java/com/focusmanager/android/service/**", "src/Android/app/src/test/java/com/focusmanager/android/enforcement/**", "tasks/T142-adopt-profile-composition-in-android-app-enforcement.md"]
---

# T142 — Adopt profile composition in Android application enforcement

## Goal

Make Android application blocking and recovery use the effective restrictions of all active profiles in both modes, including Default Exceptions and Protected System Components.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state)–[SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [APP-001](../docs/spec/apps.md#app-001-blocking-launch), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [AND-003](../docs/spec/platforms/android.md)
- Owner decisions [K2](../docs/spec/decisions.md#k2-android-protection-and-validation), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [OD D1/D2](../docs/spec/decisions.md#od-android)
- [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T140](T140-implement-android-profile-storage-and-session-set.md), [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Shared manifest, Gradle and string edits run sequentially with T110–T115.

In scope:
1. Replace T111's single-list decision with the T139 evaluator over T140 active sessions, with T110 Protected System Components and enabled ordinary defaults as inputs.
2. Immediate foreground blocking on each session start and on recovery after boot (SM-002, SM-003, D2); ending one session recomputes restrictions from the rest (SM-004).
3. Expose the effective website restriction state for T143.

Out of scope: website filtering (T143), automatic blocking on launch (T144), protection flows (T103), Linux (J1).

## Acceptance Criteria

1. Unit tests with fake usage events show intersection, union and mixed-mode blocking of packages, ordinary default removal taking effect, protected components never blocked and the foreground app blocked at session start.
2. A simulated boot restores two sessions; ending one leaves only the other's restrictions.
3. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.
4. Emulator runs on API 26 and API 36 record the results, or report each as not verified. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.
- Emulator checks; record exact `adb` steps. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

None.

## Result

Not started.
