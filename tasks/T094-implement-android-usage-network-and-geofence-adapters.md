---
id: T094
title: Implement Android usage, launch, Wi-Fi and geofence adapters
milestone: M6
status: planned
depends_on: ["T093", "T089", "T090", "T030", "T031", "T149"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/triggers/adapters/**", "src/Android/app/src/main/java/com/focusmanager/android/triggers/permissions/**", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/src/test/java/com/focusmanager/android/triggers/adapters/**", "docs/spec/platforms/android.md", "tasks/T094-*"]
---

# T094 — Implement Android usage, launch, Wi-Fi and geofence adapters

## Goal

Feed the Android trigger runtime with real measurements — per-application foreground time, application launches, the connected Wi-Fi network and geofence enter/exit — behind the minimum permissions, with truthful unavailable states when permissions or services are missing.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-003`, `TRG-004`, `TRG-005`; questions `TRG-Q9`, `TRG-Q10`, `TRG-Q12`, `TRG-Q13`, `TRG-Q14`)
- [android.md](../docs/spec/platforms/android.md) (mechanism rows for time and launch limits and for location/Wi-Fi; `AND-004`, `AND-007`), owner decision [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (per-purpose permission and Play policy review; emulator evidence, physical-device evidence moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)), [telemetry.md](../docs/spec/telemetry.md) (`TEL-004`) for the data-exclusion boundary
- [T030](T030-research-android-advanced-capabilities.md) (usage/launch tracking and geofence/Wi-Fi research results; this task implements only mechanisms it accepted), [T031](T031-plan-android-enforcement.md), [T093](T093-implement-android-trigger-runtime.md) (runtime and ports), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md)

## Scope

In scope:
1. Usage and launch adapters from the mechanism accepted by T030 (usage-statistics events), implementing the `TRG-Q9` measurement scope and the `TRG-Q10` launch definition, including the unsupported website/group cases as decided.
2. Wi-Fi network adapter: reading the connected network identity, its dependence on location permission/settings, change notifications, and the `TRG-Q12` grace period input; report `unavailable` when it cannot be read.
3. Geofence adapter: registration and enter/exit handling with the T030-accepted mechanism, parameters and fallbacks from the answered `TRG-Q13`, re-registration after reboot and permission changes, and `unavailable` when location services or permissions are missing.
4. Permission and disclosure flow components needed by these adapters (usage access, location and background location, nearby-Wi-Fi as applicable), following `AND-004`, K2 and the answered `TRG-Q14`; manifest changes limited to what is used. Play Console declarations are listed for the release gates, not performed.
5. Adapter tests with fakes in JUnit, plus emulator runs with mock location and a controllable Wi-Fi network.

Out of scope: runtime and engines (T093), editors and permission-screen layout (T095), synchronization of Wi-Fi names or coordinates (blocked until `TRG-Q14`), Accessibility-based tracking unless T030 accepted it, store submission, Linux, iOS.

## Acceptance Criteria

1. With usage access granted, a test application's foreground time and launches reach the T093 engines; limits set on it are exhausted at the expected point on an API 36 emulator, and the effect follows `TRG-Q8`.
2. Without usage access the time and launch triggers report `unavailable` with the missing permission named; the app does not crash or assume zero usage.
3. A Wi-Fi trigger starts and ends a session when the emulator or device joins and leaves the configured network; with location permission or location services off it reports `unavailable`.
4. A geofence trigger reports enter and exit using mock locations on an emulator and survives a reboot; with background location denied it reports `unavailable` instead of inside/outside.
5. The manifest diff adds only the permissions required by the accepted mechanisms and each is listed with its purpose in the task Result. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete): physical-device evidence, and the check of devices without Google Play services.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (command from `AGENTS.md`).
- Emulator procedures for criteria 1, 3, 4 (physical-device part moved to [T156](T156-validate-on-physical-android-devices.md)): instrumentation commands do not exist yet; record the exact `adb`/Gradle commands and Android versions.
- Inspect the `AndroidManifest.xml` diff against the permission list in the Result.

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Size guard: if the three adapter families do not fit one session, report the split (usage/launch, Wi-Fi, geofence) to the orchestrator for new IDs rather than weakening the device checks. T030 mechanism evidence remains required.

## Result

The platform work remains planned. During [T159](T159-consolidate-and-publish-history.md),
the existing preparatory `InjectedWifiObservationAdapter` and its six JVM tests were recovered
from a staged worktree. The tests passed in the offline Debug unit suite. The mapper consumes
supplied facts only and preserves the distinction between an unreadable network and confirmed
departure. It has no production caller, reads no device data and adds no permissions.
All five acceptance criteria remain open.
