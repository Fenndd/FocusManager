---
id: T111
title: Implement Android baseline app enforcement and session recovery
milestone: M3
status: done
depends_on: ["T008", "T009", "T110"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/apps/AndroidSystemPackageQueries.kt", "src/Android/app/src/main/java/com/focusmanager/android/apps/SystemComponents.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/FocusSessionScreen.kt", "src/Android/app/src/main/res/xml/app_detection_service.xml", "tasks/T111-implement-android-baseline-app-enforcement-and-recovery.md", "src/Android/app/src/main/java/com/focusmanager/android/enforcement/**", "src/Android/app/src/main/java/com/focusmanager/android/service/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/**", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/enforcement/**"]
---

# T111 — Implement Android baseline app enforcement and session recovery

## Goal

Implement the Android application-blocking runtime in `FocusSessionService` (`specialUse` FGS + `UsageStatsManager` 250 ms polling + full-screen `BlockingActivity` + API 29+ `SYSTEM_ALERT_WINDOW` BAL gate + optional `AccessibilityService` fallback + `BOOT_COMPLETED` session recovery) aligned with accepted `ADR-0010` and `SM-002`–`SM-005`.

## Sources

- [Applications](../docs/spec/apps.md) (`APP-001`, `APP-002`, `APP-004`, `APP-005`, `APP-007`)
- [Sessions](../docs/spec/study-mode.md) (`SM-001`–`SM-006`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-001`, `AND-003`, `AND-006`)
- [Owner decisions](../docs/spec/decisions.md) (`K2` no automatic desktop background-app snapshot on Android; policy-compliant self-control limits; emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository); `L2` offline operation)
- Accepted [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md), [T008](T008-research-android-enforcement-and-ui.md), [T009](T009-bootstrap-android-projects.md), [T110](T110-implement-android-installed-app-picker-and-exceptions.md), [test-vectors/README.md](../test-vectors/README.md) (`empty-lists.json`)

## Scope

In scope:
1. Kotlin `AppRuleEvaluator` matching exact package names (`APP-002`, no filename fallback), supporting allowlist/blocklist modes (`APP-001`), empty-list no-restriction (`APP-004`, consuming app cases in `test-vectors/empty-lists.json` via Gradle test configuration), and always exempting `T110` Protected System Components plus enabled ordinary Default Exceptions (`AND-003`, `APP-005`, `APP-007`), plus `SM-006` empty-category warning for the app list.
2. `FocusSessionService` (`specialUse` FGS) app-launch detector polling `UsageStatsManager.queryEvents` at ~250 ms (`ACTIVITY_RESUMED`/`PAUSED` on API 29+, `MOVE_TO_FOREGROUND`/`BACKGROUND` on API 26–28) while an Android session is active.
3. Full-screen Jetpack Compose `BlockingActivity` (`EN`/`RU` resources, showing blocked app and reason, returning home safely; **never** using `TYPE_APPLICATION_OVERLAY` per `ADR-0010`). On API 29+, check `Settings.canDrawOverlays()` before launching `BlockingActivity` from the FGS so denied overlay permission surfaces a degraded state rather than queuing stale intents (`ADR-0010`).
4. Optional `AccessibilityService` app-launch path (`TYPE_WINDOW_STATE_CHANGED`, `isAccessibilityTool` omitted, launching `BlockingActivity` without `SYSTEM_ALERT_WINDOW` and optionally invoking `GLOBAL_ACTION_HOME`) with automatic graceful fallback to the `UsageStatsManager` baseline whenever Accessibility is disabled, terminated (`am force-stop`), or blocked by Android 17+ Advanced Protection Mode.
5. `BOOT_COMPLETED` broadcast receiver (`RECEIVE_BOOT_COMPLETED`) restarting `FocusSessionService` if Room reports an active session (`SM-002`), active profile edit rejection (`SM-005`), clean restriction removal on session end (`SM-004`), `SM-003` immediate foreground blocking, and a `BlockedAttemptRecorder` / session lifecycle callback interface for downstream `T093`, `T103`, and `T107`.

Out of scope: installed-app picker & exception resolution (`T110`); website filtering (`T112`–`T114`); first-launch onboarding & OEM battery guides (`T115`); multi-profile composition (`T032`); strict-mode uninstall/settings blocking (`T030`, `T103`); cloud sync (`T038`). Note: edits to shared `AndroidManifest.xml`, `build.gradle.kts`, and `strings.xml` must run sequentially with `T110`/`T112`–`T115`.

## Acceptance Criteria

1. Unit tests verify `AppRuleEvaluator` across allowlist, blocklist, Protected System Components, enabled/removed ordinary Default Exceptions, and all `"app"` cases in `test-vectors/empty-lists.json`.
2. On API 26, API 29, and API 36 emulators, starting an offline session blocks forbidden app launches via `UsageStatsManager` + `BlockingActivity` (with `SYSTEM_ALERT_WINDOW` on API 29+) and leaves allowed apps plus Protected System Components reachable; when `SYSTEM_ALERT_WINDOW` is denied on API 29+ (and Accessibility is off), FGS does not queue stale `BlockingActivity` intents and reports degraded status.
3. Enabling the optional `AccessibilityService` blocks forbidden app launches without `SYSTEM_ALERT_WINDOW`, and disabling it falls back seamlessly to the `UsageStatsManager` baseline.
4. Immediately block an already foreground forbidden app on activation. Reject edits to active rules and exceptions. Verify session-end cleanup and recovery after reboot.
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device (`K2`) verification, including `UsageStats` latency, reboot recovery and OEM background behavior.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`; requires Android SDK and JDK 17/21).
- Emulator verification on API 26, API 29, and API 36: test allowlist/blocklist blocking, `SYSTEM_ALERT_WINDOW` granted vs denied BAL behavior on API 29+/36, optional Accessibility fallback, immediate foreground blocking and denied mid-session rule edits (`SM-005`), session-end cleanup (`SM-004`), and `adb reboot` `BOOT_COMPLETED` recovery (`SM-002`). Instrumented/connected Gradle test commands do not exist yet; record exact `adb` commands.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): verification on at least one physical Android device (`K2`).

## Open Questions

Update 2026-12-16: ADR-0010 is accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)); physical devices are checked in T156 (Q5).

1. SM-003 resolved by A6/D2. No initial exemption.
2. ADR-0010 was accepted on emulator evidence; Play Console `specialUse` FGS and optional `AccessibilityService` declarations remain release gates (`T082`).

## Result

2026-12-17: promoted from ready to implementation after T008, T009 and T110 acceptance and ADR-0010 R2/Q5. Scope includes the existing session screen for status and consent, and the optional service metadata. Play declarations and hardware checks remain separate.

- App rules and exceptions come from the T110 Room repository. The active snapshot matches exact packages, never display labels. Empty selections show a warning and start no detector. The existing active-edit rejection remains in force.
- The foreground service and the session screen report permission loss. The Usage Access app-op is checked at runtime, independently of declaring [PACKAGE_USAGE_STATS](https://developer.android.com/reference/android/Manifest.permission#PACKAGE_USAGE_STATS). API 29+ launches require a valid background-launch path. No application overlay is drawn.
- The optional Accessibility component requires affirmative disclosure consent in the app and separate system enablement; revoking consent disconnects it. Only package transitions are processed. Without Usage Access, Accessibility can detect new switches but cannot identify an app already in front before the first event. A missing baseline grant means degraded protection when the optional service is absent. The detector keeps no usage history, reads no screen content, and sends nothing over the network. The first usage query starts with 15 seconds and looks back for a lifecycle signal at most to boot or 24 hours, whichever is later. It cannot infer an app without an observable event.
- The blocking screen returns Home. Boot recovery reads the active Room flag and does not create sessions. Downstream attempt and lifecycle hooks are in-process only.
- Static checks: changed XML is well-formed, localized string keys match except for the non-translatable service subtype, and the optional service cannot retrieve window content. No Internet or QUERY_ALL_PACKAGES permission was added.
- AC1 and AC5 verified from `src/Android`: `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'` passed in 2m29s. Both Debug and Release ran the same 66 tests (16 new), zero skipped or failed. Lint: 0 errors, 6 warnings on the existing backup attribute, launcher resources and system queries. An initial lint failure was resolved by documenting the app-op and scoping the ProtectedPermissions exception solely to its manifest declaration.
- AC2-4 supporting evidence only: Robolectric API 34 covered Usage Access/overlay denial and revocation, an already-foreground app and subsequent pause, opt-in and withdrawal independent of service binding, stale-screen dismissal and Room active-only boot startup logic. The repository active-edit guard tests still pass. Pure tests cover the API permission matrix and source fallback. The merged release manifest has no Internet permission; the optional service requires the system binding permission. Whole-app force-stop also terminates the baseline, so no recovery while force-stopped is claimed.
- Independent review follow-up: the user-selected rules and ordinary exception settings remain fixed for the session, but current launcher, call/emergency and keyboard roles are queried immediately before each potential denial. When the platform query throws or Home/IME cannot be resolved, permit the app and report degraded protection. The picker still shows the subset of roles it can find.
- A successful launch call is not a verified denial. The screen must acknowledge the token for the current foreground decision after its draw pass and while resumed and focused. The service rechecks Room activity and the current permission path; stale tokens never record a denial. No acknowledgment within 1.5 seconds expires the request and surfaces degraded protection. The same observation does not retry; a new foreground, detection path or session can attempt again, with at least 500 ms between launches. Returning Home or ending the session invalidates the displayed token. The live permission and display path is still an emulator requirement.
- Follow-up verification: reran the same offline Gradle build and unit test command in 2m38s, 71/71 in each variant (5 new follow-up regressions), unchanged 0 lint errors / 6 existing warnings. No manifest changes from the preceding T111 result.
- Calling-role reliability: the strict check combines [public PackageManager device features](https://developer.android.com/reference/android/content/pm/PackageManager#FEATURE_TELECOM) with role evidence. A successful current default dialer query and either the system dialer or a trusted emergency handler are required when calling-related features are advertised, capability is unknown, or any calling role has been observed. Trusted emergency intent handlers must pass K2. Missing Telecom results never erase previous positive role evidence during the resolver lifetime. A tablet with no advertised calling features and no observed role need not resolve a dialer. Partial role evidence overrides negative feature flags; when the required role data is incomplete, allow the app and report degraded protection. The picker remains tolerant; no permissions changed.
- Calling-role checks: reran the same offline Gradle build and unit test command in 1m51s, 75/75 in each variant (4 new regressions), unchanged 0 lint errors / 6 existing warnings. Tested dialer loss after positive evidence, unknown capability, a tablet with no calling features or roles, contradictory flags vs discovered roles, and the API 26 emergency fallback. No launch, consent or manifest changes.
- Open: runtime verification on API 26/29/36 (AC2-4). The SDK includes the emulator executable and the three system images, but both `emulator -list-avds` and `avdmanager list avd -c` returned no configured test AVDs. No virtual devices were created or changed; no phone was used. Unit checks do not substitute for real BAL decisions, service binding, Home navigation, or reboot delivery.

**Integration (2026-12-17).** The integration agent verified parity across 115 translatable keys, no Internet or broad package visibility in the source manifest and no accessibility window content access. This earlier handoff covered offline build and test outputs only. [S7](../docs/spec/decisions.md#s7-t111-android-baseline) records the delegated implementation choices. AC2–AC4 still require owner-run native verification. No successful live blocking, reboot delivery, physical-device check, or store approval is implied.

**Provisional implementation acceptance (2026-12-18).** The baseline own-app Android detector, consent/degraded paths, confirmed blocking-screen handoff, active-edit guard and recovery implementation are accepted. Reviewed build evidence includes 75 tests per variant; T142 separately supplied only the scoped API 26 normal-blocklist/reboot evidence. The API 26/29/36 baseline matrix has not passed in full. Under [S81](../docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), the owner delegated acceptance after independent review and took the outstanding complex check(s) for final QA. Marked `done` for implementation scheduling, not platform sign-off. See the [owner QA checklist](../docs/reviews/owner-manual-qa.md); no new platform run or pass is claimed.
