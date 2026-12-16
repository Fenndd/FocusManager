---
id: T096
title: Implement shared protection levels, weakening rules and exit challenges
milestone: M7
status: done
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
- > ❓ Question: text password length limits, and whether 13 or more digits may be a password (B4.1 limits only numeric codes to 4-12 digits). The implemented rule is provisional and is not an owner requirement: a text password only needs to be non-empty, and an all-digit entry needs 4-12 digits (the 4-12 digit rule is B4.1). The vectors assert only the clear cases (3 digits rejected; 4 and 12 digits accepted; non-empty text accepted, marked provisional); 13 or more digits and any text length limit are not in the vectors.
- > ❓ Question: which phrase recovery requires, and where its wait (1-30 minutes, default five) is configured, since the T021 schema has no field. `ExitChallenge.CreateRecovery` takes the phrase and the wait from the caller.
- > ❓ Question: the T021 schema allows friction `waitSeconds` up to 3600, B2 allows 1800. The shared validator follows B2; the schema is T021's.
- Persisting the saved wait (`VisibleWaitSnapshot`), requiring the check before ending a session and hosting the waiting screen belong to T098, T100 and T101.

Start check (2026-12-15, L2): the questions above are settled by recorded decisions OB and P1 B4.1 in docs/spec/decisions.md; P5 gates only T100/T103. Any part whose answer is not recorded there or in the specification is stopped and recorded as a `> ❓ Question:`.

## Result

Implemented 2026-12-15 on branch `fm1214/t096` and integrated into `main` (`--no-ff`). Status `review`: the criteria below are met and the checks pass; owner acceptance is pending.

- `src/Shared/FocusManager.Core/Protection/Levels`: records mirroring the T021 `ProtectionConfig` (`ProtectionConfig.cs`; the password record never prints hash or salt), `ProtectionPolicy` (decision by level and action: end, pause, shorten, extend, controlled service stop, active-profile edit, strict start; aggregate service stop), `ProtectionConfigComparer` (weakened, strengthened, mixed, unchanged) and `ProtectionConfigValidator` with the B2 limits.
- `src/Shared/FocusManager.Core/Protection/Challenges`: `VisibleWaitAccumulator` (reusable by T097), `ExitChallenge` (friction and recovery: wait, then a typed phrase; completion needs every configured task; save and restore of the accrued wait; cancel) and `PasswordCodeHasher` (PBKDF2-SHA256, per-code salt, parameters inside `codeHash`, fixed-time comparison, distinct unsupported and malformed results, no attempt state).
- `test-vectors/protection-policy.json` (decision matrix 32, service stops, validation, weakening 28, active edits 11, phrases, 27 timelines, code known answers, creation, 29 verification cases, policy) with its format and suite row in `test-vectors/README.md`. Rules: [PROT-T1 to PROT-T3](../docs/spec/protection.md#shared-protection-decisions-and-challenges-t096), written before the code.
- Tests: `tests/Shared/FocusManager.Core.Tests/Protection/{Levels,Challenges}`.

Decisions to review:

- AC 4 was written before B1. Under B1 (and the Scope above) every change to an active profile is denied at every level, so "requires the current level's check" is implemented as: the edit is denied, and the way to change it is to end the session first, which needs the level's early-end check (`activeEdits` vectors, checked against `ActiveProfileEditGuard` too). The weakening comparison is informational for inactive profiles.
- A "visible" report vouches for a freshness window (default 5 seconds, a parameter). This is an engineering choice, not an owner decision; T101 must report at least that often.
- A strict start without a finite deadline is denied (B5, `ProtectionPolicy.DecideStart`); the hosts' start validation and P5 wiring stay in T100 and T103.

Review round 1 fixes (2026-12-15): `ExitChallenge.SubmitPhrase` now throws `ArgumentOutOfRangeException` for an undefined `PhraseInputMethod` (as `VisibleWaitAccumulator.Report` and `ProtectionPolicy.Decide` do) so it cannot pass the paste guard; every `phrases` and `codePolicy` vector case now cites its requirements (a test checks all groups); the trailing blank line at the end of this file was removed. The first Result reported `git diff --check` as clean while `git diff --check cec7ea9..HEAD` failed on that line; the check below is the corrected one. The text-password length rule stays labelled provisional with its `> ❓ Question:` in `protection.md` and in Open Questions.

Review round 2 (2026-12-15, independent Antigravity Gemini 4 Neon medium reviewer `a22836ed`, `39438d4..531bba9`): NO FINDINGS — all three round 1 items resolved and provisional wording confirmed.

Checks (integrated on `main`, Windows):

- `dotnet test FocusManager.Shared.slnf`: passed (Core 827, Sqlite 104). Verified.
- `dotnet test FocusManager.Windows.slnf`: passed (Core 827, Sqlite 104, Agent 73, Platform.Windows 218). Verified.
- `node contracts/validate-profile-model.mjs`: passed. `node contracts/generate.mjs --check`: up to date.
- `git diff --check cec7ea9..HEAD`: exit 0 (clean) on the fix commit.
- Mutation check: widening the freshness window made 3 timeline cases fail, so the vectors do exercise the crediting rule.
- Architecture rule 1: `FocusManager.Core` gained no project reference; only `System.Security.Cryptography` of the base library is used.
- Not verified: Kotlin consumption (T102), real waiting-screen visibility, persistence of the saved wait, service stop and host session integration (T098, T100, T101, T103), Linux (J1 hold).

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q2](../docs/spec/decisions.md#q2-protection). [T151](T151-apply-owner-answers-to-protection.md) owns the changes these answers require (password lengths, fixed recovery phrase and its wait field, friction wait schema maximum).
