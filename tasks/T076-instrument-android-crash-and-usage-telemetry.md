---
id: T076
title: Instrument Android crash reporting and technical analytics
milestone: M10
status: planned
depends_on: ["T072", "T074", "T023"]
area: ["src/Android/app/src/main/java/**/telemetry/**", "src/Android/app/src/test/**/telemetry/**", "tasks/T076-instrument-android-crash-and-usage-telemetry.md"]
---

# T076 — Instrument Android crash reporting and technical analytics

## Goal

Integrate Android Firebase Crashlytics (`TEL-001`) and Firebase technical usage analytics (`TEL-002`) disabled by default at app initialization and gated strictly by the separate `T074` consent flags, with payload sanitization (`TEL-004`) and offline resilience.

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-001`–`TEL-004`)
- [decisions.md](../docs/spec/decisions.md) (`D4`, `L4`, `M1`)
- [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md)
- [T039](T039-plan-privacy-and-telemetry.md), [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md), [T074](T074-implement-android-telemetry-consent-and-withdrawal.md), [T023](T023-set-up-firebase-project.md)

## Scope

In scope:
1. Disable Firebase Crashlytics and Firebase Analytics automatic collection in `AndroidManifest.xml` (`firebase_crashlytics_collection_enabled = false`, `firebase_analytics_collection_enabled = false`) so zero data is collected before explicit consent (`TEL-003`, `L4`).
2. Implement the Android telemetry wrapper (`src/Android/app/src/main/java/**/telemetry/`) bound to `T074`'s separate consent flows:
   - `TEL-001` crash reporting (stack trace, app/OS version, device model) enabled only when `crashReportingConsent == true`;
   - `TEL-002` technical usage analytics (feature usage, blocking errors, performance, onboarding/permission funnel) enabled only when `usageAnalyticsConsent == true`.
3. Enforce strict payload allowlisting/sanitization matching `contracts/telemetry-events.schema.json` (`T072`) so user application names/package names from rules, website URLs/domains, keywords, and blocked-notification contents (`CNT-003`/`L5`) are never attached to analytics events, crash custom keys, or breadcrumbs (`TEL-004`, `L4`).
4. Ensure consent withdrawal immediately disables the corresponding SDK collection and deletes/flushes unsent local crash reports (`deleteUnsentReports()`) or resets analytics data as supported by the SDK; ensure offline mode never degrades local blocking (`GEN-005`).

Out of scope:
- Desktop telemetry instrumentation (`T075`).
- Collecting popular blocked applications/sites (`L4`) or any future data-monetization collection/structuring/sales (`M1`).
- Cross-platform exclusion test vectors and final `T015` data-flow sign-off (`T077`).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Verify the applicable seven-day local, 30-day uploaded event and 90-day aggregate limits against T072, identifying any provider limitations. Protect personal history from diagnostic cleanup.

1. `AndroidManifest.xml` explicitly disables automatic Crashlytics and Analytics collection at startup; fresh installs and unregistered/guest sessions emit zero crash or analytics events.
2. Enabling only `crashReportingConsent` enables Crashlytics (`TEL-001`) while keeping Analytics collection disabled; enabling only `usageAnalyticsConsent` enables schema-valid `TEL-002` analytics while keeping Crashlytics disabled.
3. Withdrawing either consent immediately disables the corresponding SDK collector and clears unsent local reports/state for the withdrawn purpose.
4. All emitted events and crash metadata conform to `T072`'s schema and reject/strip user app lists, website addresses, keywords, and blocked-notification contents (`TEL-004`).
5. Offline operation causes no crashes, blocking delays, or user-visible telemetry errors.

## Checks

- Run Android JVM unit tests for the telemetry wrapper, consent gating, withdrawal cleanup, and payload sanitizer (exact Gradle test commands do not exist yet; use the Gradle commands established by `T009`).
- Verify `AndroidManifest.xml` opt-out metadata flags via static/unit test or manifest inspection.
- Manual emulator verification with Firebase DebugView / Crashlytics test crash (when `T023` project is available): confirm zero transmission when unconsented, independent toggling per purpose, and immediate stop on withdrawal. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

- Exact Firebase project configuration (`google-services.json` handling without committing secrets) depends on `T023`.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
