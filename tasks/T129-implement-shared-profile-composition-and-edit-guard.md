---
id: T129
title: Implement shared multi-profile composition and active profile edit guard
milestone: M5
status: done
depends_on: ["T021", "T028", "T029", "T128"]
area: ["src/Shared/FocusManager.Core/Profiles/Composition/**", "tests/Shared/FocusManager.Core.Tests/Profiles/**", "test-vectors/profile-modes.json", "test-vectors/README.md", "tasks/T129-implement-shared-profile-composition-and-edit-guard.md"]
---

# T129 — Implement shared multi-profile composition and active profile edit guard

## Goal

Give the desktop agent one platform-neutral C# evaluator that decides application, website and folder access from the set of active profiles in either mode, plus a guard that rejects every mutation of an active profile, both proven by the shared vectors.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session)
- [APP-001](../docs/spec/apps.md#app-001-blocking-launch), [APP-002](../docs/spec/apps.md#app-002-matching-the-full-identifier), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [SITE-001](../docs/spec/sites.md#site-001-blocking-websites)–[SITE-004](../docs/spec/sites.md#site-004-empty-list-means-no-restrictions), [SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked), [FLD-001](../docs/spec/folders.md#fld-001-blocking-folder-opening)–[FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed)
- Owner decisions [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [N2](../docs/spec/decisions.md#n2-windows-folder-activation), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) `ProfileDocument` contract, [T029](T029-migrate-whitelists-to-profiles.md) `StoredProfile`/`ProfileDocumentMapper`, [T128](T128-align-active-profile-edit-vectors.md) `test-vectors/profile-composition.json`, [test-vectors/README.md](../test-vectors/README.md), [architecture code placement](../docs/architecture/README.md#where-to-put-new-code)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). T029 and T128 are in `review` without `accept_before_dependents`; the owner's 2026-12-14 authorization permits building on them before acceptance.

In scope:
1. A typed reader in `FocusManager.Core/Profiles/Composition` that extracts, for one platform key (`windows`, `linux`, `android`), the mode and the application, website and folder entries of a `StoredProfile` document. Tombstoned profiles contribute nothing.
2. An effective-restriction evaluator for a set of active profiles: per category independently, empty lists contribute no restriction, nonempty allowlists intersect, nonempty blocklists union and any block wins (PRF-005). Matching reuses the existing `IPathRules` and site matching of `RuleEvaluator` without changing their current allowlist results.
3. Essential-exception inputs as plain identity sets supplied by the caller: Protected System Components are never denied in any mode (APP-005); enabled ordinary Default Exceptions supplement every nonempty allowlist application category and never cancel a block contributed by any active blocklist (APP-007, L6). The FLD-004 nonrecursive root keeps its N2 behavior for allowlist folder categories.
4. A query that reports whether any active profile restricts websites, for SITE-006 consumers.
5. An active-profile edit guard over `IProfileStore` writes: saving, replacing or tombstoning a profile whose ID is in the supplied active set is rejected with a typed result at every protection level and leaves the stored document and revision unchanged; inactive profiles are written normally. Session actions do not pass through the guard.
6. A C# loader that executes every case kind in `test-vectors/profile-composition.json` against the evaluator and guard.
7. A new `test-vectors/profile-modes.json` with concrete identifiers (Windows and Unix path styles, Android package names, hosts, non-root folders) for both modes, with a per-case platform marker so each consumer runs the applicable cases, mixed active profiles and essential-exception inputs, documented in `test-vectors/README.md`. Edit only the `profile-composition.json` consumer entry and the new suite's row and format section in the README; integrate that file after T088 releases it.

Out of scope: wiring into `SessionController` or the agent (T132), session persistence and default-exception override storage (T130), Windows identity resolution (T131), Kotlin consumers (T139), UI, synchronization, blocklist folder entries that target the system drive root and the blocklist FLD-005 fallback (T032 question Q1), Linux execution (J1).

## Acceptance Criteria

1. The loader runs every case in `test-vectors/profile-composition.json` and fails on a missing file, an unknown `version` or an unknown case `kind`; all cases pass.
2. Every case in `test-vectors/profile-modes.json` passes. The suite covers each category in both modes, empty categories in both modes, allowlist intersection, blocklist union, mixed-mode block precedence, ending one of two sessions, a Protected System Component allowed under both an allowlist and a blocklist that names it, an enabled ordinary default allowed under an allowlist but denied when another active profile blocklists it, a disabled ordinary default denied under a nonempty allowlist, and the website-restriction query.
3. Guard tests show rejected save and tombstone of an active profile for `normal`, `friction`, `password` and `strict`, with unchanged stored JSON and revision, and accepted writes after the profile leaves the active set.
4. Existing tests and vector suites pass unchanged; `FocusManager.Core` gains no platform, OS or new package reference.

## Checks

- `dotnet test FocusManager.Shared.slnf` (Windows host; Linux execution deferred under J1 and reported as not verified).
- `node contracts/validate-profile-model.mjs` and `node contracts/generate.mjs --check`.
- `git diff --check`; inspect `FocusManager.Core.csproj` for new references.

## Open Questions

None. Folder blocklist entries targeting the system drive root and the blocklist FLD-005 fallback (T032 Q1) are excluded from this task's vectors.

## Result

Implemented in `FocusManager.Core/Profiles/Composition` (no new reference or package; `FocusManager.Core.csproj` is unchanged) and proven by the vectors on a Windows host.

- `ProfileRulesReader.Read(StoredProfile, ProfilePlatform)` returns a `ProfileRules` (mode plus application, website and folder entries) for `windows`, `linux` or `android`; a tombstone yields empty lists, an omitted platform entry yields empty application and folder lists, and Android has no folders.
- `ProfileCompositionEvaluator` evaluates applications, websites and folders per category over the active set: empty lists contribute nothing, nonempty allowlists intersect, nonempty blocklists union, any block wins. It reuses `RuleEvaluator` for application, site and allowlist-folder matching (a single-profile test compares it with the existing evaluator; existing evaluator code and results are untouched). Allowlist folders keep the N2 root rule: the nonrecursive implicit root alone restricts nothing and stays accessible when other folder rules apply, whether or not the profile lists it.
- `EssentialExceptions` carries plain identity sets. A Protected System Component is allowed in every mode, including when an active blocklist names it. Enabled ordinary Default Exceptions supplement every nonempty allowlist application category and never cancel a blocklist match; a disabled default is simply omitted.
- `ProfileCompositionEvaluator.RestrictsWebsites` reports whether any active profile has a nonempty website list in either mode (SITE-006).
- `ActiveProfileEditGuard.SaveProfileAsync` rejects a save, replacement or tombstone of an ID in the supplied active set with `ProfileWriteResult(RejectedActiveProfile)`, before the store is called, so the stored document and revision are unchanged; other IDs are written. IDs compare ordinally. Session actions never reach it.
- Tests are in `tests/Shared/FocusManager.Core.Tests/Profiles/`: `ProfileCompositionVectorTests` (all four case kinds; fails on a missing file, an unknown `version` or an unknown `kind`; the `protectionLevels` parameter expands to all four levels), `ProfileModesVectorTests`, `ActiveProfileEditGuardTests`, `ProfileRulesReaderTests`, `ProfileCompositionEvaluatorTests`, with an in-memory `IProfileStore` and a builder that makes real profile documents through `ProfileDocumentMapper`.
- `test-vectors/profile-modes.json` has 33 cases with a per-case `platforms` marker; `test-vectors/README.md` has the new suite row, the updated `profile-composition.json` consumer entry and the `profile-modes.json` format section. No other README section was edited.

Acceptance criteria: AC1 verified (18 cases, plus loader failure tests for the missing file, version 2 and an unknown kind). AC2 verified: the suite covers each category in both modes, empty categories, allowlist intersection, blocklist union, mixed-mode block precedence, ending one of two sessions, a Protected System Component under an allowlist and under a blocklist that names it, an enabled default allowed under an allowlist and denied when another profile blocklists it, a disabled default denied under a nonempty allowlist, and the website query. AC3 verified for `normal`, `friction`, `password` and `strict` (rejected save, tombstone and remote-style replacement; accepted after deactivation). AC4 verified: the existing tests pass unchanged and `FocusManager.Core.csproj` has no new reference.

### Checks

- `dotnet test FocusManager.Shared.slnf`: passed (Core.Tests 635, Persistence.Sqlite.Tests 104; the new Profiles tests are 94 of the Core total). Logs: `.agent-local/t129/shared.log`.
- `dotnet test FocusManager.Windows.slnf`: passed (exit 0; Sqlite 104, Agent 73, Platform.Windows 190, Core.Tests included). Log: `.agent-local/t129/windows.log`.
- `node contracts/validate-profile-model.mjs`: passed (18 composition cases, 8 valid and 8 invalid examples). `node contracts/generate.mjs --check`: up to date. `git diff --check` on the T129 paths: clean.
- A temporary mutation (no Protected System Component check, no default supplement) made 8 of the new tests fail; it was reverted.
- Not verified: Linux host execution (owner hold J1). The `linux` cases are pure string logic and ran on the Windows host with Unix path rules; they do not claim Linux support.

### Limitations and choices the specification does not settle

- Blocklist folder entries that target the system drive root and the blocklist FLD-005 fallback (T032 Q1) are not covered by vectors; such an entry is matched like any other blocklist folder entry.
- The SITE-006 query counts only the `websites` list. Whether keyword or content-section rules should also count is not decided here.
- An unparsable website candidate is denied by an allowlist and not blocked by a blocklist. The shared vectors do not cover it.
- Wiring into `SessionController` and the agent (T132), stored default-exception overrides (T130), Windows identity resolution (T131) and Kotlin consumers (T139) remain with their tasks. ROADMAP.md and STATUS.md were not changed by this work.

Independent review (2026-12-15): antigravity reviewer (Gemini 4 Neon medium, observed) found no findings for cec7ea9 after checking composition semantics, essential exceptions, FLD-004/N2 behaviour, that T032 Q1 is not decided, the edit guard at all four levels, vector portability and loader strictness; Shared suite (Core 635, Persistence 104), validate-profile-model and generate --check passed.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks. T032 Q1 (blocklist folder entries for the system drive root) is excluded from this task and stays an owner question.
