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

Add Windows Opera GX and Opera One to FocusManager's Chromium policy-managed browser registry (`Software\Policies\OperaSoftware\Opera`) with startup/restart handling, verify Opera One and built-in VPN/DoH behavior, and remove Opera from the unsupported-browser block list once verified.

## Sources

Requirement identifiers: `SITE-001`, `SITE-002`, `SITE-005`, `SITE-006`, `WIN-005`.

[Site requirements](../docs/spec/sites.md), [Windows requirements](../docs/spec/platforms/windows.md), [ADR-0011](../docs/architecture/decisions/0011-opera-site-filtering.md) (Proposed), [T011](T011-research-opera-site-filtering.md), and [T013](T013-support-major-browsers-on-windows.md).

## Scope

In scope:
1. Verify on a real Windows Opera One (`Opera Stable`) installation whether it reads `HKCU\Software\Policies\OperaSoftware\Opera` identically to Opera GX `141.0.6089.72`, and verify whether Opera's built-in VPN and DoH respect `URLBlocklist` / `URLAllowlist`.
2. Add Opera GX / Opera (`Software\Policies\OperaSoftware\Opera`, `URLBlocklist` / `URLAllowlist`) to the data-driven supported-browser policy table created in `T013`, respecting `WIN-005` / `K1 Q15` session isolation and FocusManager-owned policy cleanup.
3. Ensure already-running Opera / Opera GX processes are handled when a site-restricted session starts or updates (because `T011` measured that Opera GX does not hot-reload registry policies within 6 seconds while running).
4. Remove verified Opera executables (`opera.exe` for Opera GX / verified Opera One) from the `SITE-006` unsupported-browser block list while keeping any unverified Opera channel blocked until verified.
5. Add unit/integration tests against an isolated test registry root covering Opera policy write, allowlist/blocklist composition, and cleanup.
6. Update `docs/spec/sites.md` (`SITE-005`) and `docs/spec/platforms/windows.md` (`WIN-005`) statuses to reflect verified Windows Opera support.

Out of scope:
- Opera MV3 browser extension, Opera Add-ons store publication, local proxy/WFP, or UI Automation (not needed while native registry policies work; escalate via ADR revision only if Opera One or a future Opera update breaks `OperaSoftware\Opera`).
- Linux Opera policy directory support (deferred under owner hold `J1`).
- Android Opera website filtering (owned by `T044` / `T031`).

## Acceptance Criteria

1. `ADR-0011` is accepted by the owner before implementation begins.
2. Unit tests verify `Software\Policies\OperaSoftware\Opera` policy application and cleanup against a test registry root.
3. Manual Windows checks verify blocklist, allowlist, path allowlist, private/incognito window blocking, restart-on-session-start behavior, built-in VPN/DoH interaction, and policy cleanup on Opera GX and Opera One.
4. Opera is removed from the `SITE-006` unsupported-browser block list for verified variants, and `SITE-005` / `WIN-005` statuses are updated.

## Checks

- Run `dotnet test FocusManager.Windows.slnf` on Windows, including Opera policy registry and cleanup tests.
- Run manual Windows verification on Opera GX and Opera One (normal + private window, allowlist + blocklist, built-in VPN/DoH enabled, clean policy removal on session end).
- Inspect `docs/spec/sites.md` and `docs/spec/platforms/windows.md` status alignment.

## Open Questions

None (depends on owner acceptance of `ADR-0011` and verification of Opera One during step 1).

## Result

Not started. Created from `T011` Windows Opera GX research (`ADR-0011`, Proposed).
