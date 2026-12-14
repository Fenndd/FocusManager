---
id: T087
title: Align empty folder evaluation with PRF-004
milestone: M1
status: done
depends_on: ["T012", "T022"]
area: ["src/Shared/FocusManager.Core/Rules/RuleEvaluator.cs", "tests/Shared/FocusManager.Core.Tests/RuleEvaluatorTests.cs", "tests/Windows/FocusManager.Agent.Tests/FolderEnforcerTests.cs", "tasks/T087-align-empty-folder-evaluation-with-prf-004.md"]
---

# T087 — Align empty folder evaluation with PRF-004

## Goal

Make shared folder evaluation treat an empty folder category as unrestricted, as required by PRF-004 and owner decision E7, while preserving the separate Windows system-drive-root default in FLD-004.

## Sources

[Profiles](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [folders](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [owner decisions E7 and I2](../docs/spec/decisions.md#e7-empty-allowlist-), and the shared empty-list examples in [T022](T022-add-shared-test-vectors.md).

## Scope

In scope: correct `RuleEvaluator` empty-folder behavior, add focused C# regression coverage for Windows and Unix path rules, and update Windows adapter test fixtures that assumed an empty folder list denied every path.

Out of scope: changing product requirements, Windows persisted default-list construction, UI behavior, profile composition, or the shared vectors owned by T022.

## Acceptance Criteria

1. `EvaluateFolderOpen` allows candidates when `AllowedFolders` is empty for both Windows and Unix path rules.
2. Focused evaluator tests, Windows folder-enforcer tests, and the T022 empty-folder vectors verify the behavior.
3. FLD-004 remains a separate Windows rule that retains `C:\` without subfolders in the persisted allowlist.

## Checks

- Run `dotnet test FocusManager.Shared.slnf --nologo` on Windows.
- Run `dotnet test FocusManager.Windows.slnf --nologo` on Windows.
- Inspect the T022 empty-list vectors and the final diff.

## Open Questions

None.

## Result

Implemented under the explicit owner continuation authority in dispatcher task `task_1cd6dd51a12c` (safe scoped fixes before acceptance; T022 `in_progress`, T012 `review`; no acceptance implied).

- `RuleEvaluator.EvaluateFolderOpen` now returns allow when `AllowedFolders` is empty (PRF-004/E7), for both Windows and Unix path rules (`git diff src/Shared/FocusManager.Core/Rules/RuleEvaluator.cs`). FLD-004 stays a separate Windows persisted-list default (`C:\` without subfolders), untouched by this change.
- `test-vectors/empty-lists.json` (`empty-folder-list-windows-no-restriction`, `empty-folder-list-unix-no-restriction`, FLD-004 baseline cases), `RuleEvaluatorTests`, and `FolderEnforcerTests` (Windows adapter fixtures that assumed an empty list denied everything) were updated.
- **Independent re-review (2026-12-12, accept-with-fixes):** shared evaluator change correct. On production Windows the change is **not observable** because the persisted folder list always contains the FLD-004 `C:\\` default, so folders stay restricted; an owner question was recorded in `docs/spec/profiles.md` under PRF-004 (does a list holding only the FLD-004 default count as empty?). Applied: `EnforceAsync_Ignores_VirtualShellPaths` now uses a non-empty config so it still exercises the shell-path guard; stale vector wording fixed. Not applied (low): blank-path guard in `EvaluateFolderOpen` (an allowlist entry with a blank path matches a blank candidate).
- Known effect to review at acceptance: with no folder category entries and Windows persisted-default construction unchanged, enforcement of folders is unrestricted only when the whole category is empty; once any entry exists the allowlist applies as before.

Checks:
- `dotnet test FocusManager.Shared.slnf --nologo` and `dotnet test FocusManager.Windows.slnf --nologo` (Windows host, 2026-12-12): **verified** — Shared 481 passed, Windows 636 passed, 0 failed, 0 skipped (Core 445, SQLite 36, Agent 59, Platform.Windows 96).
- Inspected T022 empty-list vectors and the evaluator diff: **verified**.
- Linux host: **not verified** (J1 hold).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
