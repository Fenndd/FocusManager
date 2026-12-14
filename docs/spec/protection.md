# Protection against circumvention (PROT)

Current owner decisions: [2026-12-14](decisions.md#ob-protection).

Levels of protection against the user removing their own blocking (decisions F1–F6, I5).
The level and its parameters are configured in the profile in advance (PRF-003).

### PROT-001 Four protection levels
For each profile, the user chooses a protection level (decision F1):
1. **Normal** — the session can be ended at any time.
2. **With friction** — a task must be completed before ending the session (PROT-002).
3. **Password** — the session can be ended with a code or deliberate recovery (PROT-003).
4. **Strict** — the session cannot be ended before its scheduled end, except through emergency exit (PROT-004, PROT-005).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: on iOS, the strict level can be bypassed through Settings (PROT-009).
Owner decision [K1 Q10](decisions.md#k1-windows-service-and-session-behavior), 2026-11-18: helper termination
is a degraded technical state, with recovery/retry and truthful capability status. Do not infer malicious
intent or add punitive reactions. Stronger behavior requires a separate owner decision.

Controlled service stop requires the applicable allowed-exit check before stopping. Once stopped, ongoing
restrictions are removed; independent cleanup must also handle crashes/forced termination (K1 Q16; proposed protocol and gate `G-STOP-1` in [ADR-0009 D8.2](../architecture/decisions/0009-windows-service-and-user-session-boundary.md#d82-controlled-stop-ui-close-and-crashforced-termination-independent-cleanup-protocol-k1-q4-k1-q16)).
This does not silently authorize an otherwise-forbidden controlled stop during a strict session.

### PROT-002 Friction
The task required before ending a session is configured in advance: a pause of N seconds and/or entering a specified phrase.
These two task types are sufficient; no additional task type is required ([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)).
Owner clarification (2026-11-18): exit waiting progresses only while the **FocusManager waiting screen
is visible**. An illuminated device display alone is insufficient. Hidden, closed or minimized waiting UI,
device lock and display-off states pause the countdown. Returning to the visible waiting screen resumes
the accumulated wait; hidden time does not count and pausing does not reset the elapsed visible time.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
B2. Users choose wait, phrase or both. Default wait 30 seconds, range 5 seconds to 30 minutes. When combined, type after waiting. Maximum 200 characters, case-insensitive, ignore surrounding spaces and disallow paste in the normal phrase challenge.
B3. Count only focused visible waiting time, including focused split-screen. Pause on loss of focus, hide, close, minimize, lock or display off. Persist accrued time through restarts until explicit cancellation or session end. Applies to emergency waits too.

### PROT-003 Password
Use a configured code for normal early exit. A deliberate recovery path must remain available.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: the “partner holds the code” option is deferred (PROT-011).
[B4.1](decisions.md#p1-protection-and-calendar). Support 4–12 digit codes and text passwords with local device verification. No penalties, delays or lockouts for incorrect entries. A correct code exits immediately.
Offline recovery is mandatory and cannot be disabled. Wait 1–30 visible minutes (default five, B3), then manually enter a required phrase without paste. This recovery applies to password protection, not strict exit.

### PROT-004 Strict level
While a strict-level session is active:
- the session cannot be ended early (except under PROT-005);
- profile rules and the protection level cannot be changed;
- uninstall checks apply where supported and enabled (PROT-007).
- optional settings controls require proven platform support and isolation (PROT-008).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
B5. Strict sessions require a finite deadline even for network/location triggers or when emergency exit is disabled.

### PROT-005 Emergency exit
The strict level has a **limited** emergency exit: no more than N times per period, with a delay of M minutes.
Parameters are configured in advance (decision F2).

- Emergency exit is **enabled** by default.
- It can be **disabled entirely** — this is an option when choosing the strict level.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: emergency exit through a partner is deferred (PROT-011).
Owner-approved defaults ([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)): **once per day**, after a **5-minute wait**.
The exit-wait visibility/pause rule in PROT-002 applies to this waiting screen as well.
These replace the earlier weekly/10-minute proposal. Emergency exit removes the session’s
restrictions, including any enabled account-switch restriction (PROT-012); other active sessions
retain their restrictions under SM-004.
B6. One shared emergency allowance per OS user per device across profiles. Default one per day after five visible minutes. Configure 1–10 uses per day or week, wait 1–60 minutes or disable in advance. Weekly reset Monday. Charge only on successful exit, never cancellation. End only the selected session. C9 controls the device calendar.
C9 overrides the earlier anti-reset proposal. Use midnight on the device (phone clock on Android). Reconcile counters by device date, including on clock rollback. Moving from an exhausted Monday to Tuesday and back restores Monday’s consumed allowance. No cross-device live control or requirement for a phone connection.
B7. Recover from a protected local backup where possible. If data is lost, lift affected restrictions and report loss. Do not invent a session, require a server or silently drop unrelated restrictions.

### PROT-006 Weakening protection
B1 supersedes live edits in SM-005 and PRF-005. Every active profile is read-only at every level, including strengthening, changing triggers, deletion and remote replacement. End its session first. Pending sync cannot change active enforcement. C2 session actions do not edit the profile.
A session-only extension does not edit the profile. See TRG-001 for early end and pause checks.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred

### PROT-007 Uninstall protection
Apply the strict uninstall check where proven feasible, including the website installer preflight,
with explicit user consent (F3). Disclose unsupported paths.

Platforms: Android — `unsupported` under Google Play `K2` boundaries ([T030](../../tasks/T030-research-android-advanced-capabilities.md) / proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md); awaiting owner confirmation under `P8`) · Windows — research (agent as a service, WIN-010, [T099](../../tasks/T099-research-windows-strict-circumvention-paths.md)) · Linux — research · iOS — deferred (`denyAppRemoval`, unreliable)

Android clarification ([K2](decisions.md#k2-android-protection-and-validation)): the owner accepts truthful
strict-mode limitations for the Google Play self-control model. Do not promise prevention of uninstall or
disabling without compliant technical evidence; Accessibility is not blanket authorization for that purpose.
This supersedes any earlier unconditional Android mechanism claim, not the user's right to end a permitted session.

### PROT-008 Blocking system settings
Optional restrictions may cover individual settings pages where verified and explicitly enabled.
Only those screens are blocked, rather than all of Settings. The option can be enabled or disabled (decision F4).

Historical Android candidates included Accessibility, application settings and time settings.

Android constraint (K2, 2026-11-18): the listed settings are historical target inputs for feasibility research,
not permission to use a prohibited anti-disable mechanism. Apply only policy-compliant, verified capabilities,
disclose limitations and do not exempt or block all Settings/Play Store/installer indiscriminately.

Platforms: Android — `unsupported` for Play-compliant consumer self-control ([T030](../../tasks/T030-research-android-advanced-capabilities.md) / proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md); awaiting owner confirmation under `P8`) · Windows — research (Task Manager, services, [T099](../../tasks/T099-research-windows-strict-circumvention-paths.md)) · Linux — research · iOS — n/a

### PROT-009 Warning about possible circumvention
If protection can be disabled on a platform by bypassing the application (on iOS — revoking Screen Time
access in Settings), the user is warned about this in advance in the UI (decision F5).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: notifying a partner about circumvention is deferred (PROT-011).
A7. Protect the service from ordinary users and check active protection in the website uninstaller. Task Manager or individual settings restrictions require opt-in and proven isolation. No machine-wide restrictive policies. Account switching remains a separate optional T059 study. Disclose real capabilities at initial strict setup and after material changes.
D5. Enforce in-app protection, monitor permissions, recover where supported and disclose limitations. Consumer builds must not promise uninstall prevention or control of system settings where unsupported.

### PROT-010 Time that cannot be adjusted
Session and emergency exit timers use time that the user cannot adjust:
changing the system clock does not shorten a session (decision F6).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Elapsed timers follow TRG-001. Visible waits follow PROT-002. Device calendar counters follow TRG-003.

### PROT-011 Accountability partner
**Deferred by the owner (2026-11-16).** A partner (friend, parent) holds the unlock code, can
authorize emergency exit, and receives a notification when protection is bypassed. The way to communicate with the partner is undecided —
this determines whether a cloud server is needed.

Platforms: Android — deferred · Windows — deferred · Linux — deferred · iOS — deferred

### PROT-012 Optional Windows account switch restriction
Switching to another Windows account is an accepted protection boundary. A user may opt in to an additional
restriction against switching accounts during a protected session (K1 Q3). It is a separate optional
setting ([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)); emergency exit removes this restriction together with the session’s other restrictions.
The mechanism must respect the
session-isolation requirement in WIN-003/WIN-005; do not silently apply a machine-wide policy affecting others.

Platforms: Android — n/a · Windows — research · Linux — n/a · iOS — n/a
Note: [T059](../../tasks/T059-research-optional-windows-account-switch-restriction.md) owns feasibility,
consent, emergency/recovery semantics and bounded implementation planning under T034. No switch policy was
changed or implementation accepted by recording the feature.
> ❓ Question: which protection levels and supported Windows environments can provide the option while preserving isolation? Report unavailable capabilities rather than claiming an unverified guarantee.
