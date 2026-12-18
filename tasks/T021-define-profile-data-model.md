---
id: T021
title: Define the profile data model and synchronization format
milestone: M5
status: done
depends_on: ["T005", "T028"]
area: ["contracts/**", "docs/architecture/**"]
---

# T021 — Define the profile data model and synchronization format

## Goal

Define versioned profile and synchronization schemas independently of storage migration and feature implementation.

## Sources

Legacy classification: type `feature`; platform `all`; priority `high`.

Requirement identifiers: `PRF-001`, `PRF-002`, `PRF-003`, `PRF-004`, `PRF-005`, `PRF-006`, `TRG-001`, `TRG-002`, `TRG-003`, `TRG-004`, `TRG-005`, `TRG-006`, `PROT-001`, `SYNC-003`, `SYNC-005`, `STAT-005`.

Legacy ADR associations: ADR-0005, ADR-0006.

[Profiles](../docs/spec/profiles.md) ([PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles)), [shared composition examples](../test-vectors/profile-composition.json), [triggers](../docs/spec/triggers.md), [protection](../docs/spec/protection.md), [synchronization](../docs/spec/sync.md), [statistics](../docs/spec/stats.md), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md), and [ADR-0006](../docs/architecture/decisions/0006-local-storage-and-firebase.md).

The current `WhitelistConfig` contains one whitelist set. The specification introduces whitelist/blacklist profiles with lists, triggers, and protection levels; Firebase synchronizes Android, Windows, and Linux. All platforms need the same document format.

## Scope

In scope:
1. JSON Schema for profiles and platform-specific lists, triggers, protection settings and statistics documents, with versioning and compatibility rules.
2. Document the proposed Firestore document layout in docs/architecture/; unresolved account/conflict behavior belongs to T037.
3. Validate representative documents using T005 tooling and owner-approved [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles) examples in [profile-composition.json](../test-vectors/profile-composition.json) from T028. Add an ADR for significant format decisions.

Out of scope: C# storage models and data migration (T029), profile runtime/UI (T032), trigger execution (T033), cloud connection (T023/T038), resolving PRF-005 (T028).

Planning change (T026, 2026-11-17): Split the former combined schema/model/migration task: T028 owns the product decision; T021 owns formats; T029 owns migration. Prior task content remains in Git history and this split preserves its required outputs.

## Acceptance Criteria

Owner update (T061, 2026-11-18): L1/L2 settle combined restrictions, no seeded profiles, last-used/explicit
startup selection (PRF-007), Google/email sign-in and latest-change-wins. Model user/account data separately
from independent device-local active sessions; SYNC-004 is removed and no remote start/stop schema is required.
Carry version/order/deletion metadata needed by T037 without choosing a hidden conflict policy. Linux-only
implementation/validation remains on hold; format planning does not resume that platform.

1. Versioned schemas and valid/invalid sample documents exist; compatibility rules are documented and schema validation passes.
2. Documents express the owner-approved composition rule without inventing trigger, protection, account or cloud conflict semantics.
3. The proposed cloud layout identifies decisions deferred to T037; no persisted-data migration occurs here.

## Checks

- Run the contract generation/validation command documented by T005 against valid/invalid examples; record the actual command.
- Review version compatibility and [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles) examples in [profile-composition.json](../test-vectors/profile-composition.json) against T028; inspect documented Firestore boundaries.
- Documentation/schema checks apply; migration tests belong to T029.

## Open Questions

None after T028 is accepted. Do not infer the simultaneous-profile rule.

## Result

Completed schema, examples, validator, and architecture documentation on 2026-12-11 (awaiting orchestrator review/status transition):

