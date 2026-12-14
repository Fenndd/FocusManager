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
| [0009](0009-windows-service-and-user-session-boundary.md) | Windows: LocalSystem service, per-session helper, token-based IPC authorization. If accepted, amends ADR-0007 (UI–agent access "limited to the current user" is replaced by service-side per-user authorization) | Proposed; owner acceptance pending (T027) |
| [0010](0010-android-app-blocking-mechanisms.md) | Android: `specialUse` FGS + `UsageStatsManager` baseline, `BlockingActivity` UI, `<queries>` package visibility, optional `AccessibilityService` with fallback | Proposed; owner acceptance pending (T008; real-device K2 check deferred) |
| [0011](0011-opera-site-filtering.md) | Windows Opera / Opera GX: native Chromium `URLBlocklist`/`URLAllowlist` registry policy via `HKCU\Software\Policies\OperaSoftware\Opera` with startup/restart handling | Proposed; owner acceptance pending (T011; Linux deferred under J1) |
| [0012](0012-android-website-filtering.md) | Android: optional browser address-bar `AccessibilityService` (`url_bar` verified on Chrome) + DNS-only local `VpnService` (`10.120.0.1`/`fd00:120::1`, `NXDOMAIN`), with explicit DoH/IP-literal and single-VPN-slot boundaries | Proposed; owner acceptance pending (T044; Samsung Internet/Opera/Firefox & real-device K2 check unverified) |
| [0013](0013-windows-strict-circumvention-limits.md) | Windows strict-mode boundaries: rely on `LocalSystem` service isolation (`ADR-0009`) for standard users, disclose `K1 Q8` admin/PPL/MSIX limits, prefer ephemeral `SERVICE_ACCEPT_STOP` and live uninstaller checks over `HKLM`/DACL locks, and gate optional `HKCU` `PROT-008` toggles | Proposed; owner acceptance pending (`T099`, `P8`, `G-STOP-1`) |
| [0014](0014-android-advanced-capabilities.md) | Android advanced capabilities: `L4`-bounded shared `AccessibilityService` (`CNT-001`/`CNT-002`), `NotificationListenerService` + offline `L5` inbox (`CNT-003`), `queryEvents()`/`elapsedRealtime()`+`BOOT_COUNT`/`NetworkCallback`/`GeofencingClient` triggers (`TRG-003`–`TRG-005`), and `K2` `unsupported` `PROT-007`/`PROT-008` boundaries | Proposed; owner acceptance pending (`T030`; emulator/device runtime checks deferred to `T069`/`T070`/`T093`/`T094`/`T103`) |
| [0015](0015-windows-content-filtering.md) | Windows `CNT-001`/`CNT-002`: keep `HKCU` native site policies as baseline + URL-only companion MV3/WebExtension (`webNavigation` SPA + query decoding, `HKCU` force-install/private-mode policy where supported, fail-closed heartbeat, data-driven section-rule catalog) | Proposed; owner acceptance pending (`T116`, gates `T066`) |
| [0016](0016-windows-notification-suppression.md) | Windows `CNT-003`: user-session `UserNotificationListener` in `SessionHelper` (MSIX/signed Sparse Package `19041+` gate), honest reactive Action Center dismissal without global DND substitution, and `L5` local-only non-bypassing capture | Proposed; owner acceptance pending (`T117`, gates `T067`) |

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
