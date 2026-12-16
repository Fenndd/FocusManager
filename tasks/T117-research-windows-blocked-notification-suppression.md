---
id: T117
title: Research Windows blocked-app notification suppression and capture
milestone: M8
status: partial
depends_on: ["T058"]
area: ["tasks/T117-research-windows-blocked-notification-suppression.md", "docs/research/windows-notification-suppression.md", "docs/architecture/decisions/**", "docs/spec/content.md"]
---

# T117 — Research Windows blocked-app notification suppression and capture

## Goal

Validate whether Windows supports selective hiding and local offline capture of notifications from blocked applications per user session, and document available metadata, permissions, and honest OS limitations in a proposed ADR before implementation.

## Sources

- [Content specification](../docs/spec/content.md) (`CNT-003`)
- [Owner decision L5](../docs/spec/decisions.md#l5-blocked-notification-viewing) (dedicated local/offline Blocked notifications tab usable during active sessions; no cloud upload; opening an entry must not bypass active rules)
- [Owner decision K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) (per-user session isolation; service vs user-session helper boundary)
- [Notifications specification](../docs/spec/notifications.md) (`NTF-001`, `NTF-002` — kept distinct from `CNT-003`)
- [T058](T058-reconcile-service-design-with-owner-decisions.md)

## Scope

T121 planning update. Test OF F1–F4 on both distribution paths. Measure banner and sound exposure, preservation of unknown senders, redaction and local capture.

In scope:
1. Investigate Windows notification APIs (such as `UserNotificationListener` / Action Center APIs, packaged vs unpackaged identity requirements, and user-session helper execution) for selectively intercepting, dismissing/hiding, and locally capturing notifications from blocked applications during an active session.
2. Verify what notification metadata is actually exposed on Windows (app identity/AUMID, title, body text, timestamp), whether toast banners can be suppressed selectively per app without enabling global Focus Assist / Do Not Disturb, and what user permissions or Windows settings are required.
3. Define the local-only capture boundary (no cloud upload of notification content) and verify how viewing or interacting with captured entries avoids launching blocked applications or bypassing active site rules.
4. Record findings, exact Windows versions tested, capability gaps, and candidate designs in `docs/research/windows-notification-suppression.md` and a proposed ADR.

Out of scope:
- Production storage, capture, or UI implementation (owned by `T067`).
- Deciding product retention, clearing, or sensitive-content display policy on the owner's behalf (remains an open owner question in `docs/spec/content.md`).
- FocusManager's own blocking notifications (`NTF-001`, `NTF-002`, owned by `T014` and `T068`).
- Linux notification research (owned by `T043`, conserved under `J1` hold).

## Acceptance Criteria

1. `docs/research/windows-notification-suppression.md` records concrete Windows prototype evidence (exact Windows version, packaging context, permission prompts, app-to-rule matching accuracy, banner suppression vs Action Center removal behavior, and available metadata fields).
2. A proposed ADR under `docs/architecture/decisions/` specifies the recommended user-session mechanism (or honestly documents unavailable OS capabilities without substituting global Do Not Disturb for selective `CNT-003` hiding) and confirms zero cloud upload of notification content.
3. Any capability limitation or packaging/permission trade-off requiring owner acceptance is recorded as an explicit `> ❓ Question:` in `docs/spec/content.md` to gate `T067`.

## Checks

- Record actual prototype commands, Windows version, and observed toast/Action Center behavior in `docs/research/windows-notification-suppression.md` (no automated prototype harness exists yet).
- Verify relative Markdown links across the research note, proposed ADR, `docs/spec/content.md`, and `T067`.
- Run `git diff --check` to confirm clean formatting and no unintended source changes.

## Open Questions

Update 2026-12-16: ADR-0016 is accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). The prototype evidence of AC1 remains open, not as an ADR gate.

None

## Result

Research documented on 2026-12-12 under owner-authorized safe scoped continuation (Tier 2 working default; owner explicitly overrode executor model to Gemini 4 Hydrogen High via `inherit`; moved to `review` after orchestrator index/spec integration).

### Deliverables Written (Within Disjoint File Boundary)

- [docs/research/windows-notification-suppression.md](../docs/research/windows-notification-suppression.md) — technical research findings on `Windows.UI.Notifications.Management.UserNotificationListener`, package-identity requirements (MSIX vs. signed Sparse Package with `uap10:AllowExternalContent`), UI-thread `RequestAccessAsync()` / Settings privacy consent, Session 0 incompatibility, exposed `UserNotification` / `AppInfo` / `GetTextElements()` metadata, AUMID-to-`.exe` matching caveats, honest reactive banner-removal limits (no pre-popup prevention; no global DND substitution), `L5` zero-cloud-upload local SQLite boundary, and safe non-bypassing read-only UI rendering.
- [docs/architecture/decisions/0016-windows-notification-suppression.md](../docs/architecture/decisions/0016-windows-notification-suppression.md) (`Status: Proposed`) — proposed Windows `CNT-003` architecture placing the listener in the interactive user session (`FocusManager.SessionHelper` behind a `FocusManager.Core` port, with UI consent in the Tauri host), addressing `T079` sparse-package vs. `T080` Store MSIX trade-offs (`WIN-009` / `K1 Q14`), `NTF-001` self-exclusion, `L5` local-only persistence, and truthful capability reporting.

### Orchestrator Integration Completed

- `docs/architecture/decisions/README.md`: registered row for `0016` (`0016-windows-notification-suppression.md`, `Status: Proposed; owner acceptance pending (T117, gates T067)`).
- [docs/spec/content.md](../docs/spec/content.md) (`CNT-003` gating [T067](T067-implement-windows-blocked-notifications-inbox.md)): recorded `T117` / proposed `ADR-0016` owner questions alongside the existing retention/clearing/sensitive-content question.

### Checks Performed

- **Host Windows version (read-only PowerShell):** `verified` — `[System.Environment]::OSVersion.VersionString` = `Microsoft Windows NT 10.0.26300.0` (`Win32NT`); `HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion` = `ProductName: Windows 10 Home`, `DisplayVersion: 26H2`, `CurrentBuild: 26300`, `UBR: 10251`, `EditionID: Core`; `FocusManager.Platform.Windows.csproj` targets `net10.0-windows`.
- **Microsoft Learn documentation (`learn.microsoft.com` via `search_web`):** `verified` — checked `UserNotificationListener`, `RemoveNotification`, `UserNotification`, `AppInfo`, `NotificationBinding.GetTextElements`, `AllowExternalContent` sparse packages (min build `19041`), `AppUserModelIDs`, `FocusSessionManager`, and `ms-settings:privacy-notifications` without modifying any host Windows settings, Action Center items, or registry keys.
- **Live WinRT `UserNotificationListener` runtime prototype:** `not verified` — no C# prototype binary was built, signed, or executed on build `26300.10251` (documentation-only research boundary; live toast dismissal flash latency, multi-binary sparse-package sharing with `FocusManager.SessionHelper`, and third-party Win32 AUMID resolution remain `not verified` pending bounded prototype/implementation verification in `T067`/`T079`/`T080`).
- **Markdown link check and `git diff --check`:** `verified` (checked after final edits).

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. AC1 needs an isolated Windows prototype covering package identity, consent, app matching, banner behavior and notification removal.
