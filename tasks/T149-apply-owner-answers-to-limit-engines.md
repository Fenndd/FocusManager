---
id: T149
title: Apply the owner's limit answers to the shared limit engines
milestone: M6
status: done
depends_on: ["T089", "T090"]
area: ["src/Shared/FocusManager.Core/Triggers/Limits/**", "src/Shared/FocusManager.Core/Triggers/Abstractions/ActivationModels.cs", "src/Shared/FocusManager.Core/Triggers/Combination/TriggerCombiner.cs", "src/Shared/FocusManager.Persistence.Sqlite/Triggers/Limits/**", "src/Shared/FocusManager.Persistence.Sqlite/SqliteProfileStoreMigrations.cs", "tests/Shared/FocusManager.Core.Tests/Triggers/Limits/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Combination/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Triggers/Limits/**", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/SqliteProfileStoreTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Protection/SqliteProtectionStateMigrationTests.cs", "tests/Shared/FocusManager.Persistence.Sqlite.Tests/Statistics/SqliteStatisticsStoreTests.cs", "test-vectors/trigger-budgets.json", "test-vectors/trigger-launches.json", "test-vectors/trigger-combination.json", "docs/spec/triggers.md", "tasks/T149-*", "test-vectors/README.md"]
---

# T149 — Apply the owner's limit answers to the shared limit engines

## Goal

The shared time-budget and launch-limit engines follow the owner's answers of 2026-12-16 instead of the provisional T090 behavior.

## Sources

[Q1](../docs/spec/decisions.md#q1-limits-and-triggers), C7–C10 in [OC](../docs/spec/decisions.md#oc-triggers), [triggers](../docs/spec/triggers.md#owner-answers-t090), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md).

## Scope

T089 is accepted under S81; its minimum-build check remains deferred. T149 consumes only its shared activation/combiner contract; it does not depend on the minimum-build IANA check, schedule zone/all-day fields or window ends, or Wi-Fi availability and wired handling.

Created on 2026-12-16 from the owner's answers (a gap from this session, allowed by P5). In scope: daily usage counters per target and device date that exist independently of limits and survive adding, changing and removing limits; limits read those counters (group limits keep the union of member usage); every deliberate open counts as a launch and every denied attempt is counted (no coalescing window); exhaustion is reported as a block of the target or of every group member, never as a profile session start; reason codes for an exhausted time limit and a reached launch limit in the activation contract (a T089 contract change); a forward-only SQLite migration that preserves existing counters. Update triggers.md so the T090 section states the new behavior. Out of scope: platform adapters (T091, T093, T094).

## Acceptance Criteria

1. Vectors and tests show three launches for opens at 0, 5 and 10 seconds, and each denied attempt counted.
2. Removing a limit and adding it again on the same day keeps the target's consumed usage; usage of a target without any limit is still counted.
3. Exhausting a target limit blocks only that target; exhausting a group limit blocks every member; no report starts a profile session; reports carry the new reason codes.
4. An existing database at schema version 7 upgrades without losing counted usage; `docs/spec/triggers.md` describes the implemented behavior.

## Checks

- `dotnet test FocusManager.Shared.slnf` and `dotnet test FocusManager.Windows.slnf` on Windows.
- `node contracts/generate.mjs --check` if the IPC contract changes; JSON parse of the changed vector files.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Implemented the shared launch, time-budget, activation and SQLite changes, plus the synthetic fixtures and vectors. Delegated implementation: GPT-6.3 Astra, high effort.

1. Verified: deliberate opens at 0, 5 and 10 seconds count individually, as do distinct IDs with identical timestamps. Every denied attempt is counted separately; replay of the same captured ID uses its durable receipt and counts nothing again. Known targeted denials can be recorded even without a launch limit. Two SQLite handles cannot both pass the last allowance. With ambiguous archived launch history, exact current opens at N prove exhaustion and the next denial is stored with its receipt in the same transaction, including rollback and reopen checks; N−1 remains unavailable without a guessed decision. An earlier unresolved attempt preserves admission order but cannot suppress a distinct, already proven target denial. Tests retain the unresolved receipt/state while recording and deduplicating the later denial.
2. Verified: typed target/day foreground history and launch counters exist without limits; changing/removing/re-creating rules does not delete that history. Groups use the union of protected monotonic member intervals per boot and device date, including late overlaps and reopened storage. Restoring a date does not discard or re-date its counters.
3. Verified in the shared model: exhaustion carries the exact typed singleton or current group member set, the corresponding reason code, and a target-only effect. The session combiner ignores limit-kind reports even when an older caller labels one Active. Independent manual/session behavior remains unchanged. Actual targeted enforcement is not exercised here.
4. Verified with populated v7/v9 SQLite fixtures: append-only v10 leaves the raw counters, anchors and legacy coverage unchanged; forced DDL failure rolls back the new tables and version, and retry succeeds. A uniquely attributable old app launch series carries into the effective decision. Old aggregate time/group data has no recoverable per-member provenance: preserve it, and if exact usage cannot otherwise establish exhaustion, return Unavailable for that named legacy limit instead of resetting its allowance or cloning counts to members. The specification distinguishes this limit from newly recorded exact history.

Checks on Windows: full `dotnet test FocusManager.Shared.slnf` passed on the ambiguity follow-up (1,218 Core + 308 SQLite, no failures or skips); `dotnet test FocusManager.Windows.slnf` with a positive synthetic-only trigger/combination filter passed on the preceding implementation (184 Core + 25 SQLite; no host test selected). Package restore used only the local cache. Node parsed 28 time-budget, 10 launch and 24 combination vectors; `node contracts/generate.mjs --check` and `git diff --check` passed without IPC changes.

Open verification: the listed unfiltered Windows solution test command was not run because it includes live host, registry and process fixtures; the owner will verify it in the existing isolated Windows VM after implementation. No adapter, browser, registry, UI or live enforcement verification. After independent review, the integration agent accepted the verified subset in `792860b` only. [S16](../docs/spec/decisions.md#s16-t149-independent-daily-usage) records the storage and legacy evidence boundaries. Reconciled the shared vector README during integration. The full Windows check remains open.

**Pending replay correction (2026-12-18).** A current-day union that already
reaches the allowance still proves target exhaustion if another replayed span
is pending because of an unreadable overlap from another date. One tick below
the allowance remains unavailable, as does a current group with unreadable
member data. The reopened synthetic SQLite fixture checks that repair charges
only newly attributable time. The old-source regression and seven passing
corrected focused tests are recorded in [S71](../docs/spec/decisions.md#s71-keep-a-proven-time-budget-exhaustion-during-an-uncertain-replay).
No schema, adapter or Windows verification gate changed.

**Provisional implementation acceptance (2026-12-18).** Shared target limits, replay protection, durable counters, migrations and decisions are accepted. Independent review covered the shared implementation and the later uncertain-replay correction (S71). Missing or ambiguous input remains unavailable; native capture and enforcement are not claimed. Under [S81](../docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), the owner delegated acceptance after independent review and took the outstanding complex check(s) for final QA. Marked `done` for implementation scheduling, not platform sign-off. See the [owner QA checklist](../docs/reviews/owner-manual-qa.md); no new platform run or pass is claimed.
