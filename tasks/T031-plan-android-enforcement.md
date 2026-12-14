---
id: T031
title: Plan Android application and website enforcement
milestone: M3
status: done
depends_on: ["T008", "T009", "T044"]
area: ["tasks/**", "ROADMAP.md", "docs/spec/platforms/android.md", "docs/spec/study-mode.md", "docs/spec/apps.md"]
---

# T031 — Plan Android application and website enforcement

## Goal

Create executable Android enforcement tasks from the foundation research and skeleton.

## Sources

[Android](../docs/spec/platforms/android.md) (AND-002–AND-005, AND-007), [applications](../docs/spec/apps.md), [sites](../docs/spec/sites.md), [sessions](../docs/spec/study-mode.md) (SM-002–SM-006), proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`T008` emulator evidence: `specialUse` FGS + `UsageStatsManager` baseline with `SYSTEM_ALERT_WINDOW` BAL gate on API 29+, `BlockingActivity` UI instead of `TYPE_APPLICATION_OVERLAY`, `<queries>` essential-app resolution, optional `AccessibilityService` with fallback, and `BOOT_COMPLETED` recovery), and proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) (`T044` emulator evidence: Chrome `url_bar` `AccessibilityService` + DNS-only local `VpnService` `NXDOMAIN`, DoH/IP-literal/single-slot boundaries, and unverified Samsung Internet/Opera/Firefox node IDs).

## Scope

In scope: create separate tasks for installed-app selection/enforcement and system exceptions, accessibility website filtering, VPN filtering/method choice, permission/battery onboarding, and restart/session integration. Resolve Android snapshot semantics and essential-app defaults with the owner before dependent implementation. Include shared vectors and offline checks.
Out of scope: implementing all these features in this planning task; advanced features are researched in T030.

## Acceptance Criteria

1. Each listed feature has a bounded implementation task with actual prerequisite outputs, paths and observable checks.
2. SM-003 Android snapshot and APP-007 defaults are decided by the owner or explicitly gate the affected tasks.
3. The resulting tasks cover both website methods and SITE-006 bypass handling, without claiming prototype results as production completion.

## Checks

- Compare child tasks against T008 results and all listed specification IDs.
- Validate graph/readiness, task size and emulator/device check plans.

## Open Questions

Four gating questions/approvals apply to the `T110`–`T115` implementation backlog (none decided or assumed by this planning task; completing `T031` leaves them gated in the child tasks and proposed specification updates):

