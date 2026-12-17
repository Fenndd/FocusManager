---
id: T141
title: Implement Android profile management screens
milestone: M5
status: partial
depends_on: ["T140"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/ui/profiles/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/SiteRulesScreen.kt", "src/Android/app/src/main/res/values/profile_strings.xml", "src/Android/app/src/main/res/values-ru/profile_strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/ui/profiles/**", "tasks/T141-implement-android-profile-screens.md"]
---

# T141 — Implement Android profile management screens

## Goal

Let an Android user create, rename, delete and edit profiles, choose the mode, edit per-profile application and website lists, start or end manual sessions and configure the startup selection, in Compose.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [GEN-002](../docs/spec/product.md)
- Owner decisions [K1 Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T140](T140-implement-android-profile-storage-and-session-set.md), [T110](T110-implement-android-installed-app-picker-and-exceptions.md) picker and Default Exceptions view, [T112](T112-implement-android-site-vectors-and-method-selector.md) website editor

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). T141 consumes the verified storage and session-set interface of partial T140, not the pending legacy-runtime replacement or live OS verification.

T141 provides disconnected feature UI and a typed session-command port. T142 owns the single application/service/recovery cutover, entry point and real command adapter. Keep the existing app route unchanged until then; do not introduce a second session writer. Both lists use one profile-wide mode. Refuse new protected starts and protected ends until T102/T103 support them. The injected production adapter must recheck protection transactionally; a disabled control is not an enforcement boundary.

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

Partial. Implemented the disconnected Compose profile list, editor, manual session choices and
startup settings with the T140-backed ViewModel in `ui/profiles`. The app picker and website editor
reuse T110/T112 presentation; the per-profile mode is shared between both rule lists. The legacy site
editor defaults, app entry point, Room schema, manifest and services are unchanged.

1. Verified by five focused ViewModel tests using synthetic Room data and an injected session command:
   empty state, CRUD, mode and list edits, all-level active read-only behavior, more than one manual
   profile, Q4 already-active no-op, ending only one session, and no dispatch for a batch containing an
   unsupported new protected start or for a protected end.
2. Verified via UI state and source binding: app and site counts independently show empty categories
   as unrestricted by this profile. Counts update as entries are added or removed in both modes.
   Actual rendering has not been verified on an emulator.
3. Verified across a file-backed Room reopen: off by default, both modes persist, saving does not
   start or end sessions. Last used is projected from surviving manual sessions only. The settings
   screen says automatic startup is not available until T144; it does not promise boot enforcement.
4. Verified: 48 new English/Russian resource keys and placeholders match; all 56 resource keys
   referenced by this feature exist in both locales. The following Windows offline run succeeded;
   Android lint and both package builds passed. Debug and release each ran 91 tests (five focused
   T141 tests), with zero failures, errors or skips.

   ```powershell
   .\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'
   ```

5. Not verified: the API 26 and 36 emulator screens or the mounted app entry point. T142 owns the
   single runtime cutover; then verify the existing-app route and profile interactions on both
   emulator versions before closing T141. No AVD, test-only host or second session writer was added.

Independent review of `cb0a303` confirmed the disconnected feature, both 91-test reports and locale parity.
The integration agent provisionally accepted this scope only under S12. No live enforcement is claimed.
