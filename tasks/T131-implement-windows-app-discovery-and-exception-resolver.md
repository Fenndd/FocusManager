---
id: T131
title: Implement Windows installed-app discovery and essential exception resolution
milestone: M5
status: in_progress
depends_on: []
area: ["src/Windows/FocusManager.Platform.Windows/Apps/**", "tests/Windows/FocusManager.Platform.Windows.Tests/Apps/**", "tasks/T131-implement-windows-app-discovery-and-exception-resolver.md"]
---

# T131 — Implement Windows installed-app discovery and essential exception resolution

## Goal

Provide read-only Windows adapters that list installed applications for the desktop picker and resolve the L6 Default Exceptions and Protected System Components to actual installed identities, without granting any directory-wide permission.

## Sources

- [APP-002](../docs/spec/apps.md#app-002-matching-the-full-identifier), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [WIN-003](../docs/spec/platforms/windows.md#win-003-ignored-processes-and-session-boundaries)
- Owner decisions [K1 Q12](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [I2](../docs/spec/decisions.md#i2-the-c-root-is-always-allowed-fld-004-)
- [Windows critical system services](https://learn.microsoft.com/en-us/windows/win32/rstmgr/critical-system-services) (reference cited by APP-007), [architecture code placement](../docs/architecture/README.md#where-to-put-new-code)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). No dependency is pending: the adapters are read-only and consumed later by T133 and T135.

In scope:
1. Installed-application discovery for the current Windows user: display name, full executable path and source, from Start menu shortcuts resolved to existing `.exe` targets and from installed packaged applications. Packaged entries carry their package identity and are flagged as packaged; nonexistent targets and duplicates by normalized full path are removed (APP-006).
2. An L6 Default Exceptions resolver for File Explorer, Clock and Calculator: each resolved entry has a stable entry key, function/reason, display name, current full executable path and, for packaged apps, package identity. A missing utility is omitted and never installed. No other application and no directory is granted.
3. A Protected System Components inventory with a reason per entry: critical OS processes, shell and input components resolved to full paths in the Windows system directory or to package identity, and a placeholder entry for FocusManager's own components whose verification stays with T048 (K1 Q12). Include the FLD-004 `C:\` root as a visible non-app default.
4. Unit tests with fake shortcut, package and file-system sources, plus a read-only integration test on the Windows host.

Out of scope: storing overrides (T130), using the results in enforcement or removing the current broad exemptions (T133), IPC (T135), UI (T137), verification of FocusManager components (T048), how user-picked packaged entries survive package updates (T032 Q2), Linux (J1).

## Acceptance Criteria

1. Discovery tests show deduplication by normalized full path, removal of nonexistent targets, packaged entries flagged with identity, and no entry whose identity is only a directory.
2. Resolver tests return exactly the installed subset of Explorer, Clock and Calculator with stable keys; an absent Clock or Calculator is omitted; no entry grants `Windows` or `Program Files\WindowsApps` as a directory.
3. The Protected System Components inventory lists every entry with its reason and full path or package identity, and the `C:\` root appears as a non-app default.
4. On the Windows host the integration test resolves Explorer and reports the actual Clock and Calculator state; the Windows version is recorded in Result.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows.
- `git diff --check`; inspect that `src/Shared` gains no reference to the new code.

## Open Questions

None. T032 Q2 affects only how T137 stores user-picked packaged applications.

## Result

Not started.
