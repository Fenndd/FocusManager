# T003 live re-check after the folder exemption fix, 2026-12-16

Follow-up to [live-session-2026-12-16.md](live-session-2026-12-16.md). That session found one deviation from AC3: the
refactored `SessionController` exempted the first event of every folder that was already open when the session started or
was recovered. L1 decided on 2026-12-16 that this exemption is not accepted (SM-003 as superseded by A6 and D2, K1 Q5; AC3
requires unchanged Windows behavior). This file records the live re-check of the fix. Synthetic data only, everything inside
the disposable VM `T055-VM`; nothing on the host (database, registry policies, pipes, processes) was touched. The guest
account is written `guest-user`; the file and the screenshots were checked for the credential, the guest name, host user
names and `C:\Users\` paths (guest screens only, `FMT003` synthetic data).

## Verdict

| Scenario | Result |
| --- | --- |
| F1 a forbidden folder opened before the session starts is blocked on its first event after session ON; reopening and navigating to it during the session is blocked | PASS |
| F2 the same after a controlled agent stop and relaunch in the middle of the session (recovery) | PASS |
| F3 an allowed folder and its subfolder stay usable | PASS |
| F4 application behavior unchanged (allowed application runs, forbidden one is closed) | PASS |

AC3 "unchanged Windows behavior" is met for the folder snapshot: an already-open forbidden folder is now blocked at start
and after recovery, as in the pre-refactor `AgentHostedService.OnFolderOpened` (`bf62159^`), which evaluated every folder
event against the rules with no snapshot filter. The application (process) snapshot is unchanged and was not part of this
fix (applications already running at start or recovery stay exempt, known deferred item T058/T048). No closing sweep was
added: an already-open forbidden folder is blocked by the monitor's first poll, not by a sweep (T058/T048).

## Provenance

- Code under test: the working tree on top of revision 4715140, **uncommitted** at the time of the check. The `src` and
  `tests` content of HEAD 095c51a is the same as 4715140 (the later commit changes documents only). The change is 6 files:
  `SessionController.cs`, `ISessionSnapshotProvider.cs`, `SessionSnapshotService.cs`, `ExplorerInterop.cs` (removal of the
  unused `CaptureOpenFolders`), `SessionControllerTests.cs`, `WindowsSessionPortsTests.cs`. `git diff HEAD -- src tests`
  SHA-256 `988643688acf620cad2c9ab4abe04c1be7b86d456666c745da6b5bd4d8cff2bd`.
- Transfer: one way from the host through `VBoxManage guestcontrol copyto` of a zip made with `git archive` of a tree built
  from HEAD plus the working-tree versions of `src`, `tests`, `scripts`, `Start-FocusManager.cmd`, `global.json`,
  `Directory.Build.props` and both `.slnf` files (zip SHA-256
  `b71c6ec6ea27826f94bf8f32759f18c1194b6219bb81ec643e73b498d38870a2`; manifest file SHA-256
  `d8efba929ac8226c103dceb4fca23fa02e35c754175af58dd61ccebb8ec0e426`, 337 files). Against `git archive HEAD` of the same
  paths exactly the 6 files above differ. In the guest the old `src`, `tests` and `scripts` were deleted and the zip was
  extracted into `C:\t055\fm`; all 337 files were compared by SHA-256 with the manifest (0 mismatches, no extra files under
  `src`, `tests`, `scripts`). Guest build: VS 18 MSBuild `FocusManager.Windows.slnf /restore`, exit 0.
- Environment: VirtualBox 7.1.10, guest Windows 11 Enterprise LTSC Evaluation 26100, NAT, no shared folders. The VM was
  restored from snapshot `t013-owner-ready` first (never `os-only`); no snapshot was created, changed or deleted. Guest clock
  PST (UTC-08:00). UAC stayed at its default and was answered with real VirtualBox keyboard input (`Alt+Y`).
- Clean start: no `FocusManager*` process, data directory or `HKCU\Software\FocusManager` key, no Chrome `URLAllowlist` or
  `URLBlocklist`. The `Opera Stable` autostart value was removed and the autostarted browsers were closed (guest only, as in
  the earlier session). No browser was used and no site rule exists (sites = 0).
- Fixtures: `C:\FMT003\Apps\FMT003Allowed.exe`, `FMT003Blocked.exe` (windowed test programs built with the in-box C#
  compiler), folders `C:\FMT003\Allowed`, `C:\FMT003\Allowed\Child`, `C:\FMT003\Forbidden`. Rules set through the real UI:
  Applications `FMT003 Allowed`; Folders the default `System Root (C:)` = `C:\` (non-recursive) plus `FMT003 Allowed` =
  `C:\FMT003\Allowed` with *Allow subfolders* on; Sites none.
- Launch: `Start-FocusManager.cmd` from `C:\t055\fm` in the interactive guest session (build, elevated agent, UI), exit 0.
  Observation scripts ran in the interactive session through a queue runner (Explorer window state through
  `Shell.Application`, process liveness); the agent console lines are screenshots of the real console.

## Spec references

SM-001 start and end, SM-002 recovery, SM-003 blocking with no initial exemptions (A6/D2 in decisions O, K1 Q5; folder
opening and website navigation remain subject to their own rules), `docs/spec/study-mode.md`.

## Scenarios

### F1 forbidden folder open before the session starts

Steps: with the session OFF, open `C:\FMT003\Forbidden` in Explorer (control). Switch Study Mode to ON in the UI. Watch the
window list and the agent console. Then, with the session ON, reopen `Forbidden` in Explorer, open `Allowed` and
`Allowed\Child`, and navigate the `Allowed` window to `Forbidden` (`Navigate2`).
Expected: with the session OFF nothing is blocked (SM-001). After ON the already-open forbidden window is blocked on the
first monitor poll, not exempted (SM-003). Reopening and navigating to it are blocked; allowed folders stay.
Observed:
- Control, session OFF: the `Forbidden` window opened and stayed (about 4 s to appear).
- After ON the `Forbidden` window disappeared about 3 s after the agent's snapshot line (guest time 13:53:55; a bound from
  300 ms polling and the UI driver's start-up). Console (screenshot
  `screenshots/fix-f1-console-already-open-forbidden-blocked.png`): "Study mode enabled. Snapshot captured at
  2026-12-16T21:53:55Z with 127 active processes. AppMonitorStarted=True, FolderMonitorStarted=True." (no folder count any
  more) immediately followed by "Blocked folder open: C:\FMT003\Forbidden. Reason: Folder is not present in whitelist..
  CorrectiveActionApplied: True".
- Reopening `Forbidden` during the session: no window stayed (the window list never held it) and the console shows a second
  "Blocked folder open" line. Navigating the `Allowed` window to `Forbidden`: the window showed `Forbidden` for about 0.3 s
  and was back on `Allowed` after 0.8 s; third "Blocked folder open" line
  (`screenshots/fix-f1-console-reopen-and-navigate-blocked.png`).
Result: PASS.

### F2 same after an agent restart in the middle of the session

Steps: session ON; stop the agent gracefully with `Ctrl+C` in its console (the host's `StopAsync`; the tray Exit entry was
not used); the database keeps `study_mode_enabled = 1` and has no side files. With the agent down open `C:\FMT003\Forbidden`
(it stays open, nothing is running). Run `Start-FocusManager.cmd` again (UAC `Alt+Y`) while watching the window list.
Then reopen `Forbidden`, open `Allowed` and `Allowed\Child`, navigate `Allowed` to `Forbidden`.
Expected: the session is restored (SM-002); the already-open forbidden folder is blocked on the first poll after recovery, no
new exemption (K1 Q5, SM-003); allowed folders stay.
Observed: the `Forbidden` window was open with the agent down (about 5 s observed). The agent process started at 14:11:18 and
the window was gone at 14:11:20. Console (`screenshots/fix-f2-console-recovery-already-open-blocked.png`): "Study mode
enabled. Snapshot captured at 2026-12-16T22:11:19Z with 114 active processes. AppMonitorStarted=True,
FolderMonitorStarted=True." then "Blocked folder open: C:\FMT003\Forbidden". Afterwards reopening `Forbidden` and navigating to
it were blocked again, two further console lines (`screenshots/fix-f2-console-after-recovery-folder-and-app.png`).
Result: PASS. This is a change from the earlier session (S7a), where the same window survived recovery.

### F3 allowed folder and subfolder

In both runs (F1 and after recovery): `C:\FMT003\Allowed` appeared after about 2 s and stayed, `C:\FMT003\Allowed\Child` was
added after about 2 s and stayed (allowed with *Allow subfolders*); no "Blocked folder open" line was written for them.
Result: PASS.

### F4 application behavior

With the session ON (and again after recovery): `FMT003Blocked.exe` was gone about 0.4 to 0.5 s after start and the console
shows "Blocked application launch: C:\FMT003\Apps\FMT003Blocked.exe. Reason: Application is not present in whitelist."
(`screenshots/fix-f2-console-after-recovery-folder-and-app.png`); `FMT003Allowed.exe` was alive after 8 s.
Result: PASS (application snapshot and enforcement unchanged).

## Not verified and limits

- Website blocking is not part of this fix and was not retested (no site rule, no browser).
- The recovery sweep of already-running forbidden applications and the "no new snapshot on recovery" wording for processes
  stay with T058/T048 (unchanged inherited process snapshot). The folder case no longer depends on a sweep because every
  folder event is evaluated.
- The tray Exit entry of the elevated agent was not exercised (the console-host stop was used, as before).
- Timings are bounds from polling (about 0.3 s) in a 2 vCPU guest. F1b "reopen" never showed the window in the list: it was
  closed before or at the first listing; the console line is the evidence of the block.
- Windows only (J1): no Linux file was touched and no Linux check was run.
- During the run the first two relaunch attempts failed because the one-at-a-time guest runner was blocked by earlier
  observation jobs; the UAC prompt timed out and the launcher printed "The operation was canceled by the user". The runner
  and the stale jobs were stopped and the relaunch was repeated cleanly. This is a test-driver issue, not a product result.
- Study mode was left ON in the guest database; the VM was powered off and the snapshot `t013-owner-ready` is still the
  current snapshot (not modified); the working disk keeps the modified state.

## Model

Requested: claude-sonnet-5-5, effort high. Observed model id: claude-sonnet-5-5; effort not independently verified.
