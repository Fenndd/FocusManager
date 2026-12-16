---
id: T138
title: Start Windows automatic blocking on launch with the startup selection
milestone: M5
status: planned
depends_on: ["T130", "T135", "T153"]
area: ["src/Windows/FocusManager.Agent/Services/AgentHostedService.cs", "src/Windows/FocusManager.Agent/Startup/**", "tests/Windows/FocusManager.Agent.Tests/Startup/**", "tasks/T138-start-windows-automatic-blocking-on-launch.md"]
---

# T138 — Start Windows automatic blocking on launch with the startup selection

## Goal

When the user has enabled automatic blocking, start new sessions for the resolved PRF-007 profile selection at the launch event defined by T032 Q3, without affecting recovery of active sessions.

## Sources

- [PRF-007](../docs/spec/profiles.md#prf-007-profile-selection-for-automatic-blocking), [SM-002](../docs/spec/study-mode.md#sm-002-persisting-state), [SM-003](../docs/spec/study-mode.md#sm-003-immediate-application-blocking)
- Owner decisions [K1 Q5/Q7](../docs/spec/decisions.md#k1-windows-service-and-session-behavior), [L1](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection), [OA A6](../docs/spec/decisions.md#oa-windows)
- [T130](T130-implement-shared-session-set-and-startup-selection.md) resolver, [T135](T135-serve-profile-and-session-ipc-in-windows-agent.md)

## Scope

Created by [T032](T032-plan-profile-runtime-and-editors.md).

In scope:
1. On the launch event answered in T032 Q3, start `autoStart` sessions for the T130 resolution when the toggle is on; do nothing when it is off.
2. Active sessions recovered under SM-002 are never ended, replaced or duplicated by this start; already active profiles are skipped.
3. Each launch event starts at most one set of sessions; agent restarts within the same event do not duplicate sessions.

Out of scope: the setting UI (T137), trigger-started sessions (T091), service host (T052), Linux (J1).

## Acceptance Criteria

1. Tests: toggle off starts nothing; `lastUsed` and `explicit` selections start the expected profiles; deleted profiles are skipped; a recovered active session is unchanged.
2. A repeated agent start within the same launch event does not create duplicate sessions.
3. A manual run in a disposable Windows VM records the observed launch event behavior, or reports it as not verified.

## Checks

- `dotnet test FocusManager.Windows.slnf` on Windows.
- Manual check in a disposable Windows VM.

## Open Questions

T032 Q3: which Windows event counts as "launching FocusManager" for PRF-007 (service start at boot, user sign-in, or opening the desktop UI). This task stays `planned` until the owner answers in the specification.

## Result

Not started.
