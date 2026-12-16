---
id: T143
title: Adopt profile composition in Android website filtering
milestone: M5
status: planned
depends_on: ["T114", "T142"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/sites/**", "src/Android/app/src/main/java/com/focusmanager/android/accessibility/**", "src/Android/app/src/test/java/com/focusmanager/android/sites/**", "tasks/T143-adopt-profile-composition-in-android-website-filtering.md"]
---

# T143 — Adopt profile composition in Android website filtering

## Goal

Make Android browser website filtering and SITE-006 unsupported-browser blocking follow the effective restrictions of all active profiles in both modes.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SITE-001](../docs/spec/sites.md#site-001-blocking-websites), [SITE-005](../docs/spec/sites.md#site-005-supported-browsers), [SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked), [AND-005](../docs/spec/platforms/android.md)
- Owner decisions [OD D3/D4](../docs/spec/decisions.md#od-android), [K2](../docs/spec/decisions.md#k2-android-protection-and-validation)
- [T114](T114-implement-android-browser-accessibility-site-filtering.md), [T142](T142-adopt-profile-composition-in-android-app-enforcement.md), [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Confirm the Accessibility package path against T114's actual layout before this task becomes `ready`.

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

Not started.
