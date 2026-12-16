---
id: T075
title: Instrument Desktop crash reporting and technical analytics
milestone: M10
status: planned
depends_on: ["T072", "T073", "T023"]
area: ["src/Desktop/src/services/telemetry/**", "src/Shared/FocusManager.Core/Telemetry/**", "src/Windows/FocusManager.Agent/Telemetry/**", "tests/Shared/FocusManager.Core.Tests/Telemetry/**", "tasks/T075-instrument-desktop-crash-and-usage-telemetry.md"]
---

# T075 — Instrument Desktop crash reporting and technical analytics

## Goal

Integrate Desktop crash reporting (`TEL-001`) and technical usage analytics (`TEL-002`) strictly behind the separate `T073` consent gates with shared payload sanitization (`TEL-004`), zero transmission for unregistered/non-consenting users, and offline resilience.

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-001`–`TEL-004`)
- [decisions.md](../docs/spec/decisions.md) (`D4`, `J1`, `L4`, `M1`)
- [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md)
- [T039](T039-plan-privacy-and-telemetry.md), [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md), [T073](T073-implement-desktop-telemetry-consent-and-withdrawal.md), [T023](T023-set-up-firebase-project.md)

## Scope

In scope:
1. Implement a shared, OS-independent C# telemetry sanitizer/redactor and event-model abstraction in `src/Shared/FocusManager.Core/Telemetry/` (no OS APIs, following `docs/architecture/README.md`) that strips or rejects user application names, website URLs/domains, keywords, folder paths, and notification contents (`TEL-004`, `L4`, `L5`).
2. Implement Desktop telemetry service in `src/Desktop/src/services/telemetry/` (and Windows agent crash/error reporting bridge in `src/Windows/FocusManager.Agent/Telemetry/` via the UI/Firebase boundary per ADR-0007) adhering to `contracts/telemetry-events.schema.json` from `T072`:
   - `TEL-001` crash/error reports (stack trace, app version, OS version, device model), gated exclusively by `crashReportingConsent`;
   - `TEL-002` technical usage analytics (feature usage, blocking errors, performance metrics, initial setup/permission funnel), gated exclusively by `usageAnalyticsConsent`.
3. Ensure SDK initialization never sends data before consent is checked; withdrawing consent immediately halts collection/transmission and clears unsent local telemetry queues for the withdrawn purpose.
4. Ensure telemetry failures or offline state never block, delay, or degrade local FocusManager blocking or UI operations (`GEN-005`).

Out of scope:
- Android telemetry instrumentation (`T076`).
- Linux-agent crash/analytics hookup and Linux-host verification (on hold under `J1`; keep `src/Shared/FocusManager.Core/Telemetry/` OS-independent for future Linux reuse).
- Collecting popular blocked applications/sites (`L4`) or any future data-monetization collection/structuring/sales (`M1`).
- Cross-platform exclusion test vectors and final `T015` data-flow sign-off (`T077`).

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Verify the applicable seven-day local, 30-day uploaded event and 90-day aggregate limits against T072, identifying any provider limitations. Protect personal history from diagnostic cleanup.

1. With both consent flags `false` (including unregistered/guest use), no crash-report or usage-analytics network requests are issued and no telemetry SDK auto-collection runs.
2. With only `crashReportingConsent = true`, simulated crashes emit only schema-valid `TEL-001` payloads (stack trace, app/OS version, device model) and zero `TEL-002` usage events; with only `usageAnalyticsConsent = true`, only schema-valid `TEL-002` events are emitted and zero crash reports are sent.
3. Withdrawing either consent immediately stops subsequent emissions for that purpose and discards any queued unsent events for that purpose.
4. All emitted crash and usage payloads pass `T072` schema validation and strip/reject user app names, website addresses, keywords, folder paths, and notification contents (`TEL-004`).
5. Offline execution and unreachable telemetry endpoints produce no UI errors or blocking degradation.

## Checks

- Run `dotnet test FocusManager.Shared.slnf` (shared C# sanitizer/redactor and event-abstraction tests).
- Run `dotnet test FocusManager.Windows.slnf` on Windows (Windows agent telemetry bridge tests).
- Run Desktop UI telemetry unit/mock-transport tests (exact `src/Desktop` test command does not exist yet; use the test command established by `T017`).
- Manual Windows check with network inspection/Firebase DebugView (when `T023` project is available): verify zero traffic when unconsented, purpose separation when individually enabled, and immediate halt on withdrawal.
- Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux-agent hookup and Linux-host validation.

## Open Questions

- Exact Firebase project configuration and DebugView access depend on `T023`.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
