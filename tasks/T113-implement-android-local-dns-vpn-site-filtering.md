---
id: T113
title: Implement Android local DNS VpnService website filtering
milestone: M3
status: planned
depends_on: ["T009", "T044", "T111", "T112"]
area: ["tasks/T113-implement-android-local-dns-vpn-site-filtering.md", "src/Android/app/src/main/java/com/focusmanager/android/sites/vpn/**", "src/Android/app/src/main/java/com/focusmanager/android/service/**", "src/Android/app/src/main/java/com/focusmanager/android/ui/sites/**", "src/Android/app/src/main/AndroidManifest.xml", "src/Android/app/src/main/res/values/strings.xml", "src/Android/app/src/main/res/values-ru/strings.xml", "src/Android/app/src/test/java/com/focusmanager/android/sites/vpn/**"]
---

# T113 — Implement Android local DNS VpnService website filtering

## Goal

Implement the production local DNS-only `VpnService` website filter (`AND-005` / `E4`) with IPv4/IPv6 DNS interception, `onRevoke()` single-VPN-slot preemption handling, prominent Play `VpnService` disclosure/consent, and truthful `DoH`/IP-literal boundary notices per proposed `ADR-0012`.

## Sources

- [Websites](../docs/spec/sites.md) (`SITE-001`, `SITE-002`, `SITE-004`, `SITE-006`)
- [Android platform](../docs/spec/platforms/android.md) (`AND-005`, `AND-006`)
- [Sessions](../docs/spec/study-mode.md) (`SM-001`, `SM-002`, `SM-004`, `SM-005`)
- [Protection](../docs/spec/protection.md) (`PROT-009` truthful bypass limits)
- [Owner decisions](../docs/spec/decisions.md) (`E4` both website methods; `K2` real-device + emulator evidence; `L2` offline operation)
- Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md), [T044](T044-research-android-site-filtering.md), [T111](T111-implement-android-baseline-app-enforcement-and-recovery.md), [T112](T112-implement-android-site-vectors-and-method-selector.md)

## Scope

In scope:
1. Production `LocalDnsVpnService` (`android.permission.BIND_VPN_SERVICE`, `ADR-0012`) establishing a DNS-only TUN interface (`10.120.0.1/32` IPv4 + `fd00:120::1/128` IPv6 DNS routes, MTU 1500, no `0.0.0.0/0` or `::/0` full-tunnel routing), parsing DNS UDP queries (`A`/`AAAA`/standard queries), evaluating host rules via `T112`'s `SiteRuleMatcher` (honoring allowlist/blocklist and `SITE-004` empty list), returning synthesized `NXDOMAIN` (`RCODE=3`) for forbidden domains/subdomains, and forwarding allowed queries over `VpnService.protect()`-ed UDP sockets.
2. Session lifecycle coordination with `T111` (`FocusSessionService`) and `T112` (`AND-005` mode `LOCAL_VPN` or `BOTH`): start VPN only when an active session restricts websites (`SITE-004`), stop cleanly on session end (`SM-004`), reload rules without restarting on `SM-005` live edits, recover after `BOOT_COMPLETED` (`SM-002`) when VPN permission is already granted, and call the blocked-attempt hook (`T107` integration point) on blocked DNS queries.
3. Single-VPN-slot resilience: check `VpnService.prepare()` before starting, handle `onRevoke()` cleanly when another VPN preempts the slot, update live enforcement status as degraded/inactive (never silently claiming VPN filtering is active), and surface the `AND-005` suggestion to switch to Accessibility mode.
4. Prominent in-app Google Play `VpnService` disclosure and explicit user consent flow (`EN`/`RU` resources, `GEN-002`) before `VpnService.prepare()`, plus truthful `PROT-009` / `SITE-006` user notices explaining that DNS-only VPN cannot block browser Secure DNS (`DoH`), OS Private DNS, direct IP literals, or hard-coded external UDP/53 resolvers (`ADR-0012`).

Out of scope: browser address-bar `AccessibilityService` and `SITE-006` app-blocking of unsupported browsers (`T114`), full-tunnel TCP/UDP routing or TLS interception (rejected by `ADR-0012`), Play Console `VpnService` submission (`T082`), first-launch onboarding consolidation (`T115`). Note: edits to shared `AndroidManifest.xml` and `strings.xml` must run sequentially with `T111`/`T114`/`T115`.

## Acceptance Criteria

1. Unit tests verify IPv4 and IPv6 DNS packet parsing, synthesized `NXDOMAIN` (`RCODE=3`) responses for `SiteRuleMatcher`-blocked domains/subdomains, normal forwarding behavior for allowed domains, and no-op behavior when the site list is empty (`SITE-004`).
2. On an API 36 (and API 26/29) emulator, starting a session with `LOCAL_VPN` enabled brings up `tun0` with DNS-only routes (`10.120.0.1/32` and `fd00:120::1/128`), blocks forbidden domains in Chrome (default DNS) while allowing permitted domains, removes `tun0` on session end (`SM-004`), and applies rule edits without restarting (`SM-005`).
3. Starting a competing VPN triggers `onRevoke()`, cleanly stops `LocalDnsVpnService`, reports VPN filtering inactive/revoked in the UI, and prompts the user with the non-VPN Accessibility option (`AND-005`).
4. Prominent in-app `VpnService` disclosure/consent appears before `VpnService.prepare()`, and truthful `DoH`/IP-literal limitation guidance is displayed in `EN`/`RU` (`GEN-002`, `ADR-0012`, `PROT-009`).
5. `.\gradlew.bat build testDebugUnitTest --no-daemon` passes from `src/Android/`; physical-device (`K2`) verification (including OS Private DNS, IPv4/IPv6 network transitions, and always-on VPN behavior) is recorded or marked `not verified`.

## Checks

- `Push-Location src/Android; .\gradlew.bat build testDebugUnitTest --no-daemon; Pop-Location` (existing command from `src/Android/README.md`).
- Emulator checks (`dumpsys connectivity`, Chrome browsing, `SITE-004` empty list, `SM-005` live edit, `SM-004` stop, competing VPN `onRevoke()`, and `adb reboot` recovery). Instrumented Gradle test commands do not exist yet; record exact `adb` commands.
- Physical-device check (`K2`): test on cellular/Wi-Fi IPv4+IPv6 and with OS Private DNS enabled/disabled.

## Open Questions

1. **Owner gate (`ADR-0012`):** Proposed [ADR-0012](../docs/architecture/decisions/0012-android-website-filtering.md) must be accepted by the owner (with `K2` real-device evidence) before `T113` moves to `done`.
2. **Owner question (`SITE-006` / `AND-005` DoH boundary in VPN-only mode):** Confirm whether VPN-only mode should show a prominent warning/guidance to disable browser Secure DNS (or pair with Accessibility mode), or impose additional browser restrictions when DoH bypass cannot be prevented by DNS filtering (proposed for [sites.md](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked) / [android.md](../docs/spec/platforms/android.md#and-005-choosing-the-website-filtering-method)).
3. **Release gate (`T082`):** Google Play Console `VpnService` declaration approval must be verified before store publication.

## Result

Not started. Created by T031 as a planned child; no implementation or checks have been completed.
