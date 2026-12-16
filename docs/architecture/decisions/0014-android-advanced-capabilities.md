# ADR-0014: Android Advanced Content, Notification, Trigger, and Protection Boundaries

> **Owner update, 2026-12-14 (T121).** D5, C7–C12, E5–E7 and F1–F3 govern capability limits, local triggers, section recognition and notification retention. K2 still applies. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-12

## Context

FocusManager on Android (`AND-001`–`AND-007`, `minSdk 26`, `targetSdk 36+`, distributed exclusively via Google Play per `H1`) builds on proposed [ADR-0010](0010-android-app-blocking-mechanisms.md) (`specialUse` foreground service + `UsageStatsManager` baseline + optional `AccessibilityService` + `BlockingActivity`) and proposed [ADR-0012](0012-android-website-filtering.md) (browser address-bar `AccessibilityService` + DNS-only `VpnService`).

`T030` evaluated the remaining advanced Android capabilities against official Android SDK (`API 26–36+` and Android 17 `API 37` forward risks) and Google Play Developer Policy documentation under:
- [Owner decision K2](../../spec/decisions.md#k2-android-protection-and-validation): Google Play compliant self-control model; per-purpose `AccessibilityService` evaluation with prominent disclosure, affirmative consent, and Play Console approval; truthful `PROT-007`/`PROT-008` limitations; mandatory emulator + physical-device validation before final acceptance.
- [Owner decision L4](../../spec/decisions.md#l4-registration-consent-and-deferred-content-collection): General keyword scanning of visible on-screen/page text is **deferred**; keyword matching (`CNT-001`) is restricted strictly to addresses and search queries, separate from targeted `CNT-002` section recognition.
- [Owner decision L5](../../spec/decisions.md#l5-blocked-notification-viewing): Active-session local/offline **Blocked notifications** tab (`CNT-003`), zero cloud upload, and no rule bypass when opening entries.
- [Owner decision L2](../../spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost): Full offline local blocking and configuration operation.

Full primary-source analysis, bypass inventories, and task mappings are recorded in [android-advanced-capabilities.md](../../research/android-advanced-capabilities.md).

## Decision

1. **Address/search-query keywords and section blocking (`CNT-001`, `CNT-002`, `L4`-bounded):**
   - Extend the **single shared optional `AccessibilityService`** (`ADR-0010`/`ADR-0012`, `isAccessibilityTool` omitted/`false`, `canRetrieveWindowContent="true"`) strictly to verified browser address bars, scoped search-input nodes, and deterministic native app-section views (`viewIdResourceName` / structural tab/player state).
   - **Prohibited scope (`L4`):** Never perform general visible-text scanning across web pages or app screens. DNS-only `VpnService` (`ADR-0012`) cannot inspect URL paths or search queries and therefore does not satisfy `CNT-001` or website-level `CNT-002`.
   - **Rule updates (`CNT-002`, `L2`):** Ship bundled default section rules in the APK and store any updated rule definitions locally in Room/files storage so enforcement always functions offline without cloud dependency or analytics leakage (`TEL-004`).
   - **Degradation:** Must check `AdvancedProtectionManager` on Android 17+ (`API 37`) and `ACCESS_RESTRICTED_SETTINGS` on sideloaded API 33+ builds, reporting `unavailable` cleanly when Accessibility is denied, stopped, or blocked by Advanced Protection Mode.

2. **Blocked-app notification hiding and offline inbox (`CNT-003`, `L5`):**
   - Use `NotificationListenerService` (`BIND_NOTIFICATION_LISTENER_SERVICE`, verified via `NotificationManager.isNotificationListenerAccessGranted` on API 27+ / `NotificationManagerCompat` on API 26, with `requestRebind` recovery) paired with `cancelNotification(key)` (not `snoozeNotification`) and a local-only Room store feeding the active-session **Blocked notifications** tab (`T070`).
   - Exclude FocusManager's own package, `CATEGORY_CALL`, `CATEGORY_ALARM`, and critical ongoing system notifications (`AND-003`, `K2`).
   - **Bypass & privacy guards (`L5`):** Never store or invoke third-party `Notification.contentIntent` from the inbox; never upload notification content to cloud or telemetry.
   - **Android 15+ (`API 35+`) constraint:** Accept OS redaction of OTP/sensitive notifications (`RECEIVE_SENSITIVE_NOTIFICATIONS` is `signature|role`-protected and unavailable to Play consumer apps) rather than seeking prohibited workarounds.

3. **Daily time limits, launch counts, and protected timers (`TRG-003`, `TRG-004`, `PROT-010`):**
   - Incrementally ingest `UsageStatsManager.queryEvents()` (`ACTIVITY_RESUMED`/`MOVE_TO_FOREGROUND`, `ACTIVITY_PAUSED`/`MOVE_TO_BACKGROUND`, `ACTIVITY_STOPPED`, screen/shutdown events) into local Room counters (`T093`/`T094`). Do **not** depend on `OBSERVE_APP_USAGE` (`registerAppUsageObserver` is `signature|privileged`) or raw `queryUsageStats()` buckets (unaligned with custom reset hours and no launch counts).
   - Implement `PROT-010` protected timers using `SystemClock.elapsedRealtime()` (advances in deep sleep) + `Settings.Global.BOOT_COUNT` (reboot detection) in Room, and use `SCHEDULE_EXACT_ALARM` (`canScheduleExactAlarms()` with graceful inexact fallback when denied on API 34+). Never declare `USE_EXACT_ALARM` (restricted by Play policy to Alarm/Clock/Calendar apps).
   - Report package-level time measurement truthfully (`TRG-Q9`); do not claim per-website time tracking unless explicitly scoped and verified separately.

4. **Wi-Fi network trigger (`TRG-005`):**
   - Use `ConnectivityManager.registerNetworkCallback` (`TRANSPORT_WIFI`) with `NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` on API 31+ (`WifiManager.connectionInfo` on API 26–30), stripping SSID quotes and treating `<unknown ssid>` (`WifiManager.UNKNOWN_SSID`) as `unavailable` (never as "disconnected").
   - Because `WifiInfo.getSSID()` and `FLAG_INCLUDE_LOCATION_INFO` validate location permissions/device Location toggle and `TRG-005` must detect Wi-Fi joins while idle before a session starts, `T094` must empirically verify on API 33–36 whether `NEARBY_WIFI_DEVICES` (`neverForLocation`) suffices or `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` (plus Play Background Location declaration) is mandatory.

5. **Geofence trigger (`TRG-005`):**
   - Use Google Play Services `GeofencingClient` (`play-services-location`) as the primary geofencing adapter: `PendingIntent.FLAG_MUTABLE` (API 31+), `>= 100 m` minimum radius, hysteresis/responsiveness parameters (`TRG-Q13`), and re-registration on `BOOT_COMPLETED` / `MY_PACKAGE_REPLACED` (without launching an idle `FOREGROUND_SERVICE_TYPE_LOCATION` from `BOOT_COMPLETED`).
   - Require Play Console **Location Permissions Declaration** (`ACCESS_BACKGROUND_LOCATION`), prominent in-app disclosure with affirmative consent before runtime prompts, and a compliance video (`T082`).
   - On devices lacking Google Play Services, report geofence triggers `unavailable` truthfully by default (unless `TRG-Q13` explicitly selects an AOSP `LocationManager.addProximityAlert` fallback despite higher battery drain).

6. **Strict-mode uninstall and Settings blocking (`PROT-007`, `PROT-008`, `PROT-009`, `K2`):**
   - Classify **`PROT-007` (uninstall protection)** and **`PROT-008` (blocking system settings screens)** as **`unsupported`** under Google Play's consumer self-control model (`H1`, `K2`).
   - Do **not** use `AccessibilityService` to block App Info, Accessibility Settings, or uninstallation (prohibited by Play Accessibility API policy), do **not** use `DeviceAdminReceiver` / Device Owner for consumer anti-uninstall (ineffective on API 24+ consumer installs and prohibited by Play Device and Network Abuse policy), and do **not** block `com.android.settings`, Play Store, or Package Installer wholesale via `UsageStatsManager` (`K2`).
   - Rely on `PROT-001`–`PROT-006` + `PROT-010` inside FocusManager and truthful upfront `PROT-009` warnings (`T103`) disclosing Force Stop, Clear Storage, Uninstall, Safe Mode, and Android 17 Advanced Protection limits.

## Evidence & Verification Status

- **Documented from official Android SDK & Google Play Policy sources (`2026-12-12`):** All API levels, permissions, Play Console declarations, and policy prohibitions above were verified against `developer.android.com` and `support.google.com/googleplay/android-developer` (see [android-advanced-capabilities.md](../../research/android-advanced-capabilities.md#2-primary-sources-checked-2026-12-12)).
- **Prior emulator evidence reused (not re-run in `T030`):** `T008` (`ADR-0010`) verified `UsageStatsManager.queryEvents()` 250 ms polling across Doze/Standby on API 26/29/36 emulators and confirmed `am force-stop` terminates both FGS and `AccessibilityService`; `T044` (`ADR-0012`) verified Chrome `133.0.6943.137` `url_bar` Accessibility extraction and scroll-collapse behavior on an API 36 emulator.
- **Unverified on emulator & physical devices (`K2` gate):** Keyword/query/app-section matching (`T069`), `NotificationListenerService` + API 35 OTP redaction (`T070`), `BOOT_COUNT` / exact-alarm denial / Wi-Fi `NEARBY_WIFI_DEVICES` vs `ACCESS_FINE_LOCATION` / `GeofencingClient` mock-location & reboot survival (`T093`/`T094`), and physical-device OEM behavior (`K2`) remain **unverified** until their owning implementation tasks execute emulator and real-device checks.

## Alternatives Considered

1. **General visible-text Accessibility scanning for `CNT-001`/`CNT-002`:** Excluded by owner decision `L4` and excessive Play Accessibility/privacy risk.
2. **`snoozeNotification()` instead of `cancelNotification()` + Room inbox for `CNT-003`:** Rejected because OS snoozes expire or clear on reboot, break when sessions extend or end early, and conflict with active-session inspection (`L5`).
3. **`OBSERVE_APP_USAGE` or `USE_EXACT_ALARM` for `TRG-003`/`TRG-004`:** Rejected because `OBSERVE_APP_USAGE` is `signature|privileged` (unavailable to Play apps) and `USE_EXACT_ALARM` is restricted by Play policy to Alarm/Clock and Calendar apps.
4. **AOSP `LocationManager.addProximityAlert` as primary geofence engine:** Rejected as primary due to higher battery consumption and coarser provider fusion compared to Play Services `GeofencingClient`, though kept as an explicit `TRG-Q13` fallback option if non-GMS support is later prioritized.
5. **Accessibility/Device-Admin locks for `PROT-007`/`PROT-008`:** Rejected because Google Play policies explicitly prohibit consumer anti-disable/anti-uninstall Accessibility and Device Admin locks (`K2`, `H1`).

## Consequences

- **Easier:** Existing planned tasks already cover every capability without duplicate tasks: [T069](../../../tasks/T069-implement-android-keyword-and-section-filtering.md) (`CNT-001`/`CNT-002`), [T070](../../../tasks/T070-implement-android-notifications-and-blocked-inbox.md) (`CNT-003`), [T093](../../../tasks/T093-implement-android-trigger-runtime.md) & [T094](../../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) (`TRG-003`–`TRG-005`), [T103](../../../tasks/T103-implement-android-protection-flows-and-truthful-warnings.md) (`PROT-007`–`PROT-009` truthful warnings), and [T082](../../../tasks/T082-prepare-android-signed-builds-and-play-release.md) (Play Console declarations).
- **Harder:** FocusManager requires up to four Play Console sensitive-permission declarations/videos (`specialUse` FGS, `AccessibilityService`, `VpnService`, and `ACCESS_BACKGROUND_LOCATION` if geofence/background Wi-Fi ships), plus clear user-facing disclosure for `PROT-007`/`PROT-008` limits (`K2`) and Android 15+ OTP redaction (`CNT-003`).
- **Tasks arising / affected:** `T069`, `T070`, `T093`, `T094`, `T095`, `T103`, `T114`, and `T082` align to this proposed ADR once `T030` and `ADR-0014` are reviewed and accepted by the owner (including `K2` real-device checks during implementation).
