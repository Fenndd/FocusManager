---
id: T034
title: Plan protection levels and bypass handling
milestone: M7
status: done
depends_on: ["T021"]
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T034 — Plan protection levels and bypass handling

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[protection.md](../docs/spec/protection.md), [platforms/windows.md](../docs/spec/platforms/windows.md), [platforms/linux.md](../docs/spec/platforms/linux.md), [platforms/android.md](../docs/spec/platforms/android.md). Requirement coverage: PROT-001–PROT-010, PROT-012, WIN-007, WIN-010.

## Scope

In scope: Create separate tasks for normal/friction/code exit checks, active-session weakening rules, strict mode and preconfigured emergency exit, platform uninstall/settings feasibility and capability warnings. Separate shared policy from each OS integration/UI. Apply the L1-confirmed friction pause/phrase task types and emergency-exit defaults
(once per day after a five-minute wait, enabled by default and disableable). Apply the owner-confirmed
PROT-002 visible FocusManager waiting-screen condition, including pause/resume checks. Resolve
PROT-005 daily-reset/allowance scope, code handling and missing timer/reboot
semantics before their affected implementation. Account-switch prevention remains a separate optional
setting; emergency exit removes it with the session’s other restrictions. Linux-only work remains on hold. Keep partner features deferred.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M5 to M7 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

