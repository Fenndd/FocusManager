---
id: T159
title: Consolidate unpublished work and publish it through a pull request
milestone: M1
status: done
depends_on: []
area: [".github/workflows/**", "tasks/T159-consolidate-and-publish-history.md"]
---

# T159 — Consolidate unpublished work and publish it through a pull request

## Goal

Publish the integrated work as a reviewable series of commits and leave one main branch and one checkout.

## Sources

Owner request and follow-up on 2026-12-18, [repository rules](../AGENTS.md),
[CI scope](T154-limit-ci-to-necessary-checks.md) and [workflow](../docs/engineering/DEVELOPMENT_WORKFLOW.md).

## Scope

Review the unpublished range, reconcile all local branches and worktrees, and preserve a private recovery copy.
Check CI and adjust it where necessary. The owner authorized pushing a temporary branch, creating a pull
request, waiting for CI, merging into main and removing the temporary branch. Preserve published history
and existing product decisions, acceptance states and verification holds.

## Acceptance Criteria

1. All local tips and worktree changes are accounted for. The published base remains an ancestor.
2. Commits have descriptive subjects and bodies, with related follow-ups folded together and mixed changes separated.
3. The pull request passes applicable hosted checks and is merged. Only main and its primary checkout remain.

## Checks

- Inspect Git refs, worktree status including untracked files, patch and tree comparisons and recovery data.
- Compare the reconstructed tree with the integrated snapshot. Inspect the commit messages and diff.
- Review both workflows, run applicable local checks and inspect GitHub checks for the pull request.
- Verify the merged pull request, remote heads, local branches, working tree and worktree list.

## Open Questions

None.

## Result

This record applies to `main` on delivery of [PR #7](https://github.com/Fenndd/FocusManager/pull/7).
Acceptance: The owner explicitly accepted T159 on 2026-12-18.

1. **Verified content and recovery.** Compared 22 local branches and 171 checkouts, including the
   staged files in 21 secondary checkouts. Recovered the two new [T094](T094-implement-android-usage-network-and-geofence-adapters.md)
   Wi-Fi files. Earlier variants of the SQLite migration, notice handling and task records were already
   superseded in the integrated tree. Restored a private Git bundle in an empty repository and checked
   the original tips, index snapshots and object connectivity. Removed 170 secondary checkouts and 21
   local branches after verifying their contents. No backup or machine logs are part of the PR.
2. **Verified history.** Kept the published base `9597883` and regrouped the 146 unpublished commits
   into 87. The old tip `147da8e` and rebuilt tip `065464b` have the same tree
   `739db047cab9836ff7284341ff3bd3bee462d20c`. The next commit adds the recovered adapter, tests and
   T094 note. This final change records T159 in the task index and current status. Checked the subjects,
   bodies, per-commit whitespace, final diff, documentation links and task dependencies.
3. **Verified checks and delivery evidence.** The [Windows job](https://github.com/Fenndd/FocusManager/actions/runs/50331339295)
   built WinUI and passed 1,599 tests. The [Desktop job](https://github.com/Fenndd/FocusManager/actions/runs/50331339554)
   built the locked Tauri application. Both ran on `a01bce3`, the last source change.
   The [PR checks](https://github.com/Fenndd/FocusManager/pull/7/checks) and merge event identify the
   final revision. Both [Windows](https://github.com/Fenndd/FocusManager/actions/runs/50332742216) and
   [Desktop](https://github.com/Fenndd/FocusManager/actions/runs/50332742266) passed on merge commit
   `f63cd9a`. Verified that only main and its primary checkout remained using `git ls-remote --heads origin`, `git branch --list`,
   `git worktree list` and `git status -sb`. Only the temporary PR ref was used for publication.

Local checks on a clean Windows export passed. MSBuild built the Windows solution and
`dotnet test FocusManager.Windows.slnf --no-build --filter "Category!=Integration"` passed
1,914 tests including SQLite. The intermediate ledger migration passed 1,512 shared tests
after its v5/v6 test setup was moved into the same commit. Android's offline `testDebugUnitTest`
passed 691 cases including the six recovered tests. Desktop passed 81 Node tests, the frontend
build, 8 default Rust tests, 9 fixture tests and the locked embedded build. Generation drift,
profile examples and actionlint passed. The independent tier 2 workflow review (GPT-6.1 Sol,
medium requested, runtime settings unverified) found no issue requiring a change to the CI scope.
Live enforcement, VM, emulator, physical-device and Linux checks were outside this publication.
