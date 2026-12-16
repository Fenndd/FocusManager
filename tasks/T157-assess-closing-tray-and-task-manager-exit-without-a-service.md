---
id: T157
title: Assess closing the tray and Task Manager exits without a Windows service
milestone: M2
status: done
depends_on: ["T027"]
area: ["docs/research/T157-no-service-tray-and-task-manager-exit.md", "docs/spec/platforms/windows.md", "tasks/T157-*"]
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

None for the assessment. AC3 requires recording the outstanding product choices in WIN-010. The owner decision remains a prerequisite for T048.

## Result

Research completed on 2026-12-16/17 (run fm1214-dev, L3 worker under L2-1219). The assessment is complete; the owner has not chosen a product mechanism.

**Summary.** Evidence from `T055-VM` (Windows 11 Enterprise LTSC 2024 Evaluation 24H2, build 26100.1742, snapshot `t013-owner-ready`, UAC default):

- Tray exit: closable without a service by gating or removing the unconditional "Exit FocusManager Agent" item (code-read: `TrayHost.cs:141-142`, `TrayHost.cs:191-194`, `AgentHostedService.cs:223-226`); the menu click itself was not exercised.
- Task Manager, standard user (real separate session): the termination step alone was prevented in isolated tests, not in an end-to-end usable product configuration, by default cross-account process security or by a process DACL denying `PROCESS_TERMINATE`, `WRITE_DAC` and `WRITE_OWNER` to Everyone and OWNER RIGHTS (Details "End task", "End process tree" and Processes "End task" all got "Access denied").
- Task Manager, default administrator (auto-elevated, no UAC prompt, `SeDebugPrivilege` enabled): ended every target, including a deny-DACL process, the unmodified FocusManager agent and a LocalSystem test service. No candidate prevents it, including the ADR-0009 service. Only restarts are possible: SCM recovery about 0.05 s, scheduled-task watchdog pair about 0.17-0.29 s, scheduled-task repetition 27-58 s, restart-on-failure did not restart a terminated process.
- Recommendation: no Windows service for the two confirmed weaknesses. Whether the default administrator's Task Manager is "ending it in Task Manager" or the R3 administrator limit is ambiguous and recorded as an owner question, not decided.
- Restart-based candidates must reapply the active session after a forced termination under K1 Q16(b) and Q5; the ADR-0009 cleanup/restart ordering still needs proof (T052/T058).

**Outputs.** [Research note](../docs/research/T157-no-service-tray-and-task-manager-exit.md) (with screenshots in `docs/research/T157-assets/`), two `> ❓ Question:` entries and a result note in [WIN-010](../docs/spec/platforms/windows.md#win-010-agent-as-a-windows-service) (AC3), and the Russian owner summary [docs/reviews/2026-12-16-t157-no-service-assessment.ru.md](../docs/reviews/2026-12-16-t157-no-service-assessment.ru.md).

**Checks.**

- AC1 (threat cases, candidates, evidence, cost): research note sections 3-5; each VM claim names the build, the account type and the steps. Verified by inspection.
- AC2 (one recommendation, service needed or not): research note sections 1 and 7. Verified by inspection.
- AC3: the choice and the boundary are two `> ❓ Question:` entries in WIN-010; no product decision taken.
- AC4: no product code, no host setting or process touched (only `docs/`, this task file and the git-ignored `.agent-local/` changed); no Linux work. The VM was restored from `t013-owner-ready`, no snapshot created, and powered off at the end. Cleanup inside the guest is described in the research note, section 9 (an empty orphan profile directory of the deleted synthetic user remains until the snapshot is restored).
- Documentation review on 2026-12-17: candidate 7 now cites Microsoft on logon semantics; WIN-009 and the untested baseline follow Q1. Checked the local Markdown links and `git diff --check`.

**Limitations.** Windows 11 24H2 build 26100 only (Windows 10 22H2 build 19045 not tested); agent operation without elevation not tested (the agent manifest requires administrator, `app.manifest:7`); the tray menu click and Task Manager multi-select against a watchdog pair were not exercised; Microsoft Learn pages were read for `OpenProcess`, process access rights, job objects, service failure actions and task restart settings during the original research. The later Run-key citation is documentary evidence only.

**Review.** The independent review of `5b5ed76` (checkpoint `fm1219-t157`) found two P2 issues, both corrected: a usable standard-user setup is not demonstrated, and K1 Q16(b) already requires session recovery. Remaining proof belongs to T052/T058. Original worker: claude-sonnet-5-5 high (tier 2 advanced_executor, requested).

**Acceptance.** Provisionally accepted on 2026-12-17 by the delegated intake agent (Astra 6.3 high requested) under [S2](../docs/spec/decisions.md#s2-t157-research-only). AC1-AC4 cover the assessment, recommendation and explicit questions only. R1 presentation and the owner's choice are still required before T048. No service, process protection or administrator exception was approved.
