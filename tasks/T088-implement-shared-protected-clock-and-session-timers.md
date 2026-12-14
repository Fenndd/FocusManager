---
id: T088
title: Implement the shared protected clock and timed session timers
milestone: M6
status: planned
depends_on: ["T003", "T021", "T022", "T029"]
area: ["src/Shared/FocusManager.Core/Time/**", "src/Shared/FocusManager.Core/Triggers/Timers/**", "src/Shared/FocusManager.Persistence.Sqlite/Triggers/Timers/**", "tests/Shared/FocusManager.Core.Tests/Time/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Timers/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Timers/**", "test-vectors/trigger-timers.json", "test-vectors/README.md", "docs/spec/triggers.md", "tasks/T088-*"]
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

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
