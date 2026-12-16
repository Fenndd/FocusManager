---
id: T095
title: Implement Android trigger editors and status screens
milestone: M6
status: planned
depends_on: ["T093", "T094", "T032"]
area: ["src/Android/app/src/main/java/com/focusmanager/android/ui/triggers/**", "src/Android/app/src/main/res/values/strings_triggers.xml", "src/Android/app/src/main/res/values-ru/strings_triggers.xml", "src/Android/app/src/test/java/com/focusmanager/android/ui/triggers/**", "tasks/T095-*"]
---

# T095 — Implement Android trigger editors and status screens

## Goal

Let an Android user configure a profile's ways to start (manual timer, schedules, time and launch limits, Wi-Fi networks, geofences) in Jetpack Compose and see truthful trigger and permission status, in English and Russian.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`–`TRG-006`; answered `TRG-Q2`, `TRG-Q4`, `TRG-Q11`, `TRG-Q13`, `TRG-Q14`), [profiles.md](../docs/spec/profiles.md) (`PRF-003`), [protection.md](../docs/spec/protection.md) (`PROT-006`)
- [android.md](../docs/spec/platforms/android.md) (`AND-004` missing-permission guidance), owner decisions [A5](../docs/spec/decisions.md) (English and Russian) and [K2](../docs/spec/decisions.md#k2-android-protection-and-validation)
- Schema `ProfileTriggers` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json); [T093](T093-implement-android-trigger-runtime.md), [T094](T094-implement-android-usage-network-and-geofence-adapters.md), [T032](T032-plan-profile-runtime-and-editors.md) (its Android profile-editor children provide the host screen)

## Scope

In scope:
1. Compose editors for each trigger kind with validation matching the schema limits and the answered `TRG-Q4` time rules; a place picker or coordinate-and-radius input for geofences following `TRG-Q13`, and a Wi-Fi network selection that does not store more than `TRG-Q14` allows.
2. Timer start control with extend/pause behavior from `TRG-Q2`, and editing during an active session following `TRG-Q11` and the profile's protection level (enforced by the runtime, shown by the UI).
3. Status view: active trigger reasons, remaining timer/next transition, budget and launch usage, and per-trigger `unavailable` states with a guided link to the missing permission (`AND-004`).
4. English and Russian strings in the trigger-specific resource files; ViewModel/unit tests and Compose UI tests.

Out of scope: runtime and adapters (T093, T094), account synchronization of trigger definitions, protection challenge screens (T034 children), desktop UI (T092), iOS, Linux.

## Acceptance Criteria

1. Each trigger kind can be created, edited, disabled and deleted from the UI and the stored value validates against the schema fields (checked by unit tests using the same sample values as `contracts/examples/profile-model/valid/`).
2. Invalid input (no weekday, disallowed equal times, limit out of range, radius out of range, empty SSID) is rejected inline with localized messages; a localization test confirms every trigger string exists in `values` and `values-ru`.
3. With a permission missing, the affected trigger shows the unavailable state and a working link to grant it; with it granted the state updates without restarting the app.
4. Starting a 30-minute timer shows remaining time from the runtime, and the same state is shown after process restart; editing a trigger in an active strict-level session is refused by the runtime with the UI showing the reason.
5. Screens render on an emulator in both languages with large font and dark theme without clipped controls (screenshots recorded in the Result).

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (command from `AGENTS.md`; extend `LocalizationResourcesTest` or add an equivalent for the new files).
- Compose UI/instrumentation test commands do not exist yet; the task adds and records them. Emulator runs for criteria 3–5 are required (K2). Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Use P1 C3.1 for overnight, overlap, all-day and skipped/repeated hours.

Confirm the host editor, navigation and area against T032 Android editor tasks before readiness.

## Result

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
