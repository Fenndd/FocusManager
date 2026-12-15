---
id: T096
title: Implement shared protection levels, weakening rules and exit challenges
milestone: M7
status: in_progress
depends_on: ["T021", "T088"]
area: ["tasks/T096-implement-shared-protection-levels-and-exit-challenges.md", "src/Shared/FocusManager.Core/Protection/Levels/**", "src/Shared/FocusManager.Core/Protection/Challenges/**", "tests/Shared/FocusManager.Core.Tests/Protection/Levels/**", "tests/Shared/FocusManager.Core.Tests/Protection/Challenges/**", "test-vectors/protection-policy.json", "test-vectors/README.md"]
---

# T096 — Implement shared protection levels, weakening rules and exit challenges

## Goal

Implement in `FocusManager.Core` the platform-independent decisions and challenges for the four protection levels: what check an action requires, the friction pause and phrase, code verification, and the rules that block weakening during an active session.

## Sources

- [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels), [PROT-002](../docs/spec/protection.md#prot-002-friction), [PROT-003](../docs/spec/protection.md#prot-003-password), [PROT-004](../docs/spec/protection.md#prot-004-strict-level), [PROT-006](../docs/spec/protection.md#prot-006-weakening-protection), [PROT-010](../docs/spec/protection.md#prot-010-time-that-cannot-be-adjusted), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session).
- [L1 owner answers](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection) (friction is a pause and/or phrase only; the wait advances only while the FocusManager waiting screen is visible and pauses when it is hidden, closed or minimized, the device is locked or the display is off).
- `ProtectionConfig`, `FrictionConfig`, `PasswordProtectionConfig` and `StrictProtectionConfig` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json) ([T021](T021-define-profile-data-model.md)).
- [T088](T088-implement-shared-protected-clock-and-session-timers.md) provides the protected-time port, the fake clock and the vector loader pattern; this task consumes them and defines no second clock.
- Owner questions [P1](../docs/spec/protection.md#prot-006-weakening-protection), [P2](../docs/spec/protection.md#prot-003-password), [P3 and P4](../docs/spec/protection.md#prot-002-friction), [P5](../docs/spec/protection.md#prot-004-strict-level); trigger-edit weakening is also asked as `TRG-Q11` in [triggers.md](../docs/spec/triggers.md).

## Scope

T121 clarification. [OB](../docs/spec/decisions.md#ob-protection) and [OC](../docs/spec/decisions.md#oc-triggers) govern earlier P1–P9 references. Reject all active profile edits. Keep elapsed waits separate from calendar quotas. Use [P1 B4.1](../docs/spec/decisions.md#p1-protection-and-calendar) for local credentials and mandatory offline recovery. Preserve platform and evidence prerequisites.

In scope:
1. Immutable C# records for the protection configuration, mirroring the T021 schema, in `FocusManager.Core/Protection`.
2. Decide end, pause, extension, recovery and controlled stop by level. Deny every active profile mutation including strengthening, deletion and remote replacement at all levels. Do not treat session actions as profile edits.
3. A friction challenge: the pause credits only protected-clock time that elapsed between fresh "waiting screen visible" signals, never more than the real elapsed time; stale, hidden, locked or display-off input stops crediting and does not reset the credited amount; the phrase check follows P3; completion requires every configured task. It uses the T088 protected-time port.
4. A code verifier using PBKDF2-SHA256 from the .NET base library with a per-code salt and fixed-time comparison. The parameters needed to verify are encoded inside the stored `codeHash` string, so the T021 schema stays unchanged. Unsupported `hashAlgorithm` values are rejected with a distinct result. B4 forbids wrong-entry penalties. Keep a deliberate recovery route and resolve its remaining parameters first.
5. The vector file `test-vectors/protection-policy.json` (decision matrix, weakening comparisons, friction timelines, code known-answer cases) and its README suite row, so that T102 runs the same cases in Kotlin.

Out of scope: emergency exit and its allowance (T097); the protected clock and timed-session timers (T088); persistence (T098); hosting, IPC (T100); UI (T101, T103); Android code (T102); uninstall and settings blocking (T099, T030); account-switch restriction (T059); accountability partner (PROT-011); Linux (J1 hold).

## Acceptance Criteria

1. Every case in `test-vectors/protection-policy.json` passes in a C# test, covering each level against each listed action and, for the strict level, denial of early end and of rule and protection changes.
2. Friction timeline cases show: the pause completes only after the configured amount of visible time; hidden, stale, locked and display-off periods credit nothing and keep the credited amount; frequent or forged signals cannot credit more than the time that actually elapsed on the protected clock, including after the wall clock is moved; a configured phrase is required in addition to the pause when both are set.
3. Code cases include a known-answer PBKDF2-SHA256 value, a wrong code, an unsupported algorithm, and a test that the plaintext code never appears in exceptions, `ToString` output or the diagnostics produced by the verifier.
4. Weakening cases show that lowering the level or any protection parameter during an active session at the friction and password levels requires the current level's check, and that every change is denied at the strict level.
5. Behavior that depends on P1, P2, P3 or P4 matches the recorded owner answers, and each such case cites the answer.
6. `dotnet test FocusManager.Shared.slnf` passes; `test-vectors/README.md` lists the suite and the C# consumer.

## Checks

- `dotnet test FocusManager.Shared.slnf` (existing command).
- Review that the shared code references no `src/Windows` or `src/Linux` project and calls no OS API (architecture rule 1).
- Kotlin consumption of the vector file is verified in T102; before that it is not verified.
- Host-session integration, real waiting-screen visibility and real service stop are verified in T100, T101 and T103, not here.

## Open Questions

- P1 B4.1 settles recovery and credential format. Apply B1, B3, B5 and B7 to active edits, waits, deadlines and loss. Verify persistence across restart and offline use.
- [P5](../docs/spec/protection.md#prot-004-strict-level) (strict session without a scheduled end) does not change the decision function but gates session-start validation in T100 and T103.

Start check (2026-12-15, L2): the questions above are settled by recorded decisions OB and P1 B4.1 in docs/spec/decisions.md; P5 gates only T100/T103. Any part whose answer is not recorded there or in the specification is stopped and recorded as a `> ❓ Question:`.

## Result

Not started. Created by T034. No implementation or checks have been completed.
