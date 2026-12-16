---
id: T071
title: Implement Linux content filtering and notification controls
milestone: M8
status: blocked
depends_on: ["T042", "T043", "T066", "T067"]
area: ["tasks/T071-implement-linux-content-and-notification-controls.md", "src/Linux/**", "tests/Linux/**"]
---

# T071 — Implement Linux content filtering and notification controls

## Goal

Implement Linux address/search-query keyword and website-section filtering (`CNT-001`, `CNT-002`), selective blocked-app notification hiding with local offline inbox integration (`CNT-003`), and Linux FocusManager blocking notifications with 2-second repeat suppression (`NTF-001`, `NTF-002`) once Linux development resumes.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-001`, `CNT-002`, `CNT-003`)
- [Notifications specification](../docs/spec/notifications.md) (`NTF-001`, `NTF-002`)
- [Linux platform specification](../docs/spec/platforms/linux.md) (`LNX-001`–`LNX-003`)
- [Owner decision J1](../docs/spec/decisions.md#j1-linux-development-hold) (Linux development hold)
- [Owner decision L4](../docs/spec/decisions.md#l4-registration-consent-and-deferred-content-collection) (addresses/search queries only; visible-text scanning deferred)
- [Owner decision L5](../docs/spec/decisions.md#l5-blocked-notification-viewing) (local/offline active-session Blocked notifications tab; no cloud upload; no bypass)
- [T042](T042-implement-linux-enforcement.md), [T043](T043-research-linux-folders-notifications-packaging.md), [T066](T066-implement-shared-content-rules-and-windows-filtering.md), [T067](T067-implement-windows-blocked-notifications-inbox.md)

## Scope

Scheduling hold (2026-11-18): [Owner decision J1](../docs/spec/decisions.md#j1-linux-development-hold) holds this task as `blocked` (separated by [decisions Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository), 2026-12-16). Do not start Linux research, prototypes, implementation, environment setup, or Linux-host checks until the owner explicitly decides to resume Linux work and all prerequisite gates are met. Dependency completion or a general backlog request does not lift the hold.

In scope (when Linux resumes):
1. Connect the Linux platform layer (`src/Linux/`) to the shared address/search-query keyword and website-section matching rules (`T066`), strictly excluding deferred visible-text scanning (`L4`).
2. Implement selective blocked-app notification hiding and local offline inbox capture on owner-approved Linux desktop environments (GNOME/KDE) using the mechanism accepted from `T043`, integrated with the shared SQLite inbox and Desktop **Blocked notifications** tab (`T067`), with zero cloud upload (`L5`) and without equating global Do Not Disturb to selective `CNT-003` hiding.
3. Implement Linux FocusManager blocking notifications (`NTF-001`, enabled by default with persisted setting) and 2-second repeat suppression (`NTF-002`), distinct from `CNT-003`.

Note on sizing: once the owner lifts the `J1` hold and `T043` evidence is accepted, split this task into separate one-session tasks (content filtering vs `CNT-003` suppression/inbox vs `NTF-001`/`NTF-002` delivery) before execution if the verified Linux mechanisms exceed one session.

Out of scope:
- Any Linux work while `J1` hold is active.
- General visible-text keyword scanning (`L4`) or cloud upload of notification content (`L5`).

## Acceptance Criteria

1. Linux enforcement applies shared keyword (address/search-query) and website-section rules (`CNT-001`, `CNT-002`) on owner-approved browsers/environments and cleans up on session stop.
2. Selective blocked-app notification hiding (`CNT-003`) captures notifications locally offline into the Desktop **Blocked notifications** tab during active sessions according to `T043` accepted capabilities and owner-approved retention/clearing/sensitive-content rules, without bypassing active rules or uploading content.
3. FocusManager's own Linux blocking notifications (`NTF-001`) appear by default (including when the main UI is closed, where supported), respect the settings toggle, and suppress repeats within 2 seconds (`NTF-002`).
4. Linux platform tests and manual desktop-environment checks pass on the owner-approved Linux matrix after explicit `J1` resumption.

## Checks

- Linux build/test projects (`src/Linux/`, `tests/Linux/`) do not exist yet (`T020` bootstraps them, conserved on `J1` hold).
- After explicit owner resumption of Linux work and completion of `T020`/`T042`/`T043`, run `dotnet test FocusManager.Shared.slnf`, the Linux test suite established by `T020`, and manual verification on owner-approved GNOME/KDE environments.

## Open Questions

1. **J1 scheduling hold**: When will the owner explicitly decide to resume Linux work? This scheduling gate remains unresolved independently of listed dependencies; an agent may not resolve it on the owner's behalf.
2. Owner decision required in [content.md](../docs/spec/content.md) (`CNT-003`): define retention period, user clearing behavior, and sensitive-content display behavior before implementing storage.

## Result

Blocked by the owner's Linux hold J1 (2026-12-16, decisions Q5): Linux work is held until the owner resumes it.

Not started. Created by T035 and held as `blocked` under owner decision J1. No implementation or checks have been completed.
