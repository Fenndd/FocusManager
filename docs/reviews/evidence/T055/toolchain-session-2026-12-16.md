# T055 real-agent lifecycle run, 2026-12-16

Status: all scenario steps and automated suites executed; independent batch review pending. Every observation comes
from the disposable `T055-VM` guest (Windows 11 Enterprise LTSC Evaluation, build 26100, VirtualBox 7.1.10, NAT only,
no shared folders, clipboard, drag and drop, USB, audio, serial or VRDE). Labels are sanitized: the guest account is
`guest-user`. Raw guest installer logs stay in the guest and in ignored `.agent-local/`. Source revision tested:
`950d84290a7cbe6fb21276f83464e12bcf74cab4` (`950d842`).

Requested worker model: Sonnet 5.5 / high. Observed model id `claude-sonnet-5-5`; effort not independently verified.

Raw reports, UI dumps and screenshots are under [run-2026-12-16/](run-2026-12-16/): `report-*.txt` (section 3 reports),
`ui-logs/` (UI Automation dumps and the two `dotnet test` logs) and `screens/`.

## 1. Entry state and toolchain recovery

* Entry: `T055-VM` powered off, current snapshot `os-only` (UUID `626f76cf-5ac9-42ea-8821-c62aa50f09dc`, never restored).
  The working disk held the interrupted Visual Studio install (vswhere `isComplete=0`).
* A Windows Update restart notification appeared during setup. The guest's `UsoSvc` and `wuauserv` services were set to
  Disabled/Stopped (guest only). **Deviation**, recorded because it changes the guest OS configuration; it is part of
  every snapshot below.
* Visual Studio 18.13.1 Community resume/repair failed: `vs_community.exe repair|modify` refuses an incomplete instance,
  and the earlier `dotnet-install` zip layouts in `C:\Program Files\dotnet` collided with the VS .NET MSIs (MSI error
  1312/rc 1603, WebView2 package rc -2147219187). Recovery that worked: `msiexec /x` of the VS-registered .NET products,
  wipe `C:\Program Files\dotnet`, reinstall VS through the bootstrapper with the same `--add` workloads, then
  `dotnet-install -Version 10.0.103` **after** VS (VS 18.13 itself brings SDK 11.0.101; `global.json` needs 10.0.103).
* Result: `vswhere` `isComplete=1`; MSBuild
  `C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe` (18.13.1); resolver
  `Microsoft.DotNet.MSBuildSdkResolver` present; `dotnet --sdks` lists 10.0.103 and 11.0.101; `dotnet --version` in the
  extracted tree reports 10.0.103. A probe build of `FocusManager.Windows.slnf` (Debug, `/restore`) with VS MSBuild
  returned exit 0 including the WinUI `FocusManager.App` (the CLI `MSB4062` failure class did not occur).
* UAC stayed at default. The elevated installers and every launcher elevation were approved on the visible prompt with
  VBox keyboard input (Alt+Y). Elevation could not be obtained from the guestcontrol session (it is a separate,
  non-elevated session), so elevated steps ran from the interactive desktop (Win+R, Ctrl+Shift+Enter, UAC prompt).

Snapshots (each taken with the guest powered off):

| Name | UUID | Content |
| --- | --- | --- |
| `os-only` | `626f76cf-5ac9-42ea-8821-c62aa50f09dc` | clean OS, untouched, not restored |
| `toolchain-ready` | `d81b3fa5-cf69-4e50-aaae-fff6a0c4e5d7` | complete VS 18.13.1 + SDK 10.0.103/11.0.101, no FocusManager source, no App Runtime. Reusable by T013. |
| `toolchain-ready-appruntime` | `6c0839e0-b2b6-426e-b7ff-4853147e5de2` | `toolchain-ready` plus Windows App Runtime 1.8, `950d842` source extracted and built in `C:\t055\fm`, inputs, `C:\FMT055` prerequisites; no data directory. Current snapshot at the end. |

## 2. Findings that changed the procedure

1. **Launcher builds without restore.** `scripts/windows/Start-FocusManager.ps1` at `950d842` runs VS MSBuild `/t:Build`
   only. A fresh checkout needs a one-time `MSBuild FocusManager.Windows.slnf /t:Restore` first (done, exit 0, then
   `/t:Build` exit 0 before any launch).
