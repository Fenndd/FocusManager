---
id: T141
title: Implement Android profile management screens
milestone: M5
status: done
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

Created by [T032](T032-plan-profile-runtime-and-editors.md). T141 consumes the verified storage and session-set interface of T140, not live OS verification.

T141 provides feature UI and a typed session-command port. T142 owns the single application/service/recovery cutover, entry point and real command adapter. Do not introduce a second session writer. Both lists use one profile-wide mode. Refuse new protected starts and protected ends until T102/T103 support them. The injected production adapter must recheck protection transactionally; a disabled control is not an enforcement boundary.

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

Implemented the Compose profile list, editor, manual session choices and
startup settings with the T140-backed ViewModel in `ui/profiles`. The app picker and website editor
reuse T110/T112 presentation; the per-profile mode is shared between both rule lists. The feature preserves the legacy site
editor defaults. T142 supplies the app entry, service and guarded command adapter.

1. Verified by five focused ViewModel tests using synthetic Room data and an injected session command:
   empty state, CRUD, mode and list edits, all-level active read-only behavior, more than one manual
   profile, Q4 already-active no-op, ending only one session, and no dispatch for a batch containing an
   unsupported new protected start or for a protected end.
2. Verified via UI state and source binding: app and site counts independently show empty categories
   as unrestricted by this profile. Counts update as entries are added or removed in both modes.
   Both emulator runs rendered the empty-category warnings and exercised synthetic website-rule add/remove without opening the test domain. Application-rule mutations remain covered by the ViewModel fixtures; the emulator checks only opened and searched the application picker.
3. Verified across a file-backed Room reopen: off by default, both modes persist, saving does not
   start or end sessions. Last used is projected from surviving manual sessions only. The original
   notice marked startup unavailable; T144 now describes the opt-in launch and recovery rules.
   Both emulator runs verified the off default and persistence of explicit and last-used choices after app relaunch, with automatic blocking left off. Real boot delivery is not verified.
4. Verified: 48 new English/Russian resource keys and placeholders match; all 57 directly referenced resource keys
   referenced by this feature exist in both locales. The following Windows offline run succeeded;
   Android lint and both package builds passed. Debug and release each ran 91 tests (five focused
   T141 tests), with zero failures, errors or skips.

   ```powershell
   .\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'
   ```

5. Verified the actual T142-mounted profile route on isolated disposable API 26 and API 36 Google APIs
   x86_64 emulators using the exact reviewed Debug APK (SHA-256
   `791c6fea674671d225b3626ad7f84f99fe7234f6b586144b16f00426f7ecc1bc`). Both runs recorded all five
   screens: overview, editor, app picker, website editor, and startup settings, in 15 and 19
   matched screenshot/UI-hierarchy pairs respectively. Both verified no seeded profile, create,
   rename, delete, mode and warning states, synthetic site rules, and both startup modes persist
   with the setting off. API 36 also started two empty normal profiles through the UI, showed an
   active profile as read-only, ended one while the other remained active, and ended the last.
   API 26 recorded session selection but did not submit Start or End. No protected workflow,
   enforcement, device restart, permission grant, actual-app targeting, or native Russian
   rendering was verified. No personal device, original API 29 fixture or host settings were changed.
   The new private test profiles were removed after the process, transport and port checks passed.

Independent review of `cb0a303` confirmed the feature model and original checks. The current Android tree
`59a814f0fc8877bc788f0f4266874684f1222a1c` retains the independently reviewed 521 Debug and 521
Release test passes, zero failures or skips, and six existing lint warnings with no errors. Both
locales contain the 48 profile-specific keys with matching numbered placeholders and all 57 directly
referenced text keys. Under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting),
the delegated integration agent accepted T141 on 2026-12-17 after independent exact-artifact review
of both native runs. [S55](../docs/spec/decisions.md#s55-accept-the-mounted-android-profile-screens)
records the evidence and limits. T142's real restriction/recovery checks, T111 and T156 remain separate.
