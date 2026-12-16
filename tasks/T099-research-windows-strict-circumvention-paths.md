---
id: T099
title: Research Windows strict-level uninstall, process and settings protection
milestone: M7
status: done
depends_on: ["T027", "T058"]
area: ["tasks/T099-research-windows-strict-circumvention-paths.md", "docs/research/windows-strict-protection.md", "docs/architecture/decisions/**", "docs/spec/protection.md"]
---

# T099 — Research Windows strict-level uninstall, process and settings protection

## Goal

Establish, with primary-source evidence, which Windows circumvention paths strict mode can actually cover without breaking session isolation, and record an honest capability list that the warning text (PROT-009) and implementation children can rely on.

## Sources

- [PROT-007](../docs/spec/protection.md#prot-007-uninstall-protection), [PROT-008](../docs/spec/protection.md#prot-008-blocking-system-settings), [PROT-009](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), [PROT-001](../docs/spec/protection.md#prot-001-four-protection-levels) (controlled service stop needs the allowed-exit check).
- [K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior): Q8 (no promise against an administrator using OS powers), Q13 (retain-or-remove choice on a permitted uninstall, restrictions cleaned up in both cases), Q15 (restrictions affect only the associated Windows session), Q16 (cleanup after stop and after crash); [I5](../docs/spec/decisions.md#i5-protection-on-windows-win-005-win-007-) as superseded by K1.
- [Windows requirements](../docs/spec/platforms/windows.md) (WIN-001, WIN-005, WIN-010), proposed [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (service identity, D8.2 controlled stop and cleanup, gate `G-STOP-1`), reconciled by [T058](T058-reconcile-service-design-with-owner-decisions.md).
- Related researched topics that this task must not duplicate: [T059](T059-research-optional-windows-account-switch-restriction.md) (account switching) and [T080](T080-verify-microsoft-store-windows-packaging.md) (Store packaging).
- Owner question [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention).

## Scope

In scope: for each of these Windows circumvention paths, compare the supported mechanisms and state privilege required, actual scope (per session, per user or machine-wide), known bypasses, interaction with session isolation (K1 Q15), behavior after a service crash or controlled stop (K1 Q16), and the cost of recovery for the user:
1. Uninstall paths: Apps and Features, the installer, `msiexec`/package removal, `sc delete`, and the retain-or-remove choice (K1 Q13).
2. Ending enforcement: Task Manager and other process termination, stopping the service from the service console or `sc stop`, and who is allowed to stop it during a strict session (consistent with PROT-001 and ADR-0009 D8.2).
3. Reaching those tools: per-user policy against Task Manager and similar, versus machine-wide policy that would affect other sessions (not acceptable under K1 Q15 unless the owner says otherwise).
4. Whether any mechanism can be applied only while a strict session is active and removed afterwards, including after a crash.
5. A list of capability states (supported, partial, unsupported, unverified) per path, with the user-visible limitation text input needed by PROT-009.

Out of scope: applying any policy or ACL to this machine, production code, unsupported system patching, claiming resistance to an administrator using OS powers outside FocusManager (K1 Q8), account switching (T059), Store/installer packaging verification (T080, T079), and Linux (J1 hold). A prototype is allowed only as a separately defined ready task in an isolated Windows environment; none exists.

## Acceptance Criteria

1. `docs/research/windows-strict-protection.md` has one table row per path above with primary-source links (current Microsoft documentation), the data points listed in Scope, and a capability state; any claim not backed by evidence is marked unverified.
2. The note states which mechanisms would be machine-wide or affect other sessions and therefore cannot be chosen without an owner decision; each such case is returned as a `> ❓ Question:` in `docs/spec/protection.md` or linked to P8.
3. A proposed ADR (new file in `docs/architecture/decisions/`, status Proposed, no existing ADR edited) records the recommended mechanism per path or the honest limitation, and lists bounded implementation child tasks with their prerequisites; it does not accept itself.
4. The note proposes the capability identifiers and truthful-limitation wording inputs that T100 reports and T101 shows.
5. No setting, ACL, policy or service on the development machine was changed (the diff contains documentation only).

## Checks

- Review the note, ADR and `docs/spec/protection.md` for contradictions with K1, PROT-007/008/009 and ADR-0009.
- Verify relative Markdown links and run `git diff --check`.
- Record unavailable prototype commands honestly: no existing project command tests circumvention resistance, and no isolated Windows environment is assumed.

## Open Questions

None blocking the research. Its result informs [P8](../docs/spec/protection.md#prot-009-warning-about-possible-circumvention), which the owner answers before the warning text and any strict-mode uninstall or process protection is implemented. The new ADR number is assigned by the orchestrator at creation to avoid a clash with ADRs created by other tasks.

## Result

Research completed on 2026-12-12 by a delegated executor (Tier 2 working default; owner explicitly overrode model to Gemini 4 Hydrogen High via `inherit`). No host Windows setting, ACL, registry key, policy, or service was modified; no production code or ADR acceptance was performed.

Created artifacts:
- [docs/research/windows-strict-protection.md](../docs/research/windows-strict-protection.md): Primary-source circumvention analysis matrix (`learn.microsoft.com`, checked 2026-12-12) covering uninstall paths (`U1`–`U6`), stopping/terminating enforcement (`E1`–`E5`), reaching system tools and settings (`T1`–`T6`), strict-session-only lifecycle & crash cleanup (`K1 Q16`), machine-wide/cross-session conflicts (`K1 Q15`, `G-STOP-1`, `G-ISO-1`), capability identifiers, and `PROT-009` limitation wording inputs for [T100](T100-integrate-protection-runtime-into-windows-agent.md) and [T101](T101-implement-desktop-protection-settings-and-exit-screens.md).
- [ADR-0013](../docs/architecture/decisions/0013-windows-strict-circumvention-limits.md) (`Status: Proposed`): Proposes relying on the `LocalSystem` service boundary (`ADR-0009`) for standard-user resistance, accepting `K1 Q8` administrator OS-power limits and `MSIX`/`PPL` limits honestly, ephemeral `SERVICE_ACCEPT_STOP` withholding (`G-STOP-1`), website-channel uninstaller live strict-mode check without `ARPNOREMOVE`, rejecting `HKLM` policies (`K1 Q15`), deferring optional `HKCU` `PROT-008` toggles to `P8`, and listing bounded candidate child scopes (`T116`–`T119`) gated on `T099` acceptance, `P8`, and `G-STOP-1`.

Proposed `docs/spec/protection.md` (`P8`) and `docs/architecture/decisions/README.md` updates were returned to the orchestrator for coordinated integration (not edited directly by this task).

Checks:
- Relative Markdown links and `git diff --check` verified cleanly (`verified`).
- Contradiction review against `K1`, `PROT-001`/`007`/`008`/`009`, and proposed `ADR-0009` completed (`verified`).
- Runtime prototype / Windows VM enforcement checks: `not verified` (unavailable — no isolated Windows VM test harness exists in this documentation-only task; unimplemented/untested mechanisms remain marked `unverified` in the capability table).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
