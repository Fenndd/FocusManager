# Protection against circumvention (PROT)

Levels of protection against the user removing their own blocking (decisions F1–F6, I5).
The level and its parameters are configured in the profile in advance (PRF-003).

### PROT-001 Four protection levels
For each profile, the user chooses a protection level (decision F1):
1. **Normal** — the session can be ended at any time.
2. **With friction** — a task must be completed before ending the session (PROT-002).
3. **Password** — the session can be ended only with a code (PROT-003).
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
> ❓ Question (T034/P3): (a) What are the default and the allowed range of the pause N? (b) When both a pause and a phrase are configured, must both be completed, and may the phrase be typed while the pause is running? (c) How is the phrase compared (exact, case-sensitive, surrounding spaces trimmed), may it be pasted, and what length limit applies?
> ❓ Question (T034/P4): (a) Is a waiting screen that is open but covered by another window, or not focused, "visible" on desktop; likewise split-screen, picture-in-picture or a screen-pinned state on Android? The owner clarification names hidden, closed or minimized, device lock and display-off. (b) Does accumulated wait survive closing the application, a service or application restart, or a reboot, and for how long may an incomplete wait be resumed? These answers also apply to the emergency-exit wait (PROT-005).

### PROT-003 Password
A session ends only after entering a code that the user set when configuring the profile.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: the “partner holds the code” option is deferred (PROT-011).
> ❓ Question (T034/P2): (a) What constraints apply to the code (minimum length, allowed characters)? (b) What happens if the user forgets the code, especially for a session with no scheduled end: is there no recovery until the session ends by its own schedule, or is another path intended? (c) Should repeated wrong entries be throttled or locked out, and for how long? (d) Profiles synchronize across devices (PRF-006): may a salted hash of the code be stored in the account's cloud profile, or must the code verifier stay on the device where it was set?

### PROT-004 Strict level
While a strict-level session is active:
- the session cannot be ended early (except under PROT-005);
- profile rules and the protection level cannot be changed;
- FocusManager cannot be uninstalled (PROT-007);
- selected system settings screens that can disable protection are blocked (PROT-008).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T034/P5): may a strict session be started without a scheduled end (a manual session with no timer, TRG-001), so that only emergency exit can end it? If not, should the UI require an end time or duration for the strict level, and what happens when emergency exit is disabled and the only remaining exit is the end time? Sessions defined by a network or location condition have no scheduled end either (`TRG-Q7`, `TRG-Q12` in [triggers.md](triggers.md)); the answer should cover them.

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
> ❓ Question: define the daily reset/time-zone rule and whether the allowance is shared between profiles, sessions or devices before implementation; these details are not specified by “once per day”.
> ❓ Question (T034/P6): in addition to the question above, (a) when is an emergency exit counted as used: when requested, when the wait starts, or only when the wait completes and the session ends, and does cancelling or abandoning the wait consume it? (b) What ranges may the user configure for the number of uses, the period (the profile schema allows day or week) and the wait? (c) Is lowering the allowance or disabling emergency exit before a session a protected change after the session has started (see PROT-006)? These answers gate the emergency-exit implementation tasks.
> ❓ Question (T034/P9): the emergency-exit allowance and active-session records live in local storage (L2). Deleting application data, the database, or reinstalling could reset the allowance or remove a session's protection. Is this an accepted limitation that PROT-009 discloses, or should a missing or unreadable record be treated as an exhausted allowance and an active protected session until the platform can prove otherwise? This also decides how a lost record is handled by the persistence tasks.

### PROT-006 Weakening protection
Lowering the protection level or changing protection parameters for a profile with an active session requires
passing the current level's check (friction task, code); at the strict level, this is impossible until the session ends.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T034/P1): (a) SM-005 allows live rule edits except at the strict level, while this requirement names only the protection level and parameters. Do edits that loosen an active profile's restrictions (adding allowed items, removing blocked items, deleting the profile, removing or disabling a way to start it, which is also asked as `TRG-Q11` in [triggers.md](triggers.md)) also require the current level's check at the friction and password levels? Otherwise a code-protected session can be weakened by editing lists. (b) Is strengthening (a higher level or stricter parameters) allowed without a check? (c) Does a protection or rule change made on another signed-in device (synchronized, latest change wins, L2) apply to a session already active on this device, or does that session keep the protection and rules it started with until it ends?

### PROT-007 Uninstall protection
At the strict level, FocusManager cannot be uninstalled until the session ends. This is enabled only with the user's
explicit consent (decision F3).

