---
id: T022
title: Create shared rule test vectors for all platforms
milestone: M1
status: done
depends_on: ["T012"]
area: ["test-vectors/**", "tests/Shared/FocusManager.Core.Tests/**", "AGENTS.md"]
---

# T022 — Create shared rule test vectors for all platforms

## Goal

Provide common rule examples that verify equivalent C#, TypeScript, and Kotlin behavior across platforms.

## Sources

Legacy classification: type `chore`; platform `all`; priority `medium`.

Requirement identifiers: `APP-002`, `SITE-002`, `SITE-003`, `FLD-002`, `FLD-003`, `PRF-004`.

Legacy ADR associations: ADR-0005.

[Application rules](../docs/spec/apps.md), [site rules/input](../docs/spec/sites.md), [folder rules](../docs/spec/folders.md), [profiles](../docs/spec/profiles.md), and [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md).

There is no production code shared by every platform. Equivalent rule behavior is established through common examples; C# desktop rules, TypeScript desktop input validation, and Kotlin Android implementations consume them.

## Scope

In scope:
1. Create root `test-vectors/` with JSON input/expected-result examples for site matching (SITE-002), site input normalization (SITE-003), application matching (APP-002), folders with/without subfolders (FLD-002, FLD-003), and empty lists (PRF-004). Document the format in a README.
2. Make `tests/Shared/FocusManager.Core.Tests` read these files and test `RuleEvaluator`.
3. State in `AGENTS.md`: rule changes require vector changes; new platforms must run the examples.

Out of scope: TypeScript and Kotlin consumers belong to T018 and Android tasks.

Review handoff (2026-11-18): [T054](T054-fix-windows-path-compatibility-after-review.md) creates the
minimal regression examples required for its Windows compatibility fixes. Preserve/extend those examples
when delivering this complete suite and loader; T054 does not complete T022. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux-host execution in criterion 2.

## Acceptance Criteria

1. The examples cover all rule branches in the referenced requirements.
2. C# vector-based tests pass on Windows. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): passing on Linux.

## Checks

- Review each referenced requirement branch against a corresponding input/expected-result case.
- Run `dotnet test FocusManager.Shared.slnf` on Windows, including the file-driven cases. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1). (Linux-host run).
- Inspect format instructions and `AGENTS.md` obligations.

## Open Questions

None

## Result

Delivered the complete cross-platform shared rule test vector suite and C# vector loader under `test-vectors/` and `tests/Shared/FocusManager.Core.Tests/SharedRuleVectorsTests.cs` while preserving all existing vector files (`core-rules-spec.json` — 17 cases, `profile-composition.json` — 17 cases, `windows-path-compat.json` — 20 cases) intact:

