---
id: T119
title: Ignore the implicit Windows root when activating folder restrictions
milestone: M1
status: in_progress
depends_on: []
area: ["src/Shared/FocusManager.Core/Rules/**", "src/Windows/FocusManager.Platform.Windows/*PathRules*", "tests/Shared/**", "tests/Windows/**/FolderEnforcerTests.cs", "test-vectors/**"]
---

# T119 — Ignore the implicit Windows root when activating folder restrictions

## Goal

Keep all folders accessible in a sites-only Windows session.

## Sources

[N2](../docs/spec/decisions.md#n2-windows-folder-activation), [PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [vectors](../test-vectors/README.md).

## Scope

Direct correction of existing Windows behavior requested on 2026-12-14. No new profile runtime, storage migration or service design is needed. Preserve the persisted default, Unix fixtures and unrelated T013 edits. T087 covers a physically empty list separately.

## Acceptance Criteria

1. A persisted nonrecursive default root alone imposes no folder restrictions, including other drives.
2. With user rules, the root stays allowed, unrelated children remain restricted and explicit recursion is respected.
3. Shared examples and regression tests exercise both cases, including a Windows enforcement or persistence boundary.

## Checks

Run dotnet test FocusManager.Shared.slnf and dotnet test FocusManager.Windows.slnf on Windows. Inspect vector changes and run git diff --check.

## Open Questions

None.

## Result

In progress.
