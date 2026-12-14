# Shared rule test vectors

JSON examples of rule inputs and expected results that every platform implementation runs through its own
tests (ADR-0005). Because FocusManager has no production code shared across all platforms (C# desktop agent,
TypeScript desktop UI, Kotlin Android app), equivalent rule behavior is verified through these shared files.

> Any change to cross-platform application, website, folder, or profile-composition matching rules must
> update the corresponding vector file(s) in the same change.

## Suite Index

| File | Requirements | Scope | C# Consumer |
| --- | --- | --- | --- |
| `site-matching.json` | `SITE-002` | Host pattern matching (apex, subdomains, `*.`, `*`, case, FQDN trailing dot, URL stripping, boundary rejection, invalid inputs/patterns) | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `site-normalization.json` | `SITE-003` | Site input normalization (trim whitespace/`/`, lowercase, URL/port/path stripping, internal whitespace and invalid wildcard rejection) and duplicate detection | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`, test-only reference oracle; production UI validation is checked by T018 / Android implementation tasks) |
| `app-matching.json` | `APP-002`, `APP-003` (removed) | Full-path-only application matching on Windows (`windows`) and Unix (`unix`), dot-dot normalization, filename-only rejection, blank-path rejection | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `folder-matching.json` | `FLD-002`, `FLD-003`, `FLD-004` | Desktop folder matching on Windows and Unix: exact match, trailing separator, `includeSubfolders`, sibling-prefix traps, roots, dot-dot escape, case and backslash semantics | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `empty-lists.json` | `PRF-004`, `APP-004`, `SITE-004`, `FLD-004` | Empty-list no-restriction semantics for apps, sites and folders, including the nonrestricting implicit Windows root and explicit folder rules (N2) | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `windows-path-compat.json` | `APP-002`, `FLD-002`, `FLD-003` | Windows host-compatibility regressions from T054/T063 (drive-relative, root-relative, UNC, device paths, trailing dots) | `FocusManager.Core.Tests` (`WindowsPathCompatVectorTests`) & `FocusManager.Platform.Windows.Tests` |
| `core-rules-spec.json` | `APP-002`, `APP-003`, `APP-004`, `SITE-002`, `SITE-004`, `PRF-004` | Minimal T012 alignment regression suite (preserved intact) | `FocusManager.Core.Tests` (`CoreRulesSpecVectorTests`) |
| `profile-composition.json` | `PRF-004`, `PRF-005`, `SM-004`, `SM-005`, `PROT-004` | Specification-level simultaneous active-profile composition and live-edit transitions (T028; runtime loader belongs to T032) | Planned (T032) |

---

## Common Format for Matching Suites

Applies to: `site-matching.json`, `app-matching.json`, `folder-matching.json`, `empty-lists.json`, `core-rules-spec.json`, and `windows-path-compat.json`.

Top-level fields: `version` (integer, currently `1`), `suite` (string), `description` (string), `cases` (array).

| Case field | Type | Meaning |
| --- | --- | --- |
| `id` | `string` | Unique case identifier within the file. |
| `requirement` | `string` | Specification requirement exercised (`docs/spec/`). |
| `kind` | `string` | `"site"` (website open), `"app"` (application start), or `"folder"` (folder open). |
| `pathStyle` | `string` (optional) | Required for `"app"` and `"folder"` cases: `"windows"` (`\` and `/` separators, drive/UNC roots, case-insensitive) or `"unix"` (`/` only, `\` is an ordinary character, case-sensitive). Omitted for `"site"` cases. |
| `allowed` | `array` | Allowlist entries: `{ "pattern": "..." }` for `"site"`, `{ "path": "..." }` for `"app"`, `{ "path": "...", "includeSubfolders": true\|false }` for `"folder"`, or `[]` for empty-list cases. |
| `input` | `string` | Candidate URL/host, executable path, or folder path. |
| `expected` | `string` | `"allow"` or `"deny"`. |
| `hostContext` | `object` (optional) | Used only in `windows-path-compat.json` when a stored value is not fully qualified and depends on the Windows host (`currentDrive`, `currentDirectories`). Cases without `hostContext` must yield the same result with pure-string path rules on any host OS. |
| `note` | `string` (optional) | Human-readable explanation. |

---

## Format for `site-normalization.json`

Top-level fields: `version`, `suite`, `description`, `cases`.

Two case kinds:

1. `kind: "normalize"` — validates and normalizes a single raw user input (`SITE-003`):
   - `id`, `requirement`, `kind`, `input`, `expectedValid` (`boolean`), `expectedNormalized` (`string | null`), optional `note`.
2. `kind: "deduplicate"` — normalizes a candidate input and checks whether it is a duplicate of `existing` (already-normalized patterns):
   - `id`, `requirement`, `kind`, `existing` (`string[]`), `candidate` (`string`), `expectedNormalized` (`string | null`), `expectedDuplicate` (`boolean`), `expectedAccepted` (`boolean`), optional `note`.

---

## Format for `profile-composition.json`

Specification-level shared examples for simultaneous active profile rule composition, encoding the
owner-approved rule in [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles)
([L1 owner answers, 2026-11-18](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection)),
empty-category semantics ([PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions)),
session termination ([SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions)),
live profile edits ([SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session)),
and strict-level edit rejection ([PROT-004](../docs/spec/protection.md#prot-004-strict-level)).

Top-level fields: `version`, `suite`, `provenance`, `description`, `cases`.

| Case field | Meaning |
| --- | --- |
| `id` | Unique case name. |
| `requirements` | List of specification requirements exercised (`docs/spec/`). |
| `kind` | `evaluate` (single-category static evaluation), `evaluate-multi-category` (independent per-category evaluation), or `transition` (before/after state transition for ending a session or live-editing an active profile). |
| `category` | Category evaluated (`website` or `app`) for `evaluate` and `transition` cases. |
| `activeProfiles` / `initialActiveProfiles` | Active profile entries (`id`, `mode`: `allowlist` or `blocklist`, optional `protectionLevel`, and `items` or per-category `categories` map). Items are abstract already-matched identifiers; path/domain matching is tested in category-specific suites. |
| `assertions` / `beforeAssertions` / `afterAssertions` | Candidate items (with `category` for `evaluate-multi-category`) and `expected` result (`allow` or `deny`), with optional `note`. |
| `action` | For `transition` cases: `endSession` (`profileId`) or `editProfile` (`profileId`, `newItems`, `expectedAccepted`, optional `note`). |

---

## How Platform Consumers Run These Vectors

### C# (.NET Desktop Agent — `FocusManager.Core` / Windows & Linux)
- `tests/Shared/FocusManager.Core.Tests/FocusManager.Core.Tests.csproj` copies `test-vectors/**/*.json` into the test output directory (`test-vectors/`).
- `SharedRuleVectorsTests` loads `site-matching.json`, `site-normalization.json`, `app-matching.json`, `folder-matching.json`, and `empty-lists.json`, evaluating matching cases through `RuleEvaluator` with `PathRules.Windows` and `PathRules.Unix`. `site-normalization.json` is checked against a test-only reference oracle; it does not test the current Windows UI input component.
- `CoreRulesSpecVectorTests` runs `core-rules-spec.json`; `WindowsPathCompatVectorTests` runs the pure-string cases in `windows-path-compat.json`, and `FocusManager.Platform.Windows.Tests` runs all `windows-path-compat.json` cases including `hostContext`.
- Command: `dotnet test FocusManager.Shared.slnf` (and `dotnet test FocusManager.Windows.slnf` on Windows).

### TypeScript (Tauri 2 Desktop UI — T018)
- Import or read `test-vectors/site-normalization.json` in the frontend unit test runner (e.g. Vitest) to verify UI host-pattern validation, trimming, and duplicate detection (`SITE-003`) before sending rules over IPC.
- If the UI previews rule matching or profile composition, also consume `site-matching.json` and `profile-composition.json`.

### Kotlin (Android App — Android rule/enforcer tasks)
- Load `test-vectors/site-matching.json`, `test-vectors/site-normalization.json`, and the website/app empty-list cases in `test-vectors/empty-lists.json` from JUnit unit tests (Gradle `testDebugUnitTest`).
- Desktop folder suites (`folder-matching.json`, `windows-path-compat.json`) and desktop file-path `app-matching.json` cases are desktop-specific (`FLD-*` is `n/a` on Android; Android apps are matched by package name).
- When multi-profile composition is implemented on Android, consume `profile-composition.json` as well.
