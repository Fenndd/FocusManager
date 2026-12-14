---
id: T013
title: Support major Windows browsers and block unsupported browsers
milestone: M2
status: partial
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

Before T013, site restrictions affected only Chrome through `src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs`, at `HKCU\Software\Policies\Google\Chrome`. SITE-005 / decision I4 requires major browsers: Chromium-based browsers use their own policy registry locations; Firefox uses `WebsiteFilter`. Unsupported browsers are blocked completely during relevant sessions (SITE-006).

## Scope

T121 planning update. For live verification record whether each browser applies policies while open. E1 automatic restart feasibility is tracked separately in T122. Opera family integration stays in T086.

T013 continues under the previously authorized Wave 7 scope with T012 in review. N1 resolves the data-loss question on 2026-12-14. Verify backup before temporary replacement, restoration on release, repeated apply and harmless empty clears across all six browsers. Service ledger work stays in T048/T050.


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

Partial on 2026-12-14. The automated implementation is committed for isolated desktop validation. Owner acceptance remains open.

- AC1 remains unverified in live Chrome, Edge, Firefox and Brave. BrowserPolicyCatalog, ChromePolicyRegistry, FirefoxPolicyRegistry, WindowsBrowserPolicyRegistry, IBrowserPolicyRegistry, RegistryPolicyBackup and RegistryPolicyHelpers implement site rules and N1 backup and restoration for six browsers. Program and SiteEnforcer connect the writers. Backups are outside the policy tree and persist across writer recreation. Service recovery and same-account session isolation remain separate ADR-0009 work.
- AC2 passed synthetic AppEnforcer and SessionController tests for known unsupported browsers. Live launch blocking remains unverified.
- AC3 verified in WIN-005 and SITE-005/006. The owner selected temporary replacement under N1.

BrowserPolicyRegistryTests, ChromePolicyRegistryTests and SitePolicyIntegrationTests use isolated test keys. Empty clears now preserve 6/6 seeded policies, compared with 0/6 before the fix. Tests cover repeated application, recovery after writer recreation, value types, nested keys, cancellation and partial failures. The platform project grants test access to internals. Independent review found missing revalidation on reapply and inconsistent absence flags with snapshots. Both were fixed with regression tests and re-reviewed without further findings.

Combined with T119, dotnet test FocusManager.Shared.slnf passed 501/501 and dotnet test FocusManager.Windows.slnf passed 730/730. git diff --check passed. No live policy changes or Linux checks. To close AC1 and AC2, use a disposable Windows desktop, verify site restrictions and original-policy restoration in the four required browsers, and attempt an unsupported browser launch during restriction.

Syndicate requested Gemini 4 Neon medium for L2, Gemini 4 Hydrogen medium for L3 implementation and GPT-6.1 Sol high for independent L3 review. Runtime model settings were not independently verified.