2. **Windows App Runtime 1.8 is a prerequisite of the UI** (`Microsoft.WindowsAppSDK` 1.8.260921001,
   `WindowsPackageType=None`). The first launch started the agent, but the UI showed a runtime-missing dialog **while the
   launcher still printed "FocusManager started." and exited 0**. The `aka.ms` "latest" installer provided only
   8000.921.1539 (too old). Fix: `Add-AppxPackage` of the four Microsoft-signed x64 MSIX files from the app's NuGet
   package (`microsoft.windowsappsdk.runtime\1.8.260921001\tools\MSIX\win10-x64`: Framework, Main, Singleton, DDLM),
   per-user, giving 8000.994.2142.0. Because that first agent had created a database, its elevated agent was stopped,
   the guest data directory deleted, the guest powered off, `toolchain-ready-appruntime` taken, and G4 repeated
   (section 3) before scenario A. No data from the first launch is used as evidence.
3. **Elevated agent tray.** The agent runs elevated (same account, split token) with a console window and a tray icon
   (menu: "Study Mode: OFF", "Exit FocusManager Agent"). A synthetic mouse click from the non-elevated session cannot
   select the elevated menu entry (UIPI). Working graceful stop, used for every stop: close the UI window
   (UIA `WindowPattern.Close`), right-click the tray icon, then real VBox keyboard Up and Enter to choose "Exit
   FocusManager Agent". After it, no `FocusManager*` process and no pipe remained.
4. **Folders page rewrites the database when a folder with *Allow subfolders* checked is displayed** (details in 5).

## 3. Runbook G checks

| Step | Result | Evidence |
| --- | --- | --- |
| G1 separate Windows environment | verified | `T055-VM`, computer name `T055-VM`, build 26100 `EnterpriseSEval`, own VDI |
| G2 isolation settings | verified again this session | `showvminfo`: NIC1 NAT, clipboard and drag and drop disabled, no shared folders, UART off, audio none, USB off, VRDE off |
| G3 clean snapshot | verified | `os-only` (above); plus the two later snapshots |
| G4 clean guest, no FocusManager | verified twice (on boot of `toolchain-ready` and of `toolchain-ready-appruntime`) | no `FocusManager*` process, no matching pipe, `LocalApplicationData` = `C:\Users\guest-user\AppData\Local`, data directory absent, `HKCU\Software\Policies\Google\Chrome\URLAllowlist|URLBlocklist` and `HKLM\SOFTWARE\Policies\Google\Chrome` absent |
| G5 identity | verified | guest account is a split-token administrator (`whoami /groups` shows Administrators deny-only until elevated); agent and UI run as `T055-VM\guest-user`, session 1 |
| G6 source and fixtures | verified | archive `src-950d842.zip` SHA256 `4c6bcc89ad7038f689f8daa412cec47febb839e13e8dd1a2641d2f355e42b440` (606 entries, 491 files) equals the host value; 491 extracted files equals `git ls-tree -r 950d842`; no uncommitted diff (archive of the commit). The launcher and store files in the guest equal `git show 950d842:<file>`: `Start-FocusManager.cmd` `f56f655a...`, `Start-FocusManager.ps1` `bcbb3156...`, `Start-FocusManager.AgentElevated.ps1` `2a03099f...`, `Program.cs` `1debd366...`, `SqliteWhitelistStore.cs` `ffd732cb...`. Fixtures in the guest: `legacy.db` `87af8b1404e4146d1ddad6ebb1859e15e51f53e74c25d1478427736611b62f55`, `current.db` `02be3c2e45ad76e9128e46fea7850a28cf435040260e1e7bc68bd8061b3e507c`. |

Effective database path, every scenario: `C:\Users\guest-user\AppData\Local\FocusManager\focusmanager.db` (guest only).
Why the owner's resources are unreachable: the guest is a separate OS instance with its own `LocalApplicationData`,
`HKCU`/`HKLM`, process table and named-pipe namespace; the host has no shared folder, clipboard or other channel into
the guest, and databases only move out of the guest one way into ignored scratch, never into a host profile path. No
owner database, registry policy, pipe or process was addressed.

## 4. Scenario outcomes (launcher: `Start-FocusManager.cmd`, every start via the real launcher, UAC consent on the visible prompt)

Hashes are SHA256 of the stopped guest database. "Stopped" means graceful stop as in finding 3.

### A. Fresh start (AC2)

