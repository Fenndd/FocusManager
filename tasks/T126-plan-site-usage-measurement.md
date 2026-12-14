---
id: T126
title: Assess active website time measurement
milestone: M9
status: planned
depends_on: ["T036"]
area: ["tasks/T126-plan-site-usage-measurement.md", "docs/spec/stats.md", "docs/research/site-usage-measurement.md", "tasks/**"]
---

# T126 — Assess active website time measurement

## Goal

Determine when personal site time and limits can be measured reliably.

## Sources

[STAT-001](../docs/spec/stats.md#stat-001-usage-time) and [TRG-003](../docs/spec/triggers.md#trg-003-time-limit).

## Scope

Plan host-only observation on Windows and Android under E2, D3 and K2. No sale, full URL history or Linux work.

## Acceptance Criteria

1. Assess whether actual denied navigation attempts are observable separately from automatic requests. Compare active tabs, hidden address bars, private windows, device lock, idle, media and consent loss. Separate device/browser coverage from estimates.
2. Define browser-only fallback and follow-up tasks for supported cases.

## Checks

Use isolated Windows and K2 evidence when available. Specify synthetic time traces and avoid double counting browser and site time.

## Open Questions

Which platforms expose reliable foreground observations with permitted access?

## Result

Planned only under T123. No implementation authorized.
