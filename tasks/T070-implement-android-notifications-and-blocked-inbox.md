---
id: T070
title: Implement Android blocking notifications and Blocked notifications tab
milestone: M8
status: partial
depends_on: ["T030", "T031", "T021"]
area: ["tasks/T070-implement-android-notifications-and-blocked-inbox.md", "src/Android/app/src/main/java/com/focusmanager/android/FocusManagerApplication.kt", "src/Android/app/src/main/java/com/focusmanager/android/service/FocusSessionService.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/AppDetectionPanel.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/blocking/BlockingActivity.kt", "src/Android/app/src/main/java/com/focusmanager/android/notifications/**", "src/Android/app/src/test/java/com/focusmanager/android/notifications/**", "src/Android/app/src/main/res/values/blocked_notice_strings.xml", "src/Android/app/src/main/res/values-ru/blocked_notice_strings.xml"]
---

# T070 — Implement Android blocking notifications and Blocked notifications tab

## Goal

Implement Android selective hiding and local offline Room storage of blocked-app notifications with the active-session **Blocked notifications** tab (`CNT-003`), plus FocusManager's own configurable blocking notifications and 2-second repeat suppression (`NTF-001`, `NTF-002`).

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-003`)
- [Notifications specification](../docs/spec/notifications.md) (`NTF-001`, `NTF-002`)
- [Owner decision L5](../docs/spec/decisions.md#l5-blocked-notification-viewing) (dedicated local/offline Blocked notifications tab usable during active sessions; no cloud upload; opening an entry must not bypass active rules)
- [Owner decision K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (policy compliance, persistent foreground-service notification distinction, emulator verification; physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository))
- [Owner decision E8](../docs/spec/decisions.md#e8-blocking-notifications-) (blocking notifications enabled by default, disableable in settings)
- [T030](T030-research-android-advanced-capabilities.md), [T031](T031-plan-android-enforcement.md), [T021](T021-define-profile-data-model.md)

## Scope

Current slices cover the NTF-002 duplicate-suppression gate, the NTF-001
category/reason presentation, a shared app-private E8 choice and bilingual toggle,
and a fakeable own-notice submission boundary. The Android producer is restricted
to an acknowledged and still-visible blocking screen for an application with a
current active profile set. Only this narrow own-app route and the existing
grant are used. Website and content producer paths are not wired. No third-party
listener, access to another app's notifications, third-party Room/inbox,
statistics coalescing, new permission or native verification is included.
The app-private setting is not Notification Access consent. This source and
fixture slice does not consume any open T111/T115/T142 native evidence.

In scope:
1. `CNT-003` (suppressed third-party app notifications): implement `NotificationListenerService`-based selective hiding/dismissal and local offline Room storage per `T030` evidence, enforcing owner-approved retention, user clearing, and sensitive-content display rules from `docs/spec/content.md`, with zero cloud upload.
2. Build the Compose **Blocked notifications** tab in `src/Android/` usable during active blocking sessions (not merely a post-session summary), ensuring inspecting or tapping an entry cannot launch a blocked app or bypass active site/content rules.
3. `NTF-001` & `NTF-002` (FocusManager's own blocking notifications): implement a dedicated Android notification channel (distinct from both `CNT-003` and the persistent foreground-service notification under `K2`), enabled by default with a persisted settings toggle, and 2-second repeat suppression across blocked apps, websites, and content items.

Note: if `T030` reveals OEM-specific `NotificationListenerService` complexity that exceeds one working session alongside `NTF-001`/`NTF-002`, split `NTF-001`/`NTF-002` into a separate task before implementation starts.

Out of scope:
- Cloud upload or synchronization of notification content (prohibited by `L5`).
- Android keyword and section filtering (`CNT-001`, `CNT-002`, owned by `T069`).
- Desktop/Windows (`T014`, `T067`, `T068`) and Linux (`T071`, on `J1` hold) implementations.

## Acceptance Criteria

1. When `CNT-003` is enabled in an active profile on Android, notifications from blocked apps are hidden and stored locally in Room while offline, and remain inspectable during the active session in the **Blocked notifications** tab.
2. Opening or tapping an entry in the **Blocked notifications** tab does not launch a blocked application or bypass active site/content rules; retention, clearing, and sensitive-content display follow the owner-approved policy in `docs/spec/content.md`, and no notification content is uploaded to cloud/telemetry.
3. FocusManager blocking notifications (`NTF-001`) appear by default stating what was blocked and why, can be disabled in settings, remain distinct from both `CNT-003` and any foreground-service notification, and suppress repeated notifications/log entries for the same item within 2 seconds (`NTF-002`).
4. Emulator checks (`K2`) confirm `NotificationListenerService` permission handling, active-session inbox viewing, bypass resistance, and `NTF-001`/`NTF-002` behavior. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- Android Gradle unit and Room persistence test commands are not yet created in this repository (`T009` bootstraps `src/Android/`); once `T009` lands, run the Gradle unit/instrumentation tests for Room inbox retention/clearing and 2-second repeat suppression.
- Emulator verification (`K2`): grant notification-listener access, trigger notifications from a blocked app during an active offline session, verify hiding and active-session **Blocked notifications** tab display, test tap/bypass prevention, and verify `NTF-001`/`NTF-002` toggle and 2-second suppression. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

1. Apply [F1–F4](../docs/spec/decisions.md#of-notifications) and test each retention option, manual deletion, OS redaction and local-only access.
2. T030 and [ADR-0014](../docs/architecture/decisions/0014-android-advanced-capabilities.md) were accepted as research/design only ([R2](../docs/spec/decisions.md#r2-android-adrs)). Listener permission handling and actual notification behavior remain unverified.

## Result

Synthetic NTF-002 increment of AC3 (2026-12-17, delegated executor, Astra 6.3 High).
`BlockedNoticeDeduplicator` admits only FocusManager-owned candidate inputs with a stable opaque
target ID and kind, a known enabled notice setting, a known active session, and a sample from the
same trusted monotonic time domain. The window starts at admission to the presentation/log path,
not acknowledgement of OS delivery. Another candidate for the same key before 2,000 ms is
suppressed without sliding its window; a sample at exactly 2,000 ms can admit again. Unavailable
setting/session observations remain distinct from explicit false, and invalid or regressed samples
do not modify prior decisions. The transient bound rejects new keys rather than evicting an
unexpired repeat key. Nothing is persisted or attached to the application runtime. This gate
does not control enforcement, statistics attempts or unrelated debug events.

- AC3 repeat-gate behavior only: ten synthetic tests verify the time boundary, non-sliding behavior,
  distinct target/kind identity, unknown/disabled settings and inactive/unavailable session state,
  absent IDs and invalid/regressed timestamps, overflow safety, bounded capacity, ephemeral
  state and concurrent duplicate decisions. Actual NTF-001 settings, channel, user-visible notice
  and connected notice/log suppression are not implemented or verified.
- From `src/Android`, command `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 4m34s. Debug and Release each passed 421/421 including all ten new tests, with
  zero failures, errors or skips; lint: zero errors and six existing warnings. Isolated result only.
