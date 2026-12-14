---
id: T091
title: Implement the Windows trigger runtime and platform adapters
milestone: M6
status: planned
depends_on: ["T088", "T089", "T090", "T003", "T048", "T050", "T052"]
area: ["src/Windows/FocusManager.Platform.Windows/Triggers/**", "src/Windows/FocusManager.Agent/Triggers/**", "src/Windows/FocusManager.Agent/Program.cs", "tests/Windows/FocusManager.Platform.Windows.Tests/Triggers/**", "tests/Windows/FocusManager.Agent.Tests/Triggers/**", "docs/spec/platforms/windows.md", "tasks/T091-*"]
---

# T091 — Implement the Windows trigger runtime and platform adapters

## Goal

Host the shared trigger engines in the Windows agent for each user partition and supply the Windows adapters: protected clock, foreground-usage meter, launch counter and Wi-Fi network reader, so timed sessions, schedules, daily limits and Wi-Fi triggers start and end sessions locally and offline.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-001`–`TRG-006`; Windows supports Wi-Fi only for `TRG-005`; questions `TRG-Q1`, `TRG-Q5`, `TRG-Q9`, `TRG-Q10`, `TRG-Q12`), [protection.md](../docs/spec/protection.md) (`PROT-010`), [study-mode.md](../docs/spec/study-mode.md) (`SM-002`, `SM-003`)
- [windows.md](../docs/spec/platforms/windows.md) (`WIN-003`, `WIN-004`, `WIN-007`, `WIN-010`; session and per-user isolation), owner decisions [K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior) (Q2, Q5, Q7, Q15) and [L2](../docs/spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost)
- Proposed [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (service, partitions, D8.1 recovery versus initial start; the ADR is Proposed and not accepted)
- [T088](T088-implement-shared-protected-clock-and-session-timers.md), [T089](T089-implement-shared-schedule-network-and-trigger-combination.md), [T090](T090-implement-shared-time-budget-and-launch-limit-engines.md), [T003](T003-extract-study-mode-orchestration-to-shared.md), [T048](T048-make-windows-enforcement-session-aware.md), [T050](T050-move-windows-storage-to-service-owned-partitions.md), [T052](T052-host-windows-agent-as-service.md)

## Scope

In scope:
1. Windows implementation of the protected-clock port. Establish by measurement which monotonic source continues or stops across sleep and hibernation and which source identifies a boot, then record the result in the task; implement the policy answered in `TRG-Q1`.
2. A trigger runtime hosted per user partition and OS session that binds the shared engines to the existing session controller through the session-activator and timer-expiry ports; startup and recovery follow `SM-002`/`K1 Q5` (no new blanket exemption snapshot), and a late scheduled start follows the answered `TRG-Q5`. Registered through new files plus the minimal edit of `Program.cs`.
3. Adapters: foreground-application usage meter (scoped to the associated OS session, K1 Q15), launch counter fed by the existing process-start monitoring with the `TRG-Q10` definition, Wi-Fi SSID reader (determine which Windows API is usable from the service/session contexts and whether location permission or settings affect SSID availability on the supported Windows builds; report `unavailable` when it cannot be read), and time-change/power-event notifications that trigger re-evaluation.
4. Website and group time limits on Windows follow `TRG-Q9`; unsupported kinds report an unsupported capability instead of being ignored.
5. Windows tests for the adapters (fake OS inputs) and agent-level tests with a fake clock; update `windows.md` platform statements only for verified behavior.

Out of scope: IPC messages and UI (T092), shared engine changes (reopen T088–T090 instead), strict-protection decisions (T034 children), Linux adapters (deferred under J1; no Linux task is created), service installation/packaging (T052, T079), any claim of service-mode behavior before T052 is accepted. `triggers.md` platform status lines are updated by the orchestrator at integration.

## Acceptance Criteria

1. Windows tests with a fake clock show a timed session and a started scheduled session keep their remaining duration when the system clock is moved, and recover after simulated agent restart and reboot per the answered `TRG-Q1`/`TRG-Q5`.
2. The usage meter and launch counter feed the T090 engines in tests and in a manual run: a time limit and a launch limit set on a test application are exhausted at the expected point, the effect follows `TRG-Q8`, and counters survive restarting the agent.
3. A Wi-Fi trigger starts and ends a session when the machine joins and leaves the configured network; when the SSID cannot be read the trigger reports `unavailable`, not inside or outside.
4. Triggers of one OS user and session never start or end another user's or session's session (K1 Q2/Q15), checked by a test with two partitions.
5. The measurement of monotonic and boot-identifier sources across sleep, hibernation and reboot, and the SSID-availability finding, are recorded in the task Result with Windows build numbers.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows (adapter and agent tests; `dotnet test FocusManager.Shared.slnf` for the shared suites).
- Manual on a Windows machine: change the system clock during a timed session, sleep/resume, hibernate, restart the agent and the machine, join/leave a Wi-Fi network, exhaust a time and a launch limit; record Windows version and results. A service-mode run is `not verified` until T052 is accepted.
- No Linux check is possible or authorized (J1 hold).

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Resolve remaining device-local schedule edge cases in TRG-002 before implementing those cases. Size guard: if the clock/SSID measurements show the adapters cannot fit one session with the host wiring, report the split to the orchestrator for new task IDs rather than expanding scope.

T047–T052/T016/T018 remain prerequisites outside scope.

## Result

Not started. Created by T033 as a planned child; no implementation or checks have been completed.
