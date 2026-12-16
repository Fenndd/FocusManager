---
id: T097
title: Implement the shared strict-level emergency exit allowance and wait
milestone: M7
status: done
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

> ❓ Question (T097, schema-bounds): `contracts/profile-data-model.schema.json` allows `maxUsesPerPeriod` up to `100`
> and `delayMinutes` up to `1440`, whereas OB B6 specifies `1–10` uses and `1–60` minutes. The shared validator follows
> B6; should `profile-data-model.schema.json` be updated to match `10` and `60`?
> ❓ Question (T097, multi-profile-limits): B6 sets one shared emergency allowance per OS user per device across
> profiles, while `EmergencyExitConfig` is currently configured per profile. Implemented provisionally: the shared
> ledger counts all grants by device date, and each request checks the requesting session's `maxUsesPerPeriod` and
> `period` against that shared count. When multiple strict profiles with different limits are active, should the
> strictest active profile cap all of them, or should the allowance move to a single user-level setting?
> ❓ Question (T097, post-wait-confirmation): Implemented provisionally: `waiting` transitions directly to `granted`
> and charges the allowance once the visible wait completes (`Credited >= Required`). Should the waiting screen require
> a final explicit confirm click after the timer reaches zero (allowing cancellation without charge even at 0:00)?

## Result

Implemented the shared strict-level emergency exit state machine, allowance ledger, configuration validator, and test vectors in `FocusManager.Core` (2026-12-15). Independent batch review pending.

### Changed files
- [docs/spec/protection.md](../docs/spec/protection.md) — added `PROT-T4` and `PROT-T5` under `Shared strict-level emergency exit (T097)` recording L1, OB B3/B6, and OC C9 behavior, provisional boundaries, and owner questions.
- [src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitLimits.cs](../src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitLimits.cs) — L1 defaults (`enabled=true`, `1/day`, `5` minutes) and B6 validation (`1–10` uses per `day` or `week`, `1–60` delay minutes).
- [src/Shared/FocusManager.Core/Protection/Emergency/IDeviceCalendar.cs](../src/Shared/FocusManager.Core/Protection/Emergency/IDeviceCalendar.cs) — `IDeviceCalendar`, `FixedOffsetDeviceCalendar`, and `TimeZoneDeviceCalendar` for device local calendar date resolution without OS API calls in `Core`.
- [src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitAllowanceLedger.cs](../src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitAllowanceLedger.cs) — thread-safe OS-user shared ledger keyed by device local `DateOnly`, supporting daily midnight rollover, Monday weekly reset, C9 clock-rollback restoration, and snapshot restore (`StateLost` on corrupt snapshot).
- [src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitModels.cs](../src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitModels.cs) — `EmergencyExitState` (`Idle`, `Waiting`, `Granted`, `Cancelled`, `Denied`), `EmergencyExitDenialReason`, `EmergencyExitGrant` (names only the requesting `SessionId`, carries `ReleaseOtherSessionRestrictions` and `ReleaseAccountSwitchRestriction`), and `EmergencyExitStatus`.
- [src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitStateMachine.cs](../src/Shared/FocusManager.Core/Protection/Emergency/EmergencyExitStateMachine.cs) — five-state machine reusing T096 `VisibleWaitAccumulator` and T088 `IProtectedClock`; checks eligibility on request and charges the ledger atomically only when the visible wait completes (never on request or cancellation).
- [test-vectors/emergency-exit.json](../test-vectors/emergency-exit.json) & [test-vectors/README.md](../test-vectors/README.md) — 8 `configValidation` cases and 11 scripted multi-session timeline `cases` (defaults, disabled, non-strict, hidden/locked/display-off/stale/burst/wall-clock resistance, sleep/shutdown/restart + corrupt wait, cancel without charge, daily/weekly rollover and C9 rollback, shared ledger & session-scoped grant flags, rollback during wait, DST offset midnight crossing).
- [tests/Shared/FocusManager.Core.Tests/Protection/Emergency/EmergencyExitVectorTests.cs](../tests/Shared/FocusManager.Core.Tests/Protection/Emergency/EmergencyExitVectorTests.cs) & [EmergencyExitTests.cs](../tests/Shared/FocusManager.Core.Tests/Protection/Emergency/EmergencyExitTests.cs) — 33 xUnit tests (`8` configValidation + `11` scenario vectors + `2` suite integrity checks + `12` unit tests).

### Independent review
- Round 1 (2026-12-15, Codex `gpt-6.1-sol` high, `f80ba26..26cf915`): 2 Medium findings — (1) unrestricted positive counts in `EmergencyExitAllowanceLedger.Restore` + unchecked `int` addition in `SumWeekUses` allowed `int.MaxValue + 1` to wrap negative and bypass a weekly allowance; (2) provisional interpretations (`multi-profile-limits` and `post-wait-confirmation`) were unmarked in `test-vectors/emergency-exit.json` and `test-vectors/README.md`. Both confirmed and fixed (`MaxRestoredUsesPerDate = 10_000` validation in `Restore`, `long`-accumulating saturating `SumWeekUses`, regression test `Ledger_Restore_RejectsOverflowingOrOutOfBoundsPositiveCountsAndSignalsStateLost`, top-level `provisionalNote` + `"provisional": true` marker and README wording).
- Round 2 (2026-12-15, Codex `gpt-6.1-sol` high, `26cf915..16a1110`): NO FINDINGS — both round-1 findings confirmed resolved. Integrated into `main` (`--no-ff`).

### Checks
- `dotnet test FocusManager.Shared.slnf --nologo`: **verified** — `FocusManager.Core.Tests` 861/861 passed (including 34/34 `Protection.Emergency` tests), `FocusManager.Persistence.Sqlite.Tests` 104/104 passed, 0 failed, 0 skipped.
- `dotnet test FocusManager.Windows.slnf --nologo`: **verified** — `FocusManager.Core.Tests` 860/860, `FocusManager.Persistence.Sqlite.Tests` 104/104, `FocusManager.Agent.Tests` 73/73, `FocusManager.Platform.Windows.Tests` 218/218 (1255 total passed, 0 failed, 0 skipped).
- `node contracts/validate-profile-model.mjs`: **verified** — 8 valid accepted, 8 invalid rejected, 18 composition cases aligned.
- `node contracts/generate.mjs --check`: **verified** — contract artifacts up to date.
- `git diff --check`: **verified** — clean (no whitespace/conflict-marker issues).
- Shared isolation check (`src/Shared/FocusManager.Core/Protection/Emergency/*.cs`): **verified** — no references to `src/Windows`, `src/Linux`, or OS APIs.
- Not verified here (out of scope): Android Kotlin consumption of `test-vectors/emergency-exit.json` (T102), durable SQLite ledger/wait persistence (T098), IPC/host/UI wiring (T100, T101, T103).

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q2](../docs/spec/decisions.md#q2-protection). [T151](T151-apply-owner-answers-to-protection.md) owns the changes these answers require (schema bounds, one user-level allowance, final confirmation after the wait).
