---
id: T055
title: Verify Windows SQLite startup and restarts
milestone: M1
status: done
depends_on: []
area: ["docs/reviews/evidence/T055/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/**", "tasks/T055-verify-windows-sqlite-startup-and-restarts.md"]
---

# T055 — Verify Windows SQLite startup and restarts

## Goal

Close the real Windows lifecycle evidence gap in T002 using synthetic current/legacy SQLite data in an isolated Windows environment, with no interaction with the owner's live data or processes.

## Sources

- [Review and startup boundaries](../docs/reviews/2026-11-18-uncommitted.md), [T002](T002-restore-sqlite-storage.md), [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md).
- [Windows requirements](../docs/spec/platforms/windows.md), [folder requirements](../docs/spec/folders.md), [architecture](../docs/architecture/README.md).
- Existing `Start-FocusManager.cmd`, `scripts/windows/Start-FocusManager.ps1`, `scripts/windows/Start-FocusManager.AgentElevated.ps1`, `src/Windows/FocusManager.Agent/Program.cs`, SQLite store and migration tests.
- Owner instruction on 2026-11-18: halt all Linux development until explicit owner resumption.

## Scope

The owner authorized provisioning a disposable Windows VM. Use revision 950d842 for the isolated launcher checks. Concurrent T029 edits and host test files are excluded.

In scope: prepare a verified isolated Windows user/session or VM, use the existing real agent/UI/launcher, and record startup, current-schema persistence, restarts and old-schema migration with synthetic fixtures. Add a focused storage regression test only if the lifecycle investigation exposes a concrete coverage gap. This verifies unaccepted T002 work; it consumes no accepted new feature output, so `depends_on: []` is intentional and does not accept T001/T002. Default handoff order is after T054; if started independently, record which source state was tested and repeat affected scenarios after relevant changes.

Out of scope: changing production startup/storage/IPC/service architecture; using the owner's real database or terminating the owner's processes; implementing T007/T012; Linux tooling/provisioning/execution/research. No Linux environment is required for this task. If safe Windows isolation is unavailable, record a concrete blocker and the missing environment rather than fabricating results or modifying production behavior solely to obtain a test.

## Acceptance Criteria

Use a disposable Windows VM or dedicated test machine where possible. A second Windows account/session on
the owner's current machine alone is not sufficient isolation: named pipes and elevated process-by-name
cleanup can cross session boundaries. Any alternative must demonstrate separation of every affected resource
before the real launcher runs; otherwise record the missing VM/machine as the execution blocker.

1. Evidence identifies the isolated Windows identity/session or VM, source revision/diff, actual database path and fixture hashes, and explains why startup cannot affect the owner's database, processes, IPC or registry state. Paths/account labels are sanitized where appropriate.
2. With no database configuration, a fresh real agent/UI launch initializes SQLite at the expected per-user location; synthetic app/folder/site values saved through the application remain after a complete agent/UI stop and restart. Record actual processes/exit status or other observed startup evidence; a build alone is insufficient.
3. A synthetic pre-`allow_subfolders` schema, based on the existing historical schema/tests, opens through the real agent lifecycle. Existing rows remain readable, migration/default semantics match T002, and subsequent save plus restart preserves the data. Keep original and resulting fixture hashes/schema evidence.
4. Applicable automated Windows/Shared checks pass or failures are diagnosed and recorded independently of the manual observations. Restore/close only the synthetic environment's processes and fixtures; record cleanup without touching owner resources.
5. Evidence and limitations are stored under `docs/reviews/evidence/T055/`, T055 enters `review`, and T002's AC1 coverage is accurately reported. T002 acceptance still belongs to the owner; Linux verification is deferred under owner hold.

## Checks

- Before launching, inspect `Program.cs` and both launcher scripts. Confirm the actual Windows identity used after elevation, effective `Environment.SpecialFolder.LocalApplicationData`, named-pipe scope, process-name stop behavior and registry effects in the isolated environment. A copied repository, changed working directory or `LOCALAPPDATA` environment override alone is insufficient isolation.
- Use `Start-FocusManager.cmd` **only inside the verified isolated Windows environment**. Observe fresh startup, save identifiable synthetic data through UI, stop only the isolated environment's app/agent, relaunch, and compare persisted values. Record exact commands/manual steps actually used; no isolated account/VM provisioning command is currently prescribed by the project.
- In the same isolated environment, install the synthetic historical database fixture at the effective agent path while its app/agent are stopped. Start, inspect migrated values/schema, save, restart and compare. Derive fixture setup from the actual storage schema/tests, record SQL/commands in evidence, and do not substitute an arbitrary database for legacy-format coverage.
- Run `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` on Windows. Use Visual Studio MSBuild as supported by the existing launcher for a full UI build; record the actual resolved executable/command and outcome. Distinguish a CLI MSB4062 failure from the baseline/tooling evidence in the review.
- Inspect evidence for confidential data, validate links and run `git diff --check` for assigned files. No Linux checks are permitted pending owner resumption.

