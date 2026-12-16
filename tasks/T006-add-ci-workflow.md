---
id: T006
title: Add GitHub Actions CI
milestone: M1
status: done
depends_on: ["T001", "T002", "T007"]
area: ["tasks/T006-*"]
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

Windows CI uses the verified Windows outputs of T001, T002 (both done) and T007 (done). It does not depend on the Linux checks moved to [T155](T155-run-deferred-linux-work-after-j1.md) or on live launcher, restart and enforcement evidence. T029 owns shared storage tests. T006 owns only Windows registry test traits, the workflow and contributor guidance.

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

**AC1 verified.** The authorized [main run 49910122684](https://github.com/Fenndd/FocusManager/actions/runs/49910122684) at `9597883` on 2026-12-16 passed, including the `windows` job (2 min 37 s). Its job conclusion was rechecked on 2026-12-17. [T154](T154-limit-ci-to-necessary-checks.md) corrected the runner-specific drive-root test assumption from [the failed first run](https://github.com/Fenndd/FocusManager/actions/runs/49898972388) and defines the accepted CI scope. The Windows job builds the clean Windows solution including WinUI, then tests Core, Agent and Platform.Windows excluding Integration and Persistence.Sqlite. The latter checks remain local, not disabled. Linux CI belongs to [T155](T155-run-deferred-linux-work-after-j1.md) under J1.

**AC2 verified.** Inspected `.github/workflows/ci.yml`: `windows-latest`, pinned setup-dotnet with `global-json-file: global.json`, x64 MSBuild, and the T154 filter. The workflow, SDK selector and `AGENTS.md` guidance at local baseline `9ee71b6` match `9597883`. T006 added the workflow, guidance and Windows registry test traits; this reconciliation edits only this task and the central records.

**Checks and limits.** T154 records actionlint, the full Windows solution run (1,765 passed locally) and independent verification of the filtered CI command (1,435 passed locally). At `9ee71b6` on Windows the shared solution passed again (1,194 Core + 276 Persistence.Sqlite). No new push, hosted run or full Windows run for the local tip is claimed. Hosted success covers only the cited revision.

**Acceptance.** Provisionally accepted on 2026-12-17 by the delegated intake agent (Astra 6.3 high requested) under the owner's [completed-task instruction](../docs/spec/decisions.md#s1-t006-hosted-ci). Both criteria are met within the accepted T154 boundary.
