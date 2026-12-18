---
id: T017
title: Bootstrap the Tauri 2 and React desktop UI
milestone: M2
status: done
depends_on: ["T005", "T047"]
area: ["src/Desktop/**", ".github/workflows/desktop-ci.yml", "AGENTS.md", "tasks/T017-*"]
---

# T017 - Bootstrap the Tauri 2 and React desktop UI

## Goal

Create the shared Windows/Linux desktop UI with tray control, localized session status, and typed agent communication.

## Sources

Legacy classification: type `feature`; platform `all`; priority `high`.

Requirement identifiers: `GEN-001`, `GEN-002`, `SM-001`, `SM-007`, `WIN-007`.

Legacy ADR associations: ADR-0007.

[Product requirements](../docs/spec/product.md), [study mode](../docs/spec/study-mode.md), [Windows requirements](../docs/spec/platforms/windows.md), and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

ADR-0007 / decision C3 selects Tauri 2 + TypeScript + React for one desktop UI. It replaces `src/Windows/FocusManager.App` (WinUI 3) and the agent tray.

## Scope

Consumes only T047's verified schema and generated wire types. It does not depend on T047's open unfiltered Windows solution check, on live T051/T052 service behavior (T016 integration gate), or on T079 installed logon registration. K1 Q4, Q7, Q9 and Q16(a) are owner decisions; this task does not select an R1 service design.

In scope:
1. Create `src/Desktop/` with Tauri 2, Vite, React, TypeScript, and README instructions for dependencies, development, build, and tests.
2. Add a tray menu: open window, start/end session, exit.
3. Connect to the agent through a Windows named pipe. Use message types generated from `contracts/` by T005.
4. Main screen: agent availability (SM-007), session state, and start/end control (SM-001).
5. Localize from the start (GEN-002): all UI strings in English/Russian translation files.
6. Build on Windows. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): the transport interface for Linux Unix sockets, the Linux build, and WebKitGTK rendering verification (the main ADR-0007 risk).
7. Add a path-filtered Windows desktop CI source build after T006 (Q5); update `AGENTS.md`. No hosted run or publishing is authorized by this task.

Out of scope: list screens (T018), account sign-in, and Firebase (M10).

T047 defines v1 discovery, typed errors and framing. Only the Rust core uses the agent pipe. T051 does not yet serve GetAgentInfo; exercise the Windows client with a schema-conformant fake on a separate local pipe. T016 owns the real-agent acceptance after the resolved R1 decision, T048 self-exemption and the applicable transport trust checks. An unverified console pipe is not a fallback.

## Acceptance Criteria

1. The application builds and starts on Windows and controls sessions through the agent. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): building and starting on Linux.
2. UI strings exist only in translation files (`en`, `ru`).
3. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): WebKitGTK verification and the escalation of serious issues to the owner as a question about Electron.

## Checks

- Run the install/build/test commands established in `src/Desktop/README.md`; no desktop commands exist yet.
- On Windows, check tray/menu, agent availability, and session start/end through IPC.
- Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux build/start and WebKitGTK rendering inspection, recording distribution/runtime versions and limitations.
- Inspect translation files and the conditional UI CI job.

## Open Questions

None for the bootstrap. UI Exit only closes the UI; it neither ends a session nor stops the agent (K1 Q4). Installed login startup and its setting are verified in T079 (K1 Q7); starting a new session by default is prohibited.

## Result

**2026-12-17, implementation accepted with isolated Windows interaction QA transferred to the owner.**
The Windows-only Tauri 2 shell, React homepage, common English/Russian labels, tray menu,
typed v1 client, debug fixture, documentation and path-filtered Windows CI build are in
[Desktop](../src/Desktop/README.md). No WinUI, agent, shared contracts, Android or Linux
sources changed.

- **AC1, prior baseline build verified.** On Windows 11 build 26300, Node 24.15.0 / npm 11.12.1 and
  Rust 1.100.1 MSVC: `npm ci --ignore-scripts`, `npm run build` (TypeScript + Vite),
  and `cargo build --offline --locked --jobs 1 --manifest-path src-tauri/Cargo.toml --features custom-protocol`
  passed. The linked binary embedded the frontend (12,255,232 bytes; SHA-256
  `4F046978C80D48662DE7CA1C3164916B387CED280B9A3ADC40E31A571BB5B698`).
  The current frontend subsequently passed TypeScript/Vite and was linked into the inactive
  synthetic Debug fixture in S64 below.
  **Still open:** launch and tray/open/close/Exit, start/end and status via the separate
  synthetic named pipe in the existing isolated Windows VM. No application was launched
  on the owner host. T016 retains real-agent acceptance after R1 and the applicable
  T048/T051/T052 gates; Windows 10 minimum-build execution is not proven here.
- **AC2, verified by inspection and tests.** Window and native tray use the same
  `en.json` / `ru.json` labels; the original five Node tests passed (translation parity, status and
  local capability boundary). Live English/Russian rendering joins the VM check.
- **AC3, moved to T155 and not run** (Linux and WebKitGTK, J1).

