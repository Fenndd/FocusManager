---
id: T143
title: Adopt profile composition in Android website filtering
milestone: M5
status: partial
depends_on: ["T114", "T142"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/sites/accessibility/**", "src/Android/app/src/test/java/com/focusmanager/android/sites/accessibility/**", "src/Android/app/src/main/java/com/focusmanager/android/MainActivity.kt", "src/Android/app/src/main/res/values/site_runtime_strings.xml", "src/Android/app/src/main/res/values-ru/site_runtime_strings.xml", "tasks/T143-adopt-profile-composition-in-android-website-filtering.md"]
---

# T143 — Adopt profile composition in Android website filtering

## Goal

Make Android browser website filtering and SITE-006 unsupported-browser blocking follow the effective restrictions of all active profiles in both modes.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SITE-001](../docs/spec/sites.md#site-001-blocking-websites), [SITE-005](../docs/spec/sites.md#site-005-supported-browsers), [SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked), [AND-005](../docs/spec/platforms/android.md)
- Owner decisions [OD D3/D4](../docs/spec/decisions.md#od-android), [K2](../docs/spec/decisions.md#k2-android-protection-and-validation)
- [T114](T114-implement-android-browser-accessibility-site-filtering.md), [T142](T142-adopt-profile-composition-in-android-app-enforcement.md), [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

This increment consumes only T114's independently reviewed synthetic classifier/host parser (AC1), T139 policy, and T142's verified readable normal-only active rule interface. T114 remains partial; T142 was accepted with listed native exceptions. There is no assumption of a live browser, production navigation signal, or OS blocking path.

[S66](../docs/spec/decisions.md#s66-transfer-t017-and-t114-native-checks-to-the-owner) lets T143 continue without T114's owner-run API 26/29/36 browser checks. It does not supply the missing production Accessibility and committed-navigation path; any work that consumes it must implement or integrate that path explicitly and keep T143's own evidence separate.

In scope for this increment: a pure composition adapter and unit cases (AC1), with synthetic metadata and lazily supplied text fixtures only. Verified browser identity, address-bar resource, confirmed window, focus, committed navigation and affirmative consent are gates before invoking the text supplier. Require one rule row per trusted active profile, with exact matching IDs; reject inconsistent snapshots before considering browser classification or text access. Return an unavailable result rather than infer allow/deny when observations are missing. SITE-006 results are classifications, not device actions.

The follow-up mounts only a truthful site-filtering-unavailable warning in the existing `RuntimeBanner`, reusing the readable active-rule projection. It adds no event, consent, node or enforcement path and does not change application blocking.

In scope:
1. Replace T114's single website list with the T139 evaluator over active sessions.
2. Block unsupported browsers while any active profile restricts websites, in both modes.
3. Apply D4 limitation handling to composed restrictions unchanged from T114.

Out of scope: application enforcement (T142), onboarding (T115), any VPN path (D3), Linux (J1).

## Acceptance Criteria

1. Unit tests show allowlist intersection, blocklist union and mixed-mode website decisions, and unsupported-browser blocking exactly while some active profile restricts websites.
2. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes.
3. Emulator runs with one supported browser record both modes, or report them as not verified. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.
- Emulator checks under K2. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

None.

## Result

This partial increment implements and verifies AC1's composed classification without native browser access. T143 reuses the T114 verified exact-browser, address-bar resource and lexical host checks and delegates allowlist intersection, blocklist union and mixed-mode precedence to the T139 evaluator. Its input is the T142 readable normal-only active projection. One rule row is required for every distinct active profile ID, even if its website category is empty; a missing, duplicated, stale or mismatched row grants no authority to read or classify. Multiple active causes for a valid profile do not duplicate that profile's rules.

A confirmed unsupported browser is classified without a text read only when effective website restrictions exist. Unconfirmed identities, empty categories, stale rule associations, missing consent, unconfirmed window/resource/focus/commit metadata and unavailable/invalid text never become an inferred allow or deny. The only possible text input is the caller's synthetic supplier, invoked at most once after the evidence checks. No platform event, node or device access, URL retention, browser launch, real enforcement, permissions or app wiring changed in that first increment. The later warning below does not implement D4 strict behavior.

Verified Android source tree `948e5e3750e907b7d84c6510b36a90896640a9e2` with `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'` (AC2). It completed in 2m59s, exit 0. Debug and Release each passed 133/133 in 31 suites with zero errors, failures or skips; each includes all eight new composition/privacy tests. Lint: 0 errors and 6 baseline warnings.

AC3: API 26/36 supported-browser allowlist and blocklist behavior is **not verified** (including its window and committed-vs-editing evidence); API 29 remains open in T114's native matrix. Physical device verification remains T156. No AVD, device, host application or existing browser setting was touched.

**Site-unavailable warning.** The current code displays an EN/RU warning when the
readable active session/rule set contains website restrictions; a malformed or
unreadable set cannot imply active browser protection. It uses no browser API, text,
permission or enforcement. The exact focused offline Debug run passed 22 selected
site tests, including two new active-rule predicate cases, as part of the 42-test
batch in [S68](../docs/spec/decisions.md#s68-verify-android-site-warning-and-battery-guidance). The warning compiled; mounted rendering, native filter, D4 strict
behavior and SITE-006 enforcement were not verified or completed.
