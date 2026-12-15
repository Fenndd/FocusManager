---
id: T097
title: Implement the shared strict-level emergency exit allowance and wait
milestone: M7
status: in_progress
depends_on: ["T021", "T088", "T096"]
area: ["tasks/T097-implement-shared-emergency-exit-allowance.md", "src/Shared/FocusManager.Core/Protection/Emergency/**", "tests/Shared/FocusManager.Core.Tests/Protection/Emergency/**", "test-vectors/emergency-exit.json", "test-vectors/README.md"]
---

# T097 — Implement the shared strict-level emergency exit allowance and wait

## Goal

Implement the platform-independent emergency-exit state machine for the strict level: the allowance (default once per day), the five-minute wait that advances only while the waiting screen is visible, the disable option, and a grant that ends only the requesting session.

## Sources

- [PROT-005](../docs/spec/protection.md#prot-005-emergency-exit), [PROT-002](../docs/spec/protection.md#prot-002-friction) (visible-wait rule), [PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions).
- [L1 owner answers](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection): once per day, five-minute wait, enabled by default and disableable; day/reset/time-zone/quota-sharing details are defined in the protected timer design; C9 now selects the device calendar period and restores that period’s ledger on rollback.
- `EmergencyExitConfig` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json) (defaults enabled, 1 use, `day`, 5 minutes).
- [T088](T088-implement-shared-protected-clock-and-session-timers.md) (protected-time port and fake clock) and [T096](T096-implement-shared-protection-levels-and-exit-challenges.md) (visible-wait accumulator).
- Owner questions: the open daily-reset/allowance-sharing question and [P6](../docs/spec/protection.md#prot-005-emergency-exit) in PROT-005, [P4](../docs/spec/protection.md#prot-002-friction), and [TRG-Q1 and TRG-Q3](../docs/spec/triggers.md) (powered-off/suspend time and the reset instant; TRG-Q3 asks to stay consistent with PROT-005).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. A state machine: idle, waiting (with credited visible time), granted, cancelled, denied (disabled, allowance exhausted, session not strict). It reuses the T096 visible-wait accumulator and the T088 protected-time port.
2. Allowance accounting for the period: the reset boundary, the time zone, and whether the allowance is shared between profiles, sessions or devices follow the owner answers to the PROT-005 question and P6, consistent with TRG-Q3. Returning to a previously used date must restore consumption for that period.
3. Defaults from L1 (enabled, once per day, five minutes) and user-configured values within the ranges the owner approves in P6.
4. A grant value that names the requesting session; it says nothing about other sessions, so hosts remove only that session's restrictions (SM-004). A grant carries a flag that hosts use to release the session's other restrictions, including an enabled account-switch restriction (PROT-012, T059), without this task knowing the Windows mechanism.
5. The vector file `test-vectors/emergency-exit.json` and its README suite row for T102.

Out of scope: the clock and timed-session timers (T088); level decisions and challenges (T096); persistence (T098), IPC, enforcement and UI (T100, T101, T102, T103); the account-switch restriction mechanism (T059); accountability-partner exit (PROT-011); Linux (J1 hold).

## Acceptance Criteria

1. Every case in `test-vectors/emergency-exit.json` passes in a C# test: defaults grant exactly one exit per period after five visible minutes; a second request in the same period is denied; the period reset behaves as the owner defined; disabling emergency exit denies every request.
2. Hidden, locked, display-off or stale-signal time does not advance the wait, returning resumes the credited amount, and signals cannot advance it faster than real elapsed time.
3. Test day and weekly rollover and rollback to previously consumed allowances. Clock changes never shorten visible waiting. Sleep, shutdown and hidden time earn no credit.
4. Consumption timing and the effect of cancelling or abandoning a wait match the P6 answer, and each such case cites it.
5. A grant is returned only for a strict session and names that session only; `dotnet test FocusManager.Shared.slnf` passes and the README lists the suite.

## Checks

- `dotnet test FocusManager.Shared.slnf` (existing command).
- Review that the shared code references no platform project and no OS API.
- Kotlin consumption of the vector file is verified in T102; before that it is not verified.
- Real persistence across restarts and a real waiting screen are verified in T098, T100, T101, T102 and T103.

## Open Questions

B3, B6 and C9 resolve wait, charge, sharing and date handling. Verify against the updated contract.

Start check (2026-12-15, L2-1216): all dependencies (`T021` done, `T088` review, `T096` review — none with `accept_before_dependents`) are satisfied. Open questions on wait, charge, allowance sharing, period reset and date handling are settled by owner decisions B3, B6 and C9 (in `docs/spec/decisions.md` OB/OC and L1). Any uncovered product detail must be stopped or marked provisional with a `> ❓ Question:` in `docs/spec/protection.md` and Open Questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Not started. Created by T034. No implementation or checks have been completed.
