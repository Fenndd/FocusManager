---
id: T098
title: Implement the shared SQLite protection state store
milestone: M7
status: in_progress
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

Start check (2026-12-15, L2-1216): all dependencies (`T029`, `T088`, `T096`, `T097` — all `review`, none `partial`, none with `accept_before_dependents`) are satisfied. Open questions (P1(c), P4(b), P9) are settled by OB B1, B3, B5, B7, P1 B4.1, and OC C9. Any uncovered product detail must be marked provisional with a `> ❓ Question (T098, ...):` in `docs/spec/protection.md` and Open Questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Not started. Created by T034. No implementation or checks have been completed.
