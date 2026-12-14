---
id: T073
title: Implement Desktop telemetry consent and withdrawal
milestone: M10
status: planned
depends_on: ["T072", "T017", "T038"]
area: ["src/Desktop/src/features/privacy/**", "src/Desktop/src/features/auth/**", "src/Desktop/src/features/settings/**", "contracts/ui-agent-ipc.schema.json", "tasks/T073-implement-desktop-telemetry-consent-and-withdrawal.md"]
---

# T073 — Implement Desktop telemetry consent and withdrawal

## Goal

Implement separate crash-reporting and usage-analytics consent state, registration-time opt-in prompts, settings withdrawal controls, and offline account-free local-operation preservation in the Tauri Desktop UI and UI-agent contract.

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-003`)
- [sync.md](../docs/spec/sync.md) (`SYNC-001`, `SYNC-002`)
- [product.md](../docs/spec/product.md) (`GEN-005`)
- [decisions.md](../docs/spec/decisions.md) (`A5`, `J1`, `L2`, `L4`, `M1`)
- [T039](T039-plan-privacy-and-telemetry.md), [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md), [T038](T038-plan-sync-implementation.md)

## Scope

In scope:
1. Model and persist two independent local consent flags — `crashReportingConsent` (`TEL-001`) and `usageAnalyticsConsent` (`TEL-002`) — both defaulting to `false` (off), with timestamps/schema version from `T072`.
2. Add registration-time consent UI (`L4`) in the Desktop account-registration flow (created under `T038` children) presenting crash reporting and usage analytics as distinct, unchecked-by-default choices in English and Russian (`A5`), so creating an account never implies consent to either purpose.
3. Add Settings → Privacy controls allowing registered users to inspect, grant, or withdraw crash-reporting and usage-analytics consent independently at any time (`TEL-003`), immediately updating the runtime consent gate.
4. Guarantee that unregistered/guest users never have inferred consent, are not prompted to register before using local blocking, and retain full offline local functionality (`SYNC-001`, `GEN-005`, `L4`).
5. Extend `contracts/ui-agent-ipc.schema.json` (and regenerate typed contracts) if the local agent requires read-only consent state for agent-side crash/error gating.

Out of scope:
- Firebase Crashlytics/Analytics SDK integration and event emission (`T075`).
- Android consent implementation (`T074`).
- Linux-host verification or Linux-agent consent propagation (on hold under `J1`; Desktop UI/shared contract work is verified on Windows).
- Any future data-monetization consent or disclosure flows (deferred to a separate owner planning session under `M1`).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Use concise first-layer disclosure with accessible full terms. Keep both H8 choices initially off, refusal easy and withdrawal independent of personal sync.

1. On a fresh install or unregistered/guest launch (online or offline), both `crashReportingConsent` and `usageAnalyticsConsent` evaluate to `false`, and all local blocking/profile functions operate without registration, consent, or network access.
2. Completing account registration without explicitly checking the consent toggles leaves both consent flags `false`; checking only one purpose enables only that purpose.
3. Withdrawing either consent toggle in Settings immediately persists `false` locally, notifies the runtime consent gate (and local agent via IPC if applicable), and survives application restart.
4. All registration and settings privacy labels/descriptions exist in both English and Russian (`A5`) and clearly distinguish crash reporting from usage analytics (`L4`).

## Checks

- Run Desktop UI unit/component tests for consent state defaults, registration opt-in independence, withdrawal persistence, and guest/offline state (exact `src/Desktop` test command does not exist yet; use the test command established by `T017`).
- If `contracts/ui-agent-ipc.schema.json` is modified, run `node contracts/generate.mjs --check`, `dotnet test FocusManager.Shared.slnf`, and `dotnet test FocusManager.Windows.slnf` on Windows.
- Manual Windows verification: launch offline without an account (confirm blocking works and no consent is inferred), register with neither/one/both toggles checked, withdraw in Settings, and restart to confirm persisted state.
- Linux-host verification is deferred under `J1` and must be recorded as `not verified` if Linux remains on hold.

## Open Questions

- Legal wording approval for registration-time consent copy remains subject to the pre-release GDPR/ePrivacy review tracked by `T072` and `docs/spec/telemetry.md` (`TEL-003`).
- Exact Desktop sign-in screen integration point depends on the Desktop auth child task created by `T038`.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
