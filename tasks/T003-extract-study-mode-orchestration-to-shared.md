---
id: T003
title: Extract session orchestration from the Windows agent into Shared
milestone: M2
status: in_progress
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
  - `ISessionSnapshotProvider` (`CapturedSessionSnapshot` capturing running PIDs and open folder target keys)
- **Shared controller (`src/Shared/FocusManager.Core/Session/SessionController.cs`)**:
  - `sealed` instance-scoped `SessionController` with no static mutable state or singletons; owns session on/off state, persistence via `IWhitelistStore`, snapshot capture and filtering (`SM-003`), monitor start/stop ordering with fault isolation, target-keyed site policy apply/clear (`ISiteFilter`), restart recovery (`SM-002`), live whitelist reload (`SM-005`), clean session stop/disable (`SM-004`), and rule-gated routing to `IAppBlocker`/`IFolderBlocker`.
  - Kept inside `FocusManager.Core` (no new `FocusManager.Application` project, ADR, or `.sln`/`.slnf` edits required).
- **Windows adapters & host (`src/Windows/FocusManager.Agent/`)**:
  - `ProcessStartMonitor` (`IAppLaunchMonitor`), `AppEnforcer` (`IAppBlocker`), `SiteEnforcer` (`ISiteFilter`), `ExplorerMonitor` (`IFolderMonitor`), `FolderEnforcer` (`IFolderBlocker`), `SessionSnapshotService` (`ISessionSnapshotProvider`), and `ExplorerTargetKey` (encodes/decodes Explorer window handle + shell window index to opaque `string` keys).
  - `AgentHostedService` now contains only named-pipe IPC handling, `SessionController` lifecycle delegation, diagnostic forwarding, and `TrayHost` wiring — no session state, snapshot, or enable/disable sequencing logic (AC 1).
  - `Program.cs` registers the new port interfaces and `SessionController` while preserving `AddWindowsPathRules()`.
- **Tests**:
  - Added `tests/Shared/FocusManager.Core.Tests/SessionControllerTests.cs` (10 tests covering `SM-002`, `SM-003`, `SM-004`, `SM-005`, monitor startup fault tolerance, and AC 4 two-controller isolation with independent fake ports and target keys).
  - Updated `tests/Windows/FocusManager.Agent.Tests/IpcContractSchemaTests.cs` and added `tests/Windows/FocusManager.Agent.Tests/WindowsSessionPortsTests.cs` (4 tests covering Windows port adapters).

### Independent review and fixes (2026-12-12)

An independent read-only tier-2 review (Codex worker `ctx_badf5965a58f`, verdict **accept with fixes**) found one P2: `SessionController` permanently exempted a snapshot folder target even when that target later navigated to a forbidden folder (SM-003). Fix applied before this recovery (inspected in the current source): the snapshot now keeps the initial folder path per target key (`ISessionSnapshotProvider` → `CapturedSessionSnapshot.ExistingFolderPathsByTargetKey`), and `ConsumeInitialSnapshotFolderEvent` exempts only the first event whose path is equivalent to the initial path (`RuleEvaluator.AreFolderPathsEquivalent`); `SnapshotTargetChangedBeforeFirstMonitorEvent_IsNotExempt_SM003` covers the changed-path case. The reviewer also noted that the inherited startup snapshot recapture is inconsistent with newer SM-002/K1 recovery wording (no new blanket exemption on recovery); this is unchanged legacy behavior and is explicitly deferred to the service tasks (T048/T058 gates), not claimed fixed here. A second independent read-only re-review (Claude `sonnet-high`, 2026-12-12, static only) verified the P2 fix and returned **accept-with-fixes** with these recorded limitations, not fixed here: (a) **behavior change** — HEAD had no folder snapshot (already-open forbidden Explorer windows were blocked on the first poll); the controller now exempts initially open folders once per SM-003, and because recovery/startup re-runs the same capture it also exempts them on service restart, which conflicts with the K1 Q5 recovery wording in `study-mode.md` (the process snapshot already behaved this way at HEAD) — deferred to T058/T048 recovery design, owner gate; (b) an unconsumed snapshot folder key lives until session end (reused `hwnd:idx` could be exempted once; fails safe otherwise); (c) if `ISiteFilter.ClearAsync` throws, in-memory state stays enabled (same ordering as HEAD).

### Checks

- `dotnet test FocusManager.Shared.slnf --nologo` and `dotnet test FocusManager.Windows.slnf --nologo` (Windows host, verified 2026-12-12 after all Wave 6 fixes): **verified** — Shared: `FocusManager.Core.Tests` 445, `FocusManager.Persistence.Sqlite.Tests` 36 (481 total, 0 failed, 0 skipped); Windows: 636 passed (`Core` 445, `Sqlite` 36, `Agent` 59, `Platform.Windows` 96, 0 failed, 0 skipped), including 10 `SessionControllerTests`.
- `node contracts/generate.mjs --check`, `node contracts/validate-profile-model.mjs`, `git diff --check` (2026-12-12): **verified** (no drift; 8 valid / 8 invalid examples; 17 composition cases; no whitespace errors).
- VS `MSBuild.exe src/Windows/FocusManager.App/FocusManager.App.csproj` (`/p:Configuration=Debug /p:Platform=x64`, 2026-12-12): **verified** (`MSBUILD_EXIT=0`).
- Linux-host execution of `dotnet test FocusManager.Shared.slnf`: **not verified**; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1), not waived.
- Interactive Windows live-host launch via `Start-FocusManager.cmd` (AC 3): **not verified** — requires an interactive desktop/tray and the isolated environment tracked by T055; the live owner database/pipes were not touched.

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. The only open item is AC3 (isolated Windows session lifecycle check). The Linux run of AC2 moved to [T155](T155-run-deferred-linux-work-after-j1.md).
