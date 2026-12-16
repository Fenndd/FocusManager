---
id: T154
title: Limit GitHub Actions CI to checks that need CI
milestone: M1
status: done
depends_on: ["T006"]
area: [".github/workflows/**", "tests/Directory.Build.props", "AGENTS.md", "docs/engineering/**"]
---

# T154 — Limit GitHub Actions CI to checks that need CI

## Goal

CI spends its limited minutes only on checks that need CI, while reliable and representative checks stay local.

## Sources

Owner instruction of 2026-12-16 ([Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)); [T006](T006-add-ci-workflow.md); [Windows CI job](../.github/workflows/ci.yml).

## Scope

Created on 2026-12-16 from the owner's instruction. In scope: review the workflow and choose, with a written reason per item, what CI runs (for example a clean-checkout build and the fast shared and platform unit tests that prove the pushed tree builds) and what stays local (for example long or environment-dependent suites, the WinUI build if it is slow and locally verified, registry integration tests); triggers, path filters, concurrency cancellation, caching and timeouts that save minutes; update AGENTS.md's CI paragraph. Also fix the hosted failure of run 49898972388: `WindowsHostPathRulesTests.UiPersistedDriveRoot_StillAllowsTheDriveRoot_AfterReload_RealGetFullPath` assumes that `D:` has no current directory, which is false when the checkout is on `D:`; make it independent of the runner's drives or keep it local. Push stays forbidden: the workflow is validated locally (for example with `actionlint` if available) and runs on GitHub only after the owner authorizes a push.

## Acceptance Criteria

1. The host-environment test above passes regardless of the checkout drive or is excluded from CI with a reason; the workflow runs only the selected checks, with the reason for each kept and each excluded check recorded with where it runs instead.
2. Minute-saving settings (path filters, concurrency, caching, timeouts) are present and the estimated run time is stated.
3. AGENTS.md states which checks CI runs and which stay local.

## Checks

- Local workflow lint or YAML parse; run the selected commands locally on Windows.
- Inspect the diff; no push.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

2026-12-16: made eligible by the owner's instruction of 2026-12-16 (Q5), which authorizes this work while T006 is `partial`; status `ready`, then `in_progress` under run `fm1214-dev` (L2-1219). No push.

Implementation (worker t154, uncommitted; the parent commits):

