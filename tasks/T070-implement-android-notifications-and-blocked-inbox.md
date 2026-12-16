---
id: T070
title: Implement Android blocking notifications and Blocked notifications tab
milestone: M8
status: planned
depends_on: ["T030", "T031", "T021"]
area: ["tasks/T070-implement-android-notifications-and-blocked-inbox.md", "src/Android/**"]
---

# T070 — Implement Android blocking notifications and Blocked notifications tab

## Goal

Implement Android selective hiding and local offline Room storage of blocked-app notifications with the active-session **Blocked notifications** tab (`CNT-003`), plus FocusManager's own configurable blocking notifications and 2-second repeat suppression (`NTF-001`, `NTF-002`).

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-003`)
- [Notifications specification](../docs/spec/notifications.md) (`NTF-001`, `NTF-002`)
- [Owner decision L5](../docs/spec/decisions.md#l5-blocked-notification-viewing) (dedicated local/offline Blocked notifications tab usable during active sessions; no cloud upload; opening an entry must not bypass active rules)
- [Owner decision K2](../docs/spec/decisions.md#k2-android-protection-and-validation) (policy compliance, persistent foreground-service notification distinction, emulator verification; physical-device verification moved to [T156](T156-validate-on-physical-android-devices.md) per [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository))
- [Owner decision E8](../docs/spec/decisions.md#e8-blocking-notifications-) (blocking notifications enabled by default, disableable in settings)
- [T030](T030-research-android-advanced-capabilities.md), [T031](T031-plan-android-enforcement.md), [T021](T021-define-profile-data-model.md)

## Scope

In scope:
1. `CNT-003` (suppressed third-party app notifications): implement `NotificationListenerService`-based selective hiding/dismissal and local offline Room storage per `T030` evidence, enforcing owner-approved retention, user clearing, and sensitive-content display rules from `docs/spec/content.md`, with zero cloud upload.
2. Build the Compose **Blocked notifications** tab in `src/Android/` usable during active blocking sessions (not merely a post-session summary), ensuring inspecting or tapping an entry cannot launch a blocked app or bypass active site/content rules.
3. `NTF-001` & `NTF-002` (FocusManager's own blocking notifications): implement a dedicated Android notification channel (distinct from both `CNT-003` and the persistent foreground-service notification under `K2`), enabled by default with a persisted settings toggle, and 2-second repeat suppression across blocked apps, websites, and content items.

Note: if `T030` reveals OEM-specific `NotificationListenerService` complexity that exceeds one working session alongside `NTF-001`/`NTF-002`, split `NTF-001`/`NTF-002` into a separate task before implementation starts.

Out of scope:
- Cloud upload or synchronization of notification content (prohibited by `L5`).
- Android keyword and section filtering (`CNT-001`, `CNT-002`, owned by `T069`).
- Desktop/Windows (`T014`, `T067`, `T068`) and Linux (`T071`, on `J1` hold) implementations.

## Acceptance Criteria

1. When `CNT-003` is enabled in an active profile on Android, notifications from blocked apps are hidden and stored locally in Room while offline, and remain inspectable during the active session in the **Blocked notifications** tab.
2. Opening or tapping an entry in the **Blocked notifications** tab does not launch a blocked application or bypass active site/content rules; retention, clearing, and sensitive-content display follow the owner-approved policy in `docs/spec/content.md`, and no notification content is uploaded to cloud/telemetry.
3. FocusManager blocking notifications (`NTF-001`) appear by default stating what was blocked and why, can be disabled in settings, remain distinct from both `CNT-003` and any foreground-service notification, and suppress repeated notifications/log entries for the same item within 2 seconds (`NTF-002`).
4. Emulator checks (`K2`) confirm `NotificationListenerService` permission handling, active-session inbox viewing, bypass resistance, and `NTF-001`/`NTF-002` behavior. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Checks

- Android Gradle unit and Room persistence test commands are not yet created in this repository (`T009` bootstraps `src/Android/`); once `T009` lands, run the Gradle unit/instrumentation tests for Room inbox retention/clearing and 2-second repeat suppression.
- Emulator verification (`K2`): grant notification-listener access, trigger notifications from a blocked app during an active offline session, verify hiding and active-session **Blocked notifications** tab display, test tap/bypass prevention, and verify `NTF-001`/`NTF-002` toggle and 2-second suppression. Physical-device part moved to [T156](T156-validate-on-physical-android-devices.md) (blocked until main development is complete).

## Open Questions

1. Apply [F1–F4](../docs/spec/decisions.md#of-notifications) and test each retention option, manual deletion, OS redaction and local-only access.
2. Requires accepted `T030` feasibility/permission evidence before implementation begins.

## Result

Not started. Created by T035. No implementation or checks have been completed.
