---
id: T041
title: Plan release packaging and platform acceptance
milestone: M12
status: done
depends_on: []
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T041 — Plan release packaging and platform acceptance

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[product.md](../docs/spec/product.md), [platforms/windows.md](../docs/spec/platforms/windows.md), [platforms/linux.md](../docs/spec/platforms/linux.md), [platforms/android.md](../docs/spec/platforms/android.md), [monetization.md](../docs/spec/monetization.md), [telemetry.md](../docs/spec/telemetry.md). Requirement coverage: GEN-001–GEN-007, WIN-001–WIN-010, LNX-001–LNX-003, AND-001–AND-007, PAY-006, TEL-005.

## Scope

In scope: Create separate tasks for supported-version/browser matrix, Windows service installer/update/uninstall and both distribution channels, owner-approved Linux packages, Android signed testing/release, bilingual accessibility/onboarding acceptance, cross-platform offline/feature parity and operational rollback checks. Resolve Linux distributions/formats and signing/access prerequisites with the owner. Reverify official store/testing requirements at execution; no publication, paid services or account setup in this planning task. Include first-public-release paid-tier/legal gates without registering a business now.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M6 to M12 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

## Acceptance Criteria

1. Every capability in scope is assigned to a one-session implementation or research/decision task, with sources, dependencies, precise areas and observable acceptance checks.
2. Open owner questions stay in the owning specification and gate affected implementation tasks; new tasks follow TASK_FORMAT.md.
3. Roadmap and coverage links include all resulting tasks; completing this planning task does not complete the feature or milestone.

## Checks

- Compare task coverage with each linked specification and prerequisite output.
- Validate task metadata, dependency cycles, readiness and area conflicts.
- Review proposed execution checks against actual project tooling; commands not yet created must be marked unavailable.

## Open Questions

None

## Result

Completed planning decomposition into 8 bounded, one-session child tasks in milestone `M12` (all `status: planned` with disjoint `area`s and acyclic `depends_on`):

- [T078](T078-define-os-browser-and-region-support-matrix.md) — OS, browser, and region support matrix (`GEN-003`, `GEN-004`, `WIN-009`, `AND-006`, `LNX-001` deferred under `J1`, `SITE-005`/`SITE-006`, `A4` brand-name gate).
- [T079](T079-build-windows-service-installer-and-uninstall.md) — Windows website-channel service installer, in-place SQLite-preserving upgrade (`K1 Q11`), and permitted uninstall with retain-settings vs full-removal choice and restriction cleanup (`K1 Q13`, `K1 Q16`, `H2`, `WIN-001`/`WIN-006`/`WIN-007`/`WIN-010`).
- [T080](T080-verify-microsoft-store-windows-packaging.md) — Microsoft Store policy/service compatibility check and `K1 Q14` minimum Windows version verification (`GEN-003`, `GEN-006`, `WIN-001`, `WIN-009`, `WIN-010`, `H2`, `PAY-004`).
- [T081](T081-package-linux-service-and-ui.md) — Linux packaging (`GEN-006`, `LNX-001`–`LNX-003`); conserved in `planned` and explicitly gated on lifting owner decision `J1` (Linux development hold) and confirming `LNX-001` distros/formats via `T043`.
- [T082](T082-prepare-android-signed-builds-and-play-release.md) — Android release signing, Google Play policy & 12-tester/14-day closed-testing preparation, Accessibility/Data Safety alignment with `T015`, and emulator + physical-device smoke verification (`GEN-003`, `GEN-006`, `AND-001`–`AND-007`, `TEL-005`, `PAY-004`, `H1`, `K2`).
- [T083](T083-verify-bilingual-accessibility-and-onboarding.md) — Bilingual RU/EN localization, accessibility, and first-launch onboarding acceptance on Windows and Android (`GEN-002`, `WIN-007`, `AND-004`, `AND-007`, `TEL-003`, `L4`, `L6`, `K1 Q9/Q16(a)`, `K2`; Linux UI deferred under `J1`).
- [T084](T084-verify-cross-platform-offline-and-feature-parity.md) — Cross-platform offline operation, shared `test-vectors/` parity, and feature acceptance across Windows and Android (`GEN-001`–`GEN-006`, `WIN-001`–`WIN-007`, `AND-001`–`AND-007`, `PAY-004`, `L2`; Linux parity deferred under `J1`).
- [T085](T085-verify-operational-rollback-and-release-readiness.md) — Operational rollback, forced-termination/uninstall cleanup (`K1 Q11/Q13/Q16`, `WIN-006`, `WIN-010`), `T015` website/privacy-policy alignment (`GEN-007`, `TEL-003`–`TEL-005`), and `M1` free-release readiness gate.

Key decision alignment:
- **Owner decision `M1` (2026-12-11):** Subscriptions and paid tiers are cancelled (`T024`/`T040` cancelled; `PAY-006` superseded). No subscription/billing release gates or invented data-monetization requirements were added; `T085` verifies a completely free, ad-free (`PAY-004`) first public release and leaves future data-monetization legal/disclosure gates to the deferred owner planning session.
- **Owner decision `J1` (2026-11-18):** Linux packaging (`T081`) and Linux acceptance checks in `T078`/`T083`/`T084`/`T085` remain explicitly deferred/conserved.
- **Website/privacy coordination:** Existing task [T015](T015-create-product-site.md) retains website creation and publication; `T079` supplies installer checksums, `T082` consumes the live privacy-policy URL for Google Play, and `T085` verifies final alignment before any authorized publication.

Changed files: `tasks/T041-plan-release-and-platform-parity.md`, `tasks/T078-define-os-browser-and-region-support-matrix.md`, `tasks/T079-build-windows-service-installer-and-uninstall.md`, `tasks/T080-verify-microsoft-store-windows-packaging.md`, `tasks/T081-package-linux-service-and-ui.md`, `tasks/T082-prepare-android-signed-builds-and-play-release.md`, `tasks/T083-verify-bilingual-accessibility-and-onboarding.md`, `tasks/T084-verify-cross-platform-offline-and-feature-parity.md`, `tasks/T085-verify-operational-rollback-and-release-readiness.md`.

Checks:
- Schema, dependency graph (acyclic, valid non-cancelled IDs), `area` disjointness, and relative Markdown link check across `T041` and `T078`–`T085`: **verified**.
- `git diff --check` on edited/created files: **verified**.
- `ROADMAP.md`, `STATUS.md`, and `docs/engineering/REQUIREMENT_COVERAGE.md` integration: **verified** by main agent and independent read-only review.
- Packaging/store/device build commands: **not verified** (planning task only; future commands explicitly marked unavailable in child tasks).

Delegation: Tier 2 (working default subagent). Main-agent integration complete; status moved to `review` awaiting owner acceptance.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