- AC1/AC2/AC4 remain open: the separate CNT-003 feature needs active profile integration, per-purpose
  disclosure and listener permission, an offline inbox following F1–F4/L5, and checks for tap
  bypass, redaction, sound and banners. No listener, third-party data, permission, actual delivery,
  settings UI, stats, database, manifest, emulator or device behavior was changed or tested here.
  Physical-device evidence remains in T156.

Synthetic NTF-001 presentation increment of AC3 (2026-12-17, delegated executor, Astra 6.3 XHigh).
`BlockedNoticePresenter` uses confirmed FocusManager-owned block evidence and the existing
`BlockedNoticeDeduplicator`. The proven rule reason determines the target kind. A successfully
read absent preference means default enabled (E8); explicit off and an unreadable preference
remain distinct. Missing confirmed evidence does not enter the gate. Each admitted result contains
only a category title and reason as static EN/RU resource IDs, never the opaque target ID,
package name, address, keyword, profile details, third-party payload or navigation action.

- AC3 remains partial: the notice describes the blocked category, not an item-specific display
  name. A producer, persisted setting and toggle UI, separate delivery channel, actual delivery
  and connected notice/log suppression remain unimplemented and unverified by this slice.
- The six new tests cover synthetic typed reasons, setting/session/evidence states, repeat timing
  and unchanged target-kind identity, rejection paths, and distinct localized category/reason copy.
  Native delivery and emulator behavior are not inferred from these tests.
