---
id: T059
title: Research an optional Windows account switching restriction
milestone: M7
status: done
depends_on: ["T034"]
area: ["tasks/T059-research-optional-windows-account-switch-restriction.md"]
---

# T059 — Research an optional Windows account switching restriction

## Goal

Determine whether an opt-in restriction against switching Windows accounts can meet the owner's protection and session-isolation requirements, then define a bounded implementation proposal or honest limitation.

## Sources

- [Owner decision K1 Q3](../docs/spec/decisions.md#k1-windows-service-and-session-behavior).
- [L1 owner answers](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection): separate optional setting; emergency exit removes the restriction with the session’s other restrictions.
- [PROT-012](../docs/spec/protection.md#prot-012-optional-windows-account-switch-restriction), [T034](T034-plan-protection-levels.md), [Windows requirements](../docs/spec/platforms/windows.md).

## Scope

In scope: compare supported Windows mechanisms and their privilege, scope and recovery behavior. Distinguish hiding a switching UI from actually preventing a switch; check lock/unlock, logoff, reboot, Remote Desktop, secondary account login and emergencies. A machine-wide switch policy may violate K1 Q15 and cannot be chosen silently. Define user consent, enabling/disabling of the separate setting, interaction with protection-level exit
and restoration after stop/crash before proposing implementation. Emergency exit must remove the
session’s account-switch restriction with its other restrictions; preserve other active sessions’ controls.

Out of scope: applying policies to this machine, production code, unsupported system patching, claiming complete protection from OS administrators, imposing the option on other users, or Linux work. Any active prototype must be a separately defined ready task in an isolated Windows environment.

## Acceptance Criteria

1. Primary-source evidence identifies mechanisms and precisely states each one's actual scope/bypasses/privileges and session-isolation consequences.
2. A reviewable option defines consent, exit/emergency/recovery and restoration requirements, with concrete tests or explicit feasibility limits.
3. Any unavoidable impact on other users/sessions or missing product setting is returned to the owner; no mechanism is marked supported without evidence.
4. T034 coverage and resulting bounded child tasks/ADR are linked, and implementation remains gated by accepted design/decisions.

## Checks

- Inspect current supported Windows documentation and K1/PROT-012 for contradictions.
- Review the proposal, sources, links, task dependencies and `git diff --check`.
- Record unavailable prototype commands honestly; this research task has no prescribed existing switching-test command.

## Open Questions

Exact supported OS/session scope, protection-level availability and mechanism feasibility are unresolved. The owner approved an optional capability, not a machine-wide policy or a guarantee that it can be implemented under the isolation requirement.

## Result

**Documentation assessment complete; no qualifying mechanism established.** The
Microsoft material reviewed does not document a control for an ordinary Windows desktop that
lets FocusManager prevent account switching during exactly one consenting user's OS session.
This is a finding about the documented mechanisms below, not proof that no conceivable
mechanism exists. Recommend keeping the option unavailable and retaining account switching
as the accepted protection boundary. That recommendation is not a new owner decision and
does not change PROT-012 or select protection levels.

### Mechanism comparison

| Documented mechanism | What it covers | Why it does not qualify |
| --- | --- | --- |
| [WindowsLogon: HideFastUserSwitching](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-windowslogon#hidefastuserswitching) | Device-scoped administrative policy, explicitly not user-scoped. Microsoft lists the Windows sign-in UI, Start and Task Manager as the affected entry points. The edition table lists Pro, Enterprise, Education and IoT Enterprise/LTSC, starting with Windows 10 version 1703. | The [Start policy overview](https://learn.microsoft.com/en-us/windows/configuration/start/policy-settings#hide-entry-points-for-fast-user-switching) describes the effect on normal simultaneous sign-in through Fast User Switching. This is not a documented authentication prohibition for every kind of sign-in, nor a restriction belonging to one OS session. Even that documented UI effect is too broad for K1 Q15. |
| [Start: HideSwitchAccount](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-start#hideswitchaccount) | A device-scoped administrative policy for the account tile in Start only. | Hiding a Start menu item is not preventing a switch or proving isolation. No per-session applicability or emergency cleanup guarantee is documented. |
| [Assigned Access](https://learn.microsoft.com/en-us/windows/configuration/assigned-access/#system-requirements) and [account assignments](https://learn.microsoft.com/en-us/windows/configuration/assigned-access/configuration-file#configs) | An administrator-configured kiosk or restricted experience associated with a standard account or group at sign-in. Microsoft documents console sign-in for the kiosk experience rather than Remote Desktop. | Account-targeted is not OS-session-targeted. It is not a temporary switch-only option for an ordinary desktop, and the documentation does not establish independent behavior for concurrent sessions of the same account. |
| [Windows credential providers](https://learn.microsoft.com/en-us/windows/win32/secauthn/credential-providers-in-windows#custom-credential-providers) and [system sign-in recovery guidance](https://learn.microsoft.com/en-us/windows/win32/secauthn/credential-providers-in-windows#system-credential-providers) | Device-integrated credential collection. Microsoft distinguishes it from OS authentication enforcement and recommends retaining system credentials for recovery. | No documented session-local switch veto. Treating sign-in UI customization as enforcement would cross the recovery boundary without satisfying the isolation requirement. |
| [Session change notifications](https://learn.microsoft.com/en-us/windows/win32/api/wtsapi32/nf-wtsapi32-wtsregistersessionnotification) and [event meanings](https://learn.microsoft.com/en-us/windows/win32/termserv/wm-wtssession-change) | A desktop application can be notified of changes involving its own OS session. Windows distinguishes console and remote connection changes, logon/logoff, and lock/unlock. | Observation is not authorization or a veto. A disconnection or lock is not, by itself, evidence that protection was violated. |
| [Logon user rights](https://learn.microsoft.com/en-us/windows/security/threat-protection/security-policy-settings/user-rights-assignment) and [console logon scope](https://learn.microsoft.com/en-us/previous-versions/windows/it-pro/windows-10/security/threat-protection/security-policy-settings/deny-log-on-locally) | Administrative device-level rights granted to or withheld from accounts or groups. Console and remote-interactive logon rights are distinct. | These rights affect whether accounts can sign in; they are not attached to the originating FocusManager session. They cannot establish switch-only behavior or safe removal for one session while preserving unrelated access. |

The cited platform capability and edition tables are documentation facts, not an observed
FocusManager compatibility result on Windows 10 22H2 or Windows 11. Microsoft distinguishes
[locking, signing out, and switching users](https://support.microsoft.com/en-us/accounts-billing/security/user-account-access-in-windows).
It also documents [separate Remote Desktop session identities](https://learn.microsoft.com/en-us/windows/win32/termserv/terminal-services-sessions).
Nothing reviewed establishes how a qualifying FocusManager restriction would remain isolated
through these distinct events or a reboot. None of the candidates is suitable for a
prototype under the present boundary.

### Acceptance and recovery boundary

1. **Documentation compared.** The table distinguishes visibility, observation, authentication
   and account/device scope. It establishes no supported mechanism and no exception to K1
   Q15 or A7. No ordinary focus session acquires a device-wide or per-account sign-in policy.
2. **Feasibility limit recorded; implementation not proposed.** A future proposal, if evidence
   changes, would need separate opt-in for the affected user and OS session, truthful indication
   of available scope, and proof that controlled end or authorized emergency exit releases
   that session's switch restriction alongside its other restrictions without changing any
   other session. Allowed stop, a crash or forced termination must not strand controls.
   Verified recovery may restore only an eligible session's own restrictions. Lock/unlock,
   sign-out, reboot, a second local account, concurrent sessions of the same account, Remote
   Desktop and independent emergency recovery are separate acceptance cases for an approved,
   isolated check, not tests performed here.
3. **Limitation reported.** The orchestrator informed the owner on 2026-12-17 at 04:39 Bratislava time: current
   documentation only supports broader controls or UI/observation behavior, not the requested
   isolated feature. Leave it unavailable unless the owner revisits the product constraint or
   documented platform support changes. Do not select a wider scope as a fallback.
4. **Planning linkage retained.** [T034](T034-plan-protection-levels.md) already assigns the
   PROT-012 feasibility question to T059. The negative result does not warrant an
   enforcement ADR or a child implementation task. Existing protection and recovery
   requirements remain unchanged. Any implementation stays gated by separately approved
   design and sufficient evidence.

**Verification scope:** Compared Microsoft primary documentation with T034, K1 Q3/Q15/Q16,
L1, A7 and PROT-012. No Windows settings, permissions, policies, accounts or live sessions
were changed. No build, command to test account switching, VM test or prototype was run.

**Delegated research acceptance (2026-12-17).** The integration agent provisionally accepted
this negative finding under [S12](../docs/spec/decisions.md#s12-delegated-task-acceptance-and-reporting)
after independent review of `3d6af95` and confirmed delivery of the limitation. No implementation,
owner waiver, or deployment is implied. New platform evidence or an owner change would require reassessment.
