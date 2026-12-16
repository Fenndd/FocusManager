---
id: T149
title: Apply the owner's limit answers to the shared limit engines
milestone: M6
status: planned
depends_on: ["T089", "T090"]
area: ["src/Shared/FocusManager.Core/Triggers/**", "src/Shared/FocusManager.Persistence.Sqlite/**", "tests/Shared/**", "test-vectors/trigger-budgets.json", "test-vectors/trigger-launches.json", "test-vectors/trigger-combination.json", "test-vectors/README.md", "docs/spec/triggers.md"]
---

# T149 — Apply the owner's limit answers to the shared limit engines

## Goal

The shared time-budget and launch-limit engines follow the owner's answers of 2026-12-16 instead of the provisional T090 behavior.

## Sources

[Q1](../docs/spec/decisions.md#q1-limits-and-triggers), C7–C10 in [OC](../docs/spec/decisions.md#oc-triggers), [triggers](../docs/spec/triggers.md#owner-answers-t090), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md).

## Scope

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

Planned only.
