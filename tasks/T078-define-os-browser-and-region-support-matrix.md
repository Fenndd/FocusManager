---
id: T078
title: Define OS, browser, and region support matrix
milestone: M12
status: done
depends_on: ["T041", "T011", "T013", "T044", "T058"]
area: ["docs/release/support-matrix.md", "tasks/T078-*"]
---

# T078 — Define OS, browser, and region support matrix

## Goal

Produce a versioned, source-backed release support matrix defining minimum OS versions, supported and unsupported browsers, distribution regions, and pre-release brand/channel gates for Windows and Android (preserving Linux as deferred under decision J1).

## Sources

[product.md](../docs/spec/product.md) (`GEN-003`, `GEN-004`, `GEN-006`), [platforms/windows.md](../docs/spec/platforms/windows.md) (`WIN-009`), [platforms/android.md](../docs/spec/platforms/android.md) (`AND-006`), [platforms/linux.md](../docs/spec/platforms/linux.md) (`LNX-001`), [sites.md](../docs/spec/sites.md) (`SITE-005`, `SITE-006`), and [owner decisions](../docs/spec/decisions.md) (`A4`, `A6`, `B6`, `H1`, `H2`, `I4`, `J1`, `K1 Q14`, `M1`). Upstream evidence from [T011](T011-research-opera-site-filtering.md), [T013](T013-support-major-browsers-on-windows.md), [T044](T044-research-android-site-filtering.md), and [T058](T058-reconcile-service-design-with-owner-decisions.md).

## Scope

In scope:
1. Create `docs/release/support-matrix.md` recording the verified release matrix for:
   - Minimum OS versions: Windows 10 1809 x64 baseline (`WIN-009`) plus any `K1 Q14` Store/service minimum note; Android 8.0 / API 26 (`AND-006`); Linux (`LNX-001`) preserved as deferred under `J1` hold without resuming Linux research or host checks; iOS deferred; macOS not planned.
   - Supported desktop browsers (Chromium-based policy group, Firefox policy group, Opera per `T011` outcome) and Android browsers (per `T044` outcome), plus explicit unsupported-browser handling in allowlist mode (`SITE-005`, `SITE-006`, `I4`).
   - Distribution regions: worldwide except China (`GEN-003`, `A6`), mapped to Microsoft Store, Windows website, and Google Play release settings (`H1`, `H2`).
   - Pre-release product-name check (`A4`: confirm whether "FocusManager" remains the public name or a unique store/domain brand name is chosen before publication).
   - Explicit note that the first public release is a completely free, ad-free product (`M1`, `PAY-004`).

Out of scope: changing approved product requirements or `WIN-009` without packaging evidence (`T080`), purchasing domains/certificates, registering store accounts, or resuming Linux research (`J1`).

## Acceptance Criteria

1. `docs/release/support-matrix.md` exists and lists OS minimums, supported/unsupported browsers, distribution channels, and region exclusions (all countries except China) with direct links to the owning specifications and upstream research outputs.
2. Every unresolved owner gate (`A4` final brand name, `K1 Q14` Store minimum version pending `T080`, `LNX-001` distributions/formats under `J1` hold) is explicitly marked as open rather than decided by the agent.
3. No requirement in `docs/spec/` is contradicted, and no Linux host check or unsupported platform claim is introduced.

## Checks

- Compare `docs/release/support-matrix.md` row by row against `docs/spec/product.md`, `docs/spec/platforms/*.md`, `docs/spec/sites.md`, and `T011`/`T013`/`T044`/`T058` outputs.
- Verify all relative Markdown links in `docs/release/support-matrix.md` and run `git diff --check`.
- No automated release-matrix validation command exists in this repository yet.

## Open Questions

- `A4`: Confirm the final public product name before store listing and domain publication.
- `K1 Q14`: Confirm whether Microsoft Store packaging requires raising the Store minimum Windows version (evidence supplied by `T080`).
- `J1` / `LNX-001`: Linux distributions, desktop environments, and package formats remain deferred until the owner lifts the Linux hold.

