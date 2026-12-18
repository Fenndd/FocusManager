---
id: T153
title: Apply the owner's last-used and File Explorer answers
milestone: M5
status: done
depends_on: ["T130", "T131"]
area: ["src/Shared/FocusManager.Core/Profiles/Sessions/**", "src/Shared/FocusManager.Persistence.Sqlite/Profiles/**", "src/Windows/FocusManager.Platform.Windows/Apps/**", "tests/Shared/FocusManager.Core.Tests/Profiles/Sessions/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Profiles/**", "tests/Windows/FocusManager.Platform.Windows.Tests/Apps/**", "test-vectors/startup-selection.json", "docs/spec/profiles.md", "docs/spec/apps.md", "tasks/T133-*", "tasks/T153-*"]
---

# T153 — Apply the owner's last-used and File Explorer answers

## Goal

Startup selection remembers all manually started active profiles, and File Explorer is a fixed Windows default that cannot be removed.

## Sources

[Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions), [profiles](../docs/spec/profiles.md), [apps APP-007](../docs/spec/apps.md), [T130](T130-implement-shared-session-set-and-startup-selection.md), [T131](T131-implement-windows-app-discovery-and-exception-resolver.md), [T133](T133-enforce-windows-default-exceptions-without-broad-exemptions.md).

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: last-used profiles become all manually started profiles that are still active, and an automatic start leaves them unchanged; File Explorer is resolved as a fixed default that the override store refuses to remove or disable (existing removal overrides for it are ignored); Clock and Calculator stay removable. Update the T133 criterion that removed Explorer's permission. Out of scope: desktop screens (T137) and enforcement (T132, T133).

## Acceptance Criteria

1. Startup-selection vectors show two manual starts remembered together, an ended profile dropped, and an automatic start leaving the list unchanged; the provisional markers are removed.
2. The Windows resolver reports File Explorer as fixed; an attempt to store a removal override for it is refused and changes nothing; Clock and Calculator remain removable.
3. T133 no longer requires removing Explorer's default.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows.
- JSON parse of `test-vectors/startup-selection.json`.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Implemented the owner-approved Q4 rules in the shared session service and SQLite device-local store, the Windows Default Exceptions resolver, their tests and startup-selection vectors. Delegated implementation: GPT-6.3 Astra, high effort.

1. Verified: all active manual profiles are remembered together; ending a profile's last manual session drops it, and auto-start never changes the list. A manual request for an already active automatic session remains a no-op. SQLite writes the snapshot in the same transaction as the manual session change and retains explicit selection and the launch toggle. Tests cover two DB handles, a failed write rolling back both changes, close/reopen, and read-only projection of older T130 data. A stale snapshot with no readable manual sessions (empty, automatic only, or unreadable manual only) is effectively empty and cannot restart an ended profile; stored preferences stay intact. The portable service applies the same rule before last-used startup. Last-used startup never writes a session: two-handle tests cover another service ending a session between selection and action, for both combined and separate ports. Explicit selection can still start a new automatic session. The vector suite has no provisional flags.
2. Verified with synthetic Windows paths and a temporary SQLite database: installed Explorer is fixed, attempts to override it are rejected without changing the state, and an old removal override is ignored and left intact. Both Clock and Calculator remain removable.
3. Verified in the task text: T133 no longer asks to remove Explorer. Explorer enforcement and folder behavior still require their own T133 work and evidence.

Checks on Windows: `dotnet test FocusManager.Windows.slnf --no-restore -m:1 --filter "(FullyQualifiedName~FocusManager.Core.Tests|FullyQualifiedName~FocusManager.Persistence.Sqlite.Tests|FullyQualifiedName~FocusManager.Platform.Windows.Tests.Apps.DefaultExceptionResolverTests)&Category!=Integration"` passed (1,200 Core, 287 SQLite, 10 synthetic Windows resolver; zero failures/skips in that selection). Restore used only the local package cache. Node parsed all 11 startup vectors; `git diff --check` passed. The preceding wider synthetic run was on the empty-projection fix. The final concurrent-end fix passed a focused Windows run of `dotnet test FocusManager.Shared.slnf --no-restore -m:1 --filter "(FullyQualifiedName~ActiveSessionServiceTests|FullyQualifiedName~SqliteDeviceLocalStateStoreTests)&Category!=Integration"` (20 Core, 57 SQLite, zero failed/skipped). The unfiltered Windows suite, real app enumeration, Windows enforcement, browser/registry policy, and VM tests were not run.

Open verification: the task lists the unfiltered Windows solution test command. That broader run was excluded from the authorized synthetic-only lease because it includes real host, registry, and process fixtures; the owner will run it in the existing isolated Windows VM as final platform QA. Independent re-review of `2f3dfb5` cleared both stale history and resurrection after a concurrent end. The integration agent also replayed 11 vector cases including 12 ordered operations. [S13](../docs/spec/decisions.md#s13-t153-startup-state-and-fixed-default) records the delegated choices. No platform or UI acceptance. User-picked packaged application IDs (T137), actual host startup trigger/recovery (T138), and Explorer folder/root/Home enforcement remain separate.

**Provisional implementation acceptance (2026-12-18).** Startup-selection and fixed-Explorer resolver behavior are accepted at the implemented service/store/resolver boundaries. Independent review covered atomic selection, concurrent end, stale snapshots and synthetic resolver behavior. This is not acceptance of native startup, Explorer enforcement, folder isolation or a live picker. Under [S81](../docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), the owner delegated acceptance after independent review and took the outstanding complex check(s) for final QA. Marked `done` for implementation scheduling, not platform sign-off. See the [owner QA checklist](../docs/reviews/owner-manual-qa.md); no new platform run or pass is claimed.