- From `src/Android`, command `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 4m38s. Debug and Release each passed 459/459 (six new), with no failures,
  errors or skips. Lint: zero errors and six existing warnings. Tested Android source tree:
  `e66323e52070f3a07020505bc626709096b7792c`.

Isolated NTF-001 preference persistence increment of AC3 (2026-12-17, delegated executor, Astra 6.3 XHigh).
`BlockedNoticePreferenceStore` reads and writes only the explicit E8 choice. The fixed two-byte
versioned record is written to a unique sibling, forced, atomically moved without a fallback, and
read back before success is reported. Known absence enables notices by default; malformed or
unreadable state, a missing canonical record with matching orphan scratch, and an indeterminate
write in the current owner remain unavailable. A verified canonical record is the last stored
choice. An explicit successful retry can repair a known-v1 invalid flag but preserves unknown
versions, unversioned bytes and unsupported record lengths. The owner must supply the trusted
private directory and its trusted ancestry. This is isolated filesystem evidence, not proof
of persistence after abrupt device power loss.

- The ten synthetic filesystem tests cover default and fresh-reader persistence, invalid roots
  and records, raw preservation for unsupported shapes on either save choice, respecting
  unrelated or orphan files, explicit recovery, unavailable atomic replacement and
  indeterminate writes, verification before success, and rejection of non-regular entries.
- AC3 stays partial: a runtime owner, persisted preference integration with the settings
  UI and presentation, item-specific notice identity, separate channel and actual delivery remain
  open. AC1/AC2/AC4 and physical-device verification remain untouched.
- From `src/Android`, command `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 4m44s. Debug and Release each passed 483/483 (ten new), with no failures,
  errors or skips. Lint: zero errors and six existing warnings. Tested Android source tree:
  `18487e31224a2b035f388ee476d907a441b7cf1d`.

Detached NTF-001 preference control increment of AC3 (2026-12-17, delegated executor, Astra 6.3 XHigh).
`BlockedNoticeSettingControl` shows the default-on choice, saved on/off, or an unreadable setting.
The caller owns the initial observation, receives the explicit intent and supplies the matching typed
receipt. Pending changes do not optimistically change the switch; the holder refuses extra intents
while saving and ignores stale or foreign receipts. An unconfirmed write shows no switch or saved
choice and allows only an explicit retry of that exact intent. The control does not obtain settings,
ask for permissions, read or write files, or deliver notices.

- Five local state-machine tests exercise E8 states, the one-request guard, matching receipt,
  stale receipt rejection, and explicit retry after an indeterminate save. One additional
  Robolectric test verifies the nine control strings in English/Russian. No Compose instrumentation,
  emulator/device rendering, actual setting interaction or accessibility behavior was verified.
- AC3 stays partial: no runtime owner or navigation/setting/store binding, enforcement event,
  item-specific notice identity, separate notification channel or delivery. AC1/AC2/AC4 and
  physical-device verification remain untouched.
- From `src/Android`, command `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 4m48s. Debug and Release each passed 495/495 (six new), with no failures,
  errors or skips. Lint: zero errors and six existing warnings. Tested Android source tree:
  `cbc5f878d0e16aefac612ebca0b1f06f38a97d61`.

Synthetic NTF-001 own-notice handoff increment of AC3 (2026-12-17, delegated executor, Astra 6.3 XHigh).
`OwnBlockedNoticeHandoff` accepts a caller's synthetic observation of its dedicated route. An
unsupported or unavailable route stops before the existing NTF-002 gate and leaves its clock and
admissions unchanged. Only a presenter admission with confirmed FocusManager-owned block evidence
can reach the dedicated fake port, which receives only the typed category/reason resources.
No alternate foreground-service or CNT-003 route exists at this boundary. Port acceptance,
rejection, unavailability, duplication and unknown outcomes are distinct from an actual delivery
receipt, and none retries, rolls back, retimes or reopens the two-second admission window.

- Eight synthetic contract tests cover eligibility and exact payload bounds, route unavailable/
  unsupported, opt-out and unknown observations, the existing repeat gate, fake receipts,
  exceptions without fallback, and cancellation/interruption propagation.
- AC3 stays partial: no Android channel ID or configuration, NotificationManager, real event
  input, item-specific notice identity, permission or actual delivery was implemented or
  verified. AC1/AC2/AC4 and physical-device verification remain untouched.
- From `src/Android`, command `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=640m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 4m53s. Debug and Release each passed 512/512 (eight new), with no failures,
  errors or skips. Lint: zero errors and six existing warnings. Tested Android source tree:
  `d9ef2860e2d6aab13f1a51174551aa9b21c05224`.

