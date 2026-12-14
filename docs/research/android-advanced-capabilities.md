# Android Advanced Capabilities Feasibility and Play Policy Research (T030)

- **Task:** [T030 — Research Android content triggers and protection](../../tasks/T030-research-android-advanced-capabilities.md)
- **Status:** Research report (`documentation-only`; primary-source Android SDK and Google Play policy analysis as of `2026-12-12`; **no emulator APK or physical-device execution was performed for `T030`**)
- **Verification date:** 2026-12-12
- **Related specifications & owner decisions:**
  - [Content](../spec/content.md) (`CNT-001`–`CNT-003`), [Notifications](../spec/notifications.md) (`NTF-001`, `NTF-002`), [Triggers](../spec/triggers.md) (`TRG-001`–`TRG-006`, `TRG-Q1`–`TRG-Q14`), [Protection](../spec/protection.md) (`PROT-001`–`PROT-010`, `P8`), [Android platform](../spec/platforms/android.md) (`AND-001`–`AND-007`), [Telemetry](../spec/telemetry.md) (`TEL-004`)
  - [Owner decisions](../spec/decisions.md): `E1`–`E5`, `E8`, `F1`–`F6`, `H1`, `K2` (Play-compliant self-control model, per-purpose Accessibility review, persistent FGS notification, emulator + physical-device validation), `L2` (offline operation), `L4` (address/search-query keywords only; general visible-text scanning deferred), `L5` (active-session offline **Blocked notifications** tab, no cloud upload, no bypass on open)
- **Related ADRs:**
  - Proposed [ADR-0010](../architecture/decisions/0010-android-app-blocking-mechanisms.md) (`T008` app blocking foundation)
  - Proposed [ADR-0012](../architecture/decisions/0012-android-website-filtering.md) (`T044` site filtering foundation)
  - Proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md) (architectural synthesis of `T030` findings)

