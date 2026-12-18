---
id: T115
title: Implement Android permission onboarding and battery guidance
milestone: M3
status: done
depends_on: ["T008", "T009", "T111", "T114"]
area: ["tasks/T115-implement-android-permission-onboarding-and-battery-guide.md", "src/Android/app/src/main/java/com/focusmanager/android/permissions/**", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/src/test/java/com/focusmanager/android/permissions/**", "src/Android/app/src/main/res/values/permission_status_strings.xml", "src/Android/app/src/main/res/values-ru/permission_status_strings.xml", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/AppDetectionPanel.kt", "src/Android/app/src/main/res/values/battery_guidance_strings.xml", "src/Android/app/src/main/res/values-ru/battery_guidance_strings.xml", "src/Android/BATTERY_GUIDE.md", "src/Android/README.md", "docs/architecture/decisions/0010-android-app-blocking-mechanisms.md"]
---

# T115 — Implement Android permission onboarding and battery guidance

## Goal

Implement the Android first-launch permission onboarding flow, live missing-permission capability diagnostics (`AND-004`), and battery-optimization / OEM power-saving guidance (`AND-007`) across English and Russian UI resources.

## Sources

- [Android platform](../docs/spec/platforms/android.md) (`AND-004`, `AND-006`, `AND-007`)
- [Product localization](../docs/spec/product.md) (`GEN-002`, `GEN-005`)
- [Owner decisions](../docs/spec/decisions.md) (`K2` persistent FGS notification, per-feature Accessibility disclosure/consent, honest limits, emulator validation; physical-device validation moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository))
- Accepted [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`UsageStats` + `SYSTEM_ALERT_WINDOW` BAL gate on API 29+, `ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` instead of unapproved `ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS`, optional Accessibility + Android 17 Advanced Protection Mode detection)
- Accepted [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) (Accessibility site-filtering disclosure)
- [T008](T008-research-android-enforcement-and-ui.md), [T009](T009-bootstrap-android-projects.md), [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T114](T114-implement-android-browser-accessibility-site-filtering.md)

## Scope

Current slice: AC1 synthetic mapping, own-app evidence and revisitable bilingual AC3 status are mounted on a read-only Home route (S84). The optional S85/S87 app-blocking guide is reachable from Home on first launch. An available own-app snapshot permits a review action for Usage Access and, conditionally, overlay; only the user can open Settings or change a grant. S88 adds passive own-app Accessibility consent/connection status while the route is resumed. S90 adds optional API 33+ guidance and explicit app/session-notification Settings actions without requesting access. S91 adds an explicit Android 17+ Advanced Protection status check while resumed and accepts the reviewed own-app implementation provisionally; the current-source Android build and native walkthrough remain unrun. Preparation observations remain distinct from active-session status. It consumes no T114 live functionality, address-bar text or website enforcement; website capability stays unavailable. T111's owner-run API 26/29/36 checks remain unverified. Separate existing `AppDetectionPanel` behavior is unchanged: its battery advisory and explicit general battery-optimization Settings action stay distinct from read-only status, and unavailable grant observations are not presented as confirmed denials.

[S66](../docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner) lets T115 continue without T114's owner-run browser checks. Until the T114 runtime and consent flow exist, T115 must not report working website protection from own-app permission status or change the scope of its T111 dependency.

In scope:
1. Centralized `AndroidPermissionChecker` inspecting live grant/availability state for: Usage Access (`AppOpsManager.OPSTR_GET_USAGE_STATS`), Display Over Other Apps (`Settings.canDrawOverlays()`, flagged required on API 29+ when Accessibility is not active per `ADR-0010`), Notifications (`POST_NOTIFICATIONS` on API 33+), optional `AccessibilityService` (including Android 17+ `AdvancedProtectionManager` detection when available), and Battery Optimization exemption (`PowerManager.isIgnoringBatteryOptimizations()`).
2. First-launch onboarding flow and persistent **Permissions & Protection Status** diagnostics screen (`AND-004`, `EN`/`RU` in `values/` and `values-ru/`) that:
   - Guides the user step-by-step only through permissions needed for enabled features (`AND-004`).
   - Shows prominent in-app disclosures before opening Accessibility consent (`K2`, `ADR-0010`, `ADR-0012`), plus guidance for Android 13+ Restricted Settings when testing non-Play builds.
   - Explicitly lists every missing permission alongside which FocusManager features are unavailable or degraded as a result (`AND-004`).
3. `AND-007` battery-optimization resilience UI: detects restricted battery status (`!isIgnoringBatteryOptimizations`), launches `Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` (never `ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS` unless Play-approved per `ADR-0010`), and provides localized (`EN`/`RU`) manufacturer-specific instructions (Samsung, Xiaomi/HyperOS, Oppo/Realme, Huawei, Vivo, Stock Android), noting honest OEM/force-stop limits (`K2`).

Out of scope: location / background-location / nearby-Wi-Fi permission flows for geofence and Wi-Fi triggers (owned by `T094` in M6), `NotificationListenerService` onboarding (`T070` in M8), telemetry consent prompts (`T074` in M10), `T083` release bilingual/TalkBack acceptance audit. Note: edits to shared `strings.xml` must run sequentially with `T110`–`T114`.

## Acceptance Criteria

1. Unit tests verify the capability-degradation mapping (`AndroidPermissionChecker` / status mapper) across combinations of missing Usage Access, missing `SYSTEM_ALERT_WINDOW` on API 26 vs API 29+, denied `POST_NOTIFICATIONS`, inactive Accessibility, and active battery optimization.
2. On first launch on API 26, API 29, and API 36 emulators, the onboarding flow guides through required permissions, honors prominent disclosures before Accessibility intents, and can be revisited from settings/status.
3. Denying any permission immediately surfaces the missing permission and the exact disabled/degraded feature in both English and Russian (`AND-004`, `GEN-002`).
4. When battery optimization restricts the app, `AND-007` flags the restriction, opens `ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS` cleanly, and displays localized OEM instructions; once exempted, the restriction warning clears.
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device (`K2`) verification on at least one OEM phone, confirming real battery-settings intent resolution and OEM behavior.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`).
- Emulator walkthrough in `en` and `ru` locales on API 26, API 29, and API 36 testing first-launch onboarding, toggling each permission off/on, and verifying battery-optimization settings intent launch. Instrumented Gradle UI test commands do not exist yet; record exact `adb` and manual steps.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): verify settings intents (`USAGE_ACCESS_SETTINGS`, `MANAGE_OVERLAY_PERMISSION`, `ACCESSIBILITY_SETTINGS`, `IGNORE_BATTERY_OPTIMIZATION_SETTINGS`) and OEM instruction accuracy on real hardware (`K2`).

## Open Questions

Update 2026-12-16: ADR-0010 and ADR-0012 are accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)); physical devices are checked in T156 (Q5).

- **Release gate (`T083`):** Bilingual EN/RU and TalkBack accessibility verification of this onboarding flow is audited at release in `T083`.

## Result

Initial AC1-only implementation (2026-12-17, delegated executor, Astra 6.3 High).
The pure `AndroidCapabilityDiagnostics` mapper consumes explicit observations. It distinguishes
a requested configuration from active session intent, and neither implies runtime acknowledgement.
It reuses T111's `Detection.choose`, returning a candidate only if every possible completion
of unavailable observations agrees. App Accessibility requires app-purpose consent and a
connection; it never qualifies website filtering. No restriction means no app permission
prerequisite. Notification drawer visibility and battery optimization are independent advisories
rather than enforcement gates. The runtime notification permission applies from API 33 and is
distinct from app and channel visibility ([Android documentation](https://developer.android.com/develop/ui/compose/notifications/notification-permission)).

- AC1 verified by nine synthetic tests. The known-app matrix covers 192 combinations and the
  partial-fact oracle covers 972 snapshots (including the fully known subset) on API 26, 29, 33,
  and 36. Separate tests check the overlay requirement, no-consent fallback, switch-only app
  detection, unknown facts, independent battery and notification warnings, and website
  capability remaining unavailable.
- AC5 verified on this isolated commit from `src/Android`:
  `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  passed in 3m50s. Debug and Release each passed 343/343 including the nine new tests, with no
  failures, errors or skips. Lint: zero errors and six existing warnings. No combined-build claim.
- AC2, live AC3 and AC4 remain open: wire live capability observations and permission prompts into
  permission onboarding/status and the EN/RU disclosure routes; implement the Settings-only
  battery guidance and validate actual OEM behavior and the required emulator matrix.
  No Android permission, Settings API, mounted UI, manifest, native behavior or website enforcement
  is changed or verified by this increment. Physical-device checks remain in T156 and release
  accessibility audit in T083. No full-task acceptance claimed.

AC3 presentation slice (2026-12-17): one injected diagnostic snapshot produces EN/RU
status rows, not actions. Granted or candidate paths do not acknowledge app blocking.
A missing Usage Access grant surfaces even when consented Accessibility can observe
new switches; it does not identify the initial foreground app without a new signal.
An explicit overlay denial with uncertain need is conditional, not a confirmed loss of
the optional Accessibility path. An unknown fact is not shown as a denial, and website
filtering stays unavailable regardless of consent for app detection. The drawer
advisory distinguishes an API 33+ permission observation from app and category
settings; neither it nor the separate battery advisory determines app enforcement.
This model increment did not provide a screen, live updates or emulator/OEM evidence.


- AC3 isolated verification: from `src/Android`, the existing offline one-worker
  `testDebugUnitTest build` command above (with a 512 MiB metaspace limit) completed
  successfully in 4m40s. Debug and Release each passed 461/461 (57 suites; eight new
  tests; no failures, errors or skips). Lint reported zero errors and six existing
  warnings. Tests check changing snapshots, API 26/29/33/36 permission distinctions,
  separate drawer and battery advisories, unsupported website filtering and all 35
  routed EN/RU resource pairs (the locale test uses a synthetic API 34 context).
  No live or combined verification is claimed.


**Detached Compose increment (2026-12-17).** The read-only status screen consumes a
caller-supplied diagnostic snapshot and displays the existing EN/RU heading/detail
pairs in a scrollable list. It keeps missing, uncertain, unnecessary and unavailable
states separate through the existing presentation mapping; the screen title and
introduction explicitly limit what those observations show. There are no consent or
other callbacks, effects, live readers, navigation mounts, Settings links or actions.
This does not implement first-launch guidance, revocation delivery, Android intents,
battery/OEM guides, app or website enforcement, or device/physical verification.


- Isolated offline one-worker Gradle build from `src/Android` (same command as
  above with the 512 MiB metaspace limit) completed in 4m47s. Debug and Release each
  passed 490/490 tests (63 suites; no failure, error or skip) including one new
  Robolectric resource check for the English and Russian screen copy. All 37
  routed resource keys have locale parity. Lint: zero errors and six existing
  warnings. These checks cover source compilation and resources, not mounted
  rendering or permission events.


**Unmounted own-app snapshot increment (2026-12-17).** The adapter exposes only
this app's Usage Access app-op, overlay permission from API 29, notification
permission from API 33 or the earlier independent app-wide notification setting,
the importance of the existing focus-session channel, and battery exemption.
It neither records app-op usage nor reads usage data, Accessibility/consent,
notification contents, app lists or settings outside these approved own-app facts.
Absence, errored/unsupported app-op modes and failed observations stay unknown.
An ignored app-op indicates lack of an observed grant, not who set it or why.
On API 29+ the raw app-op mode preserves the
foreground-only distinction ([Android AppOps reference](https://developer.android.com/reference/android/app/AppOpsManager)).
Android 13's app-wide notification check uses the same notification grant
([AOSP service](https://android.googlesource.com/platform/frameworks/base/+/android-13.0.0_r83/services/core/java/com/android/server/notification/NotificationManagerService.java#7091)).
The separate pre-33 app setting is not applicable from API 33, is not read or
displayed twice, and does not make the drawer advisory unknown on its own. A
missing channel or grant observation remains unknown, and known restrictions
remain advisories, not app-enforcement decisions. No channel creation or changes
to permissions, service, foreground policy, app entry, or Settings are made.
Only injected fixture facts are used in tests; the Android facade, native T111
permission/launcher/enforcement/reboot path, T114 live browser path, onboarding,
permission revocation delivery, OEM behavior and all device gates remain unverified.


- Isolated offline one-worker Gradle build from `src/Android` (same command
  and memory bounds as above) completed in 4m56s. Debug and Release each passed
  521/521 tests (69 suites, no failures, errors or skips); lint reported zero
  errors and six existing warnings. Six new JVM tests use only injected fake
  facts to verify API gating across 26/28/29/32/33/36, known and inconclusive
  modes, the notification alias and channel distinction, failed probes,
  recapture, and cancellation. The Android facade compiled but was never
  instantiated or called in tests. No runtime or emulator verification is claimed.

**Battery guidance documentation (2026-12-17, delegated Astra 6.3 xhigh).** The
[Android battery guide](../src/Android/BATTERY_GUIDE.md) and its Android README link
provide matching EN/RU manual guidance for Samsung, Xiaomi/HyperOS, OPPO/realme,
Huawei, vivo, and stock Android/Pixel. The entries qualify the documented models or
software, limit optional changes to FocusManager, and share a fallback for menus
that do not match. ADR-0010 item 4 now links the guide and separates the generic
system list from observed standard exemption and OEM background behavior.

- Offline checks cover all six groups in both languages, manufacturer references
  against the reviewed source matrix (SHA-256
  `93987cc9564dbd06e8b0865e060954c1666921428eaeaa5e0d29b35163e7cbbc`), new local
  links/anchors, unchanged acceptance criteria and an unchanged Android app tree.
  This is documentation only; APIs and links were not exercised on a device.
- This documentation increment did not run a device, Settings or Gradle check.
  The mounted follow-up and remaining native AC4 validation are recorded below.

**Mounted battery advisory (2026-12-17).** The existing app detection panel
includes a separate EN/RU battery advisory and help for six OEM groups. The
read on lifecycle resume requests only this app's standard battery exemption;
unknown or failed reads remain unknown. Opening the general battery optimization
Settings list requires a user action, and returning does not assume a change.
The isolated focused Debug batch in [S68](../docs/spec/decisions.md#s68-verify-android-site-warning-and-battery-guidance) passed all 20 selected permission
tests, including new battery guidance and snapshot checks. The code compiled,
but device rendering, actual Settings navigation/exemption behavior and native
AC4 validation on API 26/29/36 stay open. AC2 and live AC3 onboarding stay open;
OEM intent resolution and instruction accuracy on physical hardware remain T156.

**Own-app detection grant diagnostics (2026-12-18).** The mounted panel's
resume observation distinguishes unreadable Usage Access and overlay status
from a confirmed denial. No denial is displayed before the first observation.
The narrow path does not query battery or notification state, and skips overlay
below API 29; a connected Accessibility service keeps the overlay warning
out of the UI. The nine focused permission tests in [S73](../docs/spec/decisions.md#s73-check-android-detection-grants-and-retained-budget-replay)
include synthetic unknown, denial, recovery and API gate cases. No native
permission change, Settings behavior, Compose interaction or complete onboarding
was verified.

**Revisitable status (S84).** Home opens the localized permission-status screen; Back returns to Home. While resumed it samples only own-app facts. When active rules cannot be read, it does not silently assume no requested features. Static review verified 39 EN/RU resource keys per locale. The two added presentation cases and updated resource assertions were not executed; no new Android compilation, Gradle, native rendering or TalkBack verification occurred. First-run onboarding and permission guidance/actions with the requisite disclosures are not implemented by this slice. See [S84](../docs/spec/decisions.md#s84-make-android-permission-status-revisitable-without-requesting-access).

**App-blocking preparation (S85).** Home offers optional EN/RU preparation guidance, also available on later visits. The separate preview presents Usage Access, conditional overlay requirements and optional app-only Accessibility/Android 13+ Restricted Settings information; current active-session status stays separate and sites remain unavailable. This increment adds no prompt, consent write or Settings launch. Static validation matched 47 unique EN/RU keys. Both new targeted tests, Android compilation and native walkthrough were not run. T115 remained partial at S85; see [S85](../docs/spec/decisions.md#s85-offer-read-only-app-blocking-preparation-from-the-android-home-screen).

**Explicit standard Settings steps (S87).** The guide waits for the own-app observation, offers one standard review step at a time, and re-observes on resume. It reuses Home's fixed Usage Access and app-specific overlay intent, with no automatic permission change. The optional app Accessibility consent/disclosure stays in Home; the current diagnostics still lacks live Accessibility facts. Notification permission setup and applicable Advanced Protection detection are not introduced. Static checks matched 48 EN/RU keys per locale. The two added targeted cases, Android compile and native checks were not run. See [S87](../docs/spec/decisions.md#s87-offer-app-blocking-settings-steps-only-after-an-explicit-user-action).

**Passive app Accessibility status (S88).** The revisitable status route combines only FocusManager's existing app-purpose consent with its own app service connection. Connection transitions and failed reads do not preserve a stale positive observation. This slice changes no consent or Settings action, and website filtering remains unavailable. Independent source review covered all three files. The two added synthetic consent/connection cases, Android compile and native checks were not run. T115 remained partial at S88; see [S88](../docs/spec/decisions.md#s88-report-app-only-accessibility-status-from-own-consent-and-connection).

**Session notification guidance (S90).** On API 33+ the status screen offers neutral app-level Settings review for an unknown or denied notification grant and the exact existing session-status channel only when a grant is confirmed and the channel is observed disabled. Unknown/absent channel evidence is not denial. The action is optional, separate from passive facts, and does not request a grant, create channels or change app-blocking eligibility. The 53 EN/RU resource keys matched statically. Three added checks, Android compile and native Settings navigation were not run. At S90 the applicable Advanced Protection probe was still missing; see [S90](../docs/spec/decisions.md#s90-make-android-session-notification-settings-guidance-advisory).

**Own-app provisional acceptance (S91).** The applicable API 37+ Advanced Protection query permission, bounded reader and explicit transient UI action are integrated together. Unknown is not disabled; the result does not imply permission for, or unrestricted operation of, Accessibility. Source review checked the SDK signature and 60 unique EN/RU resource keys. The five added synthetic reader cases and one resource check, fresh Android build, AVD and physical-device behavior were not run. Earlier compiled fixture evidence applies only to its own sources. T115 is done under S81 for its own-app implementation with unrun [owner QA](../docs/reviews/owner-manual-qa.md); this is not a pass of the native acceptance criteria. T114 website consent/enforcement and T156 physical-device verification remain separate. See [S91](../docs/spec/decisions.md#s91-provisionally-accept-t115-own-app-onboarding-and-battery-guidance).
