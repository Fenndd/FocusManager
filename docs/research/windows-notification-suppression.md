# Windows Blocked-Application Notification Suppression and Local Capture (T117)

- **Task:** [T117 — Research Windows blocked-app notification suppression and capture](../../tasks/T117-research-windows-blocked-notification-suppression.md)
- **Status:** Research report (`documentation-only`; no host Windows setting, notification, Action Center entry, or registry key was modified; no live WinRT `UserNotificationListener` prototype binary was compiled or executed)
- **Verification date:** 2026-12-12
- **Related specifications & decisions:**
  - [CNT-003](../spec/content.md#cnt-003-notifications-from-blocked-applications) (`L5` blocked-notification viewing)
  - [NTF-001](../spec/notifications.md#ntf-001-blocking-notification), [NTF-002](../spec/notifications.md#ntf-002-suppressing-repeats) (FocusManager's own blocking notifications — kept distinct from `CNT-003`)
  - [APP-002](../spec/apps.md#app-002-matching-the-full-identifier), [APP-003 (removed)](../spec/apps.md#app-003-matching-by-filename)
  - [WIN-001, WIN-003, WIN-009, WIN-010](../spec/platforms/windows.md)
  - [K1 Q4/Q6/Q14/Q15](../spec/decisions.md#k1-windows-service-and-session-behavior), [L5](../spec/decisions.md#l5-blocked-notification-viewing), [H2](../spec/decisions.md#h-release-and-distribution)
  - Proposed [ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md) (`Status: Proposed`)
  - Proposed [ADR-0016](../architecture/decisions/0016-windows-notification-suppression.md) (`Status: Proposed`)
- **Downstream / sibling tasks (not modified here):** [T067](../../tasks/T067-implement-windows-blocked-notifications-inbox.md) (Windows blocked-notifications inbox), [T068](../../tasks/T068-implement-windows-closed-ui-blocking-notifications.md) (closed-UI `NTF-001` delivery), [T079](../../tasks/T079-build-windows-service-installer-and-uninstall.md) (website installer), [T080](../../tasks/T080-verify-microsoft-store-windows-packaging.md) (Microsoft Store packaging).

---

## 1. Executive Summary

1. **Package identity is mandatory for `UserNotificationListener`:** Microsoft's `Windows.UI.Notifications.Management.UserNotificationListener` API requires **package identity** (full MSIX packaging or a **Sparse Package with external location** using `<uap10:AllowExternalContent>true</uap10:AllowExternalContent>`) plus `<uap3:Capability Name="userNotificationListener" />` in `Package.appxmanifest`. A plain unpackaged Win32/Tauri desktop binary without package identity cannot use `UserNotificationListener`. Sparse packages require **Windows 10, version 2004 (build 19041)** or later and a trusted code-signing certificate matching the manifest `Publisher`.
2. **Interactive user session only — incompatible with Session 0 service:** `RequestAccessAsync()` **must be called from a UI thread** in the interactive user session, and user consent is controlled per-user via Windows **Settings → Privacy → Notifications** (`ms-settings:privacy-notifications`). `FocusManager.Agent` running as a `LocalSystem` service in Session 0 (`ADR-0009`) has no interactive UI context and cannot host `UserNotificationListener`. User-session execution must live in a packaged/identity-granted user-session component (`FocusManager.SessionHelper` or the Tauri desktop host).
3. **Honest Windows OS limit — reactive Action Center removal, NOT pre-popup prevention:** `UserNotificationListener` is a reactive observer (`NotificationChanged` + `GetNotificationsAsync(NotificationKinds.Toast)` + `RemoveNotification(uint)`), **not** a pre-delivery toast hook. Windows creates and may briefly show a toast banner and play a sound *before* `NotificationChanged` fires and `RemoveNotification(id)` dismisses/removes it from Action Center. `ToastNotification.SuppressPopup` applies only to notifications created by the caller's own app. Windows provides **no public, supported third-party API** to silently block individual apps' toast popups/sounds pre-display while still capturing their payload locally. Global Focus Assist / Do Not Disturb (`FocusSessionManager`, whose `TryStartFocusSession`/`DeactivateFocus` are Microsoft Limited Access Features) is global rather than per-app and **must not** be substituted for selective `CNT-003` hiding.
4. **AUMID-to-exe matching is lossy for unpackaged Win32 apps:** `UserNotification.AppInfo` exposes `AppUserModelId`, `PackageFamilyName`, `Package`, and `DisplayInfo.DisplayName`, **not** a direct `.exe` file path (`APP-002`). Packaged Store/MSIX apps resolve cleanly via `Package`/`PackageFamilyName`, whereas unpackaged Win32 senders may use custom explicit AUMIDs, Start Menu `.lnk` AUMIDs, or leave `AppInfo`/`AppUserModelId` empty/null. In `allowlist` mode (`A2`), unresolvable senders create a product policy question (hide unknown senders vs. leave visible) that must be decided by the owner before `T067`.
5. **Local-only capture & safe rendering (`L5`):** Captured records (`AppDisplayName`, `AppUserModelId`, `ResolvedAppPath`, `Title`, `BodyText`, `CreationTime`, `CapturedAt`) must stay strictly in the user's local SQLite partition (`ADR-0009 D6`) with **zero cloud upload or telemetry**, and the **Blocked notifications** tab must display plain-text read-only entries without invoking toast activation payloads, clickable URLs, or blocked `.exe` launches.

---

## 2. Host Environment & Verification Scope

### 2.1 Host Windows Build Observed (Read-Only)

Inspected on 2026-12-12 via read-only PowerShell queries (`[System.Environment]::OSVersion` and `HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion`):

| Field | Observed Value | Status |
| --- | --- | --- |
| `[System.Environment]::OSVersion.VersionString` | `Microsoft Windows NT 10.0.26300.0` (`Win32NT`) | `verified` |
| `ProductName` (registry) | `Windows 10 Home` | `verified` |
| `DisplayVersion` | `26H2` | `verified` |
| `CurrentBuild` / `UBR` | `26300` / `10251` | `verified` |
| `EditionID` | `Core` | `verified` |
| Repository Windows SDK TFM (`FocusManager.Platform.Windows.csproj`) | `net10.0-windows` | `verified` |

### 2.2 What Was Verified vs. Not Verified

- **Verified via official Microsoft Learn documentation (`learn.microsoft.com`, checked 2026-12-12):** `UserNotificationListener` API contract, package-identity requirement (MSIX / sparse package), `uap3:Capability Name="userNotificationListener"`, `AllowExternalContent` minimum OS build (`19041`), `RequestAccessAsync()` UI-thread and Settings consent model (`UserNotificationListenerAccessStatus`), `UserNotification` / `AppInfo` / `NotificationBinding.GetTextElements()` metadata fields, `FocusSessionManager` Limited Access restriction, and absence of a pre-display third-party toast interception hook.
- **Not verified at runtime (`not verified`):** No live C# WinRT `UserNotificationListener` prototype was built, signed with a sparse package, or executed against live toast notifications on build `26300.10251` (this task is documentation-only under disjoint boundaries and avoids modifying host packages, notification settings, Action Center, or registry). Live banner-flash latency, exact Win32 AUMID population across third-party apps (browsers, Discord, Steam, Telegram, etc.), and sparse-package multi-binary sharing between the Tauri UI and `FocusManager.SessionHelper` remain **`not verified`** until a bounded prototype in `T067` / `T079` / `T080`.

---

## 3. Primary Microsoft Documentation Sources (`learn.microsoft.com`)

| Ref | Topic | Primary Microsoft Learn Source |
| --- | --- | --- |
| `[MS-NTL]` | Notification listener overview, `uap3:userNotificationListener`, UI-thread `RequestAccessAsync()`, Action Center removal | [Notification listener](https://learn.microsoft.com/en-us/windows/apps/design/shell/tiles-and-notifications/notification-listener) |
| `[MS-UNL]` | `UserNotificationListener` API (`Current`, `RequestAccessAsync`, `GetAccessStatus`, `GetNotificationsAsync`, `RemoveNotification`, `ClearNotifications`, `NotificationChanged`; `UniversalApiContract` v3.0 / build 14393+) | [UserNotificationListener Class](https://learn.microsoft.com/en-us/uwp/api/windows.ui.notifications.management.usernotificationlistener) |
| `[MS-UNL-REM]` | `UserNotificationListener.RemoveNotification(UInt32)` signature and requirements | [UserNotificationListener.RemoveNotification](https://learn.microsoft.com/en-us/uwp/api/windows.ui.notifications.management.usernotificationlistener.removenotification) |
| `[MS-UN]` | `UserNotification` properties (`AppInfo`, `CreationTime`, `Id`, `Notification`) | [UserNotification Class](https://learn.microsoft.com/en-us/uwp/api/windows.ui.notifications.usernotification) |
| `[MS-APPINFO]` | `AppInfo` (`AppUserModelId`, `PackageFamilyName`, `Package`, `DisplayInfo`, `Id`, `GetFromAppUserModelId`) | [AppInfo Class](https://learn.microsoft.com/en-us/uwp/api/windows.applicationmodel.appinfo) |
| `[MS-GETTEXT]` | `NotificationBinding.GetTextElements()` (`AdaptiveNotificationText`) | [NotificationBinding.GetTextElements](https://learn.microsoft.com/en-us/uwp/api/windows.ui.notifications.notificationbinding.gettextelements) |
| `[MS-IDENTITY]` | Sparse package with external location (`uap10:AllowExternalContent`, signing, `Add-AppxPackage -ExternalLocation`, min Windows 10 2004 / build 19041) | [Grant package identity by packaging with external location](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/grant-identity-to-nonpackaged-apps) |
| `[MS-AUMID]` | Application User Model IDs (`AppUserModelIDs`) for Win32 processes, shortcuts, and packaged apps | [Application User Model IDs (AppUserModelIDs)](https://learn.microsoft.com/en-us/windows/win32/shell/appids) |
| `[MS-APPNTF]` | Windows App SDK App Notifications (`AppNotificationManager`, `ToastNotification.SuppressPopup` for own app only) | [App notifications overview](https://learn.microsoft.com/en-us/windows/apps/develop/notifications/app-notifications/) |
| `[MS-FOCUS]` | `FocusSessionManager` (Windows 11; `TryStartFocusSession`/`DeactivateFocus` are Microsoft Limited Access Features) | [FocusSessionManager Class](https://learn.microsoft.com/en-us/uwp/api/windows.ui.shell.focusessionmanager) *(searched via `learn.microsoft.com`)* |
| `[MS-SET-URI]` | `ms-settings:privacy-notifications` and `ms-settings:quiethours` via `Launcher.LaunchUriAsync` | [Launch the Windows Settings app](https://learn.microsoft.com/en-us/windows/uwp/launch-resume/launch-settings-app) |

---

## 4. Technical Findings on Windows Notification APIs

### 4.1 Package Identity Requirement vs. FocusManager Desktop Stack

FocusManager's target desktop architecture (`ADR-0007`, `ADR-0009`, `H2`) combines:
- A privileged Windows service (`FocusManager.Agent`, `LocalSystem`, Session 0 — `ADR-0009 D1`/`D2`),
- A per-session helper (`FocusManager.SessionHelper`, `asInvoker` in the user session — `ADR-0009 D3`),
- A Tauri 2 + React + TypeScript desktop UI (`src/Desktop/`, unpackaged WebView2/Rust binary by default — `T017`),
- Two distribution channels (`H2`): **Microsoft Store** (`T080`) and **own website installer** (`T079`).

`UserNotificationListener` (`[MS-NTL]`, `[MS-UNL]`, `[MS-IDENTITY]`) imposes strict identity requirements:
1. **Unpackaged Win32/Tauri binaries cannot call `UserNotificationListener`:** Without package identity, Windows cannot bind a Package Family Name (PFN) or verify the declared `userNotificationListener` capability (`<uap3:Capability Name="userNotificationListener" />`), so `UserNotificationListener` calls fail.
2. **Option A — Full MSIX Packaging (`T080` Microsoft Store path):** `Package.appxmanifest` declares `<uap3:Capability Name="userNotificationListener" />` directly. Note that `T080` has not yet verified combining a privileged `desktop6:Service` with Store policies and `K1 Q14` minimum OS version.
3. **Option B — Sparse Package with External Location (`T079` website installer path):** An unpackaged installer (WiX/Inno/MSI) can register an external-location sparse package (`<uap10:AllowExternalContent>true</uap10:AllowExternalContent>`) alongside the installed binaries (`Add-AppxPackage -Register ... -ExternalLocation ...` or `Windows.Management.Deployment.PackageManager`) and embed `<msix>` identity metadata in the executable's application manifest (`[MS-IDENTITY]`):
   - **OS version impact (`WIN-009` / `K1 Q14`):** While `UserNotificationListener` itself requires Windows 10 1607 (build 14393), sparse packages with `uap10:AllowExternalContent` require **Windows 10, version 2004 (build 19041)** or later (`[MS-IDENTITY]`). Currently `WIN-009` declares Windows 10 1809 (build 17763). Thus on Windows 10 1809–1909, an unpackaged website install cannot obtain sparse-package identity.
   - **Code-signing requirement:** A sparse package `.msix` must be signed with a certificate trusted on the target machine matching `Identity/@Publisher` (e.g., public CA OV/EV or Azure Trusted Signing for production; self-signed certificates fail unless imported into `TrustedPeople`, which is unsuitable for end-user website installs).
   - **Multi-process identity note:** If `FocusManager.SessionHelper` runs the background listener while the Tauri UI is closed (`K1 Q4`/`Q6`), **both** the UI process (calling `RequestAccessAsync()` on a UI thread) and `FocusManager.SessionHelper` (listening while UI is closed) must participate in the package identity (e.g., multiple `<Application>` entries or shared package identity in the external-location manifest) — `not verified` at runtime.

### 4.2 User Consent, UI-Thread Rule, and Session 0 Incompatibility

| Aspect | Verified Behavior (`[MS-NTL]`, `[MS-UNL]`, `[MS-SET-URI]`) | Architectural Impact |
| --- | --- | --- |
| **Consent API** | `UserNotificationListener.Current.RequestAccessAsync()` returns `UserNotificationListenerAccessStatus`: `Unspecified` (`0`), `Allowed` (`1`), or `Denied` (`2`). | `RequestAccessAsync()` **must be called from a UI thread**. Calling it from Session 0 (`FocusManager.Agent`) or a headless non-UI thread fails/is unsupported. |
| **Non-prompting check** | `GetAccessStatus()` returns the current `UserNotificationListenerAccessStatus` without prompting. | Safe to check on session/helper startup after initial UI consent is granted. |
| **Settings control** | User grants/revokes access in **Windows Settings → Privacy → Notifications** (deep-linkable via `ms-settings:privacy-notifications`). Once `Denied`, `RequestAccessAsync()` immediately returns `Denied` until changed in Settings. | UI must explain why access is needed before calling `RequestAccessAsync()`, and offer a Settings link (`ms-settings:privacy-notifications`) + honest degraded status if `Denied`. |
| **Session 0 boundary (`ADR-0009`)** | `FocusManager.Agent` runs as `LocalSystem` in Session 0 (`WTSQueryUserToken` / no interactive desktop UI). `UserNotificationListener.Current` is scoped to the calling interactive user's session and package identity. | `UserNotificationListener` **must run in the interactive user session** (never in Session 0). Each logged-on Windows user has separate consent and notification streams (`K1 Q2`/`Q15` aligned). |
| **Closed-UI requirement (`K1 Q4`/`Q6`)** | When the Tauri UI window is closed, enforcement continues (`K1 Q4`). A listener inside the Tauri process stops if the user exits the UI process; a listener inside `FocusManager.SessionHelper` (or a packaged `UserNotificationChangedTrigger` background task) continues while the active FocusManager session runs. | Placing the runtime listener in `FocusManager.SessionHelper` (with UI consent triggered by the Tauri UI) keeps suppression working when the UI window is closed, while keeping rules/storage in `FocusManager.Agent` (`ADR-0009 D1`/`D3`). |

### 4.3 Critical Capability Check: Pre-Popup Suppression vs. Post-Appearance Removal

**Honest answer:** `UserNotificationListener` **cannot prevent** a third-party application's toast banner from popping up or playing a sound before Windows displays it.

1. **How `UserNotificationListener` works:**
   - Windows posts the third-party app's toast to the system notification platform.
   - Windows raises `UserNotificationListener.NotificationChanged` (or triggers a `UserNotificationChangedTrigger` background task) *after* the notification enters the notification pipeline.
   - Calling `UserNotificationListener.RemoveNotification(uint notificationId)` removes the notification from **Action Center** and dismisses it if still active, **reactively**.
   - **Consequence (`not verified` exact ms latency on build 26300):** Because `NotificationChanged` + `GetNotificationsAsync(NotificationKinds.Toast)` + rule lookup + `RemoveNotification(id)` executes asynchronously after OS toast creation, the user may see a **brief on-screen toast banner flash** and/or hear the notification chime before dismissal completes.
2. **Why `SuppressPopup` does not solve `CNT-003`:**
   - `ToastNotification.SuppressPopup` (`[MS-APPNTF]`) is a property set by the *originating app* on its own outbound `ToastNotification` before calling `Show()`. A listener cannot set `SuppressPopup = true` on another application's notification.
3. **Why Global Focus Assist / Do Not Disturb MUST NOT be substituted:**
   - Windows 11 `FocusSessionManager` (`[MS-FOCUS]`) and Windows Focus Assist / Do Not Disturb (`ms-settings:quiethours`) are **global** per-user modes (suppressing notifications from *all* apps except priority lists, not selectively hiding only FocusManager-blocked apps). Moreover, `FocusSessionManager.TryStartFocusSession()` and `DeactivateFocus()` are Microsoft Limited Access Features requiring an unlock token, and Win32 has no documented public API to toggle Focus Assist/DND.
   - Substituting global DND would hide allowed/essential notifications (including FocusManager's own `NTF-001` or allowed study apps) and contradict `CNT-003` ("notifications from blocked applications are hidden").
4. **Why mutating `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\<AppID>` is unsuitable:**
   - That registry path is an undocumented internal Windows settings store, not a public developer API.
   - Setting `Enabled = 0` or `ShowInActionCenter = 0` tells Windows not to emit/store the toast at all — which **prevents `UserNotificationListener` from capturing the notification** for the **Blocked notifications** tab (`L5`)!
   - It also creates persistent user-setting corruption risk on crash (`K1 Q16`) and fails same-user multi-session isolation (`G-ISO-1`).

### 4.4 Available Metadata & AUMID-to-Blocked-Exe Matching Caveats

#### Exposed Metadata (`[MS-UN]`, `[MS-APPINFO]`, `[MS-GETTEXT]`)

| Property / Method | Type | Available Content | Notes / Caveats |
| --- | --- | --- | --- |
| `UserNotification.Id` | `uint` | System-unique notification ID | Required argument for `RemoveNotification(uint id)`. |
| `UserNotification.CreationTime` | `DateTimeOffset` | Timestamp when Windows created the notification | Accurate local creation timestamp; use alongside local `CapturedAt`. |
| `UserNotification.AppInfo.DisplayInfo.DisplayName` | `string` | Human-readable app name (when resolved) | May be empty/generic if `AppInfo` is null or unresolved. |
| `UserNotification.AppInfo.AppUserModelId` | `string` | AUMID of sending app | Format `<PFN>!<AppId>` for Store/MSIX; explicit string or shortcut AUMID for some Win32 apps; **may be null/empty** for legacy Win32 senders. |
| `UserNotification.AppInfo.PackageFamilyName` / `Package` | `string` / `Package` | MSIX/UWP package family and `InstalledPath` | Populated for packaged apps; null/empty for unpackaged Win32 apps. |
| `ToastBinding.GetTextElements()` | `IReadOnlyList<AdaptiveNotificationText>` | Ordered text elements from `KnownNotificationBindings.ToastGeneric` | First element is conventionally the title; remaining elements form body text. Rich images/actions are not required for `L5` plain-text capture. |

#### App-to-Rule Matching Gap (`APP-002` vs. AUMID)

FocusManager identifies Windows apps by **normalized full `.exe` path** (`APP-002`, `APP-006`; bare filename matching `APP-003` was removed in `T012`). Windows notifications identify senders by **AUMID / PackageFamilyName**, not `.exe` path:

1. **Packaged apps (MSIX / Microsoft Store):** `AppInfo.Package.InstalledPath` and `AppInfo.PackageFamilyName` are reliable. FocusManager can resolve executables inside the package's install directory (or let the user's app picker record the AUMID alongside the `.exe` path) so blocked Store apps match accurately.
2. **Unpackaged Win32 apps:**
   - Apps that install a Start Menu `.lnk` with `System.AppUserModel.ID` (`[MS-AUMID]`) or call `SetCurrentProcessExplicitAppUserModelID` expose an AUMID string that does **not** contain the `.exe` path. Matching requires building a local per-user AUMID-to-`.exe` index (e.g., scanning Start Menu shortcuts via `IShellLink`/`IPropertyStore` `PKEY_AppUserModel_ID` and inspecting running processes' AUMIDs via `GetApplicationUserModelId`).
   - Legacy Win32 apps (or background tray tools) without an explicit AUMID or shortcut may produce **null `AppInfo` or empty `AppUserModelId`** — making deterministic `.exe` matching impossible for those notifications.
3. **Allowlist-mode (`A2`) policy ambiguity:** When `AppInfo` / `AppUserModelId` cannot be resolved to a known `.exe` path during an allowlist session, FocusManager faces a product choice:
   - *Fail-open (do not hide unknown senders):* prevents accidentally hiding critical OS/system notifications (`APP-005`), at the cost of possibly leaking a legacy Win32 app's toast if it lacks an AUMID.
   - *Fail-closed (hide all unknown-sender notifications):* risks hiding Windows system/security/essential notifications.
   - This trade-off is recorded as an explicit gating question for `docs/spec/content.md` before `T067`.
4. **Excluding FocusManager itself (`NTF-001` vs. `CNT-003`):** FocusManager's listener **must** unconditionally ignore notifications matching FocusManager's own AUMID / package family so `NTF-001` blocking notifications are never hidden or routed into the **Blocked notifications** tab.

---

## 5. Local-Only Boundary & Safe Non-Bypassing Display (`L5`)

1. **Zero Cloud Upload (`L5`, `T067` AC #5):**
   - Notification text (`Title`, `BodyText`), sender metadata (`AppDisplayName`, `AppUserModelId`, `ResolvedAppPath`), and timestamps (`CreationTime`, `CapturedAt`) must be persisted **only** in the user's local SQLite partition (`ADR-0009 D6` `%ProgramData%\FocusManager\users\<SID>\focusmanager.db` via `FocusManager.Persistence.Sqlite`).
   - `T021` Firebase sync documents and `T072`–`T077` telemetry/crash payloads **must never** contain captured notification content or third-party app notification metadata.
   - In the `ADR-0009` split, `FocusManager.SessionHelper` (user session) forwards captured metadata over the authenticated per-session helper pipe to `FocusManager.Agent` (Session 0), which evaluates rules and writes to the protected SQLite partition (`D6`) — keeping storage inaccessible to tampering in strict mode while remaining 100% offline.
2. **No Rule Bypass When Viewing (`L5`, `CNT-003`):**
   - Removing the notification from Action Center via `RemoveNotification(id)` prevents the user from clicking the native Windows toast activation (`Launch` arguments / protocol URI) in Action Center.
   - In the Desktop UI **Blocked notifications** tab (`T067`), render each captured notification as **read-only plain text** (`AppDisplayName`, `CreationTime`, `Title`, `BodyText`):
     - Do **not** store or invoke toast activation arguments (`ToastNotification` launch payload / action buttons).
     - Do **not** linkify URLs or execute `shell:open` on text containing `https://...` links (which could bypass `SITE-*` / `CNT-001` / `CNT-002` browser/app checks).
     - Provide **no** "Open app" / "Switch to app" button while the app is blocked (`APP-001`).

---

## 6. Proposed Gating Questions for `docs/spec/content.md` (Before `T067`)

Per `T117` Acceptance Criterion 3 (and disjoint file ownership, passed to the orchestrator for integration into `docs/spec/content.md`):

1. **Retention, clearing & sensitive-content display (already open in `content.md`):** Define maximum retention period/count, whether users may clear individual/all entries during an active strict session vs. only after, and whether notification bodies are shown immediately or behind a tap-to-reveal / redaction toggle.
2. **Banner-flash OS limit & packaging trade-off (new from `T117`):** Confirm whether reactive `UserNotificationListener` removal (which removes toasts from Action Center and dismisses active banners *after* creation, so a brief popup flash/sound may occur) is acceptable for Windows `CNT-003` with honest UI disclosure — and confirm whether `T079` website installs should adopt a signed **Sparse Package** (raising `CNT-003` support to Windows 10 2004 / build `19041+` and requiring trusted code signing) or report `CNT-003` as `unsupported` on unpackaged website installs while supporting it on Store MSIX (`T080`).
3. **Unresolved Win32 sender handling in allowlist mode (new from `T117`):** Confirm that notifications whose `AppInfo` / `AppUserModelId` is empty or cannot be mapped to a known `.exe` path remain **visible (not hidden)** so FocusManager never suppresses OS/essential notifications by mistake, with a truthful capability note in UI.
