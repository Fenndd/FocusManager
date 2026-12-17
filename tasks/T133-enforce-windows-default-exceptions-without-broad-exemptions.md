---
id: T133
title: Enforce Windows Default Exceptions without broad directory exemptions
milestone: M5
status: planned
depends_on: ["T131", "T132", "T153"]
area: ["src/Windows/FocusManager.Agent/Enforcement/AppEnforcer.cs", "src/Windows/FocusManager.Agent/Program.cs", "tests/Windows/FocusManager.Agent.Tests/**", "tasks/T133-enforce-windows-default-exceptions-without-broad-exemptions.md"]
---

# T133 — Enforce Windows Default Exceptions without broad directory exemptions

## Goal

Replace the Windows agent's blanket exemption of the Windows directory and `Program Files\WindowsApps` with the resolved Protected System Components and enabled ordinary Default Exceptions, so that removing Clock or Calculator from Default Exceptions has a real, tested effect. File Explorer is a fixed default that cannot be removed ([Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions), 2026-12-16).

## Sources

- [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [WIN-003](../docs/spec/platforms/windows.md#win-003-ignored-processes-and-session-boundaries), [FLD-001](../docs/spec/folders.md#fld-001-blocking-folder-opening), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked)
- Owner decisions [K1 Q12](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [OA A6](../docs/spec/decisions.md#oa-windows)
- [T131](T131-implement-windows-app-discovery-and-exception-resolver.md) resolver, [T132](T132-adopt-multi-profile-runtime-in-windows-agent.md) composed runtime, [T130](T130-implement-shared-session-set-and-startup-selection.md) override store

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md) to satisfy its Default Exceptions acceptance note.

In scope:
1. Feed the T131 Protected System Components and the enabled ordinary Default Exceptions (T130 overrides) into the T129 evaluator inputs at each session start and recovery.
2. Remove the broad `Windows` directory, `WindowsApps` and known-system-name exemptions from `AppEnforcer`, keeping only unresolved-path handling that never terminates speculatively.
3. Explorer stays the desktop shell and a fixed default exception ([Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions)): it is never terminated and cannot be removed, and folder rules still apply to Explorer (APP-007).
4. Tests and a VM run proving the removal effect and that critical OS functions keep working.

Out of scope: UI for overrides (T137), IPC (T135), FocusManager component verification (T048), service mode (T052), Linux (J1). Specification status lines are updated by the orchestrator at integration.

## Acceptance Criteria

1. Agent tests: with an allowlist profile that does not list them, Clock and Calculator are allowed while their ordinary defaults are enabled and blocked once each is removed; a blocklist profile naming Calculator blocks it even while its default is enabled.
2. No code path allows an executable merely because it lies under the Windows directory or `Program Files\WindowsApps`; a synthetic unlisted executable there is blocked under an allowlist profile.
3. The canonical File Explorer executable stays allowed as a fixed default under every profile, even if a legacy database contains a removal override. The shell process is never terminated, and folder rules still apply to Explorer windows. Do not expose or test Explorer removal as a supported action; the removal-effect checks apply only to Clock and Calculator.
4. In a disposable Windows VM with an allowlist session that excludes all ordinary defaults, sign-in, Start menu, taskbar, input, lock and unlock keep working; the Windows version and each observation are recorded, or the live check is reported as not verified.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows.
- Live check in a disposable Windows VM per AGENTS.md Build and Tests.
- `git diff --check`.

## Open Questions

T032 Q4 was answered on 2026-12-16 ([Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions)): File Explorer is a fixed default and cannot be removed; [T153](T153-apply-owner-answers-to-session-set-and-explorer.md) changes the resolver and override store.

## Result

Not started.
