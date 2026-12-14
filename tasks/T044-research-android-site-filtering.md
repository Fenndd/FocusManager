---
id: T044
title: Research Android website filtering methods
milestone: M3
status: done
depends_on: ["T008"]
area: ["docs/architecture/decisions/**", "docs/spec/**", "tasks/**", "ROADMAP.md"]
---

# T044 — Research Android website filtering methods

## Goal

Produce evidence and bounded follow-up tasks for the capabilities split from the foundational platform research.

## Sources

[Android](../docs/spec/platforms/android.md) (AND-005), [websites](../docs/spec/sites.md) (SITE-001–SITE-006), owner decision E4, proposed [ADR-0010](../docs/architecture/decisions/0010-android-app-blocking-mechanisms.md) (`T008` foundation), and [T011](T011-research-opera-site-filtering.md) / proposed [ADR-0011](../docs/architecture/decisions/0011-opera-site-filtering.md) (desktop Opera uses Windows registry policy; Android Opera website filtering remains in `T044` scope).

## Scope

In scope: prototype address-bar Accessibility in Chrome, Samsung Internet, Opera and Firefox, then local VpnService/DNS filtering and browser-owned encrypted DNS bypass; check method choice and coexistence with another VPN. Review official Accessibility/VpnService store rules. Keep the two methods and their browser matrices separate in evidence, creating child research tasks if the matrix exceeds one session. Coordinate Opera-specific results with T011 rather than repeating its experiments.
Out of scope: production code, accepting limitations or selecting product defaults for the owner.

## Acceptance Criteria

1. Tested mechanisms, platform/browser versions, permissions, bypasses and remaining unknowns are recorded in a proposed ADR; untested hypotheses retain their status.
2. Each capability has a separate implementation or remaining research task, with explicit acceptance/decision gates and checks.
3. Owner-dependent decisions and ADR acceptance are recorded before dependent implementation starts.

## Checks

- Execute one bounded prototype matrix at a time; record actual commands and tested versions. Split additional independent matrices before execution when necessary.
- Verify current official platform/store sources at research time.
- Review evidence, ADR status, specification changes and follow-up task dependencies. No prototype commands exist yet.

## Open Questions

None to collect evidence/options. Research does not grant authority to change product requirements or external resources.

## Result

Completed emulator research prototype (2026-12-12; prototype execution captured in scratch logs on temporary AVD `fm_t044_api36` by the interrupted Wave 6 researcher, recovered, verified against raw emulator logs/screenshots/ADB state, cleaned up, and documented in proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) by the recovery executor using Gemini 4 Hydrogen High). ADR-0012 remains `Proposed` for owner acceptance; no production code under `src/` was modified and no product defaults were chosen.

### Verified Prototype Evidence (Android 16 / API 36 `google_apis` `x86_64` emulator, `minSdk 26`, `targetSdk 36`)

Environment: `google/sdk_gphone64_x86_64/emu64xa:16/BE2A.250530.026.F3/13894323:userdebug/dev-keys`, `adb 37.0.3-16887417`, `emulator 37.3.10.0`. Preinstalled browser: `com.android.chrome` (`versionName=133.0.6943.137`, `versionCode=694313738`). Absent from image (`pm list packages`): Samsung Internet (`com.sec.android.app.sbrowser`), Opera / Opera GX (`com.opera.browser`, `com.opera.gx`), and Firefox (`org.mozilla.firefox`).

- **Method A — Browser Address-Bar `AccessibilityService` (`com.focusmanager.siteproto/.SiteAccessibilityService`):**
  - Chrome `url_bar` (`com.android.chrome:id/url_bar`, `android.widget.EditText`, `editable=true`, `visible=true`) exposed full host, port, path, and query without scheme (including untruncated 182-char URLs and verbatim trailing-dot FQDNs such as `example.com./bypass1`, confirming trailing-dot stripping is required).
  - Chrome Incognito (`IncognitoMode = true`): `url_bar` remained readable (`FM_A11Y_URL` logged `example.com` and `wikipedia.org`) despite `FLAG_SECURE` blacking out screenshots.
  - Scroll behavior: scrolling down an article hid the Chrome toolbar (`FM_A11Y_NOURL`) until subsequent navigation restored `url_bar` and triggered blocking.
  - Measured `START u0` -> `FM_A11Y_BLOCK_ACTION` latencies: warm Chrome + `GLOBAL_ACTION_BACK` (6 runs) ~249–369 ms; cold Chrome + `GLOBAL_ACTION_BACK` (3 runs) ~3.65–3.72 s; warm Chrome + `GLOBAL_ACTION_HOME` (5 runs) ~362–648 ms; warm Chrome + `BlockingActivity` (5 runs) ~277–346 ms (`Displayed` +833 ms on initial cold launch).
