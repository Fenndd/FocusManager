# ADR-0013: Windows Strict-Level Circumvention Boundaries and Protection Mechanisms

> **Owner update, 2026-12-14 (T121).** A5/A7 set the shared stop exception and opt-in isolation limits. B1 protects all active profiles. See [owner decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14). Conflicting proposal text below is historical. Accepted by the owner on 2026-12-16 (decisions R).

- Status: Accepted (owner, 2026-12-16; [decisions R](../../spec/decisions.md#r-owner-decisions-on-adr-0009-through-adr-0016--2026-12-16)). Text alignment: [T158](../../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md).
- Date: 2026-12-12
- Related: [T099 research note](../../research/windows-strict-protection.md), [ADR-0009](0009-windows-service-and-user-session-boundary.md) (accepted 2026-12-16 with the R1 condition: a service only if [T157](../../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) shows it is needed), [protection.md](../../spec/protection.md) (`PROT-001`, `PROT-004`, `PROT-007`, `PROT-008`, `PROT-009`, `P8`), [decisions.md](../../spec/decisions.md) (`K1 Q8/Q10/Q12/Q13/Q15/Q16`, `I5` superseded)
- Acceptance: accepted by the owner on 2026-12-16 ([decisions R3](../../spec/decisions.md#r3-windows-adrs)). The gate this text used to wait for is resolved: `G-STOP-1` by owner answers OA A4 and A5, and the opt-in and disclosure questions of [`P8`](../../spec/protection.md#prot-009-warning-about-possible-circumvention) by OA A7 and OD D5 ([decisions O](../../spec/decisions.md#o-owner-answers-a-through-f--2026-12-14)). This ADR does not authorize implementation by itself and does not modify `ADR-0009` or `docs/spec/protection.md`.
- Administrator limit (decision R3): bypass by an administrator using Windows' own powers is an accepted limit. The owner stated that the risk from an administrator is not a problem.

## Context

Under [`PROT-004`](../../spec/protection.md#prot-004-strict-level), [`PROT-007`](../../spec/protection.md#prot-007-uninstall-protection), and [`PROT-008`](../../spec/protection.md#prot-008-blocking-system-settings), FocusManager's strict protection level aims to prevent early session termination, uninstallation, and disabling protection via selected system tools, while [`PROT-009`](../../spec/protection.md#prot-009-warning-about-possible-circumvention) requires warning users in advance where a platform allows circumvention.

Owner decisions [`K1`](../../spec/decisions.md#k1-windows-service-and-session-behavior) impose strict architectural boundaries on Windows:
- **`K1 Q1` & `Q4`:** One Windows service (`FocusManager.Agent`) serves all protection levels; controlled service stop enforces allowed-exit checks first.
- **`K1 Q8`:** No cross-user admin control panel, and FocusManager does **not** promise resistance against an administrator using OS powers outside FocusManager.
- **`K1 Q10`:** User-session helper termination is a technical degraded state (backoff relaunch + `helperUnavailable`), never punitive.
- **`K1 Q13`:** Permitted uninstall offers an explicit choice to retain settings vs. full removal and cleans up all applied restrictions in both cases.
- **`K1 Q15`:** Restrictions/policies must affect **only the associated Windows OS session**, excluding machine-wide `HKLM` policies that affect other sessions.
- **`K1 Q16`:** Controlled stop and crash/forced termination must both remove ongoing FocusManager restrictions via independent cleanup (`ADR-0009 D8.2`).

[T099](../../../tasks/T099-research-windows-strict-circumvention-paths.md) evaluated every Windows circumvention path against primary Microsoft documentation (`learn.microsoft.com`; details in [windows-strict-protection.md](../../research/windows-strict-protection.md)) to establish what Windows can support honestly without breaking session isolation or leaving persistent OS lockouts after a crash.

## Decision

Accepted by the owner on 2026-12-16 (R3), with the owner answers OA A5 and A7. Several mechanisms below still have to be verified on the isolated VM by their implementing tasks.

1. **Rely on the `LocalSystem` service boundary (`ADR-0009`) for standard-user resistance; accept `K1 Q8` administrator limits honestly.**
   - If the service route is confirmed (ADR-0009, R1), once [T052](../../../tasks/T052-host-windows-agent-as-service.md) hosts `FocusManager.Agent` as a `LocalSystem` service in Session 0, standard (non-administrator) Windows users are blocked by default OS security descriptors from killing the service process (`PROCESS_TERMINATE`), stopping/deleting the service (`SERVICE_STOP`, `DELETE`), or uninstalling a per-machine package (`Program Files` / `HKLM`, blocked by UAC).
   - FocusManager **will not** attempt unsupported kernel patching or claim tamper resistance against local administrators: `SeDebugPrivilege` bypasses process DACLs, and Protected Process Light (`SERVICE_LAUNCH_PROTECTED_ANTIMALWARE_LIGHT`) is restricted by Microsoft to ELAM-signed anti-malware software.
   - `FocusManager.SessionHelper` and the Tauri UI remain standard user-session processes (`ADR-0009 D3`), so users can kill them; enforcement continues in `FocusManager.Agent` and the helper relaunches with backoff (`K1 Q10`).

2. **Controlled service stop during strict mode (`PROT-001`, `ADR-0009 D8.2`; decided by OA A5, formerly gate `G-STOP-1`).**
   - Always check active strict sessions before permitting a controlled service stop (`T100`).
   - **Decision (OA A5):** A normal machine-wide service stop is rejected while any strict session is active, including an administrator's request. Once no strict session is active, a normal authorized stop and cleanup apply.
   - **Mechanism:** While any user has an active strict session, omit `SERVICE_ACCEPT_STOP` from `SERVICE_STATUS.dwControlsAccepted` (leaving `SERVICE_ACCEPT_SHUTDOWN` enabled so OS shutdown/reboot works cleanly). This causes `ControlService`, `sc stop`, and `services.msc` to fail with `ERROR_INVALID_SERVICE_CONTROL` without touching persistent SCM DACLs (`SetServiceObjectSecurity`), so a service crash leaves **zero** persistent SCM lock (`K1 Q16`).
   - **Honest limits:** Because `FocusManager.Agent` is one machine-wide service (`K1 Q1`), withholding `SERVICE_ACCEPT_STOP` blocks clean `sc stop` for all users/admins on a shared PC, which the owner approved as a narrow shared impact (OA A5), and an administrator can still force-kill the process via `SeDebugPrivilege` (triggering `D8.2` watchdog cleanup if SCM recovery is disabled or exhausted) or use Safe Mode (`K1 Q8`, R3: an accepted limit).

3. **Uninstall protection (`PROT-007`, `K1 Q13`) — website installer guard vs. MSIX limits.**
   - **Rejected:** `ARPNOREMOVE=1` (`NoRemove` in `HKLM\...\Uninstall`) and MSIX `Set-NonRemovableAppsPolicy -Online` are machine-wide OS state that violate `K1 Q15` and create persistent uninstall lockouts if the service crashes before restoring them.
   - **Decision (website channel, `T079`; OA A7):** Keep the `K1 Q13` explicit retain-settings vs. full-removal choice and restriction cleanup on permitted uninstall, and have the website uninstaller check active protection with a live pre-flight IPC check that refuses interactive uninstall while strict mode is active (zero persistent OS state; requires explicit handling so a crashed/broken service never permanently prevents cleanup/uninstall).
   - **Honest limits:** Standard users are already blocked by per-machine UAC; an OS administrator can still bypass the custom uninstaller via direct `msiexec /x` or `sc delete` (`K1 Q8`). MSIX / Microsoft Store packages cannot block removal per-session (`unsupported`; Store service packaging remains tracked in [T080](../../../tasks/T080-verify-microsoft-store-windows-packaging.md)).

4. **System tools & Settings blocking (`PROT-008`) — reject `HKLM`; per-user toggles only as opt-in with proven isolation (OA A7).**
   - **Excluded (`K1 Q15`):** All machine-wide `HKLM` policies (`DisableTaskMgr`, `SettingsPageVisibility`, `DisallowRun`) are rejected.
   - **Baseline:** Do **not** enable `HKCU` registry policies (`DisableTaskMgr`, `SettingsPageVisibility`, `RestrictToPermittedSnapins`, `DisallowRun`) by default. As documented in [windows-strict-protection.md](../../research/windows-strict-protection.md), `DisableTaskMgr` and `RestrictToPermittedSnapins` are per-user-SID (failing same-account multi-session isolation `G-ISO-1`), leave `taskkill`/`PowerShell`/`sc.exe`/Process Explorer open, risk breaking tools after a crash without `D8.2` ledger tracking, and `SettingsPageVisibility` (`PageVisibilityList`) is documented only for Windows Pro/Enterprise/Education/IoT Enterprise (not Windows Home).
   - Under OA A7, Task Manager or individual-settings restrictions are available only as an opt-in and only where isolation is proven. An optional per-user `DisableTaskMgr` (or `SettingsPageVisibility` on supported editions) **must** be opt-in (`PROT-008`), written per-SID via `ADR-0009 D7`, tracked in the `D8.2` incarnation-tagged ledger for crash/stop cleanup (`K1 Q16`), and verified on Windows Home and Pro VMs before leaving `unverified`.

5. **Truthful capability reporting & `PROT-009` warnings (`T100`, `T101`).**
   - `T100` reports the capability identifiers defined in [windows-strict-protection.md §5.1](../../research/windows-strict-protection.md#51-capability-identifiers-and-states) using `supported`, `partial`, `unsupported`, or `unverified`.
   - Until `T052` and any child tasks of `T099` are built and VM-verified, `T100` reports unimplemented/untested paths as `unverified` and impossible OS-admin/MSIX-lock paths as `unsupported`. `T101` surfaces the truthful limitation text from [§5.2](../../research/windows-strict-protection.md#52-truthful-user-visible-prot-009-limitation-wording-inputs-t100-and-t101), always disclosing `K1 Q8` administrator limits. Under OA A7 the real capabilities are disclosed at the initial strict setup and again after material changes.

## Alternatives Considered

| Alternative | Reason Not Chosen |
| --- | --- |
| Machine-wide `HKLM` policies (`DisableTaskMgr`, `SettingsPageVisibility`, `ARPNOREMOVE`, `Set-NonRemovableAppsPolicy`) | Violates `K1 Q15` (affects other users/sessions) and creates sticky machine-wide lockouts if cleanup fails. |
| Modifying service DACL (`SetServiceObjectSecurity` removing `SERVICE_STOP` / `DELETE` from Administrators) | Persistent in SCM registry across crashes; bypassable by admins (`WRITE_DAC` / `TakeOwnership` / `SeDebugPrivilege`); strictly worse than ephemeral in-memory `SERVICE_ACCEPT_STOP` omission. |
| Protected Process Light (`SERVICE_LAUNCH_PROTECTED_ANTIMALWARE_LIGHT`) | Platform-restricted to ELAM-signed anti-malware drivers/services (`[MS-PPL]`); legally and technically unavailable to FocusManager. |
| Blocking `taskmgr.exe` / `mmc.exe` / `cmd.exe` via `AppEnforcer` (`WIN-004`) | Violates `L6` **Protected System Components** safety boundaries and `K1 Q10` (risks breaking OS recovery/administration and punitive shell locks without solving `K1 Q8`). |
| Kernel-mode process/registry minifilter driver | Disproportionate complexity, driver-signing/WHQL cost, BSOD risk, and outside `ADR-0009` user-mode service architecture. |

## Consequences

### Easier
- `T100` and `T101` have exact capability identifiers, honest `unverified`/`unsupported` baseline states, and concrete `PROT-009` warning inputs without waiting on new OS mechanisms.
- Crash recovery (`K1 Q16`) avoids brittle SCM DACL or `HKLM` uninstall lockouts because recommended strict guards are either OS-default (`LocalSystem` vs. standard user) or in-memory/live-check (`SERVICE_ACCEPT_STOP`, uninstaller IPC check).

### Harder
- Strict mode on Windows cannot honestly promise protection against a local administrator using built-in OS tools (`K1 Q8`) or against Microsoft Store / MSIX removal (`T080`).
- Even partial strict guards (`SERVICE_ACCEPT_STOP`, custom uninstaller check, optional `HKCU` `DisableTaskMgr`) introduce multi-user or multi-session trade-offs (`G-STOP-1`, `G-ISO-1`), which the owner answered with OA A5 (stop refusal while any strict session is active), OA A7 (opt-in with proven isolation) and R1 (`G-ISO-1`, option A).

### Child tasks of T099 (IDs assigned when created)

Per [T034](../../../tasks/T034-plan-protection-levels.md) and [T099](../../../tasks/T099-research-windows-strict-circumvention-paths.md), these bounded implementation scopes become child tasks of T099. Their IDs are assigned when each task is created; this ADR reserves none (the numbers T116–T119 belong to other, existing tasks). They are not `ready` until they are created through the task process. Items 1 and 2 assume the ADR-0009 service route (R1); if T157 selects a no-service approach, they are re-planned.

| Child scope | Bounded scope | Prerequisites | Gated by |
| --- | --- | --- | --- |
| 1 | **Ephemeral `SERVICE_ACCEPT_STOP` guard during active strict sessions** — omit `SERVICE_ACCEPT_STOP` in `FocusManager.Agent` `SetServiceStatus` while any strict session is active (keeping `SERVICE_ACCEPT_SHUTDOWN`), update `T100` capability `windows.strict.controlledServiceStop` from `unverified` to `partial`, and verify `sc stop` / `services.msc` refusal + crash/shutdown recovery on Windows VM. | `T052`, `T100` | Decision OA A5 (made); R1 service route |
| 2 | **Custom website-channel uninstaller strict-mode pre-flight guard** — query `FocusManager.Agent` active strict status in the website uninstaller (`T079`) with safe fallback if the service is stopped/uninstalled after crash (`K1 Q13` cleanup preserved), update `windows.strict.installerUninstallGuard` to `partial`, and verify both `K1 Q13` retain/remove paths on Windows VM. | `T052`, `T079`, `T100` | Decision OA A7 (made); R1 service route |
| 3 (optional, opt-in only) | **Optional per-SID `HKCU` `DisableTaskMgr` / `SettingsPageVisibility` with `D8.2` ledger cleanup** — verify standard-user ACLs on `HKEY_USERS\<SID>\Software\Microsoft\Windows\CurrentVersion\Policies` and Windows Home vs. Pro behavior on VMs; if viable, implement opt-in `PROT-008` policy writing through the `ADR-0009 D7/D8.2` durable ledger + `CleanupWatchdog`, updating `windows.strict.taskManagerUiBlock` / `windows.strict.settingsPagesBlock`. | `T048`, `T050`, `T052`, `T100` | OA A7: only where isolation is proven; `G-ISO-1` option A (R1) |
| 4 (only if item 3 splits) | Splits `SettingsPageVisibility` edition-gated verification and implementation from `DisableTaskMgr` if both are selected and one-session scoping requires separation. | Same as item 3 | Same as item 3 |