1. **`ADR-0010` & `ADR-0012` owner acceptance + `K2` real-device validation:** Both [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) and [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) remain `Proposed` with emulator-only evidence (API 26/29/36); per [K2](../docs/spec/decisions.md#k2-android-protection-and-validation), real-device/OEM validation is required before final ADR acceptance (`T110`–`T115`).
2. **`SM-003` Android foreground-at-start snapshot semantics:** [K2](../docs/spec/decisions.md#k2-android-protection-and-validation) excludes desktop background-app snapshots on Android; owner decision is still needed in [study-mode.md](../docs/spec/study-mode.md#sm-003-already-open-items-are-not-blocked) on whether a forbidden app already in the foreground when a session starts is blocked immediately or granted a single foreground-only exemption (`T111`).
3. **`AND-003` Android 8–9 fallback mappings & `APP-007` OEM verification:** Ordinary defaults are already resolved by `T061` (`L6`: Contacts, default SMS, Clock, Calculator), while technical `PackageManager`/`Intent` fallbacks for Android 8–9 (`API 26–28`) without `RoleManager` and device-specific emergency-dialer mappings remain flagged in [android.md](../docs/spec/platforms/android.md#and-003-system-applications) (`T110`).
4. **`AND-005` default method & `SITE-006` DoH-in-VPN boundary:** Owner confirmation is needed on the initial default `AND-005` method before user choice and on VPN-only handling when browser Secure DNS (DoH) / IP literals bypass DNS-only `VpnService` (`T112`, `T113`). Also, Samsung Internet, Android Opera, and Firefox address-bar Accessibility node IDs remain unverified until `T114`.

## Result

Planning decomposition completed on 2026-12-12 (Tier 2 working default; owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`; `T031` remains `in_progress` for orchestrator review, validation, and shared-file integration).

Created six `planned` child tasks in M3 (`T110`–`T115`; no production code under `src/`, no ADR acceptance, and no product decision made):

| Task | Scope & Deliverables | Requirements | Depends on | Explicit Gates |
| --- | --- | --- | --- | --- |
| [T110](T110-implement-android-installed-app-picker-and-exceptions.md) | Installed-app picker (`<queries>`, no `QUERY_ALL_PACKAGES`), package-name Room storage, `APP-007`/`L6` removable **Default Exceptions** + non-removable **Protected System Components**, Android 8–9 fallbacks | `AND-002`, `AND-003`, `APP-002`, `APP-005`, `APP-006`, `APP-007`, `GEN-002`, `GEN-005` | `T008`, `T009` | `ADR-0010` acceptance, `K2` real-device package check, `AND-003` API 26–28 fallback mapping |
| [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md) | `specialUse` FGS + `UsageStatsManager` 250 ms polling + `BlockingActivity` + API 29+ `SYSTEM_ALERT_WINDOW` BAL gate + optional `AccessibilityService` fallback + `BOOT_COMPLETED` recovery + `SM-002`–`SM-005` + `empty-lists.json` (`app`) + recorder hook | `AND-001`, `AND-006`, `APP-001`, `APP-002`, `APP-004`, `SM-001`–`SM-006` | `T008`, `T009`, `T110` | `ADR-0010` acceptance, `K2` real-device check, `SM-003` foreground-at-start owner decision, Play `specialUse` declaration (`T082`) |
| [T112](T112-implement-android-site-vectors-and-method-selector.md) | Gradle `test-vectors/` consumer wiring (`site-matching.json`, `site-normalization.json`, `empty-lists.json` `site` cases), Kotlin `SiteInputNormalizer` & `SiteRuleMatcher`, website Room editor (`SM-006`), `AND-005` method selector + active-VPN suggestion | `AND-005`, `SITE-002`, `SITE-003`, `SITE-004`, `SM-005`, `SM-006`, `GEN-002`, `GEN-005` | `T009`, `T044` | `ADR-0012` acceptance, `AND-005` default mode question, `K2` real-device active-VPN check |
| [T113](T113-implement-android-local-dns-vpn-site-filtering.md) | Local DNS-only `VpnService` (`10.120.0.1/32`, `fd00:120::1/128`, `protect()` UDP forwarding, synthesized `NXDOMAIN`), `VpnService.prepare()`, `onRevoke()` single-slot handling, prominent Play disclosure, truthful `DoH`/IP-literal boundaries, `BOOT_COMPLETED` / session sync | `AND-005`, `SITE-001`, `SITE-002`, `SITE-004`, `SITE-006`, `SM-001`–`SM-005`, `PROT-009` | `T009`, `T044`, `T111`, `T112` | `ADR-0012` acceptance, `K2` real-device check, `SITE-006` DoH-in-VPN owner question, Play `VpnService` declaration (`T082`) |
| [T114](T114-implement-android-browser-accessibility-site-filtering.md) | Browser address-bar `AccessibilityService` (`com.android.chrome:id/url_bar` verified + Incognito + trailing dot), Samsung Internet / Android Opera / Firefox node verification matrix, `SITE-006` unsupported-browser app blocking, Play disclosure & Android 17 APM graceful degradation | `AND-005`, `SITE-001`, `SITE-005`, `SITE-006`, `SM-004`, `SM-005`, `GEN-002` | `T009`, `T044`, `T111`, `T112` | `ADR-0012` acceptance, `K2` real-device check, Samsung/Opera/Firefox node verification, Play Accessibility declaration (`T082`) |
| [T115](T115-implement-android-permission-onboarding-and-battery-guide.md) | `AND-004` first-launch permission onboarding & live degraded-feature diagnostics (Usage Access, Overlay, Notifications, VPN, optional Accessibility), `AND-007` battery check (`ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS`) & localized EN/RU OEM guides | `AND-004`, `AND-007`, `GEN-002`, `GEN-005` | `T008`, `T009`, `T111`, `T113`, `T114` | `ADR-0010` & `ADR-0012` acceptance, `K2` real-device OEM settings check, `T083` onboarding/TalkBack release audit |

### Downstream `T031` Reference Mapping (for Orchestrator Integration)

Existing M6–M12 tasks currently reference `T031` as a planning placeholder and should reference the concrete M3 implementation children (`T110`–`T115`) when integrated:
- **`T093` (M6 Android trigger runtime):** replace/supplement `T031` with `T111` (session lifecycle in `FocusSessionService` and `BOOT_COMPLETED` recovery).
- **`T094` (M6 Android usage, launch, Wi-Fi & geofence adapters):** replace/supplement `T031` with `T111`, `T115` (UsageStats baseline + permission/onboarding flow).
- **`T103` (M7 Android protection flows & truthful warnings):** replace/supplement `T031` with `T111`, `T115` (session/recovery gating in `FocusSessionService` + truthful permission/capability status).
- **`T107` (M9 Android local statistics store & collection):** replace/supplement `T031` with `T110`, `T111`, `T113`, `T114`, `T115` (app identity, session lifecycle & app/site blocked-attempt recorder hooks, and Usage Access onboarding; resolves `T107` Open Question #2).
- **`T069` (M8 Android keyword & section filtering):** replace/supplement `T031` with `T111`, `T112`, `T114` (`BlockingActivity`, shared rule vector consumer setup, and browser `AccessibilityService`).
- **`T070` (M8 Android notifications & blocked inbox):** replace/supplement `T031` with `T111`, `T115` (`FocusSessionService` blocking events and permission onboarding).
- **`T082`, `T083`, `T084` (M12 release, bilingual onboarding, cross-platform parity):** require `T110`–`T115` completion and acceptance (replacing the `T031` planning gate once `T031` closes).

### Checks

- Static validation script (PowerShell): verified YAML front matter (`id`, `title`, `milestone: M3`, `status: planned`, `depends_on`, `area`), 7-section `TASK_FORMAT.md` structure, acyclic dependency graph (`T110`–`T115`), existing relative Markdown link targets, and `git diff --check` after final edits (recorded in orchestrator return).
- Shared files outside `T031` scope (`ROADMAP.md`, `STATUS.md`, `docs/engineering/REQUIREMENT_COVERAGE.md`, `docs/spec/**`, `src/**`) were intentionally NOT modified; exact proposed updates for `ROADMAP.md`, `REQUIREMENT_COVERAGE.md`, and `docs/spec/` `> ❓ Question:` entries are returned to the orchestrator.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
