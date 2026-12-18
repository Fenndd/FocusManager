---
id: T140
title: Implement Android profile storage and the active session set
milestone: M5
status: done
depends_on: ["T110", "T111", "T112", "T139"]
area: ["src/Android/app/schemas/**", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/**", "src/Android/app/src/main/java/com/focusmanager/android/data/**", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/**", "tasks/T140-implement-android-profile-storage-and-session-set.md"]
---

# T140 — Implement Android profile storage and the active session set

## Goal

Store user-created Android profiles in Room with their mode and per-profile application and website lists, and keep independent active sessions per profile that feed the T139 evaluator and guard.

## Sources

- [PRF-001](../docs/spec/profiles.md#prf-001-multiple-profiles)–[PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-001](../docs/spec/study-mode.md#sm-001-starting-and-ending-a-session), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-006](../docs/spec/apps.md#app-006-editing-the-list), [SITE-003](../docs/spec/sites.md#site-003-input-normalization), [AND-006](../docs/spec/platforms/android.md)
- Owner decisions [K1 Q7/Q11](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T021](T021-define-profile-data-model.md) model, [T110](T110-implement-android-installed-app-picker-and-exceptions.md) app rules and Default Exceptions overrides, [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md) session recovery, [T112](T112-implement-android-site-vectors-and-method-selector.md) site rules, [T139](T139-implement-android-profile-composition-and-edit-guard.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). Edits of `FocusManagerDatabase.kt` run sequentially with T110–T115.

T111 is accepted under S81: T140 consumes only the verified Room session-state/recovery entry-point shape (the existing `SessionRecoveryReceiver`, previously reading `SessionStateRepository`); it does not consume the open real API 26/29/36 app-launch, BAL, Accessibility, foreground, cleanup, or reboot/recovery checks. T140 verifies storage and simulated process restart, not OS delivery or live enforcement (T111/T142).

T140 provides the non-destructive Room migration and authoritative `active_profile_sessions` storage. T141 supplies the editor and T142 switches the application, service and recovery entry to that repository. Do not copy legacy rows into profiles or maintain dual writable session state.

In scope:
1. Room entities, DAOs and a migration for profiles (name, mode, order, T021-compatible fields), per-profile application and website entries, local-only active sessions and the local `StartupProfileSelection` (off by default).
2. The migration moves no T110/T112 single-list baseline rows into a profile: the profile version starts with zero profiles (PRF-001 forbids seeded profiles; development data follows K1 Q11). Ordinary Default Exceptions overrides from T110 are kept.
3. A repository for profile CRUD and list edits with APP-006 and SITE-003 validation, guarded by T139 so active profiles are read-only.
4. Session start for one or more profiles, end by session ID and restart persistence, replacing the single session state used by T111 without changing its recovery entry point.

Out of scope: UI (T141), enforcement adoption (T142, T143), automatic blocking on launch (T144), synchronization (T038), Linux (J1).

## Acceptance Criteria

1. Room migration tests from the T110/T112 schema produce zero profiles and zero sessions with Default Exceptions overrides preserved.
2. Repository tests cover CRUD, mode change, duplicate and nonexistent application rejection, website normalization and rejection of every mutation of an active profile.
3. Two sessions persist across a simulated process restart; ending one leaves the other and the evaluator reflects only the remaining profile.
4. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location`.

## Open Questions

None.

## Result

Storage increment, 2026-12-17:

- Room v3 to v4 is additive and uses the existing production migration chain. All six legacy tables retain their schemas and data. Nothing is imported into the new profiles or active sessions, and no existing Default Exceptions override is changed. The new startup preference is off without a seed row.
- Profile repository edits and start/end operations use Room transactions. The T139 guard rejects active-profile edits at every protection level. Installed-app validation uses the existing APP-006 source; site validation uses the existing SITE-003 normalizer. Mutations affect only the requested profile; replacement is atomic.
- `active_profile_sessions` is the authoritative new set, keyed by session ID, with one active row per profile and source. A manual or explicit automatic start of any already-active profile is a no-op, preserving the original ID and source. Mixed requests distinguish started from already-active profiles. LastUsed is read from current Manual rows only, cannot recreate ended sessions, and differs from persisted explicit selection. The new repository never writes the legacy singleton. Source-specific automatic trigger identities and actual auto-start wiring remain future tasks.
- The production builder migrated synthetic files at v1, v2 and the tracked v3 export. SQLite metadata matches the exported fresh v4 schema; reopening two stored sessions and ending one retains only the other profile's effective rules. Robolectric tests also cover mutation-vs-start interleaving, replacing profiles, normalization and duplicates, and snapshot invalidation even when row counts are unchanged.
- Green check from Android root: `.\gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'` (3m, 84/84 in both Debug and Release, 9 new tests, zero skips or failures). Lint: 0 errors and 6 existing warnings. Fixed test scaffolding issues on two preliminary runs (Room close helper and optional index array in archived JSON). One Kotlin warning remains in the test fixture's parent-directory lookup; it uses the configured Gradle path and both migration fixtures ran.
- Q4 follow-up: a manual request over an automatic session and an explicit automatic request over a manual session perform no insert or source change, even in a mixed batch. Cross-repository calls share the Room transaction boundary, and any preexisting causes are ordered by start time then session ID for a stable already-active result. The same full offline Gradle command passed in 2m51s, 86/86 in both variants, zero skips or failures, lint 0 errors/6 baseline warnings.
- Not verified or claimed: live UI use, boot delivery, foreground detection, enforcement, and Android emulator/device behavior. The original T111 receiver entry remains in the manifest; T142 routes it to the replacement storage. Test databases are synthetic and disposable; no owner data or device was opened.

**Integration check (2026-12-17).** The integration agent independently replayed the seven migration statements against the exported v3 DDL in memory. All six legacy tables were unchanged, six new tables were empty, and SQLite column, foreign-key and index metadata agreed with a fresh v4 schema. Independent review cleared the Q4 cross-source duplicate fix. The integration agent also counted the final test XML (86 passed per variant, no skips or failures).

**Delegated acceptance (2026-12-17).** The integration agent provisionally accepted T140 under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting). Independent review of the [T142](T142-adopt-profile-composition-in-android-app-enforcement.md) handoff at `8339a1f` cleared the remaining Scope item 4. The activity command adapter, default-exception guard, service and existing recovery receiver use the same profile repository; no application route writes the legacy singleton. The offline Gradle `testDebugUnitTest build` run on combined Android tree `4f7bdf770fa5515b5c59ee4eb4c344ff0e80b08c` passed 125 tests per variant, including restart, mixed-profile and protected-session checks, with no failures or skips. This accepts the storage and single-source replacement, not device or emulator behavior, T141/T142 completion, automatic launch or a release.