**Own blocking-notice Android adapter (2026-12-18; AC3 remains partial).**
The unmounted port accepts only the existing category/reason resources. It
consults app notification availability and, on API 33+, the existing grant.
Only a confirmed absent dedicated channel can be created; a blocked or
unreadable route does not send. It never prompts for access or falls back to
the foreground-service channel. A successful submission is not proof of
display. No producer connects the adapter, and there is no listener or inbox.
Nineteen focused notification Debug cases passed in the joint [S70](../docs/spec/decisions.md#s70-check-the-own-notice-adapter-and-retained-statistics-projection)
run, including simulated Android content and resources. No real notification
was sent, and AC1, AC2, native AC3 and AC4 remain open.

**Mounted own-app notices and E8 preference (2026-12-18; AC3 remains
partial).** The application owns the local choice and repeat gate. Only a
confirmed blocking-activity display can offer an application notice, and
its exact token, active generation and live visibility must still match.
Losing focus, pausing or replacing the token invalidates that visibility
epoch. Same-target suppression uses an opaque process-local key and monotonic
time; the submitted text stays category/reason only. The mounted E8 choice
updates only the existing private preference; disabled, pending, indeterminate
or unreadable choices suppress submission. No foreground-service fallback,
third-party notification access, network or new permission was added.

The six selected JVM test classes passed 40/40 in [S76](../docs/spec/decisions.md#s76-connect-own-app-notices-to-a-still-visible-blocking-screen).
The fake runtime/port, retained deny-ticket and preference fixtures do not
prove Android lock-screen or channel behavior, visual toggle interaction,
or actual notification delivery. Website/content dispatch, third-party
listener/inbox, native AC3 and AC4 remain open.

### First preference read (S96)

A cold own-app notice preference read now shows a localized noninteractive loading state instead of claiming storage failed. A genuine failure retains its existing unavailable message. The preference, permission and dispatch gates are unchanged. Independent source/resource review passed; the authored test cases, Android build and native behavior were not run. See [S96](../docs/spec/decisions.md#s96-distinguish-an-android-notice-preference-loading-state-from-a-read-failure).

### Explicit notice preference read recovery (S107)

A confirmed read error can now be followed by a user-requested read without replaying notices or writes. A successful read honors the saved result and the prior no-choice default. Twenty-four scoped stubbed Kotlin/JUnit cases passed. No actual Compose/Android nor delivery was run. See [S107](../docs/spec/decisions.md#s107-recover-the-android-notice-preference-only-by-explicit-read-retry).

### Visibility after a suspended active-session lookup (S113)

Revalidate the blocking-screen draw before consuming the one-shot ticket, so a callback invalidated during the lookup cannot record a denial or prevent a later visible callback from doing so. Five focused JVM cases passed; native handling and notification delivery remain unverified. See [S113](../docs/spec/decisions.md#s113-recheck-android-blocking-screen-visibility-before-consuming-a-denial).

### Current own-app blocking notice (S121)

FocusManager submits each distinct admitted event but replaces its current own category/reason card. Previously posted cards are not purged, the running-session notice is unaffected, and no own archive or third-party inbox is created. One targeted case failed on the old slot identity, and all ten stubbed JVM cases passed on the correction. Actual Android display remains unverified. See [S121](../docs/spec/decisions.md#s121-keep-one-current-own-app-blocking-notice-on-android).
