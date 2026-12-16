---
id: T030
title: Research Android content triggers and protection
milestone: M3
status: done
depends_on: ["T008"]
area: ["docs/spec/platforms/android.md", "docs/architecture/decisions/**", "tasks/**", "ROADMAP.md"]
---

# T030 — Research Android content triggers and protection

## Goal

Validate advanced Android mechanisms separately from the application/site foundation.

## Sources

[Content](../docs/spec/content.md) (CNT-001–CNT-003), [triggers](../docs/spec/triggers.md) (TRG-003–TRG-005), [protection](../docs/spec/protection.md) (PROT-007, PROT-008), [Android](../docs/spec/platforms/android.md), and proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`T008` confirmed `am force-stop` terminates both FGS and `AccessibilityService`, and Google Play Accessibility policy prohibits anti-disable/anti-uninstall outside parental/enterprise contexts; `PROT-007`/`PROT-008` remain in research here).

## Scope

In scope: one bounded prototype question at a time for content recognition, notification hiding, usage/launch tracking, geofence/Wi-Fi and strict-mode capabilities. Record version/device evidence, permissions, bypasses and current official store requirements. Create separate research child tasks before executing a matrix too large for one session.
Out of scope: production feature implementation or weakening requirements without owner approval.

## Acceptance Criteria

Owner constraint (T061, L4): general keyword scanning of visible on-screen/page text is deferred and not
currently considered. Preserve separately requested address/search-query matching and section recognition;
research for those features must stay within K2's per-purpose permission/policy boundaries. Do not treat the
broader content title as authorization to restart the deferred screen-text feature.

1. Each advanced capability has evidence or a named remaining research task; untested hypotheses retain research status.
2. Accepted mechanisms have separate implementation tasks per capability, permission flow and checks; unresolved feasibility/owner choices remain explicit.

## Checks

- Record actual prototype commands, Android/browser/device versions and outcomes.
- Check current official platform/store sources when researching. Review generated task scopes, dependencies and specification status evidence.

## Open Questions

None

## Result

Primary-source feasibility and Google Play policy research completed on `2026-12-12` (`documentation-only`; Tier 2 working-default assignment with owner model override to Gemini 4 Hydrogen High via `inherit`; `status: review` after orchestrator integration into `decisions/README.md`, `android.md`, `content.md`, `protection.md`, `triggers.md`, `ROADMAP.md`, and `STATUS.md`):

- **Deliverables created:**
  - [android-advanced-capabilities.md](../docs/research/android-advanced-capabilities.md) — full `API 26–36+` (plus Android 17 / `API 37` forward-risk) primary-source matrix, permissions, background limits, Play Store policy gates, bypasses, task mapping, and proposed spec updates/questions.
  - Proposed [ADR-0014](../docs/architecture/decisions/0014-android-advanced-capabilities.md) (`Status: Proposed`) — architectural boundaries for `CNT-001`–`CNT-003`, `TRG-003`–`TRG-005`, and `PROT-007`–`PROT-009` under `K2`, `L2`, `L4`, and `L5`.
- **Key findings (documented from `developer.android.com` & `support.google.com/googleplay/android-developer`, `2026-12-12`; `L4` general visible-text scanning excluded):**
  - `CNT-001` / `CNT-002`: Extend the single optional `AccessibilityService` (`ADR-0010`/`ADR-0012`, `isAccessibilityTool` omitted) strictly to verified browser address bars, scoped search fields, and deterministic app-section nodes (`DNS-only VpnService` cannot inspect URL paths or search queries). Pair `CNT-002` with offline-capable local bundled/updated rule definitions (`L2`) and guard against `ACCESS_RESTRICTED_SETTINGS` (API 33+ sideloaded), `accessibilityDataSensitive` (API 34+), and Android 17 `AdvancedProtectionManager` (`API 37`).
  - `CNT-003` (`L5`): Use `NotificationListenerService` with `cancelNotification(key)` (not `snoozeNotification`) + local-only Room storage for the active-session **Blocked notifications** tab, excluding FocusManager itself, calls, alarms, and critical ongoing notifications; never store or invoke third-party `contentIntent`; handle Android 15+ (`API 35+`) `RECEIVE_SENSITIVE_NOTIFICATIONS` OS redaction of OTP/sensitive notifications truthfully.
  - `TRG-003` / `TRG-004` (`PROT-010`): Incrementally ingest `UsageStatsManager.queryEvents()` into Room (`OBSERVE_APP_USAGE` is `signature|privileged`; `queryUsageStats()` buckets misalign with custom reset hours); use `SystemClock.elapsedRealtime()` + `Settings.Global.BOOT_COUNT` and `SCHEDULE_EXACT_ALARM` (`canScheduleExactAlarms()` + inexact fallback; `USE_EXACT_ALARM` prohibited for non-Alarm/Calendar apps). Note `UsageStatsManager` measures package-level time only (`TRG-Q9`).
  - `TRG-005`: Wi-Fi uses `ConnectivityManager.NetworkCallback(FLAG_INCLUDE_LOCATION_INFO)` (API 31+) / `WifiManager.connectionInfo` (API 26–30), treating `<unknown ssid>` as `unavailable`; `T094` must empirically test whether `NEARBY_WIFI_DEVICES` (`neverForLocation`) suffices for `WifiInfo.getSSID()` on API 33–36 or `ACCESS_FINE_LOCATION` + `ACCESS_BACKGROUND_LOCATION` is required. Geofencing uses `GeofencingClient` (`PendingIntent.FLAG_MUTABLE`, `>= 100 m` radius, `BOOT_COMPLETED` re-registration) under Play's `ACCESS_BACKGROUND_LOCATION` declaration/disclosure/video rules, with non-GMS devices reporting `unavailable` unless `TRG-Q13` selects `LocationManager.addProximityAlert`.
  - `PROT-007` / `PROT-008` (`K2`): Both are **`unsupported`** under Play-compliant consumer self-control (`H1`, `K2`): Play Accessibility policy forbids anti-disable/anti-uninstall; consumer `DeviceAdminReceiver` grants no removal protection on API 24+ and Device Abuse policy forbids consumer anti-uninstall locks; `UsageStatsManager` cannot isolate Settings fragments and is bypassed by Safe Mode / `am force-stop` / Play Store / Launcher uninstall. `T103` surfaces truthful `PROT-009` warnings instead.
- **Task mapping:** Existing planned tasks already cover every slice (`T069`, `T070`, `T093`, `T094`, `T095`, `T103`, `T114`, `T082`); no duplicate tasks were created.
- **Verification & limitations:**
  - Primary-source Android/Play documentation: **verified** (`2026-12-12`).
  - Emulator & physical-device runtime validation (`K2`): **not verified** in `T030` (documentation-only pass; no emulator APK or physical-device execution was run here). Runtime/device verification remains required in `T069`, `T070`, `T093`, `T094`, and `T103`.
  - Relative Markdown link validation and `git diff --check` on the three touched files: **verified** (see final check output).

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. The documentation research is usable. The prototype check lacks device commands and observations. Collect the evidence via T069, T070, T093, T094 and T103 before claiming runtime support.

Accepted by the owner on 2026-12-16 in chat, with the answers recorded in [Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository). Accepted as research. Runtime evidence is owned by T069, T070, T093, T094 and T103; physical-device evidence is collected in the final device validation task.
