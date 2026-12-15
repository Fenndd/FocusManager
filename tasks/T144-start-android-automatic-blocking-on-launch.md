---
id: T144
title: Start Android automatic blocking on launch with the startup selection
milestone: M5
status: planned
depends_on: ["T140"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/profiles/startup/**", "src/Android/app/src/test/java/com/focusmanager/android/profiles/startup/**", "tasks/T144-start-android-automatic-blocking-on-launch.md"]
---

# T144 — Start Android automatic blocking on launch with the startup selection

## Goal

When automatic blocking is enabled, start new sessions for the resolved PRF-007 selection at the Android launch event defined by T032 Q3, without affecting recovery of active sessions.

## Sources

- [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-003](../docs/spec/study-mode.md#sm-003-immediate-application-blocking)
- Owner decisions [K1 Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection)
- [T140](T140-implement-android-profile-storage-and-session-set.md); enforcement of started sessions comes from [T142](T142-adopt-profile-composition-in-android-app-enforcement.md) and is not needed for these tests

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

In scope:
1. On the launch event answered in T032 Q3, start `autoStart` sessions for the stored selection when the toggle is on; nothing when off; deleted profiles are skipped.
2. Recovered active sessions are never ended, replaced or duplicated; one launch event starts at most one set of sessions.

Out of scope: the setting UI (T141), trigger-started sessions (T093), Linux (J1).

## Acceptance Criteria

1. Unit tests cover toggle off, `lastUsed`, `explicit`, skipped deleted profiles, unchanged recovered sessions and no duplicates on repeated launch handling.
2. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes; an emulator run records the behavior or reports it as not verified.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.

## Open Questions

T032 Q3: which Android event counts as "launching FocusManager" for PRF-007 (opening the app, process start, or device boot). This task stays `planned` until the owner answers in the specification.

## Result

Not started.
