# Websites (SITE)

### SITE-001 Blocking websites
During a session, opening a website forbidden by the profile's rules (PRF-002) is blocked.

Platforms: Android — planned · Windows — partial (`T013` N1 backup and restoration verified in isolated tests; live multi-browser check pending) · Linux — planned · iOS — deferred

### SITE-002 Host pattern format
A list entry is a host pattern:
- `example.com` — the domain itself **and all its subdomains** (decision I3);
- `*.example.com` — the same (accepted for compatibility);
- `*` — any host.

Matching is case insensitive. Scheme, path, and port are ignored in the pattern (website sections — CNT-002).

Platforms: Android — planned · Windows — done · Linux — planned · iOS — deferred

### SITE-003 Input normalization
When adding a pattern, it is cleaned up: whitespace and `/` are trimmed; input containing internal whitespace is rejected;
duplicates are not added.

Platforms: Android — planned · Windows — done · Linux — planned · iOS — deferred

### SITE-004 Empty list means no restrictions
If the profile's website list is empty, websites are not restricted (PRF-004).

Platforms: Android — planned · Windows — done · Linux — planned · iOS — deferred

### SITE-005 Supported browsers
The platform's **most used browsers** according to statistics (StatCounter) are supported; the list is reviewed
against statistics before major releases. All other browsers are unsupported (SITE-006). Decision I4.

Initial list (StatCounter, October 2026):
- Desktop: Chrome (~67%), Edge (~13%), Firefox (~6%), Opera (~3%), Brave (~1%). Safari is macOS only and is not needed;
- Android: Chrome, Samsung Internet, Opera, Firefox (global shares include iOS; a separate Android share was not found).

Desktop browsers fall into two groups:
- **Chromium-based** (Chrome, Edge, Brave, Vivaldi, Chromium, etc.) — a shared enterprise policy mechanism
  (`URLBlocklist`/`URLAllowlist`); each browser reads them from its own registry key/directory,
  so FocusManager maintains an internal list of known browsers and their locations;
- **Firefox** — its own policy mechanism (`WebsiteFilter`), supported separately.

The user does not need to select browsers: policies apply to all installed supported browsers.
**Opera is supported** (owner's decision, 2026-11-16). Research in [T011](../../tasks/T011-research-opera-site-filtering.md) verified on Windows that Opera GX `141.0.6089.72` (Chromium `158.0.8127.37`) enforces Chromium `URLBlocklist` / `URLAllowlist` policies (including allowlist mode, path-level allowlist, and private/incognito windows) via `HKCU\Software\Policies\OperaSoftware\Opera` (no space in `OperaSoftware`), even though `opera://policy` is disabled; see proposed [ADR-0011](../architecture/decisions/0011-opera-site-filtering.md). Opera GX loads the policy at startup and does not hot-reload registry edits while running. Opera One verification on Windows and implementation belong to [T086](../../tasks/T086-implement-windows-opera-site-policy.md); Linux Opera policy verification is deferred under [J1](decisions.md#j1-linux-development-hold). Until `T086` is implemented and accepted, Opera remains blocked as unsupported (SITE-006).
On Android, supported browsers depend on the selected filtering method (AND-005).

Platforms: Android — planned · Windows — partial (`T013` N1 backup and restoration verified in isolated tests; Opera remains blocked under SITE-006 pending T086; live multi-browser check pending) · Linux — planned · iOS — deferred

### SITE-006 Unsupported browsers are blocked
If a profile restricts websites, all browsers outside the supported list (SITE-005) are automatically blocked
entirely as applications during a session — in both modes (decisions E5, I4).
Otherwise, website restrictions can be bypassed by launching another browser.

Platforms: Android — planned · Windows — partial (known unsupported browser executables blocked via AppEnforcer/SessionController during site-restricted sessions; live browser check pending) · Linux — planned · iOS — deferred
Note: on Android, VPN filtering filters DNS queries across apps and browsers, while `T044` / proposed [ADR-0012](../architecture/decisions/0012-android-website-filtering.md) verified on an API 36 emulator that browser-owned encrypted DNS (Chrome Secure DNS / DoH) and direct IP literals bypass a DNS-only `VpnService`; pairing with address-bar `AccessibilityService` (`AND-005`) or blocking unverified browsers remains covered by `T031`.
> ❓ Question (T031 / T113): When the user chooses Local DNS-only `VpnService` without Accessibility (`AND-005`), browser Secure DNS (DoH) and IP-literal navigation bypass DNS filtering (`ADR-0012`). Confirm whether showing a prominent warning/guidance to disable Secure DNS (or pair with Accessibility) is sufficient, or whether browsers whose DoH cannot be prevented should trigger extra restrictions in VPN-only mode.
