---
id: T029
title: Initialize versioned desktop profile storage
milestone: M5
status: planned
depends_on: ["T002", "T021"]
area: ["src/Shared/FocusManager.Core/**", "src/Shared/FocusManager.Persistence.Sqlite/**", "tests/Shared/**", "tests/Windows/**"]
---

# T029 — Initialize versioned desktop profile storage

## Goal

Provide versioned local profile storage for desktop consumers. Begin with no profiles when
transitioning from the current test build, then preserve new user data across updates.

## Sources

[Owner decision N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch),
[K1 Q11](../docs/spec/decisions.md#k1-windows-service-and-session-behavior),
[profiles](../docs/spec/profiles.md), [sync](../docs/spec/sync.md), T002 SQLite and T021 contracts.

## Scope

Planning correction on 2026-12-14 under N3. The current [SQLite store](../src/Shared/FocusManager.Persistence.Sqlite/SqliteWhitelistStore.cs)
has one set of test lists. Even if it contains Word, wikipedia.org and a Study folder, the
profile build starts with no profiles. Do not import those lists or reactivate the test session.
Use isolated fixtures throughout development.

Implement C# mapping, versioned SQLite initialization and a reusable migration mechanism for
future schema versions (including T090, T098 and T104 consumers). Keep real user data intact.
Exclude import UI, profile editors, triggers, cloud access and changes to approved contract semantics.

## Acceptance Criteria

1. A fresh database and a database from the current test build both yield zero profiles and no active rules. No default Study profile or test entries appear after reopening.
2. After creating a profile, reopening preserves its entries and options. Initialization never resets an existing profile store.
3. Fixture tests cover repeated opens, interrupted or failed initialization and migration, unsupported versions and preservation of real profile data on subsequent supported upgrades.

## Checks

- Run dotnet test FocusManager.Shared.slnf and dotnet test FocusManager.Windows.slnf on Windows.
- Compare synthetic empty, populated test and versioned profile fixtures before and after each transition. Never use live data.

## Open Questions

None about legacy test lists. N3 resolved the import question.

## Result

Planned. No database or application code was changed by the planning correction.