## Result

### Scoped Implementation — 2026-12-12

- **Execution tier/model:** Tier 2 (working default; owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`). Status kept `in_progress` for orchestrator integration.
- **Changed / added files:**
  - [`docs/release/support-matrix.md`](../docs/release/support-matrix.md): created proposed release support matrix for owner confirmation (preserving all product OS/browser/channel/region decisions for the owner with explicit `> ❓ Question:` prompts and no finalized cutoffs or paid/edition splits):
    - **OS & platforms:** Windows 10 `1809` (build `17763`) x64 baseline (`WIN-009`) with Store/service minimum candidate open under `K1 Q14` pending `T080`; Android `8.0` / API `26` (`AND-006`, `minSdk 26` / `targetSdk 36` per `T008` / `src/Android/app/build.gradle.kts`, emulator-verified on API 26/29/36); Linux (`LNX-001`) preserved as deferred on `J1` owner hold without resuming Linux research or host checks; iOS deferred (`IOS-001`/`IOS-002`, iOS 16+ target); macOS not planned (`B3`).
    - **Browsers (`SITE-005`, `SITE-006`, `I4`):** Windows Chromium policy group (Chrome, Edge, Brave, Vivaldi, Chromium) + Firefox `WebsiteFilter` implemented in `T013` (N1 requires backup and restoration, live multi-browser check pending; `G-ISO-1` same-user multi-session gate open in proposed `ADR-0009`), Opera / Opera GX prototype-verified on Opera GX `141.0.6089.72` via `HKCU\Software\Policies\OperaSoftware\Opera` (`T011` / proposed `ADR-0011`) and currently blocked under `SITE-006` pending `ADR-0011` acceptance + `T086` Opera One & VPN/DoH checks, plus cataloged unsupported Windows browsers; Android Chrome `133.0.6943.137` (`url_bar` Accessibility + DNS-only `VpnService` on `tun0`) prototype-verified in `T044` / proposed `ADR-0012` with DoH/IP-literal and single-VPN-slot boundaries, Samsung Internet / Opera / Firefox unverified and held under `SITE-006` pending `T114`, and `SITE-006` blocking for unverified/unsupported browsers.
    - **Regions, channels & pricing (`GEN-003`, `GEN-006`, `A6`, `H1`, `H2`, `M1`, `PAY-004`):** Proposed worldwide-except-China region mapping across Google Play (`H1`, 12 testers / 14 days closed testing + Play declarations), Windows website (`T079` / `T015`), and Microsoft Store (`T080`); completely free and ad-free first public release (`M1`, `PAY-004`, deferred data-monetization planning out of scope).
    - **Open owner & verification gates preserved:** `A4` final public brand name, `K1 Q14` Store minimum Windows version pending `T080`, `J1` / `LNX-001` Linux hold, `ADR-0009`–`ADR-0012` owner acceptances, `K2` real-device/OEM & Play Console validation, `T013` N1 verification and live Windows browser check, `AND-005` initial default (`T112`), and `SITE-006` DoH-in-VPN-only policy (`T113`).
- **Checks:**
  - Row-by-row source verification against `docs/spec/product.md`, `docs/spec/platforms/*.md`, `docs/spec/sites.md`, `docs/spec/decisions.md`, `docs/spec/monetization.md`, `T008`, `T011`, `T013`, `T044`, `T058`, `ADR-0010`–`ADR-0012`, and `BrowserPolicyCatalog.cs`: **verified**.
  - Relative Markdown links and `#anchor` targets in `docs/release/support-matrix.md` (92 links checked via PowerShell): **verified** (all valid).
  - `git diff --check` and scoped status check: **verified**.
  - Automated release-matrix validation command: **not verified** (none exists in this repository). Linux host checks: **not run** (`J1` owner hold).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
