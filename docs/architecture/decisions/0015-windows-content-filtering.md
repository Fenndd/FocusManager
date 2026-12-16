# ADR-0015: Windows Keyword (`CNT-001`) and Website Section (`CNT-002`) Filtering Mechanism

> **Owner update, 2026-12-14 (T121).** E2–E7 replace any unconditional private-mode shutdown or blanket extension fallback. Prove strict restart with all navigation denied and an independent warning. No publication authorization. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-12

## Context

`CNT-001` requires blocking pages and search queries containing profile keywords in the URL or query text during an active session, strictly excluding general visible on-screen/page-text scanning under [owner decision L4](../../spec/decisions.md#l4-registration-consent-and-deferred-content-collection). `CNT-002` requires blocking specific website sections identified by URL/path (such as `youtube.com/shorts` or `reddit.com/r/...`) while leaving the rest of the website accessible, with a mechanism for quick section-rule updates without full application releases.

On Windows, FocusManager currently implements host-level website filtering (`SITE-001`..`SITE-006`) via `HKCU` browser enterprise policies (`URLBlocklist`/`URLAllowlist` for Chromium browsers in `T013` and proposed `HKCU\Software\Policies\OperaSoftware\Opera` for Opera in [ADR-0011](0011-opera-site-filtering.md); `WebsiteFilter` for Firefox in `T013`) plus `AppEnforcer` blocking unsupported browsers.

Research in [T116](../../research/windows-content-filtering.md) established that native browser enterprise policies alone cannot fulfill `CNT-001` or SPA-aware `CNT-002`:
1. **Chromium `URLBlocklist` / `URLAllowlist`:** Does not support arbitrary substring matching inside multi-word search queries (`@query` only supports `key=prefix*` and is case-sensitive), forbids `*` inside paths, caps at 1,000 entries, does not reliably hot-reload raw `HKCU` registry edits (and Opera GX does not hot-reload at all per `ADR-0011`), and **does not intercept SPA client-side `history.pushState` route transitions** (such as navigating from `youtube.com` to `youtube.com/shorts/...` inside an already-open tab).
2. **Firefox `WebsiteFilter`:** `Exceptions` unconditionally overrides `Block` (`WebsiteFilter.sys.mjs`). In FocusManager's primary allowlist mode (`A2`), any keyword or sub-path entry in `Block` is bypassed on allowlisted domains (`*://*.youtube.com/*`). It is also startup-only, capped at 1,000 entries, and misses SPA `history.pushState` transitions.
3. **Local TLS-MITM Proxy + WFP:** Requires a trusted Root CA (Windows + Firefox NSS), breaks cert-pinned apps/QUIC/VPNs, creates `K1 Q15` multi-user isolation risk, and still misses SPA `history.pushState` transitions that do not issue an HTTP request to `/shorts`.

## Decision

1. **Two-layer hybrid Windows architecture (proposed for owner acceptance):**
   - **Layer 1 — Keep native `HKCU` policies as the host-level baseline:** Continue using `URLBlocklist`/`URLAllowlist` (Chrome, Edge, Brave, Vivaldi, Chromium, and Opera once `T086` lands) and `WebsiteFilter` (Firefox) for host-level `SITE-001`..`SITE-006` rules, plus `AppEnforcer` blocking unsupported browsers whenever a session restricts sites, keywords, or website sections.
   - **Layer 2 — URL-only Companion WebExtension (MV3) for `CNT-001` and `CNT-002`:** Add a single shared WebExtension / Manifest V3 browser extension evaluated against the normalized matching engine and `test-vectors/` defined in `FocusManager.Core` (`ADR-0005`).
     - **Strict `L4` URL-only boundary:** The extension uses URL/navigation APIs (`declarativeNetRequest`, `webNavigation.onBeforeNavigate`, `webNavigation.onHistoryStateUpdated`, `tabs.onUpdated`) and Native Messaging / local per-session IPC (`FocusManager.SessionHelper` / `FocusManager.Agent`). It must **not** inject content scripts to scan general page text or DOM content (`L4`).
     - **SPA & query-decoding coverage:** Intercepts both full network navigations and client-side `history.pushState`/`replaceState` transitions (`CNT-002`), and applies case-insensitive, percent/plus-decoded keyword matching on URLs and search queries (`CNT-001`) across both allowlist and blocklist profiles without the 1,000-entry browser-policy ceiling.
2. **Per-browser-group deployment, private browsing, and fail-closed boundaries (`K1 Q15`):**
   - **Chromium group (Chrome, Edge, Brave, Vivaldi, Chromium):**
     - Deploy via `HKCU\Software\Policies\<Vendor>\ExtensionInstallForcelist` (note: on non-domain-joined Windows PCs, Chrome requires Chrome Web Store hosting and Edge requires Microsoft Edge Add-ons hosting; off-store `.crx` force-install is ignored).
     - Because `ExtensionInstallForcelist` cannot force-enable extensions in Incognito/InPrivate on desktop Windows, during active `CNT-001`/`CNT-002` sessions set `IncognitoModeAvailability = 1` (Chrome/Brave/Vivaldi/Chromium) and `InPrivateModeAvailability = 1` (Edge) in `HKCU\Software\Policies\...` (or require explicit user opt-in if approved by the owner in `docs/spec/content.md`), tracked in the `ADR-0009 D7`/`D8.2` ledger for clean session/crash removal.
   - **Mozilla Firefox:**
     - Deploy via `HKCU\Software\Policies\Mozilla\Firefox\ExtensionSettings` (`installation_mode: "force_installed"`, AMO-signed `.xpi`) — **never** machine-wide `distribution\policies.json` in `Program Files`, preserving `K1 Q15` cross-user isolation.
     - Enable `"private_browsing": true` in `ExtensionSettings` (Firefox 136+ / ESR 128.8+) and set `HKCU\Software\Policies\Mozilla\Firefox\DisablePrivateBrowsing = 1` during active `CNT-001`/`CNT-002` sessions if older builds must be covered.
   - **Opera / Opera GX:**
     - Although `opera_browser.dll` (`141.0.6089.72`) contains `ExtensionInstallForcelist`, `ExtensionSettings`, and `IncognitoModeAvailability` ASCII strings, `opera://policy` is disabled (`ADR-0011`) and runtime force-install/incognito-policy enforcement is **not verified**.
     - Treat Opera as manual user extension install (Opera Add-ons or Chrome Web Store) + user private-window grant, backed by an **agent-side Native Messaging heartbeat**: if a session has `CNT-001`/`CNT-002` rules and a running browser lacks an active extension heartbeat, fail closed according to the owner decision recorded in `docs/spec/content.md` (block the browser under `SITE-006` or enter a disclosed degraded state).
3. **Quick section-rule updates without app releases (`CNT-002`):**
   - Separate section-rule **definitions** (curated host/path templates such as `youtube-shorts -> [youtube.com/shorts, m.youtube.com/shorts]`) from FocusManager binaries and extension store packages.
   - Store section definitions in a versioned local rule catalog in SQLite (with an offline bundled baseline per `L2`), optionally refreshed from a signed static JSON feed / Firebase Hosting when online, and pushed live to connected browser extensions over Native Messaging / local IPC without restarting browsers or releasing a new app/extension version.
4. **Gates before `T066` implementation:**
   - Owner acceptance of this ADR (`ADR-0015`) and resolution of the `> ❓ Question:` items proposed for `docs/spec/content.md` (extension store publication, Incognito/InPrivate disablement vs. user opt-in, fail-closed browser blocking when extension is inactive, `CNT-001` URL-vs-search-parameter matching scope, and quick-update feed hosting).

## Alternatives Considered

1. **Native enterprise policies only (`URLBlocklist`/`URLAllowlist` + Firefox `WebsiteFilter`):** Rejected as sufficient for `CNT-001`/`CNT-002`. Fails `CNT-001` substring/multi-word search queries in Chromium, fails both `CNT-001` and `CNT-002` in Firefox allowlist mode (`Exceptions` overrides `Block`), cannot handle SPA `history.pushState` navigation (`youtube.com/shorts`), and cannot hot-reload reliably on raw `HKCU` edits.
2. **Local TLS-MITM proxy + Windows Filtering Platform (WFP):** Rejected due to Root CA security/trust friction (Windows + Firefox NSS), breakage of certificate-pinned traffic/QUIC/VPNs, `K1 Q15` multi-user isolation complexity, and inability to detect client-side SPA `history.pushState` transitions without fragile per-site API inspection.
3. **Windows UI Automation (UIA) address-bar reading + synthetic tab closing:** Rejected. Reactive (blocked content loads and renders before detection), locale/browser-layout fragile, struggles with shortened/hidden URL bars, and cannot inspect URLs cleanly inside background tabs or pre-navigation requests.

## Consequences

- **Easier:**
  - Exact cross-platform parity with `FocusManager.Core` and `test-vectors/` (`ADR-0005`), covering URL decoding, case-insensitive search queries, simultaneous-profile rule merging (`L1`), and SPA navigation (`youtube.com/shorts`) in both allowlist and blocklist modes.
  - Instant mid-session and quick section-rule updates without waiting for browser restarts or store reviews.
  - Preserves `L4` compliance (URL-only inspection, no page-text scraping) and `K1 Q15` cross-user isolation (all policies and Native Messaging registrations stay in `HKCU` / per-user `ADR-0009` state).
- **Harder / Operational constraints:**
  - Introduces external store publication/signing prerequisites (Chrome Web Store, Microsoft Edge Add-ons for non-domain Edge, Mozilla AMO signing, and Opera Add-ons) requiring owner authorization before distribution.
  - Non-domain Windows browsers cannot force-enable extensions in Incognito/InPrivate via policy, requiring temporary `IncognitoModeAvailability = 1` / `InPrivateModeAvailability = 1` during `CNT-001`/`CNT-002` sessions (or explicit user opt-in + bypass disclosure).
  - Live runtime validation on Chrome, Edge, Brave, Vivaldi, Chromium, Firefox, and Opera extension force-install/SPA/incognito behavior was not executed in `T116` (read-only host inspection only) and must be verified with an unpublished test extension during `T066` / pre-release checks.
- **Tasks arising / gated:** [T066](../../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md) (depends on `T116`, ADR-0015 acceptance, and `docs/spec/content.md` owner answers).
