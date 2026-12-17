---
id: T152
title: Apply the owner's statistics answers to the shared statistics store
milestone: M9
status: done
depends_on: ["T104"]
area: ["contracts/generated/ts/ipc.ts", "src/Windows/FocusManager.Contracts/Messages.g.cs", "tasks/T152-*", "contracts/profile-data-model.schema.json", "contracts/examples/profile-model/**", "contracts/validate-profile-model.mjs", "src/Shared/FocusManager.Core/Statistics/**", "src/Shared/FocusManager.Core/Profiles/ProfileDocumentMapper.cs", "src/Shared/FocusManager.Persistence.Sqlite/Statistics/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStore.cs", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreOptions.cs", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "tests/Shared/FocusManager.Core.Tests/Statistics/**", "tests/Shared/FocusManager.Core.Tests/ProfileDocumentMapperTests.cs", "tests/Shared/FocusManager.Core.Tests/Profiles/VectorProfile.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Statistics/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/ProfileFixtures.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "test-vectors/statistics-aggregation.json", "docs/spec/stats.md", "contracts/README.md", "test-vectors/README.md"]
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

Implemented the shared Q3 rules in the Core statistics and profile mapping, SQLite profile and statistics stores and migration 9, profile schema/examples/validator, generated DTOs, vectors and regression suites. Delegated implementation: gpt-6.3-astra, high effort requested.

1. Verified: the zone and offset are retained per recorded session, attempt and usage row. Travel vectors cover New York, Bratislava and both DST transitions, including a different read zone after reopening SQLite. Ordered coverage prevents double-counting UTC overlaps across zones. An unavailable or incompatible zone falls back to its saved offset.
2. Verified: a missing session on an open day does not break the streak. A closed gap does. A live read on a repeated date does not reopen a day previously observed closed; no future dates are traversed. Tests include backward-midnight travel, corrected clocks, explicit rest dates and arbitrary future queries.
3. Verified: profile v3 requires unique weekday names, initially empty on upgrade. Migration 9 preserves prior records, UTC values, device dates and revisions; it assigns the device zone at upgrade because v8 did not record historical zones. Tests include rollback on a partial zone layout, conflicting profile schedules, edits and tombstones, delayed first delivery, restart and deletion. The schedule and live progress floor are local and cleared by deletion of all statistics.

Checks on Windows: `node contracts/generate.mjs`, `node contracts/generate.mjs --check`, `node contracts/validate-profile-model.mjs` (8 valid, 8 rejected plus bounds and composition), `git diff --check`; `dotnet test FocusManager.Shared.slnf` (1,209 Core + 292 SQLite passed, zero skipped) after temporal review. Additional T134 filtered Windows contract/mapper tests: 92 passed on the same v3 schema and generated outputs before the final live-progress-only correction. No live hosted service or unfiltered Windows suite claimed.

Limits: No inference of unobserved historical schedules or zones. A live observation made with a future system date defers the statistical effect of subsequent edits until that date; it does not prevent saving the preference. T105–T108 own platform collection and screens. Synchronization is not verified by this task.

**Delegated acceptance (2026-12-17).** The integration agent provisionally accepted AC1-3 under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting). Independent review cleared the calendar corrections on tree `983964e`; implementation and tests in `11b124b` matched it. See [S15](../docs/spec/decisions.md#s15-t152-historical-statistics) for delegated calendar choices. The two README files were reconciled during integration. This is not a personal owner or platform sign-off.

Integrated checks on Windows with T153: full Shared 1,211 Core + 301 SQLite; non-live Windows contract/mapper 92 and resolver 10, all passed without skips. The latter used the T134 allowlist plus `FocusManager.Platform.Windows.Tests.Apps.DefaultExceptionResolverTests`, excluding Integration. Both required Node checks passed, including 8 accepted, 8 rejected and 18 composition cases. All valid examples preserve prior fields apart from the profile version and weekdays. The unfiltered Windows suite for other tasks remains pending. Desktop type checking and five Node tests passed with the matching T017 dependencies reused after the offline npm cache lacked Vite.
