---
id: T082
title: Prepare Android signed builds and Google Play closed testing
milestone: M12
status: planned
depends_on: ["T041", "T015", "T031", "T078"]
area: ["src/Android/app/build.gradle*", "packaging/android/**", "docs/release/android-play-release.md", "tasks/T082-*"]
---

# T082 — Prepare Android signed builds and Google Play closed testing

## Goal

Configure reproducible Android release signing, reverify current Google Play policies (including Accessibility declaration, Data Safety, and personal-account closed testing requirements), and prepare the Google Play release checklist for a free, ad-free Android release.

## Sources

[product.md](../docs/spec/product.md) (`GEN-003`, `GEN-004`, `GEN-006`, `GEN-007`), [platforms/android.md](../docs/spec/platforms/android.md) (`AND-001`–`AND-007`), [telemetry.md](../docs/spec/telemetry.md) (`TEL-005`), [monetization.md](../docs/spec/monetization.md) (`PAY-004`), and [owner decisions](../docs/spec/decisions.md) (`A6`, `H1`, `K2`, `M1`). Coordinates with [T015](T015-create-product-site.md), [T031](T031-plan-android-enforcement.md), and [T078](T078-define-os-browser-and-region-support-matrix.md).

## Scope

In scope:
1. Configure Android release build variant (`.aab`), ProGuard/R8 shrinking/mapping retention, and externalized release signing configuration (reading keystore/credentials from environment or untracked local properties — never committed to Git) under `src/Android/app/build.gradle*` and `packaging/android/`.
2. Reverify current official Google Play policies at execution time and record findings in `docs/release/android-play-release.md`:
   - Closed testing requirement for a new personal Google Play developer account (e.g., 12 testers opted in for 14 continuous days, per `H1`/`GEN-006` — verify current official Play Console rules at execution).
   - `AccessibilityService` policy compliance, prominent in-app disclosure, consent flow, and Play Console declaration per `K2` (no prohibited anti-disable/anti-uninstall claims or deceptive accessibility-tool classification).
   - `UsageStatsManager`, `NotificationListenerService`, and background-location/foreground-service policy declarations matching the actually shipped features from `T031`.
   - Data Safety form inputs aligned with `T039` telemetry/sync flows and the published `T015` privacy-policy URL (`TEL-005`).
   - Region availability set to worldwide except China (`GEN-003`, `A6`), and Play listing declared completely free with no ads (`M1`, `PAY-004`; no Google Play Billing integration).
3. Verify the signed release `.aab` builds and installs cleanly on an Android emulator (`K2`), covering `AND-001`–`AND-007` runtime smoke checks. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): installing and smoke-checking the signed release build on at least one physical Android device.

Out of scope: creating a Google Play developer account, paying registration fees, uploading builds, recruiting/messaging testers, or publishing to Play without explicit owner authorization; Google Play Billing / subscription setup (cancelled by `M1`); future data-monetization disclosures (deferred by `M1` to a separate owner planning session).

## Acceptance Criteria

1. Release `.aab` build succeeds with externalized signing configuration and R8/ProGuard enabled; no keystore, password, or credential is tracked in Git.
2. `docs/release/android-play-release.md` documents current execution-time verified Google Play rules (closed testing, Accessibility/foreground-service declarations, Data Safety, regions excluding China, free/ad-free listing) and links to the live `T015` privacy policy URL.
3. Release build smoke verification passes on an Android emulator (including API 26 baseline or closest supported image) (`K2`), confirming single-app foreground service, permissions guidance, and battery-optimization guidance (`AND-001`, `AND-004`, `AND-006`, `AND-007`). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- Android Gradle commands do not exist in the repository yet (created by `T009`); once available, run `./gradlew :app:bundleRelease` (or Windows `.\gradlew.bat :app:bundleRelease`) and unit/instrumented tests, recording exact commands and outcomes.
- Reverify official Google Play Console policy documentation at execution time and record URLs and verification date in `docs/release/android-play-release.md`.
- Manual emulator verification of the release build. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).
- Inspect `git status` and `git diff --check` to confirm zero committed secrets/keystores.

## Open Questions

- `H1`: Explicit owner authorization is required before creating/paying for a Google Play developer account, recruiting closed-test testers, or uploading/publishing builds.
- `K2`: the availability of a physical Android device is confirmed in [T156](T156-validate-on-physical-android-devices.md), not here.

## Result

Not started. Created by T041; no implementation or checks have been completed.
