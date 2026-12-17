---
id: T151
title: Apply the owner's protection answers to the shared protection domain
milestone: M7
status: done
depends_on: ["T096", "T097", "T098"]
area: ["tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Statistics/SqliteStatisticsStoreTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Timers/SqliteSessionTimerStoreTests.cs", "tests/Shared/FocusManager.Core.Tests/ProfileDocumentMapperTests.cs", "tests/Shared/FocusManager.Core.Tests/Profiles/VectorProfile.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/ProfileFixtures.cs", "tasks/T151-*", "contracts/profile-data-model.schema.json", "contracts/examples/profile-model/**", "contracts/validate-profile-model.mjs", "src/Shared/FocusManager.Core/Protection/**", "src/Shared/FocusManager.Persistence.Sqlite/Protection/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "src/Shared/FocusManager.Core/Profiles/ProfileDocumentMapper.cs", "tests/Shared/FocusManager.Core.Tests/Protection/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Limits/SqliteTriggerLimitLedgerStoreTests.cs", "test-vectors/protection-policy.json", "test-vectors/emergency-exit.json", "test-vectors/README.md", "docs/spec/protection.md"]
---

# T151 — Apply the owner's protection answers to the shared protection domain

## Goal

Passwords, recovery, waits and the emergency allowance follow the owner's T096 and T097 answers of 2026-12-16.

## Sources

[Q2](../docs/spec/decisions.md#q2-protection), B2, B4.1 and B6 in [OB](../docs/spec/decisions.md#ob-protection), [protection](../docs/spec/protection.md), [T096](T096-implement-shared-protection-levels-and-exit-challenges.md), [T097](T097-implement-shared-emergency-exit-allowance.md), [T098](T098-implement-shared-sqlite-protection-state-store.md).

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: text passwords of 4–64 characters, numeric codes of 4–12 digits, 13 or more digits accepted as a text password; recovery with a fixed localized phrase (RU and EN) and a recovery wait field (1–30 minutes, default 5) in the profile schema; schema maximum of the friction wait 1800 seconds; schema bounds 1–10 uses and 1–60 minutes for the emergency allowance; the allowance moved to one user-level setting per OS user and device (a versioned schema change, with migration of existing per-profile values); a final confirmation after the visible wait, with cancellation free of charge even at 0:00. Out of scope: host integration and screens (T100, T101, T102, T103).

## Acceptance Criteria

1. Vectors and tests cover password lengths 3/4/64/65 characters and 3/4/12/13 digits as answered.
2. Recovery takes the fixed localized phrase and the schema-defined wait; the schema rejects a friction wait above 1800 seconds and allowance values outside 1–10 uses and 1–60 minutes.
3. The emergency allowance is read from one user-level setting; a waiting exit is charged only after the final confirmation, and cancelling at 0:00 charges nothing; stored state upgrades without loss.

## Checks

- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`.
- `dotnet test FocusManager.Shared.slnf` on Windows.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Implemented the shared Q2 rules in Core protection and profile mapping, the profile contract and examples, SQLite protection state and migration 8, and the protection vectors and shared regression suites. Delegated shared-domain implementation: gpt-6.3-astra, high effort requested.

1. Verified: policy vectors cover text lengths 3/4/64/65 (including non-BMP characters) and numeric lengths 3/4/12/13/65. Creation rejects invalid lengths; verification of previously stored codes is independent of the creation policy.
2. Verified: recovery vectors exercise both fixed phrases, typed vs pasted input and profile wait limits. The profile validator tests both sides of each boundary; profile v2 excludes the local allowance. Device-local state v2 owns it.
3. Verified in synthetic state: explicit confirmation rechecks eligibility; premature confirmation and cancellation at zero spend nothing. Restart, concurrent waiters, two-handle accounting, stale/disabled settings, v1 session snapshots, recovery-wait persistence and v7 database migration are covered. Migration preserves the ledger and archives prior limits without copying credentials. Only non-deleted effective strict profiles with typed v1 emergency settings participate in selection. Malformed JSON and boolean document versions are neither chosen nor rewritten. Stringified objects, numeric enabled flags and invalid legacy bounds cannot override a usable setting.

Checks on Windows: `node contracts/validate-profile-model.mjs` (8 valid, 8 rejected plus bounds and composition), `node contracts/generate.mjs --check` and `dotnet test FocusManager.Shared.slnf` (1,198 Core + 280 SQLite passed, zero skipped). The migration was also checked with SQLite 3.50.4 in memory: conflicting, all-disabled, capped, empty and inactive-only inputs, plus 36 invalid type and range combinations. The full .NET pass includes the post-review mixed-profile migration regression, existing wait and started-with snapshots (password and strict) preserved across reopen.

The integration agent ran the migration SQL twice in SQLite 3.50.4 on the three synthetic v1 profiles at `9ee71b6` (sleep, study and tombstone). All three matched the corresponding new v2 fixtures on both runs; the singleton allowance remained unchanged. In a second run with malformed JSON, scalar settings and a stringified settings object alongside the same profiles, the valid five-minute allowance was preserved. The stringified object had incorrectly selected one minute before the fix. This check is independent of the .NET tests, not a substitute for them.

**Acceptance.** The delegated integration agent provisionally accepted the verified shared output on 2026-12-17 under [the owner's completed-task delegation](../docs/spec/decisions.md#s-delegated-implementation-decisions---2026-12-17) after AC1-AC3, local checks and independent review. [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting) authorizes task-level `done`: no unresolved review finding, in-scope owner question or missing check remains. The final review of `e41389b` confirmed the malformed-input fixes and migration rollback. This is provisional, not personal owner sign-off. [S8](../docs/spec/decisions.md#s8-t151-local-protection-migration) records the migration trade-off. No platform enforcement or UI was run or accepted. T100-T103 own the final button, host release on successful durable charge and B7 recovery handling.
