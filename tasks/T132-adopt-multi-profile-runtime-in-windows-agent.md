---
id: T132
title: Adopt multi-profile sessions in the shared controller and Windows agent
milestone: M5
status: planned
depends_on: ["T003", "T013", "T048", "T129", "T130", "T153"]
area: ["src/Shared/FocusManager.Core/Session/**", "src/Shared/FocusManager.Core/Abstractions/**", "src/Windows/FocusManager.Agent/Enforcement/**", "src/Windows/FocusManager.Agent/Program.cs", "src/Windows/FocusManager.Agent/Services/AgentHostedService.cs", "src/Windows/FocusManager.Agent/Tray/TrayHost.cs", "tests/Shared/FocusManager.Core.Tests/SessionControllerTests.cs", "tests/Windows/FocusManager.Agent.Tests/**", "tasks/T132-adopt-multi-profile-runtime-in-windows-agent.md"]
---

# T132 — Adopt multi-profile sessions in the shared controller and Windows agent

## Goal

Make the shared `SessionController` and the Windows enforcers apply the effective restrictions of all active profiles in both modes, instead of one whitelist and the legacy study-mode flag.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session)–[SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-001](../docs/spec/apps.md#app-001-blocking-launch), [SITE-001](../docs/spec/sites.md#site-001-blocking-websites), [SITE-005](../docs/spec/sites.md#site-005-supported-browsers), [SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked), [FLD-001](../docs/spec/folders.md#fld-001-blocking-folder-opening)–[FLD-007](../docs/spec/folders.md#fld-007-multiple-tabs), [WIN-005](../docs/spec/platforms/windows.md#win-005-website-blocking-method)
- Owner decisions [K1 Q5/Q9](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [N1](../docs/spec/decisions.md#n1-temporary-replacement-and-restoration), [N2](../docs/spec/decisions.md#n2-windows-folder-activation), [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch), [OA A6](../docs/spec/decisions.md#oa-windows), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T003](T003-extract-study-mode-orchestration-to-shared.md) controller and ports, [T013](T013-support-major-browsers-on-windows.md) browser policy catalog, [T129](T129-implement-shared-profile-composition-and-edit-guard.md), [T130](T130-implement-shared-session-set-and-startup-selection.md), [T048](T048-make-windows-enforcement-session-aware.md) (active-rule recovery sweep replacing the snapshot exemption)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Partial T003 satisfies this task: its Linux test run moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1) and is not consumed. Partial T013 satisfies it: its open item is the live multi-browser check; this task consumes only the implemented, isolated-tested policy catalog and backup/restore.

In scope:
1. Replace the single `WhitelistConfig` and study-mode flag in `SessionController` with the T130 session set and T129 evaluator; recompute effective restrictions on every session start or end (SM-004). The legacy flag and whitelist tables never start or shape a session (N3).
2. Application, folder and website enforcement in allowlist and blocklist modes using the evaluator. Compile effective website rules, including allowlist intersections and blocklist entries, into the native Chromium and Firefox policies with N1 backup and restoration. When effective rules cannot be expressed exactly in a browser policy, report the website category as unavailable instead of claiming enforcement (K1 Q9).
3. Unsupported browsers are blocked as applications while any active profile restricts websites (SITE-006).
4. FLD-005, FLD-006 and FLD-007 behavior under composed rules: navigate back to the nearest ancestor the evaluator allows, otherwise close the window; virtual folders stay unblocked; tabs are evaluated separately.
5. Reject profile writes through the T129 guard in the controller path that replaces `SaveWhitelistAsync` live reload (SM-005, B1).
6. Immediate blocking (OA A6, SM-003): every session activation and recovery applies the composed rules to already-running applications through the T048 active-rule recovery sweep. No initial-snapshot or recovery-snapshot exemption remains in `SessionController` after this task. T048 lands first; this task feeds the composed evaluator into that sweep.
7. The legacy `SetStudyMode`, `GetWhitelist` and `SaveWhitelist` commands in `AgentHostedService` no longer read or change enforcement (N3). The tray (`TrayHost`) no longer toggles a legacy study-mode flag; it shows whether any session is active. Any further tray session control waits for T135/T138 and is recorded as a question if the specification does not define it.
8. Integration constraint (no regression of the working desktop UI): develop this task on its own branch. Integrate it into `main` only in the same batch as T134, T135 and a desktop UI that drives the profile and session commands (T136 with T017/T018), so `main` never contains a build whose desktop controls or tray cannot operate the agent. Until that batch, `main` keeps the current WinUI and tray behavior.

Out of scope: IPC commands (T134, T135), essential-exception resolution and removal of the broad Windows directory exemptions (T133), service host and per-user partitions (T050–T052), the blocklist FLD-005 fallback to a "first allowed folder" and root-targeting blocklist folder entries (T032 Q1), automatic blocking on launch (T138), UI, Linux (J1). Specification platform status lines are updated by the orchestrator at integration.

## Acceptance Criteria

1. Controller tests with fake ports show two simultaneous sessions applying intersection, union and mixed-mode precedence for applications, folders and websites, and ending one session leaving only the other's contribution; an empty category stays unrestricted in both modes.
2. Policy compilation tests cover allowlist-only, blocklist-only, two intersecting allowlists and mixed modes for Chromium and Firefox, a non-representable combination reporting unavailable, and backup/restore after the last website-restricting session ends.
3. Unsupported-browser blocking is active exactly while some active profile restricts websites.
4. Existing FLD-005/FLD-006/FLD-007 tests pass under composed rules, plus new blocklist navigate-back and close cases.
5. A synthetic legacy database with study mode on starts the agent with no active session and no restriction; profile writes for an active profile are rejected with stored data unchanged.
6. Tests show that an already-running forbidden application is terminated at session activation and at recovery, with no snapshot exemption, while Protected System Components and non-removed Default Exceptions stay running.
7. The work is delivered on its own branch and Result records that branch and its head commit; this task merges no commit into `main` that disables the legacy controls. Recording the integration batch belongs to T135.
8. `dotnet test FocusManager.Windows.slnf` passes; a live run in a disposable Windows VM with synthetic profiles records applications, folders and one Chromium and one Firefox browser in both modes, or records the live part as not verified.

## Checks

- `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` on Windows.
- Live check in a disposable Windows VM per AGENTS.md Build and Tests; record Windows and browser versions.
- `git diff --check`.

## Open Questions

T032 Q1 (blocklist folder root entries and blocklist FLD-005 fallback) is excluded from scope; it does not block the rest of this task.

## Result

Not started.
