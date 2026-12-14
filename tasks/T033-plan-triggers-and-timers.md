---
id: T033
title: Plan launch methods and resilient session timers
milestone: M6
status: done
depends_on: ["T021"]
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T033 — Plan launch methods and resilient session timers

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[triggers.md](../docs/spec/triggers.md), [study-mode.md](../docs/spec/study-mode.md), [protection.md](../docs/spec/protection.md). Requirement coverage: TRG-001–TRG-006, PROT-010.

## Scope

In scope: Create separate tasks for timed/manual sessions, schedules, time budgets, launch-count limits, Wi-Fi and Android geofences, and combining triggers. Split shared runtime, desktop adapters/UI and Android implementation. Define and obtain decisions for reset/timezone/DST/reboot semantics where absent; use adjustable-clock tests and preserve PROT-010.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M5 to M6 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

## Acceptance Criteria

1. Every capability in scope is assigned to a one-session implementation or research/decision task, with sources, dependencies, precise areas and observable acceptance checks.
2. Open owner questions stay in the owning specification and gate affected implementation tasks; new tasks follow TASK_FORMAT.md.
3. Roadmap and coverage links include all resulting tasks; completing this planning task does not complete the feature or milestone.

## Checks

- Compare task coverage with each linked specification and prerequisite output.
- Validate task metadata, dependency cycles, readiness and area conflicts.
- Review proposed execution checks against actual project tooling; commands not yet created must be marked unavailable.

## Open Questions

Fourteen unresolved owner questions `TRG-Q1`–`TRG-Q14` are recorded next to the requirements in [triggers.md](../docs/spec/triggers.md). They gate the child tasks as listed in the Result; none is answered or assumed by this planning task. Completing T033 does not require answering them.

## Result

Planning result (2026-12-12, tier 2, Sonnet 5.5 high, delegated; moved to `review` upon integration).

Created eight `planned` child tasks (no production code, no ADR acceptance, no product decision):

| Task | Layer | Requirements | Gated by |
| --- | --- | --- | --- |
| [T088](T088-implement-shared-protected-clock-and-session-timers.md) | Shared C#: protected clock, fake adjustable clock, timed/manual timers, SQLite timer store, `trigger-timers.json` | TRG-001, PROT-010 | TRG-Q1, Q2 |
| [T089](T089-implement-shared-schedule-network-and-trigger-combination.md) | Shared C#: schedule evaluator (overnight/DST/zone), Wi-Fi matcher, trigger combiner, activation-source contract, schedule/combination vectors | TRG-002, TRG-005 (matching), TRG-006 | TRG-Q4–Q7, Q11, Q12 |
| [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md) | Shared C#: daily-period rule, time-budget engine and launch-limit engine (separate suites/criteria), SQLite counters | TRG-003, TRG-004 | TRG-Q3, Q8–Q11 |
| [T091](T091-implement-windows-trigger-runtime-and-adapters.md) | Windows runtime hosting, clock, usage/launch/Wi-Fi adapters | TRG-001–TRG-006 (Wi-Fi only) | TRG-Q1, Q5, Q9, Q10, Q12; T048/T050/T052 |
| [T092](T092-implement-desktop-trigger-editors-and-status.md) | Desktop IPC contracts, agent handlers, Tauri trigger editors and status | TRG-001–TRG-006 | TRG-Q2, Q4, Q11; T017, T032, T091 |
| [T093](T093-implement-android-trigger-runtime.md) | Android Kotlin runtime/ports running the shared vectors, Room, alarms/recovery | TRG-001–TRG-004, TRG-006 | TRG-Q1–Q11; T009, T030, T031 |
| [T094](T094-implement-android-usage-network-and-geofence-adapters.md) | Android usage/launch, Wi-Fi, geofence adapters and permissions | TRG-003–TRG-005 | TRG-Q9, Q10, Q12–Q14; T030 |
| [T095](T095-implement-android-trigger-editors.md) | Android Compose trigger editors and status (EN/RU) | TRG-001–TRG-006 | TRG-Q2, Q4, Q11, Q13, Q14; T032 |

Design choices recorded for reviewers: all shared logic is new code under `FocusManager.Core/Time` and `Triggers/**` behind ports, so `Session/**` (T003) is not edited and PRF-005 composition stays downstream; PROT-010 is preserved by computing remaining time from the protected clock rather than from wall-clock fields such as `plannedEndAtUtc`; the clock port is the reusable primitive for T034's emergency-exit and friction timers; all timer/counter state is device-local and unsynchronized; Android consumes the same JSON vectors from Kotlin; reserved service tasks T016/T018/T047–T052 appear only as `depends_on` gates and nothing starts them. Linux adapters for clock, usage, launch and Wi-Fi are not planned and stay deferred under J1. Windows has no geofence (TRG-005) and iOS is deferred.

Open-question and decision notes: TRG-Q3 shares its day-boundary rule with the open PROT-005 daily reset owned by T034; TRG-Q14 (precise Wi-Fi names/coordinates in synchronized profile documents) touches the T021 schema and sync tasks and was not decided here.

Checks: task front matter, dependency graph (acyclic), area conflicts and link targets were validated by script; see the delegated return for output. Not verified: any implementation, platform clock/Wi-Fi/geofence behavior, and area paths under `src/Desktop`, Persistence.Sqlite migrations and Android editors, which must be confirmed against T017, T029 and T032 outputs when the tasks become `ready`.

Size note: T091, T093 and T094 are the largest children and carry explicit size guards; finer splits would need new task IDs beyond T088–T095.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