| Step | Outcome | Evidence |
| --- | --- | --- |
| A1 no database | verified | G4 repeated before launch |
| A2 start | verified | launcher exit 0 (about 30 to 47 s); `FocusManager.Agent` and `FocusManager.App` owned by `T055-VM\guest-user`, session 1; pipe `\\.\pipe\FocusManager.Agent.Pipe` present; database created at the path above; Dashboard "Agent status: connected", Folders (1), Applications (0), Sites (0), study mode off; [A2-dashboard.png](run-2026-12-16/screens/A2-dashboard.png), [a2-uac.png](run-2026-12-16/screens/a2-uac.png) |
| A3 stop, report | verified | [report-A3.txt](run-2026-12-16/report-A3.txt): SHA256 `A8B1DC99...63F3C3C`; current schema (`allow_subfolders INTEGER NOT NULL DEFAULT 0`); `settings` 1 row (`study_mode_enabled=0`); apps, folders, sites 0 rows; no side files |
| A4 UI adds | verified | UIA log [ui-a4.txt](run-2026-12-16/ui-logs/ui-a4.txt): "Status: saved" after each Add; app `FMT055 Tool`; folders `FMT055 Study` (subfolders on) and `FMT055 Notes` (off) in addition to the default `System Root (C:)`; sites `FMT055 Wiki`, `FMT055 Docs` |
| A5 stop, report | verified | [report-A5.txt](run-2026-12-16/report-A5.txt): SHA256 `3A63B276...C1C0DDF`; apps 1; folders `System Root (C:)` 0, `FMT055 Study` 1, `FMT055 Notes` 0; sites 2; no journal or side files |
| A6 restart | values verified; hash expectation **deviated** | [ui-a6.txt](run-2026-12-16/ui-logs/ui-a6.txt): Applications (1), Folders (3), Sites (2), same values; [report-A6.txt](run-2026-12-16/report-A6.txt) values identical to A5 but SHA256 `1C2CCFAC...592E3` and AUTOINCREMENT ids renumbered (see 5). Second launch with the agent running: the old agent was replaced by one new agent, the pipe stayed, a second UI window was started; both windows closed and the agent exited through the tray. |
| A7 simulated crash (optional) | not run | needs an elevated `Stop-Process`; optional in the runbook |

No Chrome policy key appeared in `HKCU` or `HKLM` after the site adds (study mode was never enabled).

### B. Pre-`allow_subfolders` database (AC3)

| Step | Outcome | Evidence |
| --- | --- | --- |
| B1 install fixture | verified | data directory deleted in the guest, `legacy.db` installed while stopped; guest hash equals fixture `87AF8B14...62F55`; [report-B1.txt](run-2026-12-16/report-B1.txt): no `allow_subfolders` column; apps 2, folders 3, sites 2 |
| B2 start, open Folders | verified | [ui-b2.txt](run-2026-12-16/ui-logs/ui-b2.txt): three folders, all *Allow subfolders* off, Applications (2), Sites (2); status "ready", no save; [B2-folders.png](run-2026-12-16/screens/B2-folders.png) |
| B3 stop, report | verified | [report-B3.txt](run-2026-12-16/report-B3.txt): column `allow_subfolders INTEGER NOT NULL DEFAULT 0` added (row counts 2/3/2, all flags 0, names and paths identical, `study_mode_enabled=0`, ids unchanged); SHA256 `F8D979E2...AB9A9` differs from B1 |
| B4 flag on, new site | verified | [ui-b4.txt](run-2026-12-16/ui-logs/ui-b4.txt) "Status: saved" twice; [report-B4.txt](run-2026-12-16/report-B4.txt): `System Root (C:)` 0, `FMT055 Legacy Study` 1, `FMT055 Legacy Notes` 0; sites Wiki, Docs, `FMT055 Added`; apps unchanged; ids renumbered; SHA256 `0F60CFA0...FE03` |
| B5 restart, no edit | values verified; hash expectation **deviated** | [ui-b5.txt](run-2026-12-16/ui-logs/ui-b5.txt) and [report-B5.txt](run-2026-12-16/report-B5.txt): values equal B4; SHA256 `F33A29DF...0E949` differs from B4, ids renumbered (finding 4 / section 5) |
| B6 semantics match T002 | verified | derived from B3 to B5: default `0` for pre-existing rows, existing rows readable, saved flag `1` survives restart |

### C. Current-schema database (supports AC2/AC3)

