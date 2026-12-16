---
id: T032
title: Plan profile runtime and platform editors
milestone: M5
status: done
depends_on: ["T021", "T029"]
area: ["tasks/**", "ROADMAP.md", "docs/spec/**", "docs/architecture/**"]
---

# T032 — Plan profile runtime and platform editors

## Goal

Produce a bounded, source-linked implementation backlog and identify the decisions needed before coding this feature area.

## Sources

[profiles.md](../docs/spec/profiles.md), [apps.md](../docs/spec/apps.md), [sites.md](../docs/spec/sites.md), [folders.md](../docs/spec/folders.md), [study-mode.md](../docs/spec/study-mode.md). Requirement coverage: PRF-001–PRF-007, APP-001–APP-007, SITE-001–SITE-006, FLD-001–FLD-007, SM-001–SM-007.

## Scope

On 2026-12-14 the owner authorized a P5 exception for T032 and subsequent implementation of its prepared children under existing decisions. Verified review dependencies including T029 and T128 may be used before owner acceptance. No other planning or new product decisions were authorized.

Plan first profile creation from an empty state under [N3](../docs/spec/decisions.md#n3-start-profiles-from-scratch). Exclude import of pre-profile test rules.

In scope: Create separate tasks for shared multi-profile/mode evaluation; desktop profile CRUD/editor and agent contract integration; Android profile CRUD/Room integration; platform enforcement integration, system/essential exceptions, installed-app discovery on desktop, all folder behaviors (block action, virtual folders and multiple tabs) and parity checks. Separate UI work from runtime work. Preserve empty-list behavior. Require immediate blocking at activation and recovery, read-only active profiles at every level and completion of [T128](T128-align-active-profile-edit-vectors.md) before runtime consumers adopt the shared transitions. Link affected implementation children to T128.
Apply the L1 owner answers: user-created profiles without seeded profiles; combined active-profile
restrictions under PRF-005; last-used automatic-blocking profile selection with an explicit-selection
option under PRF-007. Keep the new-session automatic-blocking setting default-off and separate
from recovery of already-active sessions. Use the confirmed APP-007 defaults and retain unresolved
OS-specific details as questions rather than inventing them. Linux-only work remains on the owner hold.
Out of scope: production implementation, external resource changes, or deciding unspecified product behavior.

## Acceptance Criteria

Default-exception integration (T061): [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications)
defines the selected Android/Windows functions and the Default Exceptions view. Create bounded discovery,
editable-list UI and runtime tasks; every ordinary default must be removable and every technical/platform
default must be visible with its classification. Resolve installed identities rather than hardcoded OEM
names or whole-directory bypasses. Windows currently ignores Windows/WindowsApps broadly, so include a
test that removing Clock/Calculator/Explorer's ordinary permission has the intended effect without harming
critical OS functionality or bypassing folder rules. The owner confirmed a separately displayed Protected
System Components group; keep those technical components protected and ordinary entries removable.
Do not invent locked ordinary entries or perform Linux work.

1. Every capability in scope is assigned to a one-session implementation or research/decision task, with sources, dependencies, precise areas and observable acceptance checks.
2. Open owner questions stay in the owning specification and gate affected implementation tasks; new tasks follow TASK_FORMAT.md.
3. Roadmap and coverage links include all resulting tasks; completing this planning task does not complete the feature or milestone.

## Checks

- Compare task coverage with each linked specification and prerequisite output.
- Validate task metadata, dependency cycles, readiness and area conflicts.
- Review proposed execution checks against actual project tooling; commands not yet created must be marked unavailable.

## Open Questions

The questions below were found during planning and returned to the supervisor for recording in the
owning specification with `> ❓ Question:`. They gate only the named parts of child tasks. No answer is assumed.

- **Q1 (folders.md, FLD-004/FLD-005 in blocklist mode).** May a blocklist folder entry target the system
  drive root, with or without subfolders? In blocklist mode there is no allowed list, so what is the last
  FLD-005 fallback ("redirect to the first allowed folder")? Gates: root-targeting blocklist vectors in T129
  and the blocklist fallback in T132.
- **Q2 (apps.md, APP-002/APP-006 on Windows).** A packaged (Microsoft Store/MSIX) application's executable
  path contains a versioned package folder that changes on update. How should a user-picked packaged
  application be identified so that the entry survives updates? Gates: adding packaged applications in T137.
- **Q3 (profiles.md, PRF-007).** Which event counts as "launching FocusManager" for the automatic-blocking
  toggle: on Windows the service start at boot, user sign-in or opening the desktop UI; on Android opening
  the app, process start or device boot? Gates: T138 and T144.
- **Q4 (apps.md, APP-007 on Windows).** Explorer is also the desktop shell and is never terminated. What
  should removing Explorer's ordinary default do to File Explorer windows? Gates: the Explorer part of the
  Default Exceptions removal test in T133.

## Result

Done (accepted 2026-12-16). The backlog was written on 2026-12-14 (Orca `/syndicate` L2), integrated into the roadmap,
status and specification questions, and independently reviewed on 2026-12-15. Child statuses below are as planned;
ROADMAP.md holds their current status.

### Child tasks

| Task | Result | Status | Depends on |
| --- | --- | --- | --- |
| [T129](T129-implement-shared-profile-composition-and-edit-guard.md) | Shared C# evaluator for active profiles in both modes, active-profile edit guard, `profile-composition.json` loader, new `profile-modes.json` | ready | T021, T028, T029, T128 |
| [T130](T130-implement-shared-session-set-and-startup-selection.md) | Shared local session set, device-local Default Exceptions overrides, PRF-007 resolver | planned | T029, T129 |
| [T131](T131-implement-windows-app-discovery-and-exception-resolver.md) | Windows installed-app discovery, Default Exceptions and Protected System Components resolution | ready | — |
| [T132](T132-adopt-multi-profile-runtime-in-windows-agent.md) | Shared controller and Windows enforcers on composed profiles, browser policy compilation, SITE-006, folder behaviors | planned | T003, T013, T048, T129, T130 |
| [T133](T133-enforce-windows-default-exceptions-without-broad-exemptions.md) | Remove broad Windows directory exemptions; test Default Exceptions removal | planned | T131, T132 |
| [T134](T134-define-profile-and-session-ipc-contract.md) | IPC contract for profiles, sessions, Default Exceptions, discovery, startup selection | planned | T021, T047 |
| [T135](T135-serve-profile-and-session-ipc-in-windows-agent.md) | Agent handlers with validation and active-profile rejection | planned | T051, T130, T131, T132, T134 |
| [T136](T136-implement-desktop-profile-list-and-editors.md) | Tauri profile list, editor, SM-006 warnings, manual sessions | planned | T017, T018, T134 |
| [T137](T137-implement-desktop-default-exceptions-and-app-picker.md) | Tauri Default Exceptions view, installed-app picker, startup selection | planned | T134, T136 |
| [T138](T138-start-windows-automatic-blocking-on-launch.md) | Windows automatic blocking on launch (Q3) | planned | T130, T135 |
| [T139](T139-implement-android-profile-composition-and-edit-guard.md) | Kotlin evaluator and edit guard on the shared vectors | planned | T009, T112, T128, T129 |
| [T140](T140-implement-android-profile-storage-and-session-set.md) | Room profiles, per-profile lists, session set, startup selection | planned | T110, T111, T112, T139 |
| [T141](T141-implement-android-profile-screens.md) | Compose profile screens and startup selection | planned | T140 |
| [T142](T142-adopt-profile-composition-in-android-app-enforcement.md) | Android application enforcement and recovery on composed profiles | planned | T111, T140 |
| [T143](T143-adopt-profile-composition-in-android-website-filtering.md) | Android website filtering and SITE-006 on composed profiles | planned | T114, T142 |
| [T144](T144-start-android-automatic-blocking-on-launch.md) | Android automatic blocking on launch (Q3) | planned | T140 |
| [T145](T145-verify-windows-and-android-profile-parity.md) | Windows and Android end-to-end parity report | planned | T133, T135–T137, T141–T143 |

T129 and T131 are `ready` and independent of the blocked service and UI chains. T129 links to T128 directly;
the Kotlin consumer T139 also does, and all runtime consumers reach T128 through T129 or T139.

### Requirement coverage

| Requirements | Owners |
| --- | --- |
| PRF-001 | T130 (empty start under N3), T135, T136, T140, T141 |
| PRF-002, APP-001 | T129, T132, T139, T142; websites T143 |
| PRF-003 | Lists: T136, T141. Keywords, sections, notifications, triggers and protection: existing M6–M8 tasks (T066, T069, T070, T092, T095, T101, T103) |
| PRF-004, APP-004, SITE-004 | T129, T139 (vectors); T136, T141 (SM-006 warnings) |
| PRF-005, SM-004 | T129, T130, T132, T139, T140, T142, T143 |
| PRF-006 | Not in T032 scope: T037/T038 (M10) |
| PRF-007 | T130 (resolver), T137, T141 (settings), T138, T144 (Q3) |
| APP-003 | Removed by I1; no child |
| APP-002, SITE-002, SITE-003 | Existing Core matching and normalization reused by T129, T135; Kotlin T112, T139, T140 |
| APP-005, APP-007 | Windows T131, T133, T135, T137 (Explorer effect Q4); Android T110, T142 |
| APP-006 | Windows T131, T135, T137 (packaged apps Q2); Android T110, T140 |
| SITE-001, SITE-005, SITE-006 | T132, T143 |
| FLD-001–FLD-007 | T129 (matching), T132 (enforcement, FLD-005–FLD-007 under composition; blocklist edge cases Q1), T135, T136 (FLD-002–FLD-004 editing), T145 |
| SM-001 | T130, T135, T136, T141 |
| SM-002, SM-003 | T130, T140 (state); sweeps stay with T048 and T111; T142 |
| SM-005 | T129, T132, T135, T136, T139, T140, T141 |
| SM-006 | T136, T141 |
| SM-007 | Existing T017/T047; T136 shows agent errors |
| Parity | T145; Linux has no child under J1 |

### Notes for the supervisor

- Default Exceptions overrides are device-local and not synchronized, matching the accepted T021 model,
  which has no field for them. Synchronization scope stays with T037/T038.
- T132 makes the legacy `SetStudyMode`, `GetWhitelist` and `SaveWhitelist` commands and the tray study-mode toggle inert.
  After review (2026-12-15) it is integrated into `main` only in one batch with T134, T135 and the profile-capable
  desktop UI (T136 with T017/T018), so `main` never loses working desktop controls. T132 depends on T048, whose
  active-rule recovery sweep replaces the superseded snapshot exemption (OA A6).
- Existing tasks that depend on T032 for consumers may need their dependencies retargeted: T092 to T136,
  T095 to T141, and T083/T084 to the relevant children. T114 should mention that T143 adopts composition.
- Area overlaps require sequencing: T129 edits `test-vectors/README.md` (also T088); T130 appends to
  `SqliteProfileStoreMigrations.cs` (also T088, T090, T098, T104); T132 edits `Session/**` and the agent
  (also T048, T016); T131 adds a subfolder under the `Platform.Windows/**` areas of T013 and T048; T140–T142
  share Android database, manifest and string files with T110–T115.

### Checks

- **AC1 verified for planning.** A script compared the requirement IDs in the coverage table above with
  PRF-001–PRF-007, APP-001–APP-007, SITE-001–SITE-006, FLD-001–FLD-007 and SM-001–SM-007: none is missing.
  Every child has sources, dependencies, an explicit `area` including its task file and observable criteria.
- **AC2 verified.** Q1–Q4 are recorded above, in the gated children and, since 2026-12-15, as `> ❓ Question:`
  entries in `docs/spec/folders.md` (Q1), `docs/spec/apps.md` (Q2, Q4) and `docs/spec/profiles.md` (Q3).
- **AC3 verified.** `docs/engineering/REQUIREMENT_COVERAGE.md` links T129–T145, and ROADMAP.md M5 lists T129–T145
  (integrated 2026-12-15).
- Metadata and dependency check (local script): IDs match file names, headings match titles, sections follow
  TASK_FORMAT order, all dependencies exist, there is no cycle across `tasks/`, and the `ready` tasks T129 and
  T131 have only `done` or `review` dependencies without `accept_before_dependents`. Relative links and
  anchors in T032, T129–T145 and the coverage map resolve.
- Area check: T129 and T131 overlap no `ready` or `in_progress` task except T032's planning area and
  `test-vectors/README.md`, which T088 currently edits; T129 integrates that file after T088.
- Commands: `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check` and
  `git diff --check` on the owned files passed. Commands named in children exist, except the desktop UI
  build and test commands, which T017 will create and which the children mark as unavailable.
  .NET tests are not required for this documentation-only task.

No implementation was performed. Execution: Orca `/syndicate` L2, Claude Opus 5.5 requested; runtime
settings were not verified.

### Independent review (2026-12-15)

Reviewer: Orca antigravity chat, Gemini 4 Neon medium requested (observed Neon), without the author's reasoning.
Round 1 found five issues, all confirmed by the orchestrator and corrected: T132 kept the superseded initial
snapshot exemption (OA A6), so T132 now depends on T048's active-rule recovery sweep and has an immediate
blocking criterion; T132 would have disabled the working WinUI and tray controls, so it is developed on its own
branch and integrated only in one batch with T134, T135 and the profile-capable desktop UI (recorded in T135);
`TrayHost.cs` is in T132's area; the coverage map now lists T132, T142 and T143; Q1–Q4 are recorded in the
specifications and the M5 rows are in ROADMAP.md. Round 2 found an acceptance criterion in T132 that required
results of its dependent T135 and a stale dependency cell in the table above; both were corrected. Checks by the
reviewer: card schema and section order, dependency existence and no cycle across all task files, ready status of
T129 and T131, roadmap/card consistency, relative links, `git diff --check`.

Accepted by the supervisor on 2026-12-16 under the owner's delegation of the same date, recorded in [T148](T148-record-second-delegated-acceptance.md): accept review tasks that need no owner decision or participation. All acceptance criteria are verified with recorded evidence, the independent review left no open finding, and no owner question or owner gate remains in this task's own scope. On main a8a8efe the supervisor re-ran `dotnet test FocusManager.Windows.slnf` (1765 passed, 0 failed), `node contracts/generate.mjs --check` and `node contracts/validate-profile-model.mjs` (both passed). This does not approve proposed ADRs, downstream features or deferred checks. Planning questions Q1–Q4 stay open in the owning specifications and gate only the named child tasks.
