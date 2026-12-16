---
id: T003
title: Extract session orchestration from the Windows agent into Shared
milestone: M2
status: done
depends_on: ["T001"]
area: ["src/Shared/FocusManager.Core/**", "src/Shared/FocusManager.Application/**", "src/Windows/FocusManager.Agent/**", "tests/Shared/**", "docs/architecture/decisions/**", "FocusManager.sln", "*.slnf"]
---

# T003 — Extract session orchestration from the Windows agent into Shared

## Goal

Put desktop session orchestration in shared code so that Windows and Linux agents use one implementation without changing Windows behavior.

## Sources

Legacy classification: type `refactor`; platform `shared`; priority `high`.

Requirement identifiers: `SM-001`, `SM-002`, `SM-003`, `SM-004`, `SM-005`.

Legacy ADR associations: ADR-0005, ADR-0007.

[Study mode](../docs/spec/study-mode.md), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md), and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

`src/Windows/FocusManager.Agent/Services/AgentHostedService.cs` currently combines the Windows named-pipe IPC server, the WinForms tray (moves to Tauri in T016), and session logic: on/off state, snapshots, monitor start/stop ordering, site policy application, snapshot-based event filtering, and rule evaluation. The session logic is common to both desktop agents.

## Scope

In scope:
1. Define required ports in `FocusManager.Core/Abstractions`, for example `IAppLaunchMonitor`, `IAppBlocker`, `ISiteFilter` (apply/clear), `ISessionSnapshotProvider`, and `IFolderMonitor`. Avoid Windows concepts such as HWND or the registry; process identifiers are allowed.
2. Implement a `SessionController` or equivalent in `src/Shared`: state, session start/end, recovery after restart, and routing events to rules and blockers. If size warrants a `FocusManager.Application` project, add an ADR.
3. Adapt existing Windows `ProcessStartMonitor` / `AppEnforcer` / `SiteEnforcer` / `ExplorerMonitor` / `FolderEnforcer` implementations. Leave IPC and delegation in `AgentHostedService`.
4. Add shared unit tests with fake ports.

Out of scope:
- Profiles, triggers, and protection levels (new model T021, features M5–M9).
- Changes to the IPC protocol.

Planning note (T027, 2026-11-18, from proposed ADR-0009; the ADR is not accepted): the controller must not hold its state in statics or singletons, so that one instance can later exist per OS-user partition (ADR-0009 D1, D5), and site and folder ports must be keyed by their target rather than assumed to be unique. This requirement is cheap to meet now, does not change Windows behavior, and is harmless if the ADR changes. It is added as acceptance criterion 4.

## Acceptance Criteria

1. `AgentHostedService` contains no session state, snapshot, or enable/disable sequencing logic.
2. Controller tests cover SM-002, SM-003, SM-004, and SM-005 (Windows host). Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1). (passing on Linux).
3. Manual checks on Windows confirm unchanged Windows behavior.
4. A shared test builds two controller instances with independent fake ports and shows that session state, snapshots and events of one do not affect the other.

## Checks

- Run `dotnet test FocusManager.Shared.slnf` (Windows host), including controller cases for SM-002–SM-005. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1). (Linux-host run).
- Run `dotnet test FocusManager.Windows.slnf` on Windows.
- Use `Start-FocusManager.cmd` on Windows to check start/end, snapshot behavior, and restart recovery; inspect `AgentHostedService` for remaining orchestration logic.

## Open Questions

None

## Result

Session orchestration has been extracted from the Windows agent into shared `FocusManager.Core`:

- **OS-independent ports (`src/Shared/FocusManager.Core/Abstractions/`)**:
  - `IAppLaunchMonitor` (`AppLaunchedEvent`), `IAppBlocker`
  - `ISiteFilter` (keyed by `string targetKey`)
  - `IFolderMonitor` (`FolderOpenedEvent` carrying opaque `string TargetKey` and `string FolderPath`), `IFolderBlocker` (keyed by opaque `string targetKey`)
  - `ISessionSnapshotProvider` (`CapturedSessionSnapshot` capturing the running PIDs; the folder snapshot added by the 2026-12-12 review fix was removed again on 2026-12-16, see "Folder exemption fix")
- **Shared controller (`src/Shared/FocusManager.Core/Session/SessionController.cs`)**:
  - `sealed` instance-scoped `SessionController` with no static mutable state or singletons; owns session on/off state, persistence via `IWhitelistStore`, process snapshot capture and filtering (`SM-003`; folders have no snapshot), monitor start/stop ordering with fault isolation, target-keyed site policy apply/clear (`ISiteFilter`), restart recovery (`SM-002`), live whitelist reload (`SM-005`), clean session stop/disable (`SM-004`), and rule-gated routing to `IAppBlocker`/`IFolderBlocker`.
  - Kept inside `FocusManager.Core` (no new `FocusManager.Application` project, ADR, or `.sln`/`.slnf` edits required).
