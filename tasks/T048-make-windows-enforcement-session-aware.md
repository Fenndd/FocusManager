---
id: T048
title: Make Windows enforcement session-aware with a policy ledger
milestone: M2
status: planned
depends_on: ["T003", "T013", "T027", "T157"]
area: ["src/Windows/FocusManager.Agent/**", "src/Windows/FocusManager.Platform.Windows/**", "src/Shared/FocusManager.Core/**", "tests/Windows/**", "tests/Shared/**", "docs/spec/platforms/windows.md", "tasks/T048-*"]
---

# T048 — Make Windows enforcement session-aware with a policy ledger

## Goal

Make application blocking and browser-policy handling independent of the agent's own session and user, so that the agent can later run as a LocalSystem service (ADR-0009, step S1). The agent stays a console process and its observable behavior for a single user does not change.

## Sources

[ADR-0009](../docs/architecture/decisions/0009-windows-service-and-user-session-boundary.md) (Proposed; reconciled with K1 and L1–L6 by T058): D5 (session owner, on-demand resolution, per-session runtime state), D7 and D7.1 (application filter, policy target, incarnation-tagged ledger port, verified own-component exemption, `G-ISO-1` multi-session gate), D8.1 (active-rule recovery sweep), D8 ordering constraints 5 and 8; hazards H1, H5, H8, H9, H13; checks V4, V5, V6, V12, V16, M19; assumptions A5, A6, A7, A20, A33, A34. [Windows requirements](../docs/spec/platforms/windows.md) (WIN-003, WIN-004, WIN-005), [study mode](../docs/spec/study-mode.md) (SM-002–SM-004).

Prerequisites: T003 provides the shared session controller and ports; T013 provides the data-driven browser list that the ledger records.

## Scope

In scope:
1. A session-owner resolver behind an interface (no OS calls in `src/Shared`): session ID to owner SID, cached per session ID and logon ID, with invalidation on logon and logoff. An unknown session ID is resolved on demand before a process is classified (D5; proposal), so a process event that arrives before the logon notification is not skipped.
2. Application filter: use the process-start event's `SessionID`, `Sid` and `ParentProcessID`; evaluate with the session owner's rules; replace the comparison with the agent's own cached session (H1). In console mode the single user's behavior is unchanged.
3. Retry with backoff and reported state when process monitoring cannot start (H9).
4. Browser-policy target: the owner's hive through `RegOpenCurrentUser` while impersonating, or `HKEY_USERS\<SID>`, depending on the results for assumptions A5 and A6; never `Registry.CurrentUser` from the service and never machine-wide `HKLM` policies that affect other sessions (`K1 Q15`). Include multi-session detection for simultaneous same-user sessions per D7.1 Option A (`G-ISO-1`) and bounded verification probe M19 (recording assumption A33). The policy ledger port records `(UserSid, SessionId, LogonId, IncarnationId, BrowserKey, Values, State)` with apply-and-clear ordering and reconciliation (D7, D8.2). The durable SQLite implementation belongs to T050; this task tests against a fake durable store.
5. Active-rule recovery sweep (D8.1, `K1 Q5`): on every session activation and service start/recovery with active rules, enumerate and terminate already-running forbidden applications in the active session (no blanket recovery snapshot exemption; start monitoring before or overlapping the sweep), while preserving verified FocusManager own components (`K1 Q12`), Protected System Components (`L6`, `APP-005`), and non-removed Default Exceptions (`L6`, `APP-007`). Unresolved process owners retry boundedly and never terminate speculatively (`unavailable` reported).
6. Self-exemption of FocusManager's own installed components (agent, helper, UI, watchdog, WebView2 runtime) by verified full install path (`K1 Q12`), replacing bare-filename exemption, and WIN-003 wording update in `docs/spec/platforms/windows.md` before the behavior changes.

Out of scope: partitions and durable storage (T050), IPC authorization (T051), the helper (T049), the service host and independent crash-cleanup watchdog (T052), machine-wide `HKLM` policies (excluded by `K1 Q15`), the browser list itself (T013).

## Acceptance Criteria

1. With a fake owner resolver, application filtering selects rules by the event's `SessionID`; session 0 and a session without a user are not enforced (V4).
2. A synthetic process event for an uncached session ID, delivered before any logon notification, is resolved on demand and evaluated with the owner's rules; a resolver failure is retried boundedly, does not terminate the process speculatively (`K1 Q5`), and reports `unavailable` (V12).
3. Active-rule recovery sweep tests pass (V16): already-running forbidden apps are terminated at initial activation and recovery (no blanket recovery snapshot), verified install-path own components (`K1 Q12`) and Protected System Components (`L6`) are exempt, renamed executables matching a FocusManager filename outside the install path are not exempt, and unresolved owners do not trigger speculative termination.
4. Against an injected registry root, apply and clear follow the incarnation-tagged ledger order, and reconciliation after a simulated crash at each step converges to the intended state (V5).
5. A failing monitor start is retried and reported, not silently skipped (V6).
6. The Result records the outcomes for assumptions A5, A6, A7, A20, A33 and A34 (each verified, not verified or failed), including the M19 same-user multi-session probe on the test Windows edition.
7. On Windows in console mode, application, folder and site blocking behave as before for one user (manual check with `Start-FocusManager.cmd`).

## Checks

- `dotnet test FocusManager.Shared.slnf` for the shared parts.
- `dotnet test FocusManager.Windows.slnf` on Windows for V4, V5, V6, V12, V16 and the unchanged existing tests.
- Manual, Windows: start a session with `Start-FocusManager.cmd`; launch a forbidden application, open a forbidden folder and a forbidden site; end the session and confirm the policy values are gone.
- Inspect that no `src/Shared` file calls an OS API and that neither `Registry.CurrentUser` nor machine-wide `HKLM` is used for session-scoped browser policies.
- A5, A6, and M19 (A33) need a Windows account/VM setup (standard user, user-created registry link, edition check); record the Windows build and accounts.

## Open Questions

Update 2026-12-16: ADR-0009 is accepted by the owner ([decisions R](../docs/spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)) with the R1 condition: a no-service approach is used if [T157](T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) shows it closes the tray and Task Manager exits. T157 must finish, and the owner must choose, before this task starts; its scope may change with that choice.

ADR-0009 requires revision and acceptance. A3 limits scope to the local device, preserving isolation. A6 removes the initial exemption.

## Result

Not started. No implementation or checks have been completed for this task.
