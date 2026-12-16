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

## Shared protection decisions and challenges (T096)

Platform-independent behavior implemented in `FocusManager.Core` (`Protection/Levels`, `Protection/Challenges`) and checked by
[`test-vectors/protection-policy.json`](../../test-vectors/protection-policy.json). It applies the owner answers
[OB B1–B5, B7](decisions.md#ob-protection), [C2](decisions.md#oc-triggers) and [P1 B4.1](decisions.md#p1-protection-and-calendar);
it adds no product behavior. Hosting, persistence, emergency exit (PROT-005) and UI belong to other tasks.

### PROT-T1 Decision by level and action

What a protected action requires, by the level of the session it affects (PROT-001, PROT-004, C2):

| Action | Normal | Friction | Password | Strict |
| --- | --- | --- | --- | --- |
| End the session early | allowed | friction challenge | code or recovery | denied |
| Pause the timer | allowed | friction challenge | code or recovery | denied |
| Shorten the timer | allowed | friction challenge | code or recovery | denied |
| Extend the timer | allowed | explicit confirmation | explicit confirmation | explicit confirmation |
| Controlled service stop | allowed | friction challenge | code or recovery | denied while the session is active (A5) |
| Edit the active profile (any change, deletion, remote replacement) | denied | denied | denied | denied |

- The challenge "friction challenge" is the pause and/or phrase configured for the profile (PROT-002); "code or recovery" is
  PROT-003. Neither is a profile edit. An authorized shortening still leaves at least one minute on the timer (C2, T088).
- A service stop that would end several sessions needs the check of every distinct level among them and is denied if any session is
  strict. With no active session it needs no check. Emergency exit is a separate path (PROT-005, T097).
- A strict session must have a finite deadline (B5): starting a strict session without one is denied. Whether a strict session may lack
  a scheduled end never changes the table above.
- B1: the profile of an active session is read-only at every level, including strengthening. The decision returns the same denial for
  every kind of change; the way to change the profile is to end the session first, which needs the early-end check of its level. This
  decision complements the storage guard (`ActiveProfileEditGuard`) and does not replace it.
- Classification of a configuration change (informational, for warnings and sync review): a change **weakens** protection when it lowers
  the level or lowers a parameter of the effective level (shorter friction wait, removed required phrase, emergency exit enabled,
  more or faster emergency exits, uninstall consent or settings blocking or account-switch restriction turned off); it **strengthens**
  when it does the opposite; a mix of both is **mixed**. Changing only the phrase text or the stored code is neither. Parameters of a
  level that is not the effective level are ignored. The classification gates nothing for an inactive profile (PRF-003).

### PROT-T2 Friction and recovery waits

- Valid friction configuration (B2): a wait of 0 (no wait) or 5 seconds to 30 minutes, and/or a phrase of 1 to 200 characters after
  trimming. A configuration with neither is invalid.
- The wait credits only protected-clock time (T088 `IProtectedClock`, monotonic reading; the wall clock never counts). The host reports
  the state of the waiting screen: visible and focused, hidden (closed, minimized, not focused), device locked, or display off. A
  "visible" report vouches for the following **freshness window** (default 5 seconds) only; the credited time of an evaluation is the
  overlap of the elapsed monotonic interval with that window. Therefore hidden, locked, display-off and stale periods credit nothing,
  the credited amount is kept (B3), frequent or forged reports cannot credit more than the real elapsed time, and a forward jump of the
  monotonic reading credits at most one window. A new boot, a monotonic reading that goes backward or a clock without a monotonic
  source credits nothing for that gap.
- The accrued time can be saved and restored (B3: it persists through restarts until explicit cancellation or session end). After a
  restore nothing is vouched for: crediting resumes with the next fresh "visible" report, and the time while the process was down is
  not credited. A missing or damaged saved value restores to zero credit (B7: the wait simply starts again).
- The phrase is accepted only after the wait is complete (B2), is compared ignoring case and surrounding spaces, and is rejected when
  pasted. A wrong phrase has no penalty and may be retried. Completion needs every configured task.
- Recovery (PROT-003, B4.1) uses the same wait and phrase rules with a wait of 1 to 30 minutes (default 5) and a required phrase. It
  cannot be disabled and applies to the password level only.

### PROT-T3 Code storage and verification

- Accepted codes (B4.1): numeric codes of 4 to 12 digits, and text passwords (their length rule is provisional, see the question below). A code is verified locally and never stored in plain
  text. Wrong entries have no penalty, delay or lockout; the verifier keeps no attempt state. A correct code exits immediately.
- Stored form: `hashAlgorithm` is `pbkdf2-sha256`; `salt` is the standard Base64 of a random per-code salt (16 bytes); `codeHash` is
  `pbkdf2-sha256$v1$i=<iterations>$<Base64 of the derived key>` so the schema is unchanged. The key is derived with PBKDF2 using
  HMAC-SHA-256 over the UTF-8 bytes of the code and has the length of the stored key (32 bytes when created); new codes use 600000
  iterations; verification accepts 1 to 10000000. Comparison is fixed-time.
- Verification results: match, mismatch, unsupported algorithm (any other `hashAlgorithm`, including the schema's `argon2id` and
  `scrypt`, which are not implemented), malformed stored value (the host then offers recovery). The result, its diagnostics and every
  exception never contain the entered code.

> ❓ Question (T096): the lengths of text passwords are not specified (B4.1 gives 4–12 only for numeric codes). Implemented provisionally:
> a text password only needs to be non-empty, and an entry made only of digits must have 4–12 digits. Should text passwords have a
> minimum or maximum length, and may a password of 13 or more digits be used?
> ❓ Question (T096): which phrase does recovery require (B4.1 says only a "required phrase" entered manually)? The challenge takes
> the phrase from the caller: a fixed localized sentence, a phrase chosen at password setup, or a generated one. Also, the profile
> schema has no field for the recovery wait (1–30 minutes, default five); until one exists, hosts use the default.
> ❓ Question (T096): the profile schema allows `waitSeconds` up to 3600, but B2 limits the friction wait to 30 minutes. The shared
> validator follows B2; the schema maximum is owned by T021.

## Shared strict-level emergency exit (T097)

Platform-independent behavior implemented in `FocusManager.Core` (`Protection/Emergency`) and checked by
[`test-vectors/emergency-exit.json`](../../test-vectors/emergency-exit.json). It applies the owner answers
[L1](decisions.md#l1-profiles-default-exceptions-and-protection), [OB B3 and B6](decisions.md#ob-protection), and
[OC C9](decisions.md#oc-triggers) to [PROT-005](#prot-005-emergency-exit); persistence (T098), IPC, Windows/Android
enforcement and UI belong to other tasks.

### PROT-T4 Emergency exit allowance and validation

- Defaults (L1): `enabled = true`, `1` use per `day`, `5` visible minutes (`delayMinutes = 5`).
- Valid configuration (B6): `maxUsesPerPeriod` from `1` to `10` inclusive, `period` equal to `day` or `week` (weekly
  reset on Monday), and `delayMinutes` from `1` to `60` inclusive, or `enabled = false` in advance.
- Shared ledger by device date (B6, C9): one allowance ledger per OS user per device is shared across profiles and
  sessions. Each successful emergency exit increments the count for the current device local calendar date (`DateOnly`)
  at grant time.
  - For `day`, usage in the current period is the count recorded for today's device date.
  - For `week`, usage in the current period is the sum of counts recorded across the Monday–Sunday calendar week
    (`DayOfWeek.Monday` through `DayOfWeek.Sunday`) containing today's device date.
  - Crossing midnight (or Monday 00:00 for `week`) starts a fresh period count; rolling the device clock back to a
    previously consumed date or week restores that date's or week's recorded consumption (C9).
  - Determining the period requires a wall-clock source (`ProtectedTimeSources.WallClock`) and the device local
    calendar date; if unavailable, emergency-exit requests are denied (`calendarUnavailable`) rather than guessing.
  - **Provisional (multi-profile differing limits):** because `EmergencyExitConfig` lives on each profile, a request
    checks the requesting session's profile configuration (`maxUsesPerPeriod`, `period`) against the shared OS-user
    ledger. Whether a stricter simultaneously active profile or a user-level setting should cap other profiles is open
    below.

### PROT-T5 Emergency exit state machine and grant

- States: `idle`, `waiting` (with credited visible time), `granted`, `cancelled`, `denied`.
- Request eligibility (`idle` -> `waiting` or `denied`):
  - Only a `strict` session can request an emergency exit; other levels are denied (`notStrictSession`).
  - Missing `strict` configuration or out-of-range parameters are denied (`invalidConfiguration`).
  - Disabled emergency exit (`enabled = false`) is denied (`disabled`).
  - An exhausted allowance for the current device period (`used >= maxUsesPerPeriod`) is denied (`allowanceExhausted`).
  - Otherwise the request enters `waiting` without charging the allowance (B6: charge only on successful exit, never
    on request or cancellation).
- Visible wait (`waiting`, B3, PROT-010):
  - Reuses the T096 `VisibleWaitAccumulator` over the T088 `IProtectedClock` monotonic reading; no second clock or
    separate accumulator is used.
  - Only `Visible` (focused, including focused split-screen) reports credit monotonic time up to the freshness window
    (default 5 seconds). `Hidden`, `DeviceLocked`, `DisplayOff`, stale periods, sleep/shutdown/reboot gaps, and
    wall-clock shifts credit nothing and preserve previously accrued credit.
  - Accrued wait time can be saved as a `VisibleWaitSnapshot` and restored across restarts; after a restore nothing is
    credited until a fresh `Visible` report. A corrupt saved snapshot restarts the wait from zero and reports
    `StateLost` (B7).
- Cancellation (`waiting` -> `cancelled`): explicit cancellation (or session end before grant) drops the accrued wait
  and never charges the allowance (B3, B6).
- Completion (`waiting` -> `granted` or `denied`):
  - **Provisional:** when the visible wait reaches `delayMinutes` (`IsComplete`), the state machine re-checks the
    shared allowance for the current device date/period; if available, it charges `+1` on that device date and
    transitions to `granted`, producing an `EmergencyExitGrant`. If the allowance was exhausted while waiting (for
    example by another session or a clock rollback to an exhausted date), it transitions to `denied`
    (`allowanceExhausted`).
  - Terminal states (`granted`, `cancelled`, `denied`) do not double-charge on repeated `Evaluate` or `ReportScreen`
    calls.
- Grant value (`EmergencyExitGrant`, SM-004, B6, PROT-012):
  - Names only the requesting `SessionId` and carries no information about other sessions, so hosts remove only that
    session's restrictions.
  - Carries explicit flags for hosts to release the session's restrictions, including `ReleaseOtherSessionRestrictions`
    (`true`) and `ReleaseAccountSwitchRestriction` (`true` when the profile had `WindowsAccountSwitchRestriction`
    enabled under PROT-012 / L1).

> ❓ Question (T097, schema-bounds): `contracts/profile-data-model.schema.json` allows `maxUsesPerPeriod` up to `100`
> and `delayMinutes` up to `1440`, whereas OB B6 specifies `1–10` uses and `1–60` minutes. The shared validator follows
> B6; should `profile-data-model.schema.json` be updated to match `10` and `60`?
> ❓ Question (T097, multi-profile-limits): B6 sets one shared emergency allowance per OS user per device across
> profiles, while `EmergencyExitConfig` is currently configured per profile. Implemented provisionally: the shared
> ledger counts all grants by device date, and each request checks the requesting session's `maxUsesPerPeriod` and
> `period` against that shared count. When multiple strict profiles with different limits are active, should the
> strictest active profile cap all of them, or should the allowance move to a single user-level setting?
> ❓ Question (T097, post-wait-confirmation): Implemented provisionally: `waiting` transitions directly to `granted`
> and charges the allowance once the visible wait completes (`Credited >= Required`). Should the waiting screen require
> a final explicit confirm click after the timer reaches zero (allowing cancellation without charge even at 0:00)?

## Device-local protection state store (T098)

Platform-independent persistence in `FocusManager.Persistence.Sqlite` (schema version 4), implementing the
restart and offline rules of [SM-002](study-mode.md#sm-002-persisting-state), [OB B3, B6 and B7](decisions.md#ob-protection),
[OC C9](decisions.md#oc-triggers) and [P1 B4.1](decisions.md#p1-protection-and-calendar). Nothing here is synchronized,
exported or referenced by a synchronized type; the profile data model does not describe these tables.

- Records: the emergency-exit allowance ledger keyed by device date (`emergency_exit_uses`), the protection configuration each
  session started with (`started_with_protection`) and the resumable exit wait with its required and credited time
  (`resumable_exit_waits`).
- Outcomes (never an exception for row content, never a substituted default):
  - `Valid`: the row is readable and passes validation.
  - `Missing`: no row exists for the requested session. An empty ledger is `Valid` with no uses recorded.
  - `Corrupt`: a column has the wrong type or fails validation. The row is left unchanged. A corrupt ledger row makes the
    whole ledger `Corrupt`.
  - `UnsupportedVersion`: the row's format version is newer than this build. The row is left unchanged.
  - A database whose schema version is newer than this build is refused with `ProfileStoreVersionException` before any change.
- Consumption (B6, C9): one emergency exit is charged in a `BEGIN IMMEDIATE` transaction that reads the ledger, applies the
  allowance for the device date and period and writes the new count. Two store handles on one file cannot charge the same use
  twice. A `Corrupt` or `UnsupportedVersion` ledger is never charged and never reset by the store.
- Interrupted writes: every write is one transaction. An uncommitted write leaves the earlier complete state.

> ❓ Question (T098, corrupt-ledger-recovery): When the emergency-exit ledger is `Corrupt`, the store charges nothing and
> resets nothing. B7 says to lift affected restrictions and report the loss. Which host action performs that recovery, and
> must an emergency exit still be possible while the ledger is corrupt? Deferred to the host integration task (T100).

> ❓ Question (T098, whole-ledger-loss): An empty ledger is treated as no uses recorded. Deleting every ledger row is not
> detectable by this store, so the loss of the whole table depends on the backup and recovery route of B7. Is an empty
> ledger after a restart acceptable without a recovery marker?
