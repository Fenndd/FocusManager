---
id: T093
title: Implement the Android trigger runtime and shared-vector tests
milestone: M6
status: partial
depends_on: ["T088", "T089", "T090", "T009", "T030", "T031", "T149", "T150"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/triggers/data/**", "src/Android/app/src/test/java/com/focusmanager/android/triggers/data/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/ProfileStorageMigrationTest.kt", "src/Android/app/schemas/com.focusmanager.android.data.FocusManagerDatabase/9.json", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileDao.kt", "src/Android/app/src/main/java/com/focusmanager/android/profiles/data/ProfileRepository.kt", "src/Android/app/src/test/java/com/focusmanager/android/profiles/data/TimedManualProfileTest.kt", "src/Android/app/src/main/java/com/focusmanager/android/triggers/core/SessionTimerEngine.kt", "src/Android/app/src/main/java/com/focusmanager/android/triggers/core/SessionTimerModels.kt", "src/Android/app/src/test/java/com/focusmanager/android/triggers/TimerOwnershipRaceTest.kt", "src/Android/app/src/main/java/com/focusmanager/android/FocusManagerApplication.kt", "src/Android/app/src/main/java/com/focusmanager/android/service/FocusSessionService.kt", "src/Android/app/src/main/java/com/focusmanager/android/triggers/core/ForegroundTimerChecks.kt", "src/Android/app/src/test/java/com/focusmanager/android/triggers/ForegroundTimerChecksTest.kt", "tasks/T093-*"]
---

# T093 — Implement the Android trigger runtime and shared-vector tests

## Goal

Implement in Kotlin the Android equivalents of the shared trigger logic — protected clock, timed sessions, schedules, combination, daily time budgets and launch counts — with Room persistence and alarms/foreground-service integration, verified against the same JSON vectors as the C# implementation.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`–`TRG-004`, `TRG-006`; all answered `TRG-Q1`–`TRG-Q11`), [protection.md](../docs/spec/protection.md) (`PROT-010`), [study-mode.md](../docs/spec/study-mode.md) (`SM-001`, `SM-002`)
- [android.md](../docs/spec/platforms/android.md) (`AND-001`, `AND-006`, `AND-007`; mechanism table), [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (Proposed; foreground service, boot recovery), owner decisions [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (policy compliance; emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)) and [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost)
- Vectors from [T088](T088-implement-shared-protected-clock-and-session-timers.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md); [test-vectors README](../test-vectors/README.md) (Kotlin consumer rules)
- [T009](T009-bootstrap-android-projects.md) (project skeleton, Room), [T030](T030-research-android-advanced-capabilities.md) (usage/launch research), [T031](T031-plan-android-enforcement.md) (Android session runtime children)

## Scope

Dependency scheduling (S81): all declared providers are now accepted as implemented. The remaining platform checks are owner QA, not prerequisites for source work. This does not certify native behavior, grant access to data or change the allowed paths, privacy requirements, or outstanding implementation below.


First slice authorized after the integrated T150 vectors: the framework-free protected-clock port,
elapsed timer engine and in-place JUnit loader for `trigger-timers.json`. The existing T009 Gradle
test-vector property is reused. T089/T149 preserve evidence gaps outside this slice; this work
does not consume their pending native/platform validation. The rest of the original scope and
acceptance criteria remain open. Any follow-up restores or assigns its own path area before
writing. T102 may consume only the verified clock and vector loader; visible protection waits
must not inherit the session timer's trusted-reboot credit rule.

Second slice on the accepted T150 vectors: pure weekly schedule evaluation and protected
in-process occurrence state, Wi-Fi matching, and activation combination with an injected session port.
T089's minimum-build native check and T149's host counters are not used. The verified timer/clock and
vector loader interfaces are frozen for T102. Budgets/launch counts, Room, alarms, adapters, and all
emulator/runtime verification remain open. This does not remove any original acceptance criterion.

Third slice on integrated T149/T150: pure foreground budget and launch-limit engines,
device-date attribution, injected local-ledger contracts, target-only status, and the final
budget/launch vector suites. T149's deferred native captures and Android T094's measurement
adapters are not consumed. First- and second-slice clock, loader and core APIs are frozen;
no Room, OS adapter, Gradle, permission or live application changes are included.

Fourth slice on the verified v7 database layout in 09d2fef: add only local timed-session
checkpoints through an additive Room migration. The existing timer engine, clock and
vectors stay unchanged. No statistics or protection data is consumed, no direct dependency
on T107 is added, and the deferred T089/T149 native checks are not used. Verify migration
from the exported v7 schema and reconstruction with synthetic clock readings. This does not
connect a runtime consumer, choose a clock/boot source, or add schedule, alarm or service behavior.

Fifth slice on the verified v8 database in 7b5b487: add only local Room storage for the
existing target coverage, launch counts and immutable admission receipts. No prior
Android database has a legacy limit pool; the legacy read ports report Missing on
this platform, with no reinterpretation of statistics or profile data. The frozen
ledger and engine ports, vectors, runtime and timer tables stay unchanged. This
slice does not consume any deferred Android capture or native T089/T149 checks.

S86 adds a bounded repository/DAO binding for an explicit timed Normal manual session and its checkpoint without mounting a command or changing schema. T140 profile storage is reused, not replaced.

S89 adds an unmounted reconciliation port restricted to bound timers for sole Normal manual owners. It handles expected detachment/expiry refusal in the timer engine; no general composed-reason, UI, alarm or service adoption is authorized by this slice.

S92 mounts the narrowed S89 reconciler only inside the already-running focus foreground service. It adds no product timed-session start and no platform wake/boot routing; general trigger composition is still separate.

In scope:
1. Gradle configuration that lets JUnit unit tests read the shared `test-vectors/trigger-*.json` files without copying them; Kotlin loaders for the T088–T090 suites.
2. Kotlin protected clock backed by Android clocks: identify and measure which elapsed-time source advances in deep sleep and which value identifies a boot, then implement the `TRG-Q1` policy; record the findings with API levels.
3. Kotlin ports of the timer engine, schedule evaluator, trigger combiner and the budget/launch engines, behaving identically on every shared vector (including the answered `TRG-Q3`–`TRG-Q11` rules), with Room tables for local-only timer/counter state registered in the existing database.
4. Runtime integration: scheduling of schedule transitions and timer expiry with the platform alarm facilities, recovery after process death, reboot (`BOOT_COMPLETED`) and Doze, and re-evaluation after time or time-zone change broadcasts; the exact-alarm permission and fallback behavior are determined by test and recorded. Session start/end goes through the T031 Android session runtime.
5. Document the verified behavior in `android.md`.

Out of scope: usage/launch measurement, Wi-Fi and geofence adapters (T094), editors (T095), emergency-exit timers (T034 children consume this clock), cloud sync, iOS, Linux. `triggers.md` platform status lines are updated by the orchestrator at integration.

## Acceptance Criteria

1. Every case in the three shared vector families runs in JUnit and passes; the Kotlin loaders fail the build if a vector file is missing or has an unknown `version`.
2. On an API 26, an API 29 and an API 36 emulator, a 30-minute timed session survives `am force-stop`-style process death and a reboot with the outcome required by the answered `TRG-Q1`, and moving the emulator clock backward/forward does not change its expiry.
3. A schedule window starts and ends on the emulator at the vector-defined instants, including after Doze and after a time-zone change; behavior when exact alarms are denied is recorded and shown as degraded rather than silently late.
4. Room state is not part of any synchronized document and the project builds with no new permission beyond those listed in the task Result.
5. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): the physical-device evidence required by K2 (device model, Android version). Emulator results complete this task's acceptance.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (needs the Android SDK and JDK 17/21; command from `AGENTS.md`).
- Emulator procedures for criteria 2, 3 and 5 (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): instrumentation test commands do not exist yet; record the exact `adb`/Gradle commands used.
- Compare Kotlin results with the C# suites by running both on the same vector files.

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Use P1 C3.1 for overnight, overlap, all-day and skipped/repeated hours. Size guard: if the Kotlin ports plus the alarm/recovery measurements do not fit one session, report the split (ports versus runtime integration) to the orchestrator for new IDs rather than dropping a vector family.

Wait for accepted T088–T090 and final vectors.

## Result

**Partial: protected clock and elapsed timer slice.** Implemented the Kotlin clock port, local
state and store contracts, elapsed timer engine, injected expiry port, and the reusable
versioned JUnit vector loader. No API initializes a real device clock or chooses whether a
device wall clock is trusted. The owner-approved C1/C2 rules use suspend-inclusive
monotonic credit within a verified boot. On lost continuity only two trusted wall readings
can supply downtime; an explicit boot-ID change overrides an engine-owned checkpoint.
Unverified time never reduces the remaining duration. The whole-duration cap, pause,
shorten, and protection-level requirements match the T088 vectors.

The single engine serializes store operations. It saves expiry before delivering it, calls the
listener outside the lock, retries a failed delivery and acknowledges by generation without
resurrecting or acknowledging a replacement. The real session consumer must also match that
generation before ending a session. The model is device-local, with no references from sync
contracts. No Room store was added in this slice.

1. **Partially verified.** All 21 cases and all 217 steps in the version 1
   `trigger-timers.json` run with the scripted clock and in-memory store, including fake
   reboot/process reconstruction, corrupt/newer/missing stored rows and expiry reporting.
   The loader rejects missing files, missing/unknown/coerced versions, unexpected suites or
   group sets, and empty/duplicate case IDs; unknown timer operations fail. Both Android
   variants also ran nine focused engine tests and five loader tests. The timer vector file's
   SHA-256 was `a92e7c09e6d53500207dd0fa295b748f35e26f2ad17aff0d8392f087a8918634`;
   it is unchanged from the C# vector input covered by the accepted T150 shared run on this base.
   Other vector families were not part of this first run; see the second slice below.
2. **Not verified on Android.** Fake samples cover suspend, wall shifts, reboot and clock trust at
   the domain boundary. Android elapsed clock, boot discrimination, deep sleep, 30-minute
   sessions and real process death/recovery on API 26, 29 and 36 are not measured.
3. **Not verified.** No alarm/Doze, time-zone broadcast, permission/fallback or runtime
   integration was implemented or exercised.
4. **Build and locality verified for this slice only.** No Android/AndroidX imports in
   `triggers/core`, no Room/sync contract, manifest or Gradle delta, no live permissions added.
   Durable Android timer/counter state remains open.
5. Physical checks remain in T156; no device, VM or AVD was created or used.

Checks from `src/Android`: `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
passed in 3m43s. Debug and Release each passed 114 tests (15 focused T093), with zero failed,
errored or skipped tests. Android lint passed with no errors. Exact tested tree:
`14b7c31b06e2643e255ffb530e5d61f4fe11a659`; only this task Result and status were updated
after testing. `git diff --check` passed. Independent review/acceptance applies to this slice
only; full T093 cannot be closed with any of the above checks pending.

The integration agent provisionally accepted this reviewed input boundary on 2026-12-17 under [S24](../docs/spec/decisions.md#s24-t093-timer-and-vector-boundary), not the full task. The tested [T102](T102-implement-android-protection-domain-logic.md) input consists of the clock interface and the loader only. Author revision `2cb9ddc` had no unresolved review finding for this increment.


### Second slice: schedule, network and activation combination

**Partial.** Ported the final T150 schedule, Wi-Fi and combination rules as Kotlin domain
code. The evaluator gets the device zone from an injected provider; no profile zone or
system zone is read implicitly. Weekly windows unite overlaps/touches in instant order.
A skipped boundary resolves at the actual zone transition and an ambiguous boundary
at its first instant; the default gap-shifting behavior is not used. An in-process
run uses protected elapsed time rather than later wall/zone changes. A fractional
positive tail rounds up at the millisecond boundary. Real process/boot continuity,
alarm delivery, and persisted occurrence suppression still need the Android runtime.

Wi-Fi distinguishes confirmed non-Wi-Fi/known non-match from unreadable observations,
keeps the original finite grace, repeats the terminal state if delivery is missed,
and uses a distinct occurrence for a genuine reconnection. The combiner only lets
unknown network evidence retain a preexisting non-normal session reason with matching
lineage; it cannot start one, give an old reason a new deadline, or revive a failed
start. Mixed reasons and reports from individual profiles stay independent. The session
port in this slice is synthetic; a real adapter must not report success before a
committed, authorized transition, and must enforce the strict-start and exit gates.
Budget and launch kinds still cannot start or hold profile sessions.

Verified from exact staged tree `e8cd82ff7c3dc48227a2647526fa46425fe6d141` on
integrated base `f9ca092` with the same bounded offline Gradle command above. The
complete build and Android lint succeeded in 3m48s. Debug and Release each passed
128 tests, with no failures, errors or skips; 14 new tests for this slice and 15
from the first slice passed in each variant. Lint reported zero errors and eight
warnings. Only this task record changed after verification.

- T150 `trigger-schedule.json`: all 32 cases, 162 steps.
- T150 `trigger-network.json`: all 16 cases, 106 steps.
- T150 `trigger-combination.json`: all 26 cases, 105 steps; every case is replayed
  as written, reversed, rotated and with six deterministic shuffles, as in the C#
  test modes. The Kotlin RNG need not make the same permutations as .NET. Totals
  for this slice: 74 unique scenarios/373 distinct scripted steps; with repetitions,
  282 scenario executions/1,213 step executions per Android variant.
- Eleven focused tests additionally cover half-hour DST gaps, missing wall evidence,
  boot/zone changes, submillisecond rounding, finite grace at all three non-normal
  levels, missed delivery and explicit epoch mismatch, a distinct remaining reason,
  failed activation/removal and retry, target-only/duplicate reports and concurrent
  admission.

No Kotlin budget or launch-count engine, Android Wi-Fi/zone/clock adapter, Room,
alarms, services, permission, application binding, emulator, physical device or
Windows native validation was added or asserted. Remaining acceptance criteria and
vector families stay open. The accepted clock and loader from the first slice were
not modified.


### Third slice: foreground budgets and launch admissions

**Pure-vector coverage verified; T093 still partial.** The Kotlin engines capture
foreground time and deliberate application admissions even with no configured
limit, then evaluate the current rule against target/date history rather than
owning or resetting that history. Typed app/site identities are distinct. Usage
requires valid same-boot monotonic readings and captured wall/zone evidence. The
calendar splits geometry at device-date boundaries without substituting wall
duration for measured time; a replay cannot reassign an already recorded span to
a later date or zone. Groups union same-boot, same-date foreground coverage.

An admission is identified by its immutable UUID, target and capture date, never
by timestamps or the current rule. An unknown or contradictory stored receipt
cannot authorize an admission, replay a different UUID, or mutate history. A
verified denial is recorded independently of admitted launches; it can proceed
while an earlier unverified admission is stalled, without spending that allowance.
Legacy unbound pools are preserved, not redistributed, ignored as zero or
double-counted. Exact history can establish a lower bound for denial. The
transaction port models atomic receipt, counter and coverage writes; retained
work is retried after failure in the same engine. Fake committed state survives
engine reconstruction, not a real Android process or Room database. A real
adopter needs one ordered capture/admission stream or durable ordering across
multiple consumers; the transaction alone provides deduplication, not global FIFO.

Reports identify only the affected targets, never start a profile session, and
distinguish unavailable from known-clear or exhausted. No first/second-slice
code, vectors, Gradle, Room or Android runtime wiring was changed.

- `trigger-budgets.json` v1: all 28 cases and 233 steps, SHA-256
  `1a02f8111526640bb5cb0869743ffd8dc462220375aea0784208b9f1be939734`.
- `trigger-launches.json` v1: all 10 cases and 70 steps, SHA-256
  `9675e96c8d17e5df9788b40f3838af4c82b5b7cb4f0c8f0fef596c36db90b53d`.
- Eighteen focused tests additionally verify no-limit capture, typed target
  separation, midnight/date provenance and replay, incomparable observations,
  atomic failure with empty-port recovery, matching/foreign/malformed receipts,
  nil identity and missing capture evidence, legacy ambiguity, independent
  proven denials, and cross-handle receipt deduplication.
- The same single-worker offline Gradle command above succeeded in 3m30s on
  exact tested tree `f6d67d44cd98db99cc191a3aa0a15d1f18136531` (base
  `b956615`). Debug and Release each passed 159 tests, including 20 from this
  slice and 49 from all three T093 slices, with zero failures, errors, or skips.
  Lint reported zero errors and six warnings. Only this task status and Result
  changed after testing; `git diff --check` is clean.
- Across the six shared trigger files, all 133 unique cases and 893 scripted
  steps now run in Kotlin (combination replay variations are additional).
  This completes the pure portion of criterion 1, not actual Android runtime
  acceptance. Native protected-clock/boot and usage/capture evidence, Room,
  services, alarms, Doze, permission/fallback behavior and the API 26/29/36
  emulator matrix remain unverified. Physical-device verification stays in T156.

The integration agent compared this reviewed pin (`8ecc52e`) against the passing
C# Core TRX from `721137e`. All 133 base trigger case IDs matched across the six
unchanged vector files (unique prefixes for truncated report names); neither
Shared source nor its tests changed between the runs. This compares both ports
against the same expectations, not live Android timings or platform behavior.

### Fourth slice: device-local Room timer checkpoints

**Partial.** Added the `session_timers` table and Room migration 7→8, with no backfill
from existing sessions. The exported v8 schema has all 21 unchanged prior entities
and one additional local table. The store persists timer ID/generation, phase,
duration/consumed time, expiry acknowledgement and optional checkpoint readings,
keeping the exact wall instant and its supplied trust flag. It does not choose a clock
or establish trust. There is no session, service, permission, manifest or sync wiring.

SQL projection checks SQLite types before Room reads them. Unknown newer versions and
malformed records remain distinguishable from a missing row. They are unavailable
to the existing timer engine, not silently reset or credited. Saving refuses unreadable
records and a different generation under the same ID; only an explicit owner-engine
delete removes a record. This storage contract does not establish process ownership
or give a recovered record authority to activate or end a live session.

- Verified on exact tested tree `2fc7518592a35ba59bb2a5f6dfbe9d5f054f2ced` (base
  `09d2fef7d8054904b47e274dcca51993e202048a`, Android tree
  `46aaea703ec129340234b0041fe3739f2a31b0d8`) with the bounded offline Gradle command
  above. Build and lint passed in 4m03s. Debug and Release each passed 459 tests
  (no failures, errors or skips); lint reported zero errors and six warnings.
  Only this task Result changed after testing.
- Six new tests in each variant cover the real Room file close/reopen with synthetic
  clocks, exact field round-trip, same-boot credit, no credit for unverified reboot
  or missing boot evidence, trusted cross-boot recovery, durable expiry retry and
  acknowledgement, stale generations, malformed/future rows, and migration from the
  exported v7 schema with all 21 product table definitions and fixture rows unchanged.
  The migration uses the normal production builder. The existing shared vector suites
  are unchanged and still execute separately; they are not all replayed through Room.
- The initial Debug run had one failed host fixture out of 459. Windows Robolectric's
  legacy SQLite shadow returned `SQLITE_CANTOPEN` during `PRAGMA journal_mode=WAL`.
  File-reopen fixtures now use test-only Room `TRUNCATE` and a shorter fixture name;
  no assertions, production journal settings or migration checks were changed.
  Neither default-WAL reopen behavior on an Android device nor process recovery on
  a device is verified. Full log and initial failed XML: `.agent-local/t093-timer-store/`.

The first three slices and prior checks are unchanged. Schedule/counter Room
persistence, Android time/boot adapters and runtime wiring, real process death,
alarms/Doze and API 26/29/36 checks remain open. No emulator or physical device was used.

### Fifth slice: device-local Room limit ledger

**Partial.** Added the v8→v9 migration and an Android adapter for the frozen
`LimitLedgerStore` port. The three empty local tables retain typed target coverage,
application launch/denial counts, and immutable UUID receipts. Device dates use
validated epoch days; coverage keeps its original date and boot with exact
half-open elapsed geometry. A replay cannot move existing time into another day.
Contradictory overlaps across dates are unreadable even for a day-specific read,
and a stale update cannot overwrite overlapping geometry outside its input set.
Unreadable and newer-version rows retain their raw values.

One synchronous Room transaction owns each callback, including changes to coverage,
counters, and receipts; exceptions roll the step back. The bounded acquisition
backoff only handles a typed SQLite lock before the callback starts. It yields to
another writer and observes cancellation. It does not replay a callback or retry
a mid-transaction or ambiguous commit failure. Android has no prior limit ledger;
legacy reads report missing rather than reusing statistics, profiles or default
values. No timer, statistics, manifest, sync contract, vector, permission or
runtime entry point was changed.

- On exact tested tree `baf9b0e5b4794ca4adb19b270bed3c383d922d56` (base
  `7b5b487745c378c07f5711880b2521e5be069c9d`, Android tree
  `b58c53b795cc5cd3611ea416974809476918b36b`), the same bounded offline Gradle
  command above passed in 4m46s. Debug and Release each passed 497 tests, with no
  failures, errors or skips. Lint reported zero errors and six warnings.
  Only this task Result changed after testing.
- The eight new tests include seven Room fixture tests and one direct v8 migration
  test using the normal production builder. They verify real host database file
  reopen, unchanged capture-day and target provenance, full-width values, two
  handles racing an admission or receipt, rollback when a receipt conflicts or
  the callback fails, and keeping corrupt/future/stale state unchanged. Synthetic
  reopen fixtures use test-only TRUNCATE mode. The exported schema and migration
  preserve all 22 old entities and fixture rows, including a timer checkpoint;
  fresh and migrated DDL match. The existing vector suites run separately.
- The first Debug attempt failed 1 of 496 in the concurrent fixture:
  Windows Robolectric legacy SQLite raised `SQLITE_BUSY` at `BEGIN EXCLUSIVE`.
  The retry revision kept the same concurrent assertions and adds a failed
  callback test that must run exactly once and roll back. The passing run does
  not prove which acquisition retry paths fired or how native Android contenders
  behave. The log and failed XML are in `.agent-local/t093-limit-ledger/`.
- Kotlin reported eight distinct future compiler compatibility warnings for
  inferring heterogeneous SQL-bind array element types in the new source/test.
  The currently configured compiler and both test suites passed; these are not
  Android lint errors.

No Android capture, schedule persistence, alarm, service, permission, blocking,
or device clock was tested or enabled. The native/runtime acceptance checks and
the API 26/29/36 emulator matrix remain open. No emulator or physical device was used.

**Retained time-budget replay correction (2026-12-18).** On a reopened
synthetic Room fixture, an unreadable overlap from another date can no longer
mask exhaustion already proven by the readable current-day union. One
millisecond short and an unreadable current member remain Unavailable.
Repeated retained intervals do not rewrite the unknown row or increase
already-counted time. Eight Room ledger cases and seven Kotlin budget-safety
cases passed in [S73](../docs/spec/decisions.md#s73-check-android-detection-grants-and-retained-budget-replay).
No limit-ledger schema change, actual measurement, native enforcement,
default-WAL behavior or device/reboot verification is implied.

### Android clock inputs (S83)

`AndroidProtectedClock` supplies elapsed realtime, a boot identity when known and an explicitly untrusted wall reading. Startup consumes only its existing numeric boot claim. Four direct synthetic JVM cases passed; the changed startup Robolectric test, full Android build and device checks did not run for this slice. No session timer, expiry, alarm or checkpoint transition is mounted by this change. Keep T093 partial; see [S83](../docs/spec/decisions.md#s83-android-time-evidence-stays-separate-from-protected-timer-actions).

### Timed manual session binding in storage (S86)

A timed Normal manual session and its generation-keyed checkpoint now have an atomic repository entry point and checked early-End/expiry storage operations. Existing public session IDs, the manual source, and schema are unchanged. Direct Kotlin/JUnit passed three pure binder cases. The five added Room/Robolectric cases, Android compile and native checks did not run. The new start and expiry entry points have no production caller; the scheduler, safe coordination with concurrent timer writes and retention of independently active reasons still need implementation. T093 remains partial; see [S86](../docs/spec/decisions.md#s86-bind-android-timed-manual-starts-in-storage-before-mounting-expiry).

### Bound-only timer reconciliation (S89)

The unmounted port reconciles persisted timers for a current sole Normal manual owner and defers when any other raw cause exists. Ownership is checked again on persist/expiry, a detached timer cannot produce stale success, and refused expiry remains unacknowledged. Four direct pure Kotlin/JUnit tests passed. The added Room/Robolectric case and Android build/runtime were not run; the pure test path did not compile the Room DAO. Timed commands, actual expiry delivery, alarms, device recovery and general composed reasons still remain. T093 stays partial; see [S89](../docs/spec/decisions.md#s89-restrict-android-timer-reconciliation-to-its-sole-manual-owner).

### Existing foreground service integration (S92)

One process-owned reconciler now has a service caller after foreground entry. The job checks only bound, eligible Normal manual timers and does not start the service or create sessions. Bounded coroutine delays are opportunities to read elapsed time again, not platform alarms. Four direct pure tests and a separate host SQLite wake projection fixture passed; no Android build, generated Room Flow or foreground service/device was run. There is no proof of sleep, Doze, process death or reboot delivery. Timed start and general runtime composition remain open; see [S92](../docs/spec/decisions.md#s92-run-android-manual-timer-reconciliation-only-in-the-existing-foreground-service).

### Worker health and exact-bound timer observation (S94)

Health of the already-foreground worker now uses a process-local lease. The internal status read on the existing runtime samples only the requested manual-session identity and generation without making writes or announcing a completed end. Six worker and four status projection tests passed in separate pure JVM slices; the combined delegate, Room adapter and Android service were not run. No UI, timed creation command or platform wake is mounted. See [S94](../docs/spec/decisions.md#s94-separate-android-timer-worker-health-from-the-status-of-an-exact-timer).

### Best-effort timer preparation on existing recovery (S98)

Existing startup recovery now offers one owned manual timer check before re-reading the remaining active set. The optional wait is capped at 400 ms, not the whole recovery call. Six startup and six existing worker tests passed in a direct Kotlin/JUnit run; no native Room, receiver or service behavior was verified. Timed start, general composition and reliable platform wake remain open. See [S98](../docs/spec/decisions.md#s98-prepare-existing-android-manual-timers-within-startup-recovery).

### Best-effort elapsed wake for a bound manual timer (S100)

A validated committed checkpoint can request one private inexact elapsed wake; its delivery only asks the same process-owned reconciler to recheck authority and cannot start a service. Manual End rechecks the alarm after commit. Four new alarm cases and 12 focused regressions passed in a direct Kotlin/JUnit run; no Android compile, Room, AlarmManager, broadcast, service or device behavior was run. No exact permission or mounted timed-start command is introduced, and native wake and recovery remain unverified. See [S100](../docs/spec/decisions.md#s100-request-one-inexact-android-wake-for-an-owned-manual-timer).

### Room v10 schedule definitions without live activation (S101)

The additive v9-to-v10 definition schema preserves 25 entities and adds two empty, linked tables. Guarded Normal-profile writes require the expected revision and an inactive profile. A revision-bound evaluator reports candidate observations only; no session action or automatic activation can consume them here. Focused KSP schema generation and four pure Kotlin/JUnit cases passed. The added Room migration/repository tests, full Android build and live schedule delivery were not run. See [S101](../docs/spec/decisions.md#s101-store-revision-bound-android-profile-schedule-definitions-in-room-v10).

### Room v11 finite schedule participation (S102)

An exact existing Normal untimed manual or auto-start session can carry a finite schedule reason without a replacement UUID. Same-boot elapsed evidence governs the lease; completion detaches only the schedule reason. A confirmed ordinary early End suppresses the same occurrence. An unreadable claim cannot generate schedule authority or trap the original session. Generated schema v11 adds two tables without changing the prior 27. Targeted KSP, four pure JVM cases and five host SQLite checks passed; the added native Room cases, full build and runtime were not run. Nothing here mounts automatic activation. See [S102](../docs/spec/decisions.md#s102-persist-finite-schedule-participation-on-an-existing-android-session).

### Unmounted schedule-only session authority (S103)

Private repository commands can atomically store one exact eligible schedule-only session and its claim, validate the original occurrence and elapsed boot, and close or suppress that exact occurrence without using the legacy session commands. This is not a production scheduler; no active-set, boot, foreground or UI path exposes these rows yet. Six pure admission/clock cases passed; Room fixtures and native integration did not run. C4 recovery and production activation remain open. See [S103](../docs/spec/decisions.md#s103-prepare-an-unmounted-android-schedule-only-session-authority).

### Resumed-entry finite Normal schedule mount (S104)

A resumed Android activity can revalidate an existing finite schedule or admit an eligible stored schedule for the current boot, after ordinary recovery has requested its service. A verified schedule gets the same service route; an unverified claim does not enforce and can be ended when its stored authority is readable. No new admission while the activity remains continuously visible, background calendar wake, or new schedule/clock settings are mounted. Targeted Kotlin debug compilation with KSP and five independent clock-only JVM cases passed. Room/runtime fixtures, full Android build and native delivery were not run. T093 remains partial. See [S104](../docs/spec/decisions.md#s104-mount-verified-finite-normal-schedules-on-resumed-android-entry).

### Calendar boundaries during the resumed visit (S105)

The resumed-only planner carries a boundary crossed during its first pass and rechecks finite schedule authority. Available wall/zone events wake only the in-process observer. Seven pure boundary cases passed; Android compile, Room, lifecycle, broadcast and native delivery were not run. Background calendar wake is not implemented. See [S105](../docs/spec/decisions.md#s105-recheck-finite-android-calendar-boundaries-while-resumed).

### Pure Android DST continuity correction (S106)

Recurring wall-week coverage distinguishes a genuinely continuous schedule from one whose local break is skipped by a DST transition. One regression failed before the fix and all seven direct JVM cases pass after it. The finite lease size gate and native runtime are unchanged. See [S106](../docs/spec/decisions.md#s106-determine-android-schedule-continuity-from-recurring-local-coverage).

### Mounted participation on an existing ordinary session (S111)

Visible admission can attach a finite scheduled reason to an exact existing eligible ordinary Normal UUID, and resumed or existing-foreground work can maintain that same lease. This does not start enforcement independently or end the ordinary session on expiry. Early End still suppresses only the confirmed occurrence. Ten pure Kotlin/JUnit checks passed; the added Room test and native integration did not run. See [S111](../docs/spec/decisions.md#s111-maintain-a-finite-schedule-reason-on-an-ordinary-android-session).

### Private finite schedule expiry wake (S117)

An inexact elapsed wake rechecks already-owned same-boot schedule-only leases; it does not start sessions or restore enforcement. The foreground service's final empty check waits for durable closure and can retry a later authoritative empty observation. Eleven JVM helper cases passed and the production Kotlin source compiled offline. Room and native alarm/device checks remain deferred. See [S117](../docs/spec/decisions.md#s117-reconcile-existing-finite-android-schedule-expiry-on-a-private-wake).

### Status for an existing finite schedule expiry (S120)

The existing T141 card distinguishes a matching best-effort background expiry request from an unconfirmed request, without promising timely delivery or introducing the T095 trigger editor. Twelve direct JVM cases passed and the exact Android production Kotlin source compiled offline; native rendering, Room and alarm delivery remain deferred. See [S120](../docs/spec/decisions.md#s120-show-uncertainty-of-the-android-background-expiry-request-on-its-existing-card).

### Internal Normal timer extension (S122)

The runtime has a generation-bound Extend command for an already active standalone Normal manual timer. It samples elapsed time before the deadline and then requires the exact durable owner and old checkpoint before saving. Only successful writes request the existing best-effort alarm refresh. Seven direct Kotlin checks passed; no production caller, Android compilation, Room fixture or device run. See [S122](../docs/spec/decisions.md#s122-bind-internal-android-normal-timer-extension-to-the-current-generation).

### Long finite schedule-only window with proven bounds (S123)

When a skipped civil-time gap joins two weeks, witnessed gaps on both sides allow a bounded standalone Normal schedule to keep its exact start and end under the separate V2 lease codec. This does not widen ordinary participation or manual timer limits. Twenty direct JVM cases passed; the authored Room V2 End fixture and Android compilation/device handling were not run. See [S123](../docs/spec/decisions.md#s123-keep-a-witnessed-long-finite-android-schedule-only-window).

### Next planned slice

- Before starting, check whether an exact internal T093 timed-start command already exists or was assigned.
- Use the existing `ProfileRepository.startNormalTimedProfile` atomic Normal-only storage path, return the committed session identity and timer generation, and request the existing best-effort recheck only after confirmed commit.
- Do not equate persistence with a running foreground service or introduce a background start; no production UI route is authorized by that slice. T095 still depends on T093/T094/T032, and no device or native acceptance is implied by source slices.
