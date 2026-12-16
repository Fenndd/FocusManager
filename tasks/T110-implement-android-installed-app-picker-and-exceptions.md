---
id: T110
title: Implement Android installed-app picker and essential exceptions
milestone: M3
status: done
depends_on: ["T008", "T009"]
area: ["tasks/T110-implement-android-installed-app-picker-and-exceptions.md", "src/Android/app/src/main/java/com/focusmanager/android/apps/**", "src/Android/app/src/main/java/com/focusmanager/android/data/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/apps/**", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/apps/**"]
---

# T110 — Implement Android installed-app picker and essential exceptions

## Goal

Build the Android installed-application picker, package-name Room storage, and `AND-003`/`APP-007` (`L6`) exception resolver that separates non-removable **Protected System Components** from removable **Default Exceptions** without requesting `QUERY_ALL_PACKAGES`.

## Sources

- [Android platform](../docs/spec/platforms/android.md) (`AND-002`, `AND-003`, `AND-006`)
- [Applications](../docs/spec/apps.md) (`APP-002`, `APP-005`, `APP-006`, `APP-007`)
- [Owner decisions](../docs/spec/decisions.md) (`K2` essential-exception boundaries and no blanket Settings/Play Store/installer exemption; `L6` Default Exceptions and Protected System Components)
- [Product localization](../docs/spec/product.md) (`GEN-002` EN/RU string resources; `GEN-005` offline operation)
- Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`<queries>` package visibility, no `QUERY_ALL_PACKAGES`), [T008](T008-research-android-enforcement-and-ui.md), [T009](T009-bootstrap-android-projects.md)

## Scope

T112 is integrated at 8d53021. Use the existing Room v2 schema. AND-003 technical mapping uses public package resolution with API-specific fallbacks and no hardcoded utility packages.

On 2026-12-14 the owner authorized the picker, local storage and exception lists with emulator checks after T112. Partial T008 supplies the emulator evidence. Its physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete, [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)); ADR-0010 acceptance remains open for final acceptance. T111 enforcement is excluded.

In scope:
1. Installed-application discovery service using the narrow `<queries>` manifest declarations from `T009`/`ADR-0010` (`ACTION_MAIN`/`CATEGORY_LAUNCHER`, `CATEGORY_HOME`, `ACTION_DIAL`, `android.view.InputMethod`, emergency dialer intents — no `QUERY_ALL_PACKAGES`), returning package names, localized display names, and launcher icons (`AND-002`, `APP-006`).
2. Room entities, DAOs, and migration (extending `FocusManagerDatabase` from `T009`) to store application rule entries by exact package name (`APP-002`), active app-list mode (`allowlist` / `blocklist` for single-list M3 baseline), and enabled/removed state for ordinary default exceptions; reject nonexistent packages and duplicates (`APP-006`).
3. `AND-003` / `APP-005` **Protected System Components** resolver returning non-removable technical exclusions: FocusManager itself, default `HOME` launcher, `com.android.systemui`, default dialer and platform/preloaded emergency dialer packages, and enabled IMEs (`InputMethodManager`).
4. `APP-007` / `L6` **Default Exceptions** resolver for the four owner-delegated ordinary defaults — Contacts, default SMS Messages app, Clock (alarms/timers), and Calculator — resolving one installed package per function via `RoleManager` on API 29+ (`Q+`) with explicit `PackageManager`/`Intent` default-handler fallbacks on Android 8–9 (`API 26–28`), avoiding duplicate Contacts entries when integrated into Phone, and never assuming hardcoded Google/OEM package names or installing missing utilities.
5. Jetpack Compose screens (`values/strings.xml` + `values-ru/strings.xml`, `GEN-002`): installed-application picker/list editor and the dedicated **Default Exceptions** / **«Исключения по умолчанию»** view with a distinct **Protected System Components** / **«Защищённые компоненты системы»** section (`L6`), displaying each resolved package ID, function/reason, and toggle/remove state for ordinary defaults only.

Out of scope: multi-profile CRUD and `PRF-005` simultaneous profile composition (`T032`); runtime launch polling and `BlockingActivity` (`T111`); website rules (`T112`–`T114`); automatic exemption of Settings, Google Play Store, or package installers (`K2`). Note: edits to shared `FocusManagerDatabase.kt` and `strings.xml` must run sequentially with `T111`–`T115`.

## Acceptance Criteria

1. Installed-app discovery returns launchable applications with icons, display names, and exact package names on API 26, API 29, and API 36 without `QUERY_ALL_PACKAGES` in `AndroidManifest.xml`; adding a duplicate or nonexistent package is rejected (`APP-006`).
2. **Protected System Components** resolves FocusManager, the active launcher, `com.android.systemui`, dialer/emergency dialer, and enabled IMEs, displays them separately under the exact `L6` English/Russian label, and prevents user removal.
3. **Default Exceptions** resolves Contacts, default SMS, Clock, and Calculator (omitting absent utilities and avoiding duplicate Phone/Contacts rows) on both API 26–28 (without `RoleManager`) and API 29–36, allows removing/re-enabling ordinary entries, and persists overrides in Room across restarts. **API 36 restart persistence verified 2026-12-15; see Result evidence.**
4. No Settings, Google Play Store, or package-installer package is automatically added to ordinary defaults or protected components (`K2`, `L6`).
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`, with unit tests covering package-list deduplication, Room migration from `T009`, API 26–28 vs API 29+ exception resolution, and EN/RU string parity (`GEN-002`).
6. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device (`K2`) verification of OEM emergency dialer, default SMS, Contacts, Clock, and Calculator package resolution.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`; requires Android SDK and JDK 17/21).
- Inspect `src/Android/app/src/main/AndroidManifest.xml` to confirm `QUERY_ALL_PACKAGES` is absent.
- Emulator runs on API 26, API 29, and API 36 verifying installed-app picker, Default Exceptions vs Protected System Components display, ordinary-default removal persistence, and exact resolved package names. Instrumented/UI Gradle test commands do not exist yet; record exact `adb` and manual verification steps.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): check on at least one OEM phone (Samsung/Xiaomi/etc.) of device-specific dialer, emergency dialer, Contacts, SMS, Clock, and Calculator resolution (`K2`; not claimable from emulator-only runs).

## Open Questions

1. **Owner gate (`ADR-0010`):** Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) must be accepted by the owner before implementation moves to `done` (physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md)).
2. **Technical resolution (`AND-003`):** Resolved for the T110 implementation on 2026-12-14; see the technical mapping in [android.md](../docs/spec/platforms/android.md#and-003-system-applications). Physical-device OEM confirmation moved to [T156](T156-validate-on-physical-android-devices.md) (AC6).

## Result

Status `review`: implementation, independent review (NO FINDINGS), and checks below are complete, and every remaining acceptance criterion is verified; the AC6 physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete). Owner acceptance of ADR-0010 is pending. The implementation route was reported as claude / claude-sonnet-5-5 / high; runtime settings were not verified. This API 36 check requested gpt-6-luna / max; actual execution settings were not independently verified.

Implemented (`src/Android/app/src/main/java/com/focusmanager/android/`):
- `apps/`: `InstalledApp`/`InstalledAppSource` (launcher discovery via `ACTION_MAIN`/`CATEGORY_LAUNCHER`, one entry per exact package, sorted, with label and icon); `AppRuleRepository` (exact-package storage, duplicate/nonexistent/blank rejection, list mode, read-only while a session is active per SM-005/B1 inside each Room transaction); `SystemComponentResolver` with `SystemPackageQueries` and the `AndroidSystemPackageQueries` implementation of the AND-003 technical mapping (public package resolution, no `RoleManager`, `getSystemDialerPackage()` only on API 29+, chooser results omitted, K2 guard excluding Settings/Play/installer handlers from emergency, launcher-fallback and ordinary defaults, Contacts not repeated when already protected). The only fixed package is `com.android.systemui`.
- Room database version 3 with `MIGRATION_2_3` (`app_packages`, `app_rule_settings`, `default_exception_states`; overrides are keyed by function, not package) and exported schema `3.json`.
- `ui/apps/`: `AppRulesScreen`, `AppPickerScreen`, `DefaultExceptionsScreen` (separate **Protected System Components** / **Защищённые компоненты системы** section without controls; four ordinary defaults with removed/enabled switch) and view models.
- Manifest `<queries>` extended for contacts, calculator, `SHOW_ALARMS`, `SMS_DELIVER` and the K2 guard intents; no `QUERY_ALL_PACKAGES`.
- 53 EN/RU strings. Minimal wiring: `MainActivity` destinations, an **Applications** button in `FocusSessionScreen`, repository in `FocusManagerApplication`. `src/Android/README.md` records the API 36 restart-persistence result.

Checks:
- Verified: `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` -> BUILD SUCCESSFUL, 42/42 unit tests, no lint findings in new files. New tests: `SystemComponentResolverTest` (API 26/27/28 vs 29/33/36, merged reasons, K2, omitted absent utilities, unconfirmed SMS, Phone/Contacts dedup, failing query), `AndroidSystemPackageQueriesTest`, `InstalledAppSourceTest`, `AppRuleRepositoryTest` (duplicates, nonexistent, active-session rejection, persistence across reopen, migrations 2->3 and 1->3), `AppsResourcesTest` (EN/RU parity of keys and placeholders, exact L6 labels, no `QUERY_ALL_PACKAGES`, no hardcoded vendor/utility packages).
- Verified on synthetic emulators (google_apis x86_64, headless, AVDs `t110_api26/29/36`; steps via adb and UI Automator, logs in `.agent-local/t110/`): picker with icons, names and exact package names on API 26, 29 and 36; adding an app and listing it; Protected System Components (FocusManager, launcher, systemui, dialer, phone services/emergency, IMEs) shown separately from the removable defaults; API 26 resolved Contacts, Messages, Clock and Calculator; API 29 and 36 omitted Calculator (absent on API 29) or resolved the present ones; removing Clock (API 29) and Calculator (API 26) survived force-stop and relaunch; active session made the application list and exceptions read-only; Russian UI verified on API 36.
- **AC3 API 36 restart persistence — verified 2026-12-15:** On `t110_api36` (API 36), installed `app-debug.apk`, opened Applications → Default Exceptions, re-enabled then removed the default Messages SMS entry (`com.google.android.apps.messaging`), ran `adb shell am force-stop com.focusmanager.android`, relaunched `MainActivity`, and returned to the same entry. Its switch remained off and the row still displayed **Removed**. Before/after screenshots and UI hierarchies: `.agent-local/t110/api36_sms_removed_before_restart.png`, `.agent-local/t110/api36_sms_removed_before_restart.xml`, `.agent-local/t110/api36_sms_removed_after_restart.png`, `.agent-local/t110/api36_after_restart_exceptions.xml`.
- Emulator cleanup — verified: shut down `t110_api36` with `adb -s emulator-5554 emu kill`; deleted temporary AVDs `t110_api26`, `t110_api29`, and `t110_api36`. `adb devices -l` showed no devices and both AVD listing commands were empty afterward. `MedicalTests_API36` was not in the active SDK AVD inventory and was not targeted.

- Independent review (2026-12-15, Antigravity Gemini 4 Neon medium, Batch Review #2, commits `2d0efe4` and `c9cafb9`): NO FINDINGS.

Open items:
- Physical-device (K2) resolution of OEM dialer, emergency dialer, SMS, Contacts, Clock and Calculator is not verified; moved to [T156](T156-validate-on-physical-android-devices.md).
- Pending owner-only acceptance: ADR-0010.

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)): the only open gate, ADR-0010, was accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)); AC6 is in [T156](T156-validate-on-physical-android-devices.md).
