# Architecture Decision Records (ADR)

An ADR records a significant architectural decision: context, decision, and consequences.
Decisions are not rewritten retroactively. When a decision changes, write a new ADR
and mark the old one `Superseded by ADR-NNNN` (or identify the superseded part for a partial replacement).

Write an ADR for a new project or layer, a new external dependency/framework, a change in
storage/IPC/UI approach, or a change in project dependency rules.

File name: `NNNN-kebab-case-title.md`, using the next sequential number.

| ADR | Decision | Status |
|-----|---------|--------|
| [0001](0001-docs-spec-plans-layout.md) | Keep specifications, plans, and tasks in the repository under `docs/` | Accepted; task layout and workflow superseded by ADR-0008 |
| [0002](0002-shared-dotnet-code-for-android.md) | Build Android with .NET to reuse shared C# code | Superseded by ADR-0005 |
| [0003](0003-source-tree-by-platform.md) | Split sources into `Shared` / `Windows` / `Android` | Accepted, extended by ADR-0007 |
| [0004](0004-postgresql-storage.md) | PostgreSQL instead of SQLite | Superseded by ADR-0006 |
| [0005](0005-native-stack-per-platform.md) | A separate stack per platform; share the specification and test vectors | Accepted |
| [0006](0006-local-storage-and-firebase.md) | Local storage (SQLite/Room) + Firebase for the cloud | Accepted |
| [0007](0007-desktop-agent-and-tauri-ui.md) | Desktop: background C# agent + Tauri 2 / React UI | Accepted |
| [0008](0008-adopt-ai-development-infrastructure.md) | Adopt the transferred AI development infrastructure, English documentation, and root-level work tracking | Accepted |
| [0009](0009-windows-service-and-user-session-boundary.md) | Windows: LocalSystem service, per-session helper, token-based IPC authorization, separate cleanup service, immediate enforcement at every start (no start exemption). On acceptance amends ADR-0007 (UI–agent access "limited to the current user" is replaced by service-side per-user authorization). Implemented only if T157 shows the tray and Task Manager exits cannot be closed without a service (R1) | Accepted (owner, 2026-12-16; decisions R), R1 condition (T157) |
| [0010](0010-android-app-blocking-mechanisms.md) | Android: `specialUse` FGS + `UsageStatsManager` baseline, `BlockingActivity` UI, `<queries>` package visibility, optional `AccessibilityService` with fallback, immediate blocking on activation (OD D1/D2); physical devices are checked in T156 | Accepted (owner, 2026-12-16; decisions R), on emulator evidence |
| [0011](0011-opera-site-filtering.md) | Windows Opera / Opera GX: native Chromium `URLBlocklist`/`URLAllowlist` registry policy via `HKCU\Software\Policies\OperaSoftware\Opera` with startup/restart handling | Accepted by the owner on 2026-12-16 with T011 (Linux deferred under J1) |
| [0012](0012-android-website-filtering.md) | Android website filtering through a consented browser address-bar `AccessibilityService` only (OD D3, D4); the VPN and the method selector are withdrawn and kept only as history; gate moved to T114 | Accepted (owner, 2026-12-16; decisions R), on emulator evidence |
| [0013](0013-windows-strict-circumvention-limits.md) | Windows strict-mode boundaries: rely on `LocalSystem` service isolation (`ADR-0009`) for standard users, disclose `K1 Q8` admin/PPL/MSIX limits, refuse a normal service stop while any strict session is active (OA A5) through ephemeral `SERVICE_ACCEPT_STOP`, check active protection in the website uninstaller (OA A7) instead of `HKLM`/DACL locks, and allow `HKCU` `PROT-008` toggles only as opt-in with proven isolation; administrator bypass is an accepted limit (R3) | Accepted (owner, 2026-12-16; decisions R) |
| [0014](0014-android-advanced-capabilities.md) | Android advanced capabilities: `L4`-bounded shared `AccessibilityService` (`CNT-001`/`CNT-002`), `NotificationListenerService` + offline `L5` inbox (`CNT-003`), `queryEvents()`/`elapsedRealtime()`+`BOOT_COUNT`/`NetworkCallback`/`GeofencingClient` triggers (`TRG-003`–`TRG-005`), and `K2` `unsupported` `PROT-007`/`PROT-008` boundaries; no VPN; each mechanism is unverified until its task shows it on an emulator, devices in T156 | Accepted (owner, 2026-12-16; decisions R) |
| [0015](0015-windows-content-filtering.md) | Windows `CNT-001`/`CNT-002`: keep `HKCU` native site policies as baseline + URL-only companion MV3/WebExtension (`webNavigation` SPA + query decoding, `HKCU` force-install where supported, user asked to enable the extension in private mode (E3), missing-extension behavior (E4), signed data-driven section-rule catalog (E7)); T116 live evidence open, not a gate | Accepted (owner, 2026-12-16; decisions R) |
| [0016](0016-windows-notification-suppression.md) | Windows `CNT-003`: user-session `UserNotificationListener` in `SessionHelper` (MSIX/signed Sparse Package `19041+` gate), honest reactive Action Center dismissal without global DND substitution, unidentified notifications left visible (F2), seven-day default retention (F3), both website and Store channels (F4), and `L5` local-only non-bypassing capture; T117 prototype evidence open, not a gate | Accepted (owner, 2026-12-16; decisions R) |

[Owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14), [Q](../../spec/decisions.md#q-owner-answers-to-the-acceptance-queue--2026-12-16) and [R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16) apply to ADR-0009 through ADR-0016. The owner accepted these ADRs on 2026-12-16, and [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md) aligned their texts with the decisions. Proposal text that was kept for history is marked as historical in the ADR; where any text conflicts with O, Q or R, the decisions govern. See each ADR's dated notice.

## Template

```markdown
# ADR-NNNN: Title

- Status: Proposed | Accepted | Superseded by ADR-NNNN
- Date: YYYY-MM-DD

## Context
The problem and constraints.

## Decision
What was decided.

## Alternatives
What was considered and why it was rejected.

## Consequences
What becomes easier or harder, and what tasks arise.
```
