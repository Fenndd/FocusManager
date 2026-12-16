---
id: T106
title: Implement desktop statistics IPC and Tauri screens
milestone: M9
status: planned
depends_on: ["T104", "T105", "T017", "T018", "T047"]
area: ["tasks/T106-implement-desktop-statistics-ipc-and-screens.md", "contracts/ui-agent-ipc.schema.json", "contracts/generated/**", "src/Windows/FocusManager.Contracts/**", "src/Windows/FocusManager.Agent/Statistics/**", "src/Desktop/**", "tests/Windows/FocusManager.Agent.Tests/Statistics/**"]
---

# T106 — Implement desktop statistics IPC and Tauri screens

## Goal

Let the Tauri desktop UI read the local statistics through the agent and show usage charts with previous-period comparison, session history, blocked attempts and progress, working with no account and no internet.

## Sources

- [Statistics specification](../docs/spec/stats.md) (`STAT-001`–`STAT-005`) and its `T036 S3`, `S4`, `S7`, `S8` answers
- [UI-agent IPC schema](../contracts/ui-agent-ipc.schema.json), generator [contracts/generate.mjs](../contracts/generate.mjs) and [T047](T047-add-contract-versioning-and-agent-info.md) versioning rules
- [Owner decisions](../docs/spec/decisions.md) `A5` (English and Russian at launch), `E9`, `K1` Q2 and Q8 (per-user data, no cross-user panel), `L2`, `M1`
- [ADR-0007](../docs/architecture/decisions/0007-desktop-agent-and-tauri-ui.md); [T104](T104-implement-shared-local-statistics-store-and-aggregation.md) reader port; [T105](T105-collect-windows-usage-session-and-blocked-attempt-statistics.md) collection; [T017](T017-bootstrap-tauri-desktop-ui.md) and [T018](T018-migrate-screens-and-remove-winui.md) UI shell

## Scope

In scope:
1. Add read-only query messages to `contracts/ui-agent-ipc.schema.json` for day/week usage with previous-period comparison, paged session history, blocked attempts and progress (focused time, current and longest streak), plus the clear-statistics message if `S8` allows it; regenerate the C# and TypeScript types.
2. Implement the agent handlers in `FocusManager.Agent/Statistics` over the T104 reader; register them through the smallest edit in the IPC dispatch file named in the T047/T016 Results (add that file to `area` then).
3. Implement the Statistics section of the Tauri UI: usage screen (day/week chart, comparison against the previous period), session list (profile, planned and actual duration, completed or ended early), blocked-attempt list and counts, progress summary, empty states, and the platform limits answered in `S3`/`S6` (for example, website data not available).
4. English and Russian strings for every new label.

Out of scope: collection (T105), Android screens (T108), cloud merging and account views (T038), achievement awards (T124), Linux validation (J1 hold) and any telemetry.

## Acceptance Criteria

[P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary). Keep older personal history accessible beyond 90 days. A date filter changes only the view.

T123 update under P2. Include rest-day controls and best streak at first delivery. Distinguish missing coverage from zero.

1. `node contracts/generate.mjs --check` reports no drift and the new messages appear in both generated C# and TypeScript outputs.
2. An agent test seeds a temporary statistics database through the T104 recorder and shows each new IPC query returns the aggregates predicted by the T104 vectors, and returns only the calling user's data.
3. With the agent running offline and no signed-in account, the UI renders the four views from seeded data: a day and a week chart each showing the previous-period comparison, a session row showing profile, planned and actual duration and whether it was completed or ended early, a blocked-attempt count by target, and a progress summary with total focused time and streak.
4. With an empty database each view shows an empty state, not an error; with the agent unavailable the section shows the unavailable state used elsewhere in the UI (`SM-007`).
5. Every new UI string exists in English and Russian.
6. Neither the UI nor the handlers send statistics to any network endpoint or telemetry call.

## Checks

- `node contracts/generate.mjs --check` (criterion 1).
- `dotnet test FocusManager.Windows.slnf` on Windows (criterion 2).
- `dotnet test FocusManager.Shared.slnf` if shared types change.
- Desktop UI build/test commands are not available yet: `src/Desktop` does not exist until T017. Record the exact commands from T017/T018 when they land; until then criteria 3–5 are manual or `not verified`.
- Manual Windows check with the agent and Tauri UI, network disabled, using data produced by T105 or a seeded database: confirm criteria 3–5 and that Russian labels render.
- Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): Linux WebKitGTK rendering check of the statistics screens.

## Open Questions

1. [G1–G9](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) settle collection outside sessions, outcomes, overlap, attempts and streaks. Apply the settled STAT measurement and retention rules under P5. T126 owns website coverage.
2. Chart types and default ranges are an implementation choice within the acceptance criteria unless the owner specifies them.
3. The Windows user-session UI cannot be verified against a service-hosted agent until T052 exists; record the host used for the manual check.

## Result

Not started. Created by T036. No implementation or checks have been completed.