| Step | Outcome | Evidence |
| --- | --- | --- |
| C1 install fixture | verified | guest hash equals fixture `02BE3C2E...E507C`; [report-C1.txt](run-2026-12-16/report-C1.txt) |
| C2 start, read Folders, stop | values verified; hash expectation **deviated** | `FMT055 Current Study` shows *Allow subfolders* checked ([C2-folders.png](run-2026-12-16/screens/C2-folders.png)); but [ui-c2.txt](run-2026-12-16/ui-logs/ui-c2.txt) shows "Status: saved" on opening the page and the hash changed to `03FFFC98...E6DC0` ([report-C2.txt](run-2026-12-16/report-C2.txt)); values identical |
| C3 uncheck flag, add app | verified | [ui-c3.txt](run-2026-12-16/ui-logs/ui-c3.txt); [report-C3.txt](run-2026-12-16/report-C3.txt): apps 3 (adds `FMT055 Tool`), `FMT055 Current Study` 0; SHA256 `329FF1EE...3DAEC` |
| C4 restart, read, stop | verified | [report-C4.txt](run-2026-12-16/report-C4.txt): values and SHA256 equal C3 (no checked folder loaded, so no rewrite) |

## 5. Observation: opening Folders with a checked folder saves

The three hash deviations (A6, B5, C2) and the two non-deviations (B2, C4) agree with one rule: **opening the Folders page
while a stored folder has *Allow subfolders* on triggers a "Status: saved" and a full rewrite** (`SaveWhitelist` deletes
and reinserts all rows, so ids renumber and the file hash changes). Pages opened with all flags off (B2, C4) wrote
nothing. Data values were never altered. Probable cause from reading `FoldersWhitelistPage.xaml.cs` at `950d842`:
`Page_Loaded` clears `_isLoadingFolders` in `finally`, which is before the bound check boxes raise `Checked` events
(`RuleAllowSubfolders_Changed` returns early only while that flag is set). This is an inference from code, not a
debugger observation. It does not contradict the store-level guarantee (`OpensPreviousSqliteDatabase_...WithoutModifyingTheFile`,
agent start without UI writes nothing: B2, C4), but it differs from the runbook expectation of an unchanged hash after
read-only restarts. No production code was changed. A follow-up task is for the coordinator to create.

## 6. Automated checks in the guest (AC4)

`dotnet --version` 10.0.103, `C:\Program Files\dotnet\dotnet.exe`, run in `C:\t055\fm` at `950d842`, after the scenarios:

| Command | Exit | Result | Log |
| --- | --- | --- | --- |
| `dotnet test FocusManager.Shared.slnf --nologo -v q` | 0 | Core 465 passed, Persistence.Sqlite 36 passed (501), 0 failed, 0 skipped | [Shared log](run-2026-12-16/ui-logs/dotnet-test-FocusManager.Shared.slnf.txt) |
| `dotnet test FocusManager.Windows.slnf --nologo -v q` | 0 | Core 465, Persistence.Sqlite 36, Platform.Windows 156, Agent 73 passed (730), 0 failed, 0 skipped | [Windows log](run-2026-12-16/ui-logs/dotnet-test-FocusManager.Windows.slnf.txt) |

The totals match the figures the coordinator reported from the host (501 and 730); these are now independent guest
results. The suites include `SqliteWhitelistStoreRestartLifecycleTests` (present at `950d842`). Full UI build: VS
MSBuild (section 1), Debug, exit 0.

## 7. Cleanup

Final state: no `FocusManager*` process in the guest; synthetic data only; guest shut down with `shutdown.exe /s /t 5`;
VirtualBox reports `VMState="poweroff"` and `VBoxManage list runningvms` is empty. Current snapshot
`toolchain-ready-appruntime`; `os-only` was never restored. Host: no owner resources touched; guest databases copied
out one way to ignored `.agent-local/fm1214-vm/reports/` (not committed).

## 8. Limitations

* Windows only; Linux untouched (hold J1). Study mode, enforcement, browser policy, service/session-0 behavior, reboot
  persistence and concurrent agents were not exercised (runbook section 8). A7 (simulated crash) was not run.
* The guest runs with Windows Update services disabled (deviation) and a per-user Windows App Runtime installed from
  NuGet MSIX files rather than the Microsoft installer.
* One VM, one day, `950d842` only; no CI result is claimed.
* Nothing here accepts T001 or T002.
