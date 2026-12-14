---
id: T036
title: Plan local statistics and progress views
milestone: M9
status: done
depends_on: ["T021"]
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T036 — Plan local statistics and progress views

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[stats.md](../docs/spec/stats.md), [product.md](../docs/spec/product.md). Requirement coverage: STAT-001–STAT-005, GEN-005.

## Scope

In scope: Create separate tasks for platform activity collection, local session/block-event records, aggregation and desktop/Android charts/history/progress UI. Resolve undefined measurement/retention and achievement/exam-mode behavior with the owner. Preserve offline storage, keep technical telemetry separate, and leave cloud merging to T038. Daily streaks are specified; do not invent achievement rules.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

Planning change (T026, owner milestone request on 2026-11-17): moved from M5 to M9 to give this feature area a separate acceptance milestone. Task ID and requirement meaning are unchanged.

## Acceptance Criteria

1. Every capability in scope is assigned to a one-session implementation or research/decision task, with sources, dependencies, precise areas and observable acceptance checks.
2. Open owner questions stay in the owning specification and gate affected implementation tasks; new tasks follow TASK_FORMAT.md.
3. Roadmap and coverage links include all resulting tasks; completing this planning task does not complete the feature or milestone.

## Checks

- Compare task coverage with each linked specification and prerequisite output.
- Validate task metadata, dependency cycles, readiness and area conflicts.
- Review proposed execution checks against actual project tooling; commands not yet created must be marked unavailable.

## Open Questions

Owner answers are required for ten questions recorded next to the requirements in [stats.md](../docs/spec/stats.md): `S1` collection scope, `S2` what counts as time in an application, `S3` website-time observation and granularity, `S4` day/week boundaries and clock handling, `S5` session outcomes, `S6` what counts as an attempt (and Windows website-attempt observability), `S7` focused time and streaks, `S8` retention/clearing/disable, `S9` synced statistics content (T037/T038, not gating), `S10` achievements and exam mode (no task created).

## Result

Planning completed by a tier 2 executor (Sonnet 5.5, high effort); moved to `review` upon orchestrator integration of the roadmap and coverage rows below. No production code was written and no product decision was made.

Created tasks (all `planned`, gated by the open questions above):

| Task | Result | Depends on |
| --- | --- | --- |
| [T104](T104-implement-shared-local-statistics-store-and-aggregation.md) | Shared C# model, SQLite store, aggregation rules and `statistics-aggregation.json` vectors | T021, T022, T029 |
| [T105](T105-collect-windows-usage-session-and-blocked-attempt-statistics.md) | Windows application usage, session history and blocked app/folder attempts | T104, T003, T048, T049, T050 |
| [T106](T106-implement-desktop-statistics-ipc-and-screens.md) | IPC query contract, agent handlers and Tauri statistics screens | T104, T105, T017, T018, T047 |
| [T107](T107-implement-android-local-statistics-store-and-collection.md) | Android Room store, Kotlin aggregation against the vectors, usage collection, recorder API | T104, T009, T031 |
| [T108](T108-implement-android-statistics-screens.md) | Android Compose statistics and progress screens | T107, T009 |

Coverage: STAT-001 (applications) T104/T105/T106/T107/T108; STAT-002 same set; STAT-003 same set (Windows applications and folders only); STAT-004 same set; STAT-005 local storage T104/T105/T107, cloud merging remains T037/T038 (M10). Local-first and no telemetry are acceptance criteria of every task; Linux is not planned (J1 hold; Linux desktop reuse comes from the shared C# store without Linux validation).

Known coverage gaps, not hidden by these tasks:
- Website usage time (STAT-001) and Windows blocked-website attempts (STAT-003) have no collection task: the Windows agent does not observe page addresses, Android depends on T044 research, and the decision is `S3`/`S6`. Resolving it needs at least one additional task ID beyond the reserved T104–T108.
- Achievements and exam mode (`S10`) have no task by design.
- The T031 (Android enforcement), T032 (profile runtime) and T033 (timer) child tasks do not exist yet. Their IDs must be added to the `depends_on` of T104, T105 and T107, and their acceptance criteria must require calling the T104/T107 recorder for sessions and blocked attempts.
- Windows `UsageEntry.target` is limited to 255 characters by the T021 schema (noted in T105 Open Questions).

Checks (run on the final files):
- Front matter, section order and headings of T104–T108: verified by script (`node` one-off script, not a project command); all `depends_on` IDs exist; no dependency cycle in the whole task graph; each task's own file is in its `area`.
- Links in stats.md and T104–T108 resolve, including anchors: verified by script.
- Area conflicts: T104–T108 do not overlap one another except through dependency ancestry (T105→T104, T106→T104/T105, T108→T107). Their narrow paths still match broader areas of other planned tasks (T014, T066–T070, T086, T051/T052, T073–T077, T003/T048/T050/T109), so schedule them sequentially against those tasks; the orchestrator should recheck after T033/T034/T088–T103 are published.
- Commands named in the tasks exist: `dotnet test FocusManager.Shared.slnf`, `dotnet test FocusManager.Windows.slnf`, `node contracts/generate.mjs --check`, `node contracts/validate-profile-model.mjs`, `.\gradlew.bat build testDebugUnitTest --no-daemon` in `src/Android`. Desktop UI test/build commands and Android instrumented-test commands do not exist and are marked unavailable in the tasks. None of these commands were run (planning only).
- Integrated in `ROADMAP.md`, `REQUIREMENT_COVERAGE.md`, and `STATUS.md` and moved to `review` on 2026-12-12; implementation and runtime checks remain not started.

Accepted by the supervisor on 2026-12-14 under the owner delegation in T120. The recorded results and checks support this task within its stated scope. No separate owner choice is required for this deliverable. This does not approve proposed ADRs, downstream features or deferred checks.
