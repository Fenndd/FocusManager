# ADR-0011: Windows Opera and Opera GX Site-Filtering Mechanism

> **Owner update, 2026-12-14 (T121).** E1 makes Opera including GX one primary family. No separate standard Opera proof. Prefer automatic restart where feasible under N1. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. ADR remains proposed.

- Status: Accepted (owner, 2026-12-16, with T011; [decisions Q5](../../spec/decisions.md#q5-holds-verification-and-repository))
- Date: 2026-12-11

## Context

Owner decision of 2026-11-16 (`SITE-005`) requires Opera support alongside Chrome, Edge, Firefox, and Brave. Earlier forum reports and volunteer moderator replies claimed Opera ignores Chromium enterprise policies (`URLBlocklist` / `URLAllowlist`) and disables `opera://policy`. Under the 2026-11-18 owner clarification in `T011` (`T057`), FocusManager must test the minimal Chrome-style Windows registry policy approach on current Opera / Opera GX before considering heavier or higher-friction alternatives such as a browser extension, local filtering proxy + WFP, or UI Automation.

Linux research, prototypes, and validation remain deferred under [owner decision J1](../../spec/decisions.md#j1-linux-development-hold). Android Opera website filtering is researched under `T044` / `T008` (address-bar Accessibility and local `VpnService`).

## Decision

1. **Windows mechanism (proposed for owner acceptance):** Use Chromium's native `URLBlocklist` / `URLAllowlist` registry policy mechanism for Opera GX (and Opera One once verified on an Opera One install) via the compiled-in registry key:
   - `HKCU\Software\Policies\OperaSoftware\Opera` (note: **no space** in `OperaSoftware`).
2. **Startup / reload handling:** Because Opera GX reads `HKCU\Software\Policies\OperaSoftware\Opera` at browser startup and does **not** automatically hot-reload registry changes within 6 seconds while running, Windows session start/update enforcement must apply the same browser-restart / process-refresh handling used for other policy-managed Chromium browsers (`T013` / `T048` / `WIN-005`).
3. **Session isolation and cleanup:** Apply the same per-user / per-session scope, FocusManager-owned policy tracking, and crash/stop cleanup rules defined by `WIN-005` / `WIN-010` / `T058` / `T048`. Do not write machine-wide `HKLM` policies that violate `K1 Q15` session isolation.
4. **Scope boundaries:**
   - Do **not** build an Opera MV3 extension, local filtering proxy + WFP driver, or UI Automation address-bar blocker for Windows Opera unless a future Opera release removes `SOFTWARE\Policies\OperaSoftware\Opera` support or an Opera One verification test proves Opera One uses a different path or ignores it.
   - Until `T086` implements and verifies Opera / Opera GX policy enforcement (including an Opera One install check), Opera remains blocked as an unsupported browser during site-restricted sessions (`SITE-006`).
   - Linux Opera policy directory verification remains deferred under `J1`.

## Evidence

### Verified on Windows (2026-12-11, isolated `--user-data-dir`, Opera GX `141.0.6089.72` / Chromium `158.0.8127.37`)

- **Binary string inspection (`141.0.6089.72\opera_browser.dll`):** UTF-16LE scan found `SOFTWARE\Policies\OperaSoftware\Opera` as the sole browser policy registry key (alongside ASCII `URLBlocklist` and `URLAllowlist`).
- **Why earlier forum claims failed:** `opera://policy` returns `net::ERR_INVALID_URL` (rewritten to `chrome://policy/`), and all 5 commonly guessed registry paths had zero effect on `https://example.com`:
  - `HKCU\Software\Policies\Google\Chrome`
  - `HKCU\Software\Policies\Chromium`
  - `HKCU\Software\Policies\Opera Software\Opera GX Stable`
  - `HKCU\Software\Policies\Opera Software\Opera Stable`
  - `HKCU\Software\Policies\Opera Software`
- **Verified enforcement under `HKCU\Software\Policies\OperaSoftware\Opera`:**
  - Blocklist mode (`URLBlocklist\1 = "example.com"`, `URLAllowlist\1 = "example.org"`): `https://example.com` blocked with `net::ERR_BLOCKED_BY_ADMINISTRATOR`; `https://example.org` loaded normally.
  - Whitelist mode (`URLBlocklist\1 = "*"`, `URLAllowlist\1 = "example.org"`, `URLAllowlist\2 = "example.com/allowed"`): `https://example.com/` blocked (`net::ERR_BLOCKED_BY_ADMINISTRATOR`); `https://example.org/` allowed; `https://example.com/allowed` allowed (path-level allowlist works).
  - Incognito / Private browser context (`Target.createBrowserContext`): `https://example.com/` blocked (`net::ERR_BLOCKED_BY_ADMINISTRATOR`); `https://example.org/` allowed.
  - Live reload behavior: removing or adding `URLBlocklist` while Opera GX remained open did not change blocking within 3–6 seconds; policy changes take effect on Opera restart.
- **Cleanup verified:** Post-test `HKCU\Software\Policies` export matched the pre-test snapshot byte-for-byte; zero running `opera.exe` processes remained.

### Unverified / Deferred

- **Opera One (`Opera Stable`) and Opera Developer on Windows:** Not installed on the test host. The shared compiled key name (`OperaSoftware\Opera`) strongly indicates shared Opera Chromium branding, but `T086` must verify Opera One before marking Opera One supported.
- **Opera built-in VPN and DoH interaction:** Expected to remain blocked because `URLBlocklist` is enforced at Chromium's navigation layer before network fetch, but not directly runtime-tested with Opera VPN enabled; verify in `T086`.
- **Linux Opera policy path:** Deferred under owner hold `J1`.
- **Android Opera:** Governed by `T044` / `T008` (address-bar Accessibility and local `VpnService`), not desktop registry policies.

## Alternatives Considered

1. **Opera MV3 extension + fail-closed agent heartbeat:** Rejected while native Chromium registry policies work. An extension requires manual user installation, incognito and all-sites permission grants, Opera Add-ons store review or developer-mode sideloading, and cannot prevent user disablement (only detect it after a heartbeat interval).
2. **Local filtering proxy + user-mode WFP:** Rejected as disproportionate complexity. Host-level only (no path allowlists), conflicts with user proxies/VPNs, and adds a large network attack surface.
3. **DNS / hosts filtering or WFP SNI inspection:** Rejected. Bypassed by DoH, ECH, and Opera's built-in VPN; SNI inspection requires a signed kernel driver.
4. **Windows UI Automation address-bar reading:** Rejected. Reactive (page loads before blocking), locale-dependent, and fragile across browser updates.
5. **Status quo (block Opera permanently under `SITE-006`):** Rejected because `SITE-005` requires Opera support and a low-cost native mechanism is verified on Opera GX.

## Consequences

- **Easier:** Opera GX (and likely Opera One) reuses FocusManager's existing Chromium `URLBlocklist` / `URLAllowlist` policy architecture (`T013`) with no browser extension, no store publication, full incognito coverage, and path-level allowlist support.
- **Harder / Operational constraints:**
  - `opera://policy` cannot be used for manual diagnostics because Opera disables it; verification must test actual navigation (`ERR_BLOCKED_BY_ADMINISTRATOR`).
  - Because Opera GX does not hot-reload registry changes while running, FocusManager must handle already-running Opera instances when a site-restricted session starts or updates.
  - Opera could theoretically change or remove the `SOFTWARE\Policies\OperaSoftware\Opera` key in a future release; `T086` should keep `SITE-006` fallback/detection in mind if policy support ever regresses.
- **Tasks arising:** `T086` (Windows Opera / Opera GX policy integration and Opera One verification, dependent on `T011` and `T013`). Linux Opera policy verification remains deferred under `J1`.
