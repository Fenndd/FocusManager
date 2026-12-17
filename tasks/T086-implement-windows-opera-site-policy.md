---
id: T086
title: Implement Windows Opera and Opera GX site-policy enforcement
milestone: M2
status: partial
depends_on: ["T011", "T013"]
area: ["src/Windows/FocusManager.Platform.Windows/BrowserPolicyCatalog.cs", "src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs", "src/Windows/FocusManager.Platform.Windows/ChromiumPolicyWritePlan.cs", "tests/Windows/FocusManager.Platform.Windows.Tests/OperaPolicyCandidateTests.cs", "docs/spec/sites.md", "docs/spec/platforms/windows.md", "tasks/T086-*"]
---

# T086 — Implement Windows Opera and Opera GX site-policy enforcement

## Goal

Integrate the primary Opera family using native Windows browser policies and N1 restoration.

## Sources

Requirement identifiers: `SITE-001`, `SITE-002`, `SITE-005`, `SITE-006`, `WIN-005`.

[Site requirements](../docs/spec/sites.md), [Windows requirements](../docs/spec/platforms/windows.md), [ADR-0011](../docs/architecture/decisions/0011-opera-site-filtering.md) (accepted), [T011](T011-research-opera-site-filtering.md), and [T013](T013-support-major-browsers-on-windows.md).

## Scope

In scope:
1. Use T011 GX evidence for the family under E1. No separate standard Opera test. Check built-in VPN and DoH behavior in the family run.
2. Add Opera GX / Opera (`Software\Policies\OperaSoftware\Opera`, `URLBlocklist` / `URLAllowlist`) to the data-driven supported-browser policy table created in `T013`, respecting `WIN-005` / `K1 Q15` session isolation and FocusManager-owned policy cleanup.
3. Follow E1.1: immediately restart an affected open browser at activation, warn about unsaved work, and verify actual enforcement after restart. A safe method is still a qualification gate in [T122](T122-assess-windows-browser-restart.md). Do not start closed browsers.
4. Treat Opera and Opera GX as one supported family after integration.
5. Add unit/integration tests against an isolated test registry root covering Opera policy write, allowlist/blocklist composition, and cleanup.
6. Update `docs/spec/sites.md` (`SITE-005`) and `docs/spec/platforms/windows.md` (`WIN-005`) statuses to reflect verified Windows Opera support.

Out of scope:
- Opera MV3 browser extension, Opera Add-ons store publication, local proxy/WFP, or UI Automation (not needed while native registry policies work; escalate via ADR revision only if Opera One or a future Opera update breaks `OperaSoftware\Opera`).
- Linux Opera policy directory support (deferred under owner hold `J1`).
- Android Opera website filtering (owned by `T044` / `T031`).

## Acceptance Criteria

1. `ADR-0011` is accepted by the owner before implementation begins.
2. Unit tests verify `Software\Policies\OperaSoftware\Opera` policy application and cleanup against a test registry root.
3. In isolated Windows verify blocklist, allowlist, path rules, private windows, restart behavior, built-in VPN/DoH and cleanup on one family representative.
4. Remove Opera family from unsupported-browser handling once integrated and update SITE-005 and WIN-005.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows, including Opera policy registry and cleanup tests.
- Run the family matrix above in isolated Windows, recording the actual tested build and prior-policy restoration.
- Inspect `docs/spec/sites.md` and `docs/spec/platforms/windows.md` status alignment.

## Open Questions

None about owner approval: ADR-0011 was accepted on 2026-12-16 ([Q5](../docs/spec/decisions.md#q5-holds-verification-and-repository)). One Opera-family representative is required, not a separate Opera One gate. Live qualification, safe restart and N1 recovery remain open.

## Result

Partial, 2026-12-17. One Opera/GX Chromium policy candidate records the ADR-0011 path
`Software\Policies\OperaSoftware\Opera`. It is not in the production browser catalog.
The production policy coordinator and existing SITE-006 Opera executable/launcher matching
are unchanged. No feature or configuration flag activates the candidate.

- **AC1 verified:** ADR-0011 is accepted under Q5/R3. T011's GX experiment represents this family; there is no separate Opera One gate.
- **AC2 partial:** the injected in-memory store exercises the shared Chromium writer's wildcard allowlist, explicit blocklist and path entries, snapshot-before-replace, repeated apply, cancellation, rollback of partial write and restoration, and absent prior keys. It does not execute the real registry adapter or validate its N1 recovery in a Windows hive.
- **AC3 open:** T011 demonstrated GX native blocklist, allowlist and private navigation in a standalone prototype. The integrated isolated Windows test still needs one representative, with effective allowed/denied navigation, path and private cases, built-in VPN and DoH, safe restart per T122/E1.1, session-boundary checks, and exact before/after N1 policy comparison. No natural reload time is required.
- **AC4 open:** do not register the candidate or remove the unsupported fallback until the live matrix passes. SITE-005 and WIN-005 still say partial.

Checks on Windows: restored the platform test project from the local NuGet cache and
ran `dotnet test tests/Windows/FocusManager.Platform.Windows.Tests/FocusManager.Platform.Windows.Tests.csproj --no-restore -m:1 --disable-build-servers -p:UseSharedCompilation=false --filter FullyQualifiedName~OperaPolicyCandidateTests`.
**12 passed, zero failed or skipped** on the cancellation-order follow-up. Relative documentation links and `git diff --check`
passed. The supported catalog and unsupported matcher compare unchanged.
Full solution, real registry, browser and VM checks were not run. No host browser, service,
policy key or profile was used.

The follow-up preserves the native replacement order: preflight cancellation, clear the two
lists, install the replacement block entries without an intervening cancellation check, and
then write cancellable allow entries. An in-memory cancellation immediately after clearing
the blocklist during a reapply preserves its wildcard and the single original committed backup
until explicit release restores the original lists. Both adapters share the tested sequence;
the follow-up does not verify a live registry write.

**Integration (2026-12-17).** Independent review cleared the isolated candidate. The integration agent compared the supported catalog and unsupported executable matchers against `c74e5ed`: unchanged. [S18](../docs/spec/decisions.md#s18-t086-opera-policy-candidate) records why the fallback remains. This accepts the synthetic checks only, not the family as supported.
