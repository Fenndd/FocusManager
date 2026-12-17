---
id: T144
title: Start Android automatic blocking on launch with the startup selection
milestone: M5
status: done
depends_on: ["T140", "T142"]
area: ["tasks/T144-start-android-automatic-blocking-on-launch.md", "src/Android/app/src/main/java/com/focusmanager/android/profiles/startup/**", "src/Android/app/src/test/java/com/focusmanager/android/profiles/startup/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/main/java/com/focusmanager/android/data/ProfileStorageMigration.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileDao.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileRows.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileRepository.kt", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/java/com/focusmanager/android/service/SessionRecoveryReceiver.kt", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/ProfileStorageMigrationTest.kt", "src/Android/app/src/test/java/com/focusmanager/android/enforcement/BootRecoveryTest.kt", "src/Android/app/schemas/com.focusmanager.android.data.FocusManagerDatabase/5.json", "src/Android/app/src/main/res/values/profile_strings.xml", "src/Android/app/src/main/res/values-ru/profile_strings.xml"]
---

# T144 — Start Android automatic blocking on launch with the startup selection

## Goal

When automatic blocking is enabled, start new sessions for the resolved PRF-007 selection at the Android launch event defined by T032 Q3, without affecting recovery of active sessions.

## Sources

- [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-003](../docs/spec/study-mode.md#sm-003-immediate-application-blocking)
- Owner decisions [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection); engineering decision [S20](../docs/spec/decisions.md#s20-t144-once-per-android-boot)
- [T140](T140-implement-android-profile-storage-and-session-set.md) and [T142](T142-adopt-profile-composition-in-android-app-enforcement.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Consumes T142's verified single-writer storage/service handoff, not its open native API 26/29/36 OS enforcement or activity-rendering checks.

In scope:
1. Use the existing unlocked-boot receiver or the first visible app entry per Q4. A strictly newer trusted nonnegative Android boot count is claimed once in the same Room transaction as eligible starts. Claim even if disabled or the selection is empty; an unavailable or regressed count never starts or resets anything.
2. With the toggle on, Explicit may start missing normal profiles only. Skip missing or unreadable profiles; LastUsed observes ongoing manual sessions and never creates a session. Existing active sessions win regardless of source. Recover valid existing sessions independently, outside the startup transaction, even if the option is off or unavailable.
3. Update the existing EN/RU startup explanation to match the verified behavior. Do not change permissions, protection levels or service enforcement.

Out of scope: the setting UI (T141), trigger-started sessions (T093), Linux (J1).

## Acceptance Criteria

1. Unit tests cover toggle off, `lastUsed`, `explicit`, skipped deleted profiles, unchanged recovered sessions and no duplicates on repeated launch handling.
2. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes; an emulator run records the behavior or reports it as not verified.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.

## Open Questions

None. T032 Q3 was answered in [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions).

## Result

Implemented by the delegated Android executor (Astra 6.3 High). The unlocked boot receiver and the
first visible app entry share the T144 coordinator. Reading Android's boot count does not require
a new permission. A trustworthy zero is valid; absent and invalid provider values never claim.
An older or already-claimed count never changes the database. A malformed persisted marker is
detected before Room can coerce it and is retained unchanged.

Migration 4 → 5 adds an empty local boot-claim table, preserving all prior entities and data.
A single transaction claims the boot and considers the current opt-in and explicit selection.
Missing, protected or unreadable profiles are skipped; any existing active cause wins even if
its source is unknown. Turning the toggle on after a claim does not launch a second attempt.
LastUsed does not create sessions, and launch does not rewrite user preferences. The existing
recovery path runs separately after the transaction; an OS service denial does not undo
committed sessions, and the next visible opening can retry recovery. The EN/RU startup
explanation describes this behavior without promising protection.

- AC1 verified by 14 new synthetic tests. Covered true zero, off/no/empty/unknown preferences,
  LastUsed, mixed Explicit selections, raw invalid and regressed markers, duplicate and concurrent
  launches, manual-start race, transactional rollback, DB reopen, independent recovery after service
  denial or storage failure, and v4 migration. The existing entries and shared settings adapter
  were also checked under Robolectric; no real service or device was started.
- AC2: from `src/Android`, `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  passed in 2m52s. Debug and Release each passed 139/139 with zero failures, errors or skips; lint
  reported 0 errors and 6 existing warnings. The exported v5 schema retains all 12 v4 entity
  definitions and adds only the boot-claim entity.
- Not verified: actual boot delivery, first visible entry and foreground service behavior on API
  26/29/36 emulators. No existing AVD definition was identified by the project, and this work did
  not create one. Live protection still depends on T142 and Android system capability; no physical
  device verification, website filtering or new privilege is claimed.

**Delegated acceptance (2026-12-17).** The integration agent provisionally accepted the independently reviewed result at `125e289` under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting). Both variants passed 139 tests each. AC2 permits recording the emulator check as **not verified**. This does not close T142 or T111 platform checks.
