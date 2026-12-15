---
id: T089
title: Implement shared schedules, network matching and trigger combination
milestone: M6
status: in_progress
depends_on: ["T088", "T021", "T028"]
area: ["src/Shared/FocusManager.Core/Triggers/Abstractions/**", "src/Shared/FocusManager.Core/Triggers/Schedule/**", "src/Shared/FocusManager.Core/Triggers/Network/**", "src/Shared/FocusManager.Core/Triggers/Combination/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Schedule/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Network/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Combination/**", "test-vectors/trigger-schedule.json", "test-vectors/trigger-combination.json", "test-vectors/README.md", "docs/spec/triggers.md", "tasks/T089-*"]
---

# T089 — Implement shared schedules, network matching and trigger combination

## Goal

Provide shared C# logic that decides when a schedule window is active, whether the current Wi-Fi network matches a trigger, and how several activation reasons of one profile start and end its session, with scripted-clock vectors that the Android implementation also runs.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-002`, `TRG-005` Wi-Fi matching, `TRG-006`; questions `TRG-Q4`, `TRG-Q5`, `TRG-Q6`, `TRG-Q7`, `TRG-Q11`, `TRG-Q12`)
- [study-mode.md](../docs/spec/study-mode.md) (`SM-001`–`SM-004`), [profiles.md](../docs/spec/profiles.md) (`PRF-005` composition happens downstream; do not reimplement it), [protection.md](../docs/spec/protection.md) (`PROT-006`, `PROT-010`)
- Schema `ScheduleTrigger`, `NetworkOrLocationTrigger`, `ProfileTriggers`, `ActiveLocalSession.triggerKind` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json); [profile-composition.json](../test-vectors/profile-composition.json)
- [T088](T088-implement-shared-protected-clock-and-session-timers.md) (protected clock port, fake clock, vector format), [T028](T028-resolve-profile-composition.md), [T021](T021-define-profile-data-model.md)

## Scope

In scope:
1. Define `Triggers/Abstractions`: an activation-source contract (source id, trigger kind, profile id, active/inactive/unavailable with a reason), a session-activator port (request start/end for a profile with the triggering reason) and a time-zone provider port based on BCL `TimeZoneInfo`. Later sources (T090 limits, platform Wi-Fi and geofence adapters) implement the same contract.
2. Implement the schedule evaluator: active state and next transition for weekly day/time windows under the answered `TRG-Q4`/`TRG-Q5` rules (overnight windows, daylight-saving gaps and overlaps, zone change, overlapping schedules, missed start/end recovery). A started session's remaining duration is converted to protected-clock time following `PROT-010` and the answered `TRG-Q4(e)`.
3. Implement the pure network matcher for Wi-Fi triggers following the answered `TRG-Q12` (comparison rules, grace period for brief disconnects, unavailable versus not-matching). Geofence evaluation belongs to the Android adapter (T094); only its input/output contract is shared here.
4. Implement the trigger combiner: any active reason activates the profile (`TRG-006`), session identity and end rules follow the answered `TRG-Q6`/`TRG-Q7`, early end by the user and trigger edits follow `TRG-Q6`/`TRG-Q11`. The combiner calls the session-activator port; this task does not edit `Session/**`, and per-profile results continue to feed `PRF-005` composition unchanged.
5. Add `test-vectors/trigger-schedule.json` and `test-vectors/trigger-combination.json`, document them in `test-vectors/README.md`, and run them from C# loader tests using the T088 fake clock. T093 runs the same files.
6. Record the answered questions in `docs/spec/triggers.md` before coding.

Out of scope: platform time-zone/Wi-Fi/location readers (T091, T093, T094), time and launch limits (T090), emergency-exit scheduling (T034 children), UI, Linux adapters (J1 hold).

## Acceptance Criteria

1. Schedule vectors cover a weekday 09:00–13:00 window (start and end instants), an overnight window and its day ownership, spring-forward and fall-back transitions in at least two named zones, a device zone change, overlapping schedules, a start missed while the process was down (per `TRG-Q5`), and a wall-clock change after a scheduled session started leaving its remaining duration unchanged (`PROT-010`); all pass.
2. Network vectors cover exact match, comparison edge cases from the answered `TRG-Q12`, brief disconnect within and beyond the grace period, and `unavailable` input being reported as unavailable rather than as inside or outside.
3. Combination vectors cover manual plus schedule overlap in either order, ending one reason while another remains, early end followed by the same window per `TRG-Q6`, removing or editing a trigger mid-session per `TRG-Q11`, and identical results regardless of the order in which sources report.
4. `FocusManager.Core` gains no platform reference and `Session/**` is unchanged; two profiles whose triggers are active together are still composed only by the existing PRF-005 evaluation.
5. `test-vectors/README.md` lists both suites and `triggers.md` contains the answers for the gating questions.

## Checks

- `dotnet test FocusManager.Shared.slnf` (vector loaders, schedule, network and combiner tests).
- `node -e "JSON.parse(require('fs').readFileSync('test-vectors/trigger-schedule.json','utf8'))"` and the same for `trigger-combination.json`.
- Inspect the diff for platform references and for unchanged `src/Shared/FocusManager.Core/Session/**`.
- Verify manually on Windows whether IANA zone identifiers from the profile format resolve through `TimeZoneInfo` on the minimum supported Windows build; if they do not, record the gap and the needed mapping (not verified until executed).
- Android behavior is covered by T093; Linux is not verified (J1 hold).

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Use P1 C3.1 for overnight, overlap, all-day and skipped/repeated hours.

Start check (2026-12-15, L2): the questions above are settled by recorded decisions OC, OB and P1 C3.1 in docs/spec/decisions.md. Any part whose answer is not recorded there or in the specification is stopped and recorded as a `> ❓ Question:`.

## Result

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
