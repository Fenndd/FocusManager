---
id: T141
title: Implement Android profile management screens
milestone: M5
status: planned
depends_on: ["T140"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/ui/profiles/**", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/ui/profiles/**", "tasks/T141-implement-android-profile-screens.md"]
---

# T141 — Implement Android profile management screens

## Goal

Let an Android user create, rename, delete and edit profiles, choose the mode, edit per-profile application and website lists, start or end manual sessions and configure the startup selection, in Compose.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [GEN-002](../docs/spec/product.md)
- Owner decisions [K1 Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T140](T140-implement-android-profile-storage-and-session-set.md), [T110](T110-implement-android-installed-app-picker-and-exceptions.md) picker and Default Exceptions view, [T112](T112-implement-android-site-vectors-and-method-selector.md) website editor

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Edits of shared string resources run sequentially with T110–T115.

In scope:
1. Profile list with an empty state that offers creating the first profile; no seeded profile.
2. Profile editor with name, mode and per-profile application and website lists reusing the T110 picker and T112 editor; SM-006 indicators and warnings in both modes.
3. Active profiles read-only with an explanation; no mutation control is enabled (B1).
4. Manual start of one or more profiles, active session list and ending one session; protected levels follow existing protection behavior only where T102/T103 provide it.
5. Startup selection settings: automatic blocking off by default, last-used or explicit selection.
6. English and Russian strings.

Out of scope: Default Exceptions view (T110), trigger, protection, content and notification sections (T095, T103, M8 tasks), enforcement (T142, T143), synchronization, Linux (J1).

## Acceptance Criteria

1. ViewModel tests cover the empty state, CRUD, mode change, list edits, read-only active profiles and starting and ending sessions.
2. Empty-category warnings appear and clear as in SM-006.
3. Startup selection defaults to off and persists both modes.
4. All new text exists in both locales; `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.
5. An emulator run records the screens on API 26 and API 36, or reports them as not verified.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.
- Manual emulator run; instrumented UI test commands do not exist yet.

## Open Questions

None.

## Result

Not started.
