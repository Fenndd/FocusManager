---
id: T058
title: Reconcile the service design with confirmed owner decisions
milestone: M2
status: done
depends_on: ["T056"]
area: ["docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md", "docs/architecture/decisions/README.md", "tasks/T003-*", "tasks/T014-*", "tasks/T016-*", "tasks/T027-*", "tasks/T047-*", "tasks/T048-*", "tasks/T049-*", "tasks/T050-*", "tasks/T051-*", "tasks/T052-*", "tasks/T058-*", "docs/spec/study-mode.md", "docs/spec/platforms/windows.md", "docs/spec/protection.md"]
---

# T058 — Reconcile the service design with confirmed owner decisions

## Goal

Produce one coherent proposed service design implementing the owner's confirmed K1 behavior, without overwriting the concurrent T056 technical clarification or silently accepting the architecture.

## Sources

- [Owner decisions K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), including the two follow-up answers on all-level service and crash cleanup.
- [Windows requirements](../docs/spec/platforms/windows.md), [sessions](../docs/spec/study-mode.md), [protection](../docs/spec/protection.md).
- [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md), [T056](T056-clarify-proposed-service-design-after-review.md), [current handoff](../STATUS.md).

## Scope

In scope:
1. Integrate K1 answers into ADR questions/decisions, retaining unanswered residual subquestions and newer Q17/Q18 accurately. One service serves all levels; no cross-user administration; UI startup and starting a new blocking session are separate settings.
2. Replace the proposed recovery snapshot exemption with an initial/recovery sweep of already-running forbidden processes under active rules; preserve system/essential exceptions and verified process/session identity. Define safe behavior when identity is not yet available, without guessing another user's rules.
3. Design removal of ongoing restrictions on controlled stop and also crash/forced termination by an independent mechanism. Define ownership, detection latency, durable cleanup ledger, failure states and cleanup/restart ordering; old cleanup must not erase recovered rules or another session's restrictions. Do not claim zero-delay cleanup or resurrect terminated applications.
4. Prove/qualify enforcement isolation to the associated Windows OS session. Distinguish stored user data from runtime session state. HKLM machine policies are excluded where they affect other sessions; HKCU/HKEY_USERS per SID also needs same-user multi-session validation. If existing browser policies cannot meet the boundary, present alternatives and a concrete owner/design gate, not a silent weaker guarantee.
5. Reconcile UI-only closing, protected session ending, per-session disabling and stopping a machine-wide host: one user's ordinary exit cannot silently stop another user's valid enforcement or expose their data.
6. Define settings retention/full uninstall cleanup, update migration with the limited test-data exception, verified own-component exemption, background notifications and per-category state. Preserve exact Windows minimum until packaging evidence selects a change.
7. Update the affected T003/T014/T016/T027/T047–T052 task boundaries/dependencies/checks; create bounded child implementation/prototype tasks before coding any new crash-cleanup/autostart/recovery work. Record a new ADR if the selected independent mechanism constitutes a separate significant architecture decision.

Out of scope: service/helper/watchdog implementation, machine installation/ACL changes, deleting databases, deploying cloud, accepting ADR-0009, account-switch restriction implementation (T059), or Linux work.

T056 is currently assigned elsewhere; wait for its accepted result or explicit scoped owner continuation and serialize these overlapping edits. The owner accepted product behavior, not the whole earlier architecture or its implementation task results.

## Acceptance Criteria

1. An answer-to-design/check map covers all K1 decisions and residual questions; stale contradictory proposal text is removed or explicitly historical.
2. Crash cleanup and active-rule recovery have a concrete protocol with race/failure checks, including host crash, forced termination, recovery overlap and two users/sessions. Unverified mechanisms are labeled as such and have bounded proof tasks.
3. Browser-policy session isolation and global-service stop semantics have discriminating checks or an explicit unresolved design blocker; no unsupported parity claim is made.
4. Linked tasks reflect the revised protocol and owner decisions; dependencies are acyclic and implementation readiness does not bypass acceptance gates.
5. Independent read-only architecture review evaluates the proposal and its evidence. ADR remains Proposed pending explicit owner acceptance; production behavior is not claimed from documentation.