Platforms: Android — `unsupported` under Google Play `K2` boundaries ([T030](../../tasks/T030-research-android-advanced-capabilities.md) / proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md); awaiting owner confirmation under `P8`) · Windows — research (agent as a service, WIN-010, [T099](../../tasks/T099-research-windows-strict-circumvention-paths.md)) · Linux — research · iOS — deferred (`denyAppRemoval`, unreliable)

Android clarification ([K2](decisions.md#k2-android-protection-and-validation)): the owner accepts truthful
strict-mode limitations for the Google Play self-control model. Do not promise prevention of uninstall or
disabling without compliant technical evidence; Accessibility is not blanket authorization for that purpose.
This supersedes any earlier unconditional Android mechanism claim, not the user's right to end a permitted session.

### PROT-008 Blocking system settings
At the strict level, individual system settings screens that disable protection can be blocked.
Only those screens are blocked, rather than all of Settings. The option can be enabled or disabled (decision F4).

Android defaults: accessibility settings, FocusManager's page in the application list,
date and time settings.

Android constraint (K2, 2026-11-18): the listed settings are historical target inputs for feasibility research,
not permission to use a prohibited anti-disable mechanism. Apply only policy-compliant, verified capabilities,
disclose limitations and do not exempt or block all Settings/Play Store/installer indiscriminately.

Platforms: Android — `unsupported` for Play-compliant consumer self-control ([T030](../../tasks/T030-research-android-advanced-capabilities.md) / proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md); awaiting owner confirmation under `P8`) · Windows — research (Task Manager, services, [T099](../../tasks/T099-research-windows-strict-circumvention-paths.md)) · Linux — research · iOS — n/a

### PROT-009 Warning about possible circumvention
If protection can be disabled on a platform by bypassing the application (on iOS — revoking Screen Time
access in Settings), the user is warned about this in advance in the UI (decision F5).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: notifying a partner about circumvention is deferred (PROT-011).
> ❓ Question (T034/P8, updated with T099 Windows evidence): which circumvention paths must strict mode cover on Windows and Android (for example uninstall, Task Manager, service stop, the settings screens in PROT-008), is partial protection acceptable if each limitation is disclosed truthfully, and must the user acknowledge the warning when choosing strict mode, when starting a strict session, or both? For Windows ([T099](../../tasks/T099-research-windows-strict-circumvention-paths.md), proposed [ADR-0013](../architecture/decisions/0013-windows-strict-circumvention-limits.md)), confirm: (a) whether withholding `SERVICE_ACCEPT_STOP` on the machine-wide service during one user's strict session (affecting `sc stop` / `services.msc` for other users/admins, `G-STOP-1`) and a machine-wide custom-uninstaller pre-flight check (`T079`, website channel only; MSIX/Store removal and admin OS powers under `K1 Q8` remain unsupported) are acceptable, (b) whether opt-in per-user `HKCU` policies (`DisableTaskMgr`, edition-limited `SettingsPageVisibility`) should be built despite `G-ISO-1` same-account multi-session sharing and CLI bypasses (`taskkill`, PowerShell, `appwiz.cpl`), and (c) confirming machine-wide `HKLM` policies (`DisableTaskMgr`, `HKLM` `SettingsPageVisibility`, `ARPNOREMOVE`, `Set-NonRemovableAppsPolicy`) remain excluded under `K1 Q15`. Android evidence comes from [T030](../../tasks/T030-research-android-advanced-capabilities.md) / proposed [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md) under `K2`, confirming Google Play Accessibility and Device Abuse policies + Android OS mechanisms make `PROT-007` (anti-uninstall/anti-disable) and `PROT-008` (granular Settings suppression) `unsupported` for consumer Play builds (`T103` enforces truthful `PROT-009` warnings); confirm classifying Android `PROT-007` and `PROT-008` as `unsupported`.

### PROT-010 Time that cannot be adjusted
Session and emergency exit timers use time that the user cannot adjust:
changing the system clock does not shorten a session (decision F6).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
> ❓ Question (T034/P7): the powered-off, reboot and suspend behavior of protected timers is asked once, as `TRG-Q1` in [triggers.md](triggers.md), and gates the clock owned by T088. Confirm that the same answer also applies to the emergency-exit wait and to the allowance period, or state how they differ; the daily reset instant is asked as `TRG-Q3` and must stay consistent with the PROT-005 question.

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
