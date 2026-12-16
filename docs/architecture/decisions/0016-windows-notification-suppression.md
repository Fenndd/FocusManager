# ADR-0016: Windows Blocked-Application Notification Suppression and Local Capture

> **Owner update, 2026-12-14 (T121).** F1–F4 require best-effort suppression, accept brief Windows appearance if unavoidable and specify both channels, unknown senders and inbox retention. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-12
- Related: [T117 research note](../../research/windows-notification-suppression.md), [ADR-0009](0009-windows-service-and-user-session-boundary.md) (accepted 2026-12-16 with the R1 condition: a Windows service only if [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) shows it is needed; the user-session listener below lives in a user-session process either way), [content.md](../../spec/content.md) (`CNT-003`), [notifications.md](../../spec/notifications.md) (`NTF-001`, `NTF-002`), [apps.md](../../spec/apps.md) (`APP-002`, `APP-005`), [platforms/windows.md](../../spec/platforms/windows.md) (`WIN-001`, `WIN-003`, `WIN-009`, `WIN-010`), [decisions.md](../../spec/decisions.md) (`K1 Q4/Q6/Q14/Q15`, `L5`, `H2` ([Release and distribution](../../spec/decisions.md#h-release-and-distribution)))
- Acceptance: accepted by the owner on 2026-12-16 ([decisions R3](../../spec/decisions.md#r3-windows-adrs)). The prototype evidence of [T117](../../../tasks/T117-research-windows-blocked-notification-suppression.md) remains open; it is evidence to collect, not a gate on this ADR. The `CNT-003` gating questions of the [research note](../../research/windows-notification-suppression.md#6-proposed-gating-questions-for-docsspeccontentmd-before-t067) are answered by the owner decisions OF F1–F4 and decision Q1 (see Decision). This ADR does not authorize implementation by itself and does not modify `ADR-0009` or `docs/spec/content.md`.

## Context

Under [`CNT-003`](../../spec/content.md#cnt-003-notifications-from-blocked-applications) and owner decision [`L5`](../../spec/decisions.md#l5-blocked-notification-viewing), when enabled in an active profile, FocusManager hides notifications from blocked applications during a session and provides a dedicated local/offline **Blocked notifications** tab usable even while a session is active, without uploading notification content to the cloud or allowing an entry to bypass active application/site rules.

Windows architectural constraints (`ADR-0009`, `K1 Q4/Q6/Q15`) and Microsoft platform rules (`learn.microsoft.com` findings in [windows-notification-suppression.md](../../research/windows-notification-suppression.md)) shape what Windows can actually support:

- `FocusManager.Agent` runs as a `LocalSystem` Windows service in Session 0 (`ADR-0009 D1`/`D2`) and has no interactive desktop UI thread or per-user notification listener context.
- `Windows.UI.Notifications.Management.UserNotificationListener` requires **package identity** (MSIX or a signed Sparse Package with `uap10:AllowExternalContent` on Windows 10 2004 / build `19041+`), `<uap3:Capability Name="userNotificationListener" />`, and UI-thread user consent (`RequestAccessAsync()`, controllable in Windows Settings → Privacy → Notifications).
- Windows offers **no public, supported third-party API** to prevent an arbitrary app's toast banner from popping up or chiming *before* creation while still capturing its content; `UserNotificationListener` removes notifications *reactively* from Action Center (`RemoveNotification(id)`).
- Global Focus Assist / Do Not Disturb (`FocusSessionManager`) is global rather than per-app (with `TryStartFocusSession`/`DeactivateFocus` gated as Microsoft Limited Access Features) and must not be substituted for selective `CNT-003` hiding.

## Decision

> R1 caveat (2026-12-16): `FocusManager.SessionHelper` and the agent helper pipe come from the ADR-0009 service design. If [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) leads the owner to a no-service approach, the same responsibilities move to the user-session process that approach provides; the mechanism chosen here does not change.

Accepted by the owner on 2026-12-16 ([decisions R3](../../spec/decisions.md#r3-windows-adrs)), aligned with the owner decisions OF F1–F4 ([decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14)) and Q1 of [decisions Q](../../spec/decisions.md#q-owner-answers-to-the-acceptance-queue--2026-12-16). The prototype evidence of `T117` is still open and is not a gate on this ADR. [`T067`](../../../tasks/T067-implement-windows-blocked-notifications-inbox.md) implements it:

1. **Interactive User-Session Listener Behind a Core Port (Never Session 0):**
   - Define a platform-neutral port in `FocusManager.Core` (implemented in `FocusManager.Platform.Windows`) for `CNT-003` notification observation, removal, and permission status reporting.
   - Host the runtime `UserNotificationListener` subscription (`NotificationChanged` + `GetNotificationsAsync(NotificationKinds.Toast)` + `RemoveNotification(uint)`) in the interactive user session — specifically in `FocusManager.SessionHelper` (`ADR-0009 D3`) — so selective suppression and local capture keep working even when the main Tauri UI window is closed (`K1 Q4`/`Q6`).
   - Trigger initial user consent (`UserNotificationListener.Current.RequestAccessAsync()`) on a UI thread in the interactive user session (from the Tauri UI or an interactive prompt flow), and provide a Settings deep-link (`ms-settings:privacy-notifications`) when status is `Denied`.

2. **Package Identity Strategy (`T079` Website Installer vs. `T080` Microsoft Store; both channels are targeted, `F4`):** Report unsupported notification functionality on older systems only where necessary; the packaging and the minimum versions are chosen after evidence. Decision Q1 sets the minimum supported Windows to Windows 10 22H2 (build 19045), which is above the build `19041` that package identity needs.
   - **Microsoft Store (`T080`):** Declare `<uap3:Capability Name="userNotificationListener" />` directly in the MSIX `Package.appxmanifest`.
   - **Website Installer (`T079`):** `CNT-003` on Windows requires either:
     - *Signed Sparse Package (the website route, since both channels are targeted):* Register an external-location sparse package (`<uap10:AllowExternalContent>true</uap10:AllowExternalContent>`) covering the user-session UI and `FocusManager.SessionHelper` binaries, signed with a trusted code-signing certificate matching `Identity/@Publisher`, and gating `CNT-003` on **Windows 10, version 2004 (build `19041`) or later**, which the Q1 minimum already satisfies.
     - *Honest reporting:* Where package identity or the OS version is missing, report `CNT-003` as unsupported (`MissingPackageIdentity` or `UnsupportedOsVersion`, item 6) rather than claiming suppression. The earlier proposal to leave the website channel unsupported is superseded by `F4`.

3. **Honest Selective Suppression — No Global DND Substitution:**
   - Use `UserNotificationListener.RemoveNotification(id)` selectively for notifications matched to blocked applications.
   - **Do not** enable global Focus Assist / Do Not Disturb (`FocusSessionManager`) or mutate `HKCU\Software\Microsoft\Windows\CurrentVersion\Notifications\Settings` as substitutes.
   - Aim to prevent visible notifications while retaining their content in the offline inbox (`F1`). A brief appearance on Windows is acceptable if unavoidable. Verify sound and banner behavior and disclose the limits honestly in the specification and UI (`CNT-003`): Windows removes notifications reactively after creation, so a brief toast banner flash or sound may occur before dismissal completes. No automatic global Do Not Disturb.

4. **App-to-Rule Matching & `NTF-001` Exclusion:**
   - Unconditionally ignore notifications originating from FocusManager's own AUMID / package identity so `NTF-001` / `NTF-002` blocking notifications (`T014`, `T068`) are never hidden or routed into the **Blocked notifications** tab.
   - Match third-party notifications against active `RuleEvaluator` app rules (`APP-002`) by resolving:
     1. Packaged app `AppInfo.Package.InstalledPath` / `PackageFamilyName` → installed `.exe` paths, and
     2. Explicit Win32 `AppInfo.AppUserModelId` → `.exe` path via local Start Menu `.lnk` (`PKEY_AppUserModel_ID`) and running-process AUMID lookup.
   - Leave notifications whose `AppInfo`/`AppUserModelId` is null or unresolvable visible (`F2`), including in allowlist mode, rather than silently hiding OS/system notifications.

5. **Local-Only Offline Capture & Safe Non-Bypassing Display (`L5`):**
   - `FocusManager.SessionHelper` forwards captured metadata (`AppDisplayName`, `AppUserModelId`, `ResolvedAppPath`, `Title`, `BodyText`, `CreationTime`) over the authenticated per-session helper pipe (`ADR-0009 D3`) to `FocusManager.Agent`, which persists records **only** in the user's local SQLite partition (`ADR-0009 D6`).
   - Retention (`F3`): the default is seven days; the alternatives are session end, one day or 30 days, with automatic expiry, individual deletion and clear-all. Sensitive content is hidden by default and OS redaction is respected. Content stays local, and active rules apply to any link or app open.
   - Notification content **must never** be uploaded to Firebase sync (`T021`) or included in telemetry/crash reports (`T072`–`T077`).
   - The Desktop **Blocked notifications** tab (`T067`) renders entries strictly as **read-only plain text** without clickable hyperlinks, Windows toast activation invocation, or app-launch buttons, ensuring viewing cannot bypass `APP-001` or `SITE-*`/`CNT-*` rules (`L5`).

6. **Truthful Capability Reporting:**
   - Expose explicit `CNT-003` capability states to the UI (`Allowed`, `Denied`, `Unspecified`, `MissingPackageIdentity`, `HelperUnavailable`, `UnsupportedOsVersion`) so the user always sees why suppression is active, awaiting consent, or unavailable.

## Alternatives

| Alternative | Reason Not Chosen |
| --- | --- |
| Call `UserNotificationListener` from `FocusManager.Agent` (Session 0 `LocalSystem` service) | Impossible: `UserNotificationListener` requires an interactive user session, package identity, and UI-thread `RequestAccessAsync()` consent. |
| Enable Windows Focus Assist / Do Not Disturb (`FocusSessionManager` / `ms-settings:quiethours`) during sessions | Global rather than selective per blocked app (`CNT-003` violation); suppresses allowed/FocusManager notifications; `TryStartFocusSession` is a Microsoft Limited Access Feature. |
| Toggle `HKCU\...\Notifications\Settings\<AppID>` (`Enabled` / `ShowInActionCenter`) in registry | Undocumented internal Windows settings key; prevents `UserNotificationListener` from receiving/capturing notification content for `L5`; breaks multi-session isolation (`G-ISO-1`) and risks sticky settings corruption on crash. |
| Keep `UserNotificationListener` solely inside the Tauri UI process without `FocusManager.SessionHelper` | Stops `CNT-003` suppression/capture whenever the user closes the Tauri UI window, conflicting with `K1 Q4` / `K1 Q6` background enforcement expectations while a session is active. |

## Consequences

### Easier
- `T067` has a clear, policy-compliant Windows architecture that aligns with `ADR-0009` (`D1`, `D3`, `D6`), `L5` offline/no-bypass rules, and `NTF-001` separation (`T068`).
- Packaging, minimum-OS (`WIN-009` / `K1 Q14`), and unknown-sender policy trade-offs are surfaced explicitly before implementation rather than discovered mid-sprint.

### Harder
- Unpackaged website builds (`T079`) cannot use `UserNotificationListener` without a trusted-signed Sparse Package and Windows 10 2004 (build `19041+`).
- Even with package identity and user consent, Windows does not guarantee zero-flash toast suppression, and legacy Win32 apps with empty/transient AUMIDs may not resolve deterministically to `.exe` paths.
- Live runtime verification of sparse-package multi-binary identity sharing (Tauri UI + `FocusManager.SessionHelper`), Win32 AUMID resolution, sound and banner dismissal latency remains **`not verified`**. The `T117` prototype evidence is open; it is not a gate on this ADR, and the checks must be run in a bounded Windows prototype before `T067` claims the behavior.
