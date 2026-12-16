---
id: T114
title: Implement Android browser Accessibility site filtering and SITE-006
milestone: M3
status: planned
depends_on: ["T009", "T044", "T111", "T112"]
area: ["tasks/T114-implement-android-browser-accessibility-site-filtering.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/accessibility/**", "src/Android/app/src/main/java/com/focusmanager/android/enforcement/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/**", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/src/main/res/xml/**", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/sites/accessibility/**"]
---

# T114 — Implement Android browser Accessibility site filtering and SITE-006

## Goal

Implement browser address-bar `AccessibilityService` website filtering (`AND-005` / `E4`) starting with verified Chrome `url_bar`, complete address-bar node verification for Samsung Internet, Android Opera, and Firefox, and enforce `SITE-006` blocking of unsupported/unverified browsers within Play-compliant disclosure gates.

## Sources

- [Websites](../docs/spec/sites.md) (`SITE-001`, `SITE-002`, `SITE-004`, `SITE-005`, `SITE-006`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-005`, `AND-006`)
- [Sessions](../docs/spec/study-mode.md) (`SM-004`, `SM-005`)
- [Owner decisions](../docs/spec/decisions.md) (`E4`, `E5`, `I4`, `K2` per-feature Accessibility disclosure/consent/Play approval and emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository); `L2` offline operation)
- Proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md), proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md), [T044](T044-research-android-site-filtering.md), [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T112](T112-implement-android-site-vectors-and-method-selector.md)

## Scope

In scope:
1. Production browser address-bar `AccessibilityService` (`TYPE_WINDOW_STATE_CHANGED` + `TYPE_WINDOW_CONTENT_CHANGED`, `canRetrieveWindowContent="true"`, `isAccessibilityTool` omitted / `false` per `ADR-0012` and `K2`), sharing a single user-facing AccessibilityService component with `T111` so the user enables one FocusManager Accessibility entry.
2. Verified Chrome (`com.android.chrome:id/url_bar`) extraction and evaluation through `T112`'s `SiteRuleMatcher` (handling Incognito tabs, scheme/port/path/query, and trailing-dot FQDN stripping), launching `T111` `BlockingActivity` (with optional `GLOBAL_ACTION_BACK`/`HOME` per `ADR-0012`) and calling the blocked-attempt hook (`T107` integration point).
3. Address-bar node verification matrix for the remaining `SITE-005` Android browsers absent on the `T044` stock image: Samsung Internet (`com.sec.android.app.sbrowser`), Android Opera / Opera GX (`com.opera.browser`, `com.opera.gx`), and Firefox (`org.mozilla.firefox`), recording exact tested browser versions, resource IDs, Incognito accessibility behavior, scroll-collapse behavior, and DoH defaults. Add a browser package to the Accessibility allowlist **only** after its node ID is verified; any unverified browser remains classified as unsupported.
4. `SITE-006` unsupported-browser blocking: during an active session with non-empty website restrictions (`SITE-004`), automatically block installed browsers outside the verified supported list as applications via `T111` (in both allowlist and blocklist modes, `E5`, `SITE-006`), while respecting `SM-004` cleanup and `SM-005` active edit rejection.
5. Prominent in-app Accessibility disclosure and explicit consent dialog (`EN`/`RU`, `GEN-002`) before opening system Accessibility settings, truthful UI notes for scroll-hidden toolbars and Custom Tabs/WebViews (`ADR-0012`), and graceful degradation when disabled, `am force-stop`ped, or blocked by Android 17 Advanced Protection Mode (`ADR-0010`).

Out of scope: keyword/section filtering (`T069`), first-launch onboarding consolidation (`T115`), desktop Opera registry policy (`T086` / `ADR-0011`), Play Console submission (`T082`). Note: edits to shared `AndroidManifest.xml`, `strings.xml`, and `T111` AccessibilityService/enforcer files must run sequentially with `T111`/`T115`. Size guard: if installing/verifying Samsung Internet, Opera, and Firefox exceeds one session, complete Chrome + `SITE-006` enforcement (keeping unverified browsers blocked under `SITE-006`) and report the remaining browser verification split to the orchestrator for new task IDs.

## Acceptance Criteria

1. Unit tests verify address-bar text extraction (trailing dots, ports, paths, queries, missing schemes, IP literals), Chrome `url_bar` matching via `T112` `SiteRuleMatcher`, `SITE-004` empty-list no-op, and `SITE-006` classification of unsupported/unverified browsers.
2. On API 26, API 29, and API 36 emulators, Chrome `com.android.chrome` blocks forbidden sites in both normal and Incognito tabs when Accessibility is enabled, triggers `BlockingActivity`, and leaves allowed sites open; verified browsers among Samsung Internet, Opera, and Firefox pass the same check with exact versions/node IDs recorded.
3. During a site-restricted session (`SITE-004` non-empty), any unverified or unsupported browser installed on the device is blocked as an application (`SITE-006`) in both allowlist and blocklist modes, and unblocked when the session ends (`SM-004`).
4. Prominent in-app Accessibility disclosure/consent precedes enabling Accessibility; disabling Accessibility or running without it reports unavailable with guidance and requires working protection or SITE-006 blocking in strict mode (`ADR-0010`, `ADR-0012`); all UI text is in `values` and `values-ru` (`GEN-002`).
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device (`K2`) verification, including real OEM Accessibility behavior and browser variants.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`).
- Emulator verification on API 26, API 29, and API 36 for Chrome (normal + Incognito + trailing dot + IP literal), available Samsung Internet / Opera / Firefox APKs, and `SITE-006` blocking of an installed unsupported browser. Instrumented Gradle test commands do not exist yet; record exact `adb` commands and browser `versionName`/`versionCode`.
- Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): Accessibility disclosure flow, Chrome + OEM browsers, and survival/degradation on a real device (`K2`).

## Open Questions

Update 2026-12-16: ADR-0010 and ADR-0012 are accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)); physical devices are checked in T156 (Q5).

- Owner gate moved here from T112 on 2026-12-16 ([Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)): revised [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner before T114 moves to `done`.
1. **Owner gate (`ADR-0012`):** Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner before `T114` moves to `done` (physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md)).
2. **Browser matrix (`SITE-005` / `SITE-006`):** Samsung Internet, Android Opera / Opera GX, and Firefox node IDs and Incognito behavior were unverified on the `T044` stock emulator image and must be verified before removing any of them from `SITE-006` blocking.
3. **Release gate (`T082`):** Google Play Console Accessibility Permission Declaration approval (with demonstration video) is required before Play Store release.

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
