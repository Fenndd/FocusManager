# T007 AC2 live Windows launcher check, 2026-12-16

Live check of T007 acceptance criterion 2: the launch script starts the Windows .NET 10 build, which blocks applications and
folders as before. Run on the disposable Windows VM `T055-VM` in the same session as the T003 AC3 check, so the environment,
provenance, fixtures, method and limits are those of
[../T003/live-session-2026-12-16.md](../T003/live-session-2026-12-16.md) (guest account written `guest-user`; synthetic data
only; nothing on the host was touched). Screenshots are in `../T003/screenshots/`.

**Website blocking on Windows was accepted by the owner on 2026-12-16 (T013, decisions Q5) and was not retested.** No browser was
opened and no site rule was configured. AC2's "sites" part therefore rests on that owner acceptance, not on this session.

## Verdict

| Item | Result |
| --- | --- |
| Launch script starts the Windows build, and the build is .NET 10 | PASS |
| Applications are blocked as before | PASS |
| Folders are blocked as before | PASS |
| Sites | Not retested here; accepted by the owner (T013, Q5) |

T007 AC2 is verified for applications and folders. T007 AC1 (the two `dotnet test` suites) is not part of this check.

## Provenance (short)

Snapshot `t013-owner-ready` (0dde7001-6521-46ec-9beb-ab1b39b53311) restored, `os-only` untouched. Revision 4e67755 in
`C:\t055\fm`; the 337-file manifest of `src`, `tests`, `scripts` and the root build files is identical to `git archive 4e67755`, and
`src`/`scripts` are unchanged up to HEAD 816196d (only `WindowsHostPathRulesTests.cs` differs under `tests/`, T154). `dotnet
--version` 10.0.103, `global.json` 10.0.103, only .NET 10 shared runtimes (10.0.3, 10.0.16) installed in the guest, Visual Studio
18 Community MSBuild 18.13.1. Guest: Windows 11 Enterprise LTSC Evaluation, build 26100.

## Scenarios

### T7-1 The launch script starts the .NET 10 build

Steps: `Start-FocusManager.cmd` in the guest interactive session (UAC answered with real keyboard input `Alt+Y`). Two full runs
succeeded (first start; restart after a controlled stop). A third full run during an active session failed for the reason in T003 S7b,
so the launcher's last step (agent replacement) was run directly for the forced-restart check.
Expected: `scripts/windows/Start-FocusManager.ps1` builds and starts the agent (administrator) and the UI from the `net10.0*` output
paths and exits 0.
Observed (first run): "Building FocusManager (Debug)...", MSBuild 18.13.1, each project output printed under
`bin\Debug\net10.0\`, `net10.0-windows\` or `net10.0-windows10.0.19041.0\win-x64\` (Core, Persistence.Sqlite, Contracts,
Platform.Windows, Agent, App and four test projects), then "Restarting FocusManager.Agent as administrator...", "Starting
FocusManager.App...", "FocusManager started.", exit code 0. The probes used by the script resolved
`...\FocusManager.Agent\bin\Debug\net10.0-windows\FocusManager.Agent.exe` and `...\FocusManager.App\bin\Debug\net10.0-windows10.0.19041.0\win-x64\FocusManager.App.exe`
(the agent console title and the UI process path). Agent `runtimeconfig.json`: `tfm net10.0`, `Microsoft.NETCore.App` and
`Microsoft.WindowsDesktop.App` 10.0.0; the guest has no .NET 8 runtime. Runtime packages in the agent output: `Microsoft.Extensions.Hosting`
10.0.16, `Microsoft.Data.Sqlite` 10.0.16 (matching the T007 Result). The agent connected to the UI ("Agent status: connected").
Result: PASS.

### T7-2 Application blocking

Steps: session ON through the UI; start `FMT003Blocked.exe`, `FMT003Blocked2.exe` (not on the application allow-list) and
`FMT003Allowed.exe` (on it).
Observed: both non-listed applications closed within about 1 s; the listed one kept running. Console: "Blocked application launch:
C:\FMT003\Apps\FMT003Blocked.exe. Reason: Application is not present in whitelist." (and `FMT003Blocked2.exe`). Control with the session
OFF: the same application kept running. Repeated after a restart and after a forced agent replacement with the same outcome.
Result: PASS. Detail: T003 S4, S7.

### T7-3 Folder blocking

Steps: session ON; open `C:\FMT003\Forbidden`, `C:\FMT003\Allowed`, `C:\FMT003\Allowed\Child` (Allow subfolders on) in Explorer; navigate an allowed
window to `Forbidden`.
Observed: the `Forbidden` window closed within 2 s; the navigated window returned to `Allowed`; allowed folders and the subfolder stayed.
Console: "Blocked folder open: C:\FMT003\Forbidden. Reason: Folder is not present in whitelist.. CorrectiveActionApplied: True".
Control with the session OFF: the `Forbidden` window stayed open. Result: PASS. Detail: T003 S5, S6.

### T7-4 Sites

Not tested. Accepted by the owner on 2026-12-16 (T013, decisions Q5). No site rule existed in the agent database during this
session (`allowed_sites` = 0 rows).

## Observations that do not change the verdict

- A full `Start-FocusManager.cmd` run during an active session whose application allow-list excludes the build tools fails ("Build failed
  with exit code -1"): the agent closes `vswhere.exe` and `MSBuild.exe`. This is the allow-list working; end the session before rebuilding.
  Recorded in T003 S7b.
- On recovery the agent recaptures its startup snapshot and exempts already-running forbidden items; this is the known deferred item
  (T003 Result, T058/T048) and conflicts with K1 Q5, not new and not part of the T007 migration.

## Limits

No Linux check (J1 hold). Timings are polling bounds. The launcher itself, not a hand-run agent, started every first and restart run except the
forced-replacement step, which ran the launcher's last step directly for the reason above.

## Model

Requested: claude-sonnet-5-5, effort high. Observed model id: claude-sonnet-5-5; effort not independently verified.