- **Windows adapters & host (`src/Windows/FocusManager.Agent/`)**:
  - `ProcessStartMonitor` (`IAppLaunchMonitor`), `AppEnforcer` (`IAppBlocker`), `SiteEnforcer` (`ISiteFilter`), `ExplorerMonitor` (`IFolderMonitor`), `FolderEnforcer` (`IFolderBlocker`), `SessionSnapshotService` (`ISessionSnapshotProvider`), and `ExplorerTargetKey` (encodes/decodes Explorer window handle + shell window index to opaque `string` keys).
  - `AgentHostedService` now contains only named-pipe IPC handling, `SessionController` lifecycle delegation, diagnostic forwarding, and `TrayHost` wiring — no session state, snapshot, or enable/disable sequencing logic (AC 1).
  - `Program.cs` registers the new port interfaces and `SessionController` while preserving `AddWindowsPathRules()`.
- **Tests**:
  - Added `tests/Shared/FocusManager.Core.Tests/SessionControllerTests.cs` (12 tests after the 2026-12-16 folder fix; originally 10; covering `SM-002`, `SM-003`, `SM-004`, `SM-005`, monitor startup fault tolerance, and AC 4 two-controller isolation with independent fake ports and target keys).
  - Updated `tests/Windows/FocusManager.Agent.Tests/IpcContractSchemaTests.cs` and added `tests/Windows/FocusManager.Agent.Tests/WindowsSessionPortsTests.cs` (4 tests covering Windows port adapters).

### Independent review and fixes (2026-12-12)

> Superseded in part on 2026-12-16: the folder snapshot described in this section (initial folder path per target key, one-time exemption, `ConsumeInitialSnapshotFolderEvent`, `SnapshotTargetChangedBeforeFirstMonitorEvent_IsNotExempt_SM003`) was removed by the L1 decision below; limitations (a) and (b) no longer apply. The process snapshot is unchanged.

An independent read-only tier-2 review (Codex worker `ctx_badf5965a58f`, verdict **accept with fixes**) found one P2: `SessionController` permanently exempted a snapshot folder target even when that target later navigated to a forbidden folder (SM-003). Fix applied before this recovery (inspected in the current source): the snapshot now keeps the initial folder path per target key (`ISessionSnapshotProvider` → `CapturedSessionSnapshot.ExistingFolderPathsByTargetKey`), and `ConsumeInitialSnapshotFolderEvent` exempts only the first event whose path is equivalent to the initial path (`RuleEvaluator.AreFolderPathsEquivalent`); `SnapshotTargetChangedBeforeFirstMonitorEvent_IsNotExempt_SM003` covers the changed-path case. The reviewer also noted that the inherited startup snapshot recapture is inconsistent with newer SM-002/K1 recovery wording (no new blanket exemption on recovery); this is unchanged legacy behavior and is explicitly deferred to the service tasks (T048/T058 gates), not claimed fixed here. A second independent read-only re-review (Claude `sonnet-high`, 2026-12-12, static only) verified the P2 fix and returned **accept-with-fixes** with these recorded limitations, not fixed here: (a) **behavior change** — HEAD had no folder snapshot (already-open forbidden Explorer windows were blocked on the first poll); the controller now exempts initially open folders once per SM-003, and because recovery/startup re-runs the same capture it also exempts them on service restart, which conflicts with the K1 Q5 recovery wording in `study-mode.md` (the process snapshot already behaved this way at HEAD) — deferred to T058/T048 recovery design, owner gate; (b) an unconsumed snapshot folder key lives until session end (reused `hwnd:idx` could be exempted once; fails safe otherwise); (c) if `ISiteFilter.ClearAsync` throws, in-memory state stays enabled (same ordering as HEAD).

### Checks

