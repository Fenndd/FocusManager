# ADR-0009: Windows Service and User-Session Boundary

> **Owner update, 2026-12-14 (T121).** OA supersedes the older D8.1 start exemption and the original owner questionnaire. Use immediate enforcement at activation and recovery, administrator repair and file access, separate cleanup service and strict stop refusal. Limit A3 to the local device and demonstrate local session isolation. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16), with the R1 condition: a no-service approach is used if [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) shows it closes the tray and Task Manager exits). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-11-17 (revised 2026-11-18 after independent review; D6 and D10 clarified by T056 on 2026-11-18 and 2026-11-19; reconciled with owner decisions K1 and L1–L6 by T058 on 2026-12-11)
- Extends: ADR-0007 (desktop architecture)
- Amends (on acceptance, subject to the R1 condition): ADR-0007, "UI–Agent Communication": the line "access limited to the current user"
  is replaced by D4 and D5 (interactive local users, each limited to their own data by service-side
  authorization). It also refines the Components table entry "Windows service (administrator/root
  privileges)" to LocalSystem plus a per-session helper (D1, D2). WIN-002 ("accessible only to the current
  user, administrators, and SYSTEM") changes accordingly (Q8). ADR-0007 is not edited by this record.
- Acceptance: accepted by the owner on 2026-12-16 ([decisions R1](../../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary)),
  with one condition: this service design is implemented only if [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md)
  shows that closing FocusManager through its tray menu and ending it through Task Manager cannot be closed without a
  Windows service. See [Owner decisions in force](#owner-decisions-in-force-r1-oa-q). The service implementation
  tasks (T048 and its dependents T049–T052 and T016) do not start until T157 has reported and its result has been
  presented to the owner. Acceptance does not mean the design was built or verified: the assumptions A1–A34 and the
  checks V1–V17 and M1–M19 are verified by the implementing tasks on the isolated VM.
- Historical record of the proposal revisions (the status was then Proposed; the points below are kept as history and
  are superseded by the Acceptance line above and by [Owner decisions in force](#owner-decisions-in-force-r1-oa-q)):
  - Post-review clarification ([T056 result](../../../tasks/T056-clarify-proposed-service-design-after-review.md#result),
    2026-11-18 and 2026-11-19): D6 defines how the service-owned data tree is created and opened safely
    (rules R1–R8 and R2g, adversarial checks DT1–DT14 with the sub-rows DT1b, DT3b, DT8b, DT11b and DT13b, check V13);
    D10 states how the retained console tray is kept out of session 0, and which test seams that needs (checks V14,
    V15, M15, M16); Q17–Q18 and assumptions A21–A30 were added. An independent read-only review of 2026-11-19
    (verdict accept-with-fixes) was applied on 2026-11-19: its findings and what was done with each are listed in
    the T056 Result. Nothing was built, run or tested by those revisions. See
    [Source status for D6](#source-status-for-d6).
  - Owner answers of 2026-11-18 (decisions K1 and L1–L6 in [docs/spec/decisions.md](../../spec/decisions.md))
    govern the target product behavior. [T058](../../../tasks/T058-reconcile-service-design-with-owner-decisions.md)
    reconciled this proposal with K1 and L1–L6 on 2026-12-11 while preserving all T056 technical clarifications
    (D6 rules R1–R8/R2g, DT1–DT14, D10, Q17–Q18, A21–A30). The design gates `Q17`, `Q18`, `G-ISO-1` and `G-STOP-1`
    named then were closed by the owner answers OA of 2026-12-14 and R1 of 2026-12-16 (see
    [Open Questions for the Owner](#open-questions-for-the-owner)).

## Context

WIN-010 and decision I5 move the Windows agent into a Windows service so that an ordinary user cannot
simply terminate it. ADR-0007 gives screens, tray and notifications to a Tauri UI in the user's session.
Today the agent is an elevated console process that `Start-FocusManager.cmd` starts in the user's own
session (`Start-FocusManager.ps1:98-100`). The code assumes that the agent's session, user account,
`HKEY_CURRENT_USER` and desktop are the user's. Under the service control manager (SCM) these assumptions
fail without an error:

- All services run in session 0. Since Windows Vista, services cannot interact with the user directly, and a
  LocalSystem service must not create windows on the interactive desktop ([Interactive Services]).
- For LocalSystem, `HKEY_CURRENT_USER` is associated with the default user, not the logged-on user
  ([LocalSystem account]), and the mapping is cached for the whole process ([RegOpenCurrentUser]).
- A program running in the context of a service has session ID 0 ([WTSQueryUserToken]).

Constraints: a refactoring preserves behavior unless the specification changes first (AGENTS.md); blocking
does not depend on a running UI, and the UI talks to the agent only through `contracts/` (architecture
rules 4 and 5); SQLite storage receives its path from the Windows agent (T002); session orchestration moves
to shared code before the host changes (T003); preventing service termination at the strict level belongs
to M7 (planned by T034).

### Session-0 hazards in the current source

Line numbers refer to the working tree checked on 2026-11-18 (H2, H4, H6 and H10 were re-checked against the
files in the review round). Uncommitted T001/T002 changes to `Program.cs` may move its lines.

| Short name | Path |
| --- | --- |
| `AppEnforcer.cs`, `FolderEnforcer.cs` | `src/Windows/FocusManager.Agent/Enforcement/` |
| `AgentHostedService.cs`, `IpcPipeFactory.cs`, `SessionSnapshotService.cs` | `src/Windows/FocusManager.Agent/Services/` |
| `TrayHost.cs` | `src/Windows/FocusManager.Agent/Tray/` |
| `TrayNotifier.cs` | `src/Windows/FocusManager.Agent/Notifications/` |
| `Program.cs`, `FocusManager.Agent.csproj`, `app.manifest` | `src/Windows/FocusManager.Agent/` |
| `ExplorerInterop.cs`, `ChromePolicyRegistry.cs`, `WmiProcessWatcher.cs` | `src/Windows/FocusManager.Platform.Windows/` |
| `Messages.cs`, `IpcProtocol.cs` | `src/Windows/FocusManager.Contracts/` |
| `AgentClient.cs` | `src/Windows/FocusManager.App/Services/` |
| `Start-FocusManager.ps1`, `Start-FocusManager.AgentElevated.ps1` | `scripts/windows/` |

| # | Hazard | Source | Effect when the agent is a LocalSystem service |
| --- | --- | --- | --- |
| H1 | Application blocking compares a process's session with the agent's own session | `AppEnforcer.cs:12` caches `Process.GetCurrentProcess().SessionId`; `:101-104` ignore every process from another session; `:96-99` also ignore a process whose session cannot be read | The agent's session is 0, so every user process belongs to "another session": application blocking stops without an error. |
| H2 | Explorer interaction uses shell COM, window handles and ShellExecute | `ExplorerInterop.cs:149-167` and `:291-309` create `Shell.Application` and enumerate `Windows()`; window handles at `:193`, `:362`; 1-second poll at `:26`; `OpenExplorerWindow` at `:396-407` starts `explorer.exe` through ShellExecute and is the fallback at `:69-75`; `FolderEnforcer.cs:81-140` depends on these operations | Explorer windows belong to the user's session and desktop. From session 0 the shell window list is expected to be empty or unavailable (assumption A1), so folder blocking stops. The fallback would start `explorer.exe` as LocalSystem in session 0 (assumption A2). |
| H3 | The agent owns the tray and notifications | `TrayHost.cs:34-41` (STA UI thread), `:148-154` (`NotifyIcon`), `:166` (`Application.Run`), Exit item `:141-142`; lifecycle coupling in `AgentHostedService.cs:27,56,67-68,76,90,110,249,393`; tray Exit stops the agent at `:397-400`; `TrayNotifier.cs:9-28` requires `TrayHost`; `Program.cs:34` registers `SilentNotifier`; `FocusManager.Agent.csproj:4` sets `UseWindowsForms` | Nothing in session 0 is visible to users, and a LocalSystem window on an interactive desktop is an attack surface ([Interactive Services]). The tray, its Exit command and notification display must leave the agent. Until T016 removes the code, D10 keeps the retained console tray out of session 0. |
| H4 | IPC access is derived from the agent's own identity | `IpcPipeFactory.cs:13-20` grants the process's own user SID; `:21-28` grant `FullControl` to Administrators and SYSTEM; `:30-40` set neither first-instance nor remote-client rejection (the options are `PipeOptions.Asynchronous` only, `:35`); one listening instance at a time in `AgentHostedService.cs:127-156`; unbounded `ReadLineAsync` at `:166`; exception text returned at `:186`; no authorization in `:193-234`; the client does not verify the server (`AgentClient.cs:68-72`) | As LocalSystem the granted SID becomes S-1-5-18, so interactive users cannot connect. A non-elevated administrator is refused too, because the filtered token has its administrative SIDs removed ([How UAC works]). `FullControl` includes `FILE_CREATE_PIPE_INSTANCE`. A stalled or oversized request can block or exhaust a privileged process. |
| H5 | Browser policies are written to `HKEY_CURRENT_USER` | `ChromePolicyRegistry.cs:31`, `:71` (`Registry.CurrentUser`) | Policies land in the LocalSystem/default-user hive instead of the user's hive, so site blocking (WIN-005) stops without an error. |
| H6 | Storage is planned at a per-user profile path | T002 (status `review`) restores `%LOCALAPPDATA%\FocusManager\focusmanager.db` (`tasks/T002-restore-sqlite-storage.md:31`; WIN-006 note in `docs/spec/platforms/windows.md:55-56`); the uncommitted `Program.cs:22-31` resolves it from `Environment.SpecialFolder.LocalApplicationData` (`:26`) | Resolved as LocalSystem, the path points to the service's own profile. A user's folder can be resolved only with that user's token and a mounted hive ([SHGetKnownFolderPath]). File operations by LocalSystem in a user-writable directory can be redirected by user-created links (assumption A16), and the user can edit the data, which conflicts with PROT-004 later. |
| H7 | Privilege is attributed to the manifest | `app.manifest:7` (`requireAdministrator`); WIN-001 in `docs/spec/platforms/windows.md:18-22`; WMI trace query at `WmiProcessWatcher.cs:25` | The SCM does not use the manifest; privileges come from the service account. A helper started by the service must use `asInvoker`. |
| H8 | FocusManager's own user-session processes can be blocked | Exemption by file name only: `AppEnforcer.cs:17-37` (names at `:35-36`, check at `:114`); the snapshot is taken when the agent starts (`AgentHostedService.cs:75-81`, `:259`) | After a reboot the snapshot is taken before logon. The helper, the Tauri UI and its WebView2 processes start later and have new names, so in allowlist mode they would be terminated. A name-only exemption also lets any executable renamed to `focusmanager.app.exe` avoid blocking (existing behavior). |
| H9 | Monitoring fails open without retry | `AgentHostedService.cs:271-281` and `:283-293` continue "without app-launch blocking" or "without folder blocking"; an unresolved path becomes a bare name (`WmiProcessWatcher.cs:84-95`) and is then ignored (`AppEnforcer.cs:119-127`) | At boot the WMI service may not be ready when the agent starts; enforcement would then be missing for the whole session with only a log entry. |
| H10 | Diagnostics are not configured for a service | `FocusManager.Agent.csproj:10` references the console logger package; `Program.cs` configures no other sink | A service has no console. The .NET Windows service guidance logs to the Event Log, whose default minimum severity is Warning and whose source and level are configurable ([.NET Windows service], re-read 2026-11-18). Information-level diagnostics, such as the monitor and helper state changes proposed here, are lost unless S5 configures the level or another sink. Choosing a file or other durable sink is not part of this proposal. |
| H11 | Development scripts assume an elevated console process | `Start-FocusManager.AgentElevated.ps1:12-17` (`Stop-Process -Force` at `:15`), `:20`; `Start-FocusManager.ps1:82-83` (binary inside the repository), `:98-100` (`-Verb RunAs`) | Killing a service process is a crash for the SCM. A LocalSystem service whose binary sits in a user-writable directory lets that user's processes run code as LocalSystem. A binary path with spaces must be quoted ([CreateService]), and the repository path contains spaces. |
| H12 | The protocol has no version, no error codes and no agent-to-UI channel | `Messages.cs:32-54`; one request per connection in `AgentHostedService.cs:158-191` | The UI and the service can be different versions during an update. Tray state (`AgentHostedService.cs:249`) and notifications (T014) need events from the agent. |
| H13 | The snapshot is recaptured on every start | `SessionSnapshotService.cs:14-24` (process IDs only); `AgentHostedService.cs:75-81` | After a service crash or restart, processes started while the agent was down join the new snapshot and stay allowed. Owner decision `K1 Q5` forbids recovery from capturing a blanket exemption snapshot; active rules must apply immediately to already-running forbidden processes (D8.1). |

## K1 and L1–L6 Answer-to-Design and Check Map

Owner decisions [K1](../../spec/decisions.md#k1-windows-service-and-session-behavior) and
[L1–L6](../../spec/decisions.md#l1-profiles-default-exceptions-and-protection) (2026-11-18)
settle product behavior for `Q1–Q16` and related profile/protection defaults. This map traces each answer to the
reconciled design section, verification checks, owning tasks, and any residual open gate.

| Owner Decision | Confirmed Product Behavior | Reconciled Design | Verification Checks | Owning Tasks & Residual Gate |
| --- | --- | --- | --- | --- |
| `K1 Q1` (+ follow-up) | One Windows service serves all protection levels. Installing or running the service alone does not activate blocking. | D1, D2, D8 | M1, M17 | T052, T079. No residual product question. |
| `K1 Q2` | Each Windows user has their own data, profiles/settings, and sessions; no shared cross-user administration. | D1, D4, D5, D6 | V2, V10, M4 | T050, T051, T052. Amends ADR-0007 / WIN-002 upon ADR acceptance. |
| `K1 Q3` | Account switching is an accepted protection boundary; optional user-enabled switch restriction is separate and must respect session isolation. | D5, D8 | M4 | T059 / PROT-012 (separate research/design). |
| `K1 Q4` | Closing/hiding the UI leaves enforcement running; ending a session follows its protection-level check; stopping the service is a separate lifecycle action enforcing allowed-exit conditions first. | D1, D4, D8.2, D10 | V8, M13, M16, M18 | T016, T052, T034. `G-STOP-1` resolved by OA A5: a normal machine-wide stop is refused while any strict session is active. |
| `K1 Q5` | On service start or recovery, active rules apply immediately to already-running forbidden applications as well as new launches (no blanket recovery snapshot exemption). Preserve system/essential exceptions and verified identity; never terminate another user's process speculatively when owner identity is unavailable. | D5, D7, D8.1 | V4, V12, V16, M7, M9 | T048, T052. Resolved by OA A6: the same immediate enforcement applies at every start and at recovery (no `SM-003` start exemption); the `Q17` tension is resolved by OA A1/A1.1. |
| `K1 Q6` | Enabled blocking notifications (`NTF-001`, `NTF-002`) must be delivered even when the main Tauri UI window is closed. | D1, D3, D9, D10 | V7 (protocol), T014/T068 checks | T014 (UI channel & setting) + T068 (closed-UI delivery via session helper without duplicate delivery when UI is open). |
| `K1 Q7`, `L1` (`PRF-007`) | UI starts at OS login by default (disableable in settings). Separately, auto-starting a new blocking session on app launch is configurable and disabled by default (uses last-used profile selection by default or explicit user selection; no seeded profiles). Active-session recovery (`Q5`) is distinct. Never force-reopen a deliberately closed UI. | D1, D8 | T017/T079 checks | T017, T079. |
| `K1 Q8` | No application/API panel to view, change, or terminate another Windows user's data or session, including for administrators (does not promise resistance to OS-level admin powers). | D4, D5, D6 | V2, M4 | T051, T052. `Q18` resolved by OA A2: LocalSystem and Administrators keep file access to `%ProgramData%\FocusManager` for maintenance. |
| `K1 Q9`, `Q16(a)` | Show truthful per-category enforcement state (`applications`, `folders`, `sites`: `active`, `inactive`, `unavailable`, `helperUnavailable`) plus whether the caller's session is enforced; distinguish unavailable agent, incompatible protocol version (`UnsupportedProtocolVersion`), and authorization failure (`Unauthorized`). Internal codes need not be UI labels. | D5, D9 | V2, V3, V9 | T047 (schema unblocked), T051, T017. |
| `K1 Q10` | Helper termination is a technical degraded state: relaunch with backoff and report `helperUnavailable`. No punitive or intent-based reaction. | D3, D8 | M8 | T049, T052. |
| `K1 Q11` | Preserve and migrate real user data across updates. Current development databases are test data and may be recreated/deleted if migration effort is disproportionate (exception does not cover future real user data). | D6 | T050, T079 checks | T050 (dev exception / schema migration), T079 (in-place upgrade). |
| `K1 Q12` | Exempt FocusManager's own verified installed components by verified full install path (and signature/ACL when installed), never by bare filename alone. | D7 | V4, V16, M7 | T048, T079. |
| `K1 Q13` | Permitted uninstall offers an explicit choice to retain settings vs full removal (no implicit default selected). Applied restrictions/policies are cleaned up in both paths. | D8.2 | M12 | T052 (dev script), T079 (installer). Residual UI detail: unselected vs pre-selected choice (`T079`). |
| `K1 Q14` | Higher Windows minimum for Store/service package is acceptable in principle; keep `WIN-009` at Windows 10 1809 until packaging/install/update/uninstall evidence selects a change. Superseded in part by decision Q1 of 2026-12-16: the minimum supported Windows is Windows 10 22H2 (build 19045) and Windows 11. | Consequences | T080 packaging checks | T080 (Store verification; the packaging choice stays open). |
| `K1 Q15` | Restrictions/policies must affect only the associated Windows OS session, not other sessions or users. Machine-wide `HKLM` policies that affect other sessions are excluded (supersedes that part of I5). | D5, D7.1 | V5, M2, M4, M19 | T048, T052, T034. `G-ISO-1` resolved by R1: option A (per-user browser policies; when the same account is open in two sessions, FocusManager detects it and warns honestly). |
| `K1 Q16(b)` (+ follow-up) | Controlled stop (after allowed-exit checks) removes all ongoing FocusManager restrictions; crash or forced termination also removes ongoing restrictions via an independent mechanism. Active-session recovery reapplies rules (`Q5`). Terminated apps are not resurrected; zero-delay cleanup is not guaranteed. | D7, D8.2 | V17, M9, M18 | T050 (ledger), T052 (controlled stop + independent cleanup). `G-STOP-1` resolved by OA A4/A5; `A31`/`A32` still need bounded proof (V17, M18). |
| `L1` / `L6` | No seeded profiles; combined active-profile rules (`PRF-005`); removable **Default Exceptions** (Windows: Clock and Calculator only; File Explorer is a fixed, non-removable default exception under decision Q4 of 2026-12-16, which supersedes the L6 entry) separate from non-removable **Protected System Components** (`APP-005`/`APP-007`); emergency exit removes all session restrictions including `PROT-012`. | D7, D8.1 | V4, V16 | T012, T048, T052, T034. |
| `L2` / `L5` | All local enforcement and blocked-notifications viewing work offline without cloud requests; no cross-device live session control (`SYNC-004` removed). | D1, D6 | V10 | T050, T067, T068. |
| `Q17`, `Q18` (T056) | Resolved by OA A1/A1.1 and A2 (2026-12-14): after a D6 R2 refusal show an error and offer an explicit administrator-assisted repair that preserves displaced data (see Owner decisions in force); LocalSystem and Administrators keep file ACL access to `%ProgramData%\FocusManager` for maintenance. | D6 | V13 (DT1–DT14) | T050, T052. |

## Owner decisions in force (R1, OA, Q)

The owner accepted this ADR on 2026-12-16 ([decisions R1](../../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary)).
The decisions below govern. Where later text in this ADR conflicts with them, the decisions win and the conflicting
text is historical. The design in D1–D10 is the service design that applies if the service route is confirmed
(first item).

1. **R1 condition (service only if needed).** The weaknesses the owner confirms as real are (a) closing
   FocusManager through its tray menu and (b) ending it through Task Manager during a session. The other hazards
   listed here (H1–H13, for example the restart snapshot, recognition by file name or an editable database) are not
   treated as serious by the owner; they stay in this ADR only as the engineering list of what must be handled if
   the service route is used. If both confirmed weaknesses can be closed without a Windows service, that
   approach is used; if a service is the only way, this design is implemented as proposed.
   [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) determines this with
   evidence from the isolated VM, before the service implementation tasks (T048 and its dependents) start, and its
   result is presented to the owner. This amends WIN-010: a Windows service is required only if T157 shows that
   the confirmed weaknesses cannot be closed without one.
2. **Owner answers OA of 2026-12-14** ([decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14)):
   - A1/A1.1 (resolves `Q17`): refuse unsafe storage, show an error and offer an explicit administrator-assisted
     repair that preserves displaced data where possible. Valid in-memory restrictions continue during a temporary
     outage and changes that cannot be persisted are rejected. After a restart without recoverable rules the
     service reports unavailable and offers repair. Confirmed loss releases blocking (B7).
   - A2 (resolves `Q18`): LocalSystem and Windows administrators keep file access for maintenance. There is no
     cross-user administration in FocusManager, and ordinary users stay isolated.
   - A3: enforcement stays local to the installed, active device; nothing handles consequences on another device.
     This does not permit affecting another local user. Separate simultaneous local sessions under one Windows
     identity remain a technical isolation constraint under `K1 Q15` (see item 4).
   - A4 (resolves part of `G-STOP-1`): a separate lightweight cleanup service handles crashes and forced
     termination, restores prior policies and avoids races with recovery or other users. It is verified
     independently in isolated Windows (V17, M18, A31, A32).
   - A5 (resolves the rest of `G-STOP-1`): a normal machine-wide service stop is rejected while any strict session
     is active, including an administrator's request. Once no strict session is active, a normal authorized stop
     and cleanup apply. Administrative OS powers stay outside the guarantee ([ADR-0013](0013-windows-strict-circumvention-limits.md)).
   - A6 and D2: no start exemption and no snapshot. Forbidden Windows applications are closed immediately and
     further access is blocked at every session start and at every recovery (D8.1). Essential exceptions are kept.
     Uncertain process ownership is retried within a bound, reported `unavailable` and never guessed.
   - A7: the service is protected from ordinary users and the website uninstaller checks active protection.
     Task Manager or individual-settings restrictions are opt-in and need proven isolation. No machine-wide
     restrictive policies. Account switching stays a separate optional study (T059). Real capabilities are
     disclosed at the initial strict setup and after material changes (details in ADR-0013).
3. **Q4 default exceptions.** File Explorer is a fixed Windows default exception that cannot be removed or disabled in
   the application; only Clock and Calculator are removable Windows defaults. Folder rules still apply in Explorer.
   This supersedes the L6 entry that listed File Explorer as removable (D7, `APP-007`).
4. **`G-ISO-1`: option A.** Browser policies are written per Windows user. When the same account is open in two
   simultaneous sessions, FocusManager detects it and warns honestly (D7.1, M19). Option C (per-session proxy or
   WFP) is not pursued; it would need a new ADR and a new owner decision.
5. **N1 and OA A4 (prior policies).** Before temporarily replacing a pre-existing user or administrator browser
   policy, the original is saved and it is restored when the restriction ends (D7). Restoring a saved policy
   replaces "delete" wherever this ADR says that ledger-tracked policy values are cleared.
6. **Minimum Windows (decision Q1 of 2026-12-16).** Windows 10 22H2 (build 19045) and Windows 11. This is above the
   Windows 10 2004 requirement for an MSIX package with a service; the packaging choice stays with T080.
7. **Linux** is not decided here (J1 hold).

> ❓ Question: R1 does not say which parts of D1–D10 (for example the session helper D3, IPC authorization D4/D5,
> service-owned storage D6) still apply if T157 shows that both confirmed weaknesses can be closed without a service.
> T157 reports, and the owner decides after its result; this ADR does not.

## Decision

Accepted under the R1 condition above. D1–D10 (including D7.1, D8.1, D8.2) below, together with the identifiers H1–H13, Q1–Q18,
design gates G-ISO-1 and G-STOP-1 (both resolved, see above), assumptions A1–A34, and the checks V1–V17 and M1–M19, are stable references
for tasks. They describe the service design that applies unless T157 shows that no service is needed.

### D1. Components and responsibilities

| Component | Identity and placement | Responsibilities | Excluded |
| --- | --- | --- | --- |
| Agent service (`FocusManager.Agent`) | One Windows service for all protection levels (`K1 Q1`), LocalSystem, session 0, automatic start; running alone does not activate blocking | Process-start monitoring, active-rule recovery sweep (D8.1), and termination; rule evaluation and session state through the shared controller from T003, one instance per OS-user partition (D5) with per-session runtime tracking; storage (D6); browser-policy application, incarnation-tagged ledger, controlled-stop cleanup and reconciliation (D7, D8.2); session tracking, helper supervision and notification suppression/dispatch (D3, D8, `K1 Q6`); IPC server, caller identity and authorization (D4, D5); service logging (D2) | Windows, tray icons and message boxes; shell COM and ShellExecute; `Registry.CurrentUser` and `%LOCALAPPDATA%`; opening files in user profiles as LocalSystem; connecting as a client to an endpoint created in a user session; machine-wide `HKLM` policies that affect other sessions (`K1 Q15`) |
| Session helper (`FocusManager.SessionHelper`, new) | One per enforced interactive session, running with that session user's token, `asInvoker`, no visible window, started by the service | Monitoring Explorer windows and applying corrective navigation (`ExplorerInterop`); reporting folder events; executing navigation commands; delivering closed-UI blocking notifications (`K1 Q6`, T068) when no Tauri UI client is connected for that session; exiting when its service connection closes | Rules, storage, repeat-suppression and decisions; tray; duplicate notifications when the Tauri UI is open |
| Independent cleanup watchdog (`FocusManager.CleanupWatchdog` or equivalent companion, selected by OA A4, D8.2) | Minimal LocalSystem companion separate from `FocusManager.Agent` (selected by the owner, unverified until V17 and M18 pass; see D8.2) | Detecting unexpected `FocusManager.Agent` crash or forced termination (`K1 Q16` follow-up) and clearing stale ledger-tracked restrictions for the crashed incarnation without racing a recovered service or another session | Enforcement, UI, IPC serving, resurrecting terminated apps, modifying active newer incarnations |
| Desktop UI (Tauri, T017) | User process at medium integrity; starts at OS login by default with a setting to disable it (`K1 Q7`), separate from the default-off toggle to auto-start a new blocking session (`K1 Q7`, `L1` `PRF-007`) | Screens, tray, notifications when open (T014), later sign-in; IPC only from the Rust core and only after verifying the server (D4); closing/hiding the UI leaves enforcement running (`K1 Q4`) and the UI is never forced to reopen (`K1 Q7`) | Being required for enforcement; IPC from WebView JavaScript; cross-user administration (`K1 Q2/Q8`) |

### D2. Service account and installation constraints

- One service for all protection levels (`K1 Q1`): the service is installed and runs regardless of protection
  level, but installing or running the service alone does not activate blocking.
- Account: LocalSystem. `WTSQueryUserToken`, which D3 needs, requires LocalSystem with `SE_TCB_NAME`
  ([WTSQueryUserToken]). The agent also terminates processes of any user, writes per-user hives (machine-wide
  `HKLM` policies that affect other sessions are **excluded** by `K1 Q15`; the earlier remark "and later `HKLM`"
  is historical), and uses the WMI process trace (WIN-001; assumption A8). LocalSystem has `SE_TCB_NAME`,
  `SE_DEBUG_NAME` and `SE_IMPERSONATE_NAME` enabled ([LocalSystem account]).
- Reduced privileges: after measuring actual use, declare the required privileges so that the SCM removes all
  others from the process token ([SERVICE_REQUIRED_PRIVILEGES_INFO]). T052 (S5) records the final list and the
  evidence for each entry. Inputs to that list, none of them final:
  - `SE_TCB_NAME` for `WTSQueryUserToken` ([WTSQueryUserToken]);
  - `SE_INCREASE_QUOTA_NAME`, and possibly `SE_ASSIGNPRIMARYTOKEN_NAME`, for `CreateProcessAsUser`. The
    documentation says the caller "must have" the first and "may require" the second "if the token is not
    assignable" ([CreateProcessAsUser], re-read 2026-11-18);
  - `SE_IMPERSONATE_NAME` for the impersonation proposed in D5 (identification level may need less; to be
    measured) and in D7 (writing the owner's hive);
  - rights to open and terminate processes of other users and of elevated processes (`PROCESS_TERMINATE` is
    subject to the target's DACL; whether `SE_DEBUG_NAME` is needed is to be measured);
  - whatever the WMI process trace and hive access need (assumption A8).
  Check M14 starts the helper and exercises every service function with the reduced set; a privilege is
  removed from the list only when M14 passes without it.
- Start type: automatic, not delayed. A delayed service has no specific time guarantee
  ([SERVICE_DELAYED_AUTO_START_INFO]), which would widen the unprotected window after boot. The service depends
  on the WMI service (assumption A8).
- Image: installed in a directory only administrators can write, registered with a quoted image path
  ([CreateService]), never registered from the repository build output (H11).
- Recovery: SCM restart actions plus `fFailureActionsOnNonCrashFailures`, so that a stop with a non-zero exit code
  also counts as a failure ([SERVICE_FAILURE_ACTIONS_FLAG]). A fatal error ends the process with a non-zero exit
  code, because a clean host stop does not trigger recovery ([.NET Windows service]). T016 sets the delays.
- Hosting: `Microsoft.Extensions.Hosting.WindowsServices` with `AddWindowsService` ([.NET Windows service]).
  Logging: the Event Log provider with a configured source name and level. Its default minimum severity is
  Warning, so Information-level diagnostics need explicit configuration (H10). Session-change notifications come through `ServiceBase.OnSessionChange` on a lifetime
  derived from `WindowsServiceLifetime`, which is a public, non-sealed `ServiceBase` subclass
  ([WindowsServiceLifetime]). The exact wiring is assumption A10.
- Standard users cannot manage services by default ([.NET Windows service]). Administrators can still stop the
  service; preventing that is M7 work.

### D3. Session helper placement and lifecycle

- Placement: a separate C# executable that the service starts with `CreateProcessAsUser`. This is Microsoft's
  documented pattern for a service that needs work done in the interactive user's context
  ([Interactive Services]). `ExplorerInterop` stays in `FocusManager.Platform.Windows`; only the helper creates it.
- When: in every interactive session whose owner (D5) has an active FocusManager session. The helper process
  exits when that FocusManager session ends, when the owner logs off, or when the service stops; the service
  ends it by closing the helper pipe (ordering constraint 6). It is launched again at the next FocusManager
  session start or logon. This mirrors the current start and stop of `ExplorerMonitor`
  (`AgentHostedService.cs:283-286`, `:307-308`). "Stopping the helper's monitoring" therefore means that
  the helper exits; the helper has no idle mode.
- Launch: `WTSQueryUserToken` for the session; the user's environment block; `CreateProcessAsUser` with the full,
  quoted application path inside the install directory, desktop `winsta0\default`, and no handle inheritance,
  because handles cannot be inherited across sessions ([CreateProcessAsUser]). Token handles are closed
  promptly ([WTSQueryUserToken]). Window station and desktop: the `CreateProcessAsUser` documentation says
  that "the DACLs for the window station and desktop must grant access to the user or the logon session
  represented by the *hToken* parameter" and that the caller must change the DACLs of the default interactive
  window station and desktop before calling ([CreateProcessAsUser], re-read 2026-11-18). This proposal expects
  that requirement to be met already, because the token belongs to the logged-on interactive session whose
  `winsta0\default` grants that session's logon SID, so the service needs no DACL change (assumption A4,
  not verified; A3 for the token type). If the S5 test shows otherwise, S5 stops and reports instead of
  editing a window-station or desktop DACL from LocalSystem, because widening those DACLs would be a
  new security decision for the owner.
- Channel: a per-session pipe `\\.\pipe\FocusManager.Agent.Helper.<sessionId>` that the service creates before
  launching the helper. Its DACL allows only LocalSystem and the logon SID of that session's token, which keeps
  other sessions out ([Named pipe security]). Remote clients are rejected and the first-instance flag is set.
  The service accepts one helper connection per session and checks two things: the client's session, and
  that the client process ID matches the launched process, together with a per-launch generation value. These
  checks reject stale or accidental clients but are not a secret: a process running as the same user can read or
  end the helper.
- Role: a thin sensor and actuator. The helper reports `FolderOpened(path, windowToken)`. The existing
  `FolderEnforcer` stays in the service and calls a session-routed `IExplorerNavigator`. The navigator's
  operations run in the helper: read the current folder, go back, close, navigate a window, open a folder.
  Window tokens are opaque to the service. Under `K1 Q6` and `T068`, the helper also serves as the user-session
  closed-UI notification actuator (`ShowBlockedNotification` command from the service) when no Tauri UI client
  is currently subscribed for that session, so enabled blocking notifications (`NTF-001`, `NTF-002`) appear even
  when the main UI window is closed without duplicating notifications when the UI is open. Rules, decisions,
  repeat suppression (`FolderEnforcer.cs:163-187`, `NTF-002`), logging and notification-setting checks stay in
  one place in the service, so FLD-001–FLD-007 behave as before.
- Supervision: when the helper exits or disconnects, the service relaunches it with exponential backoff while
  the session is logged on and still needs folder enforcement, and reports `helperUnavailable` to the UI
  meanwhile (D9). The service never relaunches a helper into a session that is logging off. Under `K1 Q10`,
  helper termination is treated strictly as a technical degraded state (relaunch, retry, and truthful status);
  no punitive or intent-based reaction is added.
- Limit: the helper's default security descriptor comes from the user's token, so the user can end it
  ([CreateProcessAsUser]). Stronger resistance is M7 research work (T034) and any punitive response would
  require a separate owner decision (`K1 Q10`).

### D4. IPC endpoints and access control

- The UI pipe keeps its name `FocusManager.Agent.Pipe` (`IpcProtocol.cs:6`) and its line-delimited JSON, so the
  WinUI client keeps working until T018.
- Amendment of ADR-0007: ADR-0007 says "access limited to the current user". Under a LocalSystem service there is
  no "current user" at the service, and several interactive users may use one computer. D4 and D5 replace the
  sentence with: any local interactive user may connect, and the service limits each caller to that caller's own
  data. This is a change of an accepted decision and of WIN-002; the owner accepted it by accepting this ADR on
  2026-12-16 (Q2, Q8), subject to the R1 condition.
- Security descriptor (illustrative SDDL; tests check the effective descriptor):
  `O:SYG:SYD:P(D;;GA;;;NU)(A;;GA;;;SY)(A;;0x12019b;;;IU)S:(ML;;NW;;;ME)`.
  - The owner is LocalSystem, set explicitly because the LocalSystem token also contains the Administrators SID
    ([LocalSystem account]).
  - NETWORK is denied.
  - Only LocalSystem has full access.
  - INTERACTIVE ([Well-known SIDs]) receives read and write data, attributes, `READ_CONTROL` and
    `SYNCHRONIZE`, but never `FILE_CREATE_PIPE_INSTANCE`. `FILE_GENERIC_WRITE` would include that right
    ([Named pipe security]). In .NET this is `PipeAccessRights.ReadWrite` plus `Synchronize`, never `FullControl`
    or `CreateNewInstance` for anyone but LocalSystem.
  - A medium no-write-up label stops low-integrity and AppContainer processes from writing
    ([Mandatory Integrity Control]; assumption A15).
- Administrators are not listed separately. Interactive administrators are covered by INTERACTIVE, and no
  current request needs non-interactive administrative access. WIN-002, which names administrators, needs
  rewording (Q8).
- Instances: the first instance is created with `FILE_FLAG_FIRST_PIPE_INSTANCE` (`PipeOptions.FirstPipeInstance`),
  so that an existing pipe with the same name is detected ([CreateNamedPipe], [PipeOptions]). Remote clients are
  rejected (`PIPE_REJECT_REMOTE_CLIENTS`; assumption A9). At least one instance is always listening. Each
  connection has a read deadline, a maximum request size and a place under a connection cap. Failures return
  error codes, not exception text. If the first instance cannot be created because the name is already held (by a
  console agent, or by a process a standard user started to squat the name), the server never serves on a
  non-first instance; the service-side reaction is stated in D10, item 5, and T051 delivers the failure result.
- Clients (the Tauri Rust core, the helper, and the WinUI `AgentClient` until T018) request identification-level
  impersonation only. Before sending data, a client verifies that the pipe owner is LocalSystem, which the
  `READ_CONTROL` right allows; a mismatch counts as "agent unavailable". This check starts with the service host,
  because in console mode the pipe owner is the console process's user.
- The service never connects as a client to a pipe or other endpoint created in a user session.

### D5. Caller identity, authorization and enforced sessions

For every request the service:

1. Reads one bounded request line. Impersonation uses the security context of the last message read
   ([ImpersonateNamedPipeClient]).
2. Impersonates the client. If impersonation fails, it executes nothing ([ImpersonateNamedPipeClient]).
3. Reads from the thread token the user SID, the session ID, the integrity level, membership of INTERACTIVE and
   NETWORK, the AppContainer flag, the elevation type and the logon ID, then reverts. The session is cross-checked
   with `GetNamedPipeClientSessionId` ([GetNamedPipeClientSessionId]). The client process ID is used for
   diagnostics and helper correlation, never for authorization (assumption A13).
4. Classifies the caller:
   - an interactive user: INTERACTIVE present, NETWORK absent, integrity at least medium, not an AppContainer,
     session not 0;
   - LocalSystem: S-1-5-18;
   - anything else is refused.
5. Uses the caller's user SID as the data partition. Requests never carry a user or session identifier; the
   service derives both.

| Request | Interactive user | Another interactive user | LocalSystem | Other callers |
| --- | --- | --- | --- | --- |
| `GetAgentInfo` (D9) | Allowed | Allowed; no user data | Allowed | Refused |
| `GetStudyModeStatus`, `GetWhitelist` | Own partition | Own partition only | Diagnostics | Refused |
| `SetStudyMode`, `SaveWhitelist` | Own partition; enforcement in own sessions | Own partition only | Not used | Refused |
| Helper messages | Only on the helper pipe, from the helper of that session | Refused | Refused | Refused |
| Uninstall cleanup | Refused | Refused | Through the elevated cleanup command (D8), not through IPC | Refused |

Elevated administrators are interactive users with their own partition. Under `K1 Q2` and `K1 Q8`, no
application or IPC panel is provided for an administrator to view, change, or terminate another user's data or
session (this is application authorization, not a promise to resist OS-level admin powers). Protection-level
checks (PROT-001–PROT-006) run in the service, never in the UI. They are M7 work, and the contract must allow a
"check required" result.

Unauthorized callers: a caller excluded by the DACL cannot connect and sees "access denied". A caller refused in
steps 2–4 receives `errorCode = Unauthorized` without data; the refusal is logged with rate limiting and the
connection is closed. Under `K1 Q9`/`Q16(a)`, the UI distinguishes authorization failure, incompatible protocol
version, and unavailable agent from "unknown".

Stored per-user data versus per-session runtime state (`K1 Q2`, `K1 Q3`, `K1 Q15`):

- **Per-user stored data** (profiles, settings, history, durable policy ledger partitions) is partitioned by
  Windows user SID (`D6`).
- **Per-session runtime state** (active session binding, helper pipe/process handle, process-monitor evaluation,
  recovery sweep targeting, and runtime cleanup scope) is keyed by `(UserSid, SessionId, LogonId)` so that
  enforcement and cleanup target only the associated Windows OS session and never implicitly restrict another
  user's session or another simultaneous session (see `D7.1` for the browser-policy multi-session gate).

Enforced sessions and rules:

- The owner of session S is the user SID in that session's token. It is cached per `(SessionId, LogonId)` and
  refreshed on logon and logoff notifications, because session IDs are reused.
- A session ID that is not in the cache is never classified as "not enforced" by default. The service resolves
  it on demand, before classifying the process, with `WTSQuerySessionInformation` (state and user name) and
  `WTSQueryUserToken` ([WTSQueryUserToken]; this is a proposal, and assumption A20 covers the error behavior
  during logon). Reason: the process-start event for an auto-start application can arrive before the
  session-change notification for the same logon (the SM-002/`K1 Q5` window), and a cache filled only by
  notifications would let that process run. Outcomes:
  - the session has no logged-on user, or is session 0: not enforced (WIN-003);
  - an owner is found: the owner is cached and the event is evaluated with the owner's rules for that session;
  - resolution fails for another reason, or the user is still logging on: the decision is retried for a short
    bounded time (exact backoff/window tuned in T048). If it stays unresolved, the service **does not** guess
    another user's rules and **does not** terminate the process speculatively (`K1 Q5`); the failure is logged
    with rate limiting and application enforcement is reported as `unavailable` (D9) rather than claiming
    enforcement is complete.
- A process start in S is identified by the event's `SessionID` ([Win32_ProcessStartTrace]). It is evaluated with
  the owner's rules when that session has an active FocusManager session, whatever account the process runs as.
  This keeps the current session-based comparison (`AppEnforcer.cs:101`), which also covers processes started with
  `runas` or with another administrator's credentials in the user's session.
- Session 0 and sessions without a logged-on user are not enforced, as WIN-003 states for other sessions.
- With fast user switching or Remote Desktop, user A's rules apply only in A's associated session and user B's
  rules in B's (`K1 Q3`, `K1 Q15`). Switching to another Windows account is an accepted protection boundary; any
  optional user-enabled account-switch restriction is separate (`T059`, `PROT-012`).
- Site policies target the owner's hive with session-isolation qualification (`D7.1`); folder enforcement uses
  the helper in S (`D3`).

### D6. Service-owned storage

- The service owns `%ProgramData%\FocusManager\`, resolved as a known folder ([KNOWNFOLDERID]: `FOLDERID_ProgramData`,
  default `%ALLUSERSPROFILE%`; never from the `%ProgramData%` environment variable, see "Ancestors of the root"),
  with an explicit protected DACL: full access for LocalSystem and Administrators,
  no access for other users. The service creates the tree itself and never adopts a pre-existing object by
  resetting its DACL (rules R1–R8 below; assumption A12). The earlier wording "verifies the owner and resets the
  DACL if a user created the directory first" is withdrawn: see "Why resetting the root DACL is not enough".
- Each OS user SID has its own partition, `users\<SID>\focusmanager.db`, opened with the T002 store, whose path is
  already an argument; the schema does not change.
- The service never opens a file in a user profile as LocalSystem. Under `K1 Q11`, real user data must be
  preserved and migrated across application updates (versioned SQLite migrations inside the service-owned
  partition, and if a one-time carry-over from a legacy user-profile database is needed, a component running in
  the user's own context submits it through authenticated IPC such as `SaveWhitelist`; the helper stays
  stateless). Current development databases are entirely test data and may be recreated/deleted if migration
  effort is disproportionate (`K1 Q11`); this exception applies only to current dev test data and never
  authorizes discarding future real user data. The alternative, an impersonated read by the service into a
  private copy that is opened defensively (assumption A14), is not proposed unless UI-side migration proves
  insufficient.
- Users can no longer edit rules or session state directly, which PROT-004 needs later.

#### Safe creation and opening of the data tree (T056 proposal)

This section is a proposal for review. It does not claim that a vulnerability exists in any implementation; no
service-owned storage exists yet. It defines a bounded strategy for a LocalSystem service that may start after
a standard user has already created directories or files under `%ProgramData%`.

Terms. *Trusted principals* are LocalSystem (`S-1-5-18`) and the built-in Administrators group
(`S-1-5-32-544`). Every other principal, including Users, Authenticated Users, INTERACTIVE, CREATOR OWNER and
each individual user SID, is untrusted for this tree. Administrators are inside the trust boundary: they can
already stop the service, and protection against them is M7 work. The *tree* is `root` =
`%ProgramData%\FocusManager`, `root\users`, `root\users\<SID>` and the database files in the partition.

**Why resetting the root DACL is not enough.** These are properties of the platform that a design must handle,
not findings about code:

1. An object's owner holds implicit `READ_CONTROL` and `WRITE_DAC` unless an OWNER RIGHTS ACE removes them. The
   source is the row `S-1-3-4` of [Security Identifiers (Windows Server)]: when an ACE with that SID is applied,
   "the system ignores the implicit READ_CONTROL and WRITE_DAC standard access rights for the object owner". The
   default is inferred from that sentence. A root pre-created by a standard user stays user-owned after its DACL
   is reset, so its owner can write the DACL again. Handles that the user opened before the reset are an
   additional concern that no fetched page states (not verified).
2. Descendants are separate objects. A user-created subdirectory, database file, hard link or sidecar keeps its
   own owner and DACL; resetting the root changes none of them. A hard link makes "more than one path reference a
   single file" with shared attributes ([Hard links and junctions]), and a database with several names has
   undefined behavior in SQLite because each name finds its own journal ([SQLite corruption], section 2.6).
3. A path component that is a reparse point is processed by the file system when a path is opened
   ([Reparse points]; junctions are implemented through them, [Hard links and junctions]). A LocalSystem write
   through a planted junction lands in its target, whatever the DACL of the planted directory says.
4. SQLite recovers from a hot journal or a WAL file at the next open and needs them kept with the database
   ([SQLite corruption], section 1.3; [SQLite WAL], sections 4 and 9), so the sidecar files are part of the
   database state. That a planted journal would be applied is inferred from those statements, not tested (A25).

**Rules.**

- **R1. Create, do not adopt.** Create the root, `users` and each partition with `CreateDirectoryW` and a
  `SECURITY_ATTRIBUTES` whose descriptor carries the protected DACL, so that the directory never exists with the
  DACL inherited from `%ProgramData%`. `CreateDirectoryW` applies the supplied descriptor to the new directory
  and returns `ERROR_ALREADY_EXISTS` when the directory exists ([CreateDirectoryW]); that return value is the
  pre-existence signal. Do not use `Directory.CreateDirectory` or
  `FileSystemAclExtensions.Create(DirectoryInfo, DirectorySecurity)`: the latter documents "If the directory
  already exists, nothing is done" ([FileSystemAclExtensions.Create]), which would adopt a pre-existing directory
  without applying any security. Illustrative descriptor (tests check the effective one):
  `D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)`: protected ([SECURITY_DESCRIPTOR_CONTROL], `SE_DACL_PROTECTED`), full
  control for LocalSystem and Administrators, inheritable, no other ACE. The owner is the creator's default owner;
  R2 accepts it only if trusted (A23). The managed .NET APIs do not expose these calls directly, so the
  implementation uses P/Invoke in `FocusManager.Platform.Windows` (A24). Shared code receives only the validated
  path, which keeps OS calls out of `src/Shared/*`.
  Volume precondition: the descriptor has an effect only if the target file system supports security on files and
  directories, which `GetVolumeInformation` reports as `FS_PERSISTENT_ACLS` ([CreateDirectoryW]). Before creating
  anything, the service queries the volume that holds the expected root and refuses (storage `unavailable`, same
  reporting as R2) if the flag is absent, so that a non-NTFS or redirected `ProgramData` cannot silently receive an
  unprotected tree (DT13b). Creation by the elevated install step: the tree is meant to be created, with the same
  code and rules, by the elevated install step (T052 scripts; the T041 installer later) and not first by the
  running service after boot, so that a refusal under R2 appears at install time and not at the first boot after
  it. This narrows the window; it does not remove the case of a root that a user created before the install, which
  R2 refuses and OA A1/A1.1 (formerly Q17) covers.
- **R2. Validate every pre-existing object; refuse, never repair.** The order is root, `users`, partition, then
  files, and a child is created or opened only after its parent passed R2 and is held (R4), so a create never runs
  through an unvalidated parent (a planted junction at `users` cannot receive a new partition). When `CreateDirectoryW` reports
  `ERROR_ALREADY_EXISTS`, or a file exists, open the object by handle with `FILE_FLAG_OPEN_REPARSE_POINT`, plus
  `FILE_FLAG_BACKUP_SEMANTICS` for a directory ([CreateFileW]), without enabling backup or restore privileges
  (R7). Adopt it only if all of the following hold:
  - a. It is not a reparse point (`FILE_ATTRIBUTE_REPARSE_POINT` clear in `dwFileAttributes`,
    [BY_HANDLE_FILE_INFORMATION]). Every reparse tag is refused: junction, symbolic link, mounted folder, cloud
    placeholder, unknown. There is no tag allow-list.
  - b. Its final path from `GetFinalPathNameByHandle` (normalized, DOS volume) equals the expected path,
    compared ordinal and case-insensitive ([GetFinalPathNameByHandle]: "the path that is returned when a path is
    fully resolved"). This is what detects a reparse point in an earlier component. The `CreateFile` page says the
    flag turns off "normal reparse point processing" and returns a handle to a symbolic link, but it does not say
    that earlier path components are exempt, so the strategy does not depend on the flag for them (A21). The page's
    example is a symbolic link; that a junction behaves the same is expected, and is tested (DT2, DT3).
  - c. The owner, read with `READ_CONTROL`, is a trusted principal.
  - d. The DACL is present and not NULL (a NULL DACL "grants full access to any user that requests it",
    [Null DACLs and empty DACLs]; the control-flag page says the same for a missing DACL,
    [SECURITY_DESCRIPTOR_CONTROL]) and equals the expected ACE set exactly. The directories and the main database
    file that the service creates must be protected (`SE_DACL_PROTECTED` "prevents the DACL ... from being
    modified by inheritable ACEs") and carry the R1 ACEs. A sidecar file that SQLite itself creates must carry
    only ACEs inherited from the partition, for LocalSystem and Administrators and nobody else (A26). An exact
    match is testable; an administrator-edited ACL is refused and handled under OA A1/A1.1 (formerly Q17). The comparison covers the
    DACL only; the SACL and any mandatory integrity label are neither compared nor changed.
  - e. For a file: it is a regular file and `nNumberOfLinks` is 1 ([BY_HANDLE_FILE_INFORMATION]).
  - f. For a directory: it contains only entries the service itself creates. Root: `users`. `users`: names
    that are canonical SID strings (R3). Partition: `focusmanager.db` and its SQLite sidecars
    `focusmanager.db-journal`, `-wal` and `-shm`. Any other entry refuses the directory. Each listed entry is
    validated by R2 in turn. Alternate data streams are not enumerated by directory listings and are not
    covered (not verified; no claim is made).
  - g. Object type. A directory object must have `FILE_ATTRIBUTE_DIRECTORY` set and a file object must have it
    clear ([BY_HANDLE_FILE_INFORMATION]). The `CreateDirectoryW` page documents `ERROR_ALREADY_EXISTS` for "the
    specified directory"; that a pre-existing regular file of that name gives the same result is expected, not
    verified. A file named `users` or like a partition must therefore be refused by this explicit check and not
    only incidentally by a failing enumeration (DT8b).
  Refusal means: the store is not opened, nothing is created inside the object, and its owner, DACL, name and
  contents are not changed, deleted or renamed. The service logs the failed sub-rule with rate limiting and
  reports storage `unavailable` (D9) for the affected partition, or for every partition when the root is
  refused. There is no fallback to a path outside the tree: a fallback would reintroduce H6. What happens next is
  decided by OA A1/A1.1 (formerly Q17): the service shows an error and offers an explicit administrator-assisted
  repair that preserves displaced data where possible; valid in-memory restrictions continue during a temporary
  outage and changes that cannot be persisted are rejected; after a restart without recoverable rules it reports
  unavailable and offers repair; a confirmed loss releases blocking (B7). Consequence to state plainly: a standard user who pre-creates `%ProgramData%\FocusManager` before the
  tree exists leaves the service without a rule store. Owner answer K1 Q5 requires active rules to apply
  immediately after a start or recovery, and an in-memory session does not survive a reboot, so after a reboot
  with an unavailable partition there is no enforcement for that user until the object is repaired. The elevated
  install step of R1 is what makes this a visible install-time failure instead of a boot-time one. This is
  answered by OA A1/A1.1 and B7 (report unavailable and offer repair; a confirmed loss releases blocking).
- **R3. Partition names come from the service.** The SID is the authenticated caller's (D5, T051) or, in console
  mode, the process token's. It is parsed to a SID object and re-serialized, the directory name must equal that
  canonical string and match `S-1-<digits>(-<digits>)+`, and no client-supplied text is ever joined into a path.
  Traversal and alias forms (`..`, separators, `:`, trailing dot or space, short 8.3 names, other casing) are
  therefore rejected before any file-system call. Partitions are created by the service under R1 and are never
  granted to the user. A partition directory owned by anyone but a trusted principal, for example one created by
  a standard user, is refused by R2c even if its DACL looks correct. Under a root that already passed R2 a standard
  user cannot create such a partition at all, because the root's DACL grants them nothing (R1); the case is
  reachable only through a user-precreated root, which R2 refuses first, or through an administrator action. DT4
  therefore tests the control in isolation.
- **R4. Hold, then use.** After a tree object is created or adopted, the service keeps a directory handle to the
  root, `users` and each active partition for the process lifetime, opened without `FILE_SHARE_DELETE`. The
  `CreateFile` page says that without that flag no other open may request delete access, and that "Delete access
  allows both delete and rename operations", so the validated directories cannot be renamed or deleted while
  they are held. The page speaks of files and devices; its application to directories is A22. The database file
  is created by the service itself (`CREATE_NEW`, protected DACL), then closed, before SQLite first opens it,
  so SQLite never creates the main database file with a default descriptor; that SQLite accepts a zero-length
  file as a new database is assumed and tested (A25). Sidecar files are never pre-created.
- **R5. The check-to-open gap is closed by an invariant, with a detection step.** SQLite opens the database by
  name, and the application cannot hand it a validated handle (A24), so no application code can make
  "check then open" atomic. The gap is closed because every object on the path root, `users`, partition,
  database files has a trusted owner and the exact protected DACL (R1, R2c, R2d): an untrusted principal can
  neither create, rename, delete, link nor re-point anything inside the tree between check and open. This holds
  on the condition of A12, which is not verified: that `ProgramData` and `C:\` keep their default ACLs, so that
  a standard user cannot rename, delete or replace the `FocusManager` directory itself or an ancestor, and that no
  installer has loosened them. Under that condition swapping needs an administrator or SYSTEM, which is inside
  the trust boundary. The VM check records the actual ACL of `ProgramData` (and of `C:\`) before any DT result is
  relied on; the held handles of R4 cover the root and below, not the ancestors. As detection, not prevention: after the
  store reports ready, the service re-opens the database path under R2 and compares volume serial number and
  file index with the values taken before the open. A mismatch closes the store and reports `unavailable`.
  File IDs "are not guaranteed to be unique over time" ([BY_HANDLE_FILE_INFORMATION]), so a mismatch is
  conclusive but equality is not a proof.
- **R6. Re-validate on events, not on every query.** R2 runs at service start, whenever a partition is opened or
  reopened after an error, and after an unexpected storage exception.
- **R7. Privileges.** The data-tree code does not enable `SeBackupPrivilege`, `SeRestorePrivilege` or
  `SeTakeOwnershipPrivilege`, and the service never recursively deletes, takes ownership of or re-ACLs an object
  it did not create. `FILE_FLAG_BACKUP_SEMANTICS` is used only to obtain directory handles. The `CreateFile`
  page states that the system "overrides file security checks" when the process has `SE_BACKUP_NAME` and
  `SE_RESTORE_NAME` privileges, so for such a token an "access denied" result is not a validation signal; R2
  reads the owner and DACL explicitly instead. "Does not enable" means something only if the privileges start
  disabled in the service token; that is not verified (A30), and M14 records `whoami /priv` of the service
  process (state of each privilege, enabled or disabled). D2's privilege review should drop these privileges when
  M14 allows.
  Uninstall deletion of the tree (T041, Q13) follows the same rule: no path-based recursive delete that could
  cross a reparse point.
- **R8. Optional content defenses (T050 evaluates; no schema change).** The SQLite security page treats a
  database that "might have ever been writable by an agent in a different security domain" as suspect and lists
  `PRAGMA trusted_schema=OFF`, `SQLITE_DBCONFIG_DEFENSIVE` and a `quick_check` after open
  ([SQLite security]). They add depth only; none replaces R1–R5. Whether Microsoft.Data.Sqlite exposes them is
  not verified (A14, A24). They must not change the T002 storage tests. SQLite's temporary files are a further
  surface: their location is chosen by SQLite (for a LocalSystem process this is expected to be a system temporary
  directory, not verified) and cannot be placed inside the partition, because R2f allows no other entry there.
  Options for T050 to evaluate: `PRAGMA temp_store = MEMORY`, or a service-only temporary directory that is created
  and validated under the same rules (owner, exact DACL, no reparse point) outside the partition.

**Ancestors of the root.** The tree starts below `ProgramData`. The location is resolved with a known-folder call:
`SHGetKnownFolderPath(FOLDERID_ProgramData)` ([SHGetKnownFolderPath], [KNOWNFOLDERID]) or
`Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)`; the `%ProgramData%` environment
variable is never read, because the environment of a console-mode launcher can be influenced by the user
(the documentation of the second API was not read in this revision). The ancestors (`C:\` and `ProgramData` itself)
are not validated object by object. The expected path of the root is the final path of the opened `ProgramData`
directory plus `\FocusManager` (each descendant: its parent's expected path plus its own name), so a legitimate
redirection of the known folder does not fail R2b, while a reparse point at any level below it does. Ancestors are
treated as administrator-controlled by platform default; that standard users can create entries in `ProgramData`
but not rename or delete other users' entries is expected, not verified in a primary source (A12). No object in
the tree is accepted because its DACL was inherited from a parent: the root, `users` and each partition carry
their own protected DACL (R1) and a trusted owner (R2c), whatever the parent allows.

Console mode (T050) uses the same code in-process: the elevated agent creates or validates the same tree, with
the partition named for the process user's SID, and refuses a user-precreated root the same way.

**Adversarial checks (V13, T050).** Each row names the control it exercises and what a baseline that merely
resets the root ACL (create or open the root with `Directory.CreateDirectory`, set its DACL, open the database
path) would do. "Where": U = unit test of the decision logic with a faked file-security inspector; I =
integration on a real NTFS temp tree under an injected root, same account; VM = needs a second, standard-user
account (manual until automated). Tests use an injected root under a unique temp directory. Junction targets
are harness-created stand-in directories outside the tree, never real protected locations. No test touches the
real `%ProgramData%\FocusManager` or any user's data, and VM checks run on the VM only.

How to read the rows. The realistic attacker path is a root (or `users`) that a standard user created before the
service did: DT1 and DT1b. Under a root that passed R2, a standard user cannot create, rename or plant anything
(R1, R3, R5). DT3, DT3b, DT4, DT5 and DT7 therefore are control-isolation tests: they construct a tree as if an
administrator, or a process with the necessary rights, had modified a validated tree, or as if the root check had
failed, so that each control can be shown to work on its own. They do not describe a path open to a standard user
under a validated root, and a green result for them is not a claim that such a path exists.

Elevation. The integration rows (I) create trees whose DACL grants only LocalSystem and Administrators (R1, DT13).
A non-elevated shell, including an unelevated administrator whose Administrators SID is deny-only, cannot list,
write or clean up such a tree. The I rows therefore run elevated or in the VM, and the Result records the
elevation state of each run; an I row that ran non-elevated is reported "not verified", not "passed". Permitted
alternative: the trusted-principal set and the expected descriptor are constructor parameters of the data-tree
code, the I rows run with a set that includes the test account, and the production value is pinned by a separate
unit test of the descriptor builder (DT13 on the production descriptor still needs an elevated or VM run).
The Result records which of the two was used.

| # | Setup | Expected result | Baseline (reset root ACL only) | Where |
| --- | --- | --- | --- | --- |
| DT1 | Root pre-created by a standard user with a permissive DACL. Pair row: R2c and R2d both reject it | Root refused (R2c, R2d); owner, DACL and contents unchanged; nothing created inside; `unavailable` | Adopts and resets the DACL; the user, as owner, can write the DACL again | VM, U |
| DT1b | Root pre-created by a standard user with an untrusted owner but exactly the expected DACL (protected, SYSTEM and Administrators only). This is the load-bearing case: the DACL alone looks right, yet the owner keeps implicit `WRITE_DAC` (rule 1 above) and can reopen the root later | Root refused by R2c alone; R2d passes; owner, DACL and contents unchanged; nothing created inside; `unavailable` | Resetting the root DACL produces the same DACL and passes; the user still owns the root | U (fake inspector), VM |
| DT2 | Root pre-created as a junction to a stand-in "protected" directory | Refused (R2a, R2b); stand-in gets no file, no DACL or owner change | Creates through the junction and resets the target's DACL | I |
| DT3 | Control isolation. Valid root, but `users` or `users\<SID>` is itself a junction to a stand-in (junction under an existing descendant) | Refused (R2a; R2b may also fire, A21); nothing written to the stand-in | Root DACL reset does not touch it; the database lands in the stand-in | I |
| DT3b | Control isolation. The validator is called directly on a descendant (for example a partition path) whose ancestor (`users`) is a junction to a stand-in, while the final component has no reparse attribute and the stand-in holds a matching directory, so that only the final-path comparison can detect it | Refused by R2b alone; R2a passes; nothing written to the stand-in | Root DACL reset does not catch the junction ancestor; writes/opens through the junction | I |
| DT4 | Control isolation (R3, R2c). `users\<SID>` pre-created by a standard user and containing a planted `focusmanager.db`: (i) a valid database with a canary row, (ii) a database whose schema has a view and a trigger | Partition refused (R2c); the store never opens it (canary never read, file bytes unchanged) | Root DACL reset does not reach the partition; the planted database is opened | VM, U |
| DT5 | Control isolation. Trusted partition, but `focusmanager.db` is a hard link to a stand-in file on the same volume (a hard link cannot cross volumes or reference a directory, [Hard links and junctions]) | Refused (R2e); stand-in unchanged; no `-journal` or `-wal` appears beside it | Opens it | I |
| DT6 | `focusmanager.db` is a file symbolic link | Refused (R2a). If the test account cannot create symbolic links, record "not verified" instead of skipping silently | Follows the link | I |
| DT7 | Control isolation. Planted sidecars before the first open: `-journal` (hot-journal bytes), `-wal`, `-shm`, each as a regular file with an untrusted owner, as a hard link, as a symbolic link, and as a directory with that name; for both a new and an existing database. The WAL page describes `-shm` as a volatile index, so the effect of a planted `-shm` is not established; it is refused anyway | Refused (R2); database bytes unchanged; no recovery or rollback applied | SQLite recovers from the planted journal or WAL | I, VM |
| DT8 | Unexpected entry in root, `users` or a partition (for example `x.dll`, a non-SID name) | Refused (R2f) | Ignored | U, I |
| DT8b | Wrong object type: a regular file named `users`, a file named like a partition, and a directory named `focusmanager.db`, each in an otherwise valid tree | Refused by R2g with the object type as the reported sub-rule, not by a failing enumeration; nothing created, changed or deleted | Treats the existing name as present and fails later, or opens it | U, I |
| DT9 | Deterministic swap between check and open, by a hook in the opener: after R2 passes, the partition or database is replaced by a junction or hard link; separately, rename and delete attempts on root, `users` and the partition while handles are held | The swap is detected by the post-open recheck (R5) or the open fails; nothing is written to the stand-in. Rename and delete fail with a sharing violation; record A22 as verified, failed or not verified | No recheck, no held handles | I |
| DT10 | Stress: a thread flips the database path between a regular file and a hard link or junction while the opener runs N times (N chosen by T050 and recorded, for example at least 1,000) | Every run refuses or opens the validated object; none writes to the stand-in. This is a probe, not a proof | May write to the stand-in | I |
| DT11 | DACL drift on root or partition: an added Users ACE, a NULL DACL, an unprotected DACL (inherits from `%ProgramData%`) | Refused (R2d) | Reset silently accepts the drift | U, I |
| DT11b | Trusted owner (Administrators or SYSTEM) with a drifted DACL: an added Users ACE, or an unprotected DACL. Isolates R2d from R2c | Refused by R2d alone; R2c passes; nothing changed | Resets the DACL and adopts | U, I |
| DT12 | Partition names: `..`, `a\b`, `S-1-5-21-1-2-3-1001.`, lowercase `s-1-…`, an 8.3 alias, an over-long string | Rejected before any file-system call (R3) | n/a | U |
| DT13 | Positive controls: first start creates the tree with the exact descriptor (effective DACL inspected, owner trusted); a restart adopts it; two SIDs are isolated (V10) | Pass; T002 storage tests unchanged | n/a | I (elevated, see above) |
| DT13b | Volume precondition (R1): a fake volume query that does not report `FS_PERSISTENT_ACLS` | Nothing is created; the whole tree is `unavailable` with the volume as the reported cause | Creates the tree on a volume where the descriptor has no effect | U |
| DT14 | Sensitivity, per control (rule below the table) | (a) `ResetRootAclOnlyOpener` fails DT1, DT1b, DT2, DT3, DT3b, DT4, DT5, DT7. (b) Each control, disabled alone in a test build, makes its isolating row fail | n/a | U, I |

**Sensitivity rule (DT14).** The earlier requirement that disabling each control makes at least one row fail is withdrawn: it cannot hold for controls that detect the same setup (R2a and R2b both see a junction at the object; R2c and R2d both reject a permissive user-owned root). Each control instead has an isolating row, which a build with every other control enabled must fail only because of that control:

| Control disabled alone | Row that must then fail | Why that row isolates it |
| --- | --- | --- |
| R2a (not a reparse point) | DT6 (file symbolic link opened with the reparse flag, final path equal to the expected path); DT2 only if R2b does not already catch an object-level junction (A21) | the final path of the link itself matches, so R2b cannot see it |
| R2b (final path equals expected) | DT3b | the object is not a reparse point, only an ancestor is |
| R2c (trusted owner) | DT1b | the DACL is exactly right |
| R2d (exact DACL) | DT11b | the owner is trusted |
| R2e (one link, regular file) | DT5 | single control |
| R2f (only expected entries) | DT8 | single control |
| R2g (object type) | DT8b | single control |
| Sidecar validation | DT7 | single control |
| Post-open recheck (R5) | DT9 swap hook | single control |
| Volume precondition | DT13b | single control |
| R3 (partition names) | DT12 | single control |

See the DT3b row in the table above for the R2b isolation setup. A row that still fails when its control is disabled shows a redundant control: record the pair, and require the row to fail when both are disabled together. Record in the Result which row catches which control and which pairs were found redundant. A row that cannot be constructed on the test account is "not verified", not skipped silently.

#### Source status for D6

Pages read on 2026-11-18 (first T056 pass) and read again on 2026-11-19 (T056 continuation). Microsoft pages were
read as served by the documentation site; the SQLite pages through a summarizing fetch, so their wording is
paraphrased unless in quotation marks. "Not verified" marks an assumption or an inference, not a fact from a source.

| Claim used above | Source | Status |
| --- | --- | --- |
| `CreateDirectoryW` applies the supplied security descriptor to the new directory when the file system supports security, gives a default descriptor inherited from the parent when none is supplied, creates only the final directory of the path, and returns `ERROR_ALREADY_EXISTS` | [CreateDirectoryW] | verified |
| The supplied descriptor has an effect only if the target file system supports security on files and directories, "indicated when GetVolumeInformation returns FS_PERSISTENT_ACLS" (basis of the R1 volume precondition) | [CreateDirectoryW], re-read 2026-11-19 | verified for the statement. The `GetVolumeInformation` page itself was not read, and what the flag reports for a redirected `ProgramData` volume was not tested |
| A directory created with a descriptor never exists with an inherited DACL, not even briefly | inferred from the line above | not verified |
| `FileSystemAclExtensions.Create(DirectoryInfo, DirectorySecurity)`: "If the directory already exists, nothing is done" | [FileSystemAclExtensions.Create] | verified |
| `FILE_FLAG_OPEN_REPARSE_POINT`: "Normal reparse point processing will not occur"; for an existing symbolic link the returned handle is to the link, not the target. `FILE_FLAG_BACKUP_SEMANTICS` is required to obtain a directory handle and "appropriate security checks still apply" without the backup and restore privileges; with them the system overrides file security checks. `FILE_SHARE_DELETE`: "Delete access allows both delete and rename operations" | [CreateFileW] | verified |
| The reparse flag affects only the last path component; reparse points in earlier components are still followed | not stated on the page | not verified (A21); not relied on |
| A directory handle opened without `FILE_SHARE_DELETE` blocks rename and delete of that directory | the page speaks of "a file or device" | not verified (A22) |
| A final path is "the path that is returned when a path is fully resolved" (example: a symbolic link); `FILE_NAME_NORMALIZED` and `VOLUME_NAME_DOS` are the defaults | [GetFinalPathNameByHandle] | verified for symbolic links; the junction and mount-point cases are not stated, and are tested (DT2, DT3) |
| Reparse points implement NTFS links and mounted folders; opening a file that has one is processed by a file system filter; a reparse point can be set on a directory only if the directory is empty | [Reparse points] | verified. That a user therefore cannot turn the validated, non-empty partition into a junction without first emptying it is inferred and not tested |
| A junction is implemented through reparse points and may link directories on different local volumes; a hard link is more than one path to one file in the same volume, cannot reference a directory or another volume, and shares attributes with the other links | [Hard links and junctions] | verified |
| `nNumberOfLinks`; volume serial number plus file index identify a file; file IDs "are not guaranteed to be unique over time" | [BY_HANDLE_FILE_INFORMATION] | verified |
| Implicit owner rights `READ_CONTROL` and `WRITE_DAC` | [Security Identifiers (Windows Server)], row `S-1-3-4` | the quoted sentence is verified; the implicit default is inferred from it. The Win32 pages "Security Identifiers" and "Well-known SIDs" do not list `S-1-3-4` (checked 2026-11-19) and are not cited for it |
| A NULL DACL grants full access; an empty DACL grants none; `SE_DACL_PROTECTED` prevents modification by inheritable ACEs | [Null DACLs and empty DACLs], [SECURITY_DESCRIPTOR_CONTROL] | verified |
| System is a hidden member of Administrators | [Security Identifiers (Windows Server)], row `S-1-5-18` | verified |
| Default owner of an object created by a LocalSystem service, or by an elevated Administrators token | the page states the default owner only for files created by members of Domain Admins (Administrators group) | not verified (A23) |
| `CreateFile` without the reparse flag returns a handle to the target; `CreateHardLink` on a symbolic link links the target | [Symbolic link effects] | verified. The privilege needed to create symbolic links was not found on the page |
| `FOLDERID_ProgramData`, default path `%ALLUSERSPROFILE%` (`C:\ProgramData`) | [KNOWNFOLDERID] | verified |
| `Environment.GetFolderPath(CommonApplicationData)` returns the same location as the known folder | no page read in this revision | not verified; either API may be used only after T050 checks that they agree on the VM |
| Whether `SeBackupPrivilege` and `SeRestorePrivilege` are present and enabled in the token of a LocalSystem service | no page read | not verified (A30); M14 records `whoami /priv` |
| Location of SQLite temporary files for a LocalSystem process | no page read | not verified (R8) |
| Default ACL of `ProgramData`: who may create, rename or delete there | no primary page found; a search surfaced community posts with `icacls` output, which were not relied on | not verified (A12) |
| Journal files "must" be seen by SQLite for crash recovery and are named after the database with `-journal` or `-wal`; a database with several names (hard or soft links) has "undefined" behavior; the WAL "is part of the persistent state of the database and should be kept with the database"; the first new connection after a crash runs recovery; a database that "might have ever been writable by an agent in a different security domain" is suspect, with `trusted_schema=OFF`, `SQLITE_DBCONFIG_DEFENSIVE` and `quick_check` as optional defenses. The WAL page describes `-shm` as the wal-index backing file, deleted on the last disconnect, not as persistent state | [SQLite corruption] (1.3, 2.6), [SQLite WAL], [SQLite security] (1.1, 1.2) | verified from the extracts. That a planted journal or WAL would be applied is inferred and not tested (A25) |
| Access checks at open time versus handles opened before an ACL change | no page fetched | not verified |
| `NtCreateFile` with `OBJ_DONT_REPARSE`-style options | no page fetched | not verified; not used |

Limits of this strategy. It does not protect against an administrator or SYSTEM (M7). It does not cover alternate
data streams. It cannot make SQLite's own open-by-name atomic (R5). It is untested: no part of it has run.

### D7. Enforcement targeting and cleanup state

- Applications: the agent uses the event's `SessionID`, `Sid` and `ParentProcessID` ([Win32_ProcessStartTrace])
  instead of querying a process that may already have exited, and resolves enforced sessions through D5. A failed
  monitor start is retried with backoff and reported, instead of continuing silently (H9).
- Self-exemption (`K1 Q12`): FocusManager's own installed components (agent, helper, Tauri UI, and the cleanup
  watchdog if present) plus the WebView2 runtime processes of the UI are exempt by **verified full install path**
  (canonicalized path under the administrator-protected install directory, plus verified WebView2 runtime
  location; optional Authenticode check once signed binaries exist in T079), never by bare filename alone. This
  closes the H8 rename bypass and updates WIN-003. System and essential exceptions (`APP-005`/`APP-007`) follow
  `L6`: **Protected System Components** are non-removable technical exemptions, separate from user-removable
  **Default Exceptions** (Clock and Calculator). File Explorer is a fixed default exception that cannot be removed or
  disabled (decision Q4 of 2026-12-16; folder rules still apply in Explorer).
- Browser policies target the owner's hive, subject to the session-isolation gate in D7.1 below. Preferred: the
  service writes while impersonating the owner and opens the hive through `RegOpenCurrentUser`, never through
  `Registry.CurrentUser`, which is cached per process ([RegOpenCurrentUser]). No privilege then crosses the
  boundary. This requires that users can write their own `Software\Policies` browser keys (assumption A5).
  Otherwise LocalSystem writes `HKEY_USERS\<SID>\...` and refuses user-created registry links (assumption A6).
  Either way, the hive must be loaded, which means the owner is logged on. Machine-wide `HKLM` policies that
  affect other sessions are **excluded** (`K1 Q15`, superseding that part of historical decision I5).
- Policy ledger: a durable record in service storage of what was written:
  `(UserSid, SessionId, LogonId, IncarnationId, BrowserKey, Values, State)` where `State` tracks
  `Applying`, `Applied`, `Clearing`, `PendingCleanup`, or `CleanedByWatchdog`. S1 (T048) defines the ledger as a
  port with the reconciliation logic and tests it against a fake durable store (V5); the durable SQLite
  implementation, a new table in the user's partition, is delivered by S3 (T050). Until then the console agent
  has no durable ledger. To apply, the service records the intent with its current `IncarnationId`, writes the
  registry, then marks the entry `Applied`. To clear, it deletes only the FocusManager-owned values recorded in
  the ledger, then removes the record (or marks `PendingCleanup` if the user's hive is currently unloaded).
  Reconciliation runs at service start, at logon, at session start and end, on controlled stop, and during
  independent crash cleanup (D8.2).
- Prior policies (N1, OA A4): before the first write at a browser policy key, the service saves any pre-existing
  user or administrator policy value found there (in the ledger entry or a record linked to it) and restores it when
  the restriction ends. Wherever this ADR says that ledger-tracked policy values are cleared or removed (session end,
  controlled stop, crash cleanup, uninstall), the saved original is restored, and a FocusManager-owned value with no
  saved original is deleted. Open browsers are restarted when blocking starts, and Microsoft Edge is restarted when
  blocking ends if it is still running in the background (decisions E1.1 and E1.2); the policies take effect at that restart.

#### D7.1. Windows OS session isolation and same-user multi-session browser-policy gate (`K1 Q15`, `G-ISO-1`)

Owner decision `K1 Q15` requires that FocusManager restrictions affect **only the associated Windows OS session**,
not other users' sessions and not another simultaneous session of the same account.

- **Different Windows accounts (Fast User Switching / multi-user RDP)**: `HKEY_USERS\<SID>` (or
  `RegOpenCurrentUser` for user A) is isolated per Windows user SID. User A's browser policies do not affect user
  B's hive or session, and machine-wide `HKLM` policies are excluded.
- **Same Windows account in two simultaneous sessions (explicit technical limitation)**: Windows registry browser
  policies (`HKCU\Software\Policies\...` / `HKEY_USERS\<SID>\Software\Policies\...`) are scoped to the
  **Windows user SID**, not to a **Windows session ID**. If the *same* Windows account is logged into two
  simultaneous active sessions (for example on multi-session Windows Enterprise/Server or concurrent RDP setups),
  writing policy values to `HKEY_USERS\<SID>` affects browsers running in *both* sessions of that same account.
  This proposal **does not claim** that per-SID registry targeting isolates simultaneous sessions of one account.

Candidate options for the owner / design gate **`G-ISO-1`**:

| Option | Isolation for different users | Isolation for same-user simultaneous sessions | Trade-offs |
| --- | --- | --- | --- |
| **Option A (selected by the owner, R1, 2026-12-16)**: Per-SID `HKEY_USERS\<SID>` / `RegOpenCurrentUser` + active detection of simultaneous same-user sessions via `WTSEnumerateSessions` | Yes (verified by M4/M19) | **No** — if two active sessions share the same SID, the service detects it, logs it, and surfaces an explicit warning/degraded isolation state (`G-ISO-1`) rather than silently claiming isolation | Preserves supported Chromium/Firefox/Opera policy mechanism (`WIN-005`); on standard Windows 10/11 Home and Pro desktop editions, RDP typically disconnects the local console session for the same user (assumption A33, unverified). |
| **Option B**: Per-session browser launch flags or managed browser extensions | Yes | Partial/fragile | Cannot restrict already-running browsers without restart, requires extension store distribution/force-install (which itself uses registry policies), and is easily bypassed by new profiles. Not recommended. |
| **Option C**: Per-session local filtering proxy or Windows Filtering Platform (WFP) callout scoped by PID/`SessionId` | Yes | Yes | Major architectural change (TLS/SNI inspection or proxy configuration, VPN/certificate conflicts, kernel/WFP complexity, driver signing if kernel-mode). Unverified; would require a new ADR and prototype. |

**Gate `G-ISO-1` (resolved by the owner on 2026-12-16, R1: option A)**: per-user browser policies; when the same
Windows account is open in two simultaneous sessions, FocusManager detects it and warns honestly instead of
claiming isolation. Assumption A33 is still verified on Windows 10/11 desktop by check M19. Option C (per-session
proxy or WFP) is not pursued; it would need a separate ADR and a new owner decision.

### D8. Lifecycle and failure handling

#### D8.1. Immediate enforcement at session start and recovery sweep (`K1 Q5`, `OA A6`, `SM-002`; the `SM-003` start exemption is superseded)

Owner decisions `K1 Q5` and OA A6/D2 supersede the earlier recovery snapshot-recapture behavior (`H13`, earlier
D8) and the `SM-003` start exemption (the pre-start snapshot that let applications already open stay allowed).
There is no snapshot and no start exemption at any start:

- **Initial session start (manual or scheduled)**: When a user starts a session while the service is running,
  forbidden applications that are already open are closed immediately and further access is blocked, by the same
  sweep as for recovery below. Essential exceptions are retained. No pre-start snapshot is captured.
- **Service start, reboot recovery, or crash recovery (`SM-002`, `K1 Q5`)**: Whenever the service starts or
  recovers and a user partition has an active FocusManager session:
  1. **No blanket snapshot** is captured.
  2. The service starts `Win32_ProcessStartTrace` monitoring (with bounded retry, H9) **before or overlapping
     with** the enumeration sweep so newly launched processes during the sweep cannot slip through.
  3. For each active session `(UserSid, SessionId, LogonId)`, the service enumerates currently running processes
     (`WTSEnumerateProcesses` / process query, assumption A34), verifies session ownership (`D5`), exempts
     verified FocusManager own components (`K1 Q12`), **Protected System Components** (`L6`, `APP-005`), and the
     active profile's allowed apps / non-removed **Default Exceptions** (`L6`, `APP-007`; File Explorer is
     always among them, decision Q4), and terminates already-running forbidden processes together with their
     child trees (`WIN-004`).
  4. **Unresolved process/session identity**: If a process's session owner cannot be resolved yet (for example
     early during logon), the service performs bounded retries (`D5`, assumption A20). If still unresolved, it
     **never** guesses another user's rules and **never** terminates the process speculatively; it logs with rate
     limiting and reports application enforcement as `unavailable` (OA A6).
  5. **Interaction with `D6 R2` refusal (formerly `Q17`)**: If a user's partition is refused as unsafe at boot, the
     service cannot load persisted rules for that user and reports storage/enforcement `unavailable` rather than
     falling back to an unsafe path. Under OA A1/A1.1 it offers an explicit administrator-assisted repair; a
     confirmed loss of the rules releases blocking (B7).

#### D8.2. Controlled-stop, UI-close, and crash/forced-termination independent cleanup protocol (`K1 Q4`, `K1 Q16`)

Three lifecycle actions are strictly separated (`K1 Q4`, `K1 Q16`):

1. **Closing or hiding the Tauri UI**: Closes only the UI window in the user's session. Enforcement continues;
   active sessions and other users are unaffected; the UI is not forced to reopen (`K1 Q7`), and enabled blocking
   notifications continue via the user-session closed-UI path (`K1 Q6`, `T068`).
2. **Ending a FocusManager session (per-user / per-session)**: Runs `PROT-001`–`PROT-006` checks in the service
   for that user's active profile(s). When allowed, ends only that user's session, removes only that user's
   ledger-tracked browser policies (recomputing remaining active profiles under `PRF-005` / `SM-004`), and closes
   that user's helper. Other Windows users' sessions are unaffected.
3. **Stopping the machine-wide service (controlled stop vs OS shutdown vs crash/forced termination)**:
   - **OS shutdown / reboot (`SERVICE_CONTROL_SHUTDOWN`)**: Releases runtime handles and closes helpers within the
     ~20-second shutdown window ([HandlerEx]) while keeping active session state persisted so `SM-002` + `D8.1`
     recovers enforcement on next boot.
   - **Controlled stop (`SERVICE_CONTROL_STOP`, e.g., admin stop, update, uninstall)**: First checks applicable
     allowed-exit / protection-level conditions (`PROT-001`, M7/T034; before M7, controlled stop is allowed). Under
     OA A5 a normal stop is refused while any strict session is active (see `G-STOP-1` below).
     Once a controlled stop is permitted to proceed, the service **removes all ongoing FocusManager restrictions**
     before exiting with code 0: stops process monitoring, closes helper pipes, clears all ledger-tracked browser
     policies for loaded hives (marking unloaded hives `PendingCleanup`), writes `exitMode = CleanStop` for its
     `IncarnationId`, and stops. Strict mode does not justify leaving restrictions behind after an allowed stop
     (`K1 Q16(b)`).
   - **Gate `G-STOP-1` (machine-wide stop vs multi-user sessions), resolved by OA A5**: One user's ordinary UI exit
     never stops the service or another user's enforcement. A normal machine-wide stop (`SERVICE_CONTROL_STOP`,
     including an administrator's `sc stop`) is rejected while any strict session is active. Once no strict
     session is active, a normal authorized stop and cleanup apply. Administrative OS powers (forced termination,
     disabling recovery, deleting the service, safe mode) stay outside the guarantee (`K1 Q8`, ADR-0013). The
     exact `SERVICE_ACCEPT_STOP` handling is checked in the implementing task (M7/T034 and ADR-0013).

**Independent crash and forced-termination cleanup protocol (`K1 Q16` follow-up, OA A4; design selected, unverified until V17 and M18 pass):**

- **Honest guarantees and boundaries**:
  - Applications already terminated before a crash are **not** resurrected.
  - Zero-delay cleanup is **not** guaranteed; cleanup completes within a bounded detection + grace + registry
    execution window (target: ~5–10 seconds when the service does not recover; measured in M18).
  - Only FocusManager-owned policies recorded in the durable ledger are removed; unrelated enterprise or user
    policies are never modified.
- **Durable incarnation state and active-service lease**:
  - On each service start, `FocusManager.Agent` increments a monotonic `IncarnationId` stored in the
    service-owned `%ProgramData%\FocusManager\` tree (protected by D6 ACLs), records `(IncarnationId, Pid,
    ProcessStartTimeUtc, ExitMode = Running)`, and holds a LocalSystem-only named kernel mutex / lease tied to
    that live process.
  - Every ledger entry written by the service carries `(UserSid, SessionId, LogonId, IncarnationId, BrowserKey,
    Values, State)`.
- **Independent mechanism (Watchdog companion)**:
  - A separate, minimal LocalSystem companion service (`FocusManager.CleanupWatchdog`, selected by OA A4; alternative
    comparison in Alternatives below) monitors the `FocusManager.Agent` process by holding a `SYNCHRONIZE`
    handle to the live agent PID (or via SCM `NotifyServiceStatusChange` + process wait, assumption A31).
  - When `FocusManager.Agent` exits unexpectedly (unhandled crash, `TerminateProcess`, Task Manager, `Stop-Process -Force`):
    1. The wait signals immediately upon process termination.
    2. The watchdog reads the durable runtime state. If `ExitMode == CleanStop`, it verifies no `Applied` ledger
       entries remain for that `IncarnationId` and cleans any stragglers.
    3. If `ExitMode != CleanStop` (crash or forced termination), the watchdog waits a short bounded recovery
       grace window `T_grace` (proposed 3–5 seconds, tuned in T052 proof check) to allow SCM `SC_ACTION_RESTART`
       to launch a replacement `FocusManager.Agent` if recovery is active.
    4. **Race-prevention invariant (assumption A32)**: Before modifying any registry key or ledger row, the
       watchdog checks the durable runtime state and attempts to acquire the per-partition ledger lock. It
       **aborts cleanup** if a live `FocusManager.Agent` with `IncarnationId_new > crashedIncarnationId` is
       running and holds the active-service lease — because that recovered service owns the active session and
       is reapplying rules under `D8.1` (`K1 Q5` + `K1 Q16` follow-up).
    5. Otherwise (service stayed down, crash-looped past SCM limits, or was killed with recovery disabled), the
       watchdog clears every ledger entry with `entry.IncarnationId <= crashedIncarnationId` across loaded user
       hives (impersonating or using the validated hive path per D7), marks cleaned entries `CleanedByWatchdog`,
       marks unloaded-hive entries `PendingCleanup`, logs the event to the Windows Event Log, and releases the
       lock.
    6. **Cross-session safety**: Because every ledger entry is keyed by `(UserSid, SessionId, LogonId,
       IncarnationId)`, per-session cleanup never touches another session's entries, and crash cleanup only
       targets entries belonging to the dead `crashedIncarnationId`.
    7. **Failure states**: If the watchdog itself is unavailable or fails to open a hive, entries remain
       `PendingCleanup` in the durable ledger; the next service start (or uninstall cleanup) reconciles them and
       surfaces degraded cleanup diagnostics in Event Log / `GetAgentInfo`.
  - **Verification requirement**: Assumptions `A31` and `A32` are **unverified**; bounded proof checks (`V17`,
    `M18`) must pass before this mechanism is claimed to work. The owner chose the separate cleanup service
    (OA A4); the SCM fallback (`SC_ACTION_RUN_COMMAND`), compared under Alternatives, is only a secondary safety net.

| Event | Handling |
| --- | --- |
| Service start (boot or recovery) | Open storage and partitions (D6). Increment `IncarnationId`, acquire active-service lease, and record `Running`. Reconcile the ledger for loaded hives (clearing `PendingCleanup` entries and reapplying active sessions). Enable session-change notifications, enumerate existing sessions ([WTSEnumerateSessions]), start process monitoring (with retry, H9), run the **D8.1 active-rule recovery sweep** on already-running processes for every active session (no blanket recovery snapshot exemption, `K1 Q5`), and launch needed helpers. Open the UI pipe. Report running. The SCM delivers a logon notification only if the service is fully loaded before the logon ([HandlerEx]), so enumeration is mandatory and duplicate handling is idempotent. The control handler returns at once and work runs on another thread ([HandlerEx]). |
| Logon of user U in session S ([WM_WTSSESSION_CHANGE]) | Refresh the owner of S (it may already be cached by an on-demand resolution, D5; the refresh is idempotent). Reconcile U's policies immediately (clearing any `PendingCleanup` or applying active rules, because browsers may start automatically, assumption A7). If U has an active FocusManager session, run the D8.1 sweep for S and launch the helper. Process events that arrive before this notification are handled by on-demand resolution, not ignored. |
| Lock or unlock | No change. |
| Console or remote disconnect and reconnect | Processes in a disconnected session keep running, so enforcement and the helper continue; nothing is recreated. UI clients reconnect on demand. |
| Fast user switching | Each session is enforced strictly with its own owner's active state (D5, `K1 Q3`, `K1 Q15`). |
| Logoff | Mark S as ending so that no helper is relaunched, then drop the cached owner. If U's FocusManager session remains active, policies stay recorded in the ledger for next logon; if U's session ended or service stopped while unloaded, `PendingCleanup` is cleared at next logon. |
| UI start, exit or restart | Enforcement does not need the UI; closing/hiding the UI leaves enforcement running (`K1 Q4`) and never forces reopening (`K1 Q7`). Enabled blocking notifications continue via the closed-UI path (`K1 Q6`, T068). After any IPC failure the UI retries with backoff, shows "unknown" or the typed refusal/version state (`SM-007`, `K1 Q9`), and refreshes all state after reconnecting. |
| Helper crash or termination | Technical degraded state (`K1 Q10`): relaunch with backoff, report `helperUnavailable`, log. No punitive reaction. |
| Service crash or forced termination | `FocusManager.CleanupWatchdog` detects process exit (D8.2). If SCM restarts the service within `T_grace`, the new `IncarnationId` takes the lease, aborts stale watchdog cleanup, reconciles the ledger, and runs the D8.1 active-rule recovery sweep (no recovery snapshot exemption, `K1 Q5`). Old helpers exit when their pipe breaks and new ones are launched. If the service stays down, the watchdog clears all ongoing ledger-tracked restrictions for `crashedIncarnationId` within bounded latency (`K1 Q16` follow-up). |
| Controlled service stop (administrator, update) | Verify allowed-exit / protection-level conditions (`K1 Q4`, `K1 Q16`, M7/T034). Once permitted to stop: stop accepting IPC, close helper pipes so helpers exit, stop process monitoring, **clear all ongoing ledger-tracked restrictions** for loaded hives (marking unloaded hives `PendingCleanup`), write `ExitMode = CleanStop`, flush storage, report stopped with exit code 0 (`K1 Q16(b)`). |
| Shutdown or reboot during a session | Within the shutdown limit of about 20 seconds ([HandlerEx]), without preshutdown handling: close helper pipes, stop monitoring, flush storage while keeping persisted active-session state so `SM-002` + `D8.1` restores enforcement before logon at next boot. |
| FocusManager session start (fresh) | Persist the intent, start monitoring (bounded retry, H9), run the D8.1 sweep so forbidden applications that are already open are closed immediately (OA A6; no pre-start snapshot and no start exemption), apply policies for the associated session through the ledger (saving prior policies, N1), launch helper. |
| FocusManager session end | Verify `PROT-001`–`PROT-006` check in the service. Persist the intent, stop the process monitor when no session needs it, end the owner's helper (it exits when its pipe is closed, D3), clear only that session/profile's removed restrictions through the ledger (recomputing any remaining active profiles under `PRF-005`). If the owner's hive is not loaded, the entry stays `PendingCleanup` and is cleared at the next logon. |
| Fatal error | Log, then exit with a non-zero code so that SCM recovery (and D8.2 watchdog if recovery fails) runs. |
| Permitted uninstall (`K1 Q13`) | Offer explicit choice to retain user settings vs full removal (no implicit default selected). In **both** paths, run the elevated cleanup command to clear every ledger entry (loaded hives directly; unloaded hives handled or reported by T079), stop and delete the service (and watchdog), and remove binaries. Delete `%ProgramData%\FocusManager` user data only when full removal is chosen (following D6 R7: no path-based recursive delete that could cross a reparse point). |

Ordering constraints:

1. Storage and the ledger are reconciled before the UI pipe accepts requests.
2. Session-change notifications are enabled before existing sessions are enumerated; duplicates are harmless.
3. A session change is persisted before it is applied, so reconciliation after a crash converges.
4. At logon, policies are reconciled before the helper is launched.
5. On service start/recovery, process monitoring starts before or overlapping with the D8.1 active-rule recovery
   sweep (no blanket recovery snapshot exemption, `K1 Q5`). A fresh session start follows the same order (OA A6);
   no snapshot is taken.
6. A helper never outlives its service connection.
7. Cleanup never depends on the UI. Controlled stop removes all ongoing restrictions (`K1 Q16(b)`); independent
   watchdog cleanup removes ongoing restrictions on crash/forced termination (`K1 Q16` follow-up).
8. The owner of a session is resolved on demand before a process event from that session is classified (D5).
   A process event may therefore be evaluated before the logon notification for its session, and the later
   notification only refreshes the cached owner. Without this rule, a session with an unknown owner would fail
   open during the SM-002/`K1 Q5` window; if resolution still fails after bounded retry, the service never
   terminates speculatively and reports `unavailable`.
9. Incarnation/lease ordering (D8.2): crash cleanup only clears ledger entries with
   `IncarnationId <= crashedIncarnationId` when no live service with a newer `IncarnationId` holds the active
   lease, preventing stale cleanup from erasing newly recovered rules or another session's restrictions.

### D9. Contract additions and ownership

| Change | Location | Delivered by | Needed before |
| --- | --- | --- | --- |
| Envelope `protocolVersion` (absent means 1) with compatibility rules. Additive optional fields are compatible; removals or semantic changes raise the major version. Unknown fields are ignored, and unknown commands return `UnknownCommand`. | `contracts/` JSON Schema, `contracts/README.md` | **T047** (depends on T005). T005 is not extended. | T017, T051 |
| `GetAgentInfo`: agent version, supported protocol range, platform, capabilities | same | Schema and types: T047. Server implementation: T051 (S4). | T017 (schema); T051 |
| `errorCode`: `InvalidRequest`, `UnknownCommand`, `UnsupportedProtocolVersion`, `Unauthorized`, `Unavailable`, `Internal`; the `error` text is sanitized | same | Schema and types: T047. Sanitizing server code: T051. (`K1 Q9`: UI distinguishes unavailable agent, incompatible version, and authorization failure.) | T017, T051 |
| Status: whether the caller's session is enforced (`sessionEnforced`); truthful per-category state for `applications`, `folders`, and `sites` (`active`, `inactive`, `unavailable`, `helperUnavailable`) | same | Schema: T047 (unblocked by `K1 Q9`/`Q16(a)`; internal codes need not become user-facing labels). Values produced by T048–T052. | T017 indicator, T018 |
| Reserved framing for events: `kind` (response or event) and `requestId` | same | T047 (schema only) | T014 |
| Subscription and events (`SessionStateChanged`, `EnforcementStatusChanged`, `Blocked`) | same | T014 (UI channel & setting); T068 (closed-UI delivery via session helper under `K1 Q6` without duplicate notifications when UI is open) | T014 UI, T068 |
| Helper protocol, versioned, C# only, because both ends ship together (extensible for `ShowBlockedNotification` in T068) | `src/Windows/FocusManager.Contracts` (or `contracts/windows-helper/` if the owner wants schema-first) | T049 (S2); notification command added in T068 | T052 (S5), T068 |
| Transport limits: maximum message size, deadlines, connection model | `contracts/README.md` | T047 (documents); T051 enforces | all consumers |

Compatibility checks (T047, building on the T005 validation test): schema validation of agent output, rejection of an unsupported major version,
tolerance of unknown fields in both directions, and the WinUI client, which sends no version, until T018.

### D10. Tray ownership in console and service mode (T056 proposal)

Until T016 removes it, the agent keeps its WinForms tray in console mode. The service host (T052, S5) must not
start that tray in session 0 (H3; [Interactive Services]: a LocalSystem service should not create a window on the
interactive desktop). Console mode is otherwise unchanged; the one deliberate difference is a console agent in
session 0, which gets no tray (table below). This section states how that is done and checked. It does not change the final owner of the
tray (the Tauri UI, T017), the meaning of tray Exit (owner answer K1 Q4: closing or hiding the UI leaves
enforcement running; T016 applies it) or the single-icon acceptance (M13, T016).

**Trace of the current startup** (working tree checked 2026-11-19; uncommitted T001/T002 edits may move lines):

| Step | Source | Effect |
| --- | --- | --- |
| Host build | `Program.cs:15-20`, `:58-59` | Generic host and `host.Run()`. There is no `AddWindowsService` and no notion of a host mode. |
| Registration | `Program.cs:53`; `:34` | `TrayHost` is a singleton in every run. `SilentNotifier` is the registered `INotifier`; `TrayNotifier` is not registered anywhere. |
| Construction | `AgentHostedService.cs:42-69` | The hosted service depends on the concrete `TrayHost` and subscribes to its `StudyModeToggleRequested` and `ExitRequested` events (`:67-68`). |
| Start | `AgentHostedService.cs:71-94`, call at `:76` | `StartAsync` calls `_trayHost.Start(...)` unconditionally, after reading the persisted study-mode flag (`:75`), before enabling study mode (`:78-88`) and before the IPC loop starts (`:92-93`). |
| Message loop | `TrayHost.cs:22-43`, `:124-166` | `Start` creates a background STA thread named `FocusManager.TrayHost` (`:34-41`). That thread creates a WinForms synchronization context (`:128-132`), an `ApplicationContext` (`:134`), a context menu, a `NotifyIcon` (`:148-154`) and runs `Application.Run` (`:166`). The loop is not on the host's main thread: `StartAsync` starts it, so any host that calls `StartAsync` starts it. |
| Later coupling | `AgentHostedService.cs:90`, `:249`, `:393` (`SetStudyModeState`); `:110` (`Stop`); `:384-395` (tray toggle); `:397-400` (tray Exit calls `StopApplication`) | Tray state follows study mode, and a tray command can stop the host. |
| Project | `FocusManager.Agent.csproj:4` | `UseWindowsForms` is true. The agent is a Worker SDK project. |

Consequence for a service host, from reading the source and not from a run: if S5 added `AddWindowsService` and
nothing else, `StartAsync` would run under the SCM and start the tray thread in session 0. What WinForms and
`NotifyIcon` do in a non-interactive session was not observed (A27). The design does not depend on that: it keeps
the call from happening.

**Proposal.**

1. One explicit host mode, decided once. `Program.cs` computes `AgentHostMode` (`Console` or `Service`) before it
   registers services. The decision is a pure function of two inputs, so it can be tested without a service:
   `WindowsServiceHelpers.IsWindowsService()` ([IsWindowsService]) and the process session ID (already read at
   `AppEnforcer.cs:12`).

   | `IsWindowsService` | Session ID | Mode | Tray |
   | --- | --- | --- | --- |
   | true | any | `Service` | none |
   | false | 0 | `Console` | none; a warning is logged, because a console agent in session 0 is the H1 situation and has no visible desktop |
   | false | 1 or higher | `Console` | `TrayHost`, as today |

   `Environment.UserInteractive` is `false` for a process that runs without a user interface ([UserInteractive]),
   but it is not an input: the rule rests on the two inputs of the table, and T052 may log the property.
   `AddWindowsService` is documented as "context aware" and activates only when the process runs as a Windows
   service ([AddWindowsService]), so T052 can call it in both modes. The explicit mode, not that call, decides the
   tray, so that the tray stays absent even if detection and registration ever disagree (A28).
2. A seam instead of a concrete class. `AgentHostedService` depends on a small interface (working name
   `IAgentTray`: `Start(bool)`, `Stop()`, `SetStudyModeState(bool)` and the two events). `TrayHost` implements it
   without a change of behavior. `NullAgentTray` (no thread, no window, never raises an event) implements it for
   service mode. `Program.cs`, through a registration helper that tests can call, registers exactly one of them:
   `TrayHost` in `Console` mode with the tray enabled, `NullAgentTray` otherwise. In service mode `TrayHost` is
   never registered or constructed and no WinForms type is touched (A29). This is a behavior-preserving refactor of
   console mode in sessions other than 0 (AGENTS.md): the order of calls in `StartAsync` and `StopAsync` stays as
   traced above. The console-only registrations (`TrayHost` and anything else that names a WinForms type) live in
   a separate method marked `[MethodImpl(MethodImplOptions.NoInlining)]`, called only from the `Console` branch.
   Reason: if `AddSingleton<TrayHost>()` stayed in the body of the method that also runs the service path, the
   runtime could load `TrayHost`, and with it `System.Windows.Forms`, when it compiles that method, even though the
   branch never executes. Which of these happens is not observed (A29). The evidence for "no
   `System.Windows.Forms` module loaded in the service process" is M15 (the module list of the service process),
   not V14: the test process may load the assembly for other reasons.
3. No other path to the tray. `TrayNotifier` stays unregistered and `SilentNotifier` stays the `INotifier`; showing
   blocking notifications while the UI is closed (K1 Q6) is a separate user-session path owned by T068 (coordinating with T014/T016). T052 adds no
   code that constructs `TrayHost` in service mode. As a required second layer, independent of the registration
   code, `TrayHost.Start` refuses to run in session 0 (session ID through an injectable provider; it does nothing
   and logs), so that a future registration of `TrayNotifier` or of `TrayHost` by T014 or by a test host cannot
   start a message loop there. T052 delivers this with a unit test (V14).
4. Service-mode behavior. Study mode changes only through IPC, there is no tray Exit command, and the host stops
   only through the SCM (D8).
5. Coexistence. A console agent and the service must not both enforce. The first-instance pipe option of D4
   (delivered by T051, on which T052 depends) makes a second pipe server fail to start; T052 defines that the
   console agent then exits with a non-zero code and that the scripts report an installed service (H11). The
   reverse cases are service-side: the service starts while a console agent holds the pipe name, or a standard user
   process holds it before the service starts (squatting). Proposed behavior: the service does not serve on a
   non-first instance and does not stop enforcing because of it, since enforcement does not depend on the IPC
   endpoint (architecture rule 5); it logs the cause with rate limiting, retries creating the first instance with
   backoff, and has no client-visible state until it succeeds. Whether a persistent failure should instead end the
   process with a non-zero code (D8, fatal error) is a detail for T051/T052 to settle with the D4 pipe
   descriptor; it needs no owner decision unless it changes what a user sees. The client-side owner check of D4
   protects clients only.
6. What T016 still owns: removing `TrayHost`, `TrayNotifier`, `UseWindowsForms` and, if nothing else uses them,
   the tray interface, `NullAgentTray`, the host-mode seam and the console-only registration method; the handoff of
   the tray to the Tauri UI; the single-icon acceptance (M13); applying the Exit semantics; and re-running M15 on
   the final build (M16 is an S5/T052 console-tray check superseded once T016 removes the agent tray). Two
   transitional states follow and are deliberate: between T052 and T016 a service-mode agent has no tray (the WinUI
   app or the Tauri UI is the control surface), and between T017 and T016 a console-mode agent can show its own
   icon beside the Tauri one.
7. Test seams (T052 scope). `AgentHostedService` today takes sealed concrete classes (`ProcessStartMonitor`,
   `ExplorerMonitor`, `AppEnforcer`, `FolderEnforcer`, `SiteEnforcer`, `SessionSnapshotService`;
   `AgentHostedService.cs:42-52`), and `StartAsync` has side effects that a test must never cause: with the
   persisted flag false it calls `SiteEnforcer.ClearAsync` (`AgentHostedService.cs:87`, `SiteEnforcer.cs:31-34`),
   which deletes the Chrome policy keys under `Registry.CurrentUser` (`ChromePolicyRegistry.cs:71`), and it always
   starts `RunIpcLoopAsync` (`AgentHostedService.cs:93`) on the fixed pipe name `FocusManager.Agent.Pipe`
   (`IpcProtocol.cs:6`). Today's pipe has no first-instance option (H4), so a test host would register a second
   server instance beside a live agent of the owner and could answer that agent's UI requests. V14 and V15
   therefore need seams, which T052 adds as behavior-preserving changes before it writes those tests: interfaces
   for the monitors and enforcers used by `AgentHostedService` (or an injectable composition that supplies them);
   an injectable pipe name, or an IPC-loop factory that tests replace with a no-op; an injectable registry root
   and policy path for `ChromePolicyRegistry` (T048's injected registry root for V5 is the same seam, reused if
   T048 delivered it, otherwise added here); and the tray interface of item 2. Rule: no V14 or V15 test starts the
   real IPC loop, the WMI watcher or `ExplorerMonitor`, touches `HKCU`, or opens the real pipe name; a test that
   needs any of these is an M check on a VM. V15 is a characterization test. Because the current constructor takes
   concrete classes it cannot be compiled against the code as it is now, so the order is: (1) extract the
   interfaces mechanically with no other change; (2) write V15 against that unchanged behavior with fakes and see
   it pass; (3) only then add host mode, `AddWindowsService` and the registration helper, keeping V15 green. No
   source file in `tests/` references `AgentHostedService`, `TrayHost`, `AddHostedService` or `Host.Create`
   (searched 2026-11-19), so "existing Agent tests pass unchanged" is not evidence that console mode is
   preserved; V15 and M16 are.

**Checks** (assigned in T052): V14 for the decision table and the composition; V15 for the order of calls and the
events in console mode; M15 for a service session; M16 for console mode. Limits: no run has observed WinForms in
session 0; a composition test shows what is registered, not what Windows does and not whether
`System.Windows.Forms` is loaded in the service process (M15 shows that); the window probe of M15 is manual
and needs a positive control (it must find the tray's windows in console mode before its empty result in service
mode means anything).

## Alternatives

In the tables below, "(proposed)" marks the option that this design chose, as originally written. The owner accepted the design on 2026-12-16 under the R1 condition.

### Service account

| Option | Assessment |
| --- | --- |
| LocalSystem (proposed) | Only option with `SE_TCB_NAME` for `WTSQueryUserToken`; has every local right needed. Largest blast radius, reduced by D2, D4 and D6. |
| LocalService or NetworkService | Not administrators: cannot terminate other users' processes, cannot write other users' or machine policies, and (per WIN-001) cannot use the WMI trace. No `SE_TCB_NAME`, so no helper launch (assumption A19). Rejected. |
| Virtual account `NT SERVICE\FocusManager` | Same rights as LocalService plus a service SID. Would need administrator membership and still lacks `SE_TCB_NAME` (assumption A19). Rejected. |
| Dedicated local account | Password management, an account visible to the user, no `SE_TCB_NAME` by default (assumption A19). Rejected. |
| Elevated logon task instead of a service | Does not meet WIN-010; any user who can elevate can end it. Rejected. |
| Privileged core plus an unprivileged front service | Smaller IPC attack surface, but an extra process and hop. Deferred to the M7 threat review. |

### Helper placement

| Option | Assessment |
| --- | --- |
| Separate helper started by the service with `CreateProcessAsUser` (proposed) | Documented pattern ([Interactive Services]). The service controls start, stop, relaunch and a per-session channel. Requires LocalSystem and one more project. |
| Explorer COM inside the Tauri UI process | No extra process, but folder blocking would stop whenever the UI is closed, contradicting architecture rule 5 and ADR-0007. `ExplorerInterop` and `FolderEnforcer` would be rewritten in Rust, with a risk of behavior drift. Rejected. |
| Helper started from `HKEY_LOCAL_MACHINE\...\Run` | Documented for multi-user systems ([Interactive Services]) and needs no `SE_TCB_NAME`. Starts only at logon, cannot be relaunched by the service or started mid-session, and users may be able to disable startup entries (assumption A17). Fallback if `CreateProcessAsUser` proves unusable, for example because of packaging. |
| Scheduled task at logon | Can restart on failure, but adds persistent configuration and still cannot be started by the service on demand. Rejected. |
| Cross-session COM from the service | Undocumented for shell windows; a LocalSystem process calling objects owned by a user session is an elevation-of-privilege surface. Rejected. |
| File-system minifilter driver | Behaves differently from FLD-005 (navigate back) and brings driver signing and kernel risk. Rejected for M2; M7 may revisit it. |

### Helper role

| Option | Assessment |
| --- | --- |
| Thin sensor and actuator (proposed) | Rules, decisions, suppression and notifications stay in one privileged place; the helper holds no state. Costs more local round trips per blocked folder (assumed negligible, assumption A18). |
| Local enforcer with rules pushed by the service | Fewer round trips, but rule evaluation and suppression would be duplicated in a process the user controls, and status would be split. Rejected. |

### IPC endpoint and caller identity

| Option | Assessment |
| --- | --- |
| One well-known pipe with token-based authorization (proposed) | Stable name for T017 and the WinUI client. Separation is enforced by service code from the caller's token; requests never carry identity. |
| Per-session UI pipes with a logon-SID DACL | The operating system enforces separation ([Named pipe security], [Interactive Services]). Needs dynamic pipe creation; the client derives the name from its session ID. Used for the helper; a possible later hardening of the UI pipe. |
| `PipeOptions.CurrentUserOnly` | Requires the same user and elevation level at both ends ([PipeOptions]), which is impossible between LocalSystem and a user. Rejected. |
| RPC, ALPC or a COM server | Richer security callbacks, but a poor fit for Rust/TypeScript and for Linux parity (ADR-0007 uses a named pipe and a Unix socket). Rejected. |
| Localhost TCP or HTTP | No operating-system caller identity. Rejected. |

### Storage location

| Option | Assessment |
| --- | --- |
| Service-owned per-user partitions under `%ProgramData%` (proposed) | Cannot be edited by the user, is available while users are logged off, and needs no LocalSystem access to user files. Needs a migration decision (Q11). |
| User profile path (the T002 default) | Resolvable only with the user's token and a loaded hive ([SHGetKnownFolderPath]). Editable by the user, and LocalSystem would operate on files in a user-controlled directory. Rejected for service mode. |
| One shared database for all users | Simpler, but mixes users' data and decides multi-user behavior (Q2). Not proposed. |
| Data held by the UI | Contradicts architecture rule 5. Rejected. |

### Session ownership rule

| Option | Assessment |
| --- | --- |
| Rules of the session owner (proposed) | Keeps WIN-003 and the session-based check at `AppEnforcer.cs:101`, including `runas` and processes started with other credentials. |
| Rules of the process's user | A process started as another account would escape the rules. Rejected. |
| Console session only (`WTSGetActiveConsoleSessionId`) | Wrong with fast user switching and Remote Desktop. Rejected. |
| Every session on the machine | A product decision (Q3). Not proposed. |

### Site-policy target

| Option | Assessment |
| --- | --- |
| The owner's hive (`RegOpenCurrentUser` / `HKEY_USERS\<SID>`) with multi-session detection (selected by the owner, R1; D7.1 Option A) | Matches WIN-005 and `K1 Q15` across different Windows accounts. Does **not** isolate two simultaneous active sessions of the *same* Windows account; `G-ISO-1` is resolved for this option; assumption A33 is verified by M19. |
| Per-session local proxy or WFP callout (D7.1 Option C) | Capable of true per-session isolation even for simultaneous same-user sessions, but adds major TLS/SNI, VPN/certificate, and kernel/driver complexity. Unverified; not pursued, because the owner chose Option A (R1); it would need a separate ADR and a new owner decision. |
| Machine-wide `HKLM` policies (historical I5 proposal) | **Excluded by `K1 Q15`**: applies to every OS user and breaks session isolation. Historical only; not proposed for M2 or M7. |

### Independent crash-cleanup mechanism (`K1 Q16` follow-up)

| Option | Assessment |
| --- | --- |
| Separate minimal LocalSystem watchdog service (`FocusManager.CleanupWatchdog`, selected by OA A4 in D8.2) | Holds a wait handle on `FocusManager.Agent` (or uses `NotifyServiceStatusChange`) and cleans up ledger entries for `crashedIncarnationId` after `T_grace` if no newer incarnation takes the active lease (A31, A32). Works even when SCM restart is disabled or exhausted, and regardless of whether a user session helper is running. Adds a second lightweight service; requires bounded proof (`V17`, `M18`). |
| SCM `SERVICE_CONFIG_FAILURE_ACTIONS` with `SC_ACTION_RUN_COMMAND` | Built into SCM without a second long-running service, but each failure slot executes only one action (restarting vs running cleanup), and it does not run if the service is stopped/killed while recovery actions are disabled or reset. Useful as a secondary safety net, not sufficient alone when immediate cleanup is required after recovery stops. |
| Session-helper-initiated cleanup on pipe disconnect | Rejected as primary mechanism: a user can kill the helper (`D3`), no helper runs for site-only blocking without folder rules or after logoff, and the helper cannot clean another user's hive or coordinate machine-wide incarnation state. |

## Consequences

- Easier: standard users can use FocusManager without elevation. Enforcement does not depend on the UI, and there
  is one privileged decision point. Users' data is isolated per OS user and cannot be edited directly, which
  PROT-004 needs. The UI can show precise failure states.
- Harder: a new project and protocol. Native interop for sessions, tokens, `CreateProcessAsUser` and security
  descriptors in `FocusManager.Platform.Windows`. LocalSystem code is a high-value target and needs the
  independent review that the orchestration policy recommends for privileged IPC. Development needs an elevated
  install step, and many checks are manual on real Windows sessions; a virtual machine is recommended.
- Specification updates before implementation (if the service route is confirmed, R1), each made by the step that changes the behavior:
  - WIN-001: source of privilege.
  - WIN-002: principals.
  - WIN-003: definition of "other sessions" and the exemption list.
  - WIN-006: storage location note.
  - WIN-007: tray ownership and Exit.
  - WIN-008: script behavior.
  - WIN-010: status and its existing question (amended by R1: a service only if T157 shows it is needed).
  - SM-007: UI states, if Q9 or Q16 ask for them.
- `docs/architecture/README.md` is not changed by this record. If the service route is confirmed (R1), S2 (T049) adds `FocusManager.SessionHelper`, which references
  `FocusManager.Platform.Windows` and `FocusManager.Contracts`, and states that folder blocking on Windows needs
  the helper in the user's session.
- Implementation sequence (applies if the service route is confirmed, R1). Each step keeps the agent runnable, so S1–S4 can be verified in console mode
  with `Start-FocusManager.cmd` before S5 changes the host. The steps are planned as tasks T047–T052 and T016
  (planned; the service tasks start only after T157 has reported to the owner, R1):
  - D9 contract: **T047** (schema, rules, types; before T017 and S4).
  - S1, **T048**: session-aware targeting (D5 ownership and on-demand owner resolution; D7 application filter,
    policy target and ledger port, monitor retry, self-exemption).
  - S2, **T049**: session helper (new project, helper protocol, session-routed navigator, console-mode launch).
  - S3, **T050**: service-owned storage (D6, including the safe creation and opening of the data tree, the answer
    to Q11 and the durable ledger implementation).
  - S4, **T051**: IPC hardening and authorization (D4 server side, D5, error codes, `GetAgentInfo`).
  - S5, **T052**: service host (D2, D3 launch and supervision, D8, scripts, recovery, privilege list,
    client-side server verification, and the host mode that keeps the console tray out of session 0, D10).
  - S6, **T016**: tray handoff (remove WinForms and `TrayHost` after T017 provides the Tauri tray; needs Q4).
    T016 keeps S6 as its own bounded scope and is the end-to-end acceptance gate for the whole chain, so S1–S5
    plus the D9 contract are the six child tasks.
- Ordering and overlap (a proposal; the main agent integrates it into `ROADMAP.md`). "Depends" means accepted
  first (TASK_FORMAT). "Sequential" means no dependency edge, but the declared `area` patterns overlap, so the
  tasks must not be edited in parallel.

  | Tasks | Relationship | Overlapping area | Resolution |
  | --- | --- | --- | --- |
  | T005 → T047 | T047 depends on T005 | `contracts/**`, `src/Windows/FocusManager.Contracts/**` | T047 builds on T005's schema and generation command. T005 is not changed. |
  | T047 → T017 | T017 depends on T047 (planning change recorded in T017) | none (`src/Desktop/**` vs `contracts/**`) | T017 consumes `protocolVersion`, `GetAgentInfo`, `errorCode`. Until T051, T017 verifies these against a schema-conformant fake; the real-agent check is in T016's gate. |
  | T047 → T051 | T051 depends on T047 | Contracts project | Server code follows the schema. |
  | T003 → T048 | T048 depends on T003 | `src/Windows/FocusManager.Agent/**`, `src/Shared/FocusManager.Core/**` | S1 builds on the shared controller and ports. |
  | T013 → T048 | T048 depends on T013 | `ChromePolicyRegistry`, `SiteEnforcer`, `src/Windows/FocusManager.Platform.Windows/**` | T013 generalizes the browser list first; S1 then retargets the hive and records the ledger for every listed browser. Reversing the order would need the ledger to take a browser-key abstraction first. Proposal; T013 is not edited by this planning. |
  | T003, T005, T013 (no edge between them) | Sequential | `AgentHostedService.cs`, `src/Windows/FocusManager.Agent/**`, `tests/Windows/**` | Run one at a time. T005 is the only one ready now (T003 waits for T001, T013 for T012). |
  | T048, T049, T050, T051, T052 | Sequential in step order | `Agent/**`, `Platform.Windows/**`, `tests/Windows/**` | One at a time in the order S1, S2, S3, S4, S5. Real dependency edges: T049←T048, T050←T002 and T048, T051←T047, T048 and T050, T052←T049, T050 and T051. S2 and S3 have no edge between them but stay sequential. |
  | T002 → T050 | T050 depends on T002 | `src/Shared/FocusManager.Persistence.Sqlite/**`, `Program.cs` | T002 is in `review`, so T050 stays `planned` until T002 is accepted or continuation is explicitly authorized. |
  | T017 and T048–T050 | May overlap in time | none | Different trees. T017 does not need the service. |
  | T052 → T016 | T016 depends on T052 (and on T047–T051, T017, T003) | `Agent/Program.cs`, `FocusManager.Agent.csproj`, `AgentHostedService.cs`, `tests/Windows/FocusManager.Agent.Tests/**` | T016 removes the tray after the service host exists. |
  | T016 → T014 | T014 depends on T016 and T017 (existing) | `contracts/**`, `Agent/**`, `src/Desktop/**` | T014 adds subscription and events on the T047 framing. |
  | T016 → T018 | T018 depends on T016 (existing) | `scripts/windows/**`, `Start-FocusManager.cmd`, `docs/spec/platforms/windows.md` | Resolved by dependency ancestry (T018 → T016 → T052). T018 is not edited by this planning. |
  | T052 → T041 | T041 comes later (M12) | `scripts/windows/**` (installer, uninstall) | T041 plans packaging after the dev scripts of T052 exist. |
  | T034 | Later (M7) | none now | Owns protection of the service and helper (Q10, PROT-001–PROT-008). |

  The existing dependency graph stays acyclic: T047→{T005, T027}; T048→{T003, T013, T027}; T049→{T048, T027};
  T050→{T002, T048, T027}; T051→{T047, T048, T050, T027}; T052→{T049, T050, T051, T027};
  T017→{T005, T047}; T016→{T027, T003, T017, T047–T052}; T014→{T016, T017}; T018→{T017, T016, T012, T022}.
- Other tasks:
  - T005 is not extended: it is `ready` and excludes format changes, and D9 depends on this ADR. T047 delivers D9.
  - T003 keeps the session controller instantiable per OS-user partition, with site and folder ports keyed by
    their target (note added in T003).
  - T017 depends on T047; it adds server verification and IPC from the Rust core only; its in-session checks
    depend on the H8 exemption.
  - T014 depends on the event framing from T047 and delivers the subscription, UI notification channel, and setting;
    T068 delivers closed-UI blocking notifications (`K1 Q6`) via the session helper without duplicate delivery when
    the Tauri UI is open.
  - T013 shares `ChromePolicyRegistry` and `SiteEnforcer` with S1 and precedes it (table above).
  - T041 (and its child tasks T079 and T080) owns the installer, in-place upgrade, uninstall retain/remove choice
    (`K1 Q13`), and Store packaging (`K1 Q14`).
  - T034 owns protection of the service and helper (`PROT-001`–`PROT-008`), controlled-stop protection checks
    (`G-STOP-1`), and T059 owns optional account-switch restriction research (`PROT-012`). Machine-wide `HKLM`
    policies affecting other sessions are excluded by `K1 Q15`.
- Store: an MSIX package with services requires Windows 10 version 2004 and a restricted capability
  ([MSIX services]), while WIN-009 names version 1809. Under `K1 Q14`, a higher Store/service minimum is
  acceptable in principle, but `WIN-009` stays 1809 until T080 records actual packaging/install/update/uninstall
  evidence. Decision Q1 of 2026-12-16 then set the minimum supported Windows to Windows 10 22H2 (build 19045)
  and Windows 11, which is above the 2004 requirement, so the MSIX service requirement no longer constrains the
  minimum; the packaging choice stays with T080.
- Linux (T020): the authorization semantics carry over (partition by OS user, no client-supplied identity); the
  mechanism is Linux's own and is not verified here.

## Open Questions for the Owner

`Q1–Q16` were answered as product decisions by the owner on 2026-11-18
([decisions K1](../../spec/decisions.md#k1-windows-service-and-session-behavior) and
[L1–L6](../../spec/decisions.md#l1-profiles-default-exceptions-and-protection)) and reconciled
into this design by T058. Their historical text is preserved below with current status. `Q17`, `Q18` and the
design gates `G-ISO-1` and `G-STOP-1` were answered by OA (2026-12-14) and R1 (2026-12-16); see
[Owner decisions in force](#owner-decisions-in-force-r1-oa-q). The one open item is the question under that
section (scope of the design if T157 shows no service is needed).

| # | Requirement | Status | Question & Reconciled Disposition |
| --- | --- | --- | --- |
| Q1 | WIN-010 | **Answered (`K1 Q1`)** | One LocalSystem service serves all protection levels; service installation/running alone does not activate blocking (D1, D2, M17). |
| Q2 | WIN-002, WIN-003 | **Answered (`K1 Q2`)** | Each Windows user has separate data, profiles/settings, and sessions; no shared cross-user administration (D1, D4, D5, D6). |
| Q3 | WIN-003, PROT-012 | **Answered (`K1 Q3`)** | Account switching is an accepted protection boundary; optional user-enabled switch restriction is separate (T059, PROT-012) and must respect session isolation. |
| Q4 | WIN-007 | **Answered (`K1 Q4`)** | Closing/hiding the UI leaves enforcement running; ending a session follows its protection-level check; stopping the service is a separate lifecycle action enforcing allowed-exit conditions first (D8.2, T016). |
| Q5 | SM-002, SM-003 | **Answered (`K1 Q5`, `OA A6`)** | Service start/recovery applies active rules immediately to already-running forbidden apps as well as new launches (no blanket recovery snapshot, D8.1). Unresolved process owner uses bounded retry and never terminates speculatively (`unavailable` reported, D5). The earlier residual (whether the `SM-003` pre-start snapshot still applies to fresh starts) is closed by OA A6: no snapshot and no start exemption at any start; the boot-time refused-partition tension is closed by OA A1/A1.1. |
| Q6 | NTF-001 | **Answered (`K1 Q6`)** | Enabled blocking notifications must be delivered even when the main Tauri UI is closed (D1, D3, D9; T014 + T068 via session helper without duplicate delivery when UI is open). |
| Q7 | WIN-007, PRF-007 | **Answered (`K1 Q7`, `L1`)** | UI starts at OS login by default (disableable in settings); separately, auto-starting a new blocking session on app launch is configurable and disabled by default (uses last-used profile selection by default or explicit selection; no seeded profiles). Active-session recovery (`Q5`) is distinct. No forced UI reopening. |
| Q8 | WIN-002 | **Answered (`K1 Q8`)** | No application/API panel to view, change, or end another Windows user's data/session, including for administrators (application authorization, not a promise against OS-level admin powers; D4, D5). File-ACL aspect remains open in `Q18`. |
| Q9 | SM-007 | **Answered (`K1 Q9`)** | UI distinguishes unavailable agent, incompatible protocol version (`UnsupportedProtocolVersion`), and authorization failure (`Unauthorized`) from "unknown" (D5, D9; T047, T051). |
| Q10 | PROT-001, PROT-008 | **Answered (`K1 Q10`)** | Helper termination is a technical degraded state: relaunch with backoff and report `helperUnavailable`; no punitive or intent-based reaction (D3, D8). |
| Q11 | WIN-006, T002 | **Answered (`K1 Q11`)** | Preserve and migrate real user data across updates. Current development databases are test data and may be recreated/deleted if migration effort is disproportionate (exception does not cover future real user data; D6, T050, T079). |
| Q12 | WIN-003 | **Answered (`K1 Q12`)** | Exempt FocusManager's own verified installed components by verified full install path (never bare filename alone; D7, T048, T079). |
| Q13 | WIN-010, GEN-007 | **Answered (`K1 Q13`) — residual UI detail** | Permitted uninstall offers an explicit choice to retain settings vs full removal, cleaning up all applied restrictions/policies in both paths (D8.2, T079). Residual (`T079`): whether the uninstall UI requires an unselected explicit choice or pre-selects an option. |
| Q14 | GEN-006, WIN-009 | **Answered (`K1 Q14`; minimum set by decision Q1 of 2026-12-16)** | Higher Windows minimum for Store/service package is acceptable in principle. Decision Q1 of 2026-12-16 set the minimum to Windows 10 22H2 (build 19045) and Windows 11, above the MSIX service requirement (Windows 10 2004). The packaging choice and install/update/uninstall evidence stay with T080. |
| Q15 | WIN-005, I5 | **Answered (`K1 Q15`; `G-ISO-1` resolved by R1: option A)** | Machine-wide `HKLM` policies affecting other sessions are excluded (supersedes that part of I5). The same-user simultaneous multi-session browser-policy limitation is handled by detecting it and warning honestly (`D7.1`); M19 verifies A33. |
| Q16 | SM-007, WIN-010 | **Answered (`K1 Q16` + follow-up; `G-STOP-1` resolved by OA A4/A5)** | (a) Truthful per-category state (`applications`, `folders`, `sites`: `active`, `inactive`, `unavailable`, `helperUnavailable`) plus `sessionEnforced` (D9, T047 unblocked). (b) Controlled stop (after allowed-exit checks) and crash/forced termination both remove ongoing FocusManager restrictions, using an independent mechanism for crashes (D8.2, `G-STOP-1`, unverified assumptions A31/A32). |
| Q17 | WIN-006, WIN-010 (silent) | **Answered (`OA A1/A1.1`, 2026-12-14)** | Resolution: refuse the unsafe object, show an error and offer an explicit administrator-assisted repair that preserves displaced data where possible; valid in-memory restrictions continue during a temporary outage and changes that cannot be persisted are rejected; after a restart without recoverable rules report unavailable and offer repair; a confirmed loss releases blocking (B7). Historical question (T056): If the service finds an object of its data tree unsafe (D6, R2: unexpected owner or DACL, reparse point, extra link, unexpected entry) it refuses it, repairs nothing and reports storage `unavailable`. What then? (a) Proposal: it stays unavailable until an administrator runs an explicit repair command that moves the object aside, so nothing is deleted silently. (b) The service moves the object aside itself, which is automatic but means that the service renames an object it did not create. (c) Only documented manual steps. Also: while a partition is unavailable the service can neither load nor persist that user's rules; should an already active in-memory session keep enforcing? Consequences to weigh (D6, R1 and the refusal paragraph): the elevated install step creates the tree, so a user-precreated root makes the install fail visibly instead of the first boot after it; but if a root appears or drifts later, an unavailable partition after a reboot means no enforcement for that user until it is repaired, because an in-memory session does not survive a reboot, which is in tension with owner answer `K1 Q5` (active rules apply immediately after a start or recovery). |
| Q18 | WIN-002, PROT-004 | **Answered (`OA A2`, 2026-12-14)** | Resolution: LocalSystem and Windows administrators keep file access for maintenance; no cross-user administration in FocusManager; ordinary users stay isolated. Historical question (T056): D6 gives LocalSystem and the built-in Administrators group full control of the data tree, because administrators are inside the trust boundary and need repair and uninstall access. Owner answer `K1 Q8` promises no FocusManager panel for another user's data and no resistance to an administrator acting outside FocusManager, which is consistent with this. Is Administrators access to the files acceptable, or should the tree be LocalSystem only (an administrator could still take ownership, and repair and uninstall would be harder, `K1 Q13`)? |

### Remaining Unresolved Design Gates for Owner

The gates that stood before acceptance are all resolved. They are kept here with their resolution (the heading and
anchor are kept because other documents link to it):

1. **`Q17`**: resolved by OA A1/A1.1 (explicit administrator-assisted repair, preserve displaced data, valid in-memory
   restrictions continue, confirmed loss releases blocking). The repair command itself is delivered by T050/T052.
2. **`Q18`**: resolved by OA A2 (LocalSystem and Administrators keep file access for maintenance).
3. **`G-ISO-1` (D7.1, `K1 Q15`)**: resolved by R1, option A (per-user browser policies, detect and warn honestly when the
   same account is open in two sessions). Assumption A33 is still verified by M19.
4. **`G-STOP-1` (D8.2, `K1 Q4`/`Q16`)**: resolved by OA A4 (separate lightweight cleanup service; bounded proof `V17`/`M18`,
   A31/A32 still required) and OA A5 (normal stop refused while any strict session is active; details in ADR-0013).
5. **`SM-003` vs `K1 Q5`**: resolved by OA A6 (no start exemption or snapshot at any start, D8.1).
6. **Downstream packaging residuals (do not block the design)**: `K1 Q13` uninstall dialog default selection (`T079`)
   and the packaging choice for the Store (`T080`); the minimum Windows is set by decision Q1 (Windows 10 22H2).
7. **R1 condition**: the T157 result decides whether the service design is implemented. The scope question under
   [Owner decisions in force](#owner-decisions-in-force-r1-oa-q) is open until then.

## Verification Plan

A successful build or unit-test run is not evidence of session-0 behavior, reboot recovery or access isolation.
Those need the manual checks below on Windows; record the Windows build and the accounts used.

Automated checks run on Windows with `dotnet test FocusManager.Windows.slnf`, except where noted.

| # | Check | Step |
| --- | --- | --- |
| V1 | The pipe security descriptor has the expected owner and ACEs, no create-instance right for anyone but LocalSystem, a NETWORK deny and a medium label | S4 |
| V2 | Authorization decisions for synthetic callers: the user, another user, an administrator, network, low integrity, AppContainer, session 0, failed impersonation | S4 |
| V3 | Framing: oversized request, stalled client, concurrent clients, error codes without exception text | S4 |
| V4 | Application filtering by session with a fake owner resolver; the event's `SessionID` is used | S1 |
| V5 | Policy writer against an injected registry root; ledger order and reconciliation after a simulated crash at each step | S1 |
| V6 | Monitor start retry and reported state | S1 |
| V7 | Helper protocol: versions, unknown messages, size limits, session routing, helper exit on disconnect | S2 |
| V8 | Lifecycle decisions for synthetic session events: logon, logoff, disconnect, reconnect, duplicates, enumeration at start | S5 |
| V9 | Contract schema validation and compatibility, including the WinUI client without a version | T047 |
| V10 | Storage partitions are isolated, and their path is outside every user profile | S3 |
| V11 | Optional integration test: a low-integrity child process cannot open the pipe; a medium-integrity process in the same session can | S4 |
| V12 | Owner-resolution race (D5, ordering constraint 8), with a fake resolver and synthetic events: a process event whose `SessionID` is not cached arrives before the logon notification and is evaluated with the owner's rules; a session with no user and session 0 are not enforced; a resolver failure is retried boundedly, the process is not terminated speculatively (`K1 Q5`), and `unavailable` is reported; a later logon notification for the same session changes nothing | S1 |
| V13 | Adversarial checks of the data tree, DT1–DT14 in D6 with the sub-rows DT1b, DT3b, DT8b, DT11b and DT13b, and the per-control sensitivity rule of DT14 against a "reset the root ACL only" double. The integration rows run elevated or in the VM (D6, "Elevation"); the Result records the elevation state of each run | S3 |
| V14 | Host mode and composition (D10), using the seams of D10 item 7 and no real IPC loop, WMI watcher or `HKCU` access: the decision table for every row; a registration test per mode with fake monitors, enforcers and store, where `Service` mode never registers or constructs `TrayHost`, does not register `TrayNotifier`, `IAgentTray` resolves to `NullAgentTray`, and starting and stopping `AgentHostedService` raises no tray event; `Console` mode resolves `TrayHost`; re-adding the `TrayHost` registration to service mode in a disposable copy makes the test fail; `TrayHost.Start` does nothing when the injected session provider returns 0. V14 does not claim anything about whether `System.Windows.Forms` is loaded; M15 does | S5 |
| V15 | Console mode preserved (D10), a characterization test written against the unchanged behavior after the mechanical interface extraction and before any other T052 change (D10 item 7), with a recording fake `IAgentTray` and fakes for monitors, enforcers, store and IPC loop: `StartAsync` calls `Start` with the persisted flag before study mode is enabled and `SetStudyModeState` after it; an IPC study-mode change calls `SetStudyModeState`; a raised toggle event changes the persisted state; a raised `ExitRequested` calls `StopApplication`; `StopAsync` unsubscribes and calls `Stop`. The expected sequence is the trace of D10. The existing Agent tests do not reference these types and are not evidence | S5 |
| V16 | Active-rule recovery sweep (D8.1, `K1 Q5`, `K1 Q12`, `L6`): with a fake process enumerator and session-owner resolver, already-running forbidden applications in an active session are terminated on service start/recovery (no blanket recovery snapshot exemption); verified FocusManager install-path components and Protected System Components are exempt, while a renamed executable with a FocusManager filename outside the install path is not exempt; an unresolved session owner retries boundedly, never terminates speculatively, and reports `unavailable` | S1 |
| V17 | Independent crash-cleanup and incarnation race logic (D8.2, `K1 Q16`): with a fake durable ledger and lease, a crash with no recovery clears only ledger entries with `IncarnationId <= crashedIncarnationId` for loaded hives and marks unloaded hives `PendingCleanup`; a rapid recovery where `IncarnationId_new > crashedIncarnationId` holds the active lease causes stale cleanup to abort without erasing newly recovered rules; session A cleanup never modifies session B's ledger entries | S5 |

Manual checks need a Windows virtual machine with one standard and one administrator account.

| # | Check | Step |
| --- | --- | --- |
| M1 | After the install script: `sc qc` shows LocalSystem, automatic start, a quoted image path and the WMI dependency; `sc qfailure` and `sc qfailureflag` show recovery; `icacls` shows that users cannot write the install and data directories | S5 |
| M2 | Standard user: the UI connects and starts a session; a new forbidden application is terminated; folder navigation is corrected by the helper; the site policy exists under `HKEY_USERS\<SID>` and the browser enforces it | S5 |
| M3 | Administrator with a non-elevated UI: same as M2 | S5 |
| M4 | A second local user (fast user switching) cannot read or change the first user's data; the first user's rules and browser policies do not apply in the second user's session (`K1 Q2`, `K1 Q3`, `K1 Q8`, `K1 Q15`) | S5 |
| M5 | Opening `\\<computer name>\pipe\FocusManager.Agent.Pipe` is rejected | S4 |
| M6 | Logoff during a session leaves the service running; after logon the helper is relaunched and blocking resumes without user action | S5 |
| M7 | Reboot during a session: the service runs before logon and blocks after logon; already-running or auto-started forbidden applications are terminated by the D8.1 active-rule recovery sweep (`K1 Q5`), while FocusManager's own verified UI and helper are not terminated (`K1 Q12`, H8); the logon race of D5 is recorded | S5 |
| M8 | Ending the helper process leads to a relaunch; the degraded state (`helperUnavailable`) is visible meanwhile (`K1 Q10`) | S5 |
| M9 | Killing the service process as an administrator with SCM recovery enabled leads to an SCM restart, restored state with D8.1 recovery sweep (stale crash cleanup does not erase recovered rules), and no duplicate helpers | S5 |
| M10 | Lock, unlock, user switching and Remote Desktop where available: enforcement continues and the UI reconnects | S5 |
| M11 | No FocusManager window, tray icon or `explorer.exe` runs in session 0 (session column of `Get-Process`) | S5 |
| M12 | The uninstall script leaves no FocusManager policy values in loaded hives, handles or reports unloaded hives, and deletes the service (and watchdog); T079 verifies both retain-settings and full-removal paths (`K1 Q13`) | S5, T079 |
| M13 | The Tauri tray icon is the only FocusManager tray icon | S6 |
| M14 | With the reduced privilege set of D2 declared: the helper still launches in a standard-user session and an administrator session, and M1–M3 and M8 still pass. Also record `whoami /priv` (or an equivalent token query) of the service process before and after the reduction, including whether `SeBackupPrivilege` and `SeRestorePrivilege` are present and whether they are enabled (D6 R7, A30) | S5 |
| M15 | Service mode creates no window or tray (D10). On the VM run the service from the T052 scripts: the process is in session 0; the log shows `HostMode=Service` with the tray disabled; a probe created by T052 lists the top-level and message-only windows owned by the process and finds none; the module list of the service process contains no `System.Windows.Forms` assembly (the evidence for A29; V14 cannot provide it); no FocusManager tray icon appears in any user session. Positive control first: the same probe, run against a console-mode agent with its tray in a user session, must find the tray's window, otherwise an empty result proves nothing | S5 |
| M16 | Console mode keeps its tray (D10), in an isolated user session or VM and never against the owner's live data, agent, pipe or registry: the tray icon appears, the Study Mode item toggles enforcement, tray Exit stops the agent, as before the change | S5 |
| M17 | Idle service (`K1 Q1`): after installing and starting the service with no active FocusManager session, no application is terminated, no folder is redirected, and no browser policy is written | S5 |
| M18 | Controlled stop and crash/forced-termination cleanup (`K1 Q16`, D8.2): (a) controlled `sc stop` during an active session removes FocusManager browser policy values from loaded hives and ends the helper; (b) forced termination (`Stop-Process -Force` / `taskkill /F`) with SCM restart temporarily disabled triggers the independent watchdog cleanup within bounded latency (record measured seconds) and removes ongoing browser policies without resurrecting terminated apps; (c) forced termination with SCM restart enabled recovers active rules without stale cleanup wiping them (M9) | S5 |
| M19 | Session isolation and same-user multi-session probe (`K1 Q15`, `G-ISO-1`, A33): verify different-user isolation (M4) and record on the target Windows 10/11 VM edition whether two simultaneous active sessions of the *same* Windows account can be created; if so, verify detection/warning behavior and record whether `HKEY_USERS\<SID>` browser policies affect both sessions | S1 / S5 |

## Assumptions to Validate

These were not confirmed in Microsoft documentation and must be checked by the step named.

| # | Assumption | Step |
| --- | --- | --- |
| A1 | `Shell.Application` created in session 0 does not reach the Explorer windows of a user session | S2 (optional negative check) |
| A2 | ShellExecute of `explorer.exe` from LocalSystem starts an invisible LocalSystem process in session 0 | S2 (by inspection; not to be executed) |
| A3 | For a UAC administrator, `WTSQueryUserToken` returns the filtered token, so the helper runs at medium integrity | S5 |
| A4 | The session's `winsta0\default` already grants that session's logon SID, so no DACL change is needed. The `CreateProcessAsUser` documentation says the DACLs "must grant access" to the token's user or logon session and that the caller must change them (D3). That the interactive session already satisfies this is expected but not verified; M2, M3 and M14 test it, and a failure stops S5 for an owner decision | S5 |
| A5 | Whether a standard user can write their own `HKEY_CURRENT_USER\Software\Policies` browser keys | S1 |
| A6 | Whether Windows stops a privileged process from following registry links that a user created in their own hive | S1 |
| A7 | Supported browsers apply changed registry policies without a restart. Superseded by decisions E1.1 and E1.2 and the T013 live check: a browser restart applies or removes the policies, open browsers are restarted when blocking starts, and Edge is restarted when blocking ends if it still runs in the background; how long an open browser takes to pick up a change by itself is not measured | S1, T013 |
| A8 | `Win32_ProcessStartTrace` requires administrative rights (WIN-001), and the WMI service to depend on is `Winmgmt` | S5 |
| A9 | Whether .NET `NamedPipeServerStream` sets `PIPE_REJECT_REMOTE_CLIENTS`; otherwise native creation is needed | S4 |
| A10 | A lifetime derived from `WindowsServiceLifetime` receives `OnSessionChange` under the generic host | S5 |
| A11 | Remote Desktop session tokens contain INTERACTIVE (S-1-5-4) | S4 |
| A12 | Standard users can create directories under `%ProgramData%` by default, so pre-creation must be handled; and `ProgramData` and `C:\` keep their default ACLs, so that a standard user cannot rename, delete or replace the `FocusManager` directory or an ancestor and no installer has loosened them (the condition of the R5 invariant). S3 records the actual ACL of `ProgramData` and `C:\` on the VM before DT results are relied on | S3 |
| A13 | A local client's process ID and session ID reported by the pipe are not trustworthy enough for authorization | S4 (design rule regardless) |
| A14 | Microsoft.Data.Sqlite can open an untrusted copy defensively (needed only for the fallback in D6) | S3 |
| A15 | An explicit medium mandatory label can be set when the pipe is created, and medium-integrity clients can then write | S4 |
| A16 | LocalSystem file operations in a user-writable directory can be redirected by links the user creates | S3 (design rule regardless) |
| A17 | A standard user can disable a per-machine `Run` startup entry (for example through the per-user startup approval list), which would make the `HKEY_LOCAL_MACHINE\...\Run` helper option unreliable. Not verified here | only if that option is ever used |
| A18 | The extra local round trips of the thin-helper design are negligible for FLD-001–FLD-007 (a few per blocked folder over a local pipe). Not measured | S2 (measure with the folder tests) |
| A19 | LocalService, NetworkService, a virtual service account and a dedicated local account lack `SE_TCB_NAME` and administrator rights by default. Not re-verified in Microsoft documentation in this revision (the LocalSystem page is cited; the others are not) | S5 |
| A20 | While a user is logging on, `WTSQuerySessionInformation` and `WTSQueryUserToken` return distinguishable results for "no user", "user still logging on" and "owner known", so the retry rule of D5 can tell them apart. Not verified | S1 |
| A21 | `FILE_FLAG_OPEN_REPARSE_POINT` affects only the last path component, so a reparse point in an earlier component is still followed and only the final-path comparison (R2b) detects it. The `CreateFile` page does not say. The strategy does not rely on the flag for earlier components | S3 (DT2, DT3) |
| A22 | A directory handle opened without `FILE_SHARE_DELETE` stops other processes from renaming or deleting that directory. The `CreateFile` page speaks of files and devices | S3 (DT9) |
| A23 | The owner of a directory or file created by the service (LocalSystem token, or an elevated Administrators token in console mode) is LocalSystem or Administrators. R2c accepts both. If another owner appears, R1 sets the owner explicitly | S3 (record the observed owner) |
| A24 | The managed APIs do not create a directory with a descriptor atomically or report that it pre-existed, and SQLite cannot be handed a validated handle, so the data-tree code needs P/Invoke in `FocusManager.Platform.Windows` and the check-to-open gap is closed by the ownership invariant of R5. Whether Microsoft.Data.Sqlite exposes the optional defenses of R8 is also unknown | S3 |
| A25 | SQLite accepts a zero-length main database file created by the service as a new database, and a journal or WAL file that exists at the first open would be applied as recovery data. Both are inferred from the SQLite pages | S3 (DT7) |
| A26 | Sidecar files that SQLite creates in the partition inherit only the partition's inheritable ACEs (LocalSystem and Administrators) | S3 (DT13) |
| A27 | The behavior of WinForms `Application.Run` and `NotifyIcon` in a LocalSystem service session (hidden window, failure, hang) is not observed. D10 does not depend on it | S5 (optional negative check in a VM) |
| A28 | `WindowsServiceHelpers.IsWindowsService()` returns true for the installed service and false for a console, debugger or `Start-Process` launch, including an elevated one. The page read states only "Check if the current process is hosted as a Windows Service"; the mechanism is not documented there | S5 (M1, M15, M16) |
| A29 | With no `TrayHost` registered or constructed, and the console-only registrations in a separate non-inlined method, no `System.Windows.Forms` type is loaded in the service process and no tray window class is registered. Whether the runtime would load `TrayHost` when compiling a method that merely contains its registration is not observed | S5 (M15 module list; the probe) |
| A30 | `SeBackupPrivilege` and `SeRestorePrivilege` are disabled, or absent, in the token of the service process unless code enables them, so that R7's "does not enable" holds. A LocalSystem token contains privileges that are not enabled by default; which ones were not checked in a primary source | S5 (M14 `whoami /priv`) |
| A31 | A separate LocalSystem watchdog service (`FocusManager.CleanupWatchdog`, D8.2) waiting on `FocusManager.Agent`'s process handle (`SYNCHRONIZE` + `WaitForSingleObject`) or `NotifyServiceStatusChange` reliably detects `TerminateProcess` / unhandled crash within the bounded grace window (`T_grace` ~3–5s) on Windows 10/11. Not verified | S5 (M18 bounded proof) |
| A32 | A LocalSystem-only named kernel mutex / active-service lease plus durable monotonic `IncarnationId` prevents a stale crash-cleanup pass from racing with or erasing rules applied by a newly recovered `FocusManager.Agent` incarnation, and isolates cleanup across sessions. Not verified | S5 (V17, M18) |
| A33 | On standard desktop Windows 10/11 Home and Pro editions, RDP disconnects a same-user console session rather than running two simultaneous active sessions for the same SID; multi-session editions allow simultaneous same-user sessions where `HKEY_USERS\<SID>` browser policies apply to both (`G-ISO-1`). Not verified on target editions | S1 / S5 (M19) |
| A34 | Process enumeration during the D8.1 active-rule recovery sweep (`WTSEnumerateProcesses` / image-path query) reliably yields `SessionId` and full path for already-running standard and elevated processes without false positives against Protected System Components (`L6`) or verified FocusManager components (`K1 Q12`). Not verified | S1 / S5 (V16, M7) |

## References

Microsoft documentation used for the platform statements above. The draft retrieved all pages on 2026-11-17.
The review revision re-read only [CreateProcessAsUser] and [.NET Windows service] on 2026-11-18 (quoted or
paraphrased where marked); the other pages were not independently re-verified in that revision. The T056
revision read the pages listed after [MSIX services] (the data-tree and tray sources) on 2026-11-18 and 2026-11-19;
see [Source status for D6](#source-status-for-d6). Statements about APIs without a cited page (for example
`WTSQuerySessionInformation`) are not verified.

- [Interactive Services]
- [LocalSystem account]
- [WTSQueryUserToken]
- [CreateProcessAsUser]
- [Named pipe security]
- [CreateNamedPipe]
- [ImpersonateNamedPipeClient]
- [GetNamedPipeClientSessionId]
- [Win32_ProcessStartTrace]
- [RegOpenCurrentUser]
- [SHGetKnownFolderPath]
- [HandlerEx]
- [WM_WTSSESSION_CHANGE]
- [WTSEnumerateSessions]
- [How UAC works]
- [Mandatory Integrity Control]
- [Well-known SIDs]
- [CreateService]
- [SERVICE_DELAYED_AUTO_START_INFO]
- [SERVICE_FAILURE_ACTIONS_FLAG]
- [SERVICE_REQUIRED_PRIVILEGES_INFO]
- [.NET Windows service]
- [WindowsServiceLifetime]
- [PipeOptions]
- [MSIX services]
- [CreateDirectoryW]
- [CreateFileW]
- [GetFinalPathNameByHandle]
- [Reparse points]
- [Hard links and junctions]
- [BY_HANDLE_FILE_INFORMATION]
- [Symbolic link effects]
- [Security Identifiers (Windows Server)]
- [Null DACLs and empty DACLs]
- [SECURITY_DESCRIPTOR_CONTROL]
- [FileSystemAclExtensions.Create]
- [KNOWNFOLDERID]
- [SQLite corruption]
- [SQLite WAL]
- [SQLite security]
- [IsWindowsService]
- [AddWindowsService]
- [UserInteractive]

[Interactive Services]: https://learn.microsoft.com/en-us/windows/win32/services/interactive-services
[LocalSystem account]: https://learn.microsoft.com/en-us/windows/win32/services/localsystem-account
[WTSQueryUserToken]: https://learn.microsoft.com/en-us/windows/win32/api/wtsapi32/nf-wtsapi32-wtsqueryusertoken
[CreateProcessAsUser]: https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-createprocessasuserw
[Named pipe security]: https://learn.microsoft.com/en-us/windows/win32/ipc/named-pipe-security-and-access-rights
[CreateNamedPipe]: https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createnamedpipea
[ImpersonateNamedPipeClient]: https://learn.microsoft.com/en-us/windows/win32/api/namedpipeapi/nf-namedpipeapi-impersonatenamedpipeclient
[GetNamedPipeClientSessionId]: https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getnamedpipeclientsessionid
[Win32_ProcessStartTrace]: https://learn.microsoft.com/en-us/previous-versions/windows/desktop/krnlprov/win32-processstarttrace
[RegOpenCurrentUser]: https://learn.microsoft.com/en-us/windows/win32/api/winreg/nf-winreg-regopencurrentuser
[SHGetKnownFolderPath]: https://learn.microsoft.com/en-us/windows/win32/api/shlobj_core/nf-shlobj_core-shgetknownfolderpath
[HandlerEx]: https://learn.microsoft.com/en-us/windows/win32/api/winsvc/nc-winsvc-lphandler_function_ex
[WM_WTSSESSION_CHANGE]: https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change
[WTSEnumerateSessions]: https://learn.microsoft.com/en-us/windows/win32/api/wtsapi32/nf-wtsapi32-wtsenumeratesessionsw
[How UAC works]: https://learn.microsoft.com/en-us/windows/security/application-security/application-control/user-account-control/how-it-works
[Mandatory Integrity Control]: https://learn.microsoft.com/en-us/windows/win32/secauthz/mandatory-integrity-control
[Well-known SIDs]: https://learn.microsoft.com/en-us/windows/win32/secauthz/well-known-sids
[CreateService]: https://learn.microsoft.com/en-us/windows/win32/api/winsvc/nf-winsvc-createservicew
[SERVICE_DELAYED_AUTO_START_INFO]: https://learn.microsoft.com/en-us/windows/win32/api/winsvc/ns-winsvc-service_delayed_auto_start_info
[SERVICE_FAILURE_ACTIONS_FLAG]: https://learn.microsoft.com/en-us/windows/win32/api/winsvc/ns-winsvc-service_failure_actions_flag
[SERVICE_REQUIRED_PRIVILEGES_INFO]: https://learn.microsoft.com/en-us/windows/win32/api/winsvc/ns-winsvc-service_required_privileges_infow
[.NET Windows service]: https://learn.microsoft.com/en-us/dotnet/core/extensions/windows-service
[WindowsServiceLifetime]: https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.hosting.windowsservices.windowsservicelifetime
[PipeOptions]: https://learn.microsoft.com/en-us/dotnet/api/system.io.pipes.pipeoptions
[MSIX services]: https://learn.microsoft.com/en-us/windows/msix/packaging-tool/convert-an-installer-with-services
[CreateDirectoryW]: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createdirectoryw
[CreateFileW]: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-createfilew
[GetFinalPathNameByHandle]: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getfinalpathnamebyhandlew
[Reparse points]: https://learn.microsoft.com/en-us/windows/win32/fileio/reparse-points
[Hard links and junctions]: https://learn.microsoft.com/en-us/windows/win32/fileio/hard-links-and-junctions
[BY_HANDLE_FILE_INFORMATION]: https://learn.microsoft.com/en-us/windows/win32/api/fileapi/ns-fileapi-by_handle_file_information
[Symbolic link effects]: https://learn.microsoft.com/en-us/windows/win32/fileio/symbolic-link-effects-on-file-systems-functions
[Security Identifiers (Windows Server)]: https://learn.microsoft.com/en-us/windows-server/identity/ad-ds/manage/understand-security-identifiers
[Null DACLs and empty DACLs]: https://learn.microsoft.com/en-us/windows/win32/secauthz/null-dacls-and-empty-dacls
[SECURITY_DESCRIPTOR_CONTROL]: https://learn.microsoft.com/en-us/windows/win32/secauthz/security-descriptor-control
[FileSystemAclExtensions.Create]: https://learn.microsoft.com/en-us/dotnet/api/system.io.filesystemaclextensions.create
[KNOWNFOLDERID]: https://learn.microsoft.com/en-us/windows/win32/shell/knownfolderid
[SQLite corruption]: https://www.sqlite.org/howtocorrupt.html
[SQLite WAL]: https://www.sqlite.org/wal.html
[SQLite security]: https://www.sqlite.org/security.html
[IsWindowsService]: https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.hosting.windowsservices.windowsservicehelpers.iswindowsservice
[AddWindowsService]: https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.hosting.windowsservicelifetimehostbuilderextensions.addwindowsservice
[UserInteractive]: https://learn.microsoft.com/en-us/dotnet/api/system.environment.userinteractive
