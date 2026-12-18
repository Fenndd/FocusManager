---
id: T114
title: Implement Android browser Accessibility site filtering and SITE-006
milestone: M3
status: partial
depends_on: ["T009", "T044", "T111", "T112"]
area: ["tasks/T114-implement-android-browser-accessibility-site-filtering.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/accessibility/**", "src/Android/app/src/test/java/com/focusmanager/android/sites/accessibility/**"]
---

# T114 — Implement Android browser Accessibility site filtering and SITE-006

## Goal

Implement browser address-bar `AccessibilityService` website filtering (`AND-005` / `D3` / `D4`) starting with verified Chrome `url_bar`, complete address-bar node verification for Samsung Internet, Android Opera, and Firefox, and enforce `SITE-006` blocking of unsupported/unverified browsers within Play-compliant disclosure gates.

## Sources

- [Websites](../docs/spec/sites.md) (`SITE-001`, `SITE-002`, `SITE-004`, `SITE-005`, `SITE-006`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-005`, `AND-006`)
- [Sessions](../docs/spec/study-mode.md) (`SM-004`, `SM-005`)
- [Owner decisions](../docs/spec/decisions.md) (`OD D3/D4`, `E5`, `I4`, `K2` per-feature Accessibility disclosure/consent/Play approval and emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository); `L2` offline operation)
- Accepted [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md), accepted [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md), [T044](T044-research-android-site-filtering.md), [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T112](T112-implement-android-site-vectors-and-method-selector.md)

## Scope

Dependency scheduling (S81): all declared providers are now accepted as implemented. The remaining platform checks are owner QA, not prerequisites for source work. This does not certify native behavior, grant access to data or change the allowed paths, privacy requirements, or outstanding implementation below.


Current slice: AC1 only, pure browser classification and address-bar evaluation against synthetic inputs. It does not consume T111's open API 26/29/36 launcher, permission, blocking or reboot checks. No service, UI, manifest, permission, real browsing data or runtime wiring changes. Re-expand the area under serialized ownership before runtime integration.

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

1. **Browser matrix (`SITE-005` / `SITE-006`):** Samsung Internet, Android Opera / Opera GX, and Firefox node IDs and Incognito behavior were unverified on the `T044` stock emulator image and must be verified before removing any of them from `SITE-006` blocking.
2. **Release gate (`T082`):** Google Play Console Accessibility Permission Declaration approval (with demonstration video) is required before Play Store release.

## Result

AC1-only implementation (2026-12-17, delegated executor, Astra 6.3 High). The internal
`BrowserSitePolicy` evaluates one active list, not the composed session set (T143).
It returns only a decision, not a browsing record. An empty list or no confirmed browser
takes no action. A confirmed non-Chrome browser stays unsupported in either list mode.
Only an exact Chrome package and address-bar resource match with separate consent requests
the lazy text input. A missing or unparseable address is unavailable, not a site decision.
Host extraction isolates the outer web authority before delegating to T112's HostParser
and SiteRuleMatcher; it does not fetch or resolve anything.

- AC1 verified by eight synthetic tests in `BrowserSitePolicyTest`: outer authority and nested
  URLs, trailing FQDN dots, scheme/port/path/query, IPv4, compressed/full/mixed IPv6,
  malformed bracketed literals including wildcard lists, Chrome-only node and consent gates,
  domain boundaries, SITE-004 no-op and SITE-006 classification in both modes. IP matching
  retains T112 textual semantics, not equivalence between alternate IP spellings.
- AC5 verified in this isolated worktree from `src/Android`:
  `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
  succeeded in 3m43s. Debug and Release each passed 94/94 (including all eight new tests),
  no errors, failures or skips. Lint: zero errors and six existing warnings. No combined-build claim.
- AC2/AC3/AC4: not implemented or verified in this slice. No platform event or text access,
  browser discovery, live blocking, UI, consent flow, permissions or app wiring changed.
  The runtime must independently confirm browser and node/window origin and distinguish a
  committed navigation from editing or search text before evaluation. Scoped integration, enforced session transitions,
  D4 handling and EN/RU disclosure require the serialized runtime slice and the API 26/29/36
  matrix above. No new browser has been verified; T044 is historical evidence only.
- Physical evidence stays in T156 and Play approval in T082. No full-task acceptance claimed.

Independent review cleared `491097d` including the lexical IPv6 guard. On 2026-12-17 the integration
agent provisionally accepted the synthetic AC1 and build evidence only, not runtime adoption.

**Synthetic address-read boundary (2026-12-17).** Single and composed evaluation share the same explicit window, address-bar focus and committed-navigation evidence requirement before invoking the lazy address supplier. Each missing fact suppresses the read; valid synthetic input is read once. Browser support, text parser, rules and composition precedence, consent and platform permissions are unchanged. The exact focused offline Debug check passed 29 sites tests, including browser, composed, shared-vector and repository/resource tests, as part of the 58-test batch in [S61](../docs/spec/decisions.md#s61-verify-the-detached-android-range-and-site-guards). No mounted Accessibility path, live browser, visibility, filtering or emulator result is implied.

**Owner acceptance and continuation (2026-12-17).** [S66](../docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner) accepts the
verified synthetic result provisionally and permits dependent implementation without waiting
for the owner's API 26/29/36 manual results in the [owner manual QA checklist](../docs/reviews/owner-manual-qa.md). No such checks ran.
The production Accessibility and committed-navigation bridge, unsupported-browser enforcement
and disclosure/consent flow (AC2–AC4) still need implementation; exact browser support has not
changed. The task stays partial. The owner QA handoff starts when those product paths exist
and does not transfer their implementation, an automated build check or the T082/T156 gates.
