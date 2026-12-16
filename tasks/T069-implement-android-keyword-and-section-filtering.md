---
id: T069
title: Implement Android keyword and app/website section filtering
milestone: M8
status: planned
depends_on: ["T030", "T031", "T021", "T066"]
area: ["tasks/T069-implement-android-keyword-and-section-filtering.md", "src/Android/**"]
---

# T069 — Implement Android keyword and app/website section filtering

## Goal

Implement Android address/search-query keyword matching (passing shared `test-vectors/`), accessibility-based application/website section blocking, and a quick section-rule update mechanism within the Google Play policy-compliant boundaries validated in `T030`.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-001`, `CNT-002`)
- [Owner decision L4](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection) (keyword scope limited to addresses and search queries; general visible-text analysis deferred)
- [Owner decision K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (Google Play policy compliance, per-purpose Accessibility disclosure/consent, emulator verification; physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository))
- [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md) (shared matching rules verified via `test-vectors/`)
- [T030](T030-research-android-advanced-capabilities.md), [T031](T031-plan-android-enforcement.md), [T021](T021-define-profile-data-model.md), [T066](T066-implement-shared-content-rules-and-windows-filtering.md)

## Scope

T121 planning update. Use E5–E7 for first sections, signed offline rule updates and broken-selector handling. Keep L4 and K2.

In scope:
1. Implement Kotlin keyword and website-section matching in `src/Android/` that passes all shared `test-vectors/` created in `T066`, limited strictly to browser address bars and search queries (`L4`).
2. Implement Android accessibility-based application and website section detection (e.g., YouTube Shorts, Instagram Reels, recommendation feeds) using the policy-compliant mechanism and explicit user consent/disclosure flow validated by `T030` (`K2`).
3. Implement a quick section-rule update mechanism (local bundled rule definitions with safe update path) so selector changes after third-party app updates can be updated without breaking offline operation (`L2`).
4. Add Compose UI configuration for profile keywords and section rules in `src/Android/`.

Out of scope:
- General visible on-screen or page-text keyword scanning (explicitly deferred by `L4`).
- Android blocked-app notification hiding and FocusManager blocking notifications (`CNT-003`, `NTF-001`, `NTF-002`, owned by `T070`).
- Desktop/Windows (`T066`) and Linux (`T071`, on `J1` hold) implementations.

## Acceptance Criteria

1. Android unit tests execute and pass every keyword and website-section case in `test-vectors/` with no general visible-text scanning (`L4`).
2. During an active Android session, configured address/search-query keywords and supported app/website sections (such as Shorts/Reels) are blocked while the rest of the application or website remains usable.
3. Accessibility permission disclosure and consent follow `K2` Google Play policy requirements, and section-rule definitions can be updated cleanly without requiring online connectivity to enforce already-stored rules.
4. Emulator checks (`K2`) confirm section blocking, keyword matching, and resistance to common navigation bypasses (e.g., deep links, back-stack reentry), recording exact Android and target-app versions. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- Android Gradle unit and instrumentation test commands are not yet created in this repository (`T009` bootstraps `src/Android/`); once `T009` lands, run the Gradle unit test task covering `test-vectors/` and rule matching.
- Emulator verification (`K2`): test address-bar/search-query keyword blocking, app/website section blocking (e.g., YouTube Shorts), rule-update reload, and offline operation; record Android OS, browser, and target app versions. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

Requires accepted `T030` feasibility/policy evidence (including Google Play Accessibility disclosure gates under `K2`) before implementation begins.

## Result

Not started. Created by T035. No implementation or checks have been completed.