- **Method B — Local DNS-only `VpnService` (`LocalDnsVpnService`, `tun0` IPv4 + IPv6):**
  - Interface (`dumpsys connectivity`): `tun0`, MTU 1500, `LinkAddresses: [ 10.120.0.2/32, fd00:120::2/128 ]`, `DnsAddresses: [ /10.120.0.1, /fd00:120::1 ]`, DNS-only routes (`10.120.0.1/32`, `fd00:120::1/128`), `protect()`-ed UDP forwarding to `8.8.8.8`.
  - In-app `InetAddress.getAllByName` (`blocked=[example.com]`): `example.com` (25 ms), `www.example.com` (16 ms), `a.b.example.com` (9 ms) failed with `UnknownHostException` (`NXDOMAIN`); `example.org` (40 ms), `wikipedia.org` (51 ms), `notexample.com` (47 ms) resolved normally.
  - Raw UDP/53 probes: `fd00:120::1` (3–7 ms) and `10.120.0.1` (3 ms) returned `rcode=3` (`NXDOMAIN`) for `example.com` and `rcode=0` for `example.org`; direct UDP/53 queries to `8.8.8.8` (34 ms) and `1.1.1.1` (18 ms) bypassed the DNS-only TUN route.
  - Chrome under default DNS-only VPN: `example.com/chromeB1` failed with `DNS_PROBE_FINISHED_NXDOMAIN`; `example.org/chromeB2` loaded.
  - **Verified bypasses & limits:** Chrome Secure DNS (DoH `https://dns.google/dns-query`) bypassed `LocalDnsVpnService` (`example.com/doh-bypass-test` loaded); direct IP-literal navigation (`172.66.147.243`) bypassed DNS filtering (while `SiteAccessibilityService` still extracted `host=172.66.147.243`); starting a second VPN (`com.focusmanager.siteproto2`) immediately fired `onRevoke()` on `com.focusmanager.siteproto`.
- **Official policy sources verified (2026-12-12):** Google Play `VpnService` policy (`support.google.com/googleplay/android-developer/answer/12564964`) and `AccessibilityService` API policy (`support.google.com/googleplay/android-developer/answer/10964491`); requirements captured in proposed `ADR-0012`.
- **Coordination with `T011` / `ADR-0011`:** Desktop Opera (`HKCU\Software\Policies\OperaSoftware\Opera`) is handled by `ADR-0011` / `T086`; Android Opera website filtering remains in `T044` / `T031`.
- **Follow-up decomposition:** Bounded production tasks and browser verification matrices for `AND-005` / `SITE-005` / `SITE-006` are assigned to [T031](T031-plan-android-enforcement.md) (which depends on `T044` and now references proposed `ADR-0012`).

### Checks & Cleanup

- Emulator logs, `dumpsys connectivity`, `pm list packages`, `dumpsys package com.android.chrome`, and raw screenshots inspected directly from `fm_t044_api36` and scratch logs: **verified**.
- Temporary AVD cleanup (`adb -s emulator-5554 emu kill`, `avdmanager delete avd -n fm_t044_api36`, `emulator -list-avds` -> only `MedicalTests_API36` present, `adb devices` empty): **verified**.
- Documentation checks (`git diff --check`, relative links): verified after Wave 6 integration.
- **Unverified / Deferred:** Samsung Internet, Android Opera, and Firefox address-bar node IDs/behavior (absent on stock image); Chrome Custom Tabs / in-app WebViews; physical Android devices (`K2` real-device gate); Play Console declaration review outcomes.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
