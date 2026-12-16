---
id: T088
title: Implement the shared protected clock and timed session timers
milestone: M6
status: done
depends_on: ["T003", "T021", "T022", "T029"]
area: ["src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "src/Shared/FocusManager.Core/Time/**", "src/Shared/FocusManager.Core/Triggers/Timers/**", "src/Shared/FocusManager.Persistence.Sqlite/Triggers/Timers/**", "tests/Shared/FocusManager.Core.Tests/Time/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Timers/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Timers/**", "test-vectors/trigger-timers.json", "test-vectors/README.md", "docs/spec/triggers.md", "tasks/T088-*"]
---

# T088 — Implement the shared protected clock and timed session timers

## Goal

Provide the shared C# protected-time port, a timed-session timer whose expiry cannot be shortened by changing the system clock, durable local timer state, an adjustable fake clock, and scripted-clock test vectors that the Android implementation also runs.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`; questions `TRG-Q1`, `TRG-Q2`)
- [protection.md](../docs/spec/protection.md) (`PROT-010`; `PROT-005`/`PROT-006` consumers), [study-mode.md](../docs/spec/study-mode.md) (`SM-001`, `SM-002`)
- [Owner decision F6](../docs/spec/decisions.md) (section F, "Changing device time as a bypass") (unadjustable time) and [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) (local timers work offline)
- [Profile data model](../docs/architecture/profile-data-model-and-sync.md) (monotonic timer state is device-local, never synchronized; `ManualTriggerConfig`, `ActiveLocalSession.plannedEndAtUtc`)
- [T003](T003-extract-study-mode-orchestration-to-shared.md) (shared session controller), [T029](T029-migrate-whitelists-to-profiles.md) (SQLite migration mechanism), [T021](T021-define-profile-data-model.md), [T022](T022-add-shared-test-vectors.md) (vector loader pattern), [ADR-0005](../docs/architecture/decisions/0005-native-stack-per-platform.md)

## Scope

On 2026-12-14 the owner authorized continuation on verified review dependencies including T029 (292dd9e). The migration list is now in scope. Partial T003 and T022 supply the controller boundary and vector pattern only. Their isolated Windows lifecycle and deferred Linux checks are not needed for fake-clock tests.

In scope:
1. Define in `FocusManager.Core` (BCL only, no OS APIs) a protected-time port: a monotonic reading, a boot/epoch identifier that changes on reboot, a wall-clock UTC reading, and an indication of which sources are available. Platform implementations belong to T091 and T093.
2. Implement a timer engine for timed manual sessions: start with a duration, remaining/expiry computed from the protected reading rather than wall-clock arithmetic, single expiry notification, recovery from persisted state after restart or reboot following the answered `TRG-Q1` policy, and extension/pause rules following the answered `TRG-Q2`. Expiry is reported through an injected port; this task does not change `Session/**` or end sessions itself.
3. Add an adjustable fake clock to the test project: advance monotonic time, set the wall clock backward or forward, simulate suspend, simulate reboot (new boot identifier, monotonic restart), and simulate a daylight-saving wall-clock shift.
4. Implement a durable local-only SQLite store for timer state under `Persistence.Sqlite`, registered through T029's migration mechanism. Confirm the area against T029's actual layout before the task becomes `ready`.
5. Add `test-vectors/trigger-timers.json` (scripted-clock steps with expected remaining time/expiry), document its format and consumers in `test-vectors/README.md`, and run it from a C# loader test. The same file is consumed by T093.
6. Record the answered `TRG-Q1`/`TRG-Q2` text in `docs/spec/triggers.md` before coding; update its `TRG-001` statements only when platform behavior changes are verified.

Out of scope: Windows/Android clock implementations (T091, T093), schedule, budget and combination logic (T089, T090), emergency-exit and friction-wait timers (T034 children consume this port), UI, synchronization of timer state, any Linux adapter (deferred under J1).

## Acceptance Criteria

1. With the fake clock, setting the wall clock backward and forward by minutes, hours and days while a timer runs leaves the remaining time and expiry unchanged (`PROT-010`); no code path computes remaining time from `plannedEndAtUtc` or other wall-clock timestamps.
2. Vector cases cover at least wall-clock back/forward, daylight-saving shift, suspend, reboot with a new boot identifier following the owner's `TRG-Q1` answer, repeated restarts, a timer expiring while the process was down (reported exactly once on recovery), and zero/negative/over-maximum durations; all pass in C#.
3. Timer state survives a simulated process restart through the SQLite store with the same results; a corrupt, missing or newer-version row yields a defined safe outcome recorded in the vector set rather than an exception or a silent reset.
4. Timer state is local-only: no type from the synchronized document model references it, and `FocusManager.Core` gains no platform API or package reference.
5. `test-vectors/README.md` lists the new suite and its format, and `docs/spec/triggers.md` contains the owner's `TRG-Q1`/`TRG-Q2` answers.

## Checks

- `dotnet test FocusManager.Shared.slnf` (includes the vector loader, timer and SQLite store tests).
- `node -e "JSON.parse(require('fs').readFileSync('test-vectors/trigger-timers.json','utf8'))"` parses the vector file.
- Inspect `src/Shared/FocusManager.Core/FocusManager.Core.csproj` and the diff for platform references; compare `triggers.md` and the README with the implemented behavior.
- Linux execution and real clock/reboot behavior are not verified here; they belong to T091/T093 and the J1 hold.

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12.

## Result

Implementation recorded on 2026-12-14 (034e726). An independent review on 2026-12-15 found two defects, fixed below. Accepted on 2026-12-16 (see the end of this Result).

- Spec first: `docs/spec/triggers.md` now has "Timed session behavior (C1, C2; T088)" under `TRG-001`, with the owner's C1/C2 answers (`TRG-Q1`/`TRG-Q2`). It includes the 2026-12-14 OC clarification: the whole timer including extensions is at most 7 days, elapsed time frees no capacity, and shortening leaves at least 1 minute. The interim question was removed. The `TRG-001` platform statuses are unchanged.
- `FocusManager.Core/Time/IProtectedClock.cs`: the protected-time port, BCL only. Each reading reports which sources it has (suspend-inclusive monotonic, boot identifier, wall clock, trusted wall clock) along with their values.
- `FocusManager.Core/Triggers/Timers/`: `SessionTimerEngine`, its models and ports (`ISessionTimerStore`, `ISessionTimerExpiryListener`).
  - Remaining time is duration minus consumed protected time. Within a boot, time is counted only from continuous monotonic readings: the same boot ID, or a checkpoint this instance wrote.
  - Across a reboot or without continuity, downtime counts only between two trusted wall-clock readings (negative counts as zero). Otherwise the remaining duration is kept and `ElapsedUnverified` is set. A monotonic reading that goes backward is counted as zero and marked unverified.
  - The engine never reads `plannedEndAtUtc`. Expiry is saved, reported, then marked reported, so a report repeats only after a crash between the two saves.
  - C2 rules: range 1 minute to 7 days; extensions need confirmation above normal; whole-duration cap with overflow-safe comparisons; pause and shorten need the early-exit check and are refused at strict; resume needs no check.
  - The engine does not change `Session/**` and does not end sessions.
- `FocusManager.Persistence.Sqlite`: migration 2 in `SqliteProfileStoreMigrations` creates `session_timers`. `Triggers/Timers/SqliteSessionTimerStore` stores ticks and a per-row `state_version`.
  - Each operation checks the database version in its own transaction. An older database is upgraded through the shared runner. A newer or negative one throws `ProfileStoreVersionException` unchanged.
  - Rows with a newer version or invalid values are returned as `UnsupportedVersion`/`Corrupt` and never overwritten. The engine reports them as `Unavailable` until removal.
- Tests:
  - `test-vectors/trigger-timers.json` has 21 cases and a README format section. It runs in `TriggerTimerVectorTests` (in-memory store) and `SqliteSessionTimerStoreTests` (SQLite, a new store per simulated process).
  - `FakeProtectedClock` covers advance, suspend, wall-clock set, DST shift, monotonic jump and reboot. It is linked into the Persistence tests together with the vector runner.
  - Further tests cover the engine, locality and the BCL-only rule, SQLite round trip, 15 corrupt-row variants, newer rows, upgrades from v1 and legacy v0 that preserve profiles, unsupported database versions, and a stale open store.
- T029 integrity: `SqliteProfileStoreTests` now derives the shipped version from the migration list instead of assuming 1. It expects the `profiles` and `session_timers` tables and puts synthetic later steps after the shipped ones. Its scenarios are unchanged. This test file is outside the T088 area list and was changed only because of the version increment.

### Review Round 2026-12-15

An independent antigravity/gemini-4-neon reviewer reported two findings, confirmed by the orchestrator and fixed in `SessionTimerEngine`:

1. High, deadlock. `TickAsync` awaited the expiry listener while holding the non-reentrant gate, so a listener calling `RemoveAsync` or `GetStatusAsync` hung. The tick now reconciles and saves every readable timer under the gate, releases it, then calls the listener without the gate. Afterwards it re-acquires the gate, reloads the row, and sets `ExpiryReported` only if the row still holds that same expired, unreported timer, so a timer the listener removed is not written back. The stored row is the one updated, so the checkpoint does not go stale. Save before and after reporting is kept: a crash or listener failure between them repeats the report and never loses it. An in-memory set of timers being reported makes an overlapping tick skip them, so a second tick does not report twice. A listener failure or cancellation propagates and leaves the timer unreported for the next tick.
2. Low, overflow. `Reconcile` computed `Consumed + credit`, which threw for an extreme credit (for example `TimeSpan.MaxValue` monotonic after a reboot restart left consumed time above the checkpoint). It now compares the credit with the remaining duration first and marks the timer expired without adding. The monotonic difference is saturating. The wall-clock credit is a `DateTimeOffset` difference that fits `TimeSpan`, so it needed only the shared comparison. No spec behavior changed.

Regression tests (`tests/Shared/FocusManager.Core.Tests/Triggers/Timers/SessionTimerEngineReentrancyTests.cs`, 7 tests):

- A listener calling `RemoveAsync`: the tick completes within a timeout, the timer stays absent and is reported once.
- A listener calling `GetStatusAsync`: the tick completes, the listener sees an expired unreported status, and it is marked reported afterwards.
- A listener removing one of two expired timers: the other is still reported and marked.
- An overlapping tick while a report is blocked completes and does not report again.
- A listener failure leaves the expiry unreported and the next tick reports it again.
- A `TimeSpan.MaxValue` monotonic delta in the same boot expires the timer without throwing.
- About 7000 years of trusted wall-clock downtime across a reboot expires the timer without throwing.

Mutation check: with the pre-fix engine restored temporarily, the four listener callback tests (they hit the timeout) and the `MaxValue` test fail; the failure-retry and wall-clock tests pass on both versions as expected. The fixed engine was then restored.

### Checks Performed

- Round 2026-12-15: `dotnet test FocusManager.Shared.slnf`: **verified**, exit 0 (Core 541, Persistence 104 passed); `dotnet test FocusManager.Windows.slnf`: **verified**, exit 0 (Core 541, Persistence 104, Platform.Windows 156, Agent 73); `git diff --check` on the changed paths: clean. Logs: `.agent-local/t088/`.
- Earlier round: `dotnet test FocusManager.Shared.slnf`: **verified**, exit 0 (Core 534, Persistence 104 passed).
- `dotnet test FocusManager.Windows.slnf` on the Windows host (synthetic temp databases and fake clock only): **verified**, exit 0 (Core 534, Persistence 104, Platform.Windows 156, Agent 73). The run included other owners' uncommitted edits.
- `dotnet build FocusManager.Shared.slnf --no-incremental`: 0 warnings, 0 errors.
- `node -e "JSON.parse(...trigger-timers.json...)"`: **verified** (parse ok).
- Mutation check: changing one expected value in the built vector copy made exactly that vector case fail. The copy was then restored.
- Inspection: `FocusManager.Core.csproj` is unchanged with no package reference, and `CoreAssembly_ReferencesOnlyTheBaseClassLibrary` passes. `src/Shared` has no `plannedEndAtUtc` use. `triggers.md` and the README match the implemented behavior.
- Not verified here: real platform clocks, reboot behavior, the trusted-time source (T091/T093) and Linux (J1).

### Limitations

- Which platform signal counts as a trusted wall clock (for example an online check) is left to T091/T093. Without one, reboot downtime is never counted and the UI must explain unverified time.
- Without a boot identifier, a process restart cannot prove continuity, so downtime during the restart is counted only with trusted time.
- No runtime consumer, IPC or UI uses the engine yet.

Confirmation review (2026-12-15): the same independent reviewer (antigravity, Gemini 4 Neon medium) re-checked 31bcb82 with no findings, including lock ordering, overlapping ticks, cancellation and non-resurrection of removed rows; Shared suite passed (Core 541, Persistence 104).

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks.
