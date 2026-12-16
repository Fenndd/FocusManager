---
id: T152
title: Apply the owner's statistics answers to the shared statistics store
milestone: M9
status: planned
depends_on: ["T104"]
area: ["contracts/profile-data-model.schema.json", "contracts/examples/**", "contracts/validate-profile-model.mjs", "src/Shared/FocusManager.Core/Statistics/**", "src/Shared/FocusManager.Persistence.Sqlite/**", "tests/Shared/**", "test-vectors/statistics-aggregation.json", "test-vectors/README.md", "docs/spec/stats.md"]
---

# T152 — Apply the owner's statistics answers to the shared statistics store

## Goal

Statistics keep each record's time zone, give the current day streak grace and take rest days from the profile, as the owner answered on 2026-12-16.

## Sources

[Q3](../docs/spec/decisions.md#q3-statistics), [P2](../docs/spec/decisions.md#p2-statistics-and-commercial-scope), [stats](../docs/spec/stats.md), [T104](T104-implement-shared-local-statistics-store-and-aggregation.md).

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: store the time zone (offset and identifier) with each record and bucket days by it, with a migration that assigns the device zone to existing rows; a streak is not broken by the current day before it ends; rest days as a profile setting (weekdays off) through a versioned profile schema change, read by the streak calculation; remove the provisional markers for the confirmed answers. Out of scope: platform collection and screens (T105–T108).

## Acceptance Criteria

1. Vectors show earlier days unchanged after a device time-zone change.
2. Vectors show a streak kept on an in-progress day without a session and broken after that day ends.
3. The profile schema and validator accept weekday rest days; the streak calculation skips them; existing statistics databases upgrade without loss.

## Checks

- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`.
- `dotnet test FocusManager.Shared.slnf` on Windows.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Planned only.