**Additional checks.** The offline locked Rust test matrix passed: default/unbundled
8, embedded `custom-protocol` 8, debug `synthetic-fixture` 9, and both features 9.
The tests cover the embedded asset origin, disabled default transport, fake namespace,
in-memory framing, rejected-peer/no-write, exact discovery capability, distinct error
codes and fake status transitions. These tests are not a live pipe interaction check.
Only the embedded non-fixture build contains the production endpoint. It restricts
window navigation and UI agent commands to the bundled HTTPS origin; the default
development build cannot connect. Real pipe ownership is checked on the acquired
handle before any exchange. This is a scaffold defense, not acceptance of T052 or
proof of a service. The standalone fake is debug-only, separate and visibly labeled;
the UI Exit command does not call the IPC client. The Desktop CI workflow passed
local actionlint 1.7.12 and has not run on GitHub. No installer, external push or hosted
run was attempted.

**Integration (2026-12-17).** Independent review of `bf8cd81` cleared the development-mode IPC finding and reran all five Node tests. The integration agent verified equal sets of 33 English/Russian keys, reviewed lockfile registry origins and checked that the CI custom-protocol feature and client capability gate match the build. [S10](../docs/spec/decisions.md#s10-t017-desktop-build-boundary) records the delegated choices. That provisional acceptance covered only the build and offline controls; the owner later accepted the listed residual checks as a handoff below.

**Session action checks.** The independently reviewed `76273fe` extracts the existing
request-generation and read-back behavior behind a fakeable port. A late success, error or busy
completion cannot replace the latest view; an ambiguous command failure triggers one state read
while preserving its action error, never a repeated write. Disposal invalidates older replies.
The commands, tray events, capability and endpoint do not change. The exact Desktop tree
`eeafadb43889b5ff3fa15dbb0cfcf861792f79c6` passed nine offline Node tests (the original five plus
four new cases) and two temporary fault-injection variants failed as expected. TypeScript 6.0.3
`tsc --noEmit` passed in an isolated reproduction with all 241 resolved inputs in scratch,
including the unchanged exact generated IPC source. [S57](../docs/spec/decisions.md#s57-exercise-desktop-session-action-races-without-live-ipc)
records the tests. The same pinned source subsequently passed one offline `npm run build`
(TypeScript and Vite 8.4.4) and produced HTML, CSS and JavaScript. [S58](../docs/spec/decisions.md#s58-build-the-current-desktop-frontend-offline)
records the exact local proof. No Rust/Tauri bundle, native launch, live tray or agent command,
language rendering or Windows pipe exchange was verified for this source.

**Subscription registration (2026-12-17).** The initial snapshot stays usable while the tray listeners register. If a change happens before the state listener is ready, one authoritative reconciliation follows that listener's successful registration, independent of the error listener. It waits for an in-flight UI write without retrying it; disposal still removes late listeners and suppresses late replies. Failure to register does not start a timer or repeat commands. The exact isolated source passed 16 Node tests and two deliberately failing fault-injection checks, then one offline TypeScript and Vite frontend build. See [S62](../docs/spec/decisions.md#s62-verify-desktop-subscription-registration). No Rust/Tauri package or native tray/pipe/rendering check.

**Inactive Windows QA fixture.** The exact accepted frontend assets were embedded in one offline and locked Windows x64 Debug build with `custom-protocol,synthetic-fixture`. The current Rust/Tauri fixture compile and link passed; the inactive artifact and its independent checksum are recorded in [S64](../docs/spec/decisions.md#s64-build-the-inactive-windows-qa-fixture). The binary is for later isolated interactive QA only. No native launch, tray or language rendering, synthetic or real pipe exchange, production/Release build or installer was verified. Under [S66](../docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner), the owner accepted the implemented bootstrap as done and took the
isolated launch, window/tray/menu, synthetic pipe session controls and live EN/RU
checks in the [owner manual QA checklist](../docs/reviews/owner-manual-qa.md). Those checks are not verified; neither
production-agent integration (T016) nor Windows 10 execution was confirmed.

**Delivered tray events (2026-12-18).** A delivered state or error event
reconciles behind pending window writes so it cannot suppress an outstanding
Start/End response or replace its fault with an older one. The two
regressions failed on the old source; all 70 Node tests, TypeScript and the
contract check passed on the corrected source. See [S74](../docs/spec/decisions.md#s74-reconcile-delivered-tray-events-after-pending-window-commands).
The previously compiled S64 fixture does not contain this correction.
This follow-up did not build a replacement native fixture or run the
isolated manual QA, and does not change the S66 acceptance scope.

**Bootstrap mode read and recovery (2026-12-18).** Until the window
receives a valid local bootstrap reply, its session claims and controls stay
unavailable. The bilingual presentation distinguishes missing evidence from
a confirmed synthetic/native mode. Explicit Refresh can recover a settled
invalid or failed read without duplicate in-flight reads. See [S78](../docs/spec/decisions.md#s78-withhold-desktop-session-controls-until-mode-is-confirmed)
for the old-view regression and 77 passing Node checks, TypeScript and IPC
drift verification. No current native artifact was built or run; the
owner-run checklist and S66 acceptance remain.

**Window return (2026-12-18).** A focus event now discards the old session snapshot
and triggers a guarded read; it neither retries a session command nor allows a
pre-focus snapshot to be presented as current. Three old-source regressions
failed; the corrected source passed 80 Node tests, TypeScript and contract
drift checks ([S82](../docs/spec/decisions.md#s82-refresh-the-session-snapshot-when-the-desktop-window-regains-focus)).
The existing owner checklist retains native tray reopen and the new artifact
requirement. S64 does not embed this fix. No native run; T017 remains done.
