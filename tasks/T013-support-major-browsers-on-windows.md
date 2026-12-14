---
id: T013
title: Support major Windows browsers and block unsupported browsers
milestone: M2
status: in_progress
depends_on: ["T012"]
area: ["src/Windows/FocusManager.Platform.Windows/**", "src/Windows/FocusManager.Agent/**", "tests/Windows/FocusManager.Platform.Windows.Tests/**", "tests/Windows/FocusManager.Agent.Tests/**", "docs/spec/sites.md", "docs/spec/platforms/windows.md"]
---

# T013 — Support major Windows browsers and block unsupported browsers

## Goal

Apply site policies across supported installed Windows browsers and block known unsupported browsers during sessions that restrict sites.

## Sources

Legacy classification: type `change`; platform `windows`; priority `high`.

Requirement identifiers: `SITE-001`, `SITE-005`, `SITE-006`, `WIN-005`.

Legacy ADR associations: ADR-0007.

[Site requirements](../docs/spec/sites.md), [Windows requirements](../docs/spec/platforms/windows.md), and [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

Site restrictions currently affect only Chrome through `src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs`, at `HKCU\Software\Policies\Google\Chrome`. SITE-005 / decision I4 requires major browsers: Chromium-based browsers use their own policy registry locations; Firefox uses `WebsiteFilter`. Unsupported browsers are blocked completely during relevant sessions (SITE-006).

## Scope

Owner clarification on 2026-12-14 extends the existing T013 continuation past T012 (review) to address the reproduced data loss. Verify backup before temporary replacement, restoration on release, repeated apply and harmless empty clears across all six browsers. Service ledger work stays in T048/T050.


In scope:
1. Define an internal supported-browser list with policy locations: Chrome, Edge, Brave, Vivaldi, Chromium (verify each registry path), and Firefox (`Software\Policies\Mozilla\Firefox`, `WebsiteFilter`). Store the list as data for easy extension.
2. Apply and clear policies for all installed supported browsers.
3. Maintain known browser executables; when a profile restricts sites, block unsupported browsers as applications, including Opera until T011 supplies a mechanism.
4. Test against a test registry section, following `ChromePolicyRegistryTests`.

Out of scope:
- `HKLM` policy for strict protection belongs to M7 protection levels.
- Opera filtering belongs to T011.

## Acceptance Criteria

1. Manual Windows checks confirm site restrictions in Chrome, Edge, Firefox, and Brave.
2. An unsupported browser cannot start during a session that restricts sites.
3. Windows statuses for SITE-005 / SITE-006 and WIN-005 are updated.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows, including test-registry and unsupported-browser cases.
- Start a site-restricted session on Windows; verify Chrome, Edge, Firefox, and Brave restrictions, policy cleanup, and unsupported-browser blocking.
- Inspect browser data and requirement statuses.

## Open Questions

Resolved by [N1](../docs/spec/decisions.md#n1-temporary-replacement-and-restoration) on 2026-12-14.

## Result

### Scoped Implementation — 2026-12-12

- **Execution tier/model**: Tier 2 (owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`).
- **Changed / added files**:
  - `src/Windows/FocusManager.Platform.Windows/IBrowserPolicyRegistry.cs`: common interface (`ApplyWhitelistAsync`, `ClearWhitelistAsync`) implemented by browser policy writers.
  - `src/Windows/FocusManager.Platform.Windows/RegistryPolicyHelpers.cs`: shared registry value-clearing and subkey-tree deletion helpers.
  - `src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs`: data-driven `SupportedBrowsers` catalog (Chrome, Edge, Brave, Vivaldi, Chromium, Firefox) and `UnsupportedBrowsers` catalog (Opera including `opera.exe` and Opera-directory `launcher.exe`, Internet Explorer, Waterfox, LibreWolf, Floorp, Pale Moon, Basilisk, SeaMonkey, Tor, Thorium, Arc, Zen Browser, DuckDuckGo, Maxthon, UC Browser, SRWare Iron, Slimjet, Epic Privacy Browser, Falkon, Midori, and Yandex-directory `browser.exe`).
  - `src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs`: implements `IBrowserPolicyRegistry`; preserves `ChromePolicyRegistry()` and `ChromePolicyRegistry(string? policyPath)` for Chromium `URLBlocklist` (`"1" = "*"`) / `URLAllowlist` (`"1".."N"`).
  - `src/Windows/FocusManager.Platform.Windows/FirefoxPolicyRegistry.cs`: implements `IBrowserPolicyRegistry`; manages Firefox Enterprise `WebsiteFilter` under `HKCU\Software\Policies\Mozilla\Firefox` (`WebsiteFilter\Block\1 = "<all_urls>"`, `WebsiteFilter\Exceptions\1..N` using WebExtension match patterns `*://*.<host>/*` or `<all_urls>` for `*`, ignoring non-web browser-internal schemes such as `chrome://`).
  - `src/Windows/FocusManager.Platform.Windows/WindowsBrowserPolicyRegistry.cs`: coordinates `ApplyWhitelistAsync` and `ClearWhitelistAsync` across all six supported browsers in `BrowserPolicyCatalog.SupportedBrowsers`, with `ForRegistryPrefix(string)` for isolated registry testing.
  - `src/Windows/FocusManager.Agent/Enforcement/SiteEnforcer.cs`: updated to accept `IBrowserPolicyRegistry` (used with `WindowsBrowserPolicyRegistry` in `Program.cs` while keeping existing `ChromePolicyRegistry` test callers compatible).
  - `src/Windows/FocusManager.Agent/Program.cs`: registers `WindowsBrowserPolicyRegistry` as `IBrowserPolicyRegistry`.
  - `src/Shared/FocusManager.Core/Session/SessionController.cs`: added `ISiteRestrictedAppPolicy` so `HandleAppLaunchedAsync` routes launches matching site-restricted policy overrides to `IAppBlocker.EnforceAsync` even when `AllowedApps` is empty or lists them (`SITE-006`).
  - `src/Windows/FocusManager.Agent/Enforcement/AppEnforcer.cs`: implements `ISiteRestrictedAppPolicy` and blocks unsupported browser executables via `BrowserPolicyCatalog` whenever `AllowedSites` contains a non-whitespace pattern (including `WindowsApps`-packaged or unrooted fallback matches, while leaving supported browsers, non-browsers, and empty-site sessions unaffected).
  - `tests/Windows/FocusManager.Platform.Windows.Tests/BrowserPolicyRegistryTests.cs`: catalog invariants, Opera exclusion from supported policies, `FirefoxPolicyRegistry` formatting/apply/clear/cancellation tests, and isolated-hive `WindowsBrowserPolicyRegistry` tests across all six supported browsers.
  - `tests/Windows/FocusManager.Agent.Tests/SitePolicyIntegrationTests.cs`, `tests/Windows/FocusManager.Agent.Tests/AppEnforcerTests.cs`, `tests/Shared/FocusManager.Core.Tests/SessionControllerTests.cs`: integration and unit tests for multi-browser policy apply/clear, `SITE-006` enforcement, and `SessionController` routing.
  - **Blocked defect recorded (`2026-12-12`)**: Independent review identified that `ChromePolicyRegistry.cs:77-78` (`TryDeleteSubKeyTree` on `URLAllowlist`/`URLBlocklist`) and `FirefoxPolicyRegistry.cs:99` (`TryDeleteSubKeyTree` on `WebsiteFilter`) delete entire policy trees even on empty-site `ClearWhitelistAsync` (also triggered via `SiteEnforcer.cs:33-37`), and `ApplyWhitelistAsync` clears all values unconditionally (`ClearValues`), risking destruction of unrelated user or administrator policies across all six browsers. Moved `T013` from `review` to `blocked` pending owner conflict policy (`WIN-005`).
  - **Isolated failing-case evidence**:
    - Coordinator isolated temporary xUnit probe `UnownedPoliciesSurviveClear` seeded `42 = "other.example"` under each scoped `URLBlocklist` or `WebsiteFilter\Block` in `HKCU\Software\FocusManager.Tests\<guid>` and called `WindowsBrowserPolicyRegistry.ForRegistryPrefix(scope.RootPath).ClearWhitelistAsync()` without prior `ApplyWhitelistAsync`: expected `6` surviving policies, observed `0` surviving (**FAILED**).
    - Isolated regression-evidence tests in `tests/Windows/FocusManager.Platform.Windows.Tests/BrowserPolicyRegistryTests.cs` (`WindowsBrowserPolicyRegistry_EmptySiteClear_DeletesPreexistingUnownedPolicies_DefectEvidenceT013`) and `tests/Windows/FocusManager.Agent.Tests/SitePolicyIntegrationTests.cs` (`SiteEnforcer_EmptyWhitelistApply_DeletesPreexistingUnownedPolicies_DefectEvidenceT013`) reproduce the empty-site `ClearWhitelistAsync` / `SiteEnforcer.ApplyAsync([])` wipe inside a disposable `RegistryPolicyScope` (`HKCU\Software\FocusManager.Tests\<guid>`) without touching real `HKCU\Software\Policies` keys or running live browser enforcement.
- **Checks**:
  - `dotnet test FocusManager.Shared.slnf --nologo`: **verified** (pre-Block baseline on .NET 8 passed; post-`T007` .NET 10 run recorded below).
  - `dotnet test FocusManager.Windows.slnf --nologo`: coordinator reported clean .NET 10 isolated suite `676 passed`, while isolated temporary probe `UnownedPoliciesSurviveClear` **FAILED** (`6` expected surviving unowned policies -> `0` actual).
  - Live manual browser launch / policy enforcement checks in Chrome, Edge, Firefox, Brave, and live unsupported-browser launch (Acceptance Criteria 1 and 2 on a live desktop session), real HKCU/HKLM policy modification, and user data access: **not verified** (prohibited by safety constraints; only disposable test registry scopes were touched). `docs/spec/sites.md` and `docs/spec/platforms/windows.md` updated to record the `blocked` `WIN-005` preexisting-policy defect.
