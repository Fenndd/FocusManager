---
id: T085
title: Verify operational rollback, cleanup, and free-release readiness
milestone: M12
status: planned
depends_on: ["T041", "T015", "T039", "T079", "T080", "T082", "T083", "T084"]
area: ["docs/release/rollback-and-release-checklist.md", "tasks/T085-*"]
---

# T085 — Verify operational rollback, cleanup, and free-release readiness

## Goal

Verify operational rollback, crash/uninstall cleanup, website and privacy-policy alignment with `T015`, and final free-product release readiness across Windows and Android prior to any owner-authorized public publication.

## Sources

[product.md](../docs/spec/product.md) (`GEN-003`, `GEN-006`, `GEN-007`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-006`, `WIN-010`), [telemetry.md](../docs/spec/telemetry.md) (`TEL-003`, `TEL-004`, `TEL-005`), [monetization.md](../docs/spec/monetization.md) (`PAY-004`), and [owner decisions](../docs/spec/decisions.md) (`A4`, `H1`–`H4`, `J1`, `K1 Q11/Q13/Q16`, `K2`, `L4`, `M1`). Coordinates with [T015](T015-create-product-site.md), [T039](T039-plan-privacy-and-telemetry.md), [T079](T079-build-windows-service-installer-and-uninstall.md), [T080](T080-verify-microsoft-store-windows-packaging.md), [T082](T082-prepare-android-signed-builds-and-play-release.md), [T083](T083-verify-bilingual-accessibility-and-onboarding.md), and [T084](T084-verify-cross-platform-offline-and-feature-parity.md).

## Scope

In scope:
1. Create and execute `docs/release/rollback-and-release-checklist.md` covering operational rollback and recovery drills:
   - Windows failed-upgrade / downgrade rollback verifying user SQLite data remains intact (`WIN-006`, `K1 Q11`) and the service recovers cleanly.
   - Windows crash / forced-termination cleanup verifying the independent cleanup mechanism removes ongoing FocusManager restrictions (`WIN-010`, `K1 Q16(b)`) without touching unrelated sessions.
   - Windows permitted uninstall cleanup in both retain-settings and full-removal paths (`K1 Q13`).
   - Android staged rollout / halt-rollout procedure on Google Play (`H1`) and safe upgrade/downgrade behavior for local Room storage.
2. Verify privacy-policy and website coordination with `T015`:
   - Confirm the `T015` website (EN/RU) download links and SHA-256 checksums match the `T079` Windows installer artifacts, and that Linux downloads are not falsely advertised while `J1` hold is active.
   - Confirm the `T015` public privacy-policy URL (`TEL-005`) matches actual shipped telemetry/sync/Accessibility data flows from `T039` and `T082`, and that `TEL-003` GDPR/ePrivacy legal review is complete.
3. Verify the **M1 free-release gate**:
   - Confirm the first public release ships as a completely free, ad-free (`PAY-004`) product with no subscription/billing/entitlement gates (`PAY-006` superseded by `M1`).
   - Record explicitly that no data-collection/data-sale monetization features are included in this release and that any future data-monetization disclosure/legal gate belongs to the separate deferred owner planning session (`M1`).
4. Confirm all owner release-authorization gates (`A4` brand name, `H1`/`H2` store/signing authorizations, `T015` hosting/contact approval, `J1` Linux hold status) are explicitly listed before any external publication.

Out of scope: executing external publication, store rollout, domain changes, or paid service activation without explicit owner authorization; inventing or implementing data-monetization legal/disclosure requirements (`M1`); Linux rollback drills (deferred under `J1` hold).

## Acceptance Criteria

1. `docs/release/rollback-and-release-checklist.md` records verified results for Windows upgrade rollback, crash/forced-termination cleanup, uninstall cleanup (`K1 Q11/Q13/Q16`), and documented Android Play rollout-halt/recovery procedures.
2. Website/privacy-policy coordination with `T015` is verified: EN/RU download links, checksums, contact details, and privacy policy match shipped Windows/Android behavior (`TEL-003`–`TEL-005`).
3. Free-product release compliance (`M1`, `PAY-004`) is explicitly verified, with zero subscription gates or unapproved data-monetization flows, Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux release/rollback items.
4. Every external publication step remains gated behind explicit owner authorization.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows (and confirm `T079`/`T080`/`T082`/`T083`/`T084` evidence is current).
- Manual Windows rollback, forced-service-termination cleanup, and uninstall-cleanup drills recorded with exact observations in `docs/release/rollback-and-release-checklist.md`.
- Cross-check `T015` website content and privacy-policy URL against `T039`, `T079`, and `T082` outputs.
- Verify relative Markdown links and run `git diff --check`.

## Open Questions

- `TEL-003`: Requires completion of pre-release GDPR/ePrivacy legal review (tracked through `T039`).
- `H1` / `H2` / `H3` / `A4`: Explicit owner authorization is required before publishing the website, submitting to Google Play or Microsoft Store, or finalizing the public brand name.

## Result

Not started. Created by T041; no implementation or checks have been completed.
