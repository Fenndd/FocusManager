# ADR-0012: Android Website-Filtering Mechanism (Consented Address-Bar Accessibility)

> **Owner update, 2026-12-14 (T121).** D3 withdraws the VPN and dual-method design. Retain prototype evidence only. The decision text below states the consented address-bar design (D3, D4); the dual-method proposal is kept only as history. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text is under "Historical proposal (superseded)". Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-12

## Context

[Android specification `AND-005`](../../spec/platforms/android.md#and-005-choosing-the-website-filtering-method) and owner decisions [OD D3 and D4](../../spec/decisions.md#od-android) govern. D3 supersedes the earlier decision E4 and the dual-method proposal of this ADR: FocusManager has no VPN, DNS tunnel, VPN permission, VPN detection or method selector. It uses the simplest effective supported-browser address-bar method, with user consent, validated per browser. [Owner decision K2](../../spec/decisions.md#k2-android-protection-and-validation) requires Google Play policy compliance and explicit per-feature Accessibility disclosure and approval. Decision Q5 of 2026-12-16 moves physical-device evidence to the final validation task [T156](../../../tasks/T156-validate-on-physical-android-devices.md).

In addition:
- `SITE-002` requires host/subdomain matching (`example.com` matches `example.com` and `*.example.com`), case-insensitive matching, and ignoring scheme/path/port (`I3`).
- `SITE-005` names Android Chrome, Samsung Internet, Opera, and Firefox as the initial supported browser list; `SITE-006` requires blocking unsupported browsers during site-restricted sessions.
- Desktop Opera ([ADR-0011](0011-opera-site-filtering.md), `T011`) uses Windows registry enterprise policy (`HKCU\Software\Policies\OperaSoftware\Opera`) and is separate from Android Opera website filtering, which belongs to `T044` and `T114`.

`T044` prototyped the address-bar method (and, before D3, a local DNS method) on a headless Android 16 (API 36) `google_apis` `x86_64` emulator using throwaway prototype APKs (`com.focusmanager.siteproto` and `com.focusmanager.siteproto2`, `minSdk 26`, `targetSdk 36`). The prototype evidence is kept below as history.

## Decision

The owner accepted this ADR on 2026-12-16 ([decisions R2](../../spec/decisions.md#r2-android-adrs)), on emulator evidence, for consented address-bar filtering only.

1. **Method: browser address-bar `AccessibilityService`, with consent (OD D3).**
   - Monitor `TYPE_WINDOW_STATE_CHANGED` and `TYPE_WINDOW_CONTENT_CHANGED` (`canRetrieveWindowContent="true"`, `isAccessibilityTool` omitted / `false`) only for explicitly supported browser packages (`SITE-005`).
   - Extract the address-bar node (`com.android.chrome:id/url_bar` on Chrome), normalize host text (stripping trailing FQDN dots and handling missing schemes, ports, paths, and queries), evaluate against active profile website rules, and block via `BlockingActivity` (optionally paired with `GLOBAL_ACTION_BACK` or `GLOBAL_ACTION_HOME`).
   - Requires prominent in-app disclosure and consent and Play Console Accessibility Permission Declaration approval (`ADR-0010`). It shares the single FocusManager Accessibility entry that other purpose-specific features use.
   - The browser-package list covers only browsers whose address-bar node IDs and behavior are verified per browser. Chrome is verified on the emulator; Samsung Internet, Opera and Firefox require verification in `T114` before support is claimed. Unverified or other browsers remain subject to `SITE-006`.
   - There is no VPN, DNS tunnel, VPN permission, VPN detection or method selector.
2. **Limitation handling (OD D4).** The accepted limitation handling applies to actual filtering gaps. In ordinary mode FocusManager warns and guides the user. In strict mode working protection is required before activation, or unsupported browsers are blocked under `SITE-006`. There is no VPN-only path.
3. **Honest limits (`SITE-006` / `PROT-009`).**
   - **Chrome toolbar scroll-hide:** While scrolling a loaded page in Chrome, the `url_bar` node collapses out of the Accessibility tree until navigation or toolbar reveal. The method therefore detects navigations and address-bar transitions; it is not a post-load scroll guard.
   - **Per-browser dependency:** The method depends on each browser's node IDs and must be re-verified across browser updates. It stops working if the user declines or disables Accessibility, if an OEM disables it, or under Android 17 Advanced Protection Mode; FocusManager then reports the gap under item 2 and does not claim protection.
4. **Desktop vs. Android Opera boundary.** Desktop Opera / Opera GX uses native Chromium registry policy (`T011`, `ADR-0011`, `T086`). Android Opera cannot use Windows registry policies and is governed by `AND-005` (address-bar node verification in `T114`).
5. **Gate and tasks.** The gate of this ADR moved from `T112` to [T114](../../../tasks/T114-implement-android-browser-accessibility-site-filtering.md), where real blocking is implemented; `T112` (site rule vectors) does not depend on it.
6. **Device and release evidence (Q5, R2).** Physical-device behavior is collected in the final validation task `T156`; the ADR is revisited if a mechanism fails there. The Google Play Console review outcome is a release condition owned by `T082`, not a condition of this ADR.

## Historical proposal (superseded by OD D3, 2026-12-14)

This section and the evidence below are kept as history. The dual-method proposal, including Method B (a local DNS `VpnService`), is withdrawn and is not a requirement.

**Withdrawn dual-method architecture (implementing the earlier `AND-005` / `E4`):**
   - **Method A — Browser Address-Bar `AccessibilityService` (optional, Play-gated):**
     - Monitor `TYPE_WINDOW_STATE_CHANGED` and `TYPE_WINDOW_CONTENT_CHANGED` (`canRetrieveWindowContent="true"`, `isAccessibilityTool` omitted / `false`) only for explicitly supported browser packages (`SITE-005`).
     - Extract the address-bar node (`com.android.chrome:id/url_bar` on Chrome), normalize host text (including stripping trailing FQDN dots `.` and handling missing schemes, ports, paths, and queries), evaluate against active profile website rules, and block via `BlockingActivity` (paired optionally with `GLOBAL_ACTION_BACK` or `GLOBAL_ACTION_HOME`).
     - Must include prominent in-app disclosure/consent and Play Console Accessibility Permission Declaration approval (`ADR-0010`). Must degrade gracefully when disabled, denied, or unavailable.
     - Browser-package allowlist covers only browsers whose address-bar node IDs and behavior are verified (`Chrome` verified; Samsung Internet, Opera, and Firefox require verification in `T031` implementation/device checks before claiming support; unverified/other browsers remain subject to `SITE-006`).
   - **Method B — Local DNS-Only `VpnService` (Play-declared, `specialUse` FGS):**
     - Establish a local TUN interface with **DNS-only routes** (virtual IPv4 + IPv6 DNS server addresses such as `10.120.0.1/32` and `fd00:120::1/128`, without routing `0.0.0.0/0` or `::/0`), while forwarding allowed DNS queries over `VpnService.protect()`-ed UDP sockets and returning synthesized `NXDOMAIN` (`RCODE=3`) responses for blocked domains/subdomains.
     - Keeping the TUN DNS-only avoids full-tunnel TCP/UDP packet forwarding overhead and battery/throughput impact, while handling dual-stack IPv4 + IPv6 DNS queries cleanly.
     - Must check `VpnService.prepare()`, handle `onRevoke()` gracefully when another VPN takes the single OS VPN slot, detect when another VPN is active (`AND-005`: suggest Accessibility mode), and satisfy Google Play `VpnService` policy requirements (Play Console declaration, store listing explanation, prominent disclosure + consent).
2. **Honest bypass and limitation boundaries (`SITE-006` / `PROT-009`):**
   - **Encrypted DNS (`DoH` / Private DNS) and IP literals:** A DNS-only `VpnService` **cannot** block a browser configured with DNS-over-HTTPS (`DoH`, verified bypassed in Chrome when set to `https://dns.google/dns-query`), direct IP-literal navigation (`172.66.147.243` verified bypassing DNS), or raw UDP/53 queries hard-coded to external resolvers (`8.8.8.8` / `1.1.1.1`) outside the DNS-only TUN route.
   - **Chrome toolbar scroll-hide:** While scrolling a loaded page in Chrome, the `url_bar` node collapses out of the Accessibility tree until navigation or toolbar reveal; therefore Method A detects navigations/address-bar transitions rather than acting as a post-load scroll guard.
   - **Combination semantics (`AND-005` "both" mode):** Running both Method A and Method B covers DNS-level resolution (including In-App/WebView/non-browser domain requests) **and** Chrome Incognito/DoH/IP-literal URL-bar checks; exact default mode selection and DoH/Private-DNS user guidance remain for owner confirmation or `T031` UX specification.
3. **Desktop vs. Android Opera boundary:**
   - Desktop Opera / Opera GX uses native Chromium registry policy (`T011`, `ADR-0011`, `T086`). Android Opera cannot use Windows registry policies and remains governed by `AND-005` (Address-bar Accessibility node verification + local DNS `VpnService` in `T031`).


## Evidence (prototype history)

The Method A observations still support the address-bar decision. The Method B observations describe a withdrawn method and are kept only as history.

### Verified on Android 16 (API 36) Emulator (2026-12-12, throwaway APKs `com.focusmanager.siteproto` / `siteproto2`, `minSdk 26`, `targetSdk 36`)

Environment: headless `google_apis` `x86_64` AVD (`google/sdk_gphone64_x86_64/emu64xa:16/BE2A.250530.026.F3/13894323:userdebug/dev-keys`), `adb` `37.0.3-16887417`, `emulator` `37.3.10.0`. Preinstalled browser package: `com.android.chrome` (`versionName=133.0.6943.137`, `versionCode=694313738`).

- **Method A (Chrome `133.0.6943.137` Address-Bar `AccessibilityService`):**
  - **Node & text extraction:** `com.android.chrome:id/url_bar` (`android.widget.EditText`, `editable=true`, `visible=true`) exposes the full host, port, path, and query without scheme (e.g., `example.org/plain`, `sub.example.org:8443/x?y=1`, and an untruncated 182-character URL `example.org/a/very/long/path/...?query=...`).
  - **Trailing-dot FQDN edge case:** Navigating to `https://example.com.` / `https://example.com./bypass1` surfaced verbatim trailing dots (`example.com./bypass1`) in `url_bar`; stripping trailing dots in `extractHost` prevented bypass.
  - **Incognito mode:** With IME `IncognitoMode = true`, `AccessibilityService` still read `com.android.chrome:id/url_bar` (`example.com`, `wikipedia.org`) reliably, even though `FLAG_SECURE` blackened screenshots.
  - **Toolbar collapse on scroll:** Scrolling down `en.wikipedia.org/wiki/Android_(operating_system)` hid the Chrome toolbar (`FM_A11Y_NOURL`: `url_bar` absent from active window tree) until subsequent link navigation restored `url_bar` (`foundation.wikimedia.org/...`) and triggered `BlockingActivity`.
  - **Measured detection-to-block latency (`ActivityTaskManager: START u0` -> `FM_A11Y_BLOCK_ACTION`):**
    - Warm Chrome + `GLOBAL_ACTION_BACK` (6 runs): ~249–369 ms.
    - Cold Chrome + `GLOBAL_ACTION_BACK` (3 runs): ~3.65–3.72 s (dominated by Chrome cold launch, `Displayed` +1.493 s).
    - Warm Chrome + `GLOBAL_ACTION_HOME` (5 runs): ~362–648 ms.
    - Warm Chrome + `BlockingActivity` (5 runs): ~277–346 ms to `startActivity()` (`Displayed .BlockingActivity` +833 ms on initial cold launch).
- **Method B (withdrawn; DNS-only `LocalDnsVpnService`, `tun0` IPv4 + IPv6):**
  - **Interface & routing (`dumpsys connectivity`):** `tun0`, MTU 1500, `LinkAddresses: [ 10.120.0.2/32, fd00:120::2/128 ]`, `DnsAddresses: [ /10.120.0.1, /fd00:120::1 ]`, DNS-only routes `[ 10.120.0.1/32, fd00:120::1/128, ... ]`; `protect()`-ed UDP forwarding to `8.8.8.8` succeeded.
  - **In-app DNS resolution (`InetAddress.getAllByName`, `blocked=[example.com]`):** `example.com` (25 ms), `www.example.com` (16 ms), and `a.b.example.com` (9 ms) failed with `UnknownHostException` (`NXDOMAIN` for A and AAAA); `example.org` (40 ms), `wikipedia.org` (51 ms), and `notexample.com` (47 ms) resolved normally.
  - **Raw UDP/53 queries:** Both `fd00:120::1` (IPv6, 3–7 ms) and `10.120.0.1` (IPv4, 3 ms) returned `rcode=3` (`NXDOMAIN`) for `example.com` and `rcode=0` for `example.org`. Direct UDP/53 queries to `8.8.8.8` (34 ms) and `1.1.1.1` (18 ms) bypassed the DNS-only TUN route because only the virtual DNS server IPs were routed into `tun0`.
  - **Chrome browsing under default DNS-only VPN:** `example.com/chromeB1` failed with `DNS_PROBE_FINISHED_NXDOMAIN`; `example.org/chromeB2` loaded normally.
  - **Verified bypasses:**
    - Enabling Chrome Secure DNS (DoH) to `https://dns.google/dns-query` bypassed `LocalDnsVpnService` and loaded `example.com/doh-bypass-test`.
    - Direct IP-literal navigation (`172.66.147.243`) bypassed DNS filtering (reached remote edge), while `SiteAccessibilityService` still extracted `host=172.66.147.243`.
  - **Single VPN slot (`onRevoke`):** Starting a second VPN (`com.focusmanager.siteproto2`) immediately triggered `onRevoke()` and stopped `com.focusmanager.siteproto`'s VPN.

### Documented (Official Google Play / Android Policy Sources, checked 2026-12-12; the `VpnService` policy item is history)

- **Google Play `VpnService` policy** (`support.google.com/googleplay/android-developer/answer/12564964`): Allows `VpnService` for non-VPN apps when required for core functionality such as **parental control**, **app usage tracking**, and **device security / firewalls**. Prohibits using `VpnService` for ad monetization/traffic manipulation or undisclosed data collection, and requires completing the Play Console `VpnService` declaration form, documenting core VPN usage in the store listing, encrypting traffic to any remote tunnel endpoint, and showing prominent in-app disclosure + consent before initializing `VpnService`.
- **Google Play `AccessibilityService` API policy** (`support.google.com/googleplay/android-developer/answer/10964491`): Restricts `isAccessibilityTool="true"` to apps serving users with disabilities. Non-disability apps must omit `isAccessibilityTool`, show prominent in-app disclosure + consent explaining accessed data/features, perform only narrow deterministic rule-based actions, and pass the Play Console Permission Declaration Form (Android 12+).

### Unverified / deferred (not a condition of accepting this ADR)

- **Other `SITE-005` Android browsers:** Samsung Internet (`com.sec.android.app.sbrowser`), Android Opera / Opera GX (`com.opera.browser`, `com.opera.gx`), and Firefox (`org.mozilla.firefox`) were **not installed** on the `google_apis` API 36 emulator image; their exact address-bar Accessibility node IDs and Incognito accessibility behavior remain unverified. `T114` verifies them (emulator first).
- **Chrome Custom Tabs and third-party in-app WebViews:** Behavior of address-bar node IDs in Custom Tabs vs full Chrome tabs remains unverified.
- **Physical Android devices and OEM power quirks (`K2`):** Real-device validation (battery and background survival, OEM Accessibility handling) is collected in the final validation task `T156` (Q5); the ADR is revisited if a mechanism fails there.
- **Google Play Console actual review outcome** for the `AccessibilityService` declaration: a release condition owned by `T082`, not a condition of this ADR.

## Alternatives Considered

The VPN-based alternatives are historical (OD D3 withdrew the VPN).

1. **Full-tunnel (`0.0.0.0/0` + `::/0`) `VpnService` forwarding all TCP/UDP traffic:** Rejected for initial scope because implementing and maintaining a full user-space TCP/IP stack (or native lwIP/tun2socks bridge) increases power consumption, latency, and stability risk without solving Chrome's HTTPS DoH bypass unless TLS MITM is attempted (which is unacceptable for user privacy and Play compliance).
2. **`AccessibilityService` only (dropping `VpnService`):** This is the option the owner chose under OD D3. The reason given for rejecting it at the time, that the earlier `AND-005` / `E4` required both methods, is superseded. The remaining points are costs that the owner accepted, recorded in Decision item 3: `AccessibilityService` depends on per-browser UI node IDs and loses visibility when a browser's toolbar hides on scroll, and `AccessibilityService` faces stricter Play review and Android 17 Advanced Protection constraints.
3. **`VpnService` only (dropping `AccessibilityService`):** Rejected, and withdrawn with the whole VPN approach by OD D3. The earlier reasons were that `AND-005` / `E4` required both methods, Android allows only one active VPN at a time (conflict with user VPNs), and DNS-only VPN is bypassed by browser DoH and IP literals.

## Consequences

- **Easier:** `T114` implements one method (address-bar `AccessibilityService`, starting with verified Chrome `url_bar`) with explicit verification tasks for Samsung Internet, Android Opera and Firefox before they are removed from `SITE-006` blocking. There is no method-selection UI and no VPN declaration.
- **Harder:** Supporting `SITE-005` browsers through Accessibility requires verifying node IDs on Samsung Internet, Opera and Firefox (absent from the stock Google APIs emulator image) and maintaining them across browser updates. Without a second method, an unverified or unsupported browser can only be warned about in ordinary mode and blocked in strict mode (OD D4, `SITE-006`).
- **Tasks arising / affected:** `T114` consumes this ADR together with `ADR-0010`, `T009` and `T111`; `T044` is the research record; `T156` and `T082` hold the device and Play review evidence.
