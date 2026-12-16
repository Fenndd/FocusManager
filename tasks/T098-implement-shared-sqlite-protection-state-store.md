---
id: T098
title: Implement the shared SQLite protection state store
milestone: M7
status: done
depends_on: ["T029", "T088", "T096", "T097"]
area: ["tasks/T098-implement-shared-sqlite-protection-state-store.md", "src/Shared/FocusManager.Persistence.Sqlite/Protection/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/**"]
---

# T098 — Implement the shared SQLite protection state store

## Goal

Persist, locally and offline, the protection state that must survive restarts: the emergency-exit allowance ledger, the protection a session started with, and any resumable exit wait, so the desktop agent restores them exactly (SM-002).

## Sources

- [PROT-005](../docs/spec/protection.md#prot-005-emergency-exit), [PROT-006](../docs/spec/protection.md#prot-006-weakening-protection), [PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state).
- [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection) (C9 supersedes the earlier reset rule, preserve per-period consumption on clock rollback), [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) (local functions work offline; active sessions are device-local and never synchronized), [WIN-006](../docs/spec/platforms/windows.md) (SQLite storage, user data survives updates).
- [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md), [T029](T029-migrate-whitelists-to-profiles.md) (migration mechanism), [T088](T088-implement-shared-protected-clock-and-session-timers.md) (timer state store pattern in `Persistence.Sqlite/Triggers/Timers`), [T096](T096-implement-shared-protection-levels-and-exit-challenges.md) and [T097](T097-implement-shared-emergency-exit-allowance.md) (state shapes to persist).
- Owner questions [P1(c)](../docs/spec/protection.md#prot-006-weakening-protection) (started-with protection), [P4(b)](../docs/spec/protection.md#prot-002-friction) (resumable wait), [P9](../docs/spec/protection.md#prot-005-emergency-exit) (missing or tampered local records).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. SQLite tables and a store under `FocusManager.Persistence.Sqlite/Protection` for the allowance ledger, the per-session started-with protection snapshot and a resumable wait record, registered through the T029 migration mechanism with a schema version.
2. Defined outcomes for a missing, corrupt or newer-version record, as the owner decides in P9; the store never throws on such data and never silently resets an allowance.
3. Local-only: no type from the synchronized document model references this data, and it is never exported.
4. Tests with a disposable SQLite file: round trip, repeated open, interrupted write, concurrent access from two handles, and migration from the previous version.

Out of scope: the protection logic (T096, T097); Windows partition placement and IPC (T100, with T050); Android Room storage (T103); synchronization of any of this data; Linux (J1 hold).

## Acceptance Criteria

1. Allowance ledger entries, started-with protection and a resumable wait written through the store are read back identically after reopening the database file, and an interrupted write leaves either the old or the new complete state.
2. A corrupt, missing or newer-version record produces the outcome recorded from P9, covered by a test for each case.
3. The migration test opens a database created with the previous schema version and preserves existing data; opening a newer version is refused with a defined result.
4. Two store handles on one file cannot grant the same emergency-exit use twice (shown by a test).
5. No notification, profile-sync or telemetry type references the store; `dotnet test FocusManager.Shared.slnf` passes.

## Checks

- `dotnet test FocusManager.Shared.slnf` (existing command; includes the SQLite store tests).
- Use only disposable fixture databases; never open a user's database.
- Placement in the service-owned per-user partition is verified in T100 and is not verified here.

## Open Questions

- P1 B4.1 settles recovery and credential format. Apply B1, B3, B5 and B7 to active edits, waits, deadlines and loss. Verify persistence across restart and offline use.
- Labels P1(c), P4(b) and P9 above are the PROT question labels in [protection.md](../docs/spec/protection.md); as recorded in Scope, OB B1, B3, B5 and B7, P1 B4.1 and OC C9 settle them. No owner action is needed for this mapping.
- Corrupt-ledger host recovery: the store charges nothing and resets nothing for a corrupt or newer ledger. Recorded as `> ❓ Question (T098, corrupt-ledger-recovery)` in [protection.md](../docs/spec/protection.md#device-local-protection-state-store-t098). Owner decision on the B7 action, handled in T100.
- Whole-ledger loss: an empty ledger is read as no uses. Recorded as `> ❓ Question (T098, whole-ledger-loss)` in the same section.

Start check (2026-12-15, L2-1216): all dependencies (`T029`, `T088`, `T096`, `T097` — all `review`, none `partial`, none with `accept_before_dependents`) are satisfied. Open questions (P1(c), P4(b), P9) are settled by OB B1, B3, B5, B7, P1 B4.1, and OC C9. Any uncovered product detail must be marked provisional with a `> ❓ Question (T098, ...):` in `docs/spec/protection.md` and Open Questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Implemented the shared SQLite protection state store in `FocusManager.Persistence.Sqlite` (schema version 4) on branch `fm1214/t098` (2026-12-16). Independent batch review pending.

### Changed files
- [src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs](../src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs) — appended version 4 (`emergency_exit_uses`, `started_with_protection`, `resumable_exit_waits`); versions 1-3 unchanged.
- [src/Shared/FocusManager.Persistence.Sqlite/Protection/SqliteProtectionStateStore.cs](../src/Shared/FocusManager.Persistence.Sqlite/Protection/SqliteProtectionStateStore.cs) — store with per-operation version check (same pattern as the T088 timer store), validated reads, and `BEGIN IMMEDIATE` consumption that reuses Core `EmergencyExitAllowanceLedger`.
- [src/Shared/FocusManager.Persistence.Sqlite/Protection/ProtectionStateModels.cs](../src/Shared/FocusManager.Persistence.Sqlite/Protection/ProtectionStateModels.cs) — `ProtectionRecordStatus` (Valid, Missing, Corrupt, UnsupportedVersion), `ProtectionRecord<T>`, `ResumableExitWait`, `EmergencyExitConsumeOutcome`, `EmergencyExitConsumeResult`.
- [tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/SqliteProtectionStateStoreTests.cs](../tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/SqliteProtectionStateStoreTests.cs), [SqliteProtectionStateMigrationTests.cs](../tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/SqliteProtectionStateMigrationTests.cs), [ProtectionStateTestData.cs](../tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/ProtectionStateTestData.cs) — 40 tests on disposable temp files.
- [tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs](../tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs) — expected latest table list and device-local table list now include the three v4 tables.
- [docs/spec/protection.md](../docs/spec/protection.md) — added `Device-local protection state store (T098)` with outcomes, consumption rules and two questions.

### Behavior
- Outcomes: a missing session record is `Missing`; an empty ledger is `Valid` with no uses. A wrong-typed, out-of-range or invalid row is `Corrupt`. A row with a newer `state_version` is `UnsupportedVersion`. Rows are never rewritten or reset. A newer database schema is refused with `ProfileStoreVersionException` before any change (the existing store convention; this is the only throw for stored data).
- Started-with protection is stored as validated JSON of `ProtectionConfig`. Password hashes are checked structurally only; `PasswordCodeHasher.Verify` still reports malformed hashes.
- Consumption: the check and the charge share one `BEGIN IMMEDIATE` transaction; a corrupt or newer ledger charges nothing.

### Checks
- `dotnet test FocusManager.Shared.slnf --nologo -v q`: **verified** — `FocusManager.Persistence.Sqlite.Tests` 192/192 passed (152 before; 40 new `Protection` tests), `FocusManager.Core.Tests` 1093/1093 passed, 0 failed, 0 skipped, no compiler warnings.
- `dotnet test FocusManager.Windows.slnf --nologo -v q`: **verified** — `FocusManager.Agent.Tests` 73/73, `FocusManager.Persistence.Sqlite.Tests` 192/192, `FocusManager.Platform.Windows.Tests` 218/218, `FocusManager.Core.Tests` 1093/1093; 0 failed.
- `node contracts/validate-profile-model.mjs`: **verified** — exit 0; 8 valid accepted, 8 invalid rejected, 18 composition cases aligned.
- `node contracts/generate.mjs --check`: **verified** — exit 0; contract artifacts up to date.
- `git diff --check` (staged diff): **verified** — clean.
- Not verified here: placement in the per-user service partition (T100); Android storage (T103); Linux (J1 hold); CI run for the commit (not checked in this session).

### Acceptance criteria
1. Read-back after reopen and interrupted-write rollback: covered by round-trip tests and `InterruptedWrite_LeavesTheEarlierCompleteState` (verified by tests).
2. Corrupt, missing and newer-version outcomes: each has its own test (verified by tests).
3. Migration from version 3 keeps existing rows; newer database refused: `Version3Database_UpgradesToVersion4_PreservingExistingRows` and `NewerDatabaseVersion_IsRefused_WithoutChanges` (verified by tests).
4. Two handles cannot grant the same use twice: `TwoHandles_CannotGrantTheSameEmergencyExitTwice` with allowances 1, 3 and 10 (verified by tests).
5. No synchronized type references the store: `SynchronizedTypes_DoNotReferenceProtectionState` and `ProfileDataModelSchema_DoesNotNameProtectionState` (verified by tests). No notification or telemetry types exist in the repository yet, so those are not covered by a test.

Independent batch review REVIEW-W2 (Codex gpt-6.1-sol high, 2026-12-16, at fb46997) raised two findings, both confirmed by the orchestrator against the source. Fix round 1 below addresses both; the confirmation review confirmed both fixed:
- High: `SqliteProtectionStateStore.cs:466` (`TryParseProtection`). A started-with snapshot missing required members, such as `{}`, loads as `Valid` with level Normal instead of `Corrupt`.
- Medium: `SqliteProtectionStateStore.cs:450` (`IsValidProtection`). A null nested configuration, such as `"Strict":{"EmergencyExit":null}`, throws `ArgumentNullException` during load instead of returning `Corrupt`.

### Fix round 1 (2026-12-16, batch review findings at main fb46997)
- HIGH, started-with protection defaults: a stored `{}` loaded as `Valid` with `Level` Normal, because `JsonSerializer` filled missing record members with defaults. Fixed in `SqliteProtectionStateStore.cs`: the started-with JSON is read by a strict reader. Every member must be present with the right JSON type, nulls are allowed only for `Friction`, `Password` and `Strict` and their `RequiredPhrase`, and unknown or duplicate members are rejected. Any deviation is `Corrupt`; nothing is defaulted.
- MEDIUM, null sub-object exception: a stored `{"Level":3,"Strict":{"EmergencyExit":null}}` threw `ArgumentNullException` from the Core validator during load. The reader now rejects a null `EmergencyExit` as `Corrupt`, and `IsValidProtection` rejects it before the Core validators run, so a save with a null `EmergencyExit` raises `ArgumentException`. No exception escapes a load of stored data except the newer-schema `ProfileStoreVersionException`.
- Regression tests: 32 corrupt-JSON cases (missing members, null sub-objects, wrong types, out-of-range enumerations, unknown and duplicate members, non-object roots), 3 complete hand-written JSON controls that load as `Valid`, and 1 save-validation case. On the pre-fix store, 11 of the new cases fail, which shows they detect the defect.
- Core types were not changed.

Checks after fix round 1:
- `dotnet test FocusManager.Shared.slnf --nologo -v q`: **verified**: `FocusManager.Persistence.Sqlite.Tests` 262/262 (74 in `Protection`, 40 before this round), `FocusManager.Core.Tests` 1162/1162; 0 failed, 0 skipped, no compiler warnings.
- `dotnet test FocusManager.Windows.slnf --nologo -v q`: **verified**: `FocusManager.Agent.Tests` 73/73, `FocusManager.Platform.Windows.Tests` 218/218, `FocusManager.Persistence.Sqlite.Tests` 262/262, `FocusManager.Core.Tests` 1162/1162; 0 failed.
- `node contracts/validate-profile-model.mjs`: **verified**, exit 0.
- `node contracts/generate.mjs --check`: **verified**, exit 0.
- `git diff --check` (staged): **verified**, clean.

Confirmation review (2026-12-16, Codex gpt-6.1-sol high, same REVIEW-W2 reviewer, at main 628ddf6): both findings fixed (`{}` and a null `EmergencyExit` now return `Corrupt` without throwing, reproduced by an independent probe); no new T098 findings. Status `review`, awaiting owner acceptance.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q2](../docs/spec/decisions.md#q2-protection). The answers confirm the implemented behavior; the B7 host action stays with T100.
