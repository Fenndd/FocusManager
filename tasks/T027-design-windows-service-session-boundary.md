---
id: T027
title: Design the Windows service and user-session boundary
milestone: M2
status: done
depends_on: []
area: ["docs/architecture/decisions/**", "tasks/T016*", "tasks/T003*", "tasks/T005*", "tasks/T014*", "tasks/T017*", "tasks/T04[7-9]-*", "tasks/T05[0-2]-*", "docs/spec/**", "contracts/**"]
---

# T027 — Design the Windows service and user-session boundary

## Goal

Define a reviewable service/user-session design before moving privileged enforcement into session 0.

## Sources

[Architecture](../docs/architecture/README.md), [task lifecycle](../docs/engineering/TASK_FORMAT.md), [Windows requirements](../docs/spec/platforms/windows.md) (WIN-001, WIN-007, WIN-010), [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md).

## Scope

T121 planning update. OA settles the product choices, including the A5 stop exception and immediate application blocking. Reconcile the remaining local isolation design and verification plan before ADR acceptance.

In scope: inspect current AppEnforcer session filtering, ExplorerInterop COM, IpcPipeFactory ACLs and tray ownership; compare helper placement, identity/authentication, disconnect/reconnect, logoff and policy cleanup. Record a proposed ADR and split T016 further if the selected implementation exceeds one session. Define required contract additions with compatibility checks.
Out of scope: service implementation, choosing new protection behavior, installing a service.

## Acceptance Criteria

1. The ADR identifies service/helper responsibilities, authenticated user identity, IPC permissions and lifecycle/failure handling with alternatives and consequences.
2. T016 has exact boundaries and checks derived from the design; required contract changes are assigned before consumers.
3. ADR acceptance is recorded explicitly; proposed choices are not described as accepted.

## Checks

- Trace the three existing session-0 hazards in source and review proposed handling for an unauthorized user, reconnect, logoff and reboot.
- Inspect ADR status and T016 dependency/readiness; documentation-only checks apply.

## Open Questions

Owner product decisions `K1 Q1–Q16` and `L1–L6` were confirmed on 2026-11-18 and reconciled into proposed ADR-0009 by [T058](T058-reconcile-service-design-with-owner-decisions.md). Remaining open items before ADR-0009 can be accepted and before dependent tasks start: `Q17`, `Q18` (from T056), design gates `G-ISO-1` (same-user multi-session browser policy under `K1 Q15`) and `G-STOP-1` (independent crash-cleanup watchdog and machine-wide stop under `K1 Q4`/`Q16`), and residual `SM-003` vs `K1 Q5` confirmation (see [remaining unresolved design gates](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md#remaining-unresolved-design-gates-for-owner)).

## Result

Status: review. A proposed ADR and the resulting planning are drafted; nothing is accepted.
The independent [review](../docs/reviews/2026-11-18-uncommitted.md) assigns technical pre-acceptance
clarifications to [T056](T056-clarify-proposed-service-design-after-review.md), which records its result
in its own [Result](T056-clarify-proposed-service-design-after-review.md#result): the safe creation and opening of
the data tree (D6, checks V13) and the console/service tray boundary (D10, checks V14, V15, M15, M16). The owner's answers of 2026-11-18 ([decisions K1 and L1–L6](../docs/spec/decisions.md)) are product decisions, not acceptance of this ADR; [T058](T058-reconcile-service-design-with-owner-decisions.md) reconciled ADR-0009 (adding the K1/L reconciliation map, D7.1, D8.1, D8.2, checks V16–V17 and M17–M19, assumptions A31–A34, and design gates `G-ISO-1`/`G-STOP-1`) and the linked tasks with them while keeping ADR-0009 `Proposed`. ADR acceptance is still not recorded, and clarifying or reconciling the proposal does not authorize T047–T052 implementation.

What exists (documentation only):
- [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md), status Proposed. It records hazards H1–H13 traced in source, decisions D1–D10, alternatives, consequences, owner questions Q1–Q18 (Q17–Q18 were added by T056), assumptions A1–A30 and verification checks V1–V15 and M1–M16. If accepted it amends ADR-0007 (access limited to the current user).
- Planning for criterion 2: T016 is now the tray handoff and the acceptance gate over the new children T047 (contract additions, D9), T048 (S1), T049 (S2), T050 (S3), T051 (S4) and T052 (S5), each `planned` with area, dependencies, acceptance criteria and checks derived from the ADR. An explicit ordering and overlap table is in the ADR (Consequences). Planning notes were added to T003 (controller instantiable per OS-user partition), T005 (D9 delivered by T047, not by T005), T014 and T017 (T017 now also depends on T047). `ROADMAP.md`, `STATUS.md` and `REQUIREMENT_COVERAGE.md` are owned by the main agent and are not updated by this record.

Acceptance criteria status:
1. ADR content: drafted, not owner-reviewed. Met only as a proposal.
2. T016 boundaries and checks: planned as above; derived from a proposal that is not yet accepted. D9 contract additions are assigned to T047, ahead of its consumers T017 and T051.
3. ADR acceptance: not recorded. Not met.

Checks actually done (documentation only; nothing was built or run):
- Source traces of hazards H1–H13 and the line references of the ADR re-checked against the working tree on 2026-11-18 (H2, H4, H6, H10 and H11 fixed where they were imprecise).
- Link, task front matter, dependency graph and readiness checks for the new and changed task files, and the ADR status (Proposed), run by the second writer on 2026-11-18 with a throwaway script (all relative links and the ADR anchor resolve, front matter fields and section order are valid, the graph is acyclic, no `ready` task has an unaccepted dependency).
- Two Microsoft pages (`CreateProcessAsUser` and the .NET Windows service guide) were re-read on 2026-11-18 for the privilege, window-station DACL and Event Log statements. The other Microsoft references were not independently re-verified.

Limitations:
- Not verified: all Microsoft documentation claims other than the two above, and assumptions A1–A30, none of which has been validated on a real Windows system. The additions of T056 (D6 rules R1–R8, D10) are likewise untested.
- No code was written or run; no Windows session, reboot, access-isolation or service behavior was tested.
- The task ordering is a proposal for the main agent to integrate; for example, putting T013 before T048 is a choice, not a requirement.

Delegation: the ADR was drafted by a delegated tier-2 executor, reviewed independently, and revised in a second tier-2 round (this record). The main agent owns integration, the decision-record status and acceptance.

Supervisor disposition on 2026-12-14 under T120. Acceptance withheld. AC3 requires an explicit ADR-0009 decision after the remaining owner questions. T056 and T058 clarify the proposal only.

Accepted on 2026-12-16: the owner accepted ADR-0009 explicitly ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)), with the R1 condition assessed by [T157](T157-assess-closing-tray-and-task-manager-exit-without-a-service.md); this satisfies AC3. AC1 and AC2 were verified earlier; the open items Q17, Q18, G-STOP-1 and SM-003 were closed by OA A1, A2, A4–A6, and G-ISO-1 by R1 (option A). Text alignment: [T158](T158-align-accepted-adr-texts-with-owner-decisions.md).