- Created [contracts/profile-data-model.schema.json](../contracts/profile-data-model.schema.json) (JSON Schema Draft 2020-12, `schemaVersion: 1`, 38 `$defs`) defining `ProfileDocument`, `UserPreferencesDocument`, `StatisticsDocument`, `UserAccountEnvelope`, and local-only `DeviceLocalSessionState`.
  - Enforces `PRF-001`–`PRF-007` (no seeded profiles per `L1`, empty category list = no restriction, `allowlist`/`blocklist`, platform-specific rule separation for Windows/Android/Linux, `startupSelection` defaulting to `autoStartBlockingOnLaunch: false` and `selectionMode: "lastUsed"`).
  - Enforces `TRG-001`–`TRG-006`, `PROT-001`–`PROT-008` / `PROT-012` (with `L1` emergency exit defaults: enabled, 1/day, 5-minute wait), `CNT-001`–`CNT-003` (address/searchQuery keyword scope only per `L4`; no cloud notification content per `L5`), and `STAT-001`–`STAT-005`.
  - Strictly separates synced user/account documents from independent device-local active sessions (`SYNC-004` removed by `L2`); excludes subscription entitlement fields (`M1`); carries neutral `SyncMetadata` (`revision`, `updatedAtUtc`, `serverUpdatedAtUtc`, `lastModifiedByDeviceId`, `deleted`, `deletedAtUtc`) and `sortOrder` for `T037` without inventing hidden conflict policies.
- Created 8 valid and 8 invalid representative example documents under `contracts/examples/profile-model/{valid,invalid}/`, including multi-profile examples aligned with [test-vectors/profile-composition.json](../test-vectors/profile-composition.json), tombstoned profile metadata, empty new-user account envelope, and rejection tests for missing `schemaVersion`, invalid `mode`, remote session control, subscription fields, deferred `visibleText` keyword scope, and incomplete conditional configs.
- Created zero-dependency Node ESM validator [contracts/validate-profile-model.mjs](../contracts/validate-profile-model.mjs) and updated [contracts/README.md](../contracts/README.md).
- Wrote [docs/architecture/profile-data-model-and-sync.md](../docs/architecture/profile-data-model-and-sync.md) documenting versioning/compatibility rules, proposed Firestore layout (`users/{uid}/profiles/{profileId}`, `users/{uid}/stats/{bucketId}`, `users/{uid}/settings/preferences`), device-local exclusions, decisions deferred to `T037`/`M1`, and the `J1` Linux hold.

### Checks Performed

- `node contracts/validate-profile-model.mjs` — **verified (exit 0)**: Draft 2020-12 schema structure valid (38 definitions), 8/8 valid examples accepted, 8/8 invalid examples rejected with expected reasons, and 17/17 cases in `test-vectors/profile-composition.json` checked with overlap case verified against `profile-study-allowlist.json`, `profile-sleep-blocklist.json`, and `device-local-sessions.json`.
- `node contracts/generate.mjs --check` — **verified (exit 0)**: existing IPC contract artifacts are up to date (no drift).
- Local SQLite/Room migration tests: **not applicable here** (owned by `T029`). Linux-host validation: **not verified** (on `J1` hold).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.

**Calendar validation correction (2026-12-18).** The local validator no
longer normalizes impossible dates or 24:00 into accepted timestamps, and
its Gregorian date-only check accepts the valid low-year range. The existing
schema and generated IPC contract did not change.
[S77](../docs/spec/decisions.md#s77-validate-calendar-spellings-without-normalizing-impossible-dates)
records the successful stock commands, 18 boundary checks and five
before/after examples. T021's prior acceptance is unchanged.

**Profile name code-point parity (2026-12-18).** The local validator and
shared mapper count Unicode code points rather than UTF-16 code units only
for `ProfileDocument.name`, preserving the exact stored name. Ten shared
cases run through Node, the Core mapper and the in-memory Android Room
fixture. The synthetic SQLite reopen covers two selected boundary values.
There is no schema, generated IPC or Android production
change. [S80](../docs/spec/decisions.md#s80-count-the-profile-name-limit-in-unicode-code-points)
records the baseline failures and selected passing suites. This adds no
native form, sync or full solution claim.
