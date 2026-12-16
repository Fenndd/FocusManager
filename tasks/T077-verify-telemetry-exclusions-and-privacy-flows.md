---
id: T077
title: Verify telemetry exclusions and privacy flows
milestone: M10
status: planned
depends_on: ["T075", "T076"]
area: ["test-vectors/telemetry-exclusions.json", "tests/Shared/FocusManager.Core.Tests/Telemetry/**", "src/Desktop/src/services/telemetry/**/*.test.ts", "src/Android/app/src/test/**/telemetry/**", "docs/research/privacy-and-telemetry-inventory.md", "tasks/T077-verify-telemetry-exclusions-and-privacy-flows.md"]
---

# T077 — Verify telemetry exclusions and privacy flows

## Goal

Add shared cross-platform telemetry exclusion test vectors and automated tests proving that user list contents and blocked-notification contents never leak into crash or analytics payloads (`TEL-004`, `L4`, `L5`), and produce the verified data-flow handoff feeding `T015`'s privacy policy (`TEL-005`).

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-001`–`TEL-005`)
- [content.md](../docs/spec/content.md) (`CNT-003`)
- [decisions.md](../docs/spec/decisions.md) (`J1`, `L4`, `L5`, `M1`)
- [T039](T039-plan-privacy-and-telemetry.md), [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md), [T075](T075-instrument-desktop-crash-and-usage-telemetry.md), [T076](T076-instrument-android-crash-and-usage-telemetry.md), [T015](T015-create-product-site.md)

## Scope

In scope:
1. Create `test-vectors/telemetry-exclusions.json` containing adversarial/synthetic fixtures (application names/paths/packages, website URLs/domains, keywords, folder paths, Windows/Unix paths, and synthetic blocked-notification titles/bodies) plus expected sanitized/rejected outcomes.
2. Run the shared vectors in automated tests across:
   - Shared C# telemetry sanitizer (`tests/Shared/FocusManager.Core.Tests/Telemetry/**`),
   - Desktop TypeScript telemetry service (`src/Desktop/src/services/telemetry/**/*.test.ts`),
   - Android Kotlin telemetry wrapper (`src/Android/app/src/test/**/telemetry/**`).
3. Add automated regression tests confirming:
   - Unregistered/guest state and withdrawn-consent state emit zero crash reports and zero usage events;
   - Crash reporting and usage analytics remain strictly isolated by their separate consent flags (`L4`);
   - Blocked-notification inbox data (`CNT-003`/`L5`) never enters any telemetry or cloud-upload payload.
4. Reconcile `docs/research/privacy-and-telemetry-inventory.md` against the actual implemented `T075`/`T076` payloads and mark the verified data-flow summary ready for `T015` (and pre-release GDPR/ePrivacy legal review).

Out of scope:
- Publishing the website or privacy policy (`T015`) or signing off on GDPR/ePrivacy legal review (external legal release gate).
- Linux-host test execution (on hold under `J1`; pure Unix-style path fixtures in `test-vectors/telemetry-exclusions.json` may run on Windows as shared-code checks without claiming Linux platform verification).
- Any future data-monetization verification or policy drafting (deferred to a separate owner planning session under `M1`).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Verify the applicable seven-day local, 30-day uploaded event and 90-day aggregate limits against T072, identifying any provider limitations. Protect personal history from diagnostic cleanup.

1. `test-vectors/telemetry-exclusions.json` covers application names/paths/packages, website URLs/domains, keywords, folder paths, and blocked-notification text, and all three test suites (Shared C#, Desktop TypeScript, Android Kotlin) execute against the same vector file and pass.
2. Automated tests verify zero emitted payloads when unregistered, unconsented, or after consent withdrawal, and verify independent crash vs. usage gating on Desktop and Android.
3. `docs/research/privacy-and-telemetry-inventory.md` is updated to match the actual verified code paths, explicitly recording the open GDPR/ePrivacy legal release gate (`TEL-003`), and the `M1` data-monetization deferral boundary, ready for `T015` consumption. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): recording the unverified Linux-host checks.

## Checks

- Run `dotnet test FocusManager.Shared.slnf` (shared C# exclusion vector tests).
- Run `dotnet test FocusManager.Windows.slnf` on Windows.
- Run Desktop TypeScript telemetry exclusion tests (command established by `T017`; not yet available).
- Run Android Kotlin telemetry exclusion tests (Gradle command established by `T009`; not yet available).
- Verify all relative Markdown links in `docs/research/privacy-and-telemetry-inventory.md` and run `git diff --check`.

## Open Questions

- Pre-release GDPR/ePrivacy legal sign-off (`docs/spec/telemetry.md` `TEL-003`) remains an external release gate before `T015` publication.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
