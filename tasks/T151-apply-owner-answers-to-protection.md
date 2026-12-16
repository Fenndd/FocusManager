---
id: T151
title: Apply the owner's protection answers to the shared protection domain
milestone: M7
status: planned
depends_on: ["T096", "T097", "T098"]
area: ["contracts/profile-data-model.schema.json", "contracts/examples/**", "contracts/validate-profile-model.mjs", "src/Shared/FocusManager.Core/Protection/**", "src/Shared/FocusManager.Persistence.Sqlite/**", "tests/Shared/**", "test-vectors/protection-policy.json", "test-vectors/emergency-exit.json", "test-vectors/README.md", "docs/spec/protection.md"]
---

# T151 — Apply the owner's protection answers to the shared protection domain

## Goal

Passwords, recovery, waits and the emergency allowance follow the owner's T096 and T097 answers of 2026-12-16.

## Sources

[Q2](../docs/spec/decisions.md#q2-protection), B2, B4.1 and B6 in [OB](../docs/spec/decisions.md#ob-protection), [protection](../docs/spec/protection.md), [T096](T096-implement-shared-protection-levels-and-exit-challenges.md), [T097](T097-implement-shared-emergency-exit-allowance.md), [T098](T098-implement-shared-sqlite-protection-state-store.md).

## Scope

Created on 2026-12-16 from the owner's answers (P5 gap). In scope: text passwords of 4–64 characters, numeric codes of 4–12 digits, 13 or more digits accepted as a text password; recovery with a fixed localized phrase (RU and EN) and a recovery wait field (1–30 minutes, default 5) in the profile schema; schema maximum of the friction wait 1800 seconds; schema bounds 1–10 uses and 1–60 minutes for the emergency allowance; the allowance moved to one user-level setting per OS user and device (a versioned schema change, with migration of existing per-profile values); a final confirmation after the visible wait, with cancellation free of charge even at 0:00. Out of scope: host integration and screens (T100, T101, T102, T103).

## Acceptance Criteria

1. Vectors and tests cover password lengths 3/4/64/65 characters and 3/4/12/13 digits as answered.
2. Recovery takes the fixed localized phrase and the schema-defined wait; the schema rejects a friction wait above 1800 seconds and allowance values outside 1–10 uses and 1–60 minutes.
3. The emergency allowance is read from one user-level setting; a waiting exit is charged only after the final confirmation, and cancelling at 0:00 charges nothing; stored state upgrades without loss.

## Checks

- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`.
- `dotnet test FocusManager.Shared.slnf` on Windows.

## Open Questions

None. The owner's answers of 2026-12-16 settle the behavior.

## Result

Planned only.
