---
id: T093
title: Implement the Android trigger runtime and shared-vector tests
milestone: M6
status: partial
depends_on: ["T088", "T089", "T090", "T009", "T030", "T031", "T149", "T150"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/triggers/core/**", "src/Android/app/src/test/java/com/focusmanager/android/triggers/**", "tasks/T093-*"]
---

# T093 — Implement the Android trigger runtime and shared-vector tests

## Goal

Implement in Kotlin the Android equivalents of the shared trigger logic — protected clock, timed sessions, schedules, combination, daily time budgets and launch counts — with Room persistence and alarms/foreground-service integration, verified against the same JSON vectors as the C# implementation.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`–`TRG-004`, `TRG-006`; all answered `TRG-Q1`–`TRG-Q11`), [protection.md](../docs/spec/protection.md) (`PROT-010`), [study-mode.md](../docs/spec/study-mode.md) (`SM-001`, `SM-002`)
- [android.md](../docs/spec/platforms/android.md) (`AND-001`, `AND-006`, `AND-007`; mechanism table), [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (Proposed; foreground service, boot recovery), owner decisions [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (policy compliance; emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)) and [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost)
- Vectors from [T088](T088-implement-shared-protected-clock-and-session-timers.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md); [test-vectors README](../test-vectors/README.md) (Kotlin consumer rules)
- [T009](T009-bootstrap-android-projects.md) (project skeleton, Room), [T030](T030-research-android-advanced-capabilities.md) (usage/launch research), [T031](T031-plan-android-enforcement.md) (Android session runtime children)

## Scope

First slice authorized after the integrated T150 vectors: the framework-free protected-clock port,
elapsed timer engine and in-place JUnit loader for `trigger-timers.json`. The existing T009 Gradle
test-vector property is reused. T089/T149 preserve evidence gaps outside this slice; this work
does not consume their pending native/platform validation. The rest of the original scope and
acceptance criteria remain open. Any follow-up restores or assigns its own path area before
writing. T102 may consume only the verified clock and vector loader; visible protection waits
must not inherit the session timer's trusted-reboot credit rule.

In scope:
1. Gradle configuration that lets JUnit unit tests read the shared `test-vectors/trigger-*.json` files without copying them; Kotlin loaders for the T088–T090 suites.
2. Kotlin protected clock backed by Android clocks: identify and measure which elapsed-time source advances in deep sleep and which value identifies a boot, then implement the `TRG-Q1` policy; record the findings with API levels.
3. Kotlin ports of the timer engine, schedule evaluator, trigger combiner and the budget/launch engines, behaving identically on every shared vector (including the answered `TRG-Q3`–`TRG-Q11` rules), with Room tables for local-only timer/counter state registered in the existing database.
4. Runtime integration: scheduling of schedule transitions and timer expiry with the platform alarm facilities, recovery after process death, reboot (`BOOT_COMPLETED`) and Doze, and re-evaluation after time or time-zone change broadcasts; the exact-alarm permission and fallback behavior are determined by test and recorded. Session start/end goes through the T031 Android session runtime.
5. Document the verified behavior in `android.md`.

Out of scope: usage/launch measurement, Wi-Fi and geofence adapters (T094), editors (T095), emergency-exit timers (T034 children consume this clock), cloud sync, iOS, Linux. `triggers.md` platform status lines are updated by the orchestrator at integration.

## Acceptance Criteria

1. Every case in the three shared vector families runs in JUnit and passes; the Kotlin loaders fail the build if a vector file is missing or has an unknown `version`.
2. On an API 26, an API 29 and an API 36 emulator, a 30-minute timed session survives `am force-stop`-style process death and a reboot with the outcome required by the answered `TRG-Q1`, and moving the emulator clock backward/forward does not change its expiry.
3. A schedule window starts and ends on the emulator at the vector-defined instants, including after Doze and after a time-zone change; behavior when exact alarms are denied is recorded and shown as degraded rather than silently late.
4. Room state is not part of any synchronized document and the project builds with no new permission beyond those listed in the task Result.
5. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): the physical-device evidence required by K2 (device model, Android version). Emulator results complete this task's acceptance.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (needs the Android SDK and JDK 17/21; command from `AGENTS.md`).
- Emulator procedures for criteria 2, 3 and 5 (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): instrumentation test commands do not exist yet; record the exact `adb`/Gradle commands used.
- Compare Kotlin results with the C# suites by running both on the same vector files.

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Use P1 C3.1 for overnight, overlap, all-day and skipped/repeated hours. Size guard: if the Kotlin ports plus the alarm/recovery measurements do not fit one session, report the split (ports versus runtime integration) to the orchestrator for new IDs rather than dropping a vector family.

Wait for accepted T088–T090 and final vectors.

## Result

**Partial: protected clock and elapsed timer slice.** Implemented the Kotlin clock port, local
state and store contracts, elapsed timer engine, injected expiry port, and the reusable
versioned JUnit vector loader. No API initializes a real device clock or chooses whether a
device wall clock is trusted. The owner-approved C1/C2 rules use suspend-inclusive
monotonic credit within a verified boot. On lost continuity only two trusted wall readings
can supply downtime; an explicit boot-ID change overrides an engine-owned checkpoint.
Unverified time never reduces the remaining duration. The whole-duration cap, pause,
shorten, and protection-level requirements match the T088 vectors.

The single engine serializes store operations. It saves expiry before delivering it, calls the
listener outside the lock, retries a failed delivery and acknowledges by generation without
resurrecting or acknowledging a replacement. The real session consumer must also match that
generation before ending a session. The model is device-local, with no references from sync
contracts. No Room store was added in this slice.

1. **Partially verified.** All 21 cases and all 217 steps in the version 1
   `trigger-timers.json` run with the scripted clock and in-memory store, including fake
   reboot/process reconstruction, corrupt/newer/missing stored rows and expiry reporting.
   The loader rejects missing files, missing/unknown/coerced versions, unexpected suites or
   group sets, and empty/duplicate case IDs; unknown timer operations fail. Both Android
   variants also ran nine focused engine tests and five loader tests. The timer vector file's
   SHA-256 was `a92e7c09e6d53500207dd0fa295b748f35e26f2ad17aff0d8392f087a8918634`;
   it is unchanged from the C# vector input covered by the accepted T150 shared run on this base.
   Schedule, network/combination, budget and launch-count Kotlin ports and their suites remain open.
2. **Not verified on Android.** Fake samples cover suspend, wall shifts, reboot and clock trust at
   the domain boundary. Android elapsed clock, boot discrimination, deep sleep, 30-minute
   sessions and real process death/recovery on API 26, 29 and 36 are not measured.
3. **Not verified.** No alarm/Doze, time-zone broadcast, permission/fallback or runtime
   integration was implemented or exercised.
4. **Build and locality verified for this slice only.** No Android/AndroidX imports in
   `triggers/core`, no Room/sync contract, manifest or Gradle delta, no live permissions added.
   Durable Android timer/counter state remains open.
5. Physical checks remain in T156; no device, VM or AVD was created or used.

Checks from `src/Android`: `./gradlew.bat testDebugUnitTest build --offline --max-workers=1 --no-daemon --console plain '-Dorg.gradle.jvmargs=-Xmx1050m -XX:MaxMetaspaceSize=512m -Dfile.encoding=UTF-8' '-Pkotlin.compiler.execution.strategy=in-process'`
passed in 3m43s. Debug and Release each passed 114 tests (15 focused T093), with zero failed,
errored or skipped tests. Android lint passed with no errors. Exact tested tree:
`14b7c31b06e2643e255ffb530e5d61f4fe11a659`; only this task Result and status were updated
after testing. `git diff --check` passed. Independent review/acceptance applies to this slice
only; full T093 cannot be closed with any of the above checks pending.

The integration agent provisionally accepted this reviewed input boundary on 2026-12-17 under [S24](../docs/spec/decisions.md#s24-t093-timer-and-vector-boundary), not the full task. The tested [T102](T102-implement-android-protection-domain-logic.md) input consists of the clock interface and the loader only. Author revision `2cb9ddc` had no unresolved review finding for this increment.
