---
id: T089
title: Implement shared schedules, network matching and trigger combination
milestone: M6
status: done
depends_on: ["T088", "T021", "T028"]
area: ["src/Shared/FocusManager.Core/Triggers/Abstractions/**", "src/Shared/FocusManager.Core/Triggers/Schedule/**", "src/Shared/FocusManager.Core/Triggers/Network/**", "src/Shared/FocusManager.Core/Triggers/Combination/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Schedule/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Network/**", "tests/Shared/FocusManager.Core.Tests/Triggers/Combination/**", "test-vectors/trigger-schedule.json", "test-vectors/trigger-network.json", "test-vectors/trigger-combination.json", "test-vectors/README.md", "docs/spec/triggers.md", "tasks/T089-*"]
---

# T089 — Implement shared schedules, network matching and trigger combination

## Goal

Provide shared C# logic that decides when a schedule window is active, whether the current Wi-Fi network matches a trigger, and how several activation reasons of one profile start and end its session, with scripted-clock vectors that the Android implementation also runs.

## Sources

- [triggers.md](../docs/spec/triggers.md) (`TRG-002`, `TRG-005` Wi-Fi matching, `TRG-006`; questions `TRG-Q4`, `TRG-Q5`, `TRG-Q6`, `TRG-Q7`, `TRG-Q11`, `TRG-Q12`)
- [study-mode.md](../docs/spec/study-mode.md) (`SM-001`–`SM-004`), [profiles.md](../docs/spec/profiles.md) (`PRF-005` composition happens downstream; do not reimplement it), [protection.md](../docs/spec/protection.md) (`PROT-006`, `PROT-010`)
- Schema `ScheduleTrigger`, `NetworkOrLocationTrigger`, `ProfileTriggers`, `ActiveLocalSession.triggerKind` in [profile-data-model.schema.json](../contracts/profile-data-model.schema.json); [profile-composition.json](../test-vectors/profile-composition.json)
- [T088](T088-implement-shared-protected-clock-and-session-timers.md) (protected clock port, fake clock, vector format), [T028](T028-resolve-profile-composition.md), [T021](T021-define-profile-data-model.md)

## Scope

In scope:
1. Define `Triggers/Abstractions`: an activation-source contract (source id, trigger kind, profile id, active/inactive/unavailable with a reason), a session-activator port (request start/end for a profile with the triggering reason) and a time-zone provider port based on BCL `TimeZoneInfo`. Later sources (T090 limits, platform Wi-Fi and geofence adapters) implement the same contract.
2. Implement the schedule evaluator: active state and next transition for weekly day/time windows under the answered `TRG-Q4`/`TRG-Q5` rules (overnight windows, daylight-saving gaps and overlaps, zone change, overlapping schedules, missed start/end recovery). A started session's remaining duration is converted to protected-clock time following `PROT-010` and the answered `TRG-Q4(e)`.
3. Implement the pure network matcher for Wi-Fi triggers following the answered `TRG-Q12` (comparison rules, grace period for brief disconnects, unavailable versus not-matching). Geofence evaluation belongs to the Android adapter (T094); only its input/output contract is shared here.
4. Implement the trigger combiner: any active reason activates the profile (`TRG-006`), session identity and end rules follow the answered `TRG-Q6`/`TRG-Q7`, early end by the user and trigger edits follow `TRG-Q6`/`TRG-Q11`. The combiner calls the session-activator port; this task does not edit `Session/**`, and per-profile results continue to feed `PRF-005` composition unchanged.
5. Add `test-vectors/trigger-schedule.json`, `test-vectors/trigger-network.json` and `test-vectors/trigger-combination.json`, document them in `test-vectors/README.md`, and run them from C# loader tests using the T088 fake clock. T093 runs the same files.
6. Record the answered questions in `docs/spec/triggers.md` before coding.

Out of scope: platform time-zone/Wi-Fi/location readers (T091, T093, T094), time and launch limits (T090), emergency-exit scheduling (T034 children), UI, Linux adapters (J1 hold).

## Acceptance Criteria

