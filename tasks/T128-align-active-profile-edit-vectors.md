---
id: T128
title: Align profile transition examples and validation with active edit rejection
milestone: M5
status: done
depends_on: ["T021", "T028"]
area: ["tasks/T128-align-active-profile-edit-vectors.md", "test-vectors/profile-composition.json", "test-vectors/README.md", "contracts/validate-profile-model.mjs", "contracts/examples/**"]
---

# T128 — Align profile transition examples and validation with active edit rejection

## Goal

Make the shared examples reject edits to active profiles at every protection level before runtime consumers adopt them.

## Sources

[Owner decisions O and P](../docs/spec/decisions.md), [profiles](../docs/spec/profiles.md), [study mode](../docs/spec/study-mode.md), [T032](T032-plan-profile-runtime-and-editors.md) and [composition examples](../test-vectors/profile-composition.json).

## Scope

Reconcile the four historical live-edit transitions and their documentation. Check related T021 examples for contradictions. Extend the existing validation script to check transition expectations. Preserve unrelated composition cases. Runtime enforcement, UI, cloud transport and schema redesign are outside this task.

## Acceptance Criteria

1. Adding a blocked item, adding an allowed item and emptying an active list all leave the profile and effective restrictions unchanged. Cover every protection level, including strict.
2. Show that editing becomes possible after deactivation. Ending one session preserves the other active profiles' restrictions. Keep session actions distinct from profile edits.
3. Validate expected rejection and unchanged state explicitly. A fixture that accepts an active edit must fail validation even if its JSON structure is valid. Update the vector guide and any affected example references.

## Checks

Run `node contracts/validate-profile-model.mjs`. Verify negative cases on a disposable copy by changing one rejection to acceptance and one unchanged result to a changed list. Compare unaffected cases with the baseline. Record the results without claiming platform runtime coverage.

## Open Questions

None for B1. H3 defers incoming changes until the local profile becomes inactive.

## Result

T021 and T028 were accepted and B1 had no open questions. T128 moved from planned through ready and in progress to review. ROADMAP.md and STATUS.md reflect the result.

- **AC1 verified.** Three parameterized cases in `test-vectors/profile-composition.json` replace four historical examples. Adding a blocked item, adding an allowed item and emptying a list each preserve the profile and effective restrictions at all four protection levels.
- **AC2 verified.** Ending one session preserves the other profile's restrictions. The inactive profile accepts an edit that takes effect on reactivation. A confirmed strict session extension leaves the profile unchanged.
- **AC3 verified.** `contracts/validate-profile-model.mjs` checks the decision, stored items and effective results before and after each transition. It requires all 12 combinations. Updated `test-vectors/README.md` and the shared example reference in `docs/spec/profiles.md`. The T021 examples needed no changes.

### Checks

- `node contracts/validate-profile-model.mjs` passed all 18 cases, accepted 8 valid examples and rejected 8 invalid ones. The 13 unaffected cases match commit `c04eb08`.
- Disposable copies passed via `--composition-vectors` failed as expected with exit 1 for each of 12 individually missing combinations, each incorrect acceptance or changed list, a no-op, a missing distinguishing assertion and an unconfirmed strict extension. A replacement no longer counts as a pure addition.
- `node contracts/generate.mjs --check` and `git diff --check` passed.

### Review and limitations

Orca requested Gemini 4 Neon (medium) for L2 implementation and Claude Opus 5.5 (high) for independent review. Runtime model settings were unverified. Re-review confirmed the coverage and reference fixes. The supervisor reproduced and corrected the replacement case during integration.

Platform enforcement, UI, early-exit authorization and sync transport were outside this check. T032 owns runtime adoption planning. Accepted on 2026-12-16 (see below).

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks.
