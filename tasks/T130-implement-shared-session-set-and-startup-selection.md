---
id: T130
title: Implement the shared active session set, default-exception overrides and startup selection
milestone: M5
status: done
depends_on: ["T029", "T129"]
area: ["src/Shared/FocusManager.Core/Profiles/Sessions/**", "src/Shared/FocusManager.Persistence.Sqlite/Profiles/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "tests/Shared/FocusManager.Core.Tests/Profiles/Sessions/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Profiles/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "tests/Shared/FocusManager.Core.Tests/FocusManager.Core.Tests.csproj", "test-vectors/startup-selection.json", "test-vectors/README.md", "docs/spec/profiles.md", "docs/spec/apps.md", "docs/architecture/profile-data-model-and-sync.md", "tasks/T130-implement-shared-session-set-and-startup-selection.md"]
---

# T130 — Implement the shared active session set, default-exception overrides and startup selection

## Goal

Persist independent local sessions per profile, expose the active profile set to the T129 evaluator and guard, store device-local Default Exceptions overrides, and resolve the PRF-007 startup selection, all in shared desktop code.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications)
- Owner decisions [K1 Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch), [OB B1/B7](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) `DeviceLocalSessionState`, `ActiveLocalSession`, `StartupProfileSelection`; [profile data model](../docs/architecture/profile-data-model-and-sync.md); [T029](T029-migrate-whitelists-to-profiles.md) migration list; [T129](T129-implement-shared-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). T029 is in `review` and may be used before acceptance under the owner's 2026-12-14 authorization.

In scope:
1. A local-only active session store in `Persistence.Sqlite/Profiles` matching `DeviceLocalSessionState`, added as an appended step of T029's migration list. Edit `SqliteProfileStoreMigrations.cs` sequentially with T088, T090, T098 and T104, which append to the same list.
2. A shared session-set service: start a session for an existing, non-tombstoned profile with trigger kind `manual` or `autoStart`; end one session by session ID; list active sessions and active profile IDs; feed the T129 evaluator and edit guard. Starting an already active profile does not duplicate its contribution. State survives restart (SM-002); platform recovery sweeps stay with their platform tasks.
3. A device-local store of ordinary Default Exceptions overrides keyed by a stable entry key supplied by platform resolvers (T131, T110 pattern). It is not part of a synchronized document, matching the accepted T021 model.
4. A PRF-007 resolver over a locally stored `StartupProfileSelection`: off by default; `lastUsed` uses the profiles of the most recent manual start, `explicit` uses the configured IDs; missing or tombstoned IDs are skipped; resolution never ends or replaces sessions being recovered.
5. Start the store empty under N3: no profile, session or selection is created from legacy tables or the legacy study-mode flag.

Out of scope: agent wiring (T132), timer, schedule and other trigger kinds (T088–T091), protection checks for ending sessions (T096–T100), what "launching FocusManager" means on each platform (T032 Q3; T138, T144), synchronization (T038), Linux (J1).

## Acceptance Criteria

1. Tests start sessions for two profiles, end one by session ID and show the evaluator's effective result now reflects only the remaining profile; restarting the store preserves the remaining session.
2. Starting a session for a missing or tombstoned profile is rejected; the guard rejects edits of a profile while any of its sessions is active and accepts them after its last session ends.
3. A synthetic legacy database with whitelist rows and study mode on opens with zero active sessions, zero overrides and the default startup selection; T029 legacy-preservation tests still pass.
4. Override state for an ordinary default persists across restart; resolver tests cover `autoStartBlockingOnLaunch` false, `lastUsed` after two manual starts, `explicit`, and skipped deleted IDs.
5. Migration tests cover fresh, T029 version and failed-step rollback; no synchronized document type references the new local state.

## Checks

- `dotnet test FocusManager.Shared.slnf` (Windows host; Linux deferred under J1).
- `node contracts/validate-profile-model.mjs`; `git diff --check`.

## Open Questions

