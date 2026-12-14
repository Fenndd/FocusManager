# Windows Keyword (`CNT-001`) and Website Section (`CNT-002`) Filtering Research (T116)

- **Task:** [T116 — Research Windows keyword and website section filtering](../../tasks/T116-research-windows-keyword-and-section-filtering.md)
- **Status:** Research report (`read-only host inspection + vendor specification analysis`; no live `HKCU`/`HKLM` browser policy registry keys were modified and no browser instances were launched during `T116`)
- **Date:** 2026-12-12
- **Related specifications & decisions:**
  - [CNT-001 Keywords](../spec/content.md#cnt-001-keywords), [CNT-002 Application and website sections](../spec/content.md#cnt-002-application-and-website-sections)
  - [SITE-005 Supported browsers](../spec/sites.md#site-005-supported-browsers), [SITE-006 Unsupported browsers are blocked](../spec/sites.md#site-006-unsupported-browsers-are-blocked)
  - [Owner decisions I4, J1, K1 (Q15/Q16), K4, L1, L2, L4](../spec/decisions.md)
  - [ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md) (`D3`, `D7` / `G-ISO-1`, `D8.2` — `Proposed`), [ADR-0011](../architecture/decisions/0011-opera-site-filtering.md) (`Proposed`), [ADR-0015](../architecture/decisions/0015-windows-content-filtering.md) (`Proposed`)
  - [BrowserPolicyCatalog.cs](../../src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs), [ChromePolicyRegistry.cs](../../src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs), [FirefoxPolicyRegistry.cs](../../src/Windows/FocusManager.Platform.Windows/FirefoxPolicyRegistry.cs)
- **Out-of-scope boundaries respected:**
  - General visible on-screen or page-text keyword scanning is explicitly deferred under [L4](../spec/decisions.md#l4-registration-consent-and-deferred-content-collection) and is neither proposed nor prototyped here.
  - Linux browser mechanisms and host checks remain deferred under [J1](../spec/decisions.md#j1-linux-development-hold).
  - Production implementation belongs to [T066](../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md).

---

## 1. Executive Summary

1. **Native enterprise browser policies alone cannot satisfy `CNT-001` or reliably enforce `CNT-002`:**
   - **Chromium `URLBlocklist` / `URLAllowlist` (`Chrome`, `Edge`, `Brave`, `Vivaldi`, `Chromium`, `Opera`):** Supports path prefixes (`/shorts`) and exact/prefix query-token filters (`@q=prefix*`), but **cannot** perform arbitrary substring keyword matching inside multi-word search queries (e.g., `?q=funny+cats`) or URL slugs, has case-sensitive path/query matching, disallows `*` wildcards inside paths, caps at **1,000 entries**, does **not** reliably hot-reload raw `HKCU` registry edits without GPO/reload/restart (and Opera GX does not hot-reload at all per `ADR-0011`), and **completely misses SPA client-side route transitions (`history.pushState`)** such as navigating from `youtube.com` to `youtube.com/shorts/...`.
   - **Firefox `WebsiteFilter`:** Supports `*` wildcards across `path + ? + query` (up to **1,000 entries** each in `Block` and `Exceptions`), **however `Exceptions` unconditionally overrides `Block`** (`WebsiteFilter.sys.mjs`). Therefore, in FocusManager's primary **allowlist mode** (`A2`), Firefox `WebsiteFilter` **cannot block any keyword or website sub-section** (such as `youtube.com/shorts`) on an allowlisted domain (`*://*.youtube.com/*`). It also loads only at startup (no live hot-reload) and does not intercept client-side `history.pushState` transitions.
2. **Local TLS-MITM Proxy + WFP is disproportionate and still incomplete for SPAs:**
   - Plain DNS/hosts/SNI filtering sees only hostnames, not paths or search queries. Inspecting paths/queries at the network layer requires a local TLS-intercepting MITM proxy (installing a trusted Root CA in both Windows and Firefox's NSS store, blocking QUIC/UDP 443 via WFP, breaking cert-pinned apps, conflicting with user/Opera VPNs) — and **still misses SPA `history.pushState` transitions** where the browser swaps routes client-side without issuing an HTTP navigation to `/shorts`.
3. **Simplest viable mechanism (`ADR-0015`):**
   - Retain native `HKCU` browser policies (`URLBlocklist`/`URLAllowlist` + `WebsiteFilter`) as the zero-friction baseline for host-level `SITE-001`..`SITE-006` and unsupported-browser blocking (`AppEnforcer`).
   - Add a **URL-only companion WebExtension / Manifest V3 browser extension** (no DOM/visible-text scraping per `L4`) paired with `FocusManager.Agent` / `SessionHelper` via Native Messaging / local per-session IPC, plus `HKCU` policy enforcement (`ExtensionInstallForcelist` / Firefox `HKCU` `ExtensionSettings`, private-window mitigation, and fail-closed heartbeat fallback for browsers without verified force-install such as Opera).
   - Quick section-rule updates (`CNT-002`) work by updating data-driven rule definitions in the agent's local rule catalog (cached offline under `L2`) and pushing them to the running extension over IPC without an app or extension-store release.

---

## 2. Host Environment & Installed Windows Browser Inventory

Read-only filesystem and registry (`App Paths`) inspection executed on **2026-12-12** (no browsers were launched and no `HKCU`/`HKLM` policy keys were written):

- **OS:** `Microsoft Windows 11 Home` · Version `10.0.26300` · Build `26300`

| Browser (`SITE-005` / `T013` / `T011`) | Host Status (2026-12-12) | Observed Executable Path & Version | Policy Key in Repo (`BrowserPolicyCatalog.cs` / `ADR-0011`) |
| --- | --- | --- | --- |
| **Google Chrome** | **Installed** | `C:\Program Files\Google\Chrome\Application\chrome.exe` (`FileVersion=158.0.8127.110`) | `HKCU\Software\Policies\Google\Chrome` |
| **Microsoft Edge** | **Installed** | `C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe` (`FileVersion=158.0.4370.61`) | `HKCU\Software\Policies\Microsoft\Edge` |
| **Opera GX** | **Installed** | `C:\Users\nikit\AppData\Local\Programs\Opera GX\opera.exe` (`FileVersion=141.0.6089.72`; Chromium `158.0.8127.37` per `T011`) | `HKCU\Software\Policies\OperaSoftware\Opera` (`ADR-0011`, pending `T086`) |
| **Opera One / Stable** | Not installed | — | Expected `HKCU\Software\Policies\OperaSoftware\Opera` (unverified in `T011`/`T086`) |
| **Brave** | Not installed | — | `HKCU\Software\Policies\BraveSoftware\Brave` |
| **Vivaldi** | Not installed | — | `HKCU\Software\Policies\Vivaldi` |
| **Chromium** | Not installed | — | `HKCU\Software\Policies\Chromium` |
| **Mozilla Firefox** | Not installed | — | `HKCU\Software\Policies\Mozilla\Firefox` |

### Read-Only Binary String Check on Installed Opera GX (`141.0.6089.72`)

ASCII string scan of `C:\Users\nikit\AppData\Local\Programs\Opera GX\141.0.6089.72\opera_browser.dll` (read-only):
- `URLBlocklist`: `True`
- `URLAllowlist`: `True`
- `ExtensionInstallForcelist`: `True`
- `ExtensionSettings`: `True`
- `IncognitoModeAvailability`: `True`

> **Verification boundary:** Binary string presence confirms Chromium policy symbols are compiled into `opera_browser.dll`, **not** that Opera enforces `ExtensionInstallForcelist`, `ExtensionSettings`, or `IncognitoModeAvailability` at runtime. Per `ADR-0011`, `URLBlocklist` and `URLAllowlist` were live-verified on this Opera GX install (including path-level allowlist `example.com/allowed`, private context, and lack of hot-reload within 3–6 s); `ExtensionInstallForcelist`, `IncognitoModeAvailability`, query-parameter filtering, and SPA behavior remain **`not verified live`**.

---

## 3. Native Browser Policy Analysis (`URLBlocklist` / `WebsiteFilter`)

### 3.1 Chromium `URLBlocklist` & `URLAllowlist` (Chrome, Edge, Brave, Vivaldi, Chromium, Opera)

Documented Chromium URL filter format (`chromium.org/administrators/url-blocklist-filter-format`, Google Chrome Enterprise `URLBlocklist` docs):

```text
[scheme://][.]host[:port][/path][@query]
```

| Capability / Constraint | Documented Behavior | Impact on `CNT-001` (Keywords) & `CNT-002` (Sections) | Live Verification State in `T116` |
| --- | --- | --- | --- |
| **Host & subdomain matching** | `example.com` matches `example.com` and subdomains; `.example.com` matches exact host only; `*` matches any host. No partial host wildcards (`*foo*`). | Adequate for host rules (`SITE-002`), cannot match a keyword inside arbitrary hostnames. | Opera GX host/path allowlist verified in `T011`; Chrome/Edge/Brave/Vivaldi/Chromium **`not verified live`**. |
| **Path matching** | Prefix match; **case-sensitive**; **no `*` wildcards inside path** (e.g., `reddit.com/*/comments` invalid). | Blocks `youtube.com/shorts` on direct/full navigation, but `youtube.com/Shorts` bypasses unless enumerated; cannot match `/r/*/comments` wildcard paths. | Documented; **`not verified live`**. |
| **Query matching (`@query`)** | Tokens delimited by `&` (`key=value` or `key`); trailing `*` gives **prefix match** (`@q=cat*`); order ignored; **case-sensitive**. | **Fails `CNT-001`:** `@q=cat*` does **not** match `?q=funny+cat` (mid-query keyword), cannot match across arbitrary search parameters without listing every search engine × parameter, and is case-sensitive. | Documented; **`not verified live`**. |
| **Allowlist vs. Blocklist precedence** | Longest match wins across combined `URLBlocklist` + `URLAllowlist`: host length -> scheme/port -> path length -> query token count. | In allowlist mode (`*` blocked, `youtube.com` allowed), adding `youtube.com/shorts` to `URLBlocklist` beats `youtube.com` on full-page loads. | Documented; **`not verified live`**. |
| **SPA client-side navigation** | Evaluates network navigations only; `history.pushState()` / `replaceState()` URL rewrites do **not** trigger `URLBlocklist`. | **Critical `CNT-002` bypass:** Clicking Shorts from `youtube.com` home/feed switches URL to `youtube.com/shorts/...` via `pushState` without blocking. | Documented (`textslashplain.com` / Chromium navigation model); **`not verified live`**. |
| **Rule limit** | Hard cap of **1,000 entries** (`URLBlocklist` / `URLAllowlist`); entries beyond 1,000 are ignored. | Prevents expanding keyword × search-engine × encoding permutations into policy rules. | Documented; **`not verified live`**. |
| **Hot-reload vs. startup** | Raw `HKCU` registry edits do not reliably trigger immediate dynamic refresh without GPO notification (`gpupdate`) or manual `chrome://policy` reload; **Opera GX** disables `opera://policy` and does not hot-reload within 3–6 s (`ADR-0011`). | Mid-session rule updates or quick section-rule pushes cannot take effect reliably without restarting browsers. | Opera GX no-reload verified in `T011`; Chrome/Edge **`not verified live`**. |

### 3.2 Mozilla Firefox `WebsiteFilter` (`HKCU\Software\Policies\Mozilla\Firefox`)

Documented Firefox Enterprise `WebsiteFilter` specification (`mozilla.github.io/policy-templates`, `WebsiteFilter.sys.mjs`, MDN WebExtension match patterns):

| Capability / Constraint | Documented Behavior | Impact on `CNT-001` & `CNT-002` | Live Verification State in `T116` |
| --- | --- | --- | --- |
| **Pattern format** | WebExtension match patterns `<scheme>://<host><path>` or `<all_urls>`; `*` in `<path>` matches path + `?query` (fragments `#...` ignored). | Can express `*://*/*keyword*` or `*://*.youtube.com/shorts*` in blocklist-only configurations. | Documented; Firefox not installed on host (**`not verified live`**). |
| **Block vs. Exceptions precedence** | **`Exceptions` unconditionally overrides `Block`** (no longest-match specificity comparison). | **Fatal gap in allowlist mode (`A2`):** When `Block = ["<all_urls>"]` and `Exceptions = ["*://*.youtube.com/*"]`, adding `*://*.youtube.com/shorts*` or `*://*/*keyword*` to `Block` has **zero effect** on allowlisted sites. | Documented; **`not verified live`**. |
| **Rule limit** | Maximum **1,000 entries** in `Block` and **1,000 entries** in `Exceptions`. | Restricts large keyword/section expansions. | Documented; **`not verified live`**. |
| **Hot-reload vs. startup** | Read **only at Firefox startup** (`gpupdate` does not reload without restarting Firefox). | Mid-session rule updates or quick section updates require terminating/restarting Firefox. | Documented; **`not verified live`**. |
| **SPA `history.pushState`** | Network/content policy hooks do not intercept client-side `pushState` URL changes without a new request. | Same `youtube.com/shorts` SPA bypass once on `youtube.com`. | Documented; **`not verified live`**. |

---

## 4. Candidate Mechanisms Comparison (Windows `CNT-001` & `CNT-002`)

| Criterion | A. Native Policies Only (`URLBlocklist` + `WebsiteFilter`) | B. Hybrid: Native Host Policies + URL-Only Companion Extension (MV3 / WebExtension) | C. Local TLS-MITM Proxy + WFP |
| --- | --- | --- | --- |
| **`CNT-001` search-query & URL keywords** | **Fails:** Chromium lacks substring `@query` matching; Firefox fails in allowlist mode. | **Full:** Case-insensitive, percent/plus-decoded matching on URL host/path/query against shared `FocusManager.Core` logic and `test-vectors/`. | **Partial/High risk:** Sees HTTP URLs only after TLS MITM decryption; breaks pinned/QUIC/VPN traffic; high CA trust risk. |
| **`CNT-002` website sections (incl. SPAs)** | **Partial/Fails:** Misses SPA `history.pushState` (`youtube.com/shorts`); Firefox allowlist mode cannot block sub-paths. | **Full:** `declarativeNetRequest` / `webNavigation.onBeforeNavigate` + `webNavigation.onHistoryStateUpdated` / `tabs.onUpdated` catches both hard loads and SPA route transitions. | **Fails SPA transitions:** `history.pushState` updates the address bar without sending `/shorts` HTTP requests (API calls use internal endpoints). |
| **`L4` compliance (no general page-text scan)** | Compliant (URL-only). | **Compliant if scoped to URL APIs only:** Use `webNavigation` / `tabs` / `declarativeNetRequest` without injecting content scripts to scrape page text. | Compliant in principle if inspecting URLs only, but inspects full TLS traffic streams. |
| **Quick section-rule updates (no app release)** | Limited: raw `HKCU` policies do not reliably hot-reload (Firefox & Opera require restart). | **Yes:** Rules live as data in FocusManager agent/SQLite (updated offline/from signed catalog) and pushed immediately to extension via Native Messaging / local IPC. | Yes (local proxy reloads rule table), at proxy complexity cost. |
| **Incognito / Private mode coverage** | Native (`URLBlocklist`/`WebsiteFilter` apply automatically). | **Requires mitigation:** `ExtensionInstallForcelist` cannot force-enable Incognito on desktop Chrome/Edge/Brave; must set `IncognitoModeAvailability = 1` / `InPrivateModeAvailability = 1` (or require manual opt-in + detection). Firefox 136+ supports `ExtensionSettings` `"private_browsing": true` (else `DisablePrivateBrowsing = 1`). | Transparent if WFP forces all browser sockets, but breaks VPNs/QUIC. |
| **Installation friction & store dependency** | Zero (uses built-in browser policy support). | **Medium–High:** Non-domain Windows Chrome ignores non-CWS `ExtensionInstallForcelist`; non-domain Edge restricts `ExtensionInstallForcelist` to **Microsoft Edge Add-ons**; Firefox requires AMO-signed `.xpi`; Opera force-install is unverified (requires manual install + fail-closed heartbeat). | **High:** Requires installing/trusting Root CA in Windows + Firefox NSS (`ImportEnterpriseRoots`), WFP integration, and potential signed driver for full isolation. |
| **`K1 Q15` per-user session isolation** | Per-user `HKCU` (`G-ISO-1` same-account multi-session caveat noted in `ADR-0009`). | Per-user `HKCU` policies + `HKCU\...\NativeMessagingHosts` + per-session `SessionHelper`/IPC (`ADR-0009`). Avoid machine-wide Firefox `distribution\policies.json`. | Hard: local proxy/WFP/Root CA management risks cross-user leakage (`K1 Q15`) unless strictly per-SID/process-isolated. |

---

## 5. Known Bypass Vectors & Test Matrix (for `T066`)

Once [T066](../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md) implements the shared matching engine and Windows enforcement, `test-vectors/` and manual Windows browser verification must cover:

1. **URL encoding & query obfuscation:**
   - `%XX` percent-encoding (e.g., `?q=%67%61%6d%65`), double-encoding checks, `+` vs `%20` space decoding, mixed-case paths (`youtube.com/Shorts`), trailing slashes, fragments (`#...`), and non-standard search parameter names (`q`, `query`, `search_query`, `p`, `text`, `wd`, etc.).
2. **Alternate search engines & redirects:**
   - Switching from Google to Bing, DuckDuckGo, Startpage, Yandex, Yahoo, Brave Search, Ecosia, or site-internal search (`youtube.com/results?search_query=...`, `reddit.com/search/?q=...`).
3. **SPA client-side routing (`CNT-002`):**
   - Opening an allowed base site (`youtube.com`, `reddit.com`, `instagram.com`) and clicking internal links/tabs that trigger `history.pushState` / `replaceState` to a blocked section (`/shorts`, `/r/...`, `/reels`).
   - Alternate mobile/short hosts for the same section (`m.youtube.com/shorts`, `youtu.be` if scoped in section definitions).
4. **Incognito / Private browsing & extension tampering:**
   - Opening `Ctrl+Shift+N` / `Ctrl+Shift+P` when `IncognitoModeAvailability` / `DisablePrivateBrowsing` is applied vs. when user opt-in is used.
   - Disabling or uninstalling the extension mid-session (must trigger fail-closed detection / `SITE-006` browser block or degraded state per owner decision).
5. **Unsupported browsers (`SITE-006`):**
   - Launching unsupported browsers (`BrowserPolicyCatalog.UnsupportedBrowsers` or unknown executables) during a session with `CNT-001`/`CNT-002` rules: even if `AllowedSites` is otherwise empty, a session with `CNT-001` or `CNT-002` restrictions is site-restricted and must still block unsupported browsers (`AppEnforcer` / `ISiteRestrictedAppPolicy`).
6. **Clean session stop & crash recovery (`K1 Q16`):**
   - Removing FocusManager-owned `ExtensionInstallForcelist`, `IncognitoModeAvailability` / `InPrivateModeAvailability`, and Firefox `ExtensionSettings` / `DisablePrivateBrowsing` entries via the `ADR-0009 D7`/`D8.2` ledger without clobbering pre-existing user/enterprise policies.

---

## 6. Sources Consulted

- **Repository files (read-only):**
  - `docs/spec/content.md` (`CNT-001`, `CNT-002`), `docs/spec/sites.md` (`SITE-005`, `SITE-006`), `docs/spec/decisions.md` (`I4`, `J1`, `K1`, `K4`, `L1`, `L2`, `L4`)
  - `docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md`, `docs/architecture/decisions/0011-opera-site-filtering.md`
  - `src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs`, `ChromePolicyRegistry.cs`, `FirefoxPolicyRegistry.cs`, `WindowsBrowserPolicyRegistry.cs`
  - `tasks/T011-research-opera-site-filtering.md`, `tasks/T013-support-major-browsers-on-windows.md`, `tasks/T116-research-windows-keyword-and-section-filtering.md`, `tasks/T066-implement-shared-content-rules-and-windows-filtering.md`
- **Host inspection (read-only PowerShell):**
  - `Win32_OperatingSystem`, browser executable `VersionInfo`, `App Paths` registry read, and read-only ASCII scan of `141.0.6089.72\opera_browser.dll`.
- **Vendor documentation (via `search_web`):**
  - Chromium URL filter format & precedence (`chromium.org/administrators/url-blocklist-filter-format`), Google Chrome Enterprise `URLBlocklist`, `URLAllowlist`, `ExtensionInstallForcelist`, `ExtensionSettings`, `IncognitoModeAvailability` (`chromeenterprise.google`, `support.google.com/chrome/a`)
  - Microsoft Edge `InPrivateModeAvailability` & non-domain Edge Add-ons restriction (`learn.microsoft.com`)
  - Mozilla Firefox Policy Templates (`mozilla.github.io/policy-templates` — `WebsiteFilter`, `ExtensionSettings`, `private_browsing`, `HKCU`/`HKLM` registry keys), Firefox `WebsiteFilter.sys.mjs`, MDN WebExtension match patterns
  - Chromium SPA `history.pushState` vs `URLBlocklist` behavior (`textslashplain.com`)
