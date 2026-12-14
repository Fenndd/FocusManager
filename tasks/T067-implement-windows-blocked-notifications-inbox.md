---
id: T067
title: Implement Windows blocked-app notification hiding and inbox tab
milestone: M8
status: planned
depends_on: ["T117", "T021", "T018", "T050"]
area: ["tasks/T067-implement-windows-blocked-notifications-inbox.md", "src/Shared/FocusManager.Persistence.Sqlite/**", "src/Windows/FocusManager.Platform.Windows/**", "src/Windows/FocusManager.Agent/**", "src/Desktop/**", "contracts/**", "tests/Shared/**", "tests/Windows/**"]
---

# T067 — Implement Windows blocked-app notification hiding and inbox tab

## Goal

Implement Windows selective hiding and local offline storage of notifications from blocked applications, together with the dedicated Desktop **Blocked notifications** tab usable during active sessions without bypassing active rules.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-003`)
- [Owner decision L5](../docs/spec/decisions.md#l5-blocked-notification-viewing) (dedicated Blocked notifications tab usable during active sessions; local/offline only; no cloud upload; no rule bypass)
- [Owner decision L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) (offline operation)
- [Notifications specification](../docs/spec/notifications.md) (`NTF-001` — kept distinct from `CNT-003`)
- [T117](T117-research-windows-blocked-notification-suppression.md), [T021](T021-define-profile-data-model.md), [T018](T018-migrate-screens-and-remove-winui.md), [T050](T050-move-windows-storage-to-service-owned-partitions.md)

## Scope

In scope:
1. Add per-user local SQLite storage in `src/Shared/FocusManager.Persistence.Sqlite` for captured blocked-app notification records, enforcing the owner-approved retention, clearing, and sensitive-content display policy from `docs/spec/content.md`.
2. Extend `contracts/` (and regenerate C#/TypeScript types) for profile `CNT-003` toggle, listing/clearing blocked notifications, and honest capability/permission status reporting.
3. Implement Windows selective notification hiding and local capture in `src/Windows/FocusManager.Platform.Windows` and `src/Windows/FocusManager.Agent` using the mechanism accepted in `T117`, strictly scoped to the user's session and never uploading notification content to cloud storage or sync.
4. Implement the dedicated **Blocked notifications** tab in `src/Desktop/` (Tauri UI) so users can inspect hidden notifications while a session is active (as well as after), clear entries per approved policy, and view record details without launching blocked applications or opening blocked URLs.

Out of scope:
- Cloud upload or cross-device synchronization of notification content (prohibited by `L5`).
- FocusManager's own blocking notifications (`NTF-001`, `NTF-002`, owned by `T014` and `T068`).
- Android inbox implementation (owned by `T070`) and Linux implementation (owned by `T071`, on `J1` hold).

## Acceptance Criteria

1. When `CNT-003` is enabled in an active profile on Windows, notifications from blocked applications are hidden according to the mechanism accepted in `T117` and recorded locally in the user's SQLite partition without network access.
2. The Desktop UI provides a dedicated **Blocked notifications** tab accessible during an active session (not restricted to a post-session summary), displaying captured entries and respecting owner-approved retention, clearing, and sensitive-content display rules.
3. Selecting or inspecting an entry in the **Blocked notifications** tab does not launch a blocked application or bypass active website/content rules.
4. FocusManager's own blocking notifications (`NTF-001`) remain visually and functionally distinct from suppressed third-party app notifications (`CNT-003`).
5. No notification content is sent to Firebase, telemetry, or any external endpoint, and `node contracts/generate.mjs --check` passes.

## Checks

- Run `node contracts/generate.mjs --check`.
- Run `dotnet test FocusManager.Shared.slnf` (SQLite inbox persistence, retention, and clearing tests).
- Run `dotnet test FocusManager.Windows.slnf` on Windows.
- Run the Desktop UI test/build command established by `T017`/`T018` (not yet created in the repository; verify exact command once `T017` lands).
- Manual Windows verification (offline): trigger notifications from a blocked app during an active session, verify hiding and immediate visibility in the **Blocked notifications** tab, test clearing/retention, and verify clicking/inspecting an entry cannot bypass active app/site blocks.

## Open Questions

1. Owner decision required in [content.md](../docs/spec/content.md) (`CNT-003`): define retention period, user clearing behavior, and sensitive-content display behavior before implementing storage.
2. Requires acceptance of the proposed ADR from `T117` before implementation begins.

## Result

Not started. Created by T035. No implementation or checks have been completed.