## Open Questions

None for the verification scope. Availability of a safe isolated Windows environment is an execution prerequisite to establish before launch; if unavailable, report it as a blocker rather than changing the task's acceptance criteria.

- The Folders-page rewrite observed in the 2026-12-16 run is recorded as [T146](T146-stop-winui-folders-page-rewrite-on-open.md); its owner question is there.

## Result

Review, 2026-12-16; independent batch review REVIEW-B3 (Codex gpt-6.1-sol high, at 04471b4) found no defects: the committed evidence supports AC1-AC5 and G1-G6/A/B/C at 950d842, the A6/B5/C2 deviations are honestly classified, and no credentials or personal data were found. Accepted on 2026-12-16 (see the end of this Result); the Folders-page rewrite is T146. Evidence: [toolchain-session-2026-12-16.md](../docs/reviews/evidence/T055/toolchain-session-2026-12-16.md) with raw reports, UI dumps, test logs and screenshots in [run-2026-12-16/](../docs/reviews/evidence/T055/run-2026-12-16/). Requested worker: Tier-2 advanced_executor, Sonnet 5.5 / high; observed model id `claude-sonnet-5-5`, effort not independently verified. No delegation or commit was performed. ROADMAP.md and STATUS.md were not edited (coordinator-owned). Tested revision: `950d84290a7cbe6fb21276f83464e12bcf74cab4`.

**Verified:**

- **AC1.** Isolated identity: `T055-VM` (Windows 11 Enterprise LTSC Evaluation 26100, own VDI, NAT only, no shared folders, clipboard, drag and drop, USB, audio, serial or VRDE), account label `guest-user`, split-token administrator. Source: archive of `950d842` (SHA256 `4c6bcc89...b42`, 491 files equal `git ls-tree`), launcher and store files equal `git show`. Database path `C:\Users\guest-user\AppData\Local\FocusManager\focusmanager.db`. Fixture hashes: legacy `87af8b14...2f55`, current `02be3c2e...507c`. Isolation reasoning and G1-G6 are in the evidence.
- **AC2.** G4 clean, then the real `Start-FocusManager.cmd` (visible UAC consent) started agent, UI and pipe as `guest-user`, created the database with the current schema and no rows; app, three folders and two sites saved through the UI survived a graceful stop and relaunch; a second launch replaced the running agent with one new agent.
- **AC3.** The pre-`allow_subfolders` fixture (hash equal to the fixture) opened through the real agent: rows readable, column added with default `0` (B3), flag set and new site saved (B4), values survived restart (B5). Also a current-schema fixture (C1-C4): checked flag displayed, unchecked, app added, restart preserved it. Per-step hashes and schema reports are in the evidence.
- **AC4.** In the guest at `950d842`: `dotnet test FocusManager.Shared.slnf` exit 0 (501 passed) and `dotnet test FocusManager.Windows.slnf` exit 0 (730 passed, 0 failed); the full Windows solution, including the WinUI app, built with VS MSBuild 18.13.1 (`C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe`), exit 0; no CLI MSB4062. Only the guest's processes and fixtures were closed; the guest was powered off and `VBoxManage list runningvms` is empty.
- **AC5.** Evidence and limitations are stored under `docs/reviews/evidence/T055/`. **T002 AC1 coverage:** the real Windows lifecycle (fresh start, save, restart, legacy migration, current-schema reopen) is now evidenced at `950d842` on one VM; acceptance of T002 still belongs to the owner. Linux untouched (hold J1).

**Deviations and observations (not failures of an acceptance criterion):** (1) hash was **not** unchanged after read-only restarts in A6, B5 and C2 (runbook expectation); in all three the Folders page showed "Status: saved" on opening because a stored folder had *Allow subfolders* on, which triggers a full `SaveWhitelist` rewrite (ids renumber, values unchanged). B2 and C4 (all flags off) wrote nothing. Probable cause: the load guard in `FoldersWhitelistPage` is cleared before the check boxes raise `Checked` (code reading, not debugger-confirmed). This is a candidate follow-up task for the coordinator; no production code was changed. (2) The launcher builds without restore, so a fresh checkout needs an explicit `/t:Restore` first. (3) The UI needs Windows App Runtime 1.8; when it is missing the launcher still exits 0 with "FocusManager started." and the UI shows a dialog. (4) Windows Update services were disabled in the guest after a restart notification appeared. (5) Graceful stop of the elevated agent needs real keyboard input on the tray menu (UIPI blocks synthetic mouse clicks).

**Not verified / limits:** optional A7 (simulated crash) not run; study mode, enforcement, browser policy, service/session-0 behavior and reboot persistence are outside the runbook; one VM, one revision; no CI result is claimed. Snapshots: `os-only` `626f76cf-5ac9-42ea-8821-c62aa50f09dc` (untouched), `toolchain-ready` `d81b3fa5-cf69-4e50-aaae-fff6a0c4e5d7` (reusable by T013), `toolchain-ready-appruntime` `6c0839e0-b2b6-426e-b7ff-4853147e5de2` (current). Worker checkpoint: `.agent-local/checkpoints/t055/worker.md`.

