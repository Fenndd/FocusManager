---
id: T140
title: Implement Android profile storage and the active session set
milestone: M5
status: planned
depends_on: ["T110", "T111", "T112", "T139"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/profiles/data/**", "src/Android/app/src/main/java/com/focusmanager/android/data/**", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/**", "tasks/T140-implement-android-profile-storage-and-session-set.md"]
---

# T140 — Implement Android profile storage and the active session set

## Goal

Store user-created Android profiles in Room with their mode and per-profile application and website lists, and keep independent active sessions per profile that feed the T139 evaluator and guard.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [SITE-003](../docs/spec/sites.md#site-003-input-normalization), [AND-006](../docs/spec/platforms/android.md)
- Owner decisions [K1 Q7/Q11](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) model, [T110](T110-implement-android-installed-app-picker-and-exceptions.md) app rules and Default Exceptions overrides, [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md) session recovery, [T112](T112-implement-android-site-vectors-and-method-selector.md) site rules, [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Edits of `FocusManagerDatabase.kt` run sequentially with T110–T115.

In scope:
1. Room entities, DAOs and a migration for profiles (name, mode, order, T021-compatible fields), per-profile application and website entries, local-only active sessions and the local `StartupProfileSelection` (off by default).
2. The migration moves no T110/T112 single-list baseline rows into a profile: the profile version starts with zero profiles (PRF-001 forbids seeded profiles; development data follows K1 Q11). Ordinary Default Exceptions overrides from T110 are kept.
3. A repository for profile CRUD and list edits with APP-006 and SITE-003 validation, guarded by T139 so active profiles are read-only.
4. Session start for one or more profiles, end by session ID and restart persistence, replacing the single session state used by T111 without changing its recovery entry point.

Out of scope: UI (T141), enforcement adoption (T142, T143), automatic blocking on launch (T144), synchronization (T038), Linux (J1).

## Acceptance Criteria

1. Room migration tests from the T110/T112 schema produce zero profiles and zero sessions with Default Exceptions overrides preserved.
2. Repository tests cover CRUD, mode change, duplicate and nonexistent application rejection, website normalization and rejection of every mutation of an active profile.
3. Two sessions persist across a simulated process restart; ending one leaves the other and the evaluator reflects only the remaining profile.
4. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.

## Open Questions

None.

## Result

Not started.