> [!IMPORTANT]
> **Critical Scope Boundary (`L4`):** General keyword scanning of visible on-screen or in-page text is **explicitly deferred** by [owner decision L4](../spec/decisions.md#l4-registration-consent-and-deferred-content-collection) and is **not** proposed, designed, or prototyped here. This report covers only `CNT-001` (address-bar / search-query keywords), `CNT-002` (application and website sections), `CNT-003` (`NotificationListenerService` hiding and offline inbox), `TRG-003`–`TRG-005` (`UsageStatsManager`, Wi-Fi state, geofencing), and `PROT-007`–`PROT-008` (`K2` policy-compliant strict-mode limits).

---

## 1. Executive Summary

| Capability | Spec ID | Proposed Android Mechanism (`API 26–36+`) | Google Play Policy Gate (`K2`) | Verification Status (`2026-12-12`) | Owning Implementation Task |
| --- | --- | --- | --- | --- | --- |
| **Address / search-query keywords** | `CNT-001` (`L4`) | Reuse single optional `AccessibilityService` (`ADR-0010`/`ADR-0012`) on verified browser address-bar / search nodes (`DNS-only VpnService` cannot inspect URL paths/queries) | Play Accessibility API declaration + video + prominent disclosure + consent; `isAccessibilityTool` omitted | Chrome `url_bar` verified in `T044` (API 36 emulator); keyword/query matching & non-Chrome browsers **unverified** | [T069](../../tasks/T069-implement-android-keyword-and-section-filtering.md) (with [T114](../../tasks/T114-implement-android-browser-accessibility-site-filtering.md)) |
| **App & website sections** | `CNT-002` | Website sections via browser URL path/route; app sections (Shorts/Reels) via narrow deterministic `AccessibilityService` view/node rules + offline-cached local rule updates | Same Play Accessibility API declaration; strictly no general visible-text scraping (`L4`) | **Unverified** on emulator/device (app UI selectors break across target-app updates) | [T069](../../tasks/T069-implement-android-keyword-and-section-filtering.md) |
| **Blocked-app notification hiding & inbox** | `CNT-003` (`L5`) | `NotificationListenerService` (`cancelNotification` + local offline Room store + active-session tab); exclude essential/ongoing calls/alarms; never invoke third-party `contentIntent` | Sensitive Permissions / User Data compliance; prominent disclosure + consent; zero cloud upload (`L5`); API 35+ OTP/sensitive redaction applies | **Unverified** on emulator/device (especially Android 15+ `RECEIVE_SENSITIVE_NOTIFICATIONS` redaction) | [T070](../../tasks/T070-implement-android-notifications-and-blocked-inbox.md) |
| **Daily time & launch limits** | `TRG-003`, `TRG-004`, `PROT-010` | Incremental `UsageStatsManager.queryEvents()` ingestion into local Room counters (`OBSERVE_APP_USAGE` is privileged/unavailable); `SystemClock.elapsedRealtime()` + `Settings.Global.BOOT_COUNT`; `SCHEDULE_EXACT_ALARM` with inexact fallback | Restricted `PACKAGE_USAGE_STATS` core-functionality justification + prominent disclosure; `USE_EXACT_ALARM` prohibited for non-Alarm/Calendar apps | `queryEvents` 250 ms polling verified in `T008` (API 26/29/36 emulators); counters, `BOOT_COUNT`, exact-alarm denial, and real devices **unverified** | [T093](../../tasks/T093-implement-android-trigger-runtime.md), [T094](../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) |
| **Wi-Fi network trigger** | `TRG-005` | `ConnectivityManager.NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` on API 31+ (`WifiManager.connectionInfo` on API 26–30); `<unknown ssid>` -> `unavailable` | If `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` are required on API 29–36 (see Section 3.5), Play Background Location declaration + video apply | **Unverified** on emulator/device (specifically whether `NEARBY_WIFI_DEVICES` `neverForLocation` suffices for `getSSID()` on API 33–36) | [T094](../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) |
| **Geofence trigger** | `TRG-005` | Primary: Play Services `GeofencingClient` (`PendingIntent.FLAG_MUTABLE` on API 31+, `>= 100 m` radius, `BOOT_COMPLETED` re-registration); non-GMS -> `unavailable` (or optional `LocationManager.addProximityAlert` if `TRG-Q13` requires) | Strict Play Background Location (`ACCESS_BACKGROUND_LOCATION`) declaration, prominent disclosure, affirmative consent, video demo; `TRG-Q14` privacy rules | **Unverified** on emulator/device (mock location, reboot survival, non-GMS devices) | [T094](../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) |
| **Anti-uninstall & Settings blocking** | `PROT-007`, `PROT-008`, `PROT-009` (`K2`) | **`unsupported`** for Play consumer self-control: Play Accessibility policy forbids anti-disable/anti-uninstall; consumer Device Admin cannot block removal; Settings/Play Store cannot be blocked wholesale | Play Accessibility & Device/Network Abuse policies prohibit preventing disabling or uninstalling outside parental/enterprise MDM | `am force-stop` termination & API 36 Settings overlay hiding verified in `T008`; OEM Settings & Safe Mode **unverified** on physical devices | [T103](../../tasks/T103-implement-android-protection-flows-and-truthful-warnings.md) |

---

## 2. Primary Sources Checked (2026-12-12)

All platform and store policy statements in this document were checked against official Android SDK (`developer.android.com`) and Google Play Developer Policy (`support.google.com/googleplay/android-developer`) documentation on `2026-12-12`:

| Area | Official Sources Consulted |
| --- | --- |
| **Google Play Accessibility & Device Admin policies** | Play Accessibility API policy (`support.google.com/googleplay/android-developer/answer/10964491`, `answer/16558241`), Permissions and APIs that Access Sensitive Information, Device and Network Abuse policy (prohibiting consumer Device Admin anti-uninstall / lockout) |
| **Google Play Background Location, FGS, Usage & Notification policies** | Play Background Location policy & Prominent Disclosure (`support.google.com/googleplay/android-developer`, `answer/9799150`), Foreground Service permissions declaration, User Data & Sensitive Permissions declarations (`PACKAGE_USAGE_STATS`, `NotificationListenerService`, `USE_EXACT_ALARM`) |
| **Accessibility hardening & Android 13–17 changes** | Android `AccessibilityService`, Restricted Settings (`ACCESS_RESTRICTED_SETTINGS`, Android 13+), `accessibilityDataSensitive` (Android 14+), `AdvancedProtectionManager` & `QUERY_ADVANCED_PROTECTION_MODE` (Android 17 / API 37) |
| **Notifications** | `NotificationListenerService` (`cancelNotification`, `snoozeNotification` API 26+, `requestRebind`), `NotificationManager.isNotificationListenerAccessGranted`, Android 15 (API 35) `RECEIVE_SENSITIVE_NOTIFICATIONS` redaction |
| **Usage stats, protected clocks & alarms** | `UsageStatsManager.queryEvents()`, `UsageEvents.Event` (`ACTIVITY_RESUMED`, `SCREEN_INTERACTIVE`, `DEVICE_SHUTDOWN`), `OBSERVE_APP_USAGE`, `SystemClock.elapsedRealtime()`, `Settings.Global.BOOT_COUNT`, `AlarmManager` (`SCHEDULE_EXACT_ALARM` / `USE_EXACT_ALARM` / `canScheduleExactAlarms()`) |
| **Wi-Fi & Geofencing** | `WifiInfo.getSSID()`, `ConnectivityManager.NetworkCallback.FLAG_INCLUDE_LOCATION_INFO` (API 31+), `NEARBY_WIFI_DEVICES` (`neverForLocation`, API 33+), `GeofencingClient` (max 100 geofences, `>= 100 m` radius, `FLAG_MUTABLE`), `LocationManager.addProximityAlert`, `FOREGROUND_SERVICE_TYPE_LOCATION` / `specialUse` `BOOT_COMPLETED` rules (API 34–36) |

**Evidence classification rule:** Statements marked **Documented** come from the official Android/Play documentation above (or prior `T008`/`T044` emulator observations where explicitly cited). Any runtime behavior not yet executed in an emulator or physical-device prototype is explicitly marked **Unverified on emulator/physical device**. Per `K2`, physical-device evidence remains mandatory before final mechanism acceptance.

---

## 3. Detailed Capability Findings (`API 26–36+`)

### 3.1 `CNT-001` — Address and Search-Query Keyword Matching (`L4`-Bounded)

#### Documented Platform & Policy Behavior
1. **Why `AccessibilityService` is required (cannot rely on `VpnService` alone):**
   - `ADR-0012` (`T044`) established that FocusManager's local VPN is **DNS-only** (inspecting DNS queries only, never decrypting HTTPS/TLS payloads). DNS queries contain only hostnames (e.g., `www.google.com`, `www.youtube.com`), never URL paths or search query parameters (e.g., `?q=...` or `?search_query=...`).
   - Therefore, matching keywords in URLs and search queries (`CNT-001`) on Android requires reading the active browser address bar or supported search input field via FocusManager's **single shared optional `AccessibilityService`** (`ADR-0010` / `ADR-0012`), checking `TYPE_WINDOW_STATE_CHANGED` and `TYPE_WINDOW_CONTENT_CHANGED` (`canRetrieveWindowContent="true"`, `packageNames` restricted to verified browser/target packages).
2. **Strict `L4` boundary:**
   - The `AccessibilityService` must inspect **only** the verified address-bar node (e.g., `com.android.chrome:id/url_bar` verified in `T044`) or explicitly scoped search-field node IDs—never walking general page content, chat messages, feed captions, or visible WebView DOM text.
   - Matched keywords and visited URLs must never be sent to telemetry or analytics (`TEL-004`).
3. **API 26–36+ & Android 17 constraints:**
   - **API 33+ (`ACCESS_RESTRICTED_SETTINGS`):** Sideloaded APKs outside Google Play require the user to manually tap *Allow restricted settings* in App Info before Accessibility can be enabled (Play-installed APKs are exempt).
   - **API 34+ (`accessibilityDataSensitive`):** Views marked `accessibilityDataSensitive="true"` are hidden from non-`isAccessibilityTool` services. This acts as a helpful safety boundary for password/banking fields, though it could also hide a field if a third-party app ever tagged a search box as sensitive.
   - **API 37 / Android 17 (Advanced Protection Mode):** When the user enables Android Advanced Protection Mode (`AdvancedProtectionManager.isAdvancedProtectionEnabled`, queried via `QUERY_ADVANCED_PROTECTION_MODE`), the OS restricts `AccessibilityService` exclusively to apps declaring `isAccessibilityTool="true"`. Because FocusManager is a productivity/self-control app and **must not** declare `isAccessibilityTool="true"` under Google Play policy, `CNT-001` Accessibility matching will be blocked when AAPM is active and must report `unavailable` cleanly.
4. **Google Play Policy (`K2`):**
   - Requires omitting `isAccessibilityTool`, displaying a prominent in-app disclosure + affirmative consent explaining exact address-bar/search-field access before opening system settings, and passing the Play Console Accessibility Permission Declaration Form + demonstration video (`answer/10964491`).

#### Bypasses & Unknowns
- **Bypasses:** Scroll-collapsed browser toolbars (verified in `T044` on Chrome until navigation restores `url_bar`), in-app WebViews / Custom Tabs lacking verified address-bar node IDs, unverified browsers (`SITE-005` browsers Samsung Internet, Opera, Firefox remain blocked via `SITE-006` until verified in `T114`), disabling Accessibility in Settings, `am force-stop`, Safe Mode, or Android 17 AAPM.
- **Unverified on emulator/physical device:**
  - Actual Kotlin keyword/query extraction against `T066` shared `test-vectors/` (URL normalization, percent-decoding, query parameter parsing).
  - Exact node behavior for Samsung Internet, Android Opera, Firefox, and in-app search bars (e.g., YouTube search input vs Chrome address bar) across API 26–36 and physical OEM devices (`K2`).

---

### 3.2 `CNT-002` — Application and Website Section Blocking

#### Documented Platform & Policy Behavior
1. **Two distinct detection surfaces:**
   - **Website sections** (e.g., `youtube.com/shorts`, `instagram.com/reels`): Detected by extracting the full URL (host + path) from the verified browser address bar (`T044` verified `com.android.chrome:id/url_bar` exposes full paths and queries up to at least 182+ chars) and matching path rules (`T066` vectors). Note again that DNS-only `VpnService` **cannot** block a website section without blocking the entire domain.
   - **Application sections** (e.g., YouTube Shorts player, Instagram Reels tab, recommendation feed inside native Android apps): Detected via the same optional `AccessibilityService` (`TYPE_WINDOW_STATE_CHANGED` / `TYPE_WINDOW_CONTENT_CHANGED`) matching narrow, deterministic structural signals for specific target packages—such as `viewIdResourceName` (e.g., player/container IDs) or selected navigation tab state—strictly without general visible-text keyword scanning (`L4`).
2. **Action on match:**
   - Launch `BlockingActivity` (or pair with `GLOBAL_ACTION_BACK` when backing out of a Short/Reel tab into the host app's allowed home/search view, falling back to `BlockingActivity` if the section remains active). Note that `GLOBAL_ACTION_HOME` exits the entire host app rather than leaving the rest of the app usable (`CNT-002` requires leaving the rest of the app available where feasible).
3. **Quick rule updates (`CNT-002` / `T069`) under `L2` offline rules:**
   - Because third-party apps rename view IDs or restructure layouts on updates, section rules must be decoupled from hardcoded app releases:
     - Ship a **bundled default rule set** inside the APK so `CNT-002` works immediately offline (`L2`).
     - Support loading **updated rule definitions** into local Room/files storage (e.g., fetched asynchronously when online from a signed/verified static rules endpoint or app-update bundle, validated by schema version before replacing cached rules, and retaining the last valid local rule set offline).
   - No matched section history or user rule edits may be exported as analytics (`TEL-004`).

#### Bypasses & Unknowns
- **Bypasses & fragility:**
  - Target-app updates changing `viewIdResourceName` or migrating screens to Jetpack Compose / custom canvas / React Native / Flutter views without stable resource IDs.
  - Deep-link entry or rapid scrolling/swiping triggering transient layout trees before `TYPE_WINDOW_CONTENT_CHANGED` fires.
  - Same OS/policy limits as `CNT-001`: `am force-stop`, disabling Accessibility, Safe Mode, Android 17 AAPM.
- **Unverified on emulator/physical device:**
  - Real `AccessibilityNodeInfo` dumps for target apps (YouTube Shorts, Instagram Reels, etc.) across versions and locales.
  - Whether `GLOBAL_ACTION_BACK` vs `BlockingActivity` cleanly exits Shorts/Reels without trapping the user in a redirect loop.
  - Play Console review acceptance of narrow app-section `AccessibilityService` blocking alongside URL-bar filtering (`K2`).

---

### 3.3 `CNT-003` — Blocked-App Notification Suppression and Offline Inbox (`L5`)

#### Documented Platform & Policy Behavior
1. **API & Permissions (`API 26–36+`):**
   - Uses `NotificationListenerService` declaring `android.permission.BIND_NOTIFICATION_LISTENER_SERVICE` and intent filter `android.service.notification.NotificationListenerService` in `AndroidManifest.xml`.
   - User grants **Notification Access** manually via `Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS`.
   - Grant check: `NotificationManager.isNotificationListenerAccessGranted(ComponentName)` on API 27+ (use `NotificationManagerCompat.getEnabledListenerPackages(context)` for API 26 baseline).
   - Lifecycle recovery: Call `NotificationListenerService.requestRebind(ComponentName)` if disconnected; `onListenerConnected()` / `onListenerDisconnected()` track live capability availability for `AND-004`.
   - **Distinct from `POST_NOTIFICATIONS`:** `BIND_NOTIFICATION_LISTENER_SERVICE` does **not** depend on `POST_NOTIFICATIONS` (API 33+), whereas FocusManager's own persistent FGS notification and `NTF-001` blocking notifications **do** require `POST_NOTIFICATIONS` on API 33+.
   - **Android 13+ (`ACCESS_RESTRICTED_SETTINGS`):** Sideloaded APKs require manual *Allow restricted settings* before Notification Access can be toggled on.
2. **Hiding mechanism (`cancelNotification` vs `snoozeNotification`):**
   - `snoozeNotification(key, durationMs)` (added in API 26) hides a notification temporarily and causes the OS to re-post it when `durationMs` expires (or lose it on reboot). That is poorly suited when a session is extended, switched, or ended early, or when the user wants to inspect hidden items *during* the session (`L5`).
   - `cancelNotification(sbn.key)` immediately removes the posted notification from the system shade/lock screen while FocusManager stores a local Room record for the **Blocked notifications** tab (`L5`).
   - **Essential exclusions:** Must **never** cancel FocusManager's own notifications, active call/dialer notifications (`Notification.CATEGORY_CALL`), alarms (`Notification.CATEGORY_ALARM`), or critical ongoing system services (`Notification.FLAG_ONGOING_EVENT` / `sbn.isOngoing` outside explicit distraction-app exceptions), aligning with `AND-003` / `K2`.
3. **Android 15 (API 35+) Critical Privacy Change (`RECEIVE_SENSITIVE_NOTIFICATIONS`):**
   - Android 15 introduced system-level redaction of notifications containing sensitive data (such as **OTPs / two-factor authentication codes** and financial alerts) when delivered to untrusted third-party `NotificationListenerService` apps.
   - Bypassing this redaction requires `android.permission.RECEIVE_SENSITIVE_NOTIFICATIONS`, which has protection level `signature|role` (restricted to system intelligence, companion watch roles, etc.) and **cannot** be acquired by FocusManager.
   - Consequently, on Android 15+, `StatusBarNotification` extras (`EXTRA_TEXT`, `EXTRA_BIG_TEXT`, `EXTRA_MESSAGES`) for OTP/sensitive notifications arrive redacted/masked by the OS. FocusManager must handle missing/redacted text gracefully in the **Blocked notifications** tab (`L5`).
4. **`L5` Bypass & Privacy Guarantees:**
   - **Do NOT store or fire third-party `PendingIntent` (`notification.contentIntent`):** Opening or inspecting an entry in the **Blocked notifications** tab must display local metadata only and must never launch a blocked application or navigate to a blocked website (`L5`).
   - **Zero cloud upload (`L5`):** Notification titles, text, senders, and package names stay strictly in local Room storage; never synchronized to Firebase or sent to telemetry (`TEL-004`).
5. **Google Play Policy:**
   - No dedicated Play declaration form exists specifically for `NotificationListenerService` comparable to `AccessibilityService` or `ACCESS_BACKGROUND_LOCATION`, **but** Google Play's **Permissions and APIs that Access Sensitive Information** and **User Data** policies enforce strict review: Notification Access must map to a core user-facing feature (`CNT-003`), have clear prominent in-app disclosure + consent before opening Notification Access settings, and never harvest or transmit notification contents off-device.

#### Bypasses & Unknowns
- **Bypasses:**
  - Brief heads-up/audio/vibration flash before `onNotificationPosted()` -> `cancelNotification()` executes (race window if the app posts high-priority heads-up alerts).
  - `am force-stop` puts the package in stopped state and unbinds `NotificationListenerService` until user re-opens app or re-toggles Notification Access.
  - Some OEMs (Xiaomi/Huawei/Oppo/Vivo) aggressively kill or fail to rebind `NotificationListenerService` without battery/autostart exemptions (`AND-007`).
- **Unverified on emulator/physical device:**
  - Heads-up flash latency on API 26–36.
  - Exact Android 15/16 OTP redaction behavior on real messaging/banking notifications.
  - OEM rebind reliability after process death or reboot.
  - Owner specification answers still needed in `docs/spec/content.md` (`CNT-003`) for retention period, user clearing behavior, and display of OS-redacted/sensitive entries.

---

### 3.4 `TRG-003` & `TRG-004` — Daily Time Limits and Launch Count Limits (`UsageStatsManager`, `PROT-010`)

#### Documented Platform & Policy Behavior
1. **Why `UsageStatsManager.queryEvents()` + Room accumulator is the only viable Play-compliant mechanism:**
   - `UsageStatsManager.registerAppUsageObserver()` and `registerAppUsageLimitObserver()` require `android.permission.OBSERVE_APP_USAGE`, a `signature|privileged` permission reserved for system/Digital Wellbeing apps; calling them from a third-party Play app throws `SecurityException`.
   - `UsageStatsManager.queryUsageStats(INTERVAL_DAILY, ...)` aggregates into OS-defined UTC/system buckets that do not align with user-defined reset hours (`TRG-Q3`), do not expose granular launch transitions (`TRG-Q10`), and cannot cleanly separate multi-window/screen-off edge cases.
   - `UsageStatsManager.queryEvents(beginTime, endTime)` returns raw `UsageEvents.Event` records (`ACTIVITY_RESUMED` on API 29+ / `MOVE_TO_FOREGROUND` on API 26–28, paired with `ACTIVITY_PAUSED` / `MOVE_TO_BACKGROUND`, `ACTIVITY_STOPPED`, `SCREEN_INTERACTIVE`, `SCREEN_NON_INTERACTIVE`, `DEVICE_SHUTDOWN`).
   - **Retention limit:** Android provides **no public guarantee** for how long raw events remain in `queryEvents()`; internally, old raw events are pruned/rolled up (typically within days or ~1 week depending on OEM and storage). Therefore, FocusManager must incrementally ingest `queryEvents()` cursors into local Room tables (`T093` / `T094`) rather than relying on the OS buffer as durable history.
2. **Permissions & API 26–36+ gates:**
   - Declares `<uses-permission android:name="android.permission.PACKAGE_USAGE_STATS" />` (`tools:ignore="ProtectedPermissions"`), checked at runtime via `AppOpsManager.OPSTR_GET_USAGE_STATS` (`unsafeCheckOpNoThrow` API 29+ / `checkOpNoThrow` API 26–28) and granted manually via `Settings.ACTION_USAGE_ACCESS_SETTINGS`.
   - Subject to Android 13+ `ACCESS_RESTRICTED_SETTINGS` for sideloaded builds.
   - Google Play review expects core-functionality justification (time/launch limits and app detection) and transparent in-app disclosure before routing to Usage Access settings.
3. **Protected timers & clocks (`PROT-010`, `TRG-Q1`):**
   - `SystemClock.elapsedRealtime()` is monotonic and **continues advancing during deep sleep** (unlike `uptimeMillis()`, which pauses in deep sleep), resetting only on device reboot.
   - `Settings.Global.BOOT_COUNT` (API 24+) increments across reboots, letting Room records detect reboot boundaries and reconcile `elapsedRealtime()` deltas without trusting mutable `System.currentTimeMillis()` wall-clock jumps.
   - **Alarms (`AlarmManager`):**
     - Android 12 (API 31) introduced `SCHEDULE_EXACT_ALARM` (special access under *Alarms & reminders*).
     - Android 13 (API 33) introduced `USE_EXACT_ALARM` (auto-granted normal permission), **strictly restricted by Google Play policy to Alarm/Clock and Calendar apps**. FocusManager must **not** declare `USE_EXACT_ALARM`!
     - On Android 14+ (API 34+), `SCHEDULE_EXACT_ALARM` is **denied by default** for newly installed apps. FocusManager must check `AlarmManager.canScheduleExactAlarms()`, guide users via `Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM` when exact schedule/timer boundaries are desired, and fall back gracefully to inexact alarms / WorkManager / active FGS polling if denied (surfacing degraded timing status).
4. **Measurement edge cases & spec dependencies (`TRG-Q3`, `TRG-Q8`, `TRG-Q9`, `TRG-Q10`):**
   - **Website & group targets (`TRG-Q9`):** `UsageStatsManager` measures **Android package** foreground time only. It cannot measure per-website time inside a browser (e.g., `youtube.com` vs `wikipedia.org` inside Chrome). Measuring per-website time via Accessibility `url_bar` fails whenever Chrome hides its toolbar on scroll (`T044`), so per-website time limits on Android are either unsupported/unavailable or require explicit `TRG-Q9` owner scoping.
   - **Launch definition (`TRG-Q10`):** `ACTIVITY_RESUMED` fires on every task foreground resume (switching back from Recents, unlocking screen, dismissing a permission dialog), not solely on cold process launches. `T090`/`T094` must apply the owner's `TRG-Q10` definition and ensure blocked launch attempts are handled as specified.

#### Bypasses & Unknowns
- **Bypasses:**
  - Revoking Usage Access in Settings (must report `unavailable` immediately under `AND-004` / `T094`, never assume zero usage).
  - Clearing app storage wipes local Room counters/allowance (`PROT-005` `P9`).
  - Changing device time/timezone affects wall-clock schedules (`TRG-002`) and daily reset boundaries (`TRG-Q3` / `TRG-Q4`) unless reconciled against monotonic elapsed checks.
- **Unverified on emulator/physical device:**
  - `UsageEvents` edge behavior during split-screen / multi-window / Picture-in-Picture (`ACTIVITY_RESUMED` pairing on API 26–36).
  - `Settings.Global.BOOT_COUNT` availability/consistency across physical OEM ROMs.
  - `SCHEDULE_EXACT_ALARM` denial fallback accuracy during Deep Doze on API 34–36.

---

### 3.5 `TRG-005` — Wi-Fi Network and Geofence Triggers

#### 3.5.1 Wi-Fi Network Trigger (`ConnectivityManager` / `WifiManager`)

##### Documented Platform & Policy Behavior
1. **APIs across API 26–36+:**
   - `WifiManager.getConnectionInfo()` was **deprecated in API 31 (Android 12)**.
   - Recommended modern API (API 31+): `ConnectivityManager.registerNetworkCallback` with `NetworkRequest` (`TRANSPORT_WIFI`) and `ConnectivityManager.NetworkCallback(ConnectivityManager.NetworkCallback.FLAG_INCLUDE_LOCATION_INFO)`, reading `(networkCapabilities.transportInfo as? WifiInfo)?.ssid`. Without `FLAG_INCLUDE_LOCATION_INFO`, Android 12+ scrubs `WifiInfo` SSID/BSSID from `NetworkCapabilities`.
   - API 26–30 fallback: `ConnectivityManager.registerNetworkCallback` + `WifiManager.connectionInfo.ssid` (wrapped in double quotes `"MyWifi"`, strip surrounding quotes; handle `<unknown ssid>` / `WifiManager.UNKNOWN_SSID`).
2. **Permissions & Background Execution Complexity (`API 26–36+`):**
   - **API 26:** `ACCESS_WIFI_STATE` + `ACCESS_NETWORK_STATE` (check `ACCESS_COARSE_LOCATION` / `ACCESS_FINE_LOCATION` on API 27–28).
   - **API 29–32:** Requires `ACCESS_FINE_LOCATION`, **device-wide Location Services toggle ON**, and **`ACCESS_BACKGROUND_LOCATION`** if reading SSID in the background (otherwise `getSSID()` returns `<unknown ssid>`).
   - **API 33–36+ (`NEARBY_WIFI_DEVICES` vs `ACCESS_FINE_LOCATION` nuance):**
     - Android 13 (API 33) introduced `NEARBY_WIFI_DEVICES` (with optional `android:usesPermissionFlags="neverForLocation"`).
     - **Important documentation nuance:** While Android's Wi-Fi permissions guide discusses `NEARBY_WIFI_DEVICES` (`neverForLocation`) for Wi-Fi connection management, the `WifiInfo.getSSID()` API reference states that accessing `getSSID()` requires the same permissions as `WifiManager.getScanResults()` (which still requires `ACCESS_FINE_LOCATION`), and `NetworkCallback.FLAG_INCLUDE_LOCATION_INFO` explicitly checks location permissions and the system Location toggle.
     - Additionally, a `TRG-005` Wi-Fi trigger must detect joining a target Wi-Fi network **when no blocking session (and thus no `specialUse` FGS) is active yet**. `WorkManager` `NetworkType.UNMETERED` constraints and `JobInfo` persisted jobs **cannot** filter by a specific Wi-Fi SSID, and Android 10+ background execution limits scrub SSIDs in background receivers/jobs unless `ACCESS_BACKGROUND_LOCATION` (or an active FGS) is held.
     - Therefore, **until tested on API 33–36 emulators and physical devices in `T094`**, FocusManager cannot assume `NEARBY_WIFI_DEVICES` (`neverForLocation`) alone can read connected SSIDs from the background without `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` + Location toggle ON.
3. **Google Play Policy:**
   - If `ACCESS_BACKGROUND_LOCATION` is required/declared for background Wi-Fi SSID detection (and/or geofencing), it falls under Play's strict **Background Location Declaration** (prominent in-app disclosure, affirmative consent, demo video, Privacy Policy).
   - Under `TRG-Q14`, Wi-Fi SSIDs can identify physical locations (home/university/workplace) and are excluded from telemetry (`TEL-004`) and gated on sync rules.

##### Bypasses & Unknowns
- **Bypasses & gaps:**
  - Turning off Location toggle or revoking Location permission causes `<unknown ssid>` (must report `unavailable`, never falsely end/skip or assume disconnect).
  - Different physical networks sharing a common SSID (e.g., `"eduroam"` or `"Guest"`), hidden SSIDs, VPN/Ethernet links (`TRG-Q12`).
- **Unverified on emulator/physical device:**
  - Exact permission behavior of `NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` + `WifiInfo.getSSID()` with `NEARBY_WIFI_DEVICES` (`neverForLocation`) vs `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` on API 33–36 when the app has no foreground Activity/FGS.
  - Background delivery latency of `ConnectivityManager` callbacks vs `PendingIntent` registration across Doze/OEM ROMs.

#### 3.5.2 Geofence Trigger (`GeofencingClient` vs AOSP `LocationManager`)

##### Documented Platform & Policy Behavior
1. **Primary Candidate — Google Play Services `GeofencingClient` (`com.google.android.gms:play-services-location`):**
   - Power-efficient fused location batching managed by Google Play Services.
   - **Hard limits & guidance:** Maximum **100 active geofences** per app per user; official recommended minimum radius **100 m** (larger radii save power). Supports `setNotificationResponsiveness()` and `setLoiteringDelay()` (`DWELL`) for hysteresis (`TRG-Q13`).
   - **API 31+ `PendingIntent` requirement:** Must pass `PendingIntent.FLAG_MUTABLE` (combined with `FLAG_UPDATE_CURRENT`) so Play Services can attach geofence transition extras (`SecurityException` / crash otherwise).
   - **Permissions (API 26–36+):** Requires `ACCESS_FINE_LOCATION` (plus `ACCESS_COARSE_LOCATION` on API 31+) and **`ACCESS_BACKGROUND_LOCATION`** on API 29+. On API 30+, background location cannot be requested directly in an in-app dialog; the user must be guided to Settings to select *"Allow all the time"*.
   - **Persistence & Boot (`BOOT_COMPLETED`):** Geofences are **cleared on device reboot**, app `am force-stop`, package update, or clearing Google Play Services data. App must re-register geofences on `BOOT_COMPLETED` and `MY_PACKAGE_REPLACED`.
   - **API 34–36 `FOREGROUND_SERVICE_TYPE_LOCATION` rule:** Starting a `location` FGS from `BOOT_COMPLETED` on API 34+ fails unless `ACCESS_BACKGROUND_LOCATION` is granted. However, `GeofencingClient.addGeofences()` registers a `PendingIntent` with Play Services and does **not** require running a persistent `location` FGS while idle; FocusManager's session-time FGS remains `specialUse` (`ADR-0010`).
2. **Non-GMS Fallback — AOSP `LocationManager.addProximityAlert()`:**
   - Available on devices without Google Play Services (de-Googled AOSP, some Huawei/regional devices).
   - Also requires `ACCESS_FINE_LOCATION`, `ACCESS_BACKGROUND_LOCATION` (API 29+), and `PendingIntent.FLAG_MUTABLE` (API 31+), and is cleared on reboot.
   - Higher battery drain and coarser provider behavior than `GeofencingClient`'s fused engine.
   - **Architectural recommendation:** Use `GeofencingClient` when `GoogleApiAvailability.getInstance().isGooglePlayServicesAvailable(context) == ConnectionResult.SUCCESS`; on non-GMS devices, report `unavailable` truthfully by default (or fall back to `LocationManager.addProximityAlert` only if `TRG-Q13` explicitly approves its battery/accuracy trade-offs).
3. **Google Play Background Location Policy (`K2`):**
   - Requesting `ACCESS_BACKGROUND_LOCATION` triggers mandatory Play Console **Location Permissions Declaration**:
     - Geofencing must be clearly documented as a core user-facing feature (`TRG-005`).
     - In-app **Prominent Disclosure** must appear *before* any location runtime prompt, clearly stating background location is used to trigger location-based focus sessions even when the app is closed/not in use, with an **affirmative consent** button (not dismissible by tap-outside/back).
     - Play Console submission requires a **demonstration video** showing disclosure -> affirmative consent -> OS permission grant -> working geofence trigger, plus an accurate Privacy Policy and Data Safety entry (`T082`).

##### Bypasses & Unknowns
- **Bypasses:** Disabling device Location Services, revoking "Allow all the time" back to "While using", mock location apps (unless checked/disclosed under `TRG-Q13`), disabling Google Play Services, or `am force-stop` (wipes registered geofences until reopen).
- **Unverified on emulator/physical device:**
  - Emulator mock-location enter/exit latency and `BOOT_COMPLETED` re-registration on API 26/29/36.
  - Non-GMS `LocationManager.addProximityAlert` reliability and battery impact on real devices (`K2`).
  - Play Console review approval of `ACCESS_BACKGROUND_LOCATION` for focus-session triggers (`T082`).

---

### 3.6 `PROT-007` & `PROT-008` — Strict-Mode Anti-Uninstall and Settings Blocking under `K2`

#### Documented Platform & Policy Behavior
1. **Google Play Policy Prohibition (`H1` + `K2`):**
   - `H1` distributes FocusManager on Android exclusively via Google Play.
   - `K2` requires a **Google Play compliant self-control model**, explicitly forbidding promises to prevent disabling or uninstalling without policy-compliant technical evidence, and forbidding deceptive `AccessibilityService` use.
   - Google Play's **AccessibilityService API policy** (`answer/10964491`, `answer/16558241`) explicitly prohibits using `AccessibilityService` to:
     > *"prevent the ability for users to disable or uninstall any app or service unless authorized by a parent or guardian through a parental control app or by authorized administrators through enterprise management software."*
   - Google Play's **Device and Network Abuse policy** similarly prohibits consumer apps from using `DeviceAdminReceiver` (`BIND_DEVICE_ADMIN`) to block uninstallation or lock users out of devices.
2. **Evaluation of Historical Android Candidate Mechanisms:**
   - **Blocking App Info / Accessibility Settings via `AccessibilityService` (`PROT-008`):** **Policy-prohibited** on Google Play for consumer self-control apps (directly prevents disabling AccessibilityService and force-stopping/uninstalling FocusManager).
   - **Blocking `com.android.settings` / Play Store / Package Installer via `UsageStatsManager` + `BlockingActivity`:**
     - Conflicts with `K2` (cannot block Settings/Play Store/Package Installer wholesale or use prohibited anti-disable workarounds).
     - `UsageStatsManager` only reports package/activity transitions (`ACTIVITY_RESUMED`), not inner Settings sub-screens (e.g., blocking `com.android.settings` blocks Wi-Fi/Bluetooth/Accessibility too).
     - Easily bypassed via Launcher uninstall, Play Store app-page uninstall, `am force-stop`, Safe Mode, and Android 16's `mForceHideNonSystemOverlayWindow=true` over `com.android.settings` (`ADR-0010`).
   - **Date & Time Settings (`PROT-008`):** `PROT-010` (`SystemClock.elapsedRealtime()` + `Settings.Global.BOOT_COUNT`) already prevents system-clock manipulation from shortening active session timers or emergency-exit waits (`TRG-001`, `PROT-005`). Residual wall-clock questions for schedules (`TRG-Q4`) and daily resets (`TRG-Q3`) are owned by `T033`/`T088`/`T089`, not Settings UI blocking.
   - **Device Admin (`DeviceAdminReceiver`) / Device Owner (`DevicePolicyManager`):**
     - Since Android 7.0 (API 24+), standard consumer `DeviceAdminReceiver` grants **zero** uninstall protection (`Settings` offers a direct "Deactivate & uninstall" path).
     - Enterprise **Device Owner** (`setUninstallBlocked`) requires factory-reset / unprovisioned provisioning (`adb` `dpm` or MDM QR) and is incompatible with Play Store consumer self-control (`H1`, `K2`).
3. **Resulting `K2`-Compliant Strict-Mode Architecture (`PROT-007`–`PROT-009`):**
   - Classify **`PROT-007` (uninstall protection)** and **`PROT-008` (blocking system settings screens)** as **`unsupported`** on Android under the Google Play consumer self-control model (`K2`).
   - Enforce strict mode **inside FocusManager** via `PROT-001`–`PROT-006` (no early stop button, protected profile/rule edits, optional limited emergency exit with visible waiting screen `L1`, and `PROT-010` monotonic clock).
   - Surface **truthful UI warnings (`PROT-009`)** in `T103` disclosing all OS-level circumvention paths so the user knows exact boundaries before enabling strict mode:
     1. **Force Stop** in Android App Info permanently terminates the FGS and unbinds `AccessibilityService` + `NotificationListenerService` (`T008` verified).
     2. **Clear Storage / Clear Data** wipes local Room session state and emergency-exit allowances (see `PROT-005` `P9`).
     3. **Uninstall** via Launcher, Settings, or Google Play Store removes FocusManager immediately.
     4. **Safe Mode** reboot disables all third-party services.
     5. **Revoking permissions** (Accessibility, Usage Access, Display Over Other Apps, VPN, Notification Access, Location) or enabling **Android 17+ Advanced Protection Mode** degrades or stops the corresponding enforcement/trigger capabilities.

#### Unverified on Physical Devices
- Physical-device verification of OEM Settings/App Info/Launcher uninstall behaviors, Safe Mode recovery UX, and `T103` `PROT-009` warning flows remains **unverified** per `K2`.

---

## 4. Mapping to Existing Planned Tasks (M3 / M6 / M7 / M8 / M9 / M12)

No duplicate implementation tasks are required. The existing planned backlog already decomposes every `T030` capability cleanly:

| Capability | Existing Owning Task | Milestone | What It Already Covers | `T030` Constraints / Adjustments for That Task |
| --- | --- | --- | --- | --- |
| Browser Accessibility foundation & remaining `SITE-005` browsers | [T114](../../tasks/T114-implement-android-browser-accessibility-site-filtering.md) | M3 | Shared `AccessibilityService`, Chrome `url_bar`, Samsung Internet / Opera / Firefox node verification, `SITE-006` blocking | Shares the single `AccessibilityService` entry later extended by `T069` |
| `CNT-001` keywords & `CNT-002` app/website sections | [T069](../../tasks/T069-implement-android-keyword-and-section-filtering.md) | M8 | Kotlin matching (`test-vectors/` from `T066`), address/search-query & section rules, offline-capable quick rule updates, Compose UI | Enforce `L4` (no general visible-text scanning), check `accessibilityDataSensitive` / Android 17 AAPM, ensure `GLOBAL_ACTION_BACK` vs `BlockingActivity` loop safety |
| `CNT-003` notification suppression & **Blocked notifications** tab (+ `NTF-001`/`NTF-002`) | [T070](../../tasks/T070-implement-android-notifications-and-blocked-inbox.md) | M8 | `NotificationListenerService`, local offline Room inbox, active-session tab (`L5`), `NTF-001`/`NTF-002` channels | Use `cancelNotification` (not `snoozeNotification`); exclude calls/alarms/ongoing/self; never store/fire third-party `contentIntent`; handle API 35+ `RECEIVE_SENSITIVE_NOTIFICATIONS` redaction gracefully |
| Protected clock, `BootCount`, timers, schedules, counters | [T093](../../tasks/T093-implement-android-trigger-runtime.md) | M6 | Kotlin engines + `test-vectors/`, `elapsedRealtime` clock, Room state, `AlarmManager` / `BOOT_COMPLETED` | Use `Settings.Global.BOOT_COUNT` + `elapsedRealtime()`; use `SCHEDULE_EXACT_ALARM` + `canScheduleExactAlarms()` with inexact fallback (never `USE_EXACT_ALARM`) |
| `UsageStats`, launch, Wi-Fi & geofence adapters | [T094](../../tasks/T094-implement-android-usage-network-and-geofence-adapters.md) | M6 | `UsageStatsManager`, Wi-Fi adapter, geofence adapter, location permissions/disclosures, `unavailable` states | Incrementally ingest `queryEvents()` into Room (never `OBSERVE_APP_USAGE` / raw `queryUsageStats`); verify `NEARBY_WIFI_DEVICES` vs `ACCESS_FINE_LOCATION`+`ACCESS_BACKGROUND_LOCATION` on API 33–36 early; primary `GeofencingClient` (`FLAG_MUTABLE`, `>=100 m`, `BOOT_COMPLETED` re-register) with Play Background Location disclosure + video gate; report per-website time limits `unavailable` if `TRG-Q9` does not restrict to packages (built-in `T094` size-split guard covers splitting into usage/Wi-Fi/geofence tasks if needed) |
| Android trigger editors | [T095](../../tasks/T095-implement-android-trigger-editors.md) | M6 | Compose trigger configuration & permission prompts | Surface `TRG-Q14` local-only location sensitivity & Play disclosure flows |
| Strict-mode flows, storage & truthful limit warnings | [T103](../../tasks/T103-implement-android-protection-flows-and-truthful-warnings.md) | M7 | Room protection state, visible-wait tracking, capability status, `PROT-009` warnings | Mark `PROT-007` and `PROT-008` **`unsupported`** per `K2`/`ADR-0014` rather than creating anti-uninstall or Settings-blocking tasks; disclose Force Stop, Clear Data, Uninstall, Safe Mode, and AAPM truthfully |
| Play Console declarations & physical-device release check | [T082](../../tasks/T082-prepare-android-signed-builds-and-play-release.md) | M12 | Play Console `AccessibilityService`, `VpnService`, `specialUse` FGS, `ACCESS_BACKGROUND_LOCATION`, `PACKAGE_USAGE_STATS`, `NotificationListenerService` declarations | Requires demo videos for `specialUse` FGS, `AccessibilityService`, `VpnService`, and `ACCESS_BACKGROUND_LOCATION` if shipped |

---

## 5. Proposed Specification Updates and Open Questions (For Orchestrator Integration)

1. **`docs/spec/platforms/android.md` (mechanism table & `PROT-007`/`PROT-008`):**
   - Update `Keywords, application sections`, `Other applications' notifications`, `Time and launch limits, statistics`, `Location / Wi-Fi`, and `Protection against uninstalling and disabling` rows to align with `ADR-0014` (marking `PROT-007`/`PROT-008` `unsupported` under Google Play `K2` limits, while keeping all runtime/OEM mechanisms marked unverified on physical devices until `T069`/`T070`/`T093`/`T094`/`T103` emulator + device checks run).
2. **Proposed `> ❓ Question:` additions/updates for owner decision:**
   - **`docs/spec/content.md` (`CNT-003`):** Amend the existing retention/clearing/sensitive-content question to note Android 15+ (`API 35+`) `RECEIVE_SENSITIVE_NOTIFICATIONS` redaction—confirm that the **Blocked notifications** tab displays OS-unredacted metadata (package name, timestamp, non-redacted title/placeholder) without attempting privileged workarounds.
   - **`docs/spec/content.md` (`CNT-002`):** Confirm initial supported native app-section targets (e.g., YouTube Shorts, Instagram Reels), whether online signed/static rule-definition updates are permitted when offline cached/bundled rules remain primary (`L2`), and fallback behavior when an app update breaks section selectors (degraded `unavailable` status vs whole-app block).
   - **`docs/spec/protection.md` (`PROT-007`, `PROT-008`, `PROT-009` / `P8`):** Confirm accepting `unsupported` status on Android for `PROT-007` (anti-uninstall) and `PROT-008` (blocking system settings screens) under Google Play's self-control policy (`K2`), relying on `PROT-001`–`PROT-006`, `PROT-010`, and truthful `PROT-009` warnings (`T103`).
   - **`docs/spec/triggers.md` (`TRG-Q9`, `TRG-Q12`, `TRG-Q13`, `TRG-Q14`):** Note Android `T030` platform constraints feeding those existing questions: `UsageStatsManager` measures package-level time only (not per-website time); `GeofencingClient` requires Play Services + `ACCESS_BACKGROUND_LOCATION` Play declaration/video (and non-GMS devices report `unavailable` unless `LocationManager.addProximityAlert` fallback is selected); Wi-Fi background SSID reading likely requires `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` + Location toggle ON unless `T094` verifies `NEARBY_WIFI_DEVICES` suffices on API 33–36.