- `dotnet test FocusManager.Shared.slnf --nologo` and `dotnet test FocusManager.Windows.slnf --nologo` (Windows host, verified 2026-12-12 after all Wave 6 fixes): **verified** — Shared: `FocusManager.Core.Tests` 445, `FocusManager.Persistence.Sqlite.Tests` 36 (481 total, 0 failed, 0 skipped); Windows: 636 passed (`Core` 445, `Sqlite` 36, `Agent` 59, `Platform.Windows` 96, 0 failed, 0 skipped), including 10 `SessionControllerTests`.
- `node contracts/generate.mjs --check`, `node contracts/validate-profile-model.mjs`, `git diff --check` (2026-12-12): **verified** (no drift; 8 valid / 8 invalid examples; 17 composition cases; no whitespace errors).
- VS `MSBuild.exe src/Windows/FocusManager.App/FocusManager.App.csproj` (`/p:Configuration=Debug /p:Platform=x64`, 2026-12-12): **verified** (`MSBUILD_EXIT=0`).
- Linux-host execution of `dotnet test FocusManager.Shared.slnf`: **not verified**; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1), not waived.
- Interactive Windows launch via `Start-FocusManager.cmd` (AC 3), disposable VM `T055-VM` (snapshot `t013-owner-ready`, revision 4e67755, source manifest identical to git; 2026-12-16): **verified** for session start (UI switch, persisted), application blocking, folder blocking (direct open and navigate-back), release at session end, and restart recovery of the persisted session after a controlled agent stop and after a forced agent replacement. Evidence: [live-session-2026-12-16.md](../docs/reviews/evidence/T003/live-session-2026-12-16.md). Website blocking was accepted by the owner on 2026-12-16 (T013, decisions Q5) and was not retested.
- AC 1 inspection of `src/Windows/FocusManager.Agent/Services/AgentHostedService.cs` (2026-12-16, 227 lines read in full): **verified**; only the IPC pipe loop, `SessionController` delegation (lines 39-78, 160-181), diagnostics forwarding and tray wiring remain; no snapshot, session flag or enable/disable sequencing (a grep for the snapshot and port names has no match).
- Restart recovery sweep (K1 Q5, SM-002): **not met, observed live, known deferred item**. After recovery the agent recaptured its startup snapshot ("Snapshot captured ... 115 active processes and 1 open folder targets") and left an already-running forbidden application and an already-open forbidden folder untouched; only new launches and opens were enforced. This is the inherited startup snapshot recapture already recorded above (T058/T048 gates), not a new defect.
- Live observations that are not defects: a full `Start-FocusManager.cmd` run during an active session fails because the agent closes `vswhere.exe` and `MSBuild.exe` (not on the application allow-list); the tray Exit menu of the elevated agent could not be opened for the controlled stop, so the agent was stopped with Ctrl+C (same `StopAsync`) instead.

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. The open item was AC3 (isolated Windows session lifecycle check); the live VM check of 2026-12-16 (above) verified it for Windows except the folder snapshot exemption at start and recovery, a behavior change from the pre-refactor agent (see below); the K1 Q5 recovery sweep stays with T058/T048. The Linux run of AC2 moved to [T155](T155-run-deferred-linux-work-after-j1.md).

Orchestrator (L2-1219, 2026-12-16): evidence inspected (text scanned for the guest credential, guest and host user names with no hits; screenshots show guest screens and synthetic `FMT003` data only). Status `review`; L1 accepts under the owner's delegation (T148). The independent batch review of this evidence is pending and will be recorded here. Worker: claude-sonnet-5-5 high (requested; effort not independently verified).

Independent batch review on 2026-12-16 (Codex gpt-6.1-sol high, fresh chat, review-checkpoint `fm1219-t003t007`, revision a9e472e). AC1 was independently verified against the source. One P2 finding was confirmed by the orchestrator against `bf62159^:src/Windows/FocusManager.Agent/Services/AgentHostedService.cs` (`OnFolderOpened` enforced every forbidden folder event with no snapshot filter). AC3 "unchanged Windows behavior" is therefore not fully met. Already-open folders are exempted once at session start (SM-003) and again after recovery (S7a), which conflicts with K1 Q5. The evidence verdict was corrected and the status set to `partial`. Open item: either the T058/T048 recovery sweep, or acceptance of the folder snapshot behavior change by the competent authority (L1 under T148, or the owner). No product code was changed.

L1 decision (2026-12-16, msg_f88a3ba7150f): the folder exemption at start and after recovery is not accepted. SM-003 as superseded by A6 and D2 (decisions O) and K1 Q5 requires immediate blocking with no initial exemptions, and AC3 requires unchanged Windows behavior. The fix is inside T003, not a new task: remove the already-open-folder exemption (match `bf62159^` `OnFolderOpened`), keep the application snapshot, add no closing sweep (T058/T048), then re-check live. Status `in_progress`.

### Folder exemption fix (2026-12-16)

Worker: claude-sonnet-5-5 high (requested; effort not independently verified). Uncommitted work on top of 4715140 when written; `git diff HEAD -- src tests` SHA-256 `988643688acf620cad2c9ab4abe04c1be7b86d456666c745da6b5bd4d8cff2bd`.

