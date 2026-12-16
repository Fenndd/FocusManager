---
id: T137
title: Implement the desktop Default Exceptions view, installed-app picker and startup selection
milestone: M5
status: planned
depends_on: ["T134", "T136", "T153"]
area: ["src/Desktop/src/exceptions/**", "src/Desktop/src/profiles/apps/**", "src/Desktop/src/settings/startup/**", "src/Desktop/src/locales/**", "src/Desktop/tests/exceptions/**", "tasks/T137-implement-desktop-default-exceptions-and-app-picker.md"]
---

# T137 — Implement the desktop Default Exceptions view, installed-app picker and startup selection

## Goal

Show the Default Exceptions and Protected System Components transparently, let users remove or re-enable ordinary defaults, pick applications from the installed list, and configure the PRF-007 startup selection.

## Sources

- [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [GEN-002](../docs/spec/product.md)
- Owner decisions [K1 Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation)
- [T134](T134-define-profile-and-session-ipc-contract.md), [T136](T136-implement-desktop-profile-list-and-editors.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Adjust `src/Desktop` paths to the T017 layout before this task becomes `ready`.

In scope:
1. The **Default Exceptions** / **«Исключения по умолчанию»** view: every ordinary default with name, identity, reason and enabled state, with remove and re-enable; a separate **Protected System Components** / **«Защищённые компоненты системы»** group without removal; the `C:\` root shown as a non-app default.
2. An installed-application picker in the profile application editor, alongside file selection; nonexistent and duplicate entries are rejected (APP-006). Packaged applications are listed but cannot be added until T032 Q2 is answered.
3. Startup selection settings: the automatic-blocking toggle (off by default) and the choice between last-used and an explicit profile selection.
4. English and Russian strings for all new text.

Display names (gap from [T131](T131-implement-windows-app-discovery-and-exception-resolver.md), 2026-12-15): T131 discovery returns the package name when a packaged application's manifest `DisplayName` is an `ms-resource:` reference. The picker and the Default Exceptions view resolve and show the localized display name (EN/RU) for such entries, falling back to the package name only when resolution fails.

Out of scope: agent behavior (T135, T138), Android (T110, T141), Linux (J1).

## Acceptance Criteria

1. Component tests with a fake transport show both groups with the exact L6 labels in English and Russian, removal and re-enabling of an ordinary default, and no removal control for protected components.
2. Picker tests add an installed application, reject a duplicate and show packaged applications as not yet addable.
3. Startup selection tests show the toggle off by default and persist last-used and explicit modes through the T134 commands.
4. The desktop UI build and test commands defined by T017 pass.

## Checks

- Desktop UI build and test commands defined by T017 (not yet available).
- Manual run against the agent from T135 when available, otherwise not verified.

## Open Questions

T032 Q2 (identifier for user-picked packaged Windows applications) gates only adding packaged applications from the picker.

## Result

Not started.
