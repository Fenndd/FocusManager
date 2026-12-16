---
id: T074
title: Implement Android telemetry consent and withdrawal
milestone: M10
status: planned
depends_on: ["T072", "T009", "T038"]
area: ["src/Android/app/src/main/java/**/privacy/**", "src/Android/app/src/main/java/**/auth/**", "src/Android/app/src/main/java/**/settings/**", "src/Android/app/src/test/**/privacy/**", "tasks/T074-implement-android-telemetry-consent-and-withdrawal.md"]
---

# T074 — Implement Android telemetry consent and withdrawal

## Goal

Implement separate crash-reporting and usage-analytics consent storage, registration-time opt-in UI, settings withdrawal controls, and offline account-free local-blocking preservation in the Android application.

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-003`)
- [sync.md](../docs/spec/sync.md) (`SYNC-001`, `SYNC-002`)
- [product.md](../docs/spec/product.md) (`GEN-005`)
- [decisions.md](../docs/spec/decisions.md) (`A5`, `L2`, `L4`, `M1`)
- [T039](T039-plan-privacy-and-telemetry.md), [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md), [T038](T038-plan-sync-implementation.md)

## Scope

In scope:
1. Persist two independent local consent flags (`crashReportingConsent` for `TEL-001` and `usageAnalyticsConsent` for `TEL-002`) in local Android storage (Room or Preferences DataStore), both defaulting to `false`, with recorded timestamps and schema version from `T072`.
2. Add registration-time consent controls (`L4`) to the Android Compose registration flow (created under `T038` children) presenting crash reporting and usage analytics as separate, unchecked-by-default options in English and Russian (`A5`), so creating an account never implies consent.
3. Add Settings → Privacy controls allowing registered users to inspect, grant, or withdraw crash-reporting and usage-analytics consent independently at any time (`TEL-003`), immediately updating the observable consent state flow.
4. Guarantee that unregistered/guest users never have inferred consent and retain full offline local blocking without registration, consent, or network access (`SYNC-001`, `GEN-005`, `L4`).

Out of scope:
- Firebase Crashlytics/Analytics SDK integration and event emission (`T076`).
- Desktop consent implementation (`T073`).
- Any future data-monetization consent or disclosure flows (deferred to a separate owner planning session under `M1`).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Use concise first-layer disclosure with accessible full terms. Keep both H8 choices initially off, refusal easy and withdrawal independent of personal sync.

1. On a fresh install or unregistered/guest launch (online or offline), both `crashReportingConsent` and `usageAnalyticsConsent` evaluate to `false`, and local blocking/profile functions operate without registration, consent, or network access.
2. Completing Android account registration without explicitly enabling the consent toggles leaves both flags `false`; enabling only one purpose enables only that purpose.
3. Withdrawing either consent toggle in Settings immediately updates the local store and observable consent gate to `false` and persists across process death and app restart.
4. All registration and settings privacy strings exist in both English and Russian (`A5`) and clearly distinguish crash reporting from usage analytics (`L4`).

## Checks

- Run Android JVM unit tests and Compose UI tests for consent defaults, registration independence, withdrawal persistence, and guest/offline state (exact Gradle commands do not exist yet; use the Gradle test commands established by `T009`).
- Manual emulator verification (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): launch in airplane mode without an account (confirm local blocking works and no consent is inferred), register with neither/one/both toggles checked, withdraw in Settings, force-stop and relaunch to confirm persistence.

## Open Questions

- Legal wording approval for registration-time consent copy remains subject to the pre-release GDPR/ePrivacy review tracked by `T072` and `docs/spec/telemetry.md` (`TEL-003`).
- Exact Android sign-in screen integration point depends on the Android auth child task created by `T038`.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