## Checks

- Trace current lifecycle, snapshot, policy writer and IPC consumers against K1; inspect task/ADR/specification consistency.
- Use primary Windows/browser documentation for feasibility; record exact sources and unverified assumptions. Any active prototype requires its own ready task and isolated Windows scope.
- Inspect local links, task schema/dependencies and scoped diff; run `git diff --check`.
- No .NET/Linux run or external modification is required by this design task.

## Open Questions

The desired behavior is confirmed, but the safe independent cleanup mechanism, session-local browser method, process-owner failure handling and global-host stopping semantics require design evidence. Do not invent defaults where the source does not settle them. The exact Store minimum and ADR-0009's newer Q17/Q18 remain gated by their own evidence/owner answers.

## Result

Reconciled on 2026-12-11 (documentation-only; `ADR-0009` remains `Status: Proposed`; `T058` is in `review` following independent read-only architecture review). No code was written, no database was deleted, no Linux work (`J1`) was touched, and all `T056` technical clarifications (`D6` rules `R1–R8`/`R2g`, `DT1–DT14` and sub-rows, `D10` console/service tray boundary, `Q17`, `Q18`, `A21–A30`, `V13–V15`, `M15–M16`) were preserved intact.

### What changed

- [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (`Status: Proposed`):
  - Added the complete **K1 and L1–L6 Answer-to-Design and Check Map** covering `Q1–Q16` (including follow-ups on `Q1` and `Q16(b)`), `L1`/`L2`/`L5`/`L6`, and residual `Q17`/`Q18`.
  - Reconciled `D1–D5` and `D6` (`Q11` data preservation with current dev test-data exception; one LocalSystem service for all levels; per-user stored data vs per-session runtime state `(UserSid, SessionId, LogonId)`; no cross-user administration even for administrators; bounded retry without speculative termination when process owner is unresolved; `FocusManager.SessionHelper` as closed-UI notification actuator for `K1 Q6` / `T068`).
  - Reconciled `D7` and added **`D7.1` (Windows OS session isolation and same-user multi-session browser-policy gate `G-ISO-1`)**: excluded machine-wide `HKLM` policies (`K1 Q15`), reconciled verified full-install-path own-component exemption (`K1 Q12`) and `L6` Protected System Components vs removable Default Exceptions, extended the policy ledger with `(UserSid, SessionId, LogonId, IncarnationId, BrowserKey, Values, State)`, and explicitly documented the per-SID `HKEY_USERS\<SID>` same-user multi-session limitation with Options A/B/C and gate `G-ISO-1`.
  - Reconciled `D8` and added **`D8.1` (Active-rule recovery sweep vs initial session start, `K1 Q5`)** and **`D8.2` (Controlled-stop, UI-close, and crash/forced-termination independent cleanup protocol, `K1 Q4`/`Q16`)**: replaced the old recovery snapshot exemption with monitor-first active-rule sweep; defined controlled-stop cleanup of all ongoing restrictions; designed the independent crash-cleanup watchdog (`FocusManager.CleanupWatchdog`) with durable monotonic `IncarnationId`, active-service lease, bounded recovery grace window `T_grace`, race prevention against recovered incarnations and other sessions, and honest statements that terminated apps are not resurrected and zero-delay cleanup is not guaranteed.
  - Reconciled `D9` (unblocking `T047` status vocabulary under `K1 Q9`/`Q16(a)`), `Alternatives`, `Consequences`, `Open Questions for the Owner` (marking `Q1–Q16` answered with residual gates and keeping `Q17`/`Q18` open), `Verification Plan` (added `V16`, `V17`, `M17`, `M18`, `M19`), and `Assumptions to Validate` (added unverified `A31–A34`).
- Specifications updated with Proposed cross-references: [windows.md](../docs/spec/platforms/windows.md) (`WIN-003`, `WIN-005`, `WIN-010`), [study-mode.md](../docs/spec/study-mode.md) (`SM-002`, `SM-003`), [protection.md](../docs/spec/protection.md) (`PROT-001`).
- Linked tasks updated without removing any `ADR-0009` (`T027`) acceptance gate:
  - [T014](T014-enable-block-notifications-with-setting.md): removed stale pre-`K1` Open Question for `Q6` and linked closed-UI delivery to `T068`.
  - [T016](T016-run-agent-as-windows-service.md), [T027](T027-design-windows-service-session-boundary.md), [T047](T047-add-contract-versioning-and-agent-info.md), [T048](T048-make-windows-enforcement-session-aware.md), [T049](T049-add-windows-session-helper.md), [T050](T050-move-windows-storage-to-service-owned-partitions.md), [T051](T051-harden-agent-ipc-authorization.md), [T052](T052-host-windows-agent-as-service.md): aligned scope, checks (`V16`, `V17`, `M17–M19`), assumptions (`A31–A34`), and open gates (`Q17`, `Q18`, `G-ISO-1`, `G-STOP-1`).

### Remaining unresolved design gates for owner (before ADR-0009 acceptance)

1. **`Q17` (T056)**: Post-refusal repair path for unsafe `%ProgramData%\FocusManager` objects and the boot-time unavailable-partition tension with `K1 Q5`.
2. **`Q18` (T056)**: Whether Administrators retain ACL access to `%ProgramData%\FocusManager` alongside LocalSystem.
3. **`G-ISO-1` (D7.1, `K1 Q15`)**: Confirm Option A (per-SID `HKEY_USERS\<SID>` browser policy + active multi-session detection/disclosure, verified by `M19`/`A33`) vs Option C (per-session proxy/WFP, separate ADR).
4. **`G-STOP-1` (D8.2, `K1 Q4`/`Q16`)**: Confirm `FocusManager.CleanupWatchdog` as a separate lightweight LocalSystem service (vs SCM `SC_ACTION_RUN_COMMAND`) and machine-wide admin stop semantics when another user has an active strict session.
5. **`SM-003` vs `K1 Q5`**: Confirm fresh manual/scheduled session start keeps `SM-003` pre-start snapshot while service start/recovery runs the `D8.1` active-rule sweep.

### Proposed bounded proof child task (optional for orchestrator)

Bounded proof checks for unverified assumptions `A31`/`A32` (`V17`, `M18`) and `A33`/`A34` (`V16`, `M19`) are folded directly into `T048` and `T052` so no `ROADMAP.md` edit was required here. If the orchestrator prefers an isolated pre-implementation proof task before `T052` (or if `FocusManager.CleanupWatchdog` is treated as a separate ADR), a single bounded prototype task (e.g., `T087 — Prototype Windows crash-cleanup watchdog and same-user multi-session probe`, depends on `T027`, checks `M18` + `M19` on a Windows VM) can be added to `ROADMAP.md` before `T052` enters `ready`.

### Checks performed

- `git diff --check` on all 14 touched files: **verified** (exit code 0, no whitespace/conflict issues).
- Automated relative Markdown link, anchor, and `ADR-0009` `Status: Proposed` check across all 14 touched files: **verified** (0 broken links or anchors; `ADR-0009` remains `Status: Proposed`).
- Independent read-only architecture review (Acceptance Criterion 5): **verified** (`Accept with fixes` on 2026-12-11; all findings applied, including D10 `T068` reference and status prose sync).
- Runtime / Windows VM verification of `A31–A34`, `V16–V17`, `M17–M19`: **not verified** (out of scope for this documentation-only reconciliation task).

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