- AC1, host test: `tests/Windows/FocusManager.Platform.Windows.Tests/WindowsHostPathRulesTests.cs` `UiPersistedDriveRoot_StillAllowsTheDriveRoot_AfterReload_RealGetFullPath` picks at run time a drive (Z: down to C:) that is not the current drive and whose `Path.GetFullPath` is its root (helper `DriveWithoutCurrentDirectory`). The former `E:\` deny case uses the current drive root. Test-only; no product code changed.
- Reproduction: a clean `git archive HEAD` copy, mapped as `D:` with `subst`, fails this test as on run 49898972388 (exit 1). With the fix it passes on `D:` (exit 0) and in the repository on `C:` (exit 0). The `subst` mapping was removed afterwards.
- AC1, workflow (`.github/workflows/ci.yml`), kept checks and reasons:
  - Clean-checkout build of `FocusManager.Windows.slnf` including WinUI (about 73 s on the hosted runner). Only a clean checkout proves that the tracked tree compiles with the pinned SDK; the WinUI app is the main consumer of those tracked files. The owner may drop the WinUI part (about 1 min) if that gap is acceptable; not done.
  - Non-Integration tests of the Windows solution (1711 of 1765): shared Core and Persistence.Sqlite, Agent and Platform.Windows unit tests. They prove the clean tree for test code and fixtures. Superseded by the revision below: Persistence.Sqlite moved to local runs.
- AC1, excluded checks and where they run instead:
  - `[Trait("Category", "Integration")]` tests (54): real registry keys with synthetic values, Explorer COM, IPC schema. They depend on the local Windows environment; run locally with `dotnet test FocusManager.Windows.slnf` without filter. Their runtime is about 0.5 s, so this is a scope decision, not a minute saving; removing the filter costs almost nothing if the owner wants them in CI.
  - Shared-only solution run: redundant, its tests are part of the Windows solution run.
  - `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs`: deterministic, seconds long; run locally.
  - Android Gradle: no CI job yet; run locally (`gradlew build testDebugUnitTest`). Linux: no job (owner hold J1; T155).
- AC2, minute-saving settings: `paths-ignore` for `docs/**`, `tasks/**` and `**/*.md` on push and pull request (docs-only changes start no run); `concurrency` with `cancel-in-progress: true` per ref; NuGet cache through `actions/setup-dotnet` `cache: true` keyed on `**/*.csproj` and `**/Directory.Build.props`; `timeout-minutes: 20` on the job.
- Estimated run time when a run starts: about 2.5 to 3 minutes on `windows-latest` (estimate from run 49898972388: checkout 9 s, SDK setup 29 s, build 73 s, test step 87 s); a docs-only change costs 0 minutes. The cache and filter savings are not measured on the hosted runner. Superseded by the revision below (about 2.5 minutes).
- AC3: AGENTS.md "Build and Tests" CI paragraph lists the CI checks and the local-only checks.

Checks (local, Windows; no push):

- `actionlint` 1.7.12 (binary outside the repository) on `.github/workflows/ci.yml`: verified, exit 0; negative control with a broken expression exits 1. No Python YAML module is installed, so actionlint is the YAML parse.
- Exact CI build command `MSBuild.exe FocusManager.Windows.slnf /restore /m /p:Configuration=Debug /nologo /v:minimal` (Visual Studio 18 MSBuild; `msbuild` is not on PATH): verified in the repository (exit 0, 0 errors) and in a clean copy of HEAD with the fixed test (exit 0, 0 errors). Local timings are not comparable to the hosted runner.
- Exact CI test command with `--filter "Category!=Integration"`: verified, exit 0; 1711 passed (Agent 61, Persistence.Sqlite 276, Core 1193, Platform.Windows 181) in the repository and in the clean copy.
- Integration subset `--filter "Category=Integration"`: verified, 54 passed (Agent 15, Platform.Windows 39).
- `dotnet test FocusManager.Windows.slnf` (full): verified, exit 0; 1765 passed, 0 failed, 0 skipped.
- `git diff --check`: verified, exit 0 (the edited test file was normalized to LF as `.gitattributes` requires).
- Not verified: a hosted GitHub Actions run of the new workflow (push not authorized); the multi-line `cache-dependency-path` on a hosted runner; the `paths-ignore` behavior on GitHub.

Risks:

- A docs-only pull request reports no check. There is no branch protection on `main` (API returns 404), so this blocks nothing today; if a required check is added later, docs-only pull requests would wait.
- Integration tests no longer run in CI; a registry or COM regression is caught only by the local full run.
- `cancel-in-progress` on `main` can leave an intermediate pushed commit without a run; the latest commit is still validated.

Hosted run 49903240252 on d732e44 (old workflow; pushed by L1 with the owner's force-push authorization) failed only this test, as expected: `UiPersistedDriveRoot_StillAllowsTheDriveRoot_AfterReload_RealGetFullPath` in Platform.Windows (219 of 220 passed; Agent 76 and Core 1193 passed). The fix above is local and not pushed.

Revision after the hosted timing of run 49903240252 (L1, 2026-12-16; actionlint 1.7.12 rerun exit 0): the job took about 4 minutes (20:58:25 to 21:02:31 UTC) and the Persistence.Sqlite suite alone took 1 min 27 s, while Core, Agent and Platform.Windows took seconds. The owner wants minutes saved, so `FocusManager.Persistence.Sqlite.Tests` (276 tests, deterministic and file-local) moved from CI to local runs; the CI test filter is now `Category!=Integration&FullyQualifiedName!~FocusManager.Persistence.Sqlite.Tests` (1435 tests: Core 1193, Platform.Windows 181, Agent 61). The estimate drops to about 2.5 minutes per started run (checkout, SDK setup and the WinUI build dominate). AGENTS.md updated. Check: the new filter locally, exit 0, 1435 passed.

Orchestrator (L2-1219, 2026-12-16): diff inspected; status `review`. Independent review on 2026-12-16 (Codex gpt-6.1-sol high, fresh chat, review-checkpoint `fm1219-t154`, revision 816196d): **no findings**. The reviewer reran, on a fresh `git archive` snapshot, actionlint (exit 0), the exact MSBuild clean build including WinUI (exit 0) and the exact filtered CI test command (exit 0, 1435 passed; the excluded Persistence project reports no matches without failing), plus the focused drive-root regression test (1 passed). It confirmed from the pinned `setup-dotnet` source that the explicit csproj/props cache globs do not need lock files. Not independently verified: hosted execution and the minute savings, which await the single owner-authorized push. Executor: claude-haiku-5-5 high (requested; execution settings not independently verified).

Hosted run 49910122684 on 9597883 (pushed by L1 under the owner's single post-review authorization, fast-forward from d732e44): **success**. Job `windows` 21:32:44 to 21:35:21 UTC, 2 min 37 s: checkout 8 s, setup-dotnet 34 s, setup-msbuild 1 s, build including WinUI 85 s, Core/Agent/Platform.Windows tests 13 s, post setup-dotnet cache save 11 s. This matches the estimate of about 2.5 minutes and confirms the drive-root test fix on the hosted `D:` checkout. The NuGet cache saving shows on later runs only (this run saved the cache). Push is forbidden again.

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)): all three criteria are verified, the independent review found nothing, and hosted run 49910122684 passed. The optional removal of the WinUI build from CI (about 1 minute) is left to the owner and is not a gate.
