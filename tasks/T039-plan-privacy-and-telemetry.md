---
id: T039
title: Plan consent privacy and technical telemetry
milestone: M10
status: done
depends_on: []
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T039 — Plan consent privacy and technical telemetry

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[telemetry.md](../docs/spec/telemetry.md), [sync.md](../docs/spec/sync.md), [content.md](../docs/spec/content.md). Requirement coverage: TEL-001–TEL-005.

## Scope

In scope: Create separate tasks for data inventory/privacy review, registration-time consent and withdrawal,
crash reporting and usage-event instrumentation, and checks preventing list/notification content in telemetry.
L4 defers popular blocked-item collection and does not infer guest consent. Review actual consent/data flows
for release without treating the owner's product instruction as a legal conclusion. Include local blocked-
notification inbox retention/clearing and sensitive content in the inventory. Feed reviewed flows to T015.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M6 to M10 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

## Acceptance Criteria

Owner update (T061, 2026-11-18): [L4](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection)
defers popular blocked-item analytics and requests consent at registration. Distinguish crash and usage
purposes, preserve withdrawal and do not infer consent for guests/account creation. Local functions must
not depend on registration, consent or network. Incorporate the local blocked-notification inbox data flow
from CNT-003 into the privacy/storage review without authorizing content upload. Legal review remains a
release gate; the owner answer is a product instruction, not a legal conclusion.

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

Completed planning decomposition on 2026-12-11 (main-agent integration into `ROADMAP.md`, `docs/engineering/REQUIREMENT_COVERAGE.md`, and `STATUS.md` complete; independent read-only review verified; moved to `review` awaiting owner acceptance).

### Created child tasks (`T072`–`T077`, all `milestone: M10`, `status: planned`)

- [T072](T072-define-telemetry-inventory-and-privacy-boundaries.md) — Define telemetry inventory and privacy boundaries (`depends_on: ["T039", "T037"]`): canonical `contracts/telemetry-events.schema.json`, end-to-end data-flow inventory, `CNT-003`/`L5` local blocked-notification inbox privacy/retention/clearing/sensitive-display review (no cloud upload), and pre-release GDPR/ePrivacy legal-review checklist feeding `T015`.
- [T073](T073-implement-desktop-telemetry-consent-and-withdrawal.md) — Implement Desktop telemetry consent and withdrawal (`depends_on: ["T072", "T017", "T038"]`): distinct crash-reporting and usage-analytics consent flags (`L4`), registration-time opt-in UI (never inferred from account creation or guest use), settings withdrawal, bilingual copy (`A5`), and offline account-free local-operation preservation (`SYNC-001`, `GEN-005`).
- [T074](T074-implement-android-telemetry-consent-and-withdrawal.md) — Implement Android telemetry consent and withdrawal (`depends_on: ["T072", "T009", "T038"]`): Android Room/DataStore independent consent flags, registration-time opt-in UI (`L4`), settings withdrawal, bilingual copy (`A5`), and offline account-free local-blocking preservation.
- [T075](T075-instrument-desktop-crash-and-usage-telemetry.md) — Instrument Desktop crash reporting and technical analytics (`depends_on: ["T072", "T073", "T023"]`): shared OS-independent C# sanitizer/redactor (`TEL-004`), Desktop crash reporting (`TEL-001`) and usage analytics (`TEL-002`) strictly behind `T073` gates, offline resilience.
- [T076](T076-instrument-android-crash-and-usage-telemetry.md) — Instrument Android crash reporting and technical analytics (`depends_on: ["T072", "T074", "T023"]`): manifest-level opt-out defaults, Firebase Crashlytics (`TEL-001`) and Analytics (`TEL-002`) strictly behind `T074` gates, payload sanitization (`TEL-004`), withdrawal cleanup, offline resilience.
- [T077](T077-verify-telemetry-exclusions-and-privacy-flows.md) — Verify telemetry exclusions and privacy flows (`depends_on: ["T075", "T076"]`): shared `test-vectors/telemetry-exclusions.json` across Shared C#, Desktop TS, and Android Kotlin proving zero leakage of app names, URLs, keywords, folder paths, or blocked-notification contents (`TEL-004`, `L4`, `L5`), zero unconsented/guest/withdrawn emissions, and verified data-flow handoff to `T015`.

### Boundaries and open gates preserved

- **M1 (2026-12-11) data-monetization deferral**: Recorded in [telemetry.md](../docs/spec/telemetry.md) and every child task's Out of Scope. FocusManager is completely free (no subscriptions), and any future StayFree-like data-monetization collection/structuring/sales model is explicitly deferred to a separate owner planning session; `TEL-001`–`TEL-005` and `T072`–`T077` stay strictly scoped to approved technical telemetry and privacy.
- **J1 Linux hold**: Linux-agent telemetry hookup and Linux-host validation remain deferred under `J1`; shared C# telemetry abstractions and pure Unix-style path fixtures may be verified on Windows without claiming Linux support.
- **Open specification gates**: Pre-release GDPR/ePrivacy legal review (`docs/spec/telemetry.md` `TEL-003`) and owner confirmation of local blocked-notification inbox retention/clearing/sensitive-content display (`docs/spec/content.md` `CNT-003`) remain open gates rather than being decided unilaterally.

### Changed files

- `docs/spec/telemetry.md` (added M1 deferral boundary note and `T072`–`T077` pointer; approved requirements unchanged)
- `tasks/T072-define-telemetry-inventory-and-privacy-boundaries.md` (created)
- `tasks/T073-implement-desktop-telemetry-consent-and-withdrawal.md` (created)
- `tasks/T074-implement-android-telemetry-consent-and-withdrawal.md` (created)
- `tasks/T075-instrument-desktop-crash-and-usage-telemetry.md` (created)
- `tasks/T076-instrument-android-crash-and-usage-telemetry.md` (created)
- `tasks/T077-verify-telemetry-exclusions-and-privacy-flows.md` (created)
- `tasks/T039-plan-privacy-and-telemetry.md` (updated Result)

### Checks

- Task schema, front-matter fields, `depends_on` acyclicity, `area` precision, and honest `Checks` verified across `T072`–`T077`: **verified**.
- Relative Markdown links verified across `docs/spec/telemetry.md`, `tasks/T039-plan-privacy-and-telemetry.md`, and `tasks/T072`–`T077`: **verified**.
- `git diff --check` on edited/created files: **verified**.
- `ROADMAP.md`, `docs/engineering/REQUIREMENT_COVERAGE.md`, and `STATUS.md` integration: **verified** by main agent (completing `T039` does not implement telemetry or close `M10`).
- Delegated execution: Tier 2 (working default).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