- > ❓ Question (T130, PRF-005 / OC C6): does a manual start of a profile that is already active add a second activation reason, or is it reported as already active? Current single-session dedup for `manual` and `autoStart` is provisional pending the owner.
- > ❓ Question (T130, PRF-007 / L1 / K1 Q7): does a manual start replace `lastUsed` while earlier manual profiles stay active, and does an automatic start leave `lastUsed` unchanged? Current `lastUsed` behavior is provisional pending the owner (the three `lastUsed` cases in `test-vectors/startup-selection.json` carry `"provisional": true`).
- T032 Q3 (the meaning of "launching FocusManager") is already recorded in `docs/spec/profiles.md` and gates only the platform wiring tasks (T138, T144).

Start check (2026-12-15, L2): no question gates this shared scope; T032 Q3 gates only T138 and T144.

## Result

Implemented on a Windows host; Linux execution is deferred under J1 and nothing here calls an OS API.

Specification first: [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles) (device-local session set, a profile with an active session is not started again, missing or deleted profiles cannot be started), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking) (desktop resolution; an automatic start does not change last-used), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications) (device-local override state keyed by entry key; no override means enabled) and the architecture data-model document (desktop local tables). No existing wording was changed.

Code:
- `FocusManager.Core/Profiles/Sessions`: `ActiveLocalSession`, `SessionTriggerKind` (the six schema names), the ports `IActiveSessionStore`, `IDefaultExceptionOverrideStore`, `IStartupSelectionStore`, `StartupProfileSelection` (default: off, `lastUsed`, empty lists), `StartupSelectionResolver` (pure; off gives nothing; `lastUsed` or `explicit` list in stored order; missing or tombstoned IDs skipped and reported) and `ActiveSessionService`.
- `ActiveSessionService`: `StartAsync` (one or several profile IDs; `manual` or `autoStart` only, other kinds return `UnsupportedTrigger`), `EndSessionAsync` (by session ID, removes only that row, also an unreadable one), `GetSnapshotAsync` / `ListSessionsAsync` / `GetActiveProfileIdsAsync`, `GetActiveProfileRulesAsync` (the `ProfileRules` for T129's evaluator; active profiles whose document is missing, deleted or unreadable are listed as unavailable instead of silently dropped), `SaveProfileAsync` (through `ActiveProfileEditGuard` with the current active set) and `StartFromStartupSelectionAsync` (resolve, then start with `autoStart`; sessions already active are reported `AlreadyActive` and never ended or replaced; last-used is not changed). A manual request records the profiles that became active as last used; a request that activates none leaves it unchanged.
- `FocusManager.Persistence.Sqlite/Profiles/SqliteDeviceLocalStateStore` implements the three ports over migration version 3 (appended to `SqliteProfileStoreMigrations`; versions 1 and 2 are untouched): tables `active_sessions`, `default_exception_overrides` and `startup_selection` (single row). It uses the same per-operation version check as the timer store: an older file is upgraded through the shared runner, a newer or negative version is refused without changes. Rows carry `state_version`; a newer or unreadable row is reported (`UnsupportedVersion` / `Corrupt`) and left unchanged. A corrupt or newer selection row reads as the default (off), so no session starts from a damaged setting. Adding a session checks and inserts in one write transaction, so concurrent starts of one profile add one row.
- Nothing is created from legacy tables or the legacy study mode flag (N3); a legacy test-build database opens with zero sessions, zero overrides and the default selection.
- `test-vectors/startup-selection.json` (9 cases) and its README section and index row; the C# runner is `StartupSelectionVectorTests`.

Interpretations that the owner or T032 may overrule (the specification did not state them, and none changes a recorded decision):
1. Session identity rule (provisional): per-instance deduplication in `ActiveSessionService` is provisional and limited to `manual` and `autoStart` triggers, consistent with OC C6 while the C6 reading remains an open question above. Storage allows several rows per profile, so T089 to T091 can add multi-reason activation without a migration. The edit guard still uses the set of active profile IDs, so it rejects edits while any session of the profile exists and accepts them after the last one ends.
2. "Most recent manual start" is one `StartAsync` request, which may name several profiles (so `lastUsed` can hold more than one); `lastUsed` replacement/preservation semantics are marked provisional pending the owner question above.
3. The local `startup_selection` row is this device's working copy of the T021 `StartupProfileSelection`; it is not synchronized here (T038 owns synchronizing the preference).
4. `ActiveSessionService` serializes its own mutations with a `SemaphoreSlim` (verified by concurrency tests); a cross-store race remains only for other service instances or processes and for writes that bypass the edit guard.

Existing tests changed: `SqliteProfileStoreTests` expected the table list and the "newer version" example for version 2; they now expect the version 3 tables and use `Latest + n`. T029 legacy-preservation tests pass otherwise unchanged. `FocusManager.Core.Tests.csproj` also copies the T021 schema file for the sync-boundary test.

Merge note: T089, T090, T096, T098 and T104 also append to `SqliteProfileStoreMigrations`; this task takes version 3, so a parallel branch that also took version 3 needs renumbering (appended steps only, never edited).

Acceptance criteria:
1. Verified: `SessionSet_EndingOneOfTwoSessions_LeavesTheRemainingProfile_AcrossRestart` (SQLite, real profile store and evaluator) and `EndingOneOfTwoSessions_...` (in-memory) show the effective result after ending one session and after reopening the stores.
2. Verified: missing, tombstoned and invalid IDs are rejected and store nothing; the guard rejects edits while a session is active and accepts them after the last one ends (in-memory and SQLite).
3. Verified: `LegacyTestBuildDatabase_OpensWithZeroSessionsOverridesAndTheDefaultSelection`; the existing T029 legacy-preservation tests pass.
4. Verified: override persistence across restart, clear and unreadable rows; resolver tests for off, `lastUsed` after two manual starts (also through SQLite), `explicit` and skipped deleted IDs; the shared vectors.
5. Verified: migration tests for a fresh file, version 1 and 2 files (profile and timer rows unchanged), a failed version 3 step (rolled back, version 2 data kept, later open succeeds), refusal of newer and negative versions without changes, and a store that is open when another build upgrades. `LocalStateSyncBoundaryTests` shows that no synchronized document of the T021 schema contains or references the session or override state.

Review round 1 fixes (2026-12-15, commit `4b1853d` addressing 1 High and 3 Medium findings from independent Neon reviewer `3a9870c8`):
- Removed the blanket single-session rule from `docs/spec/profiles.md` (`PRF-005`) and `docs/architecture/profile-data-model-and-sync.md`; scoped deduplication as provisional and limited to `manual` and `autoStart` consistent with OC C6.
- Marked `PRF-007` `lastUsed` semantics provisional (`"provisional": true` on the three `lastUsed` vector cases in `test-vectors/startup-selection.json`, documented in `test-vectors/README.md`) and changed the `docs/spec/apps.md` override retention wording to an implementation note.
- Serialized `ActiveSessionService` mutations with a `SemaphoreSlim`, covered by `ActiveSessionServiceConcurrencyTests` (mutation-checked).
- Updated `SetLastUsedAsync` to leave `Corrupt` and newer-version rows unchanged, covered by tests across 7 damage variants.
- Review round 2 (2026-12-15, Antigravity Gemini 4 Neon medium, batch review #1, `97e2117..e505d7c`): NO FINDINGS — all 4 round-1 fixes and task bookkeeping confirmed resolved. Integrated into `main` (`--no-ff`).

Checks (Windows host, worktree fm1214-t130, after round 1 fixes): `dotnet test FocusManager.Shared.slnf` passed (688 Core, 152 SQLite); `dotnet test FocusManager.Windows.slnf` passed (688 Core, 152 SQLite, 73 Agent, 190 Platform.Windows); `node contracts/validate-profile-model.mjs` passed; `node contracts/generate.mjs --check` up to date; `git diff --check` clean. Not verified: Linux (J1), Kotlin consumption (T139), platform wiring (T132, T133, T138, T144) and the open T032 Q3 event.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions). The "already active" rule is confirmed. [T153](T153-apply-owner-answers-to-session-set-and-explorer.md) owns the change of the last-used rule and the fixed File Explorer default.
