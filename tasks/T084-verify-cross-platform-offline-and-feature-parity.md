---
id: T084
title: Verify cross-platform offline operation and feature parity
milestone: M12
status: planned
depends_on: ["T041", "T016", "T018", "T022", "T031", "T032", "T033", "T034", "T035", "T036", "T038", "T078"]
area: ["docs/release/platform-parity-acceptance.md", "tasks/T084-*"]
---

# T084 — Verify cross-platform offline operation and feature parity

## Goal

Verify end-to-end offline operation, ad-free free-product behavior, and cross-platform feature parity across Windows and Android against the shared test vectors and platform requirements, with Linux parity moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, decision J1).

## Sources

[product.md](../docs/spec/product.md) (`GEN-001`–`GEN-006`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-001`–`WIN-007`), [platforms/android.md](../docs/spec/platforms/android.md) (`AND-001`–`AND-007`), [monetization.md](../docs/spec/monetization.md) (`PAY-004`), and [owner decisions](../docs/spec/decisions.md) (`B1`, `B5`, `C4`, `J1`, `K1`, `K2`, `L1`, `L2`, `L5`, `M1`). Upstream feature and vector owners: [T016](T016-run-agent-as-windows-service.md), [T018](T018-migrate-screens-and-remove-winui.md), [T022](T022-add-shared-test-vectors.md), [T031](T031-plan-android-enforcement.md), [T032](T032-plan-profile-runtime-and-editors.md), [T033](T033-plan-triggers-and-timers.md), [T034](T034-plan-protection-levels.md), [T035](T035-plan-content-controls.md), [T036](T036-plan-statistics-and-progress.md), [T038](T038-plan-sync-implementation.md), and [T078](T078-define-os-browser-and-region-support-matrix.md).

## Scope

In scope:
1. Run shared rule test vectors (`T022`, `test-vectors/`) on both Windows (.NET) and Android (Kotlin) and verify identical rule evaluation outcomes (`C4`, `GEN-001`).
2. Execute an offline acceptance matrix (`GEN-005`, `L2`) on Windows and Android with network disabled and no signed-in account:
   - Creating/editing profiles (no seeded profiles per `L1`), starting/ending sessions, allowlist/blocklist app and website blocking, desktop folder blocking (`GEN-001`), schedules/timers, protection levels and visible-wait emergency exit (`L1`), local Blocked notifications tab (`L5`), and local statistics/progress (`STAT-001`–`STAT-005`).
   - Confirm zero live cloud calls are required for blocking, and network outages do not degrade local enforcement.
3. Verify platform-specific core invariants:
   - Windows (`WIN-001`–`WIN-007`): per-user IPC isolation, OS-session enforcement boundary (`K1 Q2/Q3/Q8/Q15`), startup/recovery sweep (`K1 Q5`), SQLite persistence, and tray/close-UI behavior (`K1 Q4/Q7`).
   - Android (`AND-001`–`AND-007`): single-app foreground service, package-name picker, essential/protected system apps (`L6`), permission checks, consented browser address-bar filtering and missing-permission behavior, API 26+ compatibility, and battery-optimization guidance on emulator (`K2`). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).
   - Account sync (`L2`): independent local blocking sessions across devices (confirming `SYNC-004` remote session control is NOT present) while profiles/settings/history synchronize when online.
   - Free, ad-free product (`M1`, `PAY-004`): confirm no advertising, paywalls, or subscription gates appear on any screen.
4. Record complete matrix results, platform caveats, and any discovered gaps (as separate follow-up tasks) in `docs/release/platform-parity-acceptance.md`.

Out of scope: fixing code defects directly in this acceptance task (log separate tasks); Linux platform parity validation (explicitly marked `not verified (deferred under J1 hold)`); iOS (deferred); future data-monetization behavior (deferred by `M1`).

## Acceptance Criteria

1. `docs/release/platform-parity-acceptance.md` maps `GEN-001`–`GEN-006`, `WIN-001`–`WIN-007`, `AND-001`–`AND-007`, and `PAY-004` to concrete Windows and Android test evidence (`verified` / `not verified` / `failed`).
2. Shared `test-vectors/` pass on both Windows and Android test suites with zero unexplained discrepancies.
3. Offline-without-account scenarios pass on Windows and Android (emulator), and no advertising or subscription paywall exists. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): the physical-device run of these Android scenarios.
4. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux parity rows of the report.

## Checks

- Run `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` on Windows.
- Run Android test suite (command established by `T009`/`T022`, e.g., `.\gradlew.bat test` — not yet created).
- Manual Windows and Android (emulator) offline, multi-session, and sync-independence walkthroughs recorded in `docs/release/platform-parity-acceptance.md`.
- Verify relative Markdown links and run `git diff --check`.

## Open Questions

None. (Linux parity moved to [T155](T155-run-deferred-linux-work-after-j1.md), gated on lifting `J1`.)

## Result

Not started. Created by T041; no implementation or checks have been completed.
