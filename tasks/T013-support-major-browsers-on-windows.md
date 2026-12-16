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

Backup, restoration and repeated apply were resolved by [N1](../docs/spec/decisions.md#n1-temporary-replacement-and-restoration) on 2026-12-14.

Raised by the 2026-12-16 live session, for the owner:

Settled without the owner: DEFECT-2 (`[*.]host` rejected by Chromium) is fixed under [sites.md](../docs/spec/sites.md) decision I3, where `*.example.com` means the same as `example.com`, the domain and all its subdomains (orchestrator, 2026-12-16).

> ❓ Question: Chrome, Edge and Brave applied a policy change to an already open browser only after about 1 to 15 minutes, and Firefox only after a restart. Is that latency acceptable when a session starts with a browser already open, or must the product close or restart open browsers (T122 tracks the automatic-restart feasibility)?

## Result

Status `partial` (2026-12-16 live session on the disposable `T055-VM`, revision 334e119; HEAD has identical `src` and `tests`). Evidence: [live session](../docs/reviews/evidence/T013/live-session-2026-12-16.md) with raw registry exports, logs, screenshots and the diagnostic harness source under `docs/reviews/evidence/T013/`. T013 is not ready for `review`.

Implementation (unchanged from the earlier partial result): BrowserPolicyCatalog, ChromePolicyRegistry, FirefoxPolicyRegistry, WindowsBrowserPolicyRegistry, IBrowserPolicyRegistry, RegistryPolicyBackup and RegistryPolicyHelpers implement site rules and N1 backup and restoration for six browsers; Program and SiteEnforcer connect them. Automated tests use isolated test keys (`dotnet test FocusManager.Shared.slnf` 501/501 and `FocusManager.Windows.slnf` 730/730 with T119, `git diff --check` passed, earlier). Service recovery and same-account session isolation remain ADR-0009 work.

Acceptance criteria:

- AC1 (site restrictions confirmed live in Chrome, Edge, Firefox and Brave): failed through the real app. With study mode ON and three sites, the agent wrote no browser policy for any browser (registry unchanged, no backup key). Through the same registry class built with its default constructor (diagnostic harness, not the app path), Chrome 159, Edge 159 and Brave 159 enforced the policy while open after a delay of about 1 to 15 minutes, and Firefox 162 only after a restart; exact allowed sites worked in all four, wildcard sites failed in the three Chromium browsers.
- AC2 (unsupported browser cannot start): verified live with the real app. Opera 142 was killed within about 1.1 s of launch with the SITE-006 log line; with study mode OFF it ran normally.
- AC3: verified earlier in WIN-005 and SITE-005/006; not re-examined.
- N1 (registry level through the harness, six policy trees): verified. Original policies were backed up before replacement, restored byte-identically on release (three times, including after a changed list), repeated apply was idempotent, and empty clears were harmless. Not verified through the real app.

Defects found, not fixed (product code is out of this session's scope; follow-up tasks are for the coordinator to create):

1. DEFECT-1 (blocks AC1): `Program.cs:45` registers `WindowsBrowserPolicyRegistry` with `AddSingleton<T>()`; the DI container picks the public `(IEnumerable<SupportedBrowserDefinition>)` constructor (`WindowsBrowserPolicyRegistry.cs:19`) and supplies an empty list, so the registry holds 0 writers instead of 6. Applies, clears and restores are no-ops in the running agent. Evidence: `logs/harness-diag-output.txt`, `raw-registry/session-on/`.
2. DEFECT-2: `ChromePolicyRegistry.cs:122-126` writes `*.host` as `[*.]host`; Chromium reports "Policy parsing error: [*.]example.net" and the wildcard allowlist entry does not work. The unit tests assert the `[*.]` form (`BrowserPolicyRegistryTests.cs:82,182`, `ChromePolicyRegistryTests.cs:44`, `SitePolicyIntegrationTests.cs:36,127`).
3. Observation: after a restoration an empty `HKCU\Software\FocusManager\BrowserPolicyBackups` key remains.

Open items to close T013 (`partial`):

1. Fix DEFECT-1 and DEFECT-2 under a separate task with regression tests (the DI registration, and a test that builds the registry through the container; the Chromium wildcard form), after the owner answers the first open question.
2. Repeat AC1 through the real app on the disposable VM: all four browsers with the app writing policy, including live-apply behavior with the browser open versus restarted, and restoration of the seeded policies when study mode is turned OFF.
3. Repeat N1 through the real agent (restore after toggling study mode OFF and after an agent restart).
4. Owner decision on the second open question (latency of already open browsers, T122).
5. Vivaldi and Chromium were verified at registry level only (not installed).

Limits: the live run used a harness outside the repository; no Linux checks; no commit made. Owner acceptance remains open.

Delegation: tier 2 advanced_executor, requested claude-sonnet-5-5 at high effort; observed model id claude-sonnet-5-5, effort not independently verified. The earlier implementation used Gemini 4 Neon medium (L2), Gemini 4 Hydrogen medium (L3 implementation) and GPT-6.1 Sol high (independent L3 review); runtime model settings were not independently verified.

### Fix round 1 (2026-12-16)

Status stays `partial`. This round fixes the code defects from the live session on branch `fm1214/t013`. AC1 must be repeated through the real app on the disposable VM before the status can change; N1 through the real agent is still open. No live browser check was run in this round.

Changes:
- DEFECT-1: `src/Windows/FocusManager.Agent/Program.cs` registers the browser policy registry through `AddBrowserPolicyRegistry()` (defined next to `PathRulesRegistration`). It builds `WindowsBrowserPolicyRegistry` with its catalog constructor instead of `AddSingleton<WindowsBrowserPolicyRegistry>()`. `WindowsBrowserPolicyRegistry.Browsers` exposes the six managed browsers for tests.
- DEFECT-2: `src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs` (`NormalizeAllowRule`) writes `*.host` and `[*.]host` as the plain `host`, so no `[*.]` value is written any more. Chromium treats a plain host as the host and its subdomains (I3; live evidence `docs/reviews/evidence/T013/live-session-2026-12-16.md`, DEFECT-2 section). `FirefoxPolicyRegistry` was checked against I3 and not changed: it writes `*://*.host/*`, which covers the apex and subdomains, and the existing tests assert that form.
- Minor 3: `src/Windows/FocusManager.Platform.Windows/RegistryPolicyBackup.cs` deletes the shared backup root after the last restoration. It deletes only an empty key whose name is `BrowserPolicyBackups` or `FocusManagerPolicyBackups`, and only when no other backup remains. The deletion is best effort. This keeps N1 intact, because an empty key holds no policy values.

Tests:
- New `tests/Windows/FocusManager.Agent.Tests/BrowserPolicyRegistrationTests.cs` (3): resolves `IBrowserPolicyRegistry` through a real container and checks the six catalog browsers in order; checks that both registrations return the same instance; checks that `Program.cs` calls the extension and does not register the type directly.
- `ChromePolicyRegistryTests`: new `ApplyWhitelistAsync_WritesEveryWildcardSpellingAsPlainHost_NeverBracketWildcard`; the expected `[*.]wikipedia.org` became `wikipedia.org`.
- `BrowserPolicyRegistryTests`: the six-browser test expects `microsoft.com` and checks that the backup root is removed after clear; new `BackupRoot_IsKeptWhileAnotherBackupRemains_AndRemovedAfterTheLastRestore`.
- `SitePolicyIntegrationTests`: two `[*.]` expectations became plain hosts.

Fail-before check: the old registration and the old Chromium and backup code were restored temporarily, and the changed and new tests were run with a filter. `FocusManager.Agent.Tests` failed 4 of 10 and `FocusManager.Platform.Windows.Tests` failed 4 of 65. The failing test names were not captured, because the quiet output shows only counts. The fixed sources were then copied back and compared with `cmp`.

Checks (`dotnet test FocusManager.Windows.slnf --nologo -v q`, exit 0, 0 failed, 0 skipped):
- Before the fix: Persistence.Sqlite.Tests 276, Core.Tests 1193, Agent.Tests 73, Platform.Windows.Tests 218 (1760 total).
- After the fix: Persistence.Sqlite.Tests 276, Core.Tests 1193, Agent.Tests 76, Platform.Windows.Tests 220 (1765 total).
- `node contracts/generate.mjs --check`: up to date.
- `git diff --check`: clean.
- Not run: a separate `FocusManager.Shared.slnf` run. The Shared projects are in the Windows run above, and no Shared code changed. `test-vectors/` unchanged; no shared matching rule changed.

Limitations:
- No live check on the VM in this round. AC1 and the N1 real-app check remain open.
- `ChromePolicyRegistry` is still registered with `AddSingleton<ChromePolicyRegistry>()` in `Program.cs`. It resolves its parameterless constructor, which works, but it is not covered by the new composition test.
- The DEFECT-3 cleanup and its tests run against isolated test keys only. The production root `HKCU\Software\FocusManager\BrowserPolicyBackups` was not touched.
