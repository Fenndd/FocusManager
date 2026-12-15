---
id: T130
title: Implement the shared active session set, default-exception overrides and startup selection
milestone: M5
status: in_progress
depends_on: ["T029", "T129"]
area: ["src/Shared/FocusManager.Core/Profiles/Sessions/**", "src/Shared/FocusManager.Persistence.Sqlite/Profiles/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "tests/Shared/FocusManager.Core.Tests/Profiles/Sessions/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Profiles/**", "tasks/T130-implement-shared-session-set-and-startup-selection.md"]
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

None for this shared scope. T032 Q3 gates only the platform wiring tasks.

Start check (2026-12-15, L2): no question gates this shared scope; T032 Q3 gates only T138 and T144.

## Result

Not started.