### Earlier sessions

2026-12-15 continuation (partial on owner stop; superseded by the 2026-12-16 result above). Evidence: [toolchain-session-2026-12-15.md](../docs/reviews/evidence/T055/toolchain-session-2026-12-15.md), [vm-session-2026-12-15.md](../docs/reviews/evidence/T055/vm-session-2026-12-15.md). The VM was left powered off with snapshot `os-only` and an unfinished Visual Studio install; G4 and source/fixture hashes were verified, no launcher scenario ran.


2026-12-15 session (worker, handed over mid-task by the coordinator; status deliberately left `in_progress`, ROADMAP/STATUS not edited). Evidence: [vm-session-2026-12-15.md](../docs/reviews/evidence/T055/vm-session-2026-12-15.md). **Verified:** T055-VM is a separate Windows 11 Enterprise LTSC Evaluation 26100 guest (own VDI, NAT, no shared folders, clipboard/drag-drop/USB/audio/serial/VRDE off), guest account is a split-token administrator (G1, G2, G5), a clean `os-only` snapshot exists (G3, taken before any toolchain or FocusManager), and the guest reaches the Internet for guest-side toolchain download. **Not run:** G4 start check, guest toolchain install (.NET SDK 10.0.103, VS 18 MSBuild), source/fixture transfer, scenarios A/B/C, cleanup, so AC1 is partly verified (isolation facts yes; source revision, DB path and fixture hashes in the guest no), AC2 and AC3 are not verified, AC4 host results (Shared 501, Windows 730 on 950d842, reported by the coordinator, not re-run here) are not independently recorded in this task, AC5 is open. No FocusManager process, launcher, database or registry key was touched on host or guest. No new owner question arose; UAC stays at its default and consent is to be given by VBox keyboard input. Next step: install the toolchain in the guest (`.agent-local/fm1214-vm/guest/setup-tools.ps1`), snapshot `toolchain-ready` from a powered-off or saved VM (a live snapshot of the 4 GB guest took about 80 minutes), then follow the runbook from G4 with source revision 950d842.

Owner stop on 2026-12-14. The supervisor observed the Windows 11 evaluation desktop and saved T055-VM. Guest prerequisites and real launcher checks are still pending.

2026-11-18, executor tier 2. **Blocked at the execution prerequisite: no safe isolated Windows environment exists on the machine that holds the repository.** The real launcher, agent and UI were not started; no application database, process, registry key, named pipe or service was touched; no substitute check was run. Evidence index: [docs/reviews/evidence/T055/README.md](../docs/reviews/evidence/T055/README.md).

**Missing environment and smallest owner action:** a disposable Windows 10/11 x64 VM or dedicated test machine, then execution of [runbook.md](../docs/reviews/evidence/T055/runbook.md) in it (prepared, not executed). Facts: the host is Windows 11 Home with no Hyper-V manager and no Windows Sandbox binaries; VirtualBox 7.1.10 is installed but registers only a Linux guest and no Windows image was found in the searched user folders; a second account on the host is not isolation and is unsafe because the only enabled administrator is the owner account, so the elevated agent would use the owner's `LocalApplicationData` (database exists) and `HKCU`, the pipe name is machine-wide and the launcher stops every `FocusManager.Agent` by name. Details: [environment-inspection.md](../docs/reviews/evidence/T055/environment-inspection.md), [code-trace.md](../docs/reviews/evidence/T055/code-trace.md).

Verified: read-only environment inspection; read-only code trace (static reading, nothing executed); fixture schemas match `git show` of the store at commits `5f2e7e7`, `f7abfaf` and `31e6e31`; `fixture_tools.py` create/report run once in the session scratch directory only. Not verified: AC1 (isolated identity, database path and hashes), AC2 (fresh start and restart), AC3 (pre-`allow_subfolders` database through the real agent), and AC4 (this task's author did not run `dotnet test`; the main agent runs both slnf suites). Failed: `Get-WindowsOptionalFeature -Online` needs elevation, so feature state is unverified (file and command checks used instead). Added, written but **not run or compiled**: `SqliteWhitelistStoreRestartLifecycleTests` in `tests/Shared/FocusManager.Persistence.Sqlite.Tests/`, a storage-level combination of legacy open, save and repeated restarts that does not replace real-agent evidence.

T002 AC1 remains **partly verified**: store tests cover persistence across store instances and legacy migration; the real startup, restart and legacy-database lifecycle has no evidence. Nothing here accepts T001 or T002; Linux was not touched (hold J1). Status stays for the main agent to set (blocked until the environment exists). Completion enters `review`; owner acceptance is required for `done` and is not acceptance of T002 by itself.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks.
