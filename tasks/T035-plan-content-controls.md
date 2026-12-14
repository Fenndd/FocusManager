---
id: T035
title: Plan content filtering and notification controls
milestone: M8
status: done
depends_on: []
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T035 — Plan content filtering and notification controls

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[content.md](../docs/spec/content.md), [notifications.md](../docs/spec/notifications.md). Requirement coverage: CNT-001–CNT-003, NTF-001–NTF-002.

## Scope

In scope: Create separate desktop feasibility tasks for address/search-query keyword matching, section
filtering and notification suppression, then per-platform implementation tasks after evidence (Android
uses T030). L4 defers general visible-text scanning; L5 requires a Blocked notifications tab usable during
active sessions. Preserve the distinction between suppressed app notifications (CNT) and FocusManager
notifications (NTF). Include local/offline inbox data, permissions, retention/clearing, reliability,
quick section-rule updates and bypass checks without claiming unavailable platform capabilities.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M5 to M8 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

## Acceptance Criteria

Owner update (T061, 2026-11-18): [L4/L5](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection)
limits keyword work to addresses/search queries and defers general visible-text analysis. CNT-003 now
requires a dedicated Blocked notifications tab usable during active sessions, with local/offline data.
Create bounded capability, notification capture/storage and UI tasks; establish retention/clear/sensitive
display behavior and test that opening entries does not bypass active app/site rules. Do not implement
notification-content cloud upload, resume Linux work, or substitute a post-session summary for this tab.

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

Planning decomposition completed (main-agent integration into `ROADMAP.md`, `docs/engineering/REQUIREMENT_COVERAGE.md`, and `STATUS.md` complete; independent read-only review verified; moved to `review` awaiting owner acceptance).

Created eight bounded `planned` child tasks under M8 covering `CNT-001`–`CNT-003` and `NTF-001`–`NTF-002`:
- [T116](T116-research-windows-keyword-and-section-filtering.md) — Windows feasibility research for address/search-query keywords (`CNT-001`, `L4`) and URL-based website sections (`CNT-002`).
- [T117](T117-research-windows-blocked-notification-suppression.md) — Windows feasibility research for selective blocked-app notification hiding and local offline capture (`CNT-003`, `L5`).
- [T066](T066-implement-shared-content-rules-and-windows-filtering.md) — Shared keyword/section matching rules + `test-vectors/` (`ADR-0005`) and Windows enforcement/UI (`CNT-001`, `CNT-002`).
- [T067](T067-implement-windows-blocked-notifications-inbox.md) — Windows selective notification hiding, local offline SQLite inbox, and active-session Desktop **Blocked notifications** tab (`CNT-003`, `L5`; gated by the `docs/spec/content.md` retention/clearing/sensitive-content owner question).
- [T068](T068-implement-windows-closed-ui-blocking-notifications.md) — Windows user-session delivery of FocusManager blocking notifications when the main UI is closed (`NTF-001`, `NTF-002`, `K1 Q6`), building on `T014`/`T049`/`T058`. Note: `T014` still contains a pre-`K1` Open Question for ADR-0009 Q6 and was outside this task's edit boundary.
- [T069](T069-implement-android-keyword-and-section-filtering.md) — Android address/search-query keyword matching (passing shared `test-vectors/`), accessibility-based app/website section blocking, and quick section-rule updates (`CNT-001`, `CNT-002`, `L4`, `K2`).
- [T070](T070-implement-android-notifications-and-blocked-inbox.md) — Android `CNT-003` selective notification hiding + local Room inbox + active-session Compose **Blocked notifications** tab (`L5`; gated by `docs/spec/content.md` owner question) and distinct Android `NTF-001`/`NTF-002` blocking notifications (`K2`).
- [T071](T071-implement-linux-content-and-notification-controls.md) — Linux `CNT-001`–`CNT-003` and `NTF-001`–`NTF-002`, conserved in `planned` under [J1](../docs/spec/decisions.md#j1-linux-development-hold) hold.

Updated planning pointers in [content.md](../docs/spec/content.md) and [notifications.md](../docs/spec/notifications.md) without altering approved product requirements or resolving open owner questions.

Checks:
- Schema, dependency graph (acyclic, valid IDs), `area` precision, and honest Checks across `T066`–`T071`, `T116`–`T117`: verified.
- Relative Markdown links across `T035`, `T066`–`T071`, `T116`–`T117`, `docs/spec/content.md`, and `docs/spec/notifications.md`: verified.
- `git diff --check`: verified.
- Delegation: Tier 2 (working default).
- Acceptance: pending user review; completing `T035` does not implement any `CNT` or `NTF` capability or close M8.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
