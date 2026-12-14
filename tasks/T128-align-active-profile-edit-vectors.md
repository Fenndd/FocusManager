---
id: T128
title: Align profile transition examples and validation with active edit rejection
milestone: M5
status: planned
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

Planned from the December 14 owner decisions. No fixture or implementation change in this session.
