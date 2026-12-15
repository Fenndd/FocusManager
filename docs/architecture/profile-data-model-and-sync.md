# Profile Data Model and Synchronization Format

This document defines the cross-platform profile, preferences, and statistics document format and the proposed Firestore layout for FocusManager (`T021`). It implements the format requirements from [profiles.md](../spec/profiles.md), [triggers.md](../spec/triggers.md), [protection.md](../spec/protection.md), [content.md](../spec/content.md), [sync.md](../spec/sync.md), [stats.md](../spec/stats.md), [ADR-0005](decisions/0005-native-stack-per-platform.md), [ADR-0006](decisions/0006-local-storage-and-firebase.md), and the owner decisions in [decisions.md](../spec/decisions.md) (`J1`, `K1`–`K3`, `L1`–`L6`, `M1`).

> **Scope boundary:** This document defines the **document schema and proposed cloud layout** only. Desktop SQLite profile storage is implemented in [T029](../../tasks/T029-migrate-whitelists-to-profiles.md); exact synchronization conflict tie-breaking, tombstone lifecycle, offline queue limits, and account/security-rule contracts belong to `T037`.
>
> **Linux hold (`J1`):** `linux` is retained in the cross-platform schema (`PlatformId` and `platformRules.linux`) to preserve architectural continuity. Linux-only implementation, prototypes, environment setup, and Linux-host validation remain on explicit owner hold under [J1](../spec/decisions.md#j1-linux-development-hold).

## Source of Truth

- Schema (JSON Schema Draft 2020-12): [contracts/profile-data-model.schema.json](../../contracts/profile-data-model.schema.json)
- Valid and invalid sample documents: `contracts/examples/profile-model/valid/` and `contracts/examples/profile-model/invalid/`
- Validation script: [contracts/validate-profile-model.mjs](../../contracts/validate-profile-model.mjs)
- Approved simultaneous-profile composition vectors: [test-vectors/profile-composition.json](../../test-vectors/profile-composition.json) (`T028`, `PRF-004`, `PRF-005`)

## Document Types and Product Invariants

`contracts/profile-data-model.schema.json` defines five top-level document kinds discriminated by `documentKind`:

| Document kind | Schema `$defs` | Storage scope | Purpose |
| --- | --- | --- | --- |
| `profile` | `ProfileDocument` | Local DB + Firestore | User-created profile rules, triggers, protection settings, and sync metadata (`PRF-001`–`PRF-006`). |
| `userPreferences` | `UserPreferencesDocument` | Local DB + Firestore | Startup profile selection (`PRF-007`) and user-level notification preference (`E8`). |
| `statistics` | `StatisticsDocument` | Local DB + Firestore | Per-device daily aggregates for usage, session history, blocked attempts, and progress (`STAT-001`–`STAT-005`). |
| `userAccountEnvelope` | `UserAccountEnvelope` | Logical sync bundle | Logical account snapshot grouping synced documents (`preferences`, `profiles`, `statistics`). Not a user-facing file export format (`SYNC-006`). |
| `deviceLocalSessionState` | `DeviceLocalSessionState` | **Local DB only** | Independent active local blocking sessions on a single device (`PRF-005`, `L2`). **Never synchronized to Firestore.** |

### Enforced Product Invariants

1. **No seeded profiles (`L1`, `PRF-001`):** A new user account starts with `profiles: []`. No predefined "Study" or other seeded profile is assumed by the schema.
2. **Empty list = no restriction (`PRF-004`):** In both `allowlist` and `blocklist` modes, an empty category array (`websites: []`, `apps: []`, `folders: []`) imposes no restriction for that category.
3. **Combined simultaneous restrictions (`PRF-005`, `T028`):** Multiple profiles may be active simultaneously in `DeviceLocalSessionState.activeSessions`. Each category evaluates independently: nonempty allowlists intersect, nonempty blocklists union, and any block takes precedence over an allowlist permission. Valid sample profiles (`profile-study-allowlist.json`, `profile-sleep-blocklist.json`) and `device-local-sessions.json` are cross-checked against [test-vectors/profile-composition.json](../../test-vectors/profile-composition.json).
4. **Platform-specific rule separation (`PRF-006`, `SYNC-005`):**
   - `sharedRules` (`websites`, `keywords`, `contentSections`, `blockNotificationsForBlockedApps`) synchronize across all platforms.
   - `platformRules` store OS-specific lists separately under `windows` (full executable paths per `I1` + folders), `android` (package names; no folders), and `linux` (format conserved under `J1` hold).
5. **Trigger composition (`TRG-001`–`TRG-006`):** `ProfileTriggers` carries manual, schedule, daily time limit, daily launch limit, and Wi-Fi/geofence trigger definitions; a profile is active if any configured trigger activates it (`TRG-006`).
6. **Protection levels and defaults (`PROT-001`–`PROT-008`, `PROT-012`, `L1`):**
   - `level` is one of `normal`, `friction`, `password`, or `strict`. Conditional schema rules require the matching configuration object when `level` is `friction`, `password`, or `strict`.
   - `PasswordProtectionConfig` stores only a salted hash (`codeHash`, `hashAlgorithm`, `salt`), never plaintext.
   - `EmergencyExitConfig` defaults match `L1`: `enabled: true`, `maxUsesPerPeriod: 1`, `period: "day"`, `delayMinutes: 5`.
   - `windowsAccountSwitchRestriction` is a separate optional boolean (`PROT-012`, default `false`).
7. **Startup selection (`PRF-007`, `K1 Q7`, `L1`):** `StartupProfileSelection` in `UserPreferencesDocument` defaults to `autoStartBlockingOnLaunch: false` and `selectionMode: "lastUsed"`, with optional `selectionMode: "explicit"` and `explicitProfileIds`.
8. **Deferred content and notification boundaries (`L4`, `L5`):**
   - `KeywordRule.scopes` allows only `"address"` and `"searchQuery"`. Visible screen/page text analysis is deferred by `L4` and rejected by the schema.
   - `blockNotificationsForBlockedApps` is a boolean setting only; captured blocked notification content is strictly local-only (`L5`) and has no cloud schema.
9. **No remote session control (`L2`, removed `SYNC-004`):** `UserAccountEnvelope`, `ProfileDocument`, and `UserPreferencesDocument` use `additionalProperties: false` and contain no active-session or cross-device start/stop fields. Session history in `StatisticsDocument.sessions` is informational history only.
10. **No subscription or monetization fields (`M1`):** FocusManager is completely free with no subscriptions. The schema includes no subscription tier, trial, or billing entitlement fields. Future data-monetization design is deferred to a separate owner planning session under `M1`.

## Schema Versioning and Compatibility Rules

Every top-level document carries a required integer `schemaVersion` (currently `1`).

### Additive (Non-Breaking) Changes Within a Major Version

The following changes are permitted without incrementing `schemaVersion`:
- Adding a new optional (non-required) property with a documented default value or explicit `null` allowance.
- Adding a new `$defs` type or a new optional platform key if existing documents remain valid.
- Tightening documentation or adding new example documents and test vectors.

### Breaking Changes (Require Major Version Increment)

The following changes require incrementing `schemaVersion` (e.g., `1` -> `2`) and an explicit migration plan in `T029` (local storage) and `T037` (cloud sync):
- Renaming or removing any existing property.
- Changing a property's JSON type, nullability, or enum semantics (for example, changing `mode` values or `SyncMetadata` meaning).
- Promoting an optional property to required without a default/migration path.
- Changing the Firestore collection path or document ID structure.

### Validation vs. Mixed-Version Client Handling

- **Contract validation (`contracts/validate-profile-model.mjs`):** Uses `additionalProperties: false` so schema drift, typos, and forbidden fields (such as remote session control or subscription fields) fail validation immediately.
- **Mixed-version client interoperability:** How an older client preserves or handles additive fields written by a newer client of the same `schemaVersion` (or safely refuses writes to a higher `schemaVersion`) is a synchronization contract concern deferred to `T037`.

## Proposed Firestore Document Layout

Per [ADR-0006](decisions/0006-local-storage-and-firebase.md), local SQLite (desktop) and Room (Android) remain the authoritative offline-first source for blocking (`SYNC-001`). When the user signs in with Google or email (`SYNC-002`, `L2`) and enables synchronization (`SYNC-003`), synced documents map to per-user Firestore subcollections under `users/{uid}`:

```text
users/{uid}/
  settings/
    preferences             -> UserPreferencesDocument
  profiles/
    {profileId}             -> ProfileDocument (soft-deleted via sync.deleted tombstone)
  stats/
    {bucketId}              -> StatisticsDocument (bucketId = "{YYYY-MM-DD}_{deviceId}")
```

### Layout Rationale

- **Per-user isolation (`users/{uid}/...`):** Every synced document lives under the authenticated Firebase UID so Firestore Security Rules can enforce strict per-user read/write ownership (`request.auth.uid == uid`).
- **One document per profile (`users/{uid}/profiles/{profileId}`):** Allows editing or tombstoning a single profile without rewriting all profiles and keeps document sizes well below Firestore's 1 MiB limit.
- **Per-device daily statistics buckets (`users/{uid}/stats/{bucketId}`):** Scoping `bucketId` to `{YYYY-MM-DD}_{deviceId}` ensures each device writes only to its own daily document, avoiding concurrent cross-device write conflicts while allowing any client to read and combine buckets across devices (`STAT-005`).
- **Preferences singleton (`users/{uid}/settings/preferences`):** Holds small user-level synced preferences (`startupSelection`, `blockingNotificationsEnabled`) independently of individual profiles.

### Explicitly Excluded From Firestore (Device-Local Only)

The following data must **never** be synchronized to Firestore:
- **Active blocking sessions (`DeviceLocalSessionState`):** Local-only in SQLite/Room. Starting, pausing, or ending a session on one device never starts or ends a session on another device (`L2`, removed `SYNC-004`).
- **Default Exceptions overrides (`APP-007`, `T130`):** Which ordinary default entries the user removed or re-enabled, keyed by the platform resolver's stable entry key. They are stored in the device-local database and are not part of `ProfileDocument` or `UserPreferencesDocument`.
- **Blocked notifications inbox content (`L5`):** Captured notifications from blocked apps stay strictly on the local device.
- **Anti-tamper monotonic timer state (`PROT-010`):** Local monotonic/boot-time anchors used to prevent clock-adjustment bypasses.
- **Subscription/entitlement or data-monetization records (`M1`):** Not part of the product or deferred to a separate owner planning session.

### Desktop Device-Local Tables (`T130`)

The desktop profile database (`SqliteProfileStoreMigrations`, schema version 3) holds the device-local state of the shared session set in three tables that no synchronized document references:

| Table | Content |
| --- | --- |
| `active_sessions` | One row per `ActiveLocalSession` (session ID, profile ID, trigger kind, start and optional planned end in UTC ticks). Several rows may exist for one profile (one per activation reason, C6; T089 to T091 add the further reasons). T130 provisionally starts no second session for a profile that already has one (see the PRF-005 question). Ending a session deletes its row only. |
| `default_exception_overrides` | One row per ordinary Default Exceptions entry the user changed (`entry_key`, `enabled`). No row means the default, enabled. |
| `startup_selection` | A single row with the device's working copy of `StartupProfileSelection` (`PRF-007`). Synchronizing the preference is owned by `T038`. |

The tables start empty on a new or upgraded database: no profile, session, override or selection is derived from the legacy whitelist tables or study mode flag (`N3`). A row with a newer `state_version` or unreadable values is reported and left unchanged.

## Sync Metadata Carried for `T037`

`SyncMetadata` is intentionally neutral so `T021` supplies the structural fields required by `T037` without hardcoding a hidden conflict-resolution algorithm:

- `revision` (`integer >= 1`): monotonic document revision counter.
- `updatedAtUtc` (`date-time`): client-recorded last-update timestamp.
- `serverUpdatedAtUtc` (`date-time | null`): server-assigned Firestore commit timestamp once synced.
- `lastModifiedByDeviceId` (`string`): opaque originating device identifier.
- `deleted` (`boolean`) and `deletedAtUtc` (`date-time | null`): tombstone deletion flag with schema-enforced consistency (`deleted: true` requires non-null `deletedAtUtc`; `deleted: false` requires `deletedAtUtc: null`).
- `ProfileDocument.sortOrder` (`integer >= 0`): user display ordering metadata.

## Decisions Deferred to `T037` and Other Owning Tasks

The following decisions are intentionally **not** made in `T021`:

1. **Exact latest-change-wins tie-breaking (`T037`):** How `serverUpdatedAtUtc`, `revision`, `updatedAtUtc`, and `lastModifiedByDeviceId` break ties when two offline devices edit the same profile with skewed client clocks (`L2`).
2. **Tombstone retention and garbage collection (`T037`):** How long `deleted: true` profile documents remain in Firestore and local DB, and what happens if a device reconnects after a tombstone is purged.
3. **Offline queue limits and reconnect reconciliation (`T037`):** Maximum offline pending operations, batching, retry backoff, and conflict surfacing (if any).
4. **Cross-device statistics merging and streak rules (`T037`):** Exact aggregation of `StatisticsDocument` buckets across devices and time zones for `STAT-001`–`STAT-005`.
5. **Auth token lifecycle, account deletion, and Security Rules (`T037`):** Google/email account linking, full user data deletion cascade, Firestore Security Rules definitions, and emulator test cases.
6. **Cloud cost controls (`T060` / `T037`):** Read/write volume budgeting within the `L2` EUR 0/month target and EUR 5/month operating-budget ceiling (Blaze acceptable if needed).
7. **Emergency exit daily reset and quota sharing (`PROT-005` / `T034`):** Daily reset time zone and whether the `1/day` allowance is per-profile, per-device, or per-account remains an open question in [protection.md](../spec/protection.md#prot-005-emergency-exit).

Under N3, T029 starts with zero profiles and leaves development lists untouched. Later SQLite changes append steps to [SqliteProfileStoreMigrations](../../src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs). The database version is separate from the document schema version.
9. **Data-monetization design (`M1`):** Completely deferred to a separate owner planning session; no telemetry or data-sale schema fields are defined here.
