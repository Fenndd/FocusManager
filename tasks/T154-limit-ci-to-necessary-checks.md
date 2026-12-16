---
id: T154
title: Limit GitHub Actions CI to checks that need CI
milestone: M1
status: in_progress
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
