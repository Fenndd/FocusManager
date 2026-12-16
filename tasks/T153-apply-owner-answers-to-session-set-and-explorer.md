---
id: T153
title: Apply the owner's last-used and File Explorer answers
milestone: M5
status: planned
depends_on: ["T130", "T131"]
area: ["src/Shared/FocusManager.Core/Profiles/**", "src/Shared/FocusManager.Persistence.Sqlite/**", "src/Windows/FocusManager.Platform.Windows/Apps/**", "tests/Shared/**", "tests/Windows/FocusManager.Platform.Windows.Tests/**", "test-vectors/startup-selection.json", "docs/spec/profiles.md", "docs/spec/apps.md"]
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

Planned only.
