# Closing the tray and Task Manager exits without a Windows service (T157)

- **Task:** [T157](../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md)
- **Status:** Research report. No product code, host setting, policy or process was changed. All prototypes ran in the isolated VM `T055-VM` and were throwaway.
- **Owner conditions:** [R1](../spec/decisions.md#r1-adr-0009-windows-service-and-user-session-boundary) (the service is required only if the two confirmed weaknesses cannot be closed without it) and [R3](../spec/decisions.md#r3-windows-adrs) (bypass by an administrator using Windows' own powers is an accepted limit).
- **Related:** [WIN-007](../spec/platforms/windows.md#win-007-tray-exit-and-application-startup), [WIN-010](../spec/platforms/windows.md#win-010-agent-as-a-windows-service), [ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md), [ADR-0013](../architecture/decisions/0013-windows-strict-circumvention-limits.md), [Windows strict-protection research (T099)](windows-strict-protection.md).
- **Evidence screenshots:** [`T157-assets/`](T157-assets/) (checked for user names, credentials and host paths).

## 1. Result in brief

1. **Tray exit** is closable without a service. The current tray menu item "Exit FocusManager Agent" stops the agent unconditionally ([`TrayHost.cs:141-142`](../../src/Windows/FocusManager.Agent/Tray/TrayHost.cs), [`TrayHost.cs:191-194`](../../src/Windows/FocusManager.Agent/Tray/TrayHost.cs), [`AgentHostedService.cs:223-226`](../../src/Windows/FocusManager.Agent/Services/AgentHostedService.cs)). Gating or removing that item while a session is active, or moving the tray into a separate UI process whose exit leaves the agent running (K1 Q4, WIN-007), closes it for every account type. Cost: small code change; no Windows mechanism involved.
2. **Task Manager** depends entirely on the account that uses it:
   - **Standard user.** The termination step is closed without a service, in two ways (both observed), but neither is yet a usable arrangement (see the qualification below): Windows' default process security already denies a standard user every access to a process owned by another account, and, when the agent is the user's own process, a process DACL denying `PROCESS_TERMINATE`, `WRITE_DAC` and `WRITE_OWNER` to Everyone and to OWNER RIGHTS makes Task Manager answer "Access denied" for "End task" and "End process tree".
   - **Administrator with the default UAC settings.** Not closed by any candidate, **including the ADR-0009 service**. Task Manager starts elevated without a UAC prompt, holds an enabled `SeDebugPrivilege`, and ended every target I tried: a default-DACL process, a process with a deny-terminate DACL, the real FocusManager agent, and a LocalSystem test service. The best a service or a watchdog can do is restart the process afterwards (about 50 ms for SCM recovery, about 0.2 s for a scheduled-task watchdog pair).
   - **Qualification (independent review, 2026-12-17).** Neither observed standard-user arrangement is demonstrated as a usable product setup. The own-process DACL needs an agent that runs without elevation, but the current agent requires administrator (`app.manifest`). Running the agent under another account protects it but breaks the current design, which assumes the agent is the user: the UI pipe is restricted ([`IpcPipeFactory.cs`](../../src/Windows/FocusManager.Agent/Services/IpcPipeFactory.cs)), the data path is the agent account's `LocalApplicationData` ([`Program.cs`](../../src/Windows/FocusManager.Agent/Program.cs)), and browser policies are written to the agent account's `HKCU` ([`ChromePolicyRegistry.cs`](../../src/Windows/FocusManager.Platform.Windows/ChromePolicyRegistry.cs)). Account routing, IPC trust and per-user policy targeting would be needed, which is a large part of what the ADR-0009 service design provides. Neither arrangement was prototyped end to end.
3. **Is a Windows service needed for the two confirmed weaknesses?** Not for preventing the termination itself (see the qualification above for the cost of a usable standard-user arrangement). The service closes the standard-user case no better than the DACL does, and in the administrator case it does not prevent the termination at all; it only shortens the gap before a restart (about 50 ms versus about 0.2 s). Whether the administrator case counts as "ending it in Task Manager" or as the R3 administrator limit is ambiguous and is recorded as an owner question, not decided here.
4. **Recommendation:** no service. Gate the tray exit during a session, and protect the agent process with the DACL described in section 5 (standard-user case); treat the administrator's Task Manager as the R3 limit unless the owner says otherwise. If the owner decides that the default administrator's Task Manager is in scope, no candidate prevents it; the choice then is only how fast a restart should be, and that is a separate decision (section 7).

## 2. Environment and method

| Item | Value |
| --- | --- |
| VM | VirtualBox `T055-VM`, restored from snapshot `t013-owner-ready` (no snapshot created; `os-only` not used) |
| Guest OS | Windows 11 Enterprise LTSC 2024 Evaluation, 24H2, build 26100.1742, x64, VM clock 2026-12-16 |
| UAC | Default: `EnableLUA=1`, `ConsentPromptBehaviorAdmin=5`, `PromptOnSecureDesktop=1` |
| Account `guest-user` | Split-token local administrator (the VM's normal account) |
| Synthetic standard user | Local standard user created in the guest for this task, logged on in a real separate session (Fast User Switching, session 2). Removed afterwards (section 9) |
| Data | Synthetic only: throwaway test programs (`T157.exe` targets, a test service, scheduled tasks) and the unmodified FocusManager agent build already in the VM (`C:\t055\fm`, revision of snapshot `t013-owner-ready`) |
| Windows 10 22H2 (build 19045) | Not tested. All observations are Windows 11 24H2 build 26100 |
| Sources of the prototypes | `.agent-local/t157/` (not committed). C# 5 sources built with the in-box `csc` inside the guest |

How the checks were driven:

- Guest commands: `VBoxManage guestcontrol` (credentials by file path only, never printed). Long scripts ran in queue runners started in the guest in the right security context: a medium-integrity filtered-administrator runner, a High-integrity runner (started through the real UAC consent on the secure desktop, answered with real keyboard input `Alt+Y`), and a runner in the standard user's own session.
- Task Manager was driven through Windows UI Automation and mouse clicks on the real Task Manager window (Details tab: context menu "End task" or "End process tree" and the confirmation dialog; Processes tab: the "End task" button). Termination was confirmed by polling the target's process id.
- Process-level checks used the same documented calls as Task Manager (`OpenProcess` with `PROCESS_TERMINATE` followed by `TerminateProcess`).

### Pitfalls found (they invalidate easy shortcuts)

- **`Start-Process -Credential` / `CreateProcessWithLogonW` does not give a usable "standard user".** The resulting token carries the logon SID of the caller, and the default process DACL grants that logon SID `PROCESS_TERMINATE`. The "standard" process killed the administrator's elevated processes, so all standard-user results below come from a real separate logon session, not from that shortcut.
- **The process that creates a child keeps a full-access handle** (`CreateProcess` returns a `PROCESS_ALL_ACCESS` handle; [Process Security and Access Rights](https://learn.microsoft.com/en-us/windows/win32/procthread/process-security-and-access-rights)). A PowerShell `Process` object returned by `Start-Process` could kill a deny-DACL child; a fresh `OpenProcess` could not. A launcher that stays alive and is user-controlled must not be the parent of the protected process. I observed this with PowerShell only; I did not test what `explorer.exe` or Task Scheduler retain.

## 3. Threat cases

"Exit" below means ending FocusManager while a study session is active. Each row is one user action.

| Id | Action | Observed in VM |
| --- | --- | --- |
| T1 | Tray icon menu "Exit FocusManager Agent" | Code-read only: unconditional `StopApplication` (references in section 1). The menu click itself was not exercised in this task: the [T003 evidence](../reviews/evidence/T003/live-session-2026-12-16.md) records that synthetic input could not open the elevated agent's tray menu, and I did not retry |
| T2 | Task Manager, Processes tab, "End task" | Observed (sends a close request first, then terminates if the process is still alive: the window target logged `FormClosing ... (cancelled)` and was gone about 2.5 s later) |
| T3 | Task Manager, Details tab, "End task" (confirm "End process") | Observed |
| T4 | Task Manager, Details tab, "End process tree" (confirm "End process tree") | Observed. Processes tab offers only "End task" |

Account types:

| Id | Account | Task Manager behavior (observed) |
| --- | --- | --- |
| a | Standard user | Task Manager runs at medium integrity, not elevated, no prompt |
| b | Default split-token administrator (`guest-user`) | Task Manager is `autoElevate=true`: it started **Elevated=1, ElevationType=2 with no UAC prompt**; the token has `SeDebugPrivilege` present and enabled ([screenshot, no prompt](T157-assets/taskmanager-default-admin-no-uac-prompt.png)) |
| c | Administrator with an explicit UAC elevation | The explicit `Start-Process -Verb RunAs` shows the prompt ([screenshot](T157-assets/uac-prompt-explicit-elevation.png)); the resulting process has the same elevated token as the auto-elevated Task Manager |

Cases b and c differ only by whether the user sees a prompt; the privileges used against FocusManager are identical. The current agent itself already runs elevated: `app.manifest:7` requests `requireAdministrator` ([`app.manifest`](../../src/Windows/FocusManager.Agent/app.manifest)).

### Where "ending it in Task Manager" ends and the R3 administrator limit begins

R3 accepts that an administrator can bypass FocusManager "using Windows' own powers". Task Manager is a Windows tool, and for a default administrator it needs no extra action, no prompt and no second tool. The evidence does not settle which side this falls on:

- For the owner's wording "closing through Task Manager", the default administrator is the most common home user, and nothing visible separates the action from a standard user's click.
- For R3, the default administrator's Task Manager succeeds only because Windows silently grants the administrator `SeDebugPrivilege`; it is the same power as `taskkill` from an elevated prompt (ADR-0013 already names `SeDebugPrivilege` as the reason a LocalSystem service can also be killed by an administrator).

This is a product-meaning question, so it is **not decided here** and is recorded as an owner question in WIN-010.

## 4. Candidates against the cases

Legend: **closes** = the action does not end the agent (observed or cited); **restarts** = the agent is ended and restored later (gap given); **no** = ends the agent and nothing restores it; **n/a** = not applicable to that case.

| Candidate | T1 tray Exit | a: standard user, T2-T4 | b/c: administrator, T2-T4 | Cost |
| --- | --- | --- | --- | --- |
| 1. Hide or gate the tray Exit during a session | **closes** (code change; not GUI-tested) | n/a | n/a | Small code change. Owner-visible: the tray has no Exit while a session runs |
| 2. Process DACL (deny `TERMINATE`, `WRITE_DAC`, `WRITE_OWNER` to Everyone and OWNER RIGHTS) | n/a | **closes** if the agent is the user's own process (observed; see 5.1) | **no** (ended in 0.4-2.6 s; see 5.2) | Small code (`SetSecurityInfo` on itself at start). Needs a non-elevated agent for a standard user (5.3) |
| 3. Mutual watchdog pair, partner restarted through Task Scheduler | n/a | restarts | **restarts**, about 0.17-0.29 s | Second executable, scheduled tasks created at install (needs administrator once), IPC to keep state in sync |
| 4. Mutual watchdog pair, partner started as a direct child | n/a | restarts | **restarts** 0.13-0.29 s, but "End process tree" on the root kills both and nothing restores them | Same, but fragile; not recommended |
| 5. Scheduled task, repetition trigger | n/a | restarts | **restarts**, 27 s and 58 s observed (1-minute repetition) | Task registered at install. A gap of up to the interval |
| 6. Scheduled task, restart-on-failure | n/a | no | **no** (not restarted within 150 s) | Not usable for this purpose |
| 7. Run key | n/a | no | no | Logon only; cannot provide in-session recovery ([Run and RunOnce Registry Keys](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)). Not prototyped |
| 8. Job object | n/a | no | **no** | Does not protect the process (5.6) |
| 9. ADR-0009 LocalSystem service with SCM recovery and service DACL | n/a (tray lives in the UI) | **closes** (observed) | **restarts**, about 0.05 s; the service process was ended by Task Manager | Highest: installer with elevation, service, helper in the user session, IPC trust ([ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md)) |

"Closes" for the standard-user column refers to the end-of-process step. Other ways for the same user to defeat the agent (for example changing files it reads) are outside these two weaknesses.

## 5. Evidence per candidate

All timings are wall-clock milliseconds measured inside the guest. A "gap" is the time from the termination call until the new process exists; it does **not** include re-applying rules (Q5 recovery), which adds to it.

### 5.1 Process DACL against a standard user (candidate 2)

Setup: a test target owned by the standard user (`target mode=bg`), with the DACL set by the target itself at start. The default DACL of a user process grants the logon SID `0x121411`, which includes `PROCESS_TERMINATE (0x1)` because `GENERIC_EXECUTE` maps to it. Integrity levels do not block termination.

| Run | Account | Target DACL | Task Manager action (standard user's own Task Manager, session 2) | Result |
| --- | --- | --- | --- | --- |
| s1 | standard | default | Details "End task" | Ended, 377 ms after the confirm |
| s2 | standard | deny Everyone `TERMINATE` | Details "End task" | **Still alive after 12 s; Task Manager message "Access denied."** |
| s3b | standard | deny Everyone `TERMINATE` | Details "End process tree" | **Still alive after 12 s; "Access denied."** |
| s4 | standard | deny Everyone and OWNER RIGHTS `TERMINATE`, `WRITE_DAC`, `WRITE_OWNER` | Processes tab, "End task" (window target ignoring the close request) | **End task button disabled; "Access denied. You need administrator privileges..." ([screenshot](T157-assets/std-taskmanager-access-denied.png)); still alive** |
| rd2 | standard, own tool | deny Everyone `TERMINATE` only | `OpenProcess(WRITE_DAC)`, `SetSecurityInfo(NULL DACL)`, then `TerminateProcess` | **Ended.** The owner always has implicit `WRITE_DAC`, so denying only `TERMINATE` is not enough against a deliberate tool (not Task Manager) |
| rd5 | standard, own tool | deny Everyone **and OWNER RIGHTS** (`CCWDWO` = `TERMINATE`, `WRITE_DAC`, `WRITE_OWNER`) | same tool | `OpenProcess(WRITE_DAC)` failed with access denied (5); alive. An OWNER RIGHTS ACE removes the implicit owner rights (described in Microsoft's Vista-era [Security Identifiers New for Windows Vista](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-vista/cc749445(v=ws.10)), found by search and not fetched in full; the behavior itself was verified on build 26100) |

Standard user against a process of **another** account (the case where the agent is started elevated under an administrator account): every right I probed was denied, whether the target was an elevated or a medium-integrity default-DACL process, so no extra DACL is needed in that case. This was observed with the administrator's processes in session 1 and the standard user's tools in session 2.

Documented basis: `OpenProcess` checks the requested access against the process security descriptor ([OpenProcess](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocess)); `SetSecurityInfo` changes a process's DACL ([Process Security and Access Rights](https://learn.microsoft.com/en-us/windows/win32/procthread/process-security-and-access-rights)).

### 5.2 Process DACL against an administrator (candidate 2, cases b and c)

The administrator's Task Manager (elevated, no prompt) in session 1:

| Run | Target | DACL | Action | Result |
| --- | --- | --- | --- | --- |
| e1c | background target, elevated | default | Details "End task" | Ended, about 0.8 s from the dialog click |
| t2c | same | default | Details "End process tree" | Ended, about 0.4 s |
| t5b | window target ignoring the close request | default | Details "End task" | Ended, about 0.56 s |
| d1b | background target | deny Everyone `TERMINATE` | Details "End task" | **Ended, about 0.45 s** |
| d2b | same | same | Details "End process tree" | **Ended, about 0.59 s** |
| p1 | window target ignoring the close request | deny Everyone and OWNER RIGHTS (full set) | Processes tab, "End task" | **Ended about 2.5 s after the click** (close request cancelled by the target, then terminated) |
| agent1 / agent2 | the unmodified FocusManager agent (elevated, default DACL) | default | Details "End task" | **Ended 379 ms after the dialog; nothing restarted it** |

Why: the elevated administrator token has `SeDebugPrivilege` enabled. "If the caller has enabled the SeDebugPrivilege privilege, the requested access is granted regardless of the contents of the security descriptor" ([OpenProcess](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-openprocess)). A DACL therefore adds nothing against cases b and c. A filtered (medium) administrator process without that privilege is denied by the deny ACE (`taskkill /f`, `Stop-Process` and an API kill all got access denied on both an elevated and a medium deny-DACL target), but the filtered token is not what Task Manager uses.

Protected Process Light, the one Windows mechanism that would block even an administrator, is limited to anti-malware vendors (ELAM-signed) and is documented in the [T099 research](windows-strict-protection.md); it is not available to FocusManager.

### 5.3 Consequence for the agent's own elevation

The current agent requires administrator rights (`requireAdministrator`). Two consequences, one tested:

- Started under an administrator account (for example through the UAC credential prompt on a standard user's machine), the agent belongs to that account, and the standard user cannot touch it (5.1, last paragraph). This is the strongest standard-user protection and needs no DACL.
- A standard-user deployment **without** a service and **without** administrator credentials means the agent runs un-elevated as the user. I did not test the agent un-elevated; whether it can still observe process starts and block them without elevation is open (WIN-001; the process-start trace used by the current agent was written for an elevated agent). It would be a product change to be assessed by [T058](../../tasks/T058-reconcile-service-design-with-owner-decisions.md) / the owner, not by this task.

### 5.4 Watchdog pair (candidates 3 and 4)

Prototype: two copies of the same test program, each waiting on the other's process handle (`SYNCHRONIZE`) and starting the missing partner. Everything ran as `guest-user` in the High-integrity runner (what Task Manager's termination looks like to the pair: `TerminateProcess` from an elevated process).

Partner restarted through Task Scheduler (`schtasks /run`; the tasks run as the interactive user with highest privileges, so the restored partner is elevated):

| Test | Observed |
| --- | --- |
| Kill A, five times | New A running after **206, 227, 200, 182, 177 ms**; B unaffected |
| Kill B, three times | **291, 173, 171 ms** |
| Parentage | Both A and B were children of the Task Scheduler's service host, **not of each other** |
| "End process tree" of A (`taskkill /T /F`, emulating the Task Manager action) | A restored after **524 ms**; B survived (A has no children) |
| Kill both at once (`taskkill /F /IM T157.exe`, one command) | **Both ended, nothing restored** (checked after 8 s) |

Partner started as a direct child (`Process.Start`):

| Test | Observed |
| --- | --- |
| Kill A, three times | New A after **294, 131, 135 ms** |
| Parentage | After the first respawns the pair becomes a parent/child chain |
| "End process tree" on the root of the chain | **Both ended, nothing restored** |
| "End process tree" on the child | Only the child ended; the root restored it |

What the pair relies on: a process handle becomes signaled when that process terminates (observed here with `SYNCHRONIZE` waits; I did not fetch the Microsoft wait-function page). It restores the process, it does not prevent the termination. It is defeated when both halves end within the same short interval (one `taskkill /IM` command did). I did not test whether Task Manager's Details multi-selection ends two rows in one action: one attempt (`End task` with two rows meant to be selected) ended only one process and the pair restored it, which does not prove that multi-select is impossible.

### 5.5 Scheduled-task restart (candidates 5, 6, 7)

Tasks ran as `guest-user`, interactive logon type, highest run level, one instance (`IgnoreNew`), no time limit.

| Task | Setting | Observed after ending the process |
| --- | --- | --- |
| R | Repetition trigger every 1 minute | Restarted after **27 s** and again after **58 s** (a gap of up to the interval; 1 minute was the shortest interval I configured) |
| F | Restart on failure: count 5, interval 1 minute | **Not restarted within 150 s**; the task's last result was `0xFFFFFFFF`. A terminated process is not treated as a task failure that triggers the restart setting in this build |

[TaskSettings.RestartCount](https://learn.microsoft.com/en-us/windows/win32/taskschd/tasksettings-restartcount) documents the setting only as "the number of times that the Task Scheduler will attempt to restart the task"; the observed result is what matters. For candidate 7, Microsoft documents a logon trigger ([Run and RunOnce Registry Keys](https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys)), not an exit trigger. It cannot restore a terminated process during the same session by itself. This is a documentation finding, not a VM observation.

### 5.6 Job objects (candidate 8)

A process that assigned itself to a job object was ended by `TerminateProcess` from another process (alive: false after one second). A job groups and limits processes ([Job Objects](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects)); the documented terminating options (`TerminateJobObject`, `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`) kill members, they do not protect them. Not a candidate.

### 5.7 ADR-0009 service (candidate 9)

Prototype: a LocalSystem service (`T157Svc`, start type demand) with recovery `restart/0/restart/0/restart/0` (reset period 60 s), no changes to the default service DACL. Default process DACL of the service: `O:BAD:(A;;0x1fffff;;;SY)(A;;0x121411;;;BA)`; the Administrators ACE `0x121411` includes `PROCESS_TERMINATE`.

| Actor (all in the guest) | Action on the service process | Observed |
| --- | --- | --- |
| High-integrity administrator, `OpenProcess(TERMINATE)` + `TerminateProcess` | kill, three times | Allowed; SCM restarted the service after **46, 52 and 51 ms** |
| Same | `Stop-Process -Force`, then `taskkill /F` | Both allowed; restarted both times |
| Same | `sc stop` | Allowed (clean stop, no recovery; log shows `OnStop`) |
| **Task Manager (elevated, no prompt), Details "End task"** | the service process | **Ended; SCM restarted it (new process id, the service log shows the new process starting within 1 s of the confirm click)** |
| Filtered (medium) administrator process | API kill, `Stop-Process`, `sc stop` | All **denied** (access denied 5; `OpenService` also denied) |
| Real standard user | same | All **denied** |

Documented basis: recovery runs when "a service ... terminates without reporting a status of SERVICE_STOPPED"; the N-th failure runs action N-1 and the last action repeats ([SERVICE_FAILURE_ACTIONS](https://learn.microsoft.com/en-us/windows/win32/api/winsvc/ns-winsvc-service_failure_actionsa)). The measured 46-52 ms is with a restart delay of 0; a longer delay (such as the one-minute defaults) lengthens the gap by that amount.

The service therefore closes the standard-user case (observed), as the DACL does, and in the administrator case behaves like the watchdog pair with a shorter and more reliable restart. It does not remove the need for a separate crash-cleanup mechanism (section 6).

## 6. Relation to WIN-010 and K1 Q16

[WIN-010](../spec/platforms/windows.md#win-010-agent-as-a-windows-service) and K1 Q16(b) require that after a controlled stop, and after a crash or forced termination, ongoing FocusManager restrictions are removed by a separate mechanism, **and that recovery of an active session then reapplies its rules under Q5**. Restart-based recovery is therefore already required behavior, not a conflict for the owner to resolve. Notes:

1. **Restart and cleanup ordering.** Every restart-based candidate (3, 4, 5, 9) restores the agent after a forced termination, and the restored agent reapplies the active session. Accepted [ADR-0009](../architecture/decisions/0009-windows-service-and-user-session-boundary.md) already orders this: the cleanup watchdog waits a bounded grace window and aborts cleanup when a recovered agent holds the active-service lease. The measured restart gaps (0.05-0.5 s) fit inside the proposed grace window. What remains open is proof of that ordering (T052 proof checks, T058), not a product choice. Correction after independent review (2026-12-17).
2. **Prevention versus cleanup.** Candidates 1 and 2 prevent the termination (in the cases where they work), so they do not trigger the cleanup path in those cases. They do not replace the separate cleanup mechanism for the cases they do not close (administrator, crash, power loss).
3. **The service does not supply the cleanup mechanism.** It is the same independent mechanism in every option, so the choice among these options does not change it.
4. **A restricting DACL also binds the account that owns the process.** On the elevated agent, the deny ACE blocked the filtered (medium) administrator's own `taskkill` and `Stop-Process` (observed on a test target). Whether the owner wants the user's ordinary tools blocked while a session runs is a product question; the elevated Task Manager is not blocked (5.2).

## 7. Recommendation

**Do not build the Windows service for these two weaknesses.**

1. Gate or remove the tray Exit while a session is active (closes T1 for all accounts), consistent with K1 Q4 and WIN-007.
2. Protect the agent process: either run it under a different account than the user (default Windows security, observed), or apply a DACL that denies `PROCESS_TERMINATE`, `WRITE_DAC` and `WRITE_OWNER` to Everyone and to OWNER RIGHTS at start (standard-user case, observed). Start it from a parent that does not stay under the user's control (a scheduled task or `explorer.exe`, not a user-controlled launcher; section 2).
3. Treat the default administrator's Task Manager as the R3 limit, unless the owner decides otherwise (question in WIN-010). In that case nothing, including the service, prevents the termination. If the owner wants a faster recovery in spite of that, the scheduled-task-spawned watchdog pair (about 0.2 s, no service) or the service (about 0.05 s) are the two options; the pair is defeated by a single command that ends both halves at once, and the service can be stopped by an administrator with `sc stop` (ADR-0013 accepts this).

Cost caveat: a usable standard-user arrangement without a service still needs either a non-elevated agent or cross-account routing (IPC trust, data location, per-user browser policies), not just the DACL (section 1 qualification); its cost is not yet assessed and may approach part of the service design.

Why not the service: it needs an installer with elevation, a session-0 service, a user-session helper and an IPC trust boundary (ADR-0009), and in the only case where the standard-user protections are insufficient (administrator) it gives a 0.15 s better restart, not prevention. The service may still be chosen for reasons outside this task (machine-wide behavior across users, Q16, uninstall protection); T157 does not rule on them.

Open items that this research did not settle: operation of the agent without elevation (5.3); Windows 10 22H2 (build 19045); whether the explorer or Task Scheduler parent keeps a full-access handle; tray Exit through the real menu; Task Manager multi-select against a pair.

## 8. Checks

| Check | Result |
| --- | --- |
| Each VM claim names build, account type and steps | Sections 2, 3 and 5 |
| Microsoft pages read in full (2026-12-17) | `OpenProcess`, Process Security and Access Rights, Job Objects, SERVICE_FAILURE_ACTIONS, TaskSettings.RestartCount. Owner Rights was taken from a search summary only. Not cited: Task Scheduler repetition minimum, wait functions |
| Additional citation check (2026-12-17) | Candidate 7: Microsoft documentation on logon semantics (section 5); no new experiment |

## 9. VM final state

Powered off from snapshot `t013-owner-ready` (still the current snapshot; no snapshot created). Removed inside the guest: the synthetic standard-user account and its profile registration, the Run-key value and all scheduled tasks created, the test service, the test directory `C:\t157`. Left: an empty orphan profile directory under the guest's Users folder owned by the deleted account (administrator rights are needed to delete it). The guest account's UAC settings were never changed. Restoring snapshot `t013-owner-ready` removes the leftover.
