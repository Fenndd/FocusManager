# T003 AC3 live Windows session check, 2026-12-16

Live check of T003 acceptance criterion 3 (unchanged Windows behavior: session start and end, application and folder
blocking, release at the end, restart recovery) through `Start-FocusManager.cmd` on the disposable Windows VM
`T055-VM`. Synthetic data only. Everything ran inside the guest; nothing on the host (database, registry policies,
named pipes, processes) was touched. The guest account is written `guest-user` in this evidence; the file and the
screenshots were reviewed for the real guest name, the guest credential, host user names and `C:\Users\` paths.

The same session also covers T007 AC2 for applications and folders, see
[../T007/live-session-2026-12-16.md](../T007/live-session-2026-12-16.md).

**Website blocking on Windows was accepted by the owner on 2026-12-16 (T013, decisions Q5) and was not retested.** No
browser was opened for a site check and no site rule was configured (sites = 0), so no browser policy was exercised.

## Verdict

| Item | Result |
| --- | --- |
| AC1 `AgentHostedService` holds no session state, snapshot or enable/disable sequencing | PASS (source inspection, below) |
| Launcher builds and starts the Windows agent and UI from the .NET 10 outputs | PASS (S1) |
| Session start (UI switch ON, persisted) | PASS (S3) |
| Application blocking during the session; allowed application unaffected | PASS (S4) |
| Folder blocking during the session (direct open and navigation); allowed folder and subfolder unaffected | PASS (S5) |
| Release at session end; persisted flag reset | PASS (S6) |
| Restart recovery: session restored and enforced after a controlled stop and after a forced agent replacement | PASS for the persisted session and for new launches and folder opens (S7) |
| Recovery applies rules to already-running forbidden applications and folders (K1 Q5, SM-002) | NOT MET, observed. This is the known deferred startup snapshot recapture already recorded in the T003 Result (T058/T048 gates). Not a new defect. |

AC3 as written ("manual checks on Windows confirm unchanged Windows behavior") is met for start, end, application
blocking, release and persisted-session recovery, **with one exception**: folder handling at session start and recovery
is not unchanged. Before the refactor (`bf62159^`, `AgentHostedService.OnFolderOpened`) every forbidden folder event was
enforced; the refactor's `SessionController` exempts the first event of each folder that was open when the snapshot was
taken (SM-003). Because recovery re-captures the snapshot, an already-open forbidden folder also survives a restart (S7a),
which conflicts with K1 Q5 and SM-002. The process snapshot existed before the refactor. This behavior change was already
recorded in the T003 Result (re-review limitation (a)); it is not a new defect, but it means AC3 is not fully met.
Resolving it (the recovery sweep) belongs to T058/T048; accepting the change as is belongs to the competent authority.
Correction after independent review (Codex gpt-6.1-sol high, 2026-12-16, finding confirmed by the orchestrator).

**Follow-up (2026-12-16, same day):** the folder exemption was removed from `SessionController` and re-checked live on the
same VM; see [live-session-2026-12-16-fix.md](live-session-2026-12-16-fix.md) (F1-F4 PASS). The folder statements in this
file (the AC3 exception above, S3 "0 open folder targets", S7a "1 open folder targets" and the exemption of the open folder)
describe revision 4e67755 before the fix.

## Environment and provenance

- Host VirtualBox 7.1.10; guest `T055-VM`: Windows 11 Enterprise LTSC Evaluation, build 26100 (G1). NAT only, no shared
  folders, no clipboard or drag-and-drop. Guest clock is PST (UTC-08:00); times below are guest times.
- Started from snapshot `t013-owner-ready` (0dde7001-6521-46ec-9beb-ab1b39b53311) by restoring it first. The snapshot
  `os-only` was not restored. No snapshot was created, changed or deleted. The VM disk keeps the modified working state.
- Code under test: revision 4e67755 built in `C:\t055\fm`. Verification: a SHA-256 manifest of the 337 files under
  `src`, `tests`, `scripts` and the root files `Start-FocusManager.cmd`, `global.json`, `Directory.Build.props` and both
  `.slnf` files (excluding `bin` and `obj`) is identical between the guest tree and `git archive 4e67755`.
  `git diff 4e67755 HEAD -- src scripts Start-FocusManager.cmd global.json Directory.Build.props` is empty at HEAD 816196d. The
  only later change under `tests/` is `WindowsHostPathRulesTests.cs` (T154), which does not affect the built product.
- Toolchain: `dotnet --version` 10.0.103 in the repository (`global.json` 10.0.103, `rollForward: latestFeature`);
  installed shared runtimes are only 10.0.3 and 10.0.16 (no 8.x runtime), Visual Studio 18 Community MSBuild 18.13.1.
- G4 clean start (checked before the first launch): no `FocusManager*` process, no pipe, no `%LOCALAPPDATA%\FocusManager`
  directory, no `HKCU\Software\Policies\Google\Chrome\URLAllowlist` or `URLBlocklist`, no `HKCU\Software\FocusManager`
  key. The account is a split-token administrator (`BUILTIN\Administrators` is deny-only, medium integrity).
- Guest preparation (guest only): the `Opera Stable` and `Mozilla-Firefox` autostart Run values were removed and the
  autostarted Opera and Firefox windows were closed, so that no browser ran during the check (same deviation as T013).
  Three windowed test applications were compiled with the in-box .NET Framework C# compiler into `C:\FMT003\Apps`:
  `FMT003Allowed.exe`, `FMT003Blocked.exe`, `FMT003Blocked2.exe` (a window titled `FMT003`). Copies of `notepad.exe` were
  tried first and do not run outside System32 (no MUI file), so they were replaced. Folders: `C:\FMT003\Allowed`,
  `C:\FMT003\Allowed\Child`, `C:\FMT003\Forbidden`, each with one text file.
- Driving the guest: `VBoxManage guestcontrol` for non-elevated commands; an interactive-session helper (a scheduled task of
  the guest account running a queue runner) for everything that needs the desktop; Windows UI Automation for the
  FocusManager UI (same `ui.ps1` driver as T013/T055); real VirtualBox keyboard input for the UAC prompt (`Alt+Y`).
  UAC stayed at its default.
- Rules, set through the real UI (screens dumped through UI Automation): Applications: `FMT003 Allowed` =
  `C:\FMT003\Apps\FMT003Allowed.exe`. Folders: the default `System Root (C:)` = `C:\` (non-recursive) plus `FMT003 Allowed`
  = `C:\FMT003\Allowed` with *Allow subfolders* on. Sites: none. The agent database (copied out one-way from the guest, read
  with `docs/reviews/evidence/T055/fixture_tools.py report`) held exactly these rows.

## AC1 inspection: `AgentHostedService`

`src/Windows/FocusManager.Agent/Services/AgentHostedService.cs` (227 lines) was read in full at revision 4e67755 (identical
at HEAD).

- Fields (lines 14-20): logger, host lifetime, `TrayHost`, `SessionController`, and the IPC loop token/task. No session flag, no
  snapshot field, no port other than the controller.
- `StartAsync` (39-49): delegates to `_sessionController.StartAsync` and passes the returned state to the tray.
- `StopAsync` (51-78): unsubscribes events, calls `_sessionController.StopAsync`, stops the tray, awaits the IPC loop.
- IPC handling (80-187): `GetStudyModeStatus`, `SetStudyMode`, `GetWhitelist` and `SaveWhitelist` are one-line delegations
  to `SessionController` (lines 160, 167, 172, 181).
- Event handlers (189-226): forward the state change to the tray, forward diagnostics to the logger, forward the tray toggle
  to `SetStudyModeAsync`, and map tray Exit to `StopApplication`.
- A grep for `snapshot`, `_isStudyMode`, `IWhitelistStore`, `ISiteFilter`, `IAppLaunchMonitor`, `IFolderMonitor`, `EnableStudy`,
  `DisableStudy` and `RuleEvaluator` in the file returns no match. The snapshot, monitor start/stop ordering, site policy
  and persistence sequencing live in `src/Shared/FocusManager.Core/Session/SessionController.cs` (`EnableStudyModeCoreAsync`,
  `DisableStudyModeCoreAsync`).

Result: PASS.

## Scenarios

Spec references: SM-001 start and end, SM-002 persistence and recovery, SM-003 blocking, SM-004 end removes restrictions
(`docs/spec/study-mode.md`); owner answers K1 Q5/Q7/Q16 and the Q answers in `docs/spec/decisions.md`. The agent console
lines quoted below are screenshots of the real agent console (`screenshots/`).

### S1 Launch through `Start-FocusManager.cmd` (T007 AC2 as well)

Steps: in the guest interactive session run `Start-FocusManager.cmd` from `C:\t055\fm`; answer the UAC prompt with `Alt+Y`.
Expected: the launcher builds `FocusManager.Windows.slnf` from the .NET 10 outputs, starts the agent as administrator and
the UI, exits 0.

Observed: console output "Building FocusManager (Debug)...", MSBuild 18.13.1, outputs under `...\bin\Debug\net10.0\`,
`...\net10.0-windows\` and `...\net10.0-windows10.0.19041.0\win-x64\` (no `net8.0` path), "Restarting FocusManager.Agent as
administrator...", "Starting FocusManager.App...", "FocusManager started.", exit code 0, elapsed 106 s including the wait for the
UAC prompt. UAC prompt (`screenshots/s1-launcher-uac-prompt.png`) was answered at +104 s. Afterwards: one `FocusManager.Agent`
and one `FocusManager.App` process, both owned by `guest-user` in session 1; pipe `\\.\pipe\FocusManager.Agent.Pipe`
present; the agent console title shows `...\FocusManager.Agent\bin\Debug\net10.0-windows\FocusManager.Agent.exe` and
`Content root path: ...\net10.0-windows\`; `FocusManager.Agent.runtimeconfig.json` has `tfm net10.0`, frameworks
`Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App` 10.0.0. UI Dashboard: "Agent status: connected", "Study Mode OFF"
(`screenshots/s1-launcher-started-agent-console-and-ui.png`). A first launch created the agent database in the guest profile.
Result: PASS.

### S2 Control with the session OFF

Steps: with the rules loaded and the session OFF, start `FMT003Blocked.exe` and open `C:\FMT003\Forbidden` in Explorer.
Expected: nothing is blocked (SM-001, no session).
Observed: `FMT003Blocked` alive after 6 s; the `Forbidden` Explorer window stayed open for the whole 8 s observation.
Result: PASS (control). Both were closed before the session was started, so that no existing window entered the snapshot.

### S3 Session start

Steps: UI Dashboard, switch Study Mode to ON.
Expected: the session becomes active (SM-001); the agent captures its startup snapshot and starts the monitors (SM-003).
Observed: UI "Study Mode ON", "Current mode: enabled". Agent console: "Study mode enabled. Snapshot captured at
2026-12-16T21:08:05Z with 119 active processes and 0 open folder targets. AppMonitorStarted=True,
FolderMonitorStarted=True." Database `settings.study_mode_enabled = 1`. Result: PASS.

### S4 Application blocking

Steps: with the session ON start `FMT003Blocked.exe`, `FMT003Blocked2.exe` and `FMT003Allowed.exe` in turn (each polled for
6-8 s).
Expected: applications that are not on the allow-list are closed (SM-003, `RuleEvaluator.EvaluateApplicationStart`); the allowed
one keeps running.
Observed: `FMT003Blocked` and `FMT003Blocked2` were gone within about 1 s of start (never alive after 8 s). `FMT003Allowed`
was alive after 8 s. Console: "Blocked application launch: C:\FMT003\Apps\FMT003Blocked.exe. Reason: Application is not
present in whitelist." and the same for `FMT003Blocked2.exe` (`screenshots/s4-s5-agent-console-blocked-app-and-folder.png`).
Result: PASS.

### S5 Folder blocking

Steps: with the session ON open `C:\FMT003\Forbidden`, `C:\FMT003\Allowed` and `C:\FMT003\Allowed\Child` in Explorer; then open
`Allowed` and navigate that window to `Forbidden` (`Navigate2`).
Expected: a window on a folder that is not allowed is corrected (SM-003 folder rule); allowed folders and, with *Allow
subfolders*, their children stay.
Observed: `Forbidden` window present at t+1 s and gone at t+2 s. `Allowed` and `Allowed\Child` windows stayed for the whole 8 s. The
window navigated from `Allowed` to `Forbidden` was back on `Allowed` and stayed there for 10 s. Console: "Blocked folder open:
C:\FMT003\Forbidden. Reason: Folder is not present in whitelist.. CorrectiveActionApplied: True", twice
(`screenshots/s5-agent-console-navigate-back-block.png`). Result: PASS.

### S6 Session end and release

Steps: UI Dashboard, switch Study Mode to OFF; then start `FMT003Blocked.exe` and open `Forbidden`.
Expected: restrictions are removed when the session ends (SM-004).
Observed: UI "Study Mode OFF", "Current mode: disabled"; console "Study mode disabled."; database
`study_mode_enabled = 0`. `FMT003Blocked` alive after 8 s; the `Forbidden` window stayed open 8 s
(`screenshots/s6-session-off-released-app-and-folder.png`). Result: PASS.

### S7 Restart recovery (SM-002, K1 Q5/Q7/Q16)

S7a, controlled stop and restart. Steps: session ON; close the UI; stop the agent with `Ctrl+C` in its console (the host's
graceful stop, `StopAsync`); while the agent is down start `FMT003Blocked.exe` and open `C:\FMT003\Forbidden`; run
`Start-FocusManager.cmd` again (UAC `Alt+Y`).
Expected: the persisted session is active again after the restart and restrictions apply (SM-002); per K1 Q5 the rules also
apply to the forbidden application and folder that are already running, and no new blanket exemption snapshot is captured.
Observed:
- After the stop: no `FocusManager*` process, no pipe, database `study_mode_enabled = 1`, no `-journal` file
  (`screenshots/s7-agent-stopped-desktop.png`). The tray Exit entry could not be opened this time (the synthetic right-click did
  not open the elevated tray menu; deviation from the T055 stop method, and Exit was not exercised). `Ctrl+C` is the
  console-host graceful stop that runs the same `StopAsync`.
- With the agent down `FMT003Blocked` ran and the `Forbidden` window stayed open, as expected without an agent
  (`screenshots/s7-agent-down-forbidden-folder-and-app-open.png`).
- Relaunch: launcher exit code 0 (62 s). UI Dashboard immediately showed "Study Mode ON", "Current mode: enabled" without any
  user action (`screenshots/s7-recovery-ui-session-on.png`): the session was restored. Agent console: "Study mode enabled.
  Snapshot captured at 2026-12-16T21:16:46Z with 115 active processes and 1 open folder targets."
  (`screenshots/s7-recovery-agent-console.png`).
- New launches after recovery are enforced: `FMT003Blocked2` gone within about 0.6 s ("Blocked application launch ...
  FMT003Blocked2.exe"); a newly opened `Forbidden` window was closed within 2 s ("Blocked folder open: C:\FMT003\Forbidden").
- Already-running items were not swept: `FMT003Blocked` (started while the agent was down) kept running and the `Forbidden`
  window opened while the agent was down stayed open. The recovery console line ("115 active processes and 1 open folder
  targets", the folder target being that open `Forbidden` window) shows the snapshot was recaptured on recovery, so those two
  were exempted.
Result: persisted session restored and new activity enforced: PASS. K1 Q5 sweep of already-running forbidden items and
"no new blanket snapshot on recovery": NOT MET. This is the known deferred item recorded in the T003 Result (startup
snapshot recapture on recovery, owner gate T058/T048), observed live; no new defect.

S7b, forced agent replacement. Steps: session ON; run the tail of the launcher (the `Start-FocusManager.AgentElevated.ps1` step,
`RunAs`, which does `Stop-Process -Force` on the running agent and starts a new one), UAC `Alt+Y`.
Observed: agent pid 4788 replaced by pid 7820 within about 15 s. The UI after Refresh showed "Study Mode ON". Console "Study
mode enabled. Snapshot captured at 2026-12-16T21:27:34Z with 128 active processes and 0 open folder targets". New
`FMT003Blocked` launch gone within about 1 s, `FMT003Allowed` kept running, a new `Forbidden` window closed within 2 s
(`screenshots/s7-forced-restart-console-and-allowed-app.png`). Result: PASS (persisted session restored and enforced after a
forced stop).
Observation about the full launcher during an active session: a complete `Start-FocusManager.cmd` run while the session was ON
failed with "Build failed with exit code -1" and `FocusManager launcher failed with exit code 1`. The agent console shows it
closed `vswhere.exe` and `MSBuild.exe` ("Blocked application launch: ... vswhere.exe / MSBuild.exe. Reason: Application is not
present in whitelist."), because the build tools are not on the application allow-list. This is the allow-list working as
specified (SM-003), not a defect of the product; a developer must end the session before rebuilding with the launcher. The
tail of the launcher was therefore run directly for S7b.

S7c, end after recovery. Steps: UI switch OFF, start `FMT003Blocked.exe`. Observed: "Current mode: disabled"; the application
stayed alive for 6 s. Result: PASS.

## Not verified and limits

- Website and browser-policy blocking: accepted by the owner on 2026-12-16 (T013, decisions Q5); not retested, not configured.
- Tray Exit entry of the elevated agent: not exercised in this session (menu would not open); the console-host stop was used.
- Crash cleanup (separate mechanism after a forced stop, K1 Q16(b)) and the recovery sweep: planned (T058/T048), not part of
  this check.
- Windows-only scope, J1: no Linux file was touched and no Linux check was run.
- Timings are bounds from polling (about 100 ms to 1 s), not exact latencies. The guest ran with 2 vCPUs and was slow at times
  (one start was first seen about 6 s after the call).
- Guest account name, credential and host paths are not in this file; the screenshots are guest screens only.

## Cleanup

All test applications and Explorer windows were closed; the session was left OFF; the VM was powered off at the end. No snapshot
was taken; `t013-owner-ready` is unchanged and still the current snapshot, `os-only` was never restored.

## Model

Requested: claude-sonnet-5-5, effort high. Observed model id: claude-sonnet-5-5; effort not independently verified.
