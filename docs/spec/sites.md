# Websites (SITE)

Current owner decisions: [2026-12-14](decisions.md#oe-browsers-and-content).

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
E1. Opera and Opera GX are one primary Windows browser family with Chrome, Edge, Firefox and Brave. Use native policies with N1. No separate standard Opera verification. GX observations remain GX observations. An already open affected browser is restarted immediately when blocking starts, which applies the policies at once; a closed browser applies them when next opened ([E1.1](decisions.md#oe-browsers-and-content), owner clarification 2026-12-16). When blocking ends, Microsoft Edge still running in the background after its windows were closed is restarted so the removed policies take effect ([E1.2](decisions.md#oe-browsers-and-content)). Warn about unsaved work and report actual enforcement until applied.
D3 supersedes E4 and the dual-method ADR-0012 proposal. No FocusManager VPN, DNS tunnel, VPN permission, detection or method selector. Prefer the simplest effective supported-browser address-bar method with consent. Validate per browser.

Platforms: Android — planned · Windows — partial (T013; T086 has an isolated Opera/GX policy candidate, not an enabled target) · Linux and iOS — deferred

### SITE-006 Unsupported browsers are blocked
If a profile restricts websites, all browsers outside the supported list (SITE-005) are automatically blocked
entirely as applications during a session — in both modes (decisions E5, I4).
Otherwise, website restrictions can be bypassed by launching another browser. On Windows, Opera and Opera GX remain subject to this fallback until [T086](../../tasks/T086-implement-windows-opera-site-policy.md) qualifies the family, including safe restart and N1 restoration.

Platforms: Android — planned · Windows — partial (known unsupported browser executables blocked via AppEnforcer/SessionController during site-restricted sessions; live browser check pending) · Linux — planned · iOS — deferred
D4. Apply the accepted limitation handling to actual filtering gaps. Warn and guide in ordinary mode. In strict mode require working protection before activation or block unsupported browsers under SITE-006. No VPN-only path.