1. Schedule vectors cover a weekday 09:00–13:00 window (start and end instants), an overnight window and its day ownership, spring-forward and fall-back transitions in at least two named zones, a device zone change, overlapping schedules, a start missed while the process was down (per `TRG-Q5`), and a wall-clock change after a scheduled session started leaving its remaining duration unchanged (`PROT-010`); all pass.
2. Network vectors cover exact match, comparison edge cases from the answered `TRG-Q12`, brief disconnect within and beyond the grace period, and `unavailable` input being reported as unavailable rather than as inside or outside.
3. Combination vectors cover manual plus schedule overlap in either order, ending one reason while another remains, early end followed by the same window per `TRG-Q6`, removing or editing a trigger mid-session per `TRG-Q11`, and identical results regardless of the order in which sources report.
4. `FocusManager.Core` gains no platform reference and `Session/**` is unchanged; two profiles whose triggers are active together are still composed only by the existing PRF-005 evaluation.
5. `test-vectors/README.md` lists both suites and `triggers.md` contains the answers for the gating questions.

## Checks

- `dotnet test FocusManager.Shared.slnf` (vector loaders, schedule, network and combiner tests).
- `node -e "JSON.parse(require('fs').readFileSync('test-vectors/trigger-schedule.json','utf8'))"` and the same for `trigger-combination.json`.
- Inspect the diff for platform references and for unchanged `src/Shared/FocusManager.Core/Session/**`.
- Verify manually on Windows whether IANA zone identifiers from the profile format resolve through `TimeZoneInfo` on the minimum supported Windows build; if they do not, record the gap and the needed mapping (not verified until executed).
- Android behavior is covered by T093. Linux part moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1): running the shared vector suites on a Linux host.

## Open Questions

