---
id: T105
title: Collect Windows application usage, session and blocked-attempt statistics
milestone: M9
status: planned
depends_on: ["T104", "T003", "T048", "T049", "T050", "T152"]
area: ["tasks/T105-collect-windows-usage-session-and-blocked-attempt-statistics.md", "src/Windows/FocusManager.Platform.Windows/Statistics/**", "src/Windows/FocusManager.Agent/Statistics/**", "src/Shared/FocusManager.Core/Session/**", "tests/Windows/FocusManager.Platform.Windows.Tests/Statistics/**", "tests/Windows/FocusManager.Agent.Tests/Statistics/**", "tests/Shared/FocusManager.Core.Tests/Session/**"]
---

# T105 — Collect Windows application usage, session and blocked-attempt statistics

## Goal

Make the Windows agent record, into the per-user local statistics store from T104, the time spent in applications, the history of sessions and the blocked application/folder attempts, with no network use.

## Sources

- [Statistics specification](../docs/spec/stats.md) (`STAT-001`–`STAT-004`, Windows platform lines) and its `T036 S1`–`S3`, `S5`, `S6` answers
- [Windows platform specification](../docs/spec/platforms/windows.md) (`WIN-006` local storage) and [sessions](../docs/spec/study-mode.md) (`SM-001`–`SM-004`)
- [Owner decisions](../docs/spec/decisions.md) `K1` Q2 (each Windows user has own data), Q8, `L2` (independent local sessions), `I1` (full-path application identity)
- [ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (proposed; session-0 isolation and the session helper); [T104](T104-implement-shared-local-statistics-store-and-aggregation.md) ports and vectors; [T003](T003-extract-study-mode-orchestration-to-shared.md), [T048](T048-make-windows-enforcement-session-aware.md), [T049](T049-add-windows-session-helper.md), [T050](T050-move-windows-storage-to-service-owned-partitions.md)

## Scope

In scope:
1. A foreground-application source in `FocusManager.Platform.Windows/Statistics` behind a Core-level interface (OS calls stay in the platform project), running where interactive windows are visible (the user-session helper from T049, not session 0), with idle and lock handling as answered in `S2`.
2. Agent-side recording in `FocusManager.Agent/Statistics` that turns foreground changes into usage entries keyed by the full executable path (`I1`), per the answered collection scope (`S1`).
3. Session history: record session start and end with profile, planned duration (null for open-ended), actual duration and outcome under the `S5` rules, including the outcome after a service restart or crash during an active session.
4. Blocked-attempt recording for applications and folders at the points where the session code already denies a launch or folder open, using the minimal hook in `FocusManager.Core/Session` (counting rules from `S6`).
5. Write through the T104 recorder into the user's own partition created by T050; no cross-user reads.

Out of scope: website usage time and website blocked attempts (no observation mechanism exists on Windows; see `S3`, `S6`), IPC and UI (T106), cloud sync (T037/T038), Linux (J1 hold), telemetry (T072–T077), and notification inbox content (T067).

## Acceptance Criteria

T123 update under P2. Cover activity outside sessions, denied attempts without time-window deduplication, and unavailable measurements. Keep C8 launch accounting separate.

1. With a fake foreground source, a scripted sequence of focus changes, idle periods and lock/unlock events yields usage totals equal to the expected values defined by the `S1`/`S2` answers, for the application's full executable path.
2. A denied application launch and a denied folder open during a session each add the number of attempts defined by `S6`; allowed launches add none; blocked website attempts add none and the limitation is recorded in the task Result.
3. Starting and ending sessions through the session code writes history entries with the planned duration, actual duration and outcome required by `S5`; a simulated service restart during an active session produces the `S5`-defined entry for the interrupted period and the recovered session.
4. Records are written only to the current Windows user's partition; a test with two partitions shows each user sees only their own rows.
5. Statistics code contains no network or telemetry use, and statistics collection does nothing for a user who disabled it (`S8`).
6. On Windows, a manual run of at least 10 minutes switching among several applications, one blocked launch and one session end shows matching rows when the user's statistics database is read.

## Checks

- `dotnet test FocusManager.Shared.slnf` (session hook tests; criterion 2 at the Core level).
- `dotnet test FocusManager.Windows.slnf` on Windows (criteria 1–5).
- Source search of the new statistics folders for `System.Net`, `HttpClient` and telemetry namespaces (criterion 5; manual).
- Manual Windows run through the T049 session helper as described in criterion 6. Real session-0 behavior, logoff/reboot recovery and multi-user isolation on a service-hosted agent are not proven by unit tests; record them as not verified until the T052 service host exists.
- Linux and Android checks are out of scope.

## Open Questions

1. [G1–G9](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) settle collection outside sessions, outcomes, overlap, attempts and streaks. Apply the settled STAT measurement and retention rules under P5. T126 owns website coverage.
2. Technical: the schema limits `UsageEntry.target` to 255 characters while Windows paths can be longer. Decide whether to store a normalized path, a display name plus identifier, or to change the schema through a versioned T021 update; this must be settled before storage of real data.
3. Add the IDs of the T032 profile-runtime children (profile identity per session) and T033 timer children (planned duration) to `depends_on` when they exist; until then profile identity and planned duration come from whatever T029/T003 provide.
4. T049's session-helper project path is not yet known; add its host file to `area` when T049 closes.

## Result

Not started. Created by T036. No implementation or checks have been completed.
