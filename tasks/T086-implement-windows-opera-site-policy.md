---
id: T086
title: Implement Windows Opera and Opera GX site-policy enforcement
milestone: M2
status: planned
depends_on: ["T011", "T013"]
area: ["src/Windows/FocusManager.Platform.Windows/**", "src/Windows/FocusManager.Agent/**", "tests/Windows/FocusManager.Platform.Windows.Tests/**", "tests/Windows/FocusManager.Agent.Tests/**", "docs/spec/sites.md", "docs/spec/platforms/windows.md"]
---

# T086 — Implement Windows Opera and Opera GX site-policy enforcement

## Goal

Integrate the primary Opera family using native Windows browser policies and N1 restoration.

## Sources

Requirement identifiers: `SITE-001`, `SITE-002`, `SITE-005`, `SITE-006`, `WIN-005`.

[Site requirements](../docs/spec/sites.md), [Windows requirements](../docs/spec/platforms/windows.md), [ADR-0011](../docs/architecture/decisions/0011-opera-site-filtering.md) (Proposed), [T011](T011-research-opera-site-filtering.md), and [T013](T013-support-major-browsers-on-windows.md).

## Scope

In scope:
1. Use T011 GX evidence for the family under E1. No separate standard Opera test. Check built-in VPN and DoH behavior in the family run.
2. Add Opera GX / Opera (`Software\Policies\OperaSoftware\Opera`, `URLBlocklist` / `URLAllowlist`) to the data-driven supported-browser policy table created in `T013`, respecting `WIN-005` / `K1 Q15` session isolation and FocusManager-owned policy cleanup.
3. Automatically restart an affected open browser at activation where feasible. Warn about unsaved work and verify actual enforcement after restart.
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

ADR-0011 still requires reconciliation and approval. No additional variant gate.

## Result

Not started. Created from `T011` Windows Opera GX research (`ADR-0011`, Proposed).