Use [OC](../docs/spec/decisions.md#oc-triggers) and [OB](../docs/spec/decisions.md#ob-protection). TRG-Q1/Q2 map to C1/C2, Q3 to C9, Q4–Q7 to C3–C6, Q8–Q10 to C7/C8, Q11 to B1/C10 and Q12–Q14 to C11/C12. Use P1 C3.1 for overnight, overlap, all-day and skipped/repeated hours.

Start check (2026-12-15, L2): the questions above are settled by recorded decisions OC, OB and P1 C3.1 in docs/spec/decisions.md. Any part whose answer is not recorded there or in the specification is stopped and recorded as a `> ❓ Question:`.

The answers are recorded in [triggers.md](../docs/spec/triggers.md#schedule-network-and-combination-behavior-t089). Six owner items remain open (items 2–6 are also recorded in `triggers.md` as `> ❓ Question (T089, ...)`, and items 4–6 are provisional worker interpretations pending the owner):

1. > ❓ Question (T089, minimum Windows build for IANA check): define the minimum supported Windows build and the VM to run `LocalTimeConverterTests.IanaIdentifiersFromTheProfileFormatResolve` on.
2. > ❓ Question (T089, schedule time zone): the data model stores an optional IANA `timeZone` on each schedule trigger, but C3 says there is no fixed profile time-zone selector. The evaluator ignores the stored value.
3. > ❓ Question (T089, all-day): P1 C3.1 requires a distinct all-day option, but `ScheduleTrigger` has no such field (the schema is not edited here). Equal endpoints without the option are treated as an empty window.
4. > ❓ Question (T089, repeated and skipped hours — provisional): a skipped or repeated hour at the end of a window provisionally ends the window when the clock skips past its end or at the first occurrence of a repeated end time (provisional interpretation pending owner confirmation).
5. > ❓ Question (T089, unavailable below strict — provisional): below strict protection an unavailable reason provisionally does not keep a session (C11 names only strict; provisional interpretation pending owner confirmation).
6. > ❓ Question (T089, wired and VPN — provisional): a device connected only by wired Ethernet, mobile data or VPN provisionally counts as not connected to the Wi-Fi network (provisional interpretation pending owner confirmation).

## Result

The Shared implementation, vectors and unit tests are complete. One required minimum-build check remains open for owner verification (below).

### What was done

- `docs/spec/triggers.md`: new section "Schedule, network and combination behavior (T089)" with the answers C3/C3.1/C4/C5/C6/C11/B1 apply to schedules, Wi-Fi matching and combination, and the five questions above. No existing requirement text was changed.
- `FocusManager.Core.Triggers.Abstractions`: `TriggerKind` (matches `ActiveLocalSession.triggerKind`), `ActivationState`, `ActivationReasonCode`, `ActivationReport`, `IActivationSource`, `ISessionActivator` with `SessionStartRequest`/`SessionEndRequest`, `ITimeZoneProvider` and `LocalTimeZoneProvider` (BCL `TimeZoneInfo`).
- `Triggers.Schedule`: `ScheduleEvaluator` (pure occurrences, union of overlapping and touching windows, overnight, all-day, skipped and repeated hours by one rule in `LocalTimeConverter`), `ProtectedCountdown`, `ScheduleActivationSource` (starts a run only inside an open occurrence, keeps its remaining duration as protected time, never starts the same occurrence twice).
- `Triggers.Network`: `WifiMatcher` (pure; exact name, access-point binding, 60-second grace, unavailable, connection epochs as occurrences) and `WifiActivationSource`. The geofence adapter (T094) uses `ActivationReport` only.
- `Triggers.Combination`: `TriggerCombiner` (one session per profile, batch reports, fixed kind priority, early end with occurrence suppression, B1 refusal of trigger edits during a session, strict hold on unavailable, recovery of a stored session, retry after an activator failure).
- Vectors: `test-vectors/trigger-schedule.json` (32 cases), `trigger-network.json` (15), `trigger-combination.json` (23), documented in `test-vectors/README.md`. `trigger-network.json` is a third file; the original scope named two, and the network cases would otherwise have no place.
- Tests under `tests/Shared/FocusManager.Core.Tests/Triggers/{Schedule,Network,Combination}`: vector runners with `FakeProtectedClock`, a brute-force check of the local-time conversion in nine zone-days (including Lord Howe's 30-minute shift), source, countdown and combiner tests, and a run of every combination case with each report batch reversed, rotated and shuffled.

### Acceptance criteria

1. Schedule vectors: verified. `trigger-schedule.json` covers the weekday 09:00-13:00 window instants (winter and summer), overnight day ownership, spring-forward and fall-back in Europe/Bratislava and America/New_York, a device zone change before and after a start, overlapping and touching schedules, a missed start, an expired window, and wall-clock changes after a start leaving the remaining duration unchanged (`ScheduleVectorTests`, all pass).
2. Network vectors: verified (`NetworkVectorTests`): exact match, comparison edge cases (case, spaces, zero-width character, Unicode forms), a disconnect inside and beyond the grace period (59 and 60 seconds), roaming, access-point binding, and unavailable input reported as unavailable.
3. Combination vectors: verified (`CombinationVectorTests`): manual plus schedule in both orders, ending one reason while another remains, early end followed by the same window, trigger removal or edit during a session, and identical results for every order of a report batch.
4. Verified by inspection: no platform namespace or OS API in the new files (searched for `DllImport`, `Microsoft.Win32`, `InteropServices`, `/proc`), `src/Shared/FocusManager.Core/Session/**` unchanged (`git status`), and the combiner reads no profile rules, so PRF-005 composition is not reimplemented (case `profiles-with-active-triggers-stay-independent`).
5. Verified: `test-vectors/README.md` lists the three suites and their step formats; `triggers.md` records the answers.

### Review
- Independent review round 1 (2026-12-15, Antigravity Gemini 4 Neon medium, batch review #1): 1 Medium finding — provisional interpretations (items 4–6) were unmarked in the 5 corresponding JSON vector cases and `test-vectors/README.md`. Fixed by adding `"provisional": true` and `"provisionalReason"` to those 5 cases across `trigger-schedule.json`, `trigger-network.json` and `trigger-combination.json` and updating `test-vectors/README.md`.
- Independent review round 2 (2026-12-15, Antigravity Gemini 4 Neon medium, batch review #2, `c852cd5..0630a5e` preserved in `cbe1445`): NO FINDINGS.

### Checks

- `dotnet test FocusManager.Shared.slnf`: verified (Core.Tests 814 passed, Persistence.Sqlite.Tests 104 passed).
- `node -e "JSON.parse(...)"` for `trigger-schedule.json`, `trigger-network.json`, `trigger-combination.json`: verified.
- `node contracts/validate-profile-model.mjs`, `node contracts/generate.mjs --check`, `git diff --check`: verified.
- `dotnet test FocusManager.Windows.slnf`: verified (Core.Tests 814, Persistence.Sqlite.Tests 104, Agent.Tests 73, Platform.Windows.Tests 190 passed; exit 0).
- Inspection for platform references and the unchanged `Session/**`: verified.
- IANA identifiers through `TimeZoneInfo` on Windows: verified on the development host only (Windows 10.0.26300; `Europe/Bratislava`, `America/New_York`, `Asia/Tokyo`, `Australia/Lord_Howe`, `Australia/Sydney`, `Asia/Kolkata`, `UTC` resolve, test `LocalTimeConverterTests`). Not verified on the minimum supported Windows build (see the open item).
- Android behavior: not verified here (T093). Linux: not verified; moved to [T155](T155-run-deferred-linux-work-after-j1.md) (blocked, J1).

### Open item

- Required check "IANA identifiers resolve through `TimeZoneInfo` on the minimum supported Windows build": the owner set the minimum to Windows 10 22H2 (build 19045) and Windows 11 on 2026-12-16 ([Q1](../docs/spec/decisions.md#q1-limits-and-triggers)); the owner will check on an isolated Windows 10 22H2 (19045) system after implementation. Run `LocalTimeConverterTests.IanaIdentifiersFromTheProfileFormatResolve` there; if an identifier does not resolve, add the mapping to Windows identifiers in the Windows adapter (T091). Device zones come from the platform adapter, so the shared code needs the identifiers only in tests and any future per-schedule zone.

### Notes for dependent tasks

- Not persisted by this task (in memory only): the schedule run (`ScheduleActivationSource.CurrentRun`), the set of completed occurrences, the Wi-Fi connection epoch and the combiner state including suppression after an early end. T091 and T093 own persistence and recovery; `TriggerCombiner.RestoreSessionAsync` and `ReconcileAsync` are the entry points for SM-002 recovery and missed ends (C4). A restart starts a fresh run for the part of an open occurrence that remains.
- `SessionStartRequest.ProtectedRemaining` is the duration the host should count with the protected clock for the session (null when a reason has no end it controls). Manual timers continue to use the T088 engine and report their reason to the combiner; their expiry becomes an inactive report.
- Android must reproduce the local-time rule exactly (see `test-vectors/README.md`): `java.time` defaults differ for skipped times.
- There is no mapper from the stored `ScheduleTrigger` or `NetworkOrLocationTrigger` documents to the evaluator's models, because the C# profile model does not carry triggers yet and the schema questions above are open.
- Delegation: executor (L3 worker) under Syndicate run fm1214-dev, parent L2-1215; requested route claude / claude-sonnet-5-5 / high, observed model claude-sonnet-5-5 (effort not verified). This was the original worker's handoff; current acceptance is recorded below.

Owner answers of 2026-12-16 ([Q1](../docs/spec/decisions.md#q1-limits-and-triggers)) settle the five T089 questions; the code changes they require are owned by [T150](T150-apply-owner-answers-to-schedules-and-combination.md). The minimum-build check remains unverified and is now owner QA.

**Unavailable wall source (2026-12-18).** New occurrences are not evaluated
from stale or default wall fields lacking the protected clock's WallClock
source bit. In-process runs continue on monotonic time; a finished occurrence
does not restart while wall evidence is absent. Three baseline regressions
failed and 45 scoped Shared Core schedule cases passed on the correction
([S75](../docs/spec/decisions.md#s75-require-an-observed-wall-clock-before-opening-a-schedule-occurrence)).
No native clock, runner or minimum-build IANA check was exercised. The
open Windows 10 build 19045 gate stays separate.

**Provisional implementation acceptance (2026-12-18).** The Shared schedule, Wi-Fi matching and combination algorithms and vectors are accepted. Independent reviews of the domain and later missing-wall guard (S75) found no remaining in-scope implementation issue. The development-host IANA check is not verification on Windows 10 19045. Under [S81](../docs/spec/decisions.md#s81-accept-reviewed-implementations-and-defer-complex-verification), the owner delegated acceptance after independent review and took the outstanding complex check(s) for final QA. Marked `done` for implementation scheduling, not platform sign-off. See the [owner QA checklist](../docs/reviews/owner-manual-qa.md); no new platform run or pass is claimed.

### Shared DST continuity correction (S110)

Recurring local-week coverage, rather than one merged UTC interval length, identifies genuinely continuous schedules. The finite countdown and completed-occurrence behavior remain intact through a skipped weekly break. Two focused controls failed before the correction; 59 Core tests passed afterward. No native Windows scheduling, minimum OS or Android runtime evidence is implied. See [S110](../docs/spec/decisions.md#s110-keep-shared-schedules-finite-when-a-dst-gap-skips-a-weekly-break).
