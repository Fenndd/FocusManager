---
id: T150
title: Apply the owner's schedule and combination answers
milestone: M6
status: planned
depends_on: ["T089"]
area: ["contracts/profile-data-model.schema.json", "contracts/examples/**", "contracts/validate-profile-model.mjs", "src/Shared/FocusManager.Core/Triggers/**", "tests/Shared/**", "test-vectors/trigger-schedule.json", "test-vectors/trigger-network.json", "test-vectors/trigger-combination.json", "docs/spec/triggers.md", "docs/spec/profiles.md"]
---

# T150 — Apply the owner's schedule and combination answers

## Goal

Schedules, Wi-Fi reasons and the combiner follow the owner's T089 answers of 2026-12-16.

## Sources

[Q1](../docs/spec/decisions.md#q1-limits-and-triggers), C3, C3.1 and C11 in [OC](../docs/spec/decisions.md#oc-triggers), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T021](T021-define-profile-data-model.md) contract rules.

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: a versioned profile data model change that removes the per-schedule `timeZone` field and adds an explicit all-day option, with equal endpoints rejected without it; the evaluator reads the all-day option from the profile model; an unavailable network reason keeps the session at the friction and password levels as at strict; confirm in vectors that wired, mobile data and VPN never satisfy a Wi-Fi trigger and that a skipped or repeated end uses its first occurrence. Out of scope: the minimum-build IANA check (T089 open item) and editors (T092, T095).

## Acceptance Criteria

1. The schema, examples and validator reject a schedule with equal endpoints and no all-day option and accept the all-day form; the `timeZone` field is gone under a new contract version.
2. Combination vectors show an unavailable network reason keeping the session at friction, password and strict, and ending it at normal when it was the only reason.
3. Network and schedule vectors cover wired/VPN-only connectivity and skipped/repeated ends as answered.

## Checks

- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`.
- `dotnet test FocusManager.Shared.slnf` on Windows.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Planned only.
