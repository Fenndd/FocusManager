---
id: T093
title: Implement the Android trigger runtime and shared-vector tests
milestone: M6
status: planned
depends_on: ["T088", "T089", "T090", "T009", "T030", "T031", "T149", "T150"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/triggers/core/**", "src/Android/app/src/main/java/com/focusmanager/android/triggers/data/**", "src/Android/app/src/main/java/com/focusmanager/android/triggers/runtime/**", "src/Android/app/src/main/java/com/focusmanager/android/data/FocusManagerDatabase.kt", "src/Android/app/src/test/java/com/focusmanager/android/triggers/**", "src/Android/app/build.gradle.kts", "src/Android/app/src/main/AndroidManifest.xml", "docs/spec/platforms/android.md", "tasks/T093-*"]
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

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
