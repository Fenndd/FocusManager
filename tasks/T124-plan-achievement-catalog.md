---
id: T124
title: Plan achievement rules and progress views
milestone: M9
status: planned
depends_on: ["T036"]
area: ["tasks/T124-plan-achievement-catalog.md", "docs/planning/achievements.md", "docs/spec/stats.md", "tasks/**"]
---

# T124 — Plan achievement rules and progress views

## Goal

Turn G7 into measurable offline achievements for Windows and Android.

## Sources

[Owner decisions P](../docs/spec/decisions.md#p2-statistics-and-commercial-scope), [catalog](../docs/planning/achievements.md) and [STAT-004](../docs/spec/stats.md#stat-004-progress).

## Scope

Select achievable series using existing personal measures. Plan separate evaluation and localized UI tasks. Rest days belong to core statistics from initial delivery. Exclude exam mode.

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Earned achievements do not expire with age, streak breaks or technical cleanup. Include account deletion and offline replay.

1. Map awards to stable IDs, thresholds and sources. Resolve rest days, overlap, recovery, clearing and repeated sync.
2. Define display, progress, accessibility and offline behavior. Assign implementation and example coverage without collecting additional data.

## Checks

Review threshold boundaries, duplicates, replay and privacy against T104 and T037 contracts.

## Open Questions

Which candidate series survive evaluation and what should clearing history do to earned awards?

## Result

Planned only under T123. No implementation authorized.
