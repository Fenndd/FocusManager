---
id: T136
title: Implement desktop profile management and list editors
milestone: M5
status: planned
depends_on: ["T017", "T018", "T134"]
area: ["src/Desktop/src/profiles/**", "src/Desktop/src/locales/**", "src/Desktop/tests/profiles/**", "src/Desktop/src/rules/WebsiteRuleEditor.tsx", "tasks/T136-implement-desktop-profile-list-and-editors.md"]
---

# T136 — Implement desktop profile management and list editors

## Goal

Let a desktop user create, rename, delete and edit profiles, choose the mode, edit per-profile application, website and folder lists, and start or end manual sessions in the Tauri UI.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [SM-006](../docs/spec/study-mode.md#sm-006-warning-about-empty-categories), [SM-007](../docs/spec/study-mode.md#sm-007-agent-status-in-the-ui), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [SITE-003](../docs/spec/sites.md#site-003-input-normalization), [FLD-003](../docs/spec/folders.md#fld-003-subfolders), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [GEN-002](../docs/spec/product.md)
- Owner decisions [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T017](T017-bootstrap-tauri-desktop-ui.md) UI shell, [T018](T018-migrate-screens-and-remove-winui.md) list editors and SITE-003 vectors, [T134](T134-define-profile-and-session-ipc-contract.md) generated types, [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Exact `src/Desktop` paths are created by T017; adjust the area to its layout before this task becomes `ready`.

Prepared source only: the detached website draft section in [S69](../docs/spec/decisions.md#s69-prepare-the-detached-desktop-profile-website-draft-section) consumes the integrated T018 website editor and the existing T017 locale convention, not T018's missing app/folder editors or WinUI cutover, T017's owner-run native check, or a live agent. It consumes T134 generated DTOs, not profile/session handlers. The shared editor change is scoped to the optional draft row-removal callback and does not change the standalone T018 fallback. The detached folder section in S72 consumes T018's bounded folder-list control and T134 DTOs; it does not depend on profile/session handlers, a picker or the WinUI cutover. Do not mount a route or add persistence under this preparation; the full task remains planned.

In scope:
1. Profile list with an empty state that offers creating the first profile; no seeded or imported profile (PRF-001, N3).
2. Profile editor: name, mode (allowlist default) and per-profile application, website and folder lists reusing the T018 editors, with the include-subfolders flag and the fixed root shown as non-removable.
3. SM-006 indicators for populated and empty categories with the PRF-004 warning in both modes.
4. Active profiles shown read-only with an explanation that the session must end first; no edit, rename or delete control is enabled (B1). The UI also handles the agent's rejection error.
5. Manual start for one or more selected profiles, the list of active sessions and ending one session, showing agent errors truthfully.
6. English and Russian strings for all new text (GEN-002).

Out of scope: Default Exceptions view, installed-app picker and startup selection settings (T137), trigger, protection, content and notification sections of a profile (T092, T101, M8 tasks), synchronization, Linux-specific checks (J1).

## Acceptance Criteria

1. Component tests with a fake transport using the T134 types cover the empty state, create, rename, mode change, list edits and deletion of an inactive profile.
2. With an active profile, every mutation control is disabled and a simulated agent rejection is displayed without changing local state.
3. Empty-category warnings appear for empty categories in both modes and disappear when an entry is added.
4. Website and application inputs reuse the T018 validation and pass the SITE-003 vector cases the UI already consumes.
5. All new strings exist in English and Russian; the desktop UI build and test commands defined by T017 pass.

## Checks

- Opening the Folders editor with stored entries, including one with subfolders allowed, writes nothing to storage (from cancelled T146, owner 2026-12-16).
- Desktop UI build and test commands defined by T017 (not yet available; T017 creates them).
- `node contracts/generate.mjs --check`.
- Manual run against the agent from T135 when available, otherwise not verified.

## Open Questions

None.

## Result

Source preparation only (2026-12-17): a detached EN/RU profile website section using T134 DTOs and the T018 editor. Active, deleted or unconfirmed-session profiles have no editing controls. The component returns only a normalized add or a removal matching the exact index, host and display name; duplicate hosts preserve the unselected row and its metadata. Empty website lists show the unrestricted warning. [S69](../docs/spec/decisions.md#s69-prepare-the-detached-desktop-profile-website-draft-section) records 59 Node tests (including the React callback fixtures), exact TypeScript 6.0.3 and the generated-contract check. No route, full profile/editor implementation, real IPC/persistence or native UI was verified. T136 remains planned.

**Detached profile folder section, 2026-12-18.** The section reuses T018's
folder draft controls and the existing profile read-only guard. Proposals
identify the selected row by index and its original values, preserving
metadata and row order when the caller edits duplicate paths. It never writes
a stored profile. The fixed default is not a user rule; a system-root rule with
subfolders explicitly enabled remains editable in either mode.
The 67 Node tests, TypeScript and contract drift check in [S72](../docs/spec/decisions.md#s72-distinguish-fixed-and-user-recursive-folder-roots-in-drafts)
do not establish a mounted workflow. The full T136 task remains planned.
