# Android platform (AND)

A primary platform (decision B1). Language — Kotlin; UI — Jetpack Compose (decision C1).
Mechanism details will be clarified by a prototype (task T008) wherever the status is `research`.

## Owner decisions (2026-11-18)

[Decision K2](../decisions.md#k2-android-protection-and-validation) records the accepted product direction:

- Use the Google Play compliant distribution model. Android protection levels must describe their actual limits; strict mode must not promise prevention of disabling or uninstalling without validated, policy-compliant evidence.
- Evaluate Accessibility for each concrete feature purpose, with the required policy review, disclosure, consent and approval. This is not blanket authorization to prevent disabling or uninstalling FocusManager.
- A persistent foreground-service notification is acceptable.
- D1/D2. Pursue a foreground service with notification, usage events, blocking screen and optional purpose-specific Accessibility where justified. Immediately block access on activation. K2 device evidence remains required.
- Essential exceptions must preserve functional phone operation and emergency access. Settings, Google Play Store and package installers do not receive an automatic blanket exemption. This does not authorize blocking those screens through a prohibited mechanism.
- Require evidence from both a real device and emulators before accepting an enforcement mechanism. These decisions do not accept an implementation, default package list or mechanisms ADR.

The mechanisms below remain candidates for research and validation; owner acceptance of this direction does not establish that they work or that Google Play will approve a particular use.

## Mechanisms

| Feature | Android mechanism | Limitations |
|---------|------------------|-------------|
| Detecting application launches | Proposed baseline ([ADR-0010](../../architecture/decisions/0010-android-app-blocking-mechanisms.md)): `specialUse` foreground service + `UsageStatsManager.queryEvents` polling (~250 ms); optional `AccessibilityService` (`TYPE_WINDOW_STATE_CHANGED`) for justified features | Emulator-verified on API 26/29/36 (`T008`); real-device/OEM survival and Play Console approval unverified. Accessibility is enabled manually and requires Play declaration, disclosure, consent, and approval; graceful fallback to UsageStats required |
| Blocking applications | Full-screen `BlockingActivity` (with `GLOBAL_ACTION_HOME` helper when Accessibility is active) | Other applications' processes cannot be killed. On API 29+, launching `BlockingActivity` from FGS without Accessibility requires `SYSTEM_ALERT_WINDOW`; `TYPE_APPLICATION_OVERLAY` is hidden by Android 16 over `com.android.settings` |
| Blocking websites | Browser address-bar Accessibility with disclosure and consent, subject to K2 and revised ADR-0012. |
| Keywords, application sections | Proposed ([T030](../../../tasks/T030-research-android-advanced-capabilities.md) / [ADR-0014](../../architecture/decisions/0014-android-advanced-capabilities.md)): extend the single optional `AccessibilityService` (`isAccessibilityTool` omitted) strictly to verified browser address bars, scoped search inputs, and deterministic app-section nodes (`L4` general visible-text scanning excluded), paired with bundled + offline-cached local rules (`L2`) | DNS-only `VpnService` cannot see paths/queries; Play Accessibility declaration & video required; breaks when app UIs update; API 33+ `ACCESS_RESTRICTED_SETTINGS` (sideloaded), API 34+ `accessibilityDataSensitive`, and Android 17 `AdvancedProtectionManager` limit coverage; emulator/device runtime unverified (`T069`/`T114`) |
| Other applications' notifications | Proposed ([T030](../../../tasks/T030-research-android-advanced-capabilities.md) / [ADR-0014](../../architecture/decisions/0014-android-advanced-capabilities.md)): `NotificationListenerService` + `cancelNotification(key)` + local offline Room inbox (`L5`), excluding FocusManager itself, calls, alarms, and critical ongoing alerts, without storing/invoking third-party `contentIntent` | Separate notification-access permission + Play sensitive-permission disclosure; API 35+ `RECEIVE_SENSITIVE_NOTIFICATIONS` is `signature\|role`-restricted so OS redacts OTP/sensitive notification content; brief heads-up flash & OEM rebind survival unverified on device (`T070`) |
| Time and launch limits, statistics | Proposed ([T030](../../../tasks/T030-research-android-advanced-capabilities.md) / [ADR-0014](../../architecture/decisions/0014-android-advanced-capabilities.md)): incremental `UsageStatsManager.queryEvents()` ingestion into Room counters + `SystemClock.elapsedRealtime()`/`Settings.Global.BOOT_COUNT` protected clock + `SCHEDULE_EXACT_ALARM` (inexact fallback when denied) | "Usage access" permission; `OBSERVE_APP_USAGE` and `USE_EXACT_ALARM` unavailable for consumer focus apps; `UsageStatsManager` measures package-level foreground time only (not per-website time, `TRG-Q9`); multi-window/OEM survival unverified on device (`T093`/`T094`) |
| Location / Wi-Fi | Proposed ([T030](../../../tasks/T030-research-android-advanced-capabilities.md) / [ADR-0014](../../architecture/decisions/0014-android-advanced-capabilities.md)): `ConnectivityManager.NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` (API 31+) / `WifiManager` (API 26–30) for Wi-Fi; GMS `GeofencingClient` (`FLAG_MUTABLE`, `>= 100 m`, `BOOT_COMPLETED` re-register) for geofences; non-GMS `unavailable` unless `TRG-Q13` opts into `LocationManager.addProximityAlert` | Requires `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` (`T094` must verify API 33–36 `NEARBY_WIFI_DEVICES` vs fine/background location for background SSID); triggers Play Background Location Declaration & video; `TRG-Q14` local-only PII boundaries; device/Doze behavior unverified (`T094`) |
| Background operation | `specialUse` foreground service with persistent notification and `BOOT_COMPLETED` recovery | Emulator-verified on API 26/29/36 (survives Doze/Standby and `BOOT_COMPLETED` on API 36); physical OEM power-saving managers and `am force-stop` can still terminate both FGS and AccessibilityService |
| Protection against uninstalling and disabling | `unsupported` on Play-compliant consumer Android ([T030](../../../tasks/T030-research-android-advanced-capabilities.md) / accepted [ADR-0014](../../architecture/decisions/0014-android-advanced-capabilities.md)); `PROT-010` clock protection + `T103` truthful `PROT-009` warnings only | Google Play Accessibility & Device Abuse policies prohibit anti-disable/anti-uninstall locks outside parental/enterprise control; `DeviceAdminReceiver` grants no removal block on API 24+; Settings fragment isolation bypassed via Safe Mode, `am force-stop`, Clear Storage, and Launcher/Play Store (`K2`) |
| Storage | Local: Room (SQLite); synchronization — Firebase (see [synchronization](../sync.md)) | — |

## Requirements

### AND-001 A single application
The UI and agent form one application: the agent is implemented as a foreground service, with no interprocess IPC needed.

Platforms: Android — planned

### AND-002 Application identifier
An application in a list is identified by its package name. It is selected from a list of installed applications
with icons and names.

Platforms: Android — planned

### AND-003 System applications
The following are not blocked: FocusManager itself, the launcher, system UI, call and emergency call screens,
and the keyboard (APP-005).

Platforms: Android — planned

Decision K2 preserves this essential set while requiring functional phone operation and emergency access.
Settings, Google Play Store and package installers are not automatically exempt as whole applications;
strict-level protection remains subject to [protection research](../protection.md) and policy-compliant validation.

T061's owner-delegated ordinary default set is Contacts, the default SMS application, Clock and Calculator
([APP-007](../apps.md#app-007-basic-essential-applications)); all ordinary defaults are removable in
Default Exceptions. The owner confirmed a separate Protected System Components group for the critical
APP-005/AND-003 functions; these are not removable ordinary exceptions. Phone and emergency paths need
functional device-specific handling, including the preloaded emergency dialer where applicable.
Technical resolution (2026-12-14, T110; supersedes the earlier mapping question, not an owner choice). Android SDK 36
`api-versions.xml` and `javap` show that `RoleManager` (API 29+) only reports role availability and whether the
calling app holds a role; it cannot return another app's holder. The mapping therefore uses one public package
resolution path on API 26–36, with only the system dialer API gated by level, under narrow `<queries>` and without
`QUERY_ALL_PACKAGES` or hardcoded utility packages:
- Protected System Components: FocusManager; the resolved default `MAIN`/`CATEGORY_HOME` launcher, or every
  `HOME` candidate when no default is set; `com.android.systemui`; `TelecomManager.getDefaultDialerPackage()`
  (API 23+) and `getSystemDialerPackage()` (API 29+); system or preloaded handlers of the existing narrow emergency
  dialer intents (`android.intent.action.DIAL_EMERGENCY`, `com.android.phone.EmergencyDialer.DIAL`), resolved
  without dialing; and enabled IMEs from `InputMethodManager`.
- Default Exceptions: Contacts from the resolved default `MAIN`/`CATEGORY_APP_CONTACTS` activity, the default SMS
  application from `Telephony.Sms.getDefaultSmsPackage()` confirmed by an `SMS_DELIVER` receiver query, Clock from
  the resolved default `AlarmClock.ACTION_SHOW_ALARMS` activity, and Calculator from the resolved default
  `MAIN`/`CATEGORY_APP_CALCULATOR` activity. A function that resolves only to the system chooser or to nothing is
  omitted; no chooser candidate is guessed. A Contacts package that is already a protected dialer is not repeated.
- No resolved package that handles Settings, Play Store `market://` links or package installation is added to either
  group (K2).
Emulator evidence is in T008. OEM-specific results still require K2 physical-device verification.

### AND-004 Permissions
On first launch, the application guides the user through granting the required permissions (accessibility,
usage history, notifications and location as needed
for enabled features), and shows which are missing and which features do not work as a result.

Platforms: Android — planned

### AND-005 Choosing the website filtering method
D3 supersedes E4 and the dual-method ADR-0012 proposal. No FocusManager VPN, DNS tunnel, VPN permission, detection or method selector. Prefer the simplest effective supported-browser address-bar method with consent. Validate per browser.
D4. Apply the accepted limitation handling to actual filtering gaps. Warn and guide in ordinary mode. In strict mode require working protection before activation or block unsupported browsers under SITE-006. No VPN-only path.

T044 retains historical prototype evidence. Only the non-VPN path remains in scope under [OD](../decisions.md#od-android).

Platforms: Android — research (prototype evidence recorded in `T044`; implementation gated on `ADR-0012` acceptance)

### AND-006 Minimum version
Android 8.0 (API 26) and later (GEN-004: covers the vast majority of devices).

Platforms: Android — planned

### AND-007 Resilience to power saving
The application checks whether power saving restricts it and guides the user through
exemption from battery optimization (with instructions for popular manufacturers).

Platforms: Android — planned
