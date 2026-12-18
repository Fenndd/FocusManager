---
id: T112
title: Implement Android site matching vectors and website editor
milestone: M3
status: done
depends_on: ["T009", "T044"]
area: ["tasks/T112-implement-android-site-vectors-and-method-selector.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/**", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/sites/**", "src/Android/app/schemas/**", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/java/com/focusmanager/android/FocusManagerApplication.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/FocusSessionScreen.kt", "src/Android/README.md"]
---

# T112 — Implement Android site matching vectors and website editor

## Goal

Implement Kotlin SITE-002 through SITE-004 matching and normalization with shared vectors, persistence and a localized website editor.

## Sources

- [Websites](../docs/spec/sites.md) (`SITE-002`, `SITE-003`, `SITE-004`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-005`)
- [Sessions](../docs/spec/study-mode.md) (`SM-005`, `SM-006`)
- [OD D3](../docs/spec/decisions.md#od-android) replaces the method selector with one non-VPN path.
- Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) (`T044` trailing-dot FQDN stripping and URL host extraction), [test-vectors/README.md](../test-vectors/README.md), [T009](T009-bootstrap-android-projects.md), [T044](T044-research-android-site-filtering.md)

## Scope

On 2026-12-14 the owner authorized this editor, storage and matching work under D3 before the ADR-0012 revision. T009 and T044 are accepted. No VPN or enforcement. ADR acceptance stays separate.

In scope:
1. Gradle unit-test wiring in `src/Android/app/build.gradle.kts` to read `../../test-vectors/` directly without copying JSON suites into `src/Android/`.
2. Kotlin `SiteInputNormalizer` (`SITE-003`: trim whitespace and `/`, lowercase, extract host from URLs/ports/paths, reject internal whitespace and invalid wildcards, detect duplicates) passing every case in `test-vectors/site-normalization.json`.
3. Kotlin `SiteRuleMatcher` (`SITE-002` + `SITE-004`: `example.com` matches `example.com` and `*.example.com`, `*.` compatibility, `*` wildcard, case-insensitive, trailing-dot FQDN stripping from `T044`/`ADR-0012`, ignoring scheme/path/port, and empty-list = no restriction) passing every case in `test-vectors/site-matching.json` and the `"site"` cases in `test-vectors/empty-lists.json`.
4. Room entities, DAOs and migration for site patterns and allowlist/blocklist mode.
5. Localized Compose rule editor with read-only active profiles, empty-state warning and Accessibility readiness.

Out of scope: browser enforcement (T114), onboarding (T115) and publication.

## Acceptance Criteria

1. JUnit unit tests in `src/Android/` load `test-vectors/site-matching.json`, `test-vectors/site-normalization.json`, and the website cases in `test-vectors/empty-lists.json` directly from `test-vectors/` (failing if a vector file is missing or has an unknown version) and pass 100% of cases.
2. `SiteInputNormalizer` rejects invalid inputs (including internal whitespace) and duplicate patterns; valid host rules persist in Room across restarts.
3. Verify SM-006, read-only active profiles, truthful readiness and absence of VPN controls.
4. All UI text is localized in `values/strings.xml` and `values-ru/strings.xml` with zero hardcoded strings (`GEN-002`); `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`; verifies Kotlin consumers of `site-matching.json`, `site-normalization.json`, `empty-lists.json`, Room migration, and EN/RU strings).
- Verify valid, duplicate and invalid inputs, persistence, localization, empty state and active edit rejection on the emulator.

## Open Questions

1. Former owner gate (`ADR-0012`): moved to [T114](T114-implement-android-browser-accessibility-site-filtering.md) by the owner on 2026-12-16.

## Result

AC1 to AC4 verified on Windows with the Android SDK and a synthetic emulator. Requested Claude Opus 5.5 medium for implementation and Gemini 4 Neon medium for independent review. Runtime settings unverified.

Implemented:
- `sites/HostParser.kt`, `SiteInputNormalizer.kt`, `SiteRuleMatcher.kt`: pure-Kotlin ports of the C# reference semantics (`SiteInputNormalizer`, `RuleEvaluator.EvaluateSiteOpen`), including trailing-dot FQDN stripping in matching, without Android URI APIs.
- `SiteListMode`, `SitePatternEntity` (unique normalized `pattern`), `SiteRuleSettingsEntity` (singleton `mode`, default `allowlist` per PRF-002), `SiteRuleDao`, `SiteRuleRepository`. Every mutation checks the session state inside the same Room transaction and returns `RejectedActive` while the session is active (SM-005/B1 enforcement boundary, independent of the editor).
- `FocusManagerDatabase` version 2, `MIGRATION_1_2`, schema export to `app/schemas/`.
- `ui/sites/SiteRulesScreen.kt` and `SiteRulesViewModel.kt`: list mode, input with invalid/duplicate/read-only feedback, pattern list with removal, SM-006 empty-list warning, read-only notice, truthful readiness card (website blocking not active; Accessibility address-bar protection not yet implemented). No VPN or method selector (D3).
- Minimal navigation: `MainActivity` destination state, **Website rules** button on `FocusSessionScreen`, repository in `FocusManagerApplication`. 21 EN/RU strings. `src/Android/README.md` updated with vector wiring and emulator steps.
- `app/build.gradle.kts`: unit tests receive `focusmanager.testVectorsDir` pointing at `../../test-vectors` (declared as a task input); no vector copies.

Checks:
- Verified: `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon --max-workers=2; Pop-Location` -> BUILD SUCCESSFUL. 14/14 unit tests passed: `SharedSiteVectorsTest` (all cases in `site-matching.json`, `site-normalization.json` and the website cases of `empty-lists.json`, with missing-file, version and suite checks), `SiteRuleRepositoryTest` (6: defaults, normalization/invalid/duplicate, active rejection of add/remove/mode and post-deactivation editing, file-database persistence across reopen, migration 1 -> 2 preserving session state with Room schema validation), `SiteRulesResourcesTest` (EN/RU localization of all editor strings, no VPN service, permission or text), existing tests. Lint reported no new warnings.
- Verified by review: no hardcoded UI strings in the new or changed Compose files.
- The supervisor installed the debug APK on a dedicated API 29 AVD and followed Android README step 5 using adb and UI Automator. Empty-list and inactive filtering messages appeared. A URL normalized to `docs.example.com`, the uppercase duplicate and an internal space were rejected, and the blocklist and entry survived force-stop and relaunch. Active mode disabled editing, mode changes and removal. Ending the session restored editing and removing the entry restored the warning.
- The independent review's locale concern was ruled out. `javap -p -c` showed `Locale.ROOT` in the compiled matcher.

The Android bootstrap has one local website rule set and no seeded profile. Multi-profile integration and browser enforcement remain separate. No physical device or live filtering claim. ADR-0012 revision and owner acceptance remain open before T114 done.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository). The ADR-0012 gate moved to [T114](T114-implement-android-browser-accessibility-site-filtering.md), where website enforcement starts; T112 has no enforcement.

### Literal syntax and stored pattern length (S95)

The editor and browser evidence share the strict structural IPv6 parser. The 255-code-point stored-pattern cap applies to admission; existing valid rules remain matchable and an exact inactive legacy row can be removed within the existing edit guard. The implementer reported five direct pure checks; no raw test result was retained. The authored Room test and native build/editor were not run. See [S95](../docs/spec/decisions.md#s95-use-one-android-literal-parser-and-bound-new-site-rule-patterns).