- **Fix**: the already-open-folder exemption is removed. `SessionController.HandleFolderOpenedAsync` again evaluates every folder event against the rules (as `bf62159^` `AgentHostedService.OnFolderOpened` did); the folder snapshot state and `ConsumeInitialSnapshotFolderEvent` are gone. `CapturedSessionSnapshot` is now `(ExistingProcessIds, CapturedAtUtc)`; the folder path map and `ExistingFolderTargetKeys` were removed because nothing else used them. `SessionSnapshotService` is parameterless again and no longer reads Explorer; the unused public `ExplorerInterop.CaptureOpenFolders` was removed (the polling refactor `TryReadOpenFolders` stays; behavior preserving). The enabled log line no longer reports open folder targets. The application snapshot, site behavior and the key-per-instance design (AC4) are unchanged; no closing sweep was added (T058/T048). `RuleEvaluator.AreFolderPathsEquivalent` and its own test stay (public rule API, not part of this change). `docs/spec/study-mode.md` already requires immediate blocking and mentions no folder exemption, so no spec text changed.
- **Tests**: `SessionControllerTests`: `SnapshotExemptsAlreadyOpenAppsAndFolders_AndBlocksNewDisallowedOnes_SM003` became `SnapshotExemptsAlreadyRunningApps_ButNotAlreadyOpenFolders_AndBlocksNewDisallowedOnes_SM003`; `SnapshotTargetChangedBeforeFirstMonitorEvent_IsNotExempt_SM003` was replaced by `FirstFolderEventForForbiddenFolderAfterSessionStart_IsBlocked_NoInitialFolderExemption_SM003` (first event, repeated event, navigation and allowed folders after a manual start) and `FirstFolderEventForForbiddenFolderAfterRecovery_IsBlocked_NoInitialFolderExemption_SM002_SM003` (controller started with persisted enabled state, first event through the monitor, allowed folder and subfolder). The snapshot fake, `SetStudyModeAsync_False...SM004` and the two-controller isolation test (`..._AC4`) no longer use folder snapshots; the isolation test still checks per-instance folder rules and blockers. `WindowsSessionPortsTests` uses the parameterless `SessionSnapshotService`.
- **Checks** (2026-12-16, Windows host): `dotnet test FocusManager.Shared.slnf --nologo` **verified** (Core 1194, Sqlite 276, 0 failed); `dotnet test FocusManager.Windows.slnf --nologo` full run **verified** (Core 1194, Sqlite 276, Agent 76, Platform.Windows 220, 0 failed, 0 skipped); VS Community MSBuild `FocusManager.Windows.slnf /restore /m /p:Configuration=Debug /nologo /v:minimal` **verified** (exit 0, including WinUI); `git diff --check` **verified** (no whitespace errors in the changed files). Linux-host execution stays **not verified** (T155, J1).
- **Live re-check** on `T055-VM` from snapshot `t013-owner-ready` (never `os-only`), `Start-FocusManager.cmd`, synthetic data: **verified**. F1 a forbidden folder open before session start was blocked on the first monitor poll after ON (about 3 s), and reopening and navigating to it were blocked; F2 the same after a controlled agent stop and relaunch (the window opened while the agent was down was blocked 2 s after the agent started; reopen and navigate blocked); F3 allowed folder and subfolder stayed; F4 allowed application ran and the forbidden one was closed. Evidence: [live-session-2026-12-16-fix.md](../docs/reviews/evidence/T003/live-session-2026-12-16-fix.md) (provenance: manifest of 337 files identical to `git archive` of the tree, 6 differing files, guest build exit 0). This closes the AC3 exception of the first live session for folders; the process-snapshot and recovery-sweep item (K1 Q5, T058/T048) is unchanged.

Orchestrator (L2-1219, 2026-12-16): fix diff inspected; `dotnet test FocusManager.Windows.slnf` (full) rerun by the orchestrator: 0 failed (Core 1194, Sqlite 276, Agent 76, Platform.Windows 220); `git diff --check` clean; evidence scanned for credential, guest and host user names with no hits. All Windows criteria (AC1, AC3, AC4; AC2 Windows host) verified; status `review`. Independent review on 2026-12-16 (Codex gpt-6.1-sol high, fresh chat, review-checkpoint `fm1219-t003fix`, revision f3843ed; chosen because Codex was below its 90% weekly soft reserve): **no findings**. The reviewer reran the full Windows tests (1766 passed, 0 failed), matched the evidence source-diff hash, traced the Explorer initial poll through folder enforcement against `bf62159^` `OnFolderOpened`, and found no remaining folder exemption, unchanged process-snapshot and site behavior, and no closing sweep. Worker: claude-sonnet-5-5 high (requested).

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)): AC1, AC4 and the Windows part of AC2 are verified; AC3 is verified live on the isolated VM for applications and folders after the folder exemption fix (f3843ed), with Windows websites resting on the owner's acceptance after T013 ([decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)); the independent review of the fix found nothing. The Linux part of AC2 is in [T155](T155-run-deferred-linux-work-after-j1.md). The K1 Q5 closing sweep and the application snapshot remain with T058/T048.
