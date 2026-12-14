---
id: T072
title: Define telemetry inventory and privacy boundaries
milestone: M10
status: planned
depends_on: ["T039", "T037"]
area: ["docs/research/privacy-and-telemetry-inventory.md", "contracts/telemetry-events.schema.json", "tasks/T072-define-telemetry-inventory-and-privacy-boundaries.md"]
---

# T072 — Define telemetry inventory and privacy boundaries

## Goal

Produce the canonical technical-telemetry event/crash schema, data-flow inventory, GDPR/ePrivacy legal-review checklist, and local blocked-notification inbox privacy review (`CNT-003`/`L5`) that gate telemetry instrumentation and feed `T015`'s privacy policy.

## Sources

- [telemetry.md](../docs/spec/telemetry.md) (`TEL-001`–`TEL-005`)
- [content.md](../docs/spec/content.md) (`CNT-003`)
- [sync.md](../docs/spec/sync.md) (`SYNC-001`–`SYNC-003`, `SYNC-005`, `SYNC-006`)
- [decisions.md](../docs/spec/decisions.md) (`D4`, `J1`, `L2`, `L4`, `L5`, `M1`)
- [T039](T039-plan-privacy-and-telemetry.md), [T037](T037-resolve-account-and-sync-contract.md), [T015](T015-create-product-site.md)

## Scope

In scope:
1. Define a versioned JSON Schema (`contracts/telemetry-events.schema.json`) enumerating every permitted crash-report field (`TEL-001`: stack trace, app/OS version, device model) and technical usage-analytics event/field (`TEL-002`: feature usage, blocking errors, performance, initial setup/permission funnel) with explicit forbidden-field rules (`TEL-004`: no app names, website addresses/domains, keywords, folder paths, or notification contents; `L4`: no popular blocked-item statistics).
2. Write the end-to-end data-flow inventory (`docs/research/privacy-and-telemetry-inventory.md`) covering:
   - Local-only data (SQLite/Room profiles, rules, local stats, and `CNT-003`/`L5` local blocked-notification inbox — explicitly never uploaded to cloud or telemetry);
   - Optional account/sync data flows from `T037` (Google/email auth, profile/settings/stats sync);
   - Optional technical telemetry flows (`TEL-001` crash reporting and `TEL-002` usage analytics as distinct purposes per `L4`, with zero transmission for unregistered/guest or non-consenting users).
3. Define the concrete privacy, retention-limit, user-clearing, and sensitive-content display proposal for the local blocked-notification inbox (`CNT-003`/`L5`) so the owner can resolve the open question in `docs/spec/content.md` before inbox storage implementation (`T035` children).
4. Compile the pre-release GDPR/ePrivacy legal-review checklist (`TEL-003` open question: lawful basis per purpose, registration-time consent wording, withdrawal mechanics, data retention, third-party processors such as Firebase) without treating owner product instructions as a legal conclusion, and structure the inventory so `T015` can derive the bilingual privacy policy (`TEL-005`).

Out of scope:
- Designing, planning, or authorizing any future data-monetization (StayFree-like data collection, structuring, profiling, or data sales), which is explicitly deferred to a separate owner planning session under `M1` (2026-12-11).
- Production code, Firebase console configuration (`T023`), privacy-policy publication (`T015`), or Linux-specific telemetry research/validation (on hold under `J1`).
- Unilaterally resolving open owner or legal questions without owner confirmation.

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Record seven days for local diagnostics, 30 days for uploaded raw events and 90 days for technical rollups. Keep these timers separate from personal history and the F3 inbox.

1. `contracts/telemetry-events.schema.json` defines every allowed crash-report and technical usage-analytics event/property, enforces strict `additionalProperties: false` (or equivalent allowlist validation), and explicitly forbids user application names, website URLs/domains, keywords, folder paths, popular blocked-item aggregates, and notification contents (`TEL-001`, `TEL-002`, `TEL-004`, `L4`).
2. `docs/research/privacy-and-telemetry-inventory.md` documents every local, sync (`T037`), and telemetry data flow, separates crash reporting from usage analytics (`L4`), confirms unregistered/offline operation emits zero telemetry (`SYNC-001`, `GEN-005`), and maps each flow to `T015` privacy-policy sections (`TEL-005`).
3. The local blocked-notification inbox (`CNT-003`/`L5`) section specifies concrete options/proposals for retention period, manual/automatic clearing, and sensitive-content display/masking with zero cloud upload, and flags the remaining owner confirmation needed in `docs/spec/content.md`.
4. A pre-release GDPR/ePrivacy legal-review checklist is recorded as an explicit release gate (not marked legally cleared by engineering) and notes the `M1` boundary (deferred data-monetization is excluded) and `J1` boundary (Linux deferred).

## Checks

- Validate `contracts/telemetry-events.schema.json` is valid JSON Schema (e.g. via Node JSON parse / schema validator; no telemetry codegen command exists yet).
- Inspect `docs/research/privacy-and-telemetry-inventory.md` against `docs/spec/telemetry.md`, `docs/spec/content.md` (`CNT-003`), `docs/spec/sync.md`, and `T037` output to verify zero missing flows and zero `TEL-004`/`L4`/`M1` violations.
- Verify all relative Markdown links and run `git diff --check`.

## Open Questions

- Pre-release GDPR/ePrivacy legal review (`docs/spec/telemetry.md` `TEL-003`) remains an external legal release gate; this task prepares the review package rather than supplying legal sign-off.
- Owner confirmation of local blocked-notification inbox retention, clearing, and sensitive-content display behavior (`docs/spec/content.md` `CNT-003`) is required before `CNT-003` storage implementation.

## Result

Not started. Created by T039 on 2026-12-11. No implementation or checks have been completed.
