---
id: T018
title: Migrate screens to Tauri and remove the WinUI application
milestone: M2
status: planned
depends_on: ["T017", "T016", "T012", "T022"]
area: ["src/Desktop/**", "src/Windows/FocusManager.App/**", "FocusManager.sln", "FocusManager.Windows.slnf", "scripts/windows/**", "Start-FocusManager.cmd", "README.md", "AGENTS.md", "docs/spec/platforms/windows.md"]
---

# T018 — Migrate screens to Tauri and remove the WinUI application

## Goal

Replace existing whitelist and warning screens with Tauri equivalents, then remove the obsolete WinUI application and its build dependencies.

## Sources

Legacy classification: type `feature`; platform `windows`; priority `high`.

Requirement identifiers: `APP-006`, `FLD-001`, `FLD-003`, `SITE-003`, `SM-006`.

Legacy ADR associations: ADR-0007.

[Application input](../docs/spec/apps.md), [folder rules](../docs/spec/folders.md), [site input](../docs/spec/sites.md), [study mode warnings](../docs/spec/study-mode.md), [profiles](../docs/spec/profiles.md), and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

After T017, migrate `src/Windows/FocusManager.App/Views/`: applications, folders with the subfolder flag, sites, and empty-category warnings. T004 was cancelled in favor of this task.

## Scope

Prepared source only: the detached website-rule editor in [S67](../docs/spec/decisions.md#s67-prepare-the-detached-desktop-website-rule-editor) consumes the accepted T017 React shell conventions and T022 input vectors, not T017's owner-run native check or T016's live agent/service/tray result. The detached folder control in S72 likewise consumes only caller-supplied folder rows, root inventory and access state. Keep the task planned; do not mount these editors, connect them to persistence or remove WinUI under this preparation.

In scope:
1. Tauri application/folder/site lists: add through file/folder selection or pattern input, remove, and edit the “include subfolders” flag.
2. Validate and normalize input by SITE-003 / APP-006; UI tests consume common `test-vectors/` cases (T022) wherever a matching rule exists.
3. Show empty-category warnings using the new SM-006 / PRF-004 semantics.
4. Remove `src/Windows/FocusManager.App` from the repository, `FocusManager.sln`, and `FocusManager.Windows.slnf`. Update launch scripts, `README.md`, `AGENTS.md`, and `docs/spec/platforms/windows.md`.

Out of scope: profiles, triggers, and statistics (M5/M6/M9).

Planning change (T026, 2026-11-17): Do not remove WinUI until the service/tray migration is verified and shared input vectors exist.

## Acceptance Criteria

1. Manual Windows checks confirm all former UI scenarios work in Tauri.
2. The WinUI project is absent; the Windows build no longer requires WindowsAppSDK.

## Checks

- Run desktop tests/build using T017 README commands and shared input test vectors where available.
- Run `dotnet test FocusManager.Windows.slnf` on Windows and verify the build has no WindowsAppSDK dependency.
- Use the updated launch script and manually check add/remove for applications, folders/subfolders, sites, validation, and empty-category warnings.
- Inspect solution/filter references and updated documentation.

## Open Questions

None

## Result

Source preparation only (2026-12-17): six detached Desktop source/test files add an EN/RU draft-only website rule editor, matching canonical pattern length, normalization and duplicate checks. The exact candidate passed 47 Node tests using shared site normalization vectors and locked TypeScript 6.0.3 `--noEmit`; [S67](../docs/spec/decisions.md#s67-prepare-the-detached-desktop-website-rule-editor) records the source and evidence. No Vite bundle, mounted rendering, native command, save path, WinUI removal or Windows solution test was run. T016 and the existing full migration gates still apply; T018 remains planned.

**Existing-folder editor preparation, 2026-12-18.** The detached EN/RU control
displays the fixed nonrecursive system root only from one confirmed inventory
entry. Existing ordinary user rows can be removed or have their subfolder
flag changed when editing is permitted. An explicit recursive user rule for
the root can be removed without removing the fixed exception. An absent or
ambiguous root cannot enable edits. No picker, filesystem access, agent IPC,
persistence, app mount or WinUI cutover was added. See [S72](../docs/spec/decisions.md#s72-distinguish-fixed-and-user-recursive-folder-roots-in-drafts)
for focused evidence. T018 remains planned.

### Legacy website editor write safety (S97)

The WinUI editor now gates edits on a loaded list, writes a single delta after re-reading the latest list, refuses an obsolete or ambiguous removal, and requires a reload after an unconfirmed write. A stubbed harness reproduced the previous overwrite and passed six focused cases. No native build/runtime, live IPC or cross-client atomicity was verified; no Tauri migration gate changed. See [S97](../docs/spec/decisions.md#s97-guard-edits-in-the-legacy-windows-website-list).

### Legacy application editor write safety (S99)

The existing WinUI application editor applies one confirmed edit to the freshly read stored list, refuses a stale removal, and preserves newer input around delayed picker/save responses. The corrected final source passed 20 stubbed harness cases; eight cases failed on the prior intermediate candidate, which was not adopted. Native behavior and cross-client atomicity were not verified and T018 stays planned. See [S99](../docs/spec/decisions.md#s99-apply-one-legacy-windows-application-list-edit-to-the-current-whitelist).

### Detached Desktop website pattern length (S108)

The detached Desktop normalizer and contract validator count code points in the stored host pattern; existing DNS grammar and field-specific policy are unchanged. Thirty-two Node tests and the scoped CLI checks passed, with the old mismatch reproduced. No mounted window or native migration check ran. See [S108](../docs/spec/decisions.md#s108-count-stored-website-pattern-length-in-desktop-and-the-contract-validator).

### Legacy Dashboard reporting after an uncertain command (S109)

A failed mode command triggers a read-only reconcile, without Start or End replay. The shown mode is a reported state and does not attest side effects. An unchanged old switch is labeled last confirmed if reading fails. Five stubbed checks passed; no actual WinUI or agent IPC ran. See [S109](../docs/spec/decisions.md#s109-recheck-the-legacy-windows-dashboard-mode-after-a-command-error).

### Legacy Dashboard partial reads (S112)

A reported active mode remains available for explicit End when the whitelist read fails; unknown counts do not permit Start. Eleven stubbed C# checks passed. Native WinUI/IPC remains unrun; this is not the Tauri migration. See [S112](../docs/spec/decisions.md#s112-allow-an-explicit-legacy-windows-end-after-a-whitelist-read-failure).

### Explicit application path input (S119)

The legacy App list no longer resolves a typed relative executable using the process working directory. Fully qualified selections still follow the existing picker, case-normalized identity and duplicate behavior. Three Windows path controls and seven scoped mock-handler cases passed. No native UI or IPC validation. See [S119](../docs/spec/decisions.md#s119-require-a-fully-qualified-typed-application-path-in-legacy-windows).
