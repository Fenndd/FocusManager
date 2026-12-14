---
id: T012
title: Align Core rules with the new specification
milestone: M1
status: done
depends_on: ["T001"]
area: ["src/Shared/FocusManager.Core/Rules/RuleEvaluator.cs", "tests/Shared/FocusManager.Core.Tests/**", "tests/Windows/FocusManager.Agent.Tests/**", "test-vectors/**", "docs/spec/apps.md", "docs/spec/profiles.md", "docs/spec/sites.md"]
---

# T012 — Align Core rules with the new specification

## Goal

Apply the owner-approved application and site matching semantics in Core and record the corresponding Windows implementation statuses.

## Sources

Legacy classification: type `change`; platform `shared`; priority `high`.

Requirement identifiers: `APP-003`, `APP-004`, `PRF-004`, `SITE-002`, `SITE-004`.

[Application rules](../docs/spec/apps.md), [profiles](../docs/spec/profiles.md), [site rules](../docs/spec/sites.md), and [owner decisions](../docs/spec/decisions.md).

Owner decisions change current `src/Shared/FocusManager.Core/Rules/RuleEvaluator.cs` behavior:

| Requirement | Current behavior | Required behavior |
| --- | --- | --- |
| APP-003 removed, decision I1 | An application can be allowed by its `.exe` name | Full path only (APP-002) |
| APP-004 / PRF-004, decision E7 | Empty application lists block all new applications | Empty lists impose no restriction |
| SITE-002, decision I3 | `example.com` matches only that exact host | `example.com` matches the domain and all subdomains, as does `*.example.com` |

Chrome policy already treats `example.com` as including subdomains, so the site change applies only to `RuleEvaluator`.

## Scope

In scope:
1. Change `RuleEvaluator` according to the table.
2. Update `RuleEvaluatorTests` and agent tests in `tests/Windows/FocusManager.Agent.Tests` that assume the old behavior, for example `EvaluateApplicationStart_Allows_ByFileNameFallback_WhenFullPathUnavailable`.
3. Mark Windows implementation statuses `done` in `docs/spec/apps.md`, `profiles.md`, and `sites.md` once verified.
4. Follow the shared-rule test-vector policy (ADR-0005): create/update the minimal common examples for every changed matching rule even if test-vectors/ does not yet exist; T022 supplies the complete suite and loader.

Out of scope: WinUI warning text (SM-006); screens move to Tauri in T018.

Planning change (T026, 2026-11-17): Remove the conditional vector obligation: ADR-0005 requires examples with every shared matching-rule change.

## Acceptance Criteria

1. Behavior matches the table and is covered by tests.
2. `dotnet test FocusManager.Shared.slnf` passes; Windows tests pass on Windows.
3. The specification records the new implementation state.

## Checks

- Run `dotnet test FocusManager.Shared.slnf`, including the full-path-only, empty-list, domain/subdomain, and wildcard cases.
- Run `dotnet test FocusManager.Windows.slnf` on Windows.
- Inspect updated requirement statuses and shared examples against the table.

## Open Questions

None

## Result

Implemented the owner-approved Core rule semantics and updated tests, shared test vectors, and specification statuses:

- `src/Shared/FocusManager.Core/Rules/RuleEvaluator.cs`:
  - Removed the `.exe` filename fallback from `EvaluateApplicationStart` so applications match by normalized full path only (`APP-002`, `APP-003` removed under decision `I1`).
  - Updated `EvaluateApplicationStart` and `EvaluateSiteOpen` to allow when `AllowedApps` / `AllowedSites` is empty (`APP-004`, `SITE-004`, `PRF-004`, decision `E7`).
  - Updated `HostMatchesPattern` so plain host patterns (`example.com`) match the domain itself and all subdomains case-insensitively on a dot boundary, identically to `*.example.com`, without matching non-subdomain suffixes such as `notexample.com` (`SITE-002`, decision `I3`), and guarded empty `"*."` wildcard suffixes.
- `tests/Shared/FocusManager.Core.Tests/`:
  - Updated `RuleEvaluatorTests.cs` for empty-list allow semantics, full-path-only application matching (denying filename-only and same-filename-in-different-directory inputs), and domain/subdomain/wildcard/non-suffix site matching.
  - Updated `WindowsCompatibilityRegressionTests.cs` (`Code.exe` and `C:Code.exe` now denied under T012 / decision `I1`).
  - Added `CoreRulesSpecVectorTests.cs` to load and verify `test-vectors/core-rules-spec.json` against `RuleEvaluator`.
- `tests/Windows/FocusManager.Agent.Tests/AppEnforcerTests.cs`:
  - Updated restriction/exemption tests to use a non-empty application allowlist and added `EnforceAsync_DoesNothing_WhenAllowedAppsIsEmpty`.
- `test-vectors/core-rules-spec.json` and `test-vectors/README.md`:
  - Added 17 shared rule examples (ADR-0005) covering `APP-002`, `APP-003` removal, `APP-004`, `SITE-002`, and `SITE-004`, and documented the suite in `test-vectors/README.md`.
- `docs/spec/apps.md`, `docs/spec/profiles.md`, `docs/spec/sites.md`:
  - Updated Windows implementation statuses for `APP-002` (clarification note), `APP-003` (`n/a`, filename fallback removed in T012), `APP-004` (`done`), `PRF-004` (`done` for allowlist mode on websites and applications; folders retain `C:\` under `FLD-004`), and `SITE-002` (`done`).

### Checks

- `dotnet test FocusManager.Shared.slnf --nologo` — **verified** (0 failed, 354 passed, 0 skipped):
  - `FocusManager.Core.Tests.dll`: 318 passed, 0 failed, 0 skipped
  - `FocusManager.Persistence.Sqlite.Tests.dll`: 36 passed, 0 failed, 0 skipped
- `dotnet test FocusManager.Windows.slnf --nologo` — **verified** on Windows (0 failed, 505 passed, 0 skipped):
  - `FocusManager.Core.Tests.dll`: 318 passed, 0 failed, 0 skipped
  - `FocusManager.Persistence.Sqlite.Tests.dll`: 36 passed, 0 failed, 0 skipped
  - `FocusManager.Platform.Windows.Tests.dll`: 96 passed, 0 failed, 0 skipped
  - `FocusManager.Agent.Tests.dll`: 55 passed, 0 failed, 0 skipped
- `EvaluateFolderOpen` empty-list behavior was intentionally left unchanged (out of scope for T012; Windows retains `C:\` under `FLD-004`). WinUI warning text (`SM-006`) remains out of scope (moves to Tauri in T018).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
