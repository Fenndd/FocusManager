---
id: T090
title: Implement shared daily time-budget and launch-limit engines
milestone: M6
status: done
depends_on: ["T088", "T089", "T029"]
area: ["src/Shared/FocusManager.Core/Triggers/Limits/**", "src/Shared/FocusManager.Persistence.Sqlite/Triggers/Limits/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Limits/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Limits/**", "test-vectors/trigger-budgets.json", "test-vectors/trigger-launches.json", "test-vectors/README.md", "docs/spec/triggers.md", "tasks/T090-*"]
---

# T090 — Implement shared daily time-budget and launch-limit engines

## Goal

Provide two independent shared C# engines — a daily time budget (`TRG-003`) and a daily launch-count limit (`TRG-004`) — that share only the daily-period rule, accumulate from abstract event ports, persist locally, and report exhaustion through the T089 activation-source contract.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-003`, `TRG-004`; questions `TRG-Q3`, `TRG-Q8`, `TRG-Q9`, `TRG-Q10`, `TRG-Q11`), [protection.md](../docs/spec/protection.md) (`PROT-006`, `PROT-010`, open `PROT-005` daily-reset question owned by T034)
- Schema `TimeLimitTrigger`, `LaunchLimitTrigger` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json); [profile data model](../docs/architecture/profile-data-model-and-sync.md) (device-local state is not synchronized)
- [Owner decision L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) (offline local counters, no cross-device live control), [stats.md](../docs/spec/stats.md) (usage statistics are a separate consumer collected by T036's children; do not duplicate their storage)
- [T088](T088-implement-shared-protected-clock-and-session-timers.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md) (activation-source contract), [T029](T029-migrate-whitelists-to-profiles.md)

## Scope

Original prerequisite check (T089 was partial before its subsequent S81 acceptance): `T090` consumes only `T089`'s `Triggers/Abstractions` activation-source contract and does not consume any of `T089`'s open items (item 1: minimum Windows build IANA check; item 2: per-schedule `timeZone`; item 3: `ScheduleTrigger` all-day option; item 4: skipped/repeated schedule window ends; items 5–6: Wi-Fi unavailable/wired rules), because `T090` keys daily budgets/launches by device calendar date at device midnight (`IDeviceCalendar`, C9).

In scope:
1. Key daily consumption by device calendar date. At device midnight use that date’s ledger. On rollback restore prior consumption for the restored date. Keep elapsed usage independent of clock edits.
2. Time-budget engine: accumulates usage durations from a usage-event port (target id plus interval, measured with protected-clock durations, overlap and suspend handling per the answered `TRG-Q9`), reports exhaustion and reset, and supports the supported target kinds (`app`, and `website`/`group` only as decided in `TRG-Q9`; unsupported kinds are reported as unsupported).
3. Launch-limit engine: counts launches from a launch-event port following the answered `TRG-Q10` (definition of a launch, treatment of the blocked attempt, Nth versus (N+1)th), reports exhaustion and reset.
4. Effect of exhaustion and of editing, disabling or deleting limits follow the answered `TRG-Q8`/`TRG-Q11`; both engines implement the T089 activation-source contract and feed the combiner without changing it unless T089's tests are updated in the same change.
5. Durable local-only SQLite store for counters and day keys through T029's migration mechanism (area to be confirmed against T029's layout before `ready`).
6. `test-vectors/trigger-budgets.json` and `test-vectors/trigger-launches.json` (separate suites with separate cases), documented in `test-vectors/README.md`, run by C# loader tests with the T088 fake clock. T093 runs the same files.

Out of scope: platform usage/launch measurement (T091, T094), statistics aggregation/charts (T036 children), UI (T092, T095), cross-device combined usage unless `TRG-Q9` selects it and the sync contract exists, Linux adapters (J1 hold).

## Acceptance Criteria

