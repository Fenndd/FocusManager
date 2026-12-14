---
id: T112
title: Implement Android site matching vectors and method selector
milestone: M3
status: planned
depends_on: ["T009", "T044"]
area: ["tasks/T112-implement-android-site-vectors-and-method-selector.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/**", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/sites/**"]
---

# T112 — Implement Android site matching vectors and method selector

## Goal

Implement Kotlin `SITE-002`/`SITE-003`/`SITE-004` host matching and input normalization verified against the shared JSON `test-vectors/`, Room storage for website rules, and the `AND-005` (`E4`) website-filtering method selector UI with active-VPN conflict suggestion.

## Sources

- [Websites](../docs/spec/sites.md) (`SITE-002`, `SITE-003`, `SITE-004`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-005`)
- [Sessions](../docs/spec/study-mode.md) (`SM-005`, `SM-006`)
- [Owner decisions](../docs/spec/decisions.md) (`C4` shared test vectors; `E4` accessibility / local VPN / both; `I3` domain + subdomains; `GEN-002` bilingual UI; `GEN-005` / `L2` offline operation)
- Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) (`T044` trailing-dot FQDN stripping and URL host extraction), [test-vectors/README.md](../test-vectors/README.md), [T009](T009-bootstrap-android-projects.md), [T044](T044-research-android-site-filtering.md)

## Scope

In scope:
1. Gradle unit-test wiring in `src/Android/app/build.gradle.kts` to read `../../test-vectors/` directly without copying JSON suites into `src/Android/`.
2. Kotlin `SiteInputNormalizer` (`SITE-003`: trim whitespace and `/`, lowercase, extract host from URLs/ports/paths, reject internal whitespace and invalid wildcards, detect duplicates) passing every case in `test-vectors/site-normalization.json`.
3. Kotlin `SiteRuleMatcher` (`SITE-002` + `SITE-004`: `example.com` matches `example.com` and `*.example.com`, `*.` compatibility, `*` wildcard, case-insensitive, trailing-dot FQDN stripping from `T044`/`ADR-0012`, ignoring scheme/path/port, and empty-list = no restriction) passing every case in `test-vectors/site-matching.json` and the `"site"` cases in `test-vectors/empty-lists.json`.
4. Room entities, DAOs, and migration (extending `FocusManagerDatabase`) for website rule patterns, website list mode (`allowlist` / `blocklist`), and `AND-005` method selection (`ACCESSIBILITY`, `LOCAL_VPN`, `BOTH`).
5. Jetpack Compose website rule editor and `AND-005` method selector (`values/strings.xml` + `values-ru/strings.xml`, `GEN-002`), including `SM-006` empty-category warnings, active third-party VPN detection (`ConnectivityManager` / `NetworkCapabilities.TRANSPORT_VPN`) suggesting the non-VPN method when another VPN is active (`AND-005`), and live-edit change notifications for `T113`/`T114` (`SM-005`).

Out of scope: `LocalDnsVpnService` packet/TUN engine (`T113`), browser address-bar `AccessibilityService` and `SITE-006` browser blocking (`T114`), first-launch onboarding (`T115`), keyword/section rules (`T069`), multi-profile composition (`T032` consumes `profile-composition.json`). Note: edits to shared `FocusManagerDatabase.kt`, `build.gradle.kts`, and `strings.xml` must run sequentially with `T110`/`T111`/`T113`–`T115`.

## Acceptance Criteria

1. JUnit unit tests in `src/Android/` load `test-vectors/site-matching.json`, `test-vectors/site-normalization.json`, and the website cases in `test-vectors/empty-lists.json` directly from `test-vectors/` (failing if a vector file is missing or has an unknown version) and pass 100% of cases.
2. `SiteInputNormalizer` rejects invalid inputs (including internal whitespace) and duplicate patterns; valid host rules persist in Room across restarts.
3. The Compose website screen shows `SM-006` empty-category status when the website list is empty, and the `AND-005` selector lets the user pick Accessibility, Local VPN, or Both while detecting an active external VPN and highlighting/suggesting the non-VPN method.
4. All UI text is localized in `values/strings.xml` and `values-ru/strings.xml` with zero hardcoded strings (`GEN-002`); `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.
5. Physical-device (`K2`) verification of active-VPN detection against a real VPN connection is recorded or explicitly marked `not verified`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`; verifies Kotlin consumers of `site-matching.json`, `site-normalization.json`, `empty-lists.json`, Room migration, and EN/RU strings).
- Emulator verification: launch website editor, add/reject/deduplicate host patterns, verify empty-list warning (`SM-006`), connect a test VPN and verify `AND-005` suggests the non-VPN mode. Instrumented Gradle UI test commands do not exist yet; record exact `adb` and manual steps.
- Physical-device check (`K2`): verify `TRANSPORT_VPN` detection alongside a real user VPN app.

## Open Questions

1. **Owner gate (`ADR-0012`):** Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner before `T112` moves to `done`.
2. **Owner question (`AND-005` default mode):** Confirm the initial default website-filtering method before user selection (Accessibility, Local VPN, Both, or explicit prompt when the user adds the first website rule; proposed for [android.md](../docs/spec/platforms/android.md#and-005-choosing-the-website-filtering-method)).

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
