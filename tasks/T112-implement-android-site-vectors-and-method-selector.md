---
id: T112
title: Implement Android site matching vectors and website editor
milestone: M3
status: planned
depends_on: ["T009", "T044"]
area: ["tasks/T112-implement-android-site-vectors-and-method-selector.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/**", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/sites/**"]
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

1. **Owner gate (`ADR-0012`):** Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner before `T112` moves to `done`.

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