Owner update (T057, 2026-11-18): [K1](../docs/spec/decisions.md#k1-windows-service-and-session-behavior)
requires session-local restrictions, protected controlled-stop authorization and cleanup even after service
failure. Machine-wide HKLM behavior that affects other sessions is no longer approved. [K2](../docs/spec/decisions.md#k2-android-protection-and-validation)
accepts only a compliant, truthfully limited Android strict model. Include PROT-012 and
[T059](T059-research-optional-windows-account-switch-restriction.md) in the option/feasibility coverage;
it must not be mistaken for implemented account-switch prevention. T058 owns the prerequisite Windows service
protocol reconciliation; do not overlap its service/ADR edits.

## Acceptance Criteria

1. Every capability in scope is assigned to a one-session implementation or research/decision task, with sources, dependencies, precise areas and observable acceptance checks.
2. Open owner questions stay in the owning specification and gate affected implementation tasks; new tasks follow TASK_FORMAT.md.
3. Roadmap and coverage links include all resulting tasks; completing this planning task does not complete the feature or milestone.

## Checks

- Compare task coverage with each linked specification and prerequisite output.
- Validate task metadata, dependency cycles, readiness and area conflicts.
- Review proposed execution checks against actual project tooling; commands not yet created must be marked unavailable.

## Open Questions

Nine owner questions were recorded next to their requirements in [protection.md](../docs/spec/protection.md) and gate the tasks named below; none is decided here.

| Question | Topic (requirement) | Gates |
| --- | --- | --- |
| P1 | Which active-session edits are protected, whether strengthening is free, and whether synchronized edits apply to a running session (PROT-006) | T096, T098, T100 |
| P2 | Code constraints, forgotten-code recovery, attempt throttling, whether the code verifier is synchronized (PROT-003) | T096, T100 |
| P3 | Pause default/range, pause plus phrase, phrase comparison and paste (PROT-002) | T096, T101 |
| P4 | What counts as a visible waiting screen; whether an incomplete wait survives restarts (PROT-002, PROT-005) | T096, T097, T098, T101, T103 |
| P5 | Strict session without a scheduled end (PROT-004; related TRG-Q7/TRG-Q12) | T100, T101, T103 |
| P6 | Emergency-exit consumption timing, ranges, protected edits (PROT-005; supplements the existing daily-reset question) | T097, T098, T100 |
| P7 | Powered-off, reboot and suspend time for the emergency wait and period (PROT-010; the base question is TRG-Q1 owned by T033) | T097 (through T088) |
| P8 | Circumvention paths to cover, acceptable partial protection, warning moments and acknowledgement (PROT-007/008/009) | T099 outcome, T100, T101, T103 |
| P9 | Missing or tampered local records, such as deleted app data, and the allowance (PROT-005, PROT-009) | T098, T100, T103 |

## Result

Planning completed on 2026-12-12 by a delegated tier-2 worker (Sonnet 5.5, high effort). The task is in `review` and is not accepted; the orchestrator owns the roadmap, coverage and status updates. No production code, ADR acceptance or product decision was made.

Created eight `planned` M7 tasks (IDs T096-T103, the full reserved range):

| Capability | Task |
| --- | --- |
| Protection levels, weakening rules, strict restrictions as decisions, friction pause and phrase, code verification (PROT-001-004, PROT-006); shared vectors | [T096](T096-implement-shared-protection-levels-and-exit-challenges.md) |
| Strict emergency exit: defaults once per day and five minutes, allowance, visible-wait, grant for the requesting session only (PROT-005) | [T097](T097-implement-shared-emergency-exit-allowance.md) |
| Local SQLite state for the allowance ledger, started-with protection and resumable wait (SM-002) | [T098](T098-implement-shared-sqlite-protection-state-store.md) |
| Windows uninstall, process-termination and service-stop feasibility and the capability list for warnings (PROT-007, PROT-008, PROT-009; research) | [T099](T099-research-windows-strict-circumvention-paths.md) |
| Windows agent and IPC integration, caller isolation, controlled-stop gating, capability report | [T100](T100-integrate-protection-runtime-into-windows-agent.md) |
| Desktop protection settings, exit and emergency screens, truthful warnings | [T101](T101-implement-desktop-protection-settings-and-exit-screens.md) |
| Android Kotlin domain port verified by the shared vectors | [T102](T102-implement-android-protection-domain-logic.md) |
| Android storage, screens, signals and truthful K2 limit warnings | [T103](T103-implement-android-protection-flows-and-truthful-warnings.md) |

Coverage decisions and boundaries:

- PROT-010 resistant timers: the shared protected clock and timer engine already belong to T033's child [T088](T088-implement-shared-protected-clock-and-session-timers.md), with Windows and Android clock adapters in T091 and T093. T034 children depend on them and do not define a second clock; the emergency-exit period and wait use that clock.
- PROT-007/008 on Android: feasibility stays with [T030](T030-research-android-advanced-capabilities.md); T103 depends on its evidence and reports only verified capabilities (K2). PROT-012 stays with [T059](T059-research-optional-windows-account-switch-restriction.md); the shared emergency grant carries a flag so a future restriction is released with the session.
- Implementation of Windows uninstall, process or service-stop protection is not planned yet because it depends on T099 evidence and the P8 answer; those children need new IDs after T099 is accepted. The Windows service foundation (T047-T052, T016, T018) appears only as prerequisites.
- Linux protection tasks were not created (J1 hold); PROT-011 partner features remain deferred; iOS is deferred.
- Known size risk: T100 combines contract, agent gating and signals; its Open Questions require reporting a split instead of expanding scope.
- Contract observation for the orchestrator: `ActiveLocalSession` in the T021 schema carries no started-with protection or timer anchor; T034 children keep that data device-local in their own stores rather than changing the schema.

Checks: task front matter, section order, `depends_on` existence, dependency cycles and relative links (including heading anchors) in T096-T103 and the protection.md additions were validated with a local script and passed (verified). Area comparison against all non-final tasks found these true overlaps needing sequential execution or orchestrator ordering: `test-vectors/README.md` (T089, T090, T104; T088 is ordered by dependency), `contracts/ui-agent-ipc.schema.json`, `contracts/generated/**` and `src/Windows/FocusManager.Contracts/**` (T073, T092, T106), `AgentHostedService.cs` (T016), `src/Shared/FocusManager.Persistence.Sqlite/**` (T050, T067), `FocusManagerDatabase.kt` and `app/build.gradle.kts` (T107), and `docs/spec/protection.md` plus `docs/architecture/decisions/**` between T099 and T059 (the other broad globs only contain these narrower paths). `src/Desktop/**/protection/**` must be refined to the real tree once T017 exists. No test or build command was run because no production code changed; the UI test and Android instrumented commands do not exist yet and the tasks say so.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
