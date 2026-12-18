---
id: T109
title: Share the SITE-003 site input normalizer in Core and run its vectors against the real implementation
milestone: M1
status: done
depends_on: ["T022"]
area: ["src/Shared/FocusManager.Core/**", "src/Windows/FocusManager.App/Views/SitesWhitelistPage.xaml.cs", "tests/Shared/FocusManager.Core.Tests/**", "test-vectors/site-normalization.json", "tasks/T109-share-site-input-normalizer-in-core.md"]
---

# T109 — Share the SITE-003 site input normalizer in Core and run its vectors against the real implementation

## Goal

Make one production SITE-003 normalizer, used by the Windows UI and by the shared vector tests, so `site-normalization.json` verifies shipped behavior.

## Sources

[Site rules](../docs/spec/sites.md) (SITE-003), [T022](T022-add-shared-test-vectors.md) Result (independent re-review limitation), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md).

## Scope

In scope: move the normalization/deduplication logic into `FocusManager.Core` (no OS APIs), call it from `SitesWhitelistPage`, make `SharedRuleVectorsTests` call it instead of the test-only oracle, and reconcile differences (for example `https://`, non-space whitespace) with the spec; any behavior change that is not already specified is raised as a `> ❓ Question:` in `sites.md`.
Out of scope: TypeScript/Kotlin consumers (T018, Android tasks), product decisions.

## Acceptance Criteria

1. The WinUI input handler and shared tests execute the same Core normalizer.
2. All `site-normalization.json` cases pass against it, and any vector/UI discrepancy is resolved or recorded as an owner question.

## Checks

- `dotnet test FocusManager.Shared.slnf --nologo` and `dotnet test FocusManager.Windows.slnf --nologo` on Windows; Visual Studio MSBuild build of `FocusManager.App` (dotnet build fails with the known ExpandPriContent limitation).

## Open Questions

None

## Result

Executed under Tier 2 (working default; owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`):

- Created [SiteInputNormalizer.cs](../src/Shared/FocusManager.Core/Rules/SiteInputNormalizer.cs) (`FocusManager.Core.Rules.SiteInputNormalizer`) with pure-string `NormalizePattern(string? input)` and `IsDuplicate(string? input, IEnumerable<string?> existingPatterns)` (no OS APIs).
- Reconciled the documented T022/T109 differences against `SITE-003` and `test-vectors/site-normalization.json`:
  - `https://` (`reject-scheme-without-host`): trims leading `/` before checking `"://"` and rejects when `Uri.TryCreate` fails or `absoluteUri.Host` is empty/whitespace, returning `null` instead of collapsing `https://` into `https:` and building `https://https:`.
  - Non-space whitespace (`reject-internal-tab`, `reject-whitespace-only`): rejects any whitespace character via `char.IsWhiteSpace` rather than checking only `' '`.
- Updated [SitesWhitelistPage.xaml.cs](../src/Windows/FocusManager.App/Views/SitesWhitelistPage.xaml.cs) (`Add_Click`) to call `SiteInputNormalizer.NormalizePattern` and `SiteInputNormalizer.IsDuplicate`, removing the duplicated local `NormalizeHostPattern` and `NormalizeHost` helpers.
- Updated [SharedRuleVectorsTests.cs](../tests/Shared/FocusManager.Core.Tests/SharedRuleVectorsTests.cs) (`SiteNormalizationVector_MatchesSite003Reference`) to execute all 25 `test-vectors/site-normalization.json` cases against `SiteInputNormalizer.NormalizePattern` and `SiteInputNormalizer.IsDuplicate`, removing the test-only `NormalizeSitePattern` and `NormalizeHost` reference oracle. Preserved all 25 cases in `test-vectors/site-normalization.json` unchanged.

Checks:
- `dotnet test FocusManager.Shared.slnf --nologo` (482 passed: `Core` 446, `Sqlite` 36, 0 failed/skipped), `dotnet test FocusManager.Windows.slnf --nologo` (676 passed: `Core` 446, `Sqlite` 36, `Platform.Windows` 126, `Agent` 68, 0 failed/skipped), and VS `MSBuild.exe src/Windows/FocusManager.App/FocusManager.App.csproj /p:Configuration=Debug /p:Platform=x64` (`MSBUILD_EXIT=0`): **verified** (2026-12-12).
- `git diff --check`: **verified** (`exit 0`).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.

### Stored pattern length (S93)

The existing Core entry points reject normalized patterns above 255 Unicode code points, including a wildcard and root dot in that count. Eight new cases and the existing 25 vectors passed together; three of the new cases failed before the production fix. No full solution or native WinUI verification was performed for this follow-up. See [S93](../docs/spec/decisions.md#s93-enforce-the-stored-website-pattern-length-in-shared).
