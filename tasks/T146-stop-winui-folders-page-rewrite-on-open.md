---
id: T146
title: Stop the WinUI Folders page from rewriting storage when it opens
milestone: M2
status: cancelled
depends_on: []
area: [windows, ui]
---

# T146 — Stop the WinUI Folders page from rewriting storage when it opens

## Goal

Opening the WinUI Folders page writes nothing when the user changes nothing, including when a stored folder has "Allow subfolders" on.

## Sources

- Found during [T055](T055-verify-windows-sqlite-startup-and-restarts.md) on 2026-12-16 (run fm1214-dev): [evidence, section 5](../docs/reviews/evidence/T055/toolchain-session-2026-12-16.md) and raw logs in [run-2026-12-16/](../docs/reviews/evidence/T055/run-2026-12-16/). Restarts A6, B5 and C2 changed the database hash with unchanged values; B2 and C4, with all flags off, wrote nothing.
- Probable cause, from reading the code rather than a debugger: in `src/Windows/FocusManager.App/Views/FoldersWhitelistPage.xaml.cs`, `Page_Loaded` clears its loading guard before the bound "Allow subfolders" check boxes raise `Checked`, so loading is handled as a user edit, and `SaveWhitelist` deletes and reinserts every row.
- [T018](T018-migrate-screens-and-remove-winui.md) later replaces the WinUI application.

## Scope

In scope: the WinUI Folders page load path, so that populating the list never triggers a save, and a regression check.
Out of scope: storage behavior, the Tauri screens (T018), and other WinUI pages unless they show the same defect, which would be recorded separately.

## Acceptance Criteria

1. Opening the Folders page with a stored folder whose "Allow subfolders" flag is on, then leaving without edits, leaves the database file unchanged: same hash, no "Status: saved".
2. Changing the flag or adding or removing a folder still saves, and the change survives a restart.

## Checks

- `dotnet test FocusManager.Windows.slnf`.
- On the disposable Windows VM (see the T055 runbook), repeat the T055 C2 step: hash the database before and after opening the Folders page with a checked folder, with synthetic data only.

## Open Questions

- Owner: is fixing this worth doing in WinUI before T018 replaces the application, or should it wait and only be checked again in the Tauri Folders screen? The impact today is an unnecessary full rewrite with unchanged values; no data change was observed.

## Result

Not started.

Cancelled on 2026-12-16 by the owner's answer ([Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)): the WinUI page is not fixed because T018 replaces it; [T136](T136-implement-desktop-profile-list-and-editors.md) checks that opening the new Folders editor writes nothing.
