---
id: T139
title: Implement Android profile composition and active profile edit guard
milestone: M5
status: done
depends_on: ["T009", "T112", "T128", "T129"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/profiles/composition/**", "src/Android/app/src/test/java/com/focusmanager/android/profiles/**", "tasks/T139-implement-android-profile-composition-and-edit-guard.md"]
---

# T139 — Implement Android profile composition and active profile edit guard

## Goal

Give the Android app a Kotlin evaluator and edit guard with the same multi-profile and mode semantics as the C# implementation, proven by the shared vectors.

## Sources

- [PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles), [SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions), [SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [APP-002](../docs/spec/apps.md#app-002-matching-the-full-identifier), [APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [SITE-002](../docs/spec/sites.md#site-002-host-pattern-format), [AND-003](../docs/spec/platforms/android.md)
- Owner decisions [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation), [OB B1](../docs/spec/decisions.md#ob-protection)
- [T128](T128-align-active-profile-edit-vectors.md) `test-vectors/profile-composition.json`, [T129](T129-implement-shared-profile-composition-and-edit-guard.md) `test-vectors/profile-modes.json`, [T112](T112-implement-android-site-vectors-and-method-selector.md) Kotlin site matcher and Gradle vector wiring, [test-vectors/README.md](../test-vectors/README.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md). T128 is in `review` and may be used before acceptance under the owner's 2026-12-14 authorization.

In scope:
1. A Kotlin evaluator over active profiles for applications (exact package names) and websites (T112 `SiteRuleMatcher`) with the PRF-005 rules, Protected System Components never denied and enabled ordinary defaults supplementing nonempty allowlists without overriding blocks. Reuse a T111 application matcher if one exists.
2. A Kotlin edit guard rejecting writes, replacement and deletion of an active profile at every protection level.
3. JUnit loaders that read `test-vectors/profile-composition.json` and the Android-applicable cases of `test-vectors/profile-modes.json` directly from `test-vectors/`, failing on a missing file or unknown version.

Out of scope: Room storage and sessions (T140), UI (T141), enforcement adoption (T142, T143), folder cases (desktop only), Linux (J1).

## Acceptance Criteria

1. Every case of `profile-composition.json` and every Android-applicable case of `profile-modes.json` passes in JUnit.
2. Guard tests reject active-profile mutations for all four protection levels and accept them after deactivation.
3. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (requires Android SDK and JDK 17/21).
- `node contracts/validate-profile-model.mjs`.

## Open Questions

None.

Start check (2026-12-15, L2-1216): all dependencies (`T009` done, `T112` review, `T128` review, `T129` review — none with `accept_before_dependents`) are satisfied and there are no open questions. Ready and transitioned to `in_progress` under TASK_FORMAT.

## Result

Implemented the Android application and website profile-composition evaluator with exact package-name matching, T112 host matching, Protected System Component priority, and ordinary Default Exception supplementation that does not cancel blocks. Added the active-profile mutation guard for writes, replacement, and deletion at all four protection levels.

- `profile-composition.json`: all 18 cases pass; the three protection-parameterized cases run at each of four levels (27 total case executions), with 77 rule-decision assertions.
- Android-applicable `profile-modes.json`: all 9 cases pass, covering 29 rule-decision assertions.
- Active-profile guard: all 12 active profile mutation combinations are rejected (3 mutation kinds × 4 levels); all 12 corresponding inactive-profile combinations are accepted. Exact profile-ID comparison is covered.
- JUnit vector loaders read directly from the shared `test-vectors/` directory; missing files, unsupported versions, and unknown composition case kinds fail instead of being skipped.
- JUnit: `testReleaseUnitTest` passed 50/50 tests and `testDebugUnitTest` passed 50/50 tests; both had 0 failures, errors, or skipped tests.
- Requested Gradle command completed successfully. `node contracts/validate-profile-model.mjs` passed: 8 valid examples accepted and 8 invalid examples rejected, with all 18 composition vectors aligned. `git diff --check` passed.
- The first Gradle run exposed an incorrect expectation in the new exact-ID test; the expectation was corrected and the complete requested command then passed.

Independent review (2026-12-15, Antigravity Gemini 4 Neon medium, Batch Review #2, `f4dc498..16cce4f`): NO FINDINGS.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed), and the Android `gradlew.bat build testDebugUnitTest` (exit 0, 50 unit tests passed). This does not approve proposed ADRs, downstream features or deferred checks.
