---
id: T157
title: Assess closing the tray and Task Manager exits without a Windows service
milestone: M2
status: ready
depends_on: ["T027"]
area: ["docs/research/**", "docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md", "docs/spec/platforms/windows.md", "tasks/T157-*"]
---

# T157 — Assess closing the tray and Task Manager exits without a Windows service

## Goal

Determine, with evidence from the isolated VM, whether the two weaknesses the owner confirmed (closing FocusManager through its tray menu and ending it through Task Manager during a session) can be closed without a Windows service, so that the owner can choose between that approach and the ADR-0009 service design before implementation.

## Sources

[Owner decision R1](../docs/spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary); [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (accepted with the R1 condition); [ADR-0013](../docs/architecture/decisions/0013-windows-strict-circumvention-limits.md) and R3 (administrator bypass is an accepted limit); [WIN-010](../docs/spec/platforms/windows.md#win-010-agent-as-a-windows-service); [protection.md](../docs/spec/protection.md); [T027](T027-design-windows-service-session-boundary.md).

## Scope

Created on 2026-12-16 from the owner's ADR-0009 condition (P5 gap). Research only: no product code.

In scope:
1. Define the threat exactly: a user in an active session (standard user, and an administrator using the default auto-elevated Task Manager) ends FocusManager through the tray menu, Task Manager "End task", "End process tree" or the Details tab. Record which of these the R3 administrator limit covers and which remain in scope; an ambiguous case is recorded as an owner question, not decided.
2. Compare candidate approaches without a service against the ADR-0009 service. Examples: removing the tray exit while a session is active; a process DACL that denies termination; mutual watchdog processes; a scheduled task or Run-key restart; job objects. For each, record whether it closes each threat case, what Windows guarantees it relies on, the time a block is lifted after termination, and its cost.
3. Prototype the promising candidates on the isolated VM (`T055-VM`) with synthetic data only, in the account types that matter (standard user; administrator with UAC), and record the observed behavior.
4. Recommend one approach with reasons and record the result for the owner. If no non-service approach closes both weaknesses, state that the ADR-0009 service design applies (R1).

Out of scope: implementing the chosen approach (T048–T052, T016 or a new task), Linux (J1), changes to ADR-0009 decisions beyond recording the T157 outcome.

## Acceptance Criteria

1. A research note under `docs/research/` lists each threat case and each candidate approach with whether it closes the case, the evidence (VM observation with Windows build and account type, or a cited Microsoft source), and its cost.
2. The note recommends one approach and states plainly whether a Windows service is needed for the two confirmed weaknesses.
3. The owner's choice is recorded as an explicit `> ❓ Question:` in `docs/spec/platforms/windows.md` (WIN-010) with the recommendation; no product decision is taken on the owner's behalf.
4. No product code, no host-machine policies or processes are touched; no Linux work.

## Checks

- Inspect the research note against criteria 1–2; confirm each VM claim names the build, the account type and the steps.
- Markdown link check and `git diff --check`.

## Open Questions

None before start. The owner's choice after the research is criterion 3.

## Result

Not started. Per the owner's instruction of 2026-12-16, the next tasks start only after T003 and T007 finish.