- `test-vectors/site-matching.json` (`SITE-002`, 32 cases): apex + subdomains, `*.example.com`, `*` wildcard, case-insensitivity, FQDN trailing dot, scheme/path/port stripping, non-subdomain suffix and prefix-domain rejection, invalid/blank inputs and patterns, and multi-pattern allowlists.
- `test-vectors/site-normalization.json` (`SITE-003`, 25 cases: 19 `normalize` + 6 `deduplicate`): trimming whitespace and `/`, lowercasing, URL/port/path stripping, wildcard preservation, internal whitespace and invalid wildcard/host rejection, and case-insensitive/post-normalization duplicate rejection.
- `test-vectors/app-matching.json` (`APP-002`, `APP-003` removed under I1, 20 cases): Windows case-insensitive + slash/quote/dot-dot normalization, Unix case-sensitive + dot-dot normalization, full-path-only matching, filename-only and different-directory same-filename rejection, and blank-path rejection.
- `test-vectors/folder-matching.json` (`FLD-002`, `FLD-003`, 27 cases): exact matches, trailing separators, `includeSubfolders` (`true`/`false`), sibling-prefix traps, parent denial, root with/without subfolders, dot-dot escape vs in-tree traversal, Windows case-insensitivity/slash normalization, and Unix case-sensitivity + backslash-as-ordinary-character semantics.
- `test-vectors/empty-lists.json` (`PRF-004`, `APP-004`, `SITE-004`, `FLD-004`, 8 cases): empty application, website and folder lists impose no restriction (decision E7; the earlier draft documented the then-current empty-folder denial, which an independent review found contradicts PRF-004 — corrected under [T087](T087-align-empty-folder-evaluation-with-prf-004.md)), plus the separate Windows `C:\` (`includeSubfolders: false`) FLD-004 baseline (decision I2).
- `test-vectors/README.md`: documented all 8 vector suites, JSON schemas, and C#, TypeScript, and Kotlin consumption guidance.
- `tests/Shared/FocusManager.Core.Tests/SharedRuleVectorsTests.cs`: loads and executes all 5 new suites (112 vector cases + 1 suite-integrity check = 113 tests) against `RuleEvaluator` (`PathRules.Windows` and `PathRules.Unix`) and a `SITE-003` reference normalizer/deduplicator cross-checked with `RuleEvaluator`.

Independent review (2026-12-12, Codex worker `ctx_badf5965a58f`, verdict **changes required**) and resolution:
- Empty-folder vectors contradicted PRF-004/E7: fixed by T087 (`RuleEvaluator.EvaluateFolderOpen` now allows when `AllowedFolders` is empty; vectors and tests updated).
- SITE-003 vectors run against a **test-only reference normalizer** in `SharedRuleVectorsTests` that is a cleaned-up copy of the WinUI `SitesWhitelistPage.NormalizeHostPattern`/`NormalizeHost` logic and is not production code shared by any platform: the suite proves the expected-result table and its agreement with `RuleEvaluator`, **not** that the Windows UI, a future Tauri UI or Android input uses the same normalization. The test class documents this. Each platform's input component must run `site-normalization.json` itself (T018 for TypeScript; Android tasks for Kotlin). Known difference to the current WinUI helper: the reference rejects internal whitespace anywhere (including a `://` URL) and empty hosts; the UI helper does not share code with it. Moving the normalizer into shared Core is a possible follow-up, not done here.
- Empty-list/other findings from the reviewer's truncated report that were fixed before this recovery were inspected in the current files; a second independent static re-review (2026-12-12, accept-with-fixes) confirmed the empty-folder fix. **Open limitation:** vector `reject-scheme-without-host` (`https://` rejected) probably encodes behavior the shipped WinUI helper lacks (it trims to `https:` then builds `https://https:`), and the oracle rejects any whitespace while the UI rejects only the space character — SITE-003 is therefore **not verified against the Windows UI**. Follow-up task T109 is proposed to share one normalizer in Core.

Checks:
- `dotnet test FocusManager.Shared.slnf --nologo` and `dotnet test FocusManager.Windows.slnf --nologo` (Windows host, re-run 2026-12-12 during Wave 6 recovery): **verified** — Shared 481 (`Core` 445, `Sqlite` 36), Windows 636 (`Core` 445, `Sqlite` 36, `Agent` 59, `Platform.Windows` 96), 0 failed, 0 skipped, including all `SharedRuleVectorsTests` and `CoreRulesSpecVectorTests`.
- `dotnet test FocusManager.Shared.slnf` on Linux host: **not verified**; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1), not waived. Pure-string `PathRules.Unix` cases ran on Windows and do not prove Linux behavior.
- AC 1 (all rule branches covered): reviewed by the earlier executor and the independent reviewer; residual gaps are limited to the SITE-003 platform-consumer note above.
- `AGENTS.md`: the existing Code Conventions bullet already requires shared examples in `test-vectors/` for rule changes and that every platform implementation run the applicable vector files; verified present.

Accepted on 2026-12-16 under the owner's delegation ([T148](T148-record-second-delegated-acceptance.md)), after the owner's instruction to split the Linux parts into blocked work ([decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)): the Linux part of criterion 2 moved to T155 (blocked, J1); criterion 1 and the Windows part of criterion 2 are verified. The SITE-003 limitation above is closed by [T109](T109-share-site-input-normalizer-in-core.md) (done), which runs the vectors against the shared Core normalizer.
