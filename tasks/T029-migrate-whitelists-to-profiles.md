---
id: T029
title: Initialize versioned desktop profile storage
milestone: M5
status: done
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

T002 is partial. T029 uses the tested SQLite schema and synthetic fixtures only. It does not consume T055 launcher, restart or live process evidence, or deferred host checks.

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

AC1 to AC3 verified with synthetic fixtures on Windows. The supervisor checked the independent review fixes and repeated the 561 Shared tests. Accepted on 2026-12-16 (see the end of this Result). Requested Claude Opus 5.5 medium for implementation and Gemini 4 Neon medium for review. Runtime settings were unverified.

- `FocusManager.Core`: `IProfileStore`, `StoredProfile`/`ProfileMode`, and
  `ProfileDocumentMapper`. The mapper performs a structural check of T021 `ProfileDocument`
  `schemaVersion` 1, covering kind, version, ID pattern, name, mode, order, required sections,
  protection level with its config object and sync revision/tombstone consistency. It keeps the
  document JSON verbatim, so entries, triggers and options round-trip unchanged. It is not full JSON
  Schema validation.
- `FocusManager.Persistence.Sqlite`: `SqliteProfileStore` and its options, plus
  `SqliteProfileStoreMigrations`. The schema version is SQLite `user_version`. Each step and its
  version bump run in one IMMEDIATE transaction. A failed, cancelled or interrupted step rolls back,
  and the next open resumes. Newer and negative versions throw `ProfileStoreVersionException`
  without changes. Every operation checks the version inside its own transaction. Initialization and
  reads use a read transaction. A save uses the IMMEDIATE transaction that performs the write. An
  open store cannot read stale data or overwrite a database that another build has upgraded since.
  Step 1 creates `profiles` and never reads, imports or changes the legacy whitelist tables or
  `study_mode_enabled` (N3). Later steps (T090/T098/T104) append to the ordered list.
- Tests: `ProfileDocumentMapperTests` (19, against the T021 contract examples) and
  `SqliteProfileStoreTests` (18). They cover fresh and both legacy test-build schemas with
  Word/wikipedia.org/Study rows and study mode on (zero profiles, legacy rows row-for-row
  unchanged), and persistence across restarts. They also cover repeated opens leaving the file hash
  unchanged, concurrent first opens, failed first and later migrations, cancellation, multi-step
  resume, unsupported newer versions, a foreign `profiles` table at version 0 left intact, damaged
  rows reported rather than skipped, and a synthetic supported v2 upgrade preserving rows and
  documents.

Review fixes on 2026-12-14 (L1 and T029 review):

- A negative `user_version` no longer indexes the migration list. It is refused as unsupported and
  left unchanged.
- `profileId` matching uses `\z`, so a trailing newline is rejected.
- A tombstone `deletedAtUtc` must be a string matching the T021 `UtcTimestamp` pattern, with ASCII
  digits, optional 1–9 digit fractions, and `Z` or a `±hh:mm` offset.
- The cached schema-initialized flag was removed in favor of the per-operation transactional
  version check described above.
- Regression tests: 18 mapper cases cover the trailing newline and accepted/rejected tombstone
  timestamps. Five store cases cover negative versions (`-1` and `int.MinValue`) on all
  operations, an older open store refused on save, read and initialize after a second store
  upgrades the file to v2, and a synthetic `PRAGMA user_version` change (5, -1) after
  initialization. In each case the database contents are unchanged.

### Checks Performed

- `dotnet test FocusManager.Shared.slnf` after the review fixes: **verified**, exit 0 (Core 502,
  Persistence 59 passed).
- `dotnet test FocusManager.Windows.slnf` after the review fixes, on the Windows owner host
  (synthetic temp databases only, CI metadata at committed `b2fd439`): **verified**, exit 0 (Core
  502, Persistence 59, Platform.Windows 156, Agent 73 passed). Concurrent Android and VM work was outside the tested solution.
- `dotnet build FocusManager.Shared.slnf --no-incremental`: 0 warnings, 0 errors.
- The new regression tests were not run against the pre-fix code to show they fail there.
- The synthetic test fixture (live and tombstoned variants) was validated with
  `contracts/validate-profile-model.mjs` in a scratch copy: **verified** (accepted as valid).

### Limitations

- No agent, IPC or UI consumer is wired to `IProfileStore`; runtime adoption belongs to later
  profile tasks. The current agent still uses `SqliteWhitelistStore`. N3 is met at storage level
  only: the profile store ignores legacy rules.
- Local device session state (`DeviceLocalSessionState`) is not stored here.
- No live, launcher, Linux-host or T055 evidence was used or produced.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks.
