---
id: T006
title: Add GitHub Actions CI
milestone: M1
status: partial
depends_on: ["T001", "T002", "T007"]
area: [".github/workflows/ci.yml", "tests/Windows/**", "AGENTS.md"]
---

# T006 — Add GitHub Actions CI

## Goal

Run shared and Windows checks in CI so that agents working on Linux also receive Windows validation.

## Sources

Legacy classification: type `chore`; platform `all`; priority `medium`.

Legacy ADR associations: ADR-0003, ADR-0007.

[ADR-0003](../docs/architecture/decisions/0003-source-tree-by-platform.md) and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

The repository had no CI before this task.

## Scope

Windows CI uses the verified Windows outputs of T001, T002 (both done) and T007 (partial). It does not depend on the Linux checks moved to [T155](T155-run-deferred-linux-work-after-j1.md) or on live launcher, restart and enforcement evidence. T029 owns shared storage tests. T006 owns only Windows registry test traits, the workflow and contributor guidance.

In scope:
1. Create `.github/workflows/ci.yml`: job `windows` on `windows-latest` builds and tests `FocusManager.Windows.slnf`. Use `microsoft/setup-msbuild` for WinUI if needed until WinUI is removed. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): the `shared` job on `ubuntu-latest`.
2. Mark tests requiring a real registry environment, Explorer COM, or administrator rights with a trait such as `[Trait("Category", "Integration")]`; exclude with a CI filter only if necessary. Do not disable or delete these tests.
3. State in `AGENTS.md` that CI provides final Windows-code validation.
4. Allow later jobs for Tauri (T017), the Linux agent (T020), and Android (T009); those tasks add their own jobs.

Out of scope: release publication and signing.

Planning change (T026, 2026-11-17): CI follows the SDK migration as well as storage/path fixes so the first required green jobs validate the intended SDK.

## Acceptance Criteria

1. The `windows` job is green on the main branch. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): the `shared` Linux job.
2. The SDK version is read from `global.json`.

## Checks

Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1). The Linux job and its checks are not part of this task; do not create or run a Linux job as a workaround for the hold.

- Inspect workflow syntax, runner selection, SDK selection, and any test-category filters.
- Run `dotnet test FocusManager.Shared.slnf` and run `dotnet test FocusManager.Windows.slnf` on Windows.
- After an authorized push, inspect the `windows` GitHub Actions job on the main branch; record CI verification as unavailable until such a run exists.

## Open Questions

None

## Result

Windows implementation complete. AC1 remains open. The Windows job has not run on GitHub because no push was authorized. The `shared` Linux job and its verification moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1). Recheck the `windows` job on main after the relevant authorization.

AC2 verified locally. The workflow reads `global.json`, builds the Windows solution including WinUI and runs all tests with no filter. Four Windows test files mark the synthetic registry cases as Integration. AGENTS.md explains the CI evidence boundary.

- actionlint 1.7.12 passed. Checked pinned action revisions against release tags, Windows runner selection, SDK input and test discovery.
- On a source archive of 950d842 with these trait changes, Visual Studio 18 Community MSBuild x64 restored and built the solution. A separate Build Tools installation failed SDK resolution (MSB4236). The hosted runner remains unverified.
- `dotnet test FocusManager.Windows.slnf --configuration Debug --no-build --nologo` passed 730 tests. `dotnet test FocusManager.Shared.slnf --nologo` passed 501. No tests skipped.
- Independent review found no blocking workflow issues. Requested Claude Opus 5.5 high for review, runtime settings unverified. Local results do not establish hosted CI success.

Hosted run (2026-12-16): the owner allowed one push of the local commits; GitHub Actions run [49898972388](https://github.com/Fenndd/FocusManager/actions/runs/49898972388) on `2e2c13a` built the Windows solution including WinUI and ran the tests in 3 m 24 s. Result: failure, 1 of 1765 tests. `WindowsHostPathRulesTests.UiPersistedDriveRoot_StillAllowsTheDriveRoot_AfterReload_RealGetFullPath` asserts its premise `Path.GetFullPath("D:") == "D:\"`, which fails on the runner because the checkout is on `D:` (`D:\a\FocusManager\...`). This is a test environment assumption, not a product defect; [T154](T154-limit-ci-to-necessary-checks.md) owns the fix and the CI scope review. AC1 stays open until a hosted run passes; push is again forbidden without a new owner instruction.