1. Time-budget vectors cover accumulation across several intervals, overlapping intervals, exhaustion at the exact limit, rollover at the reset instant, wall-clock set forward or backward (per `TRG-Q3`), a time-zone change, 23- and 25-hour days, suspend/reboot, and an unsupported target kind; all pass.
2. Launch-limit vectors are a separate suite and cover counting up to and past the limit, the blocked attempt per `TRG-Q10`, rollover, wall-clock change, reboot, and the effect of editing or deleting the limit per `TRG-Q11`; all pass.
3. Counters and day keys persist across a simulated restart with identical results; a corrupt or newer-version row yields a defined outcome recorded in the vectors.
4. Counter state has no reference from synchronized document types, and `FocusManager.Core` gains no platform reference.
5. `triggers.md` contains the answers for the gating questions and `test-vectors/README.md` lists both suites.

## Checks

- `dotnet test FocusManager.Shared.slnf`.
- `node -e "JSON.parse(require('fs').readFileSync('test-vectors/trigger-budgets.json','utf8'))"` and the same for `trigger-launches.json`.
- Inspect the diff for platform references and sync-type references.
- Real usage/launch measurement is not verified here (T091, T094). Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): running the shared vector suites on a Linux host.

## Open Questions

Spec questions recorded in [triggers.md, T090 section](../docs/spec/triggers.md#owner-answers-t090), all provisional until the owner answers:
- Group pooling: union of member intervals vs sum (`group-pools-members-once`, provisional).
- Target-only blocking vs profile session start when a limit is exhausted.
- Reason code for limit activations (`ActivationReasonCode` has no limit members; would touch T089).
- Suspend and reboot: adapters must end intervals at sleep, shutdown or lock.
- Coalescing window boundary and non-sliding anchor (`coalesces-rapid-repeats-within-ten-seconds`, provisional).
- Denied attempts coalesced; statistics kept separate (`denied-attempts-recorded-separately`, provisional).
- Removed limits: counters deleted vs kept (`removed-limit-clears-counters`, provisional).

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12.

Use the same calendar convention as T097.

Start check (2026-12-15, L2-1216): dependencies `T088` (`review`) and `T029` (`review`) have no acceptance gate; `T089` (`partial`) open items checked — `T090` keys budgets and launches by device calendar date at device midnight (`IDeviceCalendar`, C9) and consumes none of `T089` open item 1 (IANA minimum Windows build check), item 2 (per-schedule `timeZone`), item 3 (`ScheduleTrigger` all-day), item 4 (skipped/repeated schedule window ends), or items 5–6 (Wi-Fi rules). Gating questions TRG-Q3/Q8/Q9/Q10/Q11 are settled by C7, C8, C9, C10, and B1. Any uncovered product detail must be marked provisional with a `> ❓ Question (T090, ...):` in `docs/spec/triggers.md` and Open Questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Independent batch review REVIEW-W2 (Codex gpt-6.1-sol high, 2026-12-16, at fb46997) raised three findings, all confirmed by the orchestrator against the source. Fix rounds 1 to 3 below address these and two further findings of the confirmation reviews; the final confirmation review is clean:
- Medium: `TimeBudgetEngine.cs:138`. Overlap is merged only within one tick. Intervals [0,600] and [300,900] in successive ticks charge 1200 s instead of 900 s.
- Medium: `TimeBudgetEngine.cs:86` and `LaunchLimitEngine.cs:73`. A storage exception during read or commit loses the drained events, so a retry charges nothing.
- Medium: `SqliteTriggerLimitLedgerStore.cs:98`. Commits write absolute values from an earlier, separate read. Two handles lose updates, and with a limit of 1 both handles count a launch.

Implemented in worktree `fm1214/t090` (base afc61bc; fix round 1 on main fb46997, merged into main). Status `review`, awaiting owner acceptance. Confirmation reviews (Codex gpt-6.1-sol high, same reviewer, 2026-12-16): at 628ddf6 the three REVIEW-W2 findings were fixed except overlap after a clock rollback (wall-clock pruning), and v5 edited in place left earlier v5/v6 databases without the coverage table (fix round 2); at 36bdc2b v7 failed on the fix-round-1 table layout (fix round 3); at 77a3ae3 no findings, all earlier fb46997 v3-v6 and 628ddf6 v5/v6 shapes upgrade to v7. Not `partial`: all five acceptance criteria are addressed by the evidence below, with the provisional points listed under Open Questions.

Changed or added:
- `docs/spec/triggers.md`: section "Daily time budgets and launch limits (T090)" with the bounded rules (C7, C8, C9, C10, B1) and seven `> ❓ Question (T090, ...)` items.
- `src/Shared/FocusManager.Core/Triggers/Limits/`: `DailyPeriod` (device-midnight split of measured usage), `TimeBudgetEngine` and `TimeBudgetActivationSource`, `LaunchLimitEngine` and `LaunchLimitActivationSource`, ledger models and `ILimitLedgerStore`. No OS API or `src/Windows`/`src/Linux` reference (checked by grep).
- `src/Shared/FocusManager.Persistence.Sqlite/Triggers/Limits/SqliteTriggerLimitLedgerStore.cs` and migration v5 (`trigger_limit_counters`, `trigger_limit_anchors`) and migration v7 (`trigger_limit_coverage`, added in fix round 2; v5 is identical to the committed fb46997 content) in `SqliteProfileStoreMigrations.cs`. Device-local only; not referenced by `contracts/profile-data-model.schema.json`.
- `test-vectors/trigger-budgets.json` (27 cases after fix round 1) and `test-vectors/trigger-launches.json` (10 cases); both documented in `test-vectors/README.md`.
- Tests: `tests/Shared/FocusManager.Core.Tests/Triggers/Limits/` (vector runners, coverage tests, `DailyPeriodTests`), `tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Limits/SqliteTriggerLimitLedgerStoreTests.cs`. `SqliteProfileStoreTests.cs` table lists extended for the two v5 tables (renumbered from v4 at integration after T098).

Fix round 1 (2026-12-16, advanced executor):
1. Overlap across ticks: the engine stores, per limit and boot, the spans it has already charged (`trigger_limit_coverage`, `UsageCoverage`) and charges a new interval only for the part outside them, so overlap counts once across ticks, late delivery in either order, restarts and (per boot) reboots; spans ended more than two device dates ago are pruned.
2. Lost events: every drained interval or launch is retained for its limit before anything that can fail, and removed only after a step stored it. An exception from a read or a commit therefore leaves it for the next tick, which applies it exactly once; an exception for one limit no longer loses another limit's events.
3. Cross-handle atomicity: `ILimitLedgerStore.ExecuteAsync` runs reading, the decision and writing as one `BEGIN IMMEDIATE` transaction (`ILimitLedgerTransaction`), replacing the separate read and absolute-value `CommitAsync`. A second handle waits and reads the first handle's result, so usage is not lost and only one deliberate open passes a limit of 1. Writes still refuse to overwrite a corrupt or newer row (the step throws and nothing is stored); the engines check readability first, so corrupt rows still report Unavailable.
Regression tests: `TimeBudgetEngineTests` and `LaunchLimitEngineTests` (cross-tick, late, restart, per-boot, group and midnight overlap; fault injection before the step and at commit; multi-limit failure; validation; activation mapping, which closes the earlier-noted engine unit-test gap), six new budget vector cases, and in `SqliteTriggerLimitLedgerStoreTests` deterministic two-handle tests on a temp file (a held first step makes the second wait; checked to fail when the step is not an immediate transaction), a SQLite write-failure retry, coverage row round-trip, damaged coverage and rollback. The existing vectors pass unchanged.

Fix round 2 (2026-12-16, advanced executor, on main 628ddf6):
1. Pruning no longer reads the wall clock. A charged span of the current boot is dropped when it ended more than two days of monotonic time ago; only the four most recently extended boots keep spans (stored in recency order, `position` column). A clock moved forward and back therefore cannot drop coverage, and overlap still counts once (the scenario of the review: 900 s, Running). Limit: usage delivered after its span was dropped (two days of uptime or more than four reboots later) is charged in full, which only counts more. Documented in `docs/spec/triggers.md`.
2. Migration: v5 is restored to the fb46997 content exactly (counters and anchors); the coverage table is created by new migration v7, "Create the device-local limit coverage table". Databases at version 5 or 6 upgrade to 7 on first use.
Regression tests: the wall-clock forward-and-back scenario, far-forward clock, monotonic-age and boot-recency pruning (`TimeBudgetEngineTests`), vector `overlap-survives-wall-clock-edits` (28 budget cases), databases at the exact version 5 and version 6 shapes upgrading to 7 and processing an interval with the counter kept, and coverage order across handles (`SqliteTriggerLimitLedgerStoreTests`). The version-3 downgrade drop list and the snapshot exclusions already include the coverage table.

Fix round 3 (2026-12-16, advanced executor, on main 36bdc2b): migration v7 failed with "table trigger_limit_coverage already exists" on databases created by build 628ddf6 (fix round 1), which has the table in the first layout (no `position` column) at version 5 or 6. v7 now chooses by the database contents (`sqlite_master`, `pragma_table_info`), not by version: table absent (fb46997, b97c509 at version 5 or 6) creates it; first layout converts it in place inside the migration transaction (rename, create the position layout, copy with `ROW_NUMBER()` positions, drop the old table) keeping every row; position layout is left alone. Positions follow the order the engine expects: boot recency, then start. The old layout stored no recency, so a boot is ranked by the latest end wall-clock reading of its spans (ties by boot identifier), a best effort that is documented in the code and can only change which boots are pruned first. No earlier migration step changed. Tests: databases seeded with the exact 628ddf6 first-layout table at version 5 and at version 6, with spans of two boots, a second limit and a counter row, upgrade to 7 keeping all rows in recency order, and a following interval overlapping a kept span is charged only for the new part (900 s, not 1200 s); the absent-table tests at version 5 and 6 are kept. Checks: Windows slnf exit 0 (Persistence.Sqlite.Tests 276, Core.Tests 1193, Platform.Windows.Tests 218, Agent.Tests 73 passed, 0 failed), `generate --check` and `validate-profile-model` pass, both vector files parse, `git diff --check` clean. Limitation: a wall-clock-based boot ranking of converted rows may be wrong when the clock was edited; the effect is limited to pruning order.

Fix round 2 checks: `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` exit 0 (Persistence.Sqlite.Tests 274, Core.Tests 1193, Platform.Windows.Tests 218, Agent.Tests 73 passed, 0 failed); JSON.parse of both vector files ok; `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` pass; `git diff --check` clean; v5 SQL identical to fb46997 (diff against fb46997 shows only the doc comment, the v7 constant and step).

Checks (run in `C:/Users/nikit/orca/workspaces/FocusManager/fm1214-t090`, after fix round 1; counts are those of that round):
- `dotnet test FocusManager.Shared.slnf`: Persistence.Sqlite.Tests 237 passed, 0 failed; Core.Tests 1189 passed, 0 failed. Exit 0.
- `dotnet test FocusManager.Windows.slnf`: Agent.Tests 73 passed; Platform.Windows.Tests 218 passed; Core.Tests 1189 and Persistence.Sqlite.Tests 237 as above. Exit 0. Windows-only run, not Linux.
- JSON.parse of `trigger-budgets.json` and `trigger-launches.json`: JSON_OK.
- `node contracts/validate-profile-model.mjs`: all checks passed, exit 0. `node contracts/generate.mjs --check`: up to date, exit 0.
- `git diff --check`: exit 0. OS/platform reference scan over both `Triggers/Limits` source folders: no matches.

Not done or not verified:
- Truly concurrent separate-process access is exercised only by two store handles in one process; the lock is SQLite's file lock, so separate processes are expected to behave the same but are not separately tested.
- A commit that fails after SQLite has stored it (an exception from disposing the connection after the commit) is not distinguished from an earlier failure and could count the retained events twice; no such path is known.
- Coverage pruning limit (two days of monotonic time in the current boot, four boots): usage delivered after its span was dropped is charged in full (documented in `docs/spec/triggers.md`).
- Real foreground-usage and launch measurement (T091, T094) and Android (T093/T094) not verified. Linux not verified; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1).
- `ActivationReasonCode` has no limit members; the engines report `Unspecified`. Adding members touches T089 and is left open.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q1](../docs/spec/decisions.md#q1-limits-and-triggers). [T149](T149-apply-owner-answers-to-limit-engines.md) owns the changes these answers require (no launch coalescing, every denied attempt counted, counters independent of limits, target or group blocking without a profile session, new reason codes).
