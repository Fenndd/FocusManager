# Product decisions

A list of questions decided by the product owner. After an answer, the decision is recorded
in the **Decision** field (with a date), and the specification, ADRs, and roadmap are aligned with it.

**Priority:**
- 🔴 — needed now; further planning is blocked without it;
- 🟡 — before Android MVP development begins;
- 🟢 — can wait until later, before release.

**Status as of 2026-11-16:** all questions have been answered. New questions belong in specification requirements (`> ❓`).

**How to answer:** in chat, for example “A1: b, A2: as recommended, E1: a+b+c”, or “I agree with all recommendations
except …”. Answers can also be entered directly in this file.

“Recommendation” is the AI assistant's opinion. It is not a decision.

---

## A. Product and positioning

### A1. Target audience 🔴
- a) University and school students (self-control while studying)
- b) Anyone who wants to concentrate: studying, work, sleep
- c) Parents restricting children (parental control)

Recommendation: **a, expanding to b**. Studying is a clear niche and a differentiator from general blockers.
Parental control (c) is a different product: different store requirements and a different protection model (on iOS — `.child`).

Decision: **a + b** — university and school students, and anyone who wants to concentrate. (2026-10-02)

### A2. Primary concept 🔴
- a) Allowlist: only selected items are allowed during a session (as currently on Windows)
- b) Blocklist: selected items are blocked (as in Stay Focused)
- c) Both modes, with the allowlist as the primary mode

Recommendation: **c**. The allowlist is your differentiator; the blocklist is needed because users are accustomed to it.

Decision: **c** — both modes, with the allowlist as the primary mode. (2026-10-02)

### A3. Which differentiators to develop first (multiple choices allowed) 🟡
- a) Study sessions: subjects, rule sets per subject, exam mode
- b) Accountability partner: a friend or parent holds the unlock code and is notified on circumvention
- c) One session across all devices (phone + desktop)
- d) Different levels of difficulty for removing blocking
- e) Gentle friction instead of a hard prohibition (a pause, “why are you opening this?”)
- f) Gamification: daily streaks, achievements

Recommendation: **a + d for the MVP**, then b. Option c requires cloud — later.

Decision: **All options** (a–f) must eventually be in the application; their order follows the roadmap. (2026-10-02)

Clarification: direction b (accountability partner) is **deferred** — partner functionality is not currently planned. (2026-11-16)

### A4. Name and brand 🟢
“FocusManager” is a working name; the phrase is widely used.
Should a unique name be chosen before release (store and domain checks)?

Recommendation: **yes, before the first public release**. Use the working name for now.

Decision: Keep “FocusManager” as the working name for now. (2026-10-02)

### A5. UI languages at launch 🟡
Options: English; Russian; Slovak; Ukrainian; others.

Recommendation: **English + Russian** at launch. Build localization into the architecture from day one.

Decision: **English + Russian** at launch; in the longer term — all popular languages. (2026-10-02)

### A6. Publication regions 🟢
- a) Worldwide
- b) EU first, then worldwide

Recommendation: **a**. There is no reason to restrict regions for a free application.

Decision: **Worldwide except China.** (2026-10-02)

---

## B. Platforms and development order

### B1. Platform order 🔴
- a) Android → iOS → Windows (maintenance)
- b) Android and iOS in parallel
- c) Windows (finish) → Android → iOS

Recommendation: **a**. Android offers more capabilities, and you use it yourself. iOS second, after
checking its limitations with a prototype.

Decision: The primary platforms are **Android + Windows + Linux**. iOS follows after the primary platforms are finalized. (2026-10-02)

### B2. What to do with the Windows version now 🔴
- a) Freeze: bug fixes only until the mobile versions are released
- b) Develop in parallel

Recommendation: **a**.

Decision: **b** — Windows is developed in parallel. (2026-10-02)

### B3. macOS 🟢
- a) Not planned
- b) Eventually, after Windows

Recommendation: **a** for now.

Decision: **a** — macOS is not planned. (2026-10-02)

### B4. Prerequisites for iOS 🟡
Is a Mac available, and are you willing to pay Apple $99/year? Without a Mac — a cloud Mac (paid), or defer iOS.

Decision: **No** for now (neither a Mac nor an Apple account). (2026-10-02)

### B5. Identical functionality on all platforms? 🔴
- a) Identical: implement only what is possible everywhere (features limited by iOS capabilities)
- b) Shared core + platform-specific features (more on Android)

Recommendation: **b**. On iOS, no notifications, keywords, or strict mode — stated honestly in the description.

Decision: **Identical functionality on the primary platforms** (Android, Windows, Linux); desktop additionally has folder blocking. iOS comes later: implement what is possible and omit the rest. (2026-10-02)

### B6. Minimum OS versions 🟡
- Android: 8.0 (API 26) / 10 (API 29) / 12 (API 31)
- iOS: 16 (minimum for the Screen Time API for individual use) / 17

Recommendation: **Android 8.0, iOS 16**. They cover almost all devices.

Decision: Cover **the majority of current devices** (specific versions are in `platforms/*.md`). (2026-10-02)

---

## C. Technologies

### C1. Android version language 🔴
- a) Kotlin + Jetpack Compose
- b) C# (.NET for Android) — to share code with Windows

Recommendation: **a**. Blockers are written in Kotlin; there is little shared code with Windows (see ADR-0002 — to be revised).

Decision: **a** — Kotlin + Jetpack Compose. (2026-10-02)

### C2. iOS version language 🟡
Effectively no alternative: **Swift + SwiftUI** (Screen Time extensions are Swift only).

Decision: **Swift + SwiftUI.** (2026-10-02)

### C3. Desktop UI technology (Windows + Linux) 🔴
The agent's logic language remains C#/.NET. The UI is a separate process communicating with the agent through JSON,
so any UI stack is possible (owner: “the stack can be extended for the UI”).

Options (detailed discussion — in the 2026-11-16 chat):
- a) **Tauri 2 + web UI** (TypeScript + React): lightweight, official Firebase JS SDK, shared stack with the website
- b) **Electron + web UI**: the same, but heavier; identical Chromium on every OS
- c) **Compose Multiplatform** (Kotlin): shared UI with Android, but a JVM and no desktop Firebase SDK
- d) **Flutter** (Dart): attractive, but a new language and incomplete desktop Firebase support
- e) **Avalonia** (C#): the same language as the agent, but weaker for conversion-focused design and Firebase
- f) Keep WinUI 3 + a separate Linux UI — two UIs

Recommendation: **a**; fallback with the same UI code — **b**.

Decision: **a** — Tauri 2 + web UI. Framework — React + TypeScript (as recommended, see ADR-0007). (2026-11-16)

### C4. Shared code across platforms 🔴
- a) Do not share code; share the specification + test vectors (JSON), run by each platform
- b) Kotlin Multiplatform for Android + iOS
- c) Shared C# (current ADR-0002)

Recommendation: **a**. Revisit b only if duplication between Android and iOS starts causing real problems.

Decision: **a** — no shared code; share the specification and test vectors (JSON). (2026-10-02)

### C5. Repository 🟡
- a) One repository: `windows/`, `android/`, `ios/`, `docs/`
- b) A separate repository per platform

Recommendation: **a**. Keeping specifications and tasks together makes agents' work easier.

Decision: **a** — one repository. (2026-10-02)

### C6. Desktop storage 🔴
- a) Return to SQLite (local file, nothing to install)
- b) Keep PostgreSQL (the user must install a database server)

Recommendation: **a**. PostgreSQL on the user's computer is an insurmountable barrier for an ordinary person.

Decision: **Desktop — SQLite** (remove PostgreSQL), **Android — Room (SQLite)**, cloud — Firebase. (2026-11-16)

History: the owner proposed Firebase for mobile and asked about desktop. Clarification: Firebase is **cloud** (decision D2); local storage is needed on every device regardless. Recommendation: **desktop — SQLite** (remove PostgreSQL), **Android — Room (SQLite)**, synchronization — through Firebase.

---

## D. Cloud, accounts, data

### D1. Cloud in the first version 🔴
- a) No: all data on the device
- b) Yes: accounts and synchronization immediately

Recommendation: **a**. Blocking must work without internet access; cloud comes when synchronization is introduced.

Decision: **a** — the first version has no cloud; all data is on the device. (2026-10-02)

Superseded on 2026-11-18 by [K3](#k3-cloud-availability-and-cost-constraint): cloud is allowed from the
first version when needed, with zero/minimal expenses as the priority. The original entry is retained as history.

### D2. Cloud platform when needed 🟢
- a) Supabase (PostgreSQL; a free project sleeps after a week of inactivity)
- b) Firebase (does not sleep; better Android/iOS support)
- c) Decide later

Recommendation: **c**. Design the data model so synchronization can be added.

Decision: **b** — Firebase. (2026-10-02)

### D3. Synchronization and “one session across all devices” — a paid feature? 🟢
Recommendation: **yes, premium**. Requires cloud and costs money for the server.

Decision: Minimal basic functionality is free, **including synchronization**. Premium has a **3-day trial period**. (2026-10-02)

Clarification: the trial period is 7 days (see G1). (2026-11-16)

### D4. Collecting analytics and crash reports 🟡
- a) Collect nothing
- b) Crash reports only (Crashlytics / Sentry)
- c) Crashes + anonymous usage analytics with user consent

Recommendation: **b**; c only with explicit consent (GDPR). Trust is key for a blocker.

Decision: **Detailed technical analytics** + **user statistics** (viewing personal progress). (2026-10-02)

### D5. Exporting and importing settings to/from a file 🟢
What this means: saving profiles, lists, and settings to a file and loading them back — without an account or cloud.

Why it might be needed:
- transfer settings to another device on the same platform without an account;
- make a backup before reinstalling the OS or application;
- share a profile (for example, “Exam preparation”) with a friend or classmates.

Options:
- a) Unnecessary: free synchronization through an account is enough for transfer and backup (D3)
- b) Export/import all settings to/from a file
- c) b + sharing individual profiles (as a file or link) as templates

Recommendation: **c, with low priority** (after the MVP). Restriction: during a strict-level session,
import must not weaken protection (PROT-004).

**a** — no file export. Synchronization and settings backups are **only through an account**; data is stored on the backend. A local copy remains on the device for offline operation (D1, GEN-005). (2026-11-16)

---

## E. Blocking features

### E1. What to block in the Android MVP (multiple choices allowed) 🔴
- a) Applications
- b) Websites
- c) Notifications from blocked applications
- d) Keywords (in addresses, searches)
- e) Parts of applications (Shorts, Reels)

Recommendation: **a + b** in the MVP, then c and d. e is expensive to maintain: it breaks when these applications update.

Decision: **All of the above** (a–e). (2026-10-02)

### E2. How blocking starts (multiple choices allowed) 🔴
- a) Manually: a session for N minutes
- b) On a schedule
- c) Daily time limit per application
- d) Launch count limit
- e) By location or Wi-Fi

Recommendation: **a + b** in the MVP, c next. d — Android only; e — later.

Decision: **Many methods** (a–e); users choose what suits them. (2026-10-02)

### E3. Profiles (multiple rule sets: “Study”, “Sleep”, “Work”) 🟡
Recommendation: **yes, from the MVP**. Adding them late requires expensive data model changes.

Decision: **Yes.** (2026-10-02)

### E4. Website blocking on Android — method 🟡
- a) Reading supported browsers' address bars through accessibility services
- b) A local VPN with DNS filtering (occupies the VPN slot, conflicts with the user's regular VPN)
- c) Both, with a choice

Recommendation: **a** in the MVP; investigate b. Finalize after the prototype (task T008).

Decision: **c** — both methods. (2026-10-02)

### E5. Unsupported browsers 🟡
If a browser cannot be filtered, should it be blocked entirely during a session?

Recommendation: **yes** in allowlist mode (otherwise any other browser provides a bypass).

Decision: **Yes.** (2026-10-02)

### E6. What is always allowed 🟡
Calls and emergency calls — always. What else: SMS, alarm, maps, calculator?
Is the list user-defined or fixed?

Recommendation: **calls and emergency calls — always**; everything else — a configurable “always allowed” list with sensible defaults.

Decision: In allowlist mode, **basic essential applications** that are not distracting are allowed by default. (2026-10-02)

### E7. Empty allowlist 🟡
Currently, an empty application list blocks everything, while an empty website list restricts nothing.
- a) A session cannot start while the list is empty (warning)
- b) Empty = only “always allowed” items are permitted
- c) Leave it as is

Recommendation: **a**: explicit behavior is better than surprising behavior.

Decision: An empty list means **no restrictions**. (2026-10-02)

### E8. Blocking notifications 🟢
Currently disabled on Windows. Is a blocking screen sufficient, or are system notifications also needed?

Recommendation: **a blocking screen is sufficient**; notifications are an option in settings.

Decision: Blocking notifications exist and **can be disabled in settings**. (2026-10-02)

### E9. Usage statistics 🟢
- a) Not needed in the MVP
- b) Basic: number of sessions, number of blocks
- c) Detailed: time per application, charts (on iOS — system report only)

Recommendation: **b** in the MVP.

Decision: **c** — detailed statistics. (2026-10-02)

---

## F. Protection against circumvention

### F1. Protection levels 🔴
Proposal (from gentle to strict); levels may be removed or added:
1. **Normal** — blocking can be removed at any time
2. **With friction** — a pause of N seconds and/or entering a phrase before removal
3. **Password / partner** — removal requires a code (a friend may hold it)
4. **Strict** — blocking cannot be removed before the session ends; settings cannot be changed and the application cannot be uninstalled

Recommendation: **all four**. On iOS, level 4 comes with an honest caveat (circumvention through Settings is possible).

Decision: **All four levels**; the user chooses. (2026-11-16)

### F2. Emergency exit from strict mode 🔴
- a) None at all
- b) Limited: for example, once a week, with a delay of 10–15 minutes
- c) Through a partner

Recommendation: **b + c**. Without emergency exit, users uninstall the application and write bad reviews;
stores also dislike “locked” devices.

Decision: **b + c** — limited emergency exit and exit through a partner; the method and parameters are chosen and configured in advance. (2026-11-16)

Clarification: option c (through a partner) is deferred. Emergency exit is **available by default**; it can be disabled entirely — an option when choosing the strict level. (2026-11-16)

### F3. Android uninstall protection (device administrator privileges) 🟡
Recommendation: **yes, only in strict mode and with explicit consent**.

Decision: **Yes**, only in strict mode and with explicit consent. (2026-11-16)

### F4. Blocking Android Settings screens in strict mode 🟡
Which ones: accessibility settings, our application's page, date and time?

Recommendation: **yes, specifically those three**, rather than all of Settings (otherwise the user cannot, for example, connect to Wi-Fi).

Decision: **Targeted screens**, not all of Settings; the option can be enabled or disabled. (2026-11-16)

### F5. iOS: accepting that strict mode can be bypassed through Settings 🟡
- a) Yes, with an honest warning in the UI
- b) Yes, and notify a partner on circumvention (if technically possible)

Recommendation: **b**.

Decision: **b** — warn in the UI and notify a partner on circumvention. (2026-11-16)

Clarification: partner notifications are deferred together with partner functionality; the UI warning remains. (2026-11-16)

### F6. Changing device time as a bypass 🟢
Recommendation: **account for this**: session timers must use time that the user cannot adjust.

Decision: **Yes** — the session timer uses time that the user cannot adjust. (2026-11-16)

---

## G. Monetization

### G1. Model 🔴
- a) Completely free
- b) Freemium: basic features free, premium via subscription
- c) Freemium: subscription + a “lifetime” option (one-time purchase)
- d) Paid application

Recommendation: **c**. Many blocker users dislike subscriptions; a “lifetime” option addresses that objection.

Decision: Free tier + **a one-week trial that automatically renews** into a subscription. No “lifetime” option. Subscriptions: **1, 3, 6, 12 months**. (2026-11-16)

Clarification: the trial period is **7 days** (replaces the “3 days” in D3). (2026-11-16)

### G2. What is free and what is paid 🟡
Proposal:
- Free: application and website blocking, manual sessions, 1–2 profiles, protection levels 1–2
- Premium: unlimited schedules, all profiles, protection levels 3–4, statistics, (later) synchronization

Recommendation: **as proposed**; refine along the way.

Decision: Decide along the way; the free tier is **minimal**. Emphasis on the trial period, when the user fully tests the application and then subscribes. (2026-11-16)

### G3. Advertising 🟢
Recommendation: **none**. Advertising in a concentration application contradicts its purpose.

Decision: **No advertising.** (2026-11-16)

### G4. Purchases across platforms 🟢
- a) Each platform purchased separately
- b) One subscription for all platforms (requires accounts; RevenueCat is an option)

Recommendation: **a** at launch; **b** together with synchronization.

Decision: **One subscription grants access on all platforms.** (2026-11-16)

### G5. When to enable paid features 🟡
- a) From the first public release
- b) Free initially; premium after gaining users

Recommendation: **a**, but with a generous free version. Adding payment later is harder (users perceive it as something being “taken away”).

Decision: **From the first public release.** (2026-11-16)

> Related to G6: sales will most likely require a legal business structure. Owner's decision: the question is deferred
> until the first paid release. (2026-11-16)

### G6. Legal business structure for sales (Slovakia) 🟢
When should a sole trade (živnosť) or company be registered? In the EU, the seller's name
and contact information will be visible for a paid application in the store.

Recommendation: **before the first paid release**; clarify with an accountant.

Decision: **Do not register one yet.** (2026-11-16)

---

## H. Release and distribution

### H1. Android channels 🟢
- a) Google Play only
- b) Google Play + an APK on the product's own website

Recommendation: **a**. Account for the following: a new personal Google Play developer account must conduct
closed testing with at least 12 testers for 14 days before release.

Decision: **a** — Google Play only. (2026-11-16)

### H2. Windows channels 🟢
- a) The product's own website (installer) — requires a paid code signing certificate; otherwise SmartScreen scares users
- b) Microsoft Store — the store handles signing, but an agent with administrator privileges may not meet the requirements
- c) Both

Recommendation: **decide later**; after freezing Windows (B2), this is not urgent.

Decision: **c** — the product's own website and Microsoft Store. (2026-11-16)

### H3. Website / landing page and privacy policy 🟡
Stores require a privacy policy (especially when accessibility services are used).

Recommendation: **a simple static website** (free, for example GitHub Pages).

Decision: **A simple website.** (2026-11-16)

### H4. Target date for the first release 🟢
Is there a desired date or milestone (for example, “before the exam period”)?

Decision: **No target date.** (2026-11-16)

---

## I. Current Windows version (open questions from the specification)

### I1. Allowing an application by `.exe` filename alone (APP-003) 🟢
Currently, any `code.exe` in any folder is considered allowed.
Recommendation: **keep full-path matching only**.

Decision: **Yes** — full path only (APP-003 is removed). (2026-11-16)

### I2. The `C:\` root is always allowed (FLD-004) 🟢
Recommendation: **keep it if Explorer needs it for navigating back**; otherwise remove it. Requires verification.

Decision: **Keep** `C:\` always allowed. (2026-11-16)

### I3. Website matching (SITE-002) 🟢
Does `example.com` mean only that domain, or its subdomains too?
Recommendation: **with subdomains** — users expect this, and Chrome works this way.

Decision: **With subdomains.** (2026-11-16)

### I4. Browsers on Windows (SITE-005) 🟢
Currently only Chrome is restricted.
Recommendation: **add Edge** (the same policy mechanism), and block other browsers as applications in allowlist mode.

Decision: **All browsers with the same policy mechanism**; block the rest in allowlist mode. (2026-11-16)

Clarification: browsers fall into two groups — **Chromium-based** (a shared policy mechanism) and **Firefox** (its own policy mechanism, supported separately). A separate user-facing browser selection system is not needed. (2026-11-16)

Clarification: support **the most used browsers according to statistics**; all others are automatically blocked as unsupported. (2026-11-16)

Clarification: **Opera is also supported** (it does not read enterprise policies — it needs its own filtering method, task T011). (2026-11-16)

### I5. Protection on Windows (WIN-005, WIN-007) 🟢
Website policy in `HKCU` is easily removed; “Exit” in the tray disables the mode.
Recommendation: **in strict mode — remove “Exit”, put policies in `HKLM`, run the agent as a Windows service**.

Decision: **Yes** (in strict mode — no “Exit”, policies in `HKLM`, agent as a Windows service). Protection levels also apply on desktop; strict mode needs an option that makes exit more difficult. (2026-11-16)

Clarified/superseded on 2026-11-18 by [K1](#k1-windows-service-and-session-behavior): one service for all
levels; closing UI is separate from protected session exit; restrictions must not affect another Windows
session, so machine-wide HKLM policies that do so are no longer approved. Controlled-stop and crash cleanup
also follow K1 rather than leaving restrictions behind.

---

## J. Development scheduling

### J1. Linux development hold

Decision: **Stop Linux development and conserve the current Linux work until the owner explicitly decides to resume it.** Confirmed by the owner in chat on 2026-11-18; recorded by [T053](../../tasks/T053-record-review-and-conserve-linux-work.md).

This is a scheduling decision. B1 and B5 remain the historical platform and functionality targets; Linux is not cancelled. Preserve existing Linux research, specifications, task records and source placement, including their unverified findings and unanswered questions.

The hold covers Linux research and prototypes, implementation, environment/tool provisioning, platform tests, CI, packaging and other Linux-specific work, including Linux-only parts of mixed future tasks. On 2026-12-16 the owner directed that the Linux parts of all tasks be separated into their own tasks with status `blocked` ([Q5](#q5-holds-verification-and-repository)). A new explicit owner instruction is required before any of that work resumes; an agent must not infer resumption from dependency completion or a general request to continue the backlog. Future work described in preserved Linux records is deferred, not authorized.

Windows work and shared code work performed on Windows may continue under their own task gates. Keep the future Windows/Linux sharing architecture and platform boundaries intact. Tests of pure Unix-style path data on Windows are permitted shared-code checks; they do not verify Linux platform behavior or resume Linux implementation.

## K. Owner answers on service behavior, Android and cloud — 2026-11-18

Recorded by [T057](../../tasks/T057-record-owner-service-android-and-cloud-decisions.md) from the owner's explicit chat answers and follow-up clarification. These are accepted product decisions, not acceptance of implementation tasks or ADR-0009. Existing historical decisions remain above; the supersession below is intentional. Linux remains on hold under J1.

### K1. Windows service and session behavior

| ADR-0009 question | Confirmed owner decision |
| --- | --- |
| Q1 | One Windows service is used for all protection levels. Service installation/running alone does not activate blocking. |
| Q2 | Each Windows user has their own data, profiles/settings and sessions. FocusManager is not shared administration of other users. |
| Q3 | Switching to another account is an accepted protection boundary. An optional, user-enabled restriction against switching accounts is a separate capability requiring feasibility/design work; it is not currently implemented. |
| Q4 | Closing/hiding the UI leaves enforcement running. Ending a session follows its protection-level check. Service stopping is a separate lifecycle action, with the allowed-exit conditions enforced before a controlled stop. |
| Q5 | Whenever the service starts or recovers, active rules apply immediately to already-running forbidden applications as well as subsequent launches. Reboot/crash recovery must not capture a new blanket exemption snapshot. This overrides the previous Windows recovery behavior. Resolving an unidentifiable process owner remains a technical/design gap; do not terminate another user's processes speculatively. |
| Q6 | Enabled blocking notifications must be delivered even when the main UI is closed. |
| Q7 | The application starts at OS login by default; settings can disable this. Separately, automatically starting blocking when the application launches is configurable and disabled by default. An existing active session's recovery under Q5 is distinct from starting a new session through this toggle. No forced reopening of a deliberately closed UI was requested. |
| Q8 | No application/API panel to view, change or terminate another Windows user's data/session is provided, including for administrators. This does not promise resistance to an administrator using OS powers outside FocusManager. |
| Q9 and Q16(a) | Show truthful per-category enforcement state, and distinguish unavailable agent, incompatible version and authorization failure. Internal implementation identifiers need not become user-facing terminology. |
| Q10 | Helper termination is treated as a technical degraded state: relaunch/retry and show the affected capability's status. Do not invent punitive or intent-based behavior; any stronger protection response needs a separate owner decision. |
| Q11 | Preserve and migrate user data during updates. Current development databases are entirely test data and may be recreated/deleted if migration effort is disproportionate; this exception does not authorize discarding future real user data. No database was deleted by recording this decision. |
| Q12 | Exempt FocusManager's own verified installed components, rather than any executable merely matching a FocusManager filename. The technical verification belongs to the design/implementation. |
| Q13 | Offer an explicit choice to retain settings during permitted uninstall and a clear full-removal path. Applied restrictions/policies must be cleaned up even when settings are retained. No implicit default for that retention choice was selected. |
| Q14 | A higher Windows minimum for a Store/service package is acceptable in principle. Establish the actual packaging/install/update/uninstall result before selecting the version or changing the general minimum. |
| Q15 | Restrictions/policies must affect only the associated Windows OS session, not other sessions/users. Machine-wide strict HKLM policies are not acceptable when they break this boundary. This supersedes that part of I5. Per-account registry targeting alone is not proof of isolation between simultaneous sessions of the same account. |
| Q16(b) | Once the service stops, all ongoing FocusManager restrictions must be removed. A controlled stop first satisfies the allowed-exit/protection conditions; strict mode does not justify leaving restrictions after an allowed stop. In the follow-up the owner explicitly extended cleanup to crashes/forced termination, using a separate mechanism. Recovery of an active session then reapplies its rules under Q5. |

[T058](../../tasks/T058-reconcile-service-design-with-owner-decisions.md) owns reconciliation with the proposed ADR and service tasks, including an independent cleanup mechanism, cleanup/restart races, same-user multiple-session browser-policy limits, session-scoped stopping and current implementation discrepancies. The mechanism and its feasibility have not been accepted. Q1–Q16 should no longer be treated as a wholly unanswered list; residual subquestions and newer Q17/Q18 must be assessed separately.

The optional account-switch restriction is assigned to [T059](../../tasks/T059-research-optional-windows-account-switch-restriction.md) and PROT-012. Approval of the option does not establish that Windows exposes a mechanism satisfying the required isolation.

### K2. Android protection and validation

The owner accepted all six Android recommendations from the preceding chat response:

1. Use a policy-compliant Google Play model, disclose genuine strict-level limitations, and do not promise uninstall/disable resistance without technical and policy evidence.
2. Evaluate Accessibility per concrete purpose, with required disclosure/consent and approval gates; no blanket authorization for anti-disable behavior or deceptive accessibility-tool classification.
3. A persistent foreground-service notification is acceptable when needed for the selected working mechanism.
4. Do not automatically transfer desktop snapshot exemptions to Android background applications. Use explicit allowed/essential applications; any special foreground-at-start exception requires further prototype-backed definition.
5. Essential exceptions follow necessary phone functions (including emergency use); Settings, Play Store and the installer are not automatically exempted wholesale. The exact resolved package/default matrix remains implementation/research work within the existing essential-app requirements.
6. Mechanism acceptance needs emulator coverage plus actual physical-device evidence. Timing amended by [Q5](#q5-holds-verification-and-repository) (2026-12-16): physical-device evidence is collected once, in a final validation task after main development is complete; until then emulator evidence suffices. No device/SDK run, prototype, permissions grant or Android ADR acceptance is established by these answers.

The application remains a self-control tool. Historical Android anti-disable/uninstall assumptions must be checked against these decisions in T008/T030/T031/T044; they are not an authorization to violate Play policy. Linux work remains on hold.

### K3. Cloud availability and cost constraint

Cloud may be used from the first version whenever required by the product; there is no longer an owner requirement to exclude cloud from the first version. This supersedes D1's earlier no-cloud scheduling choice. Firebase remains the selected cloud platform (D2), while local storage, offline blocking and optional accounts for the applicable free features remain in effect.

The owner's priority is zero expenses or minimal expenses. No exact monthly spending ceiling, payment-method attachment, paid plan upgrade or deployed external resource was authorized. Do not translate this into a guarantee that all required production services are free at any scale. [T060](../../tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md) must estimate the minimum necessary services and realistic usage, compare no-billing/free-quota options, explain quota failure behavior and identify paid-activation decisions before account changes.

Later clarification L2 supersedes the previously unknown budget here: target EUR 0, accepted ceiling
EUR 5/month, and Blaze acceptable if required. No external plan/billing/resource change is performed by
recording this direction, and no technical hard spending cap is implied.

The previous conflict recorded in SYNC about a mandatory cloud-free first version is resolved by this clarification.
Subsequent L2/L3 answers below select sign-in methods, remove shared cross-device session control and set the
cloud budget; use those later decisions rather than treating this historical list of open matters as current.

### K4. Opera mechanism clarification requested

The owner asked whether the same mechanism as Chrome can work and whether a more labor-intensive solution is actually necessary. This is a request to verify the simplest viable mechanism, not acceptance of an extension, proxy/WFP approach, browsing-data transfer, publication or new developer accounts. T011 must first verify current Opera/Opera GX policy behavior in a bounded Windows prototype, record versions and observations, and only then recommend alternatives if needed. No Linux prototype is permitted under J1.

## L. Owner profile, offline, billing and privacy answers — 2026-11-18

Recorded by [T061](../../tasks/T061-record-profile-offline-billing-and-default-decisions.md) from the owner's explicit answers 1–15. These product decisions supersede conflicting historical text; they do not accept implementation tasks or authorize external actions. Linux remains on hold under J1, and concurrent review-closeout work is preserved.

### L1. Profiles, default exceptions and protection

- Restrictions from all active profiles combine. A permission from one profile does not cancel another profile's restriction; an empty category imposes no restriction. Ending one profile removes only its contribution. There are no predefined or seeded profiles, including no automatic Study profile: users create/configure their own.
- The owner explicitly delegated selection of a minimal Android/Windows default exception set. All ordinary default exceptions are removable on both platforms and appear in a dedicated, clearly named view. In the follow-up the owner confirmed a separate protected technical group for critical OS components; these are displayed separately and are not removable ordinary exceptions.
- Strict emergency exit defaults to one use per day with a five-minute delay. The existing ability to configure protection in advance remains. Day/reset/timezone/quota-sharing details must be defined in the protected timer design; changing the system clock must not provide an extra exit.
- Friction uses the existing pause and/or phrase; additional tasks are not needed now. In the follow-up the owner confirmed that exit waiting progresses only while the FocusManager waiting screen is visible. Merely leaving the device display on is insufficient. Hiding/closing/minimizing that screen, locking the device or switching the display off pauses the wait; returning resumes the accumulated wait rather than counting hidden time.
- On application startup, restore the last-used profile selection by default; users may specify the selection explicitly. This selects what to use when automatic blocking is enabled; it does not override K1's default-off new-blocking toggle or active local-session recovery.
- The optional account-switch restriction is a separate setting. Emergency exit removes it with all other relevant restrictions. This does not waive Windows session isolation or prove a supported mechanism.

The concrete exception set is recorded below by T061. The owner confirmed both system-component and waiting-screen clarifications in chat on 2026-11-18. These are product requirements, not evidence that platform integration already works.

### L2. Account synchronization, offline operation and cloud cost

- Sign-in uses Google and email, as proposed and accepted. Apple sign-in was not added by this answer; future iOS work remains deferred.
- Synchronization conflicts use the latest change. Technical ordering, timestamp/tie handling and deletion representation must implement that visible rule without assuming trustworthy client clock ordering or losing the distinction between edits and account identity.
- The owner clarified that a shared account was intended, not a shared live blocking session. Starting/ending blocking on a PC must not automatically start/end blocking on a phone or another device. This explicitly removes the prior SYNC-004/common-session direction; account data, profile/settings/history synchronization and shared entitlements are distinct from live session control.
- All local client functions must work offline. Blocking, profile editing, local schedules/timers and local data/history must not require a live cloud request. Initial registration/sign-in, synchronization and new store/payment transactions inherently require connectivity; their temporary unavailability must not disable local functions. Do not introduce an unapproved remote entitlement check into every blocking action. Detailed future paid entitlement expiry/offline rules remain part of the owner-held commercial work.
- Firebase is selected and Blaze is acceptable if needed. Target cloud cost is EUR 0; EUR 5 per month is acceptable, based on the euro-denominated budget example being answered. T060 must estimate and design within that operating budget and explain actual control limits. This is not a command to enable billing/deploy or a claim that a billing alert imposes a hard cap. Costs above the agreed budget require a new owner decision.

### L3. Billing channels and owner-controlled commercial decisions

- Mobile purchases use Google Play on Android and App Store on iOS. Desktop purchases use Stripe. iOS remains deferred; this answer does not start iOS development.
- Exact prices, free/paid feature selection, limits and remaining trial-eligibility/commercial choices are deferred until the owner explicitly requests that work. Prepare configurable, trusted billing/entitlement infrastructure boundaries so those choices can be supplied later; do not invent a tariff matrix or turn unfinished choices into hardcoded product rules.
- Existing accepted subscription durations/trial duration remain historical product inputs unless separately changed; no new price, tier or trial-eligibility limit is selected here. The paid-public-release target remains a later release gate, not permission to decide commercial details now.
- Existing Microsoft Store distribution intent is not silently cancelled, but neither is Microsoft Store billing assumed. T024 must verify the chosen Stripe/payment/distribution combination and return any actual incompatibility to the owner rather than substituting providers or channels.

### L4. Registration consent and deferred content collection

- Collection of popular blocked applications/sites for template analytics is deferred. No such collection or research implementation is authorized by this handoff.
- Consent is requested during registration. Existing explicit analytics-consent and withdrawal requirements remain; registration is not evidence of affirmative consent. Record separate purposes for crash reports and usage analytics. Users who have not registered must not be treated as having granted consent; local blocking remains available offline/account-free under SYNC-001/GEN-005.
- General keyword analysis of visible screen/page text is deferred and is not currently considered. Implement the accepted keyword scope using addresses and search queries. This does not by itself cancel the separately specified application/website section feature; any access used for that feature still follows K2's per-purpose policy/prototype gates.

### L5. Blocked-notification viewing

Provide a dedicated Blocked notifications tab to view notifications hidden by FocusManager, including while a blocking session is active; do not restrict viewing to an end-of-session summary. Viewing the record does not exempt a blocked application or a link from current rules. The view and its required local data work offline; no cloud upload of notification content is authorized. Platform feasibility, available fields, retention/deletion controls and sensitive-content handling must be defined in the owning bounded tasks before implementation.

### L6. Default set selected under the owner's delegation

The dedicated view is **Default Exceptions** (Russian label: **«Исключения по умолчанию»**).
It lists every default permission, with its function/reason, resolved installed identity and removability,
including visible technical/non-app defaults rather than hidden bypasses. This is a product default chosen
by the agent at the owner's explicit request, not a claim that an OS vendor mandates these applications.

| Platform | Ordinary removable defaults |
| --- | --- |
| Android | Contacts, the default SMS Messages application, Clock (alarms/timers), Calculator |
| Windows | Clock, Calculator; File Explorer is a fixed, non-removable default ([Q4](#q4-profiles-folders-and-default-exceptions), 2026-12-16) |

Use the installed app fulfilling the function rather than assuming vendor package names or installing a
missing utility. Do not duplicate Contacts if it is integrated into Phone. No automatic browser, maps,
mail/general messenger, social/media, Settings/store/installer, command-shell or Task Manager permission
is selected. Users may add their own profile rules. Ordinary defaults supplement allowlists; they do not
override an explicit block contributed by another profile or folder/site rules.

Phone/emergency functions, input, launcher/System UI and critical Windows components must be represented
transparently in a separate **Protected System Components** group (Russian label: **«Защищённые компоненты системы»**),
as confirmed by the owner. These technical components are not removable ordinary exceptions; FocusManager
does not target them for termination or disruptive blocking. Preserve functional/emergency access under
APP-005/AND-003 rather than silently allowing every system package/directory. Existing Windows root-folder rule C:\ without subfolders
(FLD-004/I2) is retained and shown as a non-app default. No broad Windows/WindowsApps-directory exemption
is approved merely to implement these ordinary defaults. Current enforcement still needs reconciliation
and tests before a removable UI entry can be claimed to change real blocking.

---

## M. Owner monetization pivot — 2026-12-11

### M1. Completely free product; data-monetization planning deferred

Decision: **There will be no subscriptions; FocusManager will be completely free to use.** Monetization will instead be based on **data sales** (a model similar to StayFree, with possible extensions), including data collection, structuring, sales markets, legal/privacy compliance, and all related design. **This data-monetization work is explicitly deferred to a separate planning session** and is not designed or implemented now. Confirmed by the owner in chat on 2026-12-11.

Supersession and boundaries:
- Supersedes the historical subscription/trial/payment-channel model in G1, G2, G4, G5, G6, D3, and L3 (`PAY-001`, `PAY-002`, `PAY-003`, `PAY-005`, `PAY-006`). **No advertising** (`G3` / `PAY-004`) remains unchanged unless explicitly revisited later.
- Subscription research and entitlement-planning tasks (`T024`, `T040`) are **cancelled** (IDs and historical records retained per `TASK_FORMAT.md`).
- No data-collection, aggregation, profiling, or data-sale mechanisms are authorized or designed by recording this decision; all such work waits for the dedicated owner planning session.
- Existing offline local blocking (`GEN-005`, `L2`) and the `L4`/`TEL-001–TEL-004` technical-telemetry/consent rules remain in effect until the separate data-monetization session updates them.
- In [T060](../../tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md), the subscription-webhook driver for Option B (Blaze + Cloud Functions) is superseded; cloud cost assumptions will be revisited if the future data-monetization architecture introduces new backend workloads.

## N. Windows policies and desktop profiles — 2026-12-14

### N1. Temporary replacement and restoration

The owner selected backup and restoration for pre-existing user or administrator site policies.
Before temporarily replacing them, save the original policies. Restore them when the restriction ends.
See [WIN-005](platforms/windows.md#win-005-website-blocking-method). This decision does not accept ADR-0009.

### N2. Windows folder activation

The owner confirmed that a sites-only profile leaves every folder accessible. The mandatory
nonrecursive system drive root does not activate folder restrictions. When folder rules apply,
the root itself remains accessible. Child folders follow the configured rules.

### N3. Start profiles from scratch

On 2026-12-14 the owner confirmed that lists and rules from the current FocusManager test
version must not carry over to the profile version. Start with zero profiles and no active
legacy rules. Do not seed Study or offer to import the test lists. This resolves the development
case in [K1 Q11](#k1-windows-service-and-session-behavior). Future updates must still preserve
real user data. This decision does not require deleting any database during planning.

## O. Owner answers A through F — 2026-12-14

The owner used “+” for the preceding recommendation without changes. The identifiers below refer to that discussion, not earlier A–F sections. Explicit corrections take precedence. These are product decisions. No implementation, publication, permission change, device evidence or blanket ADR acceptance follows. G–I remain unanswered.

### OA Windows

- A1/A1.1. Refuse unsafe storage. Show an error and offer explicit administrator-assisted repair, preserving displaced data where possible. Continue valid in-memory restrictions during temporary outage and reject changes that cannot be persisted. After restart without recoverable rules, report unavailable and offer repair. Confirmed loss releases blocking (B7).
- A2. Allow LocalSystem and Windows administrators file access for maintenance. No cross-user administration in FocusManager. Ordinary users remain isolated.
- A3. Keep enforcement local to the installed, active device. No handling of consequences on another device sharing a session. Keep the solution simple. This does not grant permission to affect another local user. Separate simultaneous local sessions under one Windows identity remain a technical isolation constraint under K1 Q15.
- A4. Use a separate lightweight cleanup service for crashes and forced termination. Restore prior policies and avoid races with recovery or other users. Verify independently in isolated Windows.
- A5. Reject normal machine-wide service stop while any strict session is active, including an administrator request. This narrow shared impact is approved. Once clear, normal authorized stop and cleanup apply. Administrative OS powers remain outside the guarantee.
- A6 and D2 supersede initial application exemptions in SM-003. Immediately close forbidden Windows applications and block further access on every start and recovery. Immediately deny Android access, including the foreground app. Retain essential exceptions. Retry uncertain Windows ownership within a bound, report unavailable and never guess.
- A7. Protect the service from ordinary users and check active protection in the website uninstaller. Task Manager or individual settings restrictions require opt-in and proven isolation. No machine-wide restrictive policies. Account switching remains a separate optional T059 study. Disclose real capabilities at initial strict setup and after material changes.

### OB Protection

- B1 supersedes live edits in SM-005 and PRF-005. Every active profile is read-only at every level, including strengthening, changing triggers, deletion and remote replacement. End its session first. Pending sync cannot change active enforcement. C2 session actions do not edit the profile.
- B2. Users choose wait, phrase or both. Default wait 30 seconds, range 5 seconds to 30 minutes. When combined, type after waiting. Maximum 200 characters, case-insensitive, ignore surrounding spaces and disallow paste in the normal phrase challenge.
- B3. Count only focused visible waiting time, including focused split-screen. Pause on loss of focus, hide, close, minimize, lock or display off. Persist accrued time through restarts until explicit cancellation or session end. Applies to emergency waits too.
- B4. No wrong-entry throttling, lockout or penalty. Always retain a deliberate recovery route with reflection time and phrase entry. Exact recovery parameters and credential details remain open. No automatic application of the earlier proposed credential limits.
- B5. Strict sessions require a finite deadline even for network/location triggers or when emergency exit is disabled.
- B6. One shared emergency allowance per OS user per device across profiles. Default one per day after five visible minutes. Configure 1–10 uses per day or week, wait 1–60 minutes or disable in advance. Weekly reset Monday. Charge only on successful exit, never cancellation. End only the selected session. C9 controls the device calendar.
- B7. Recover from a protected local backup where possible. If data is lost, lift affected restrictions and report loss. Do not invent a session, require a server or silently drop unrelated restrictions.

### OC Triggers

- C1. Sleep and shutdown count toward duration. Use monotonic elapsed time while running, reconcile trustworthy evidence across boot, optionally check online. A suspicious jump must not shorten protection. If elapsed time is unverifiable retain the remaining duration and explain. Waiting screens follow B3.
- C2. Timer range 1 minute to 7 days. Allow extensions, with explicit confirmation for protected sessions including strict. Shortening or pausing requires the applicable early-exit check. No strict pause or ordinary early end. Offer +5, +15 and +30 minutes.
  - Owner clarification, 2026-12-14 (T088). The seven-day maximum applies to the whole manual timer including extensions. Elapsed time does not create room for extensions. An authorized shortening must leave at least one minute on the timer. Ending early is a separate action.
- C3. Schedules use the device clock and time zone. No fixed profile time-zone selector. Do not impose extra clock defenses on calendar selection. C1 applies to elapsed timers.
- C4. On missed start, run only the remaining open window. Skip an expired window. C5. After authorized manual end suppress the current occurrence until the next window, genuine reconnection or re-entry.
- C6. One profile, concurrent activation reasons. Continue while any remains. Show remaining reasons. Losing Wi-Fi leaves an unexpired timer active and timer expiry leaves connected Wi-Fi active. A manual end covers the current occurrences. B5 still bounds strict sessions.
- C7. Immediately block only the exhausted target or group, including an already open target. Pool group usage. Measure per device, foreground only, excluding minimized, background audio and locked time. Count reliably observed picture-in-picture and avoid treating video as idle solely because there is no mouse input. Website budgets require reliable active-tab measurement.
- C8. Count deliberate main-window opens or Android foreground entries. Coalesce rapid repeats over 10 seconds. Ignore helpers and technical restarts. Allow launch N, block N+1 and record denied attempts separately.
- C9 overrides the earlier anti-reset proposal. Use midnight on the device (phone clock on Android). Reconcile counters by device date, including on clock rollback. Moving from an exhausted Monday to Tuesday and back restores Monday’s consumed allowance. No cross-device live control or requirement for a phone connection.
- C10. Keep consumption across edits. A change from 30 to 60 minutes after using 30 leaves 30. B1 requires deactivation before changing an active profile.
- C11. Exact Wi-Fi name by default, optional access-point binding, continuous roaming within the selected network, 60-second disconnect grace. Report unavailable on permission or observation loss. Keep strict protection until confirmed departure or deadline. Store network identifiers locally by default.
- C12. Use current device location without spoof detection. Default radius 200 m, minimum 100 m, enter after one minute and exit after two. Keep coordinates local. Report unavailable if permissions or capabilities are missing. Validate on devices.

### OD Android

- D1/D2. Pursue a foreground service with notification, usage events, blocking screen and optional purpose-specific Accessibility where justified. Immediately block access on activation. K2 device evidence remains required.
- D3 supersedes E4 and the dual-method ADR-0012 proposal. No FocusManager VPN, DNS tunnel, VPN permission, detection or method selector. Prefer the simplest effective supported-browser address-bar method with consent. Validate per browser.
- D4. Apply the accepted limitation handling to actual filtering gaps. Warn and guide in ordinary mode. In strict mode require working protection before activation or block unsupported browsers under SITE-006. No VPN-only path.
- D5. Enforce in-app protection, monitor permissions, recover where supported and disclose limitations. Consumer builds must not promise uninstall prevention or control of system settings where unsupported.

### OE Browsers and content

- E1. Opera and Opera GX are one primary Windows browser family with Chrome, Edge, Firefox and Brave. Use native policies with N1. No separate standard Opera verification. GX observations remain GX observations. Where feasible automatically restart an already open affected browser when blocking starts. Warn about unsaved work and report actual enforcement until applied.
  - E1.1 (owner clarification, 2026-12-16, from the T013 live check): if an affected browser is open when blocking starts, it must be restarted immediately; a restart applies the policies at once. A browser that is closed applies the policies when it is next opened. Waiting for an open browser to pick up a policy change by itself (observed: minutes in Chromium, never in Firefox without a restart) is not the intended behavior. This replaces "where feasible" for the restart at activation; warning about unsaved work and reporting actual enforcement until applied still apply.
  - E1.2 (owner, 2026-12-16, after the owner's own T013 live check): blocking works as expected. A browser restart applies or removes the policies immediately, and that is sufficient; how long an open browser takes to pick up a policy change by itself is not to be measured. Required: a mechanism that automatically restarts open affected browsers when blocking starts (E1.1). Microsoft Edge keeps running in the background after its windows are closed normally (visible in Task Manager), so the policies are not removed when blocking ends. Required: when blocking ends and Edge is still running in the background, restart Edge.
- E2. Approve a companion extension for features requiring it. Local URL and query processing, including in-page navigation, no page-wide keyword scanning or history upload. Store publication remains separate.
- E3. Ask the user to enable private browsing access. Temporarily disabling private browsing is an additional user-selected option only, with restoration under N1.
- E4. On required extension loss, report unavailable in ordinary mode. In strict mode immediately restart the affected browser, deny all page navigation and display an enable-extension warning until the extension works again. Do not assume disabling the extension can be prevented. Prove feasibility before claiming protection.
- E5. Match separate words and phrases in decoded addresses and search queries, case-insensitive with Cyrillic support. Optional substring matching. No automatic stemming or visible-page scanning.
- E6. First targets are YouTube Shorts, Instagram Reels and YouTube recommendations. Later candidates include Instagram Explore, Facebook Reels, VK Clips and Reddit home. Verify web and native support separately.
- E7. Signed data-only catalog updates with offline caching. Warn on broken section rules and offer whole-app blocking. No silent escalation without a prior user choice.

### OF Notifications

- F1. Aim to prevent visible notifications while retaining them in the offline inbox, as described by the owner for Android. Brief Windows appearance is acceptable if unavoidable. Verify sound and banner behavior and disclose limits. No automatic global Do Not Disturb.
- F2. Leave unidentified notifications visible, including in allowlist mode.
- F3. Default retention seven days. Alternatives are session end, one day or 30 days. Automatic expiry, individual deletion and clear-all. Hide sensitive content by default, respect OS redaction, keep content local and enforce active rules on links and app opens.
- F4. Target both website and Store packages. Report unsupported notification functionality on older systems where necessary. Choose packaging and minimum versions after evidence.

## P. Statistics, synchronization and follow-ups — 2026-12-14

The owner accepted recommendations marked “+” and supplied overrides. These discussion IDs are independent of historical sections G–I. Implementation remains paused.

### P1. Protection and calendar

- B4.1. Support numeric codes of 4–12 digits and text passwords. Verify locally on each device. Wrong entries have no penalty. Recovery is always available offline and cannot be disabled. Require a visible wait of 1–30 minutes (default five) then mandatory manual phrase entry without paste. Correct normal code entry exits immediately. B3 governs accumulated visible time.
- C3.1. Use device time. An overnight interval belongs to its start day. Monday 22:00–06:00 ends Tuesday morning. Use a distinct all-day option for equal endpoints. Union overlapping intervals. If a clock jump skips the start, activate only when still inside the window. A repeated hour must not duplicate a session.

### P2. Statistics and commercial scope

- G1/G2. User statistics cover all device use, including outside sessions, subject to permissions, applicable law and platform rules. The owner requests useful, valuable measures by purpose and a low-friction way to encourage informed participation. This opens feasibility planning for commercial statistics under M1, without authorizing live collection, transfer, sale or indefinite retention.
- G3. Scheduled or timed completion and normal open-ended manual completion count as success. Distinguish early termination, emergency exit and unrecoverable interruption. Successful recovery continues the original record. Include actual focus duration for every outcome.
- G4. Separate records per profile. Count overlapping time once in overall totals.
- G5. Count each real blocked attempt, including rapid repeats. C8 launch accounting is independent.
- G6. At least one successful session of 15 minutes or more earns the day. Attribute success to the completion day and split elapsed time at midnight. Monday starts the week. Track personal best. User-designated rest days preserve the streak from the first version.
- G7. No exam mode. Provide many varied achievements. The [candidate catalog](../planning/achievements.md) is a proposal.
- G8. Separate personal statistics, developer logs and commercial research. Determine appropriate measurement, controls and retention for each. Assess indefinite retention only where permissible. See [feasibility screen](../research/data-purpose-feasibility.md).
- G9. Sync duration, outcomes, daily totals, streaks, progress, attempt counts and profile names/IDs by default. Detailed app and domain usage requires separate selection under this answer. Exclude full URLs, local paths, queries and notification content from synchronized statistics. P5 supersedes the separate-selection default.

### P3. Accounts and synchronization

- H1. The first public release must include working sync. Internal builds may precede it.
- H2. Preview and merge local and account data on first sign-in. Preserve independently created same-name profiles as distinguishable copies. No silent loss.
- H3. Edit only inactive profiles. Preserve independent changes. Use version history and latest reliably ordered field change for conflicts. Preserve a conflict copy when order is uncertain, with short-term recovery of prior versions. Neither device clock nor arrival order alone is authoritative. Never mutate an active local profile through sync.
- H4. Propagate changes and deletions across associated devices. Reconcile offline devices at first reconnect. Do not revive stale deleted objects. No specific trash period was approved.
- H5. Isolate accounts. At sign-out offer retention or removal of local data. No automatic import into another account. List and unlink devices. Confirm account deletion and explain local/cloud effects. Sign-out or unlinking cannot end strict enforcement.
- H6. For enabled personal sync, include all eligible classes by default. Offer individual exclusions only for sensitive classes. Keep external processing consent separate. Earlier explicit device-only rules still apply pending a field-level decision on conflicts. No cross-device live control.
- H7. Prioritize authentication and profile preservation, settings, summary statistics, detailed history, then optional analytics. EUR 2 notification, EUR 4 economy mode, EUR 5 review before increasing spend. Preserve offline operation. Alerts do not impose a hard cap.
- H8. Separate initially unchecked opt-ins for crashes and technical usage at registration. Allow registration without either, with later withdrawal in settings. Exclude list contents, credentials, paths, notifications, coordinates and queries. No commercial permission follows.

### P4. Deferred release decisions

The owner deferred [group I](../release/owner-release-questions.md) until they choose to pursue public release. H1 remains a release requirement. No release action or change to J1 is authorized.

### P5. Final clarifications and session boundary

Owner follow-up, 2026-12-14. These clarifications supersede conflicting defaults in P2 and the preliminary purpose assessment.

- Personal statistics (3.1, G1 through G6). Use the measurement rules in [STAT](stats.md). Keep personal history, progress, records and earned achievements without age-based expiry. No 90-day purge or annual reset. Respect deliberate deletion, including account deletion for associated data, and applicable mandatory limits. A rest day alone adds no credit. A qualifying session still counts.
- Developer diagnostics (3.2). Keep local diagnostics for seven days, uploaded raw technical events for 30 days and technical rollups for 90 days. Apply H8 separately to crashes and technical usage.
- H6.1 resolves G9. With personal account sync enabled, eligible detailed application and domain usage defaults on with separate sensitive-category exclusions. Device-only exclusions and required permissions remain. This gives no permission for diagnostics or sale.
- Participation (4). Keep the initial explanation short, with supporting detail in accessible terms. Make purpose, choice, recipients and material effects clear at the decision point. Optimize voluntary participation without hiding refusal or withdrawal. Retain H8 defaults.
- Commercial objective (2, 3.3). Maximize the amount and value of data eligible for sale within applicable laws and distribution rules. Prefer indefinite retention where permitted, otherwise respect the applicable limits. Assess anonymization at each stage. The owner deferred all business-model work, including StayFree, comparable apps and the wider market. No commercial processing is authorized.
- Stop further planning and decision work here, except for documenting tasks arising from this session as subsequently authorized. The next session is for implementation of existing prepared tasks only. No new implementation in this recording session. Group I and J1 remain deferred.

## Q. Owner answers to the acceptance queue — 2026-12-16

The owner answered the queue in [2026-12-16-owner-acceptance.ru.md](../reviews/2026-12-16-owner-acceptance.ru.md) in chat on 2026-12-16 ("+" means "accept without comments"). Where an answer differs from the provisional behavior of an implemented task, the change is owned by a follow-up task named below. Earlier decisions are superseded only where stated.

### Q1. Limits and triggers

T090 (time budgets and launch limits; follow-up [T149](../../tasks/T149-apply-owner-answers-to-limit-engines.md)):

1. A group limit is charged with the union of its members' foreground time (time in which any member is in use counts once).
2. Exhausting a limit blocks only what the limit names: a limit on one target (for example YouTube) blocks that target; a group limit blocks every member of the group. Exhaustion does not start a session of the profile and applies none of the profile's other rules. It follows that a target with its own limit that is also in a group is blocked when either limit is exhausted.
3. Add reason codes for an exhausted time limit and a reached launch limit to the activation contract.
4. Platform adapters end usage intervals at sleep, shutdown and screen lock; foreground time before an unreported shutdown does not count.
5. Every deliberate open counts as a launch; there is no coalescing window. Opens at 0, 5 and 10 seconds are three launches. This supersedes "Coalesce rapid repeats over 10 seconds" in C8; helpers and technical restarts are still ignored.
6. Every denied launch attempt is counted separately.
7. Daily usage counters are independent of limits: usage of each target is always counted per device date, whether or not a limit exists, and adding, changing or removing a limit never resets or deletes it. A limit only reads the counters.

T089 (schedules, Wi-Fi and combination; follow-up [T150](../../tasks/T150-apply-owner-answers-to-schedules-and-combination.md)):

0. Minimum supported Windows: Windows 10 22H2 (build 19045) and Windows 11. IANA time-zone identifiers must resolve there.
1. Remove the per-schedule `timeZone` field from the profile data model (C3: device time zone, no selector).
2. Schedules get an explicit all-day option; equal start and end without it are rejected by the editor and the validator.
3. A skipped or repeated schedule end uses its first occurrence, so a clock change never lengthens a window.
4. When a network reason becomes unavailable, the session is kept at the friction and password levels as at strict (C11); only the normal level may end it.
5. Wired Ethernet, mobile data or VPN never satisfy a Wi-Fi trigger.

### Q2. Protection

Follow-up [T151](../../tasks/T151-apply-owner-answers-to-protection.md).

- T096: a text password has 4–64 characters; a numeric code has 4–12 digits; a string of 13 or more digits is accepted as a text password. Password recovery requires a fixed localized phrase (for example «Я осознанно отключаю защиту»), typed manually; its wait (1–30 minutes, default 5) is a profile schema field. The schema maximum of the friction wait is 1800 seconds (B2).
- T097: the schema limits the emergency allowance to 1–10 uses and a 1–60 minute wait (B6). The allowance is a single user-level setting per OS user and device, not a profile setting. After the visible wait the user confirms the exit with a final button; cancelling, even at 0:00, charges nothing.
- T098: a corrupt emergency ledger is handled by the host under B7 (lift the affected restrictions and report the loss; T100); an empty ledger after a restart is accepted as no uses. Protection against deleting the database belongs to service isolation (ADR-0009, ADR-0013).

### Q3. Statistics

Follow-up [T152](../../tasks/T152-apply-owner-answers-to-statistics.md). T104 answers:

1. A session's day is taken from its start plus its actual duration on the protected clock.
2. Each record keeps the time zone in which it was made; a later zone change does not move earlier history.
3. "Ended early" counts manual early ends only; emergency exits and interruptions are counted separately.
4. The current day does not break a streak until it has ended.
5. Rest days are a profile setting: in each profile the user chooses the weekdays that are days off.
6. The first version offers only "delete all local statistics"; deleting the account deletes everything.

### Q4. Profiles, folders and default exceptions

- T130 (follow-up [T153](../../tasks/T153-apply-owner-answers-to-session-set-and-explorer.md)): a manual start of a profile that is already active reports it as already active and adds no second reason. The last-used profiles are all manually started profiles that are still active; an automatic start does not change them.
- FLD-004/FLD-005 (T032 Q1): the system drive root `C:\` is always allowed, without its subfolders, and cannot be blocked, also in blocklist mode. When no nearer allowed folder exists, a blocked folder window is redirected to `C:\` or to File Explorer's Home page, which is also always allowed and cannot be changed in the application.
- APP-002/APP-006 (T032 Q2): a user-picked packaged (Microsoft Store/MSIX) application is identified by its package family name and application ID.
- PRF-007 (T032 Q3): "launching FocusManager" for automatic blocking means user sign-in on Windows, and device boot or the first app open after boot on Android.
- APP-007 (T032 Q4): File Explorer is a fixed Windows default exception. It cannot be removed or disabled in the application; only Clock and Calculator are removable Windows defaults. This supersedes the File Explorer entry of the L6 ordinary removable defaults. Folder rules still apply in Explorer.

### Q5. Holds, verification and repository

- Linux (J1 stays in force): the Linux parts of all tasks are separated into their own tasks with status `blocked` until the owner resumes Linux.
- Physical Android devices: real-device testing happens only after all tasks are closed and main development is complete. Until then emulator testing by agents is sufficient. This replaces the timing in K2 item 6: physical-device evidence is collected in one final validation task, not as a precondition of individual tasks.
- Windows website blocking is accepted after T013 and is not re-tested; agents verify application and folder blocking on the isolated VM (T003, T007).
- Push was allowed once for the local commits of 2026-12-16; afterwards push is again forbidden without a new instruction. CI must run only the checks that need CI; checks that are reliable and representative locally stay local, because CI minutes are limited ([T154](../../tasks/T154-limit-ci-to-necessary-checks.md)).
- T146 (WinUI Folders page rewrite) is not fixed in WinUI; the new desktop Folders screen is checked for it instead.
- Accepted: ADR-0011 with T011; T030 as research; the decision records T121, T123 and T127; T112 with the ADR-0012 gate moved to T114.

## R. Owner decisions on ADR-0009 through ADR-0016 — 2026-12-16

The owner answered the ADR overview [2026-12-16-adr-0009-0016-overview.ru.md](../reviews/2026-12-16-adr-0009-0016-overview.ru.md) in chat on 2026-12-16 ("+" means "accept without comments"). The accepted ADR texts are aligned with the owner decisions O, Q and R by [T158](../../tasks/T158-align-accepted-adr-texts-with-owner-decisions.md); where an ADR text conflicts with these decisions, the decisions govern.

### R1. ADR-0009 Windows service and user-session boundary

- Accepted, with this owner condition (verbatim): "Если нет другого подхода, реальные слабые места которые я подтверждаю: закрытие программы через трей или диспетчер задач, остальное не является серьезным слабым местом. Если это можно исключить без службы - сделать так. Если единственный вариант делать то что ты предлагал - значит делать так."
- Meaning: the weaknesses the owner confirms as real are (1) closing FocusManager through its tray menu and (2) ending it through Task Manager during a session. The other weaknesses listed in the ADR (H1–H13, for example the restart snapshot, recognition by file name or an editable database) are not treated as serious by the owner.
- If both confirmed weaknesses can be closed without a Windows service, that approach is used. If a service is the only way, the ADR-0009 design is implemented as proposed. [T157](../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) determines this, with evidence from the isolated VM, before the service implementation tasks (T048 and its dependents) start; its result is presented to the owner before implementation.
- This amends WIN-010: a Windows service is required only if T157 shows that the confirmed weaknesses cannot be closed without one.
- G-ISO-1: option A (per-user browser policies; when the same account is open in two sessions, FocusManager detects it and warns honestly). The owner answered "A" in chat on 2026-12-16.
- The Linux part is not decided (J1). The owner later selected the [no-service validation direction and administrator boundary](#s50-validate-the-no-service-direction); validate before any implementation.

### R2. Android ADRs

- ADR-0010 (baseline app blocking) is accepted on emulator evidence. Physical devices are tested in the final validation task [T156](../../tasks/T156-validate-on-physical-android-devices.md) (Q5); if a mechanism fails there, the ADR is revisited.
- ADR-0012 (website filtering) is accepted for consented address-bar filtering only, under OD D3 and D4; the VPN design is withdrawn.
- ADR-0014 (advanced capabilities) is accepted. Each mechanism counts as unverified until its implementing task shows it working on an emulator; devices are checked in T156.

### R3. Windows ADRs

- ADR-0011 was accepted earlier on 2026-12-16 (Q5).
- ADR-0013 (strict-mode boundaries) is accepted. The owner: "Риск с администратором не проблема" — bypass by an administrator using Windows' own powers is an accepted limit.
- ADR-0015 (keywords and website sections through a URL-only browser extension) is accepted. The live browser observations of T116 remain open as evidence, not as a gate on the ADR.
- ADR-0016 (notification suppression through UserNotificationListener) is accepted. The prototype evidence of T117 remains open, not as a gate on the ADR.

## S. Delegated implementation decisions - 2026-12-17

**Authority.** In chat on 2026-12-17 the owner requested continuation of FocusManager by subagents, tests by subagents, provisional acceptance of completed tasks, and one file for decisions. Sections A-R retain their original provenance. Entries below are agent decisions, not additional owner answers. A task marked `done` under this instruction has evidence for its own criteria and checks, not owner sign-off on a mechanism, milestone or release. Earlier specific holds and conditions still apply.

### S1. T006 hosted CI

Use the accepted T154 job rather than asking for another push or requiring the former unfiltered job. The [T006 evidence](../../tasks/T006-add-ci-workflow.md#result) ties hosted success to `main` at `9597883` and verifies the unchanged SDK selector. A local pass alone would not meet AC1. The delegated acceptance covers the workflow, not CI validation of subsequent local commits.

### S2. T157 research only

Accept the [assessment](../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md#result), not implementation. AC3 requires the recommendation and explicit questions in [WIN-010](platforms/windows.md#win-010-agent-as-a-windows-service), not an answer. Neither assuming a service nor adopting the no-service recommendation is justified: the isolated standard-user tests are not a usable end-to-end arrangement, and no tested option prevented termination by a default administrator. Retain the R1 presentation and owner choice before T048, including the R3 boundary. Q1 sets build 19045 as the support floor; the Windows 11 observations are not evidence for it.

### S3. Test environments (owner instruction)

On 2026-12-17 the owner explicitly required checking what exists first: use the existing Windows test VM and Android emulator, not new duplicates. Inspect the available fixtures and preserve their source state; use only isolated synthetic data. If a necessary fixture cannot be located or safely reused, record the missing evidence rather than modifying a personal profile or silently substituting another environment. This does not lift J1 or authorize physical-device checks before T156.

Operational choice by the test agents: the existing Windows guest needs stable free host memory of at least 6.5 GiB with builds paused, leaving headroom for the host. A failed preflight means defer the live check, not reduce isolation or interrupt unrelated processes. The resource threshold is a local scheduling precaution, not an owner requirement or a product minimum.

### S4. Parallel ownership and evidence boundaries

Use disjoint task areas, not concurrent edits to broad `contracts/**` or `tasks/**` globs. T047 owns IPC schema, generator, IPC types, contract README and IPC tests. T151 owns the profile schema, profile examples and validator, not IPC. T122 owns the browser-restart note and relevant site/content sections; T111 owns Android files. Workers edit only their own task records. The intake agent checked the scoped task declarations, direct and indirect dependencies, and changed paths for conflicts. Serialize overlapping profile migrations, vectors and schema updates, then recheck the combined outputs. A branch passing in isolation is not combined verification.

### S5. T047 wire contract

- Owner basis: ADR-0009 D9 and K1 Q9/Q16(a) require compatible envelopes and truthful enforcement status. T157 does not gate this contract. The [T047 results](../../tasks/T047-add-contract-versioning-and-agent-info.md#result) verify the wire output, not a running server.
- Agent choices: keep existing commands 0-3 and append `GetAgentInfo` as 4 rather than renumbering. Absent version means v1, not JSON null. Omit new optional fields when absent; preserve legacy nulls. Use explicit string codes, ignore unknown additions and reserve mutually exclusive command/success fields. Return caller enforcement and all category states together or omit the group, so an old peer cannot look inactive. Discovery exposes only version, inclusive protocol bounds, platform and unique capabilities.
- Keep one UTF-8 request and reply per connection instead of multiplexing. Bound each JSON payload at 1 MiB, concurrency at eight connections and agent reads and writes at one second each, within the existing three-second client budget. T051 must enforce and test these limits. T014 owns event delivery.

### S6. T122 evidence for restart and navigation denial

E1.1/E1.2 require immediate restart. The implementation target is not an observed result. A process kill, configured startup URLs or eventual policy refresh would not establish safe tab restoration or strict navigation denial. Require synthetic normal/private profiles, an independent warning, proof that no page is exposed during restart, recovery without a restart loop, and comparison to the initial N1 state for each family. Treat missing evidence separately per family. An unavailable extension under ordinary rules does not prove strict behavior.

The [T122 assessment](../research/windows-browser-restart.md) therefore remains partial. Offline SHA-256 comparison confirmed archived T013 harness restoration only. The powered-off 4,096 MiB guest needed 6,656 MiB available including host headroom; idle samples reached only 4,436-4,466 MiB. Keep T147 gated rather than testing against personal browsers or claiming a restart method from policy exports. G-ISO-1 remains option A under R1.

### S7. T111 Android baseline

The Android agent selected an implementation under R2 and ADR-0010: observe package transitions only during a local active session. Use UsageStats as the fallback; on API 29+ check permission before opening a blocking activity, never render a blocking overlay. Make accessibility optional with separate revocable in-app consent and OS enablement, without window content, analytics or network access. Report degradation and empty categories rather than implying protection. Recover only from active local Room state; keep Home accessible. No anti-disable or anti-uninstall controls. The Usage Access app-op still needs a user grant despite its narrow manifest lint exception. Start with a short lifecycle query, looking further back only for a missing foreground signal (bounded by boot and 24 hours); keep only the current package. Accessibility without Usage Access cannot establish the already-foreground package before a new signal. Verify with existing emulators; no physical-device claim.

Review correction: resolve critical protected roles again before a denial rather than freezing launcher, dialer or input-method exclusions at session start. Ignore stale foreground observations across asynchronous checks. If calling features, prior role evidence or unknown support indicate risk, require a current default dialer plus either a system dialer or a trusted emergency handler. An ambiguous empty query is not proof of a tablet. Permit the app and report degraded protection when the role check fails. An attempted launch is not a displayed denial; require an acknowledgment from the actual blocking screen. Report missing evidence or inaccessible roles without claiming successful protection. Expire an unacknowledged display token after 1.5 seconds and avoid retrying the same observation; allow a new foreground observation with a minimum 500 ms between launches instead of a retry loop.

### S8. T151 local protection migration

Q2 sets password, recovery, friction and allowance rules. The shared-domain agent selected the following implementation. Count Unicode scalar values without normalization. Use the owner's Russian phrase and its fixed English counterpart ("I deliberately disable protection") rather than a user-supplied recovery phrase. Select one local allowance per device and OS user, not a synced preference. Preserve the existing use ledger and archive only legacy allowance and friction scalars per profile. Among non-deleted profiles currently using strict protection (not dormant strict settings on another level) prefer enabled settings, then shorter waits, then ordinal profile ID. Require the historical JSON types and bounds before selecting: malformed rows, stringified settings and boolean versions cannot override a usable setting. Preserve an all-disabled selection and use defaults only with no eligible settings. Clamp excess legacy values to the new ceilings while retaining the originals in the archive. This avoids silently removing an available exit or stalling migration for a manual choice. Do not charge a changed allowance after a stale wait; require final confirmation.

### S9. T134 profile IPC compatibility

The contract agent reconciled the picker with [Q4](#q4-profiles-folders-and-default-exceptions). Q4 supersedes L6: File Explorer stays fixed, Clock and Calculator remain removable and protected components cannot be changed. Packaged apps require package family name and application ID. The T131 discovery result lacks the application ID and the existing desktop profile rule only represents paths. T135/T137 must carry the manifest app ID and evolve the canonical schema; do not make up filesystem paths. T137's earlier Q2 question is settled. T134 uses canonical external profile references; regenerate both languages and rerun schema checks after profile model changes. Keep T132/T134/T135/T136 with T017/T018 in the same eventual main integration batch.

Agent choices: retain v1 commands 0-4. Commands 5-17 require the advertised `profiles` capability and a command-specific `replyTo` on success; use new rejection codes for new callers only. At coordinated cutover, legacy controls that can no longer be honored return `Unavailable` instead of silently targeting another profile. Return an ordered outcome per requested profile; the agent, not the client, computes last-used history under Q4. Keep canonical embedded documents strict while permitting additive envelope fields. This is a contract, not live support.

T134 review correction: forbid event framing and non-null legacy status or whitelist payloads on the 14 new error codes without rejecting existing v1 legacy error shapes. The scoped contract check covers all new commands. Eight pre-existing Integration-tagged legacy cases exercise only commands 0-3 and generic failures, not new profile behavior. Preserve all eight tests; their unfiltered host run remains an explicit T047 gap.

### S10. T017 desktop build boundary

The desktop and integration agents selected a bounded Windows build over the alternatives of unconditional UI compilation or omitting the UI job. T017 scope item 7 now applies because T006 is accepted. Keep a separate, path-filtered Windows desktop clean build rather than expanding every .NET run or replicating reliable local tests. Pin actions, restrict permissions to content reads, bound job duration and cancel superseded work. No push or hosted run is authorized. Linux stays deferred.

The desktop agent selected a locked npm graph and a temporary official Rust 1.100.1 MSVC toolchain with existing VS and WebView rather than a persistent installation. The Rust client checks ownership of the acquired local handle before exchanging data, uses identification-only access and requires the explicit `studyMode` capability before controls. Compile the real endpoint only with embedded assets and no fixture; require the exact bundled HTTPS origin for WebView navigation and invoke. Neither default Vite nor its tray can use real IPC. A separate debug-only synthetic namespace does not enforce anything; compile-time guards disallow fixture or unbundled release builds. There is no insecure legacy fallback. This does not resolve R1 or verify T052. The bootstrap ID `com.focusmanager.desktop` follows the Android namespace and is not release registration.

S7-S10 describe implementation choices, not acceptance. Consult each task's checks and remaining evidence before relying on the result.

### S11. Next shared work

The integration agent chose T153 and T152 because T130/T131 and T104 are done, and Q4/Q3 settle their behavior. The broad original areas overlap. Before parallel work, limit T153 to profile sessions, the SQLite device-local profile store, Windows app defaults, their tests, startup vectors, profile/app specs and the T133/T153 task records. Reserve statistics code and tests, profile schema and mapping, migrations, statistics vectors and the statistics spec for T152 after the T134 generator handoff. One integration writer reconciles the shared vector README. If actual edits would overlap, serialize them instead. T149 and T150 share trigger contracts, vectors and tests; run them in order rather than risking divergent contracts or migration numbering. This sequencing does not relax acceptance checks or mark tasks ready.

### S12. Delegated task acceptance and reporting

The owner's 2026-12-17 instruction to **provisionally accept completed tasks** is explicit acceptance authority for task outputs, not merely a request for implementation. The contract and desktop agents independently agreed on this reading. The integration agent applies the [task lifecycle](../engineering/TASK_FORMAT.md) and the evidence boundary of [T120](../../tasks/T120-record-delegated-acceptance.md) and [T148](../../tasks/T148-record-second-delegated-acceptance.md). A separate final human sign-off is not required for every such task. This is delegated acceptance, not a claim that the owner personally tested or endorsed the result.

- A worker submits a verified candidate for review. The integration agent may record `done` only after all in-scope criteria and required checks pass, independent review has no unresolved finding, and no owner-only choice or acceptance gate remains in that task. Record the accepting agent, date, delegated scope, evidence and limits in Result. The owner can reopen a delegated result. Do not waive an explicit owner gate or treat a product recommendation as approval.
- A usable result with a missing required check remains `partial`; a fully verified result still awaiting acceptance remains `review`. Consuming a verified subset never closes its source task. Other tasks' deferred work is not part of this acceptance.
- Count only transitions to `done` toward the owner's update every three closures. The starting count for this instruction is 69. Cancelled, partial and review tasks are not closures.

### S13. T153 startup state and fixed default

Under Q4, the session agent derives last-used from distinct readable active manual sessions, not the most recent request. A successful manual addition or removal refreshes the projection; automatic starts do not change it. SQLite updates session and selection atomically rather than risking a torn second write. Preserve explicit choices and the launch toggle. Read legacy incomplete histories from surviving manual rows without writing; if no valid manual row survives at startup, return an empty effective list rather than replaying obsolete raw IDs. Keep the underlying preference row unchanged on read. At startup, observe last-used manual sessions without any insert and report only surviving rows as already active. A second handle can end a session after selection, so even a supposedly harmless conditional insert could resurrect it. Only explicit startup can create an automatic session. A deliberate end of the last manual session writes an empty selection. Keep the canonical Explorer key fixed, ignore pre-existing removal overrides without deleting them, and reject new overrides. Identify the installed executable, not an entire folder; Clock and Calculator remain removable.

### S14. T140 before T070

The dependency reviewer prioritized profile storage over the blocked-notification inbox. T140 consumes the tested Room session and recovery entry-point shape, not T111's outstanding live API 26/29/36 observations. Record that exclusion in T140 Scope before starting and verify persisted multi-profile sessions after a simulated restart. Keep the existing Android baseline runnable until coordinated T141/T142 adoption; do not dual-write or infer live recovery from a storage test. The reviewer proposed a forward Room migration with no seeded profiles or sessions, retained ordinary overrides, auto-start off by default, and one authoritative active-session table. Compare fresh and upgraded synthetic schemas, enforce edit checks in the write transaction, and exercise two independent sessions after reopening the file. T070 also edits Android storage and still needs an active profile toggle, listener permission, inbox access and bypass checks. Serialize these changes and keep T156 deferred.

### S15. T152 historical statistics

The owner set record-time zones, protected-duration completion, current-day grace and profile rest weekdays in [Q3](#q3-statistics). The statistics and review agents chose the following details, not additional owner answers:

- Count a qualifying day immediately. On an unqualified day, require every profile represented by a completed session record by that date and not then deleted to have the weekday off. One profile's day off cannot hide another profile's missed workday. Ignore unused profiles; an empty set does not grant an automatic rest day.
- Keep local effective dates, including deletion markers. An initial delayed delivery cannot establish an earlier schedule, so snapshot the rule on first recording rather than backdating it to completion. Later edits use the device clock, not remote sync metadata. Never move an edit before the latest effective date, today's date in the previous rule's calendar, or the latest device day observed during current progress reads. Keep one date locally, without identifiers or read history. Update it only for current progress with existing sessions, never for a hypothetical query. Use the same transaction to check whether the repeated local day already closed; suppress grace in that case, without iterating through a future date or changing a hypothetical query. Clear the stored date with local statistics. Do not exempt large jumps: after a bad forward clock correction a saved preference may not affect statistics until that date catches up, but a two-day bypass would let a later edit rewrite closed history. A still-open day may be updated. This cannot reconstruct unseen travel.
- Assign overlapping UTC time to the earliest start, then ordinal session ID; charge only uncovered tails to avoid duplicate minutes across calendars. Resolve the saved zone with the captured offset as a consistency check, allowing daylight-saving days of 23 or 25 hours. If lookup fails or the offset disagrees at capture, use the fixed offset. For unzoned legacy data use the migration device zone at each start or attempt, and local noon for date-only usage to avoid midnight transitions. Historical device zones and schedules cannot be reconstructed.

### S16. T149 independent daily usage

Q1 determines union charging, individual daily histories independent of enabled limits, target-only blocking and every deliberate open or denial. The limits agent proposed retaining compact disjoint monotonic spans keyed by target, captured device date and boot. Compute a group's usage from the union of current members per boot rather than summing overlapping seconds. Do not silently drop history after two days or four boots: rollback and later grouping require exact geometry. Split spans at capture-time midnight; do not reassign old spans after zone changes or infer unobserved pre-shutdown usage.

A deliberate launch is one event, not one charge per matching rule. Count unrestricted and Nth allowed launches, record each denied attempt separately, skip technical restarts and helpers. Report exhaustion as target identifiers and typed reasons, not a profile start, even for legacy active limit reports. This touches the T089 combination contract only; it does not depend on minimum-build IANA or test platform capture.

SQLite v10 follows v9 without rewriting older migrations. Preserve v7 counters and anchors; some old rows contain only a mutable rule ID or a pooled union, not the original targets. Never multiply a group union across members or assume today's binding was yesterday's. Restore proven attribution and count disjoint post-upgrade coverage only once. If attribution cannot be established, report unavailable history instead of inventing a fresh allowance or broad block. Prove nonempty upgrade, reversal on failure and reopening before calling this continuity verified. Keep local per-day facts, not raw window or tab streams, and deduplicate only exact redelivery by attempt identifier, not time.

Derive time counters from the indexed span union rather than maintaining a second total that could drift. Launches and denials use direct per-target/day counters, committing opaque delivery receipts in the same transaction. Both date queries are indexed. The profile and IPC schema do not change for this internal activation reason.

Legacy uncertainty cannot undo conclusive current usage. Once independently verified new counters alone reach a limit, report that scoped exhaustion and durably count each subsequent distinct denied attempt, even if old totals are ambiguous. A missing or unreadable current counter is not such proof. Test the transition from no limit to a new limit, repeated delivery and a reopened store.

Keep pending admissions in order. A previous unresolved admission cannot prevent a distinct known denial from being recorded: denying the latter never consumes admitted allowance. Bypass only the ordering wait, not the current counter and receipt validity checks. Preserve the earlier unresolved event unchanged.

### S17. T150 device schedules and unavailable network

Under Q1, the schedule agent chose a new profile version with explicit `allDay`, no per-window `timeZone` (not even null), and equality rejected unless all-day is explicit. Reuse T089's device calendar and first-occurrence DST boundaries instead of adding a second clock. Preserve enabled state, weekday and wall-clock values for valid unequal legacy windows. The old evaluator ignored any stored zone; converting to an instant or disabling these schedules would move or remove an existing block. Preserve removed metadata locally. Equal endpoints were inert: never upgrade them to an active all-day block. Prefer local archival with a visible repair note to a disabled all-day placeholder that a single toggle could turn into an unintended block. Keep original values available for explicit repair and verify the actual migration path.

Missing permissions or unreadable Wi-Fi are not confirmed departures. Preserve only a previously active, unsuppressed network reason in an existing friction, password or strict session without extending a finite deadline. Normal may end if no other reason remains. Unknown state cannot start or revive a session. Confirmed wired-only, mobile-only or VPN-only connectivity is not Wi-Fi. Preserve existing manual reasons. The minimum Windows build test and editors are separate.

The implementation agent chose portable schema conditions over a validator-specific equality extension. Compare each of the four time digits, and reject equal endpoints unless all-day is explicit. SQLite v11 archives affected original windows locally by profile and position; remove inert equal endpoints rather than leave an all-day toggle. The editor still owes a visible repair path. Never synchronize the archive. An unreadable or future profile is not migration input.

Review of [T150](../../tasks/T150-apply-owner-answers-to-schedules-and-combination.md) exposed an extension of the disconnect grace during observation loss. Retain one protected deadline from the first confirmed loss, not a new minute after each unknown observation. Clear the owned reason at expiry even under continued loss. Repeat expiry for a missed terminal update. Never transfer ownership to a different occurrence or a replacement session.

### S18. T086 Opera policy candidate

ADR-0011 was accepted under Q5; Opera and GX are one family. The Windows agent chose an isolated Chromium-list candidate with in-memory writes and restoration tests rather than a second mechanism or premature production enablement. Keep the candidate outside runtime registration. Preserve existing unsupported handling for the executable and launcher: removal before proof risks a gap during active sessions. Verify N1 restoration, session scope, restart and the actual family matrix in the existing isolated guest before treating the family as supported. A fake backend does not verify OS registry or browser behavior.

Review correction: check cancellation before touching the replacement lists, but once clearing the block list begins, restore the complete blocking list before observing cancellation again. Otherwise a cancelled reapplication using an earlier backup could leave the wildcard missing. Preserve existing backup ownership and verify ordering without touching the real registry.

S16-S18 describe scoped implementation choices. Task evidence, not this record, determines which parts have passed.

### S19. Android data, editor and enforcement handoff

The Android agent chose an additive Room v4 migration rather than importing a development list as a seeded profile or destroying previous rows. Use a single transaction to enforce the edit guard and mutate a profile. Store sessions by session ID, check for any existing session of the profile in the same transaction before a manual or startup insert, return an already-active result without adding a second reason, and derive last-used from currently active manual rows. Preserve explicit selection separately. A tested database alone does not replace T111's singleton in the application. The T142 handoff in [S23](#s23-t142-supported-sessions-and-a-usable-normal-exit) completes Scope item 4, not live OS verification.

In this handoff, T141 owns screens, view models, localization and feature tests, not the live application entry. Do not mount new session controls beside the old ones. T142 owns the single application-level hookup, including the activity, service and existing recovery receiver. Route every live reader and writer through the same repository without copying state back into the legacy singleton. This includes active-session guards on ordinary exceptions and the detection panel. T141 uses an abstract command port. T142 owns the repository change and tests for `endNormalSession`: read the authoritative session and its protection level in the same write transaction as the end. Reject non-normal or unknown protection until T103 authorization exists. Do not expose a raw fixture end operation in application wiring: a disabled button alone does not enforce this rule. Check start, change, last-end and restart together, including absence of a second writer, before adopting the combined result. Preserve the old tables. JVM tests do not establish OS behavior.

For T144, [Q4](#q4-profiles-folders-and-default-exceptions) resolves the old T032 question: boot or the first user opening after boot, not every process creation. Keep an idempotent once-per-boot decision separate from unconditional recovery of active sessions. An explicit opt-in may start missing profiles, but last-used must not resurrect an ended one.

### S20. T144 once per Android boot

The Android reviewer chose [Settings.Global.BOOT_COUNT](https://developer.android.com/reference/android/provider/Settings.Global#BOOT_COUNT) over a wall-clock or uptime approximation. After T142's single-writer switch, use the same local transaction for the existing boot receiver and the first visible activity. Claim a strictly newer, trusted nonnegative boot number, read the current preference and start only eligible missing sessions. Claim even when the preference is off, empty or last-used, so changing a setting cannot invent a second launch. A missing, inaccessible or regressed count must neither create sessions nor reset the marker.

Keep the claim local to Room; no sync or extra permissions. Preserve active sessions regardless of the preference or marker. Skip missing, already-active and unsupported protected selections rather than lowering protection. Start service reconciliation after commit. Even if that fails, the next visible opening can reconcile committed sessions without inserting duplicates. Validate concurrent signals, rollback, recovery and replay independently of live OS delivery.

Store the marker in its own Room v5 row, not on the preference that the editor replaces. An actual zero is a valid first provider result, unlike an absent setting (compare [AndroidX BootCountUtil](https://android.googlesource.com/platform/frameworks/support/+/1bffb18b59ca26c429076a6b0a7c16f08cba859c%5E!/)). Regressions, including a later zero after seven, do not count as a reboot. Check the stored SQLite type and integer bounds before conversion. A damaged marker must not turn into a smaller number or a missing row, nor be overwritten.

Only explicit opt-in starts missing readable Normal profiles. Check all raw active IDs, not just those currently eligible for enforcement; keep last-used observational under Q4. The storage transaction is independent of recovery of valid sessions. The Android agents verified these decisions with synthetic data; no device boot or foreground-service guarantee follows.

### S21. T141 profile editor and command boundaries

The Android agents chose one profile mode for both application and site rules. Reuse the T110 picker and T112 editor, hiding the site's second mode selector only on the profile route. Report empty categories independently. Use a Room-backed snapshot for the editor and an injected start/end command for session operations, not a second application route or direct session deletion. Refuse unavailable protection in the view model and recheck in T142's write transaction; a UI check cannot prevent concurrent changes. Keep non-normal starts and ends unavailable until T103 supplies authorization.

Under [Q4](#q4-profiles-folders-and-default-exceptions), show last-used from surviving manual rows. Preserve explicit choices and the off-by-default toggle independently. Saving settings must not start a session. The original editor described the T144 gate; after adoption it describes the actual launch policy, not guaranteed boot delivery. Test the screen model, persistence and both locales without a debug host. [T141](../../tasks/T141-implement-android-profile-screens.md) records the verified scope; mounting and actual API 26/36 rendering require separate evidence.

### S22. T114 browser classification before Accessibility integration

The Android policy agent separated pure matching from real browser observation. A nonempty active restriction and an independently confirmed browser are prerequisites. For Chrome, require separate address-bar consent, exact package `com.android.chrome` and resource `com.android.chrome:id/url_bar` before requesting text. Do not fetch text from other nodes or other browsers. Confirmed but unverified browsers are unsupported, not equivalent to unrestricted sites. A missing or unreadable address remains unavailable, not allowed or denied.

Isolate the outer web authority before matching with T112 so nested links do not determine the host. Reject malformed bracketed literals locally without DNS or broadening T112. Keep only the decision, not a browsing record. This proves neither that the node belongs to a navigation rather than typed text nor that a browser is blocked. Require real consent, source and window validation, unsupported-browser enforcement and the [T114](../../tasks/T114-implement-android-browser-accessibility-site-filtering.md) runtime matrix before claiming site protection. T143 owns composition over multiple profiles.

### S23. T142 supported sessions and a usable normal exit

The Android agents distinguished the complete stored session set from what T142 can safely enforce. [Q4](#q4-profiles-folders-and-default-exceptions) makes a known active selection a read-only no-op, including when already protected. Only new starts require a supported normal profile. Keep raw active IDs for the edit and default-exception guards. Do not convert a persisted protected or unknown profile to normal, apply a restriction whose exit path is not available, or erase that record. Until T103, apply only supported normal rules and display the unsupported state separately.

Review exposed a failure mode in which the service could enforce one normal profile while another undecodable row disabled the entire editor. Preserve a readable path to the guarded normal exit. Scope an unreadable startup choice to that control, without resetting or overwriting it. Require tests combining readable and unreadable rows, plus restart and already-active requests. Service startup is separate from saving state: a successful Room write is not proof of enforcement or OS delivery.

The independent reviewer cleared [T142](../../tasks/T142-adopt-profile-composition-in-android-app-enforcement.md) at `8339a1f`. The integration agent verified the active command, edit guard, service and receiver paths and counted 125 tests per variant in the integrated build. T140 acceptance covers one stored authority and synthetic restart, not T142 on-device enforcement.

### S24. T093 timer and vector boundary

The timer agent chose a pure clock port and a reusable test loader before runtime wiring. Reuse the existing Gradle input directory rather than copying vectors. Reject a missing file, unsupported version, wrong suite, incomplete groups or duplicate case IDs. For session timers only, separate same-boot elapsed evidence from trusted time after a loss of continuity. Key expiry acknowledgments by generation so a delayed callback cannot mark a replacement as reported. Keep listener delivery outside the state lock.

This split does not drop any [T093](../../tasks/T093-implement-android-trigger-runtime.md) suite. [S25](#s25-t093-schedule-network-and-combination-parity) and [S29](#s29-t093-target-histories-and-reliable-retries) cover the remaining pure vector suites. Room and OS integration remain separate verification work. T102 may reuse only the reviewed clock evidence and loader, not timed-session restart credit for a visible exit challenge. Reboot, alarm and sleep behavior still need the specified emulator checks.

### S25. T093 schedule, network and combination parity

The Android agent chose explicit zone rules over the default local-time conversion. Use the transition instant for a gap, including a half-hour gap, and the first occurrence in a fold. Device local time controls admission, not the countdown of an already established schedule. Round a positive fractional millisecond upward. Use only monotonic continuity for that remaining duration; do not borrow the trusted-wall reboot rule for session timers.

Carry [T150's bounded grace](#s17-t150-device-schedules-and-unavailable-network) through observation loss. A terminal report may repeat after missed delivery. Never transfer a network reason to another occurrence or a later session without a fresh match. Keep the command port serial and non-reentrant. A normal return means an authorized, committed change. A rejected action, including a strict start with no qualifying deadline or authorization, must fail rather than simulate a committed start. The synthetic port does not enable device enforcement.

The integration agent accepted the reviewed domain boundary at `f4cd9b1` for further work only. The target-level budget and launch logic uses the existing shared vectors. Keep T102's clock and loader unchanged. Do not create or retain a profile session merely because a target allowance is exhausted.

### S26. T102 protection decisions and recovery accounting

The Android domain agent reused only the [T093 inputs](#s24-t093-timer-and-vector-boundary), with a source check excluding Android and AndroidX imports. Credit only visible elapsed intervals with continuity evidence. Device dates select quota periods independently; neither wall-clock adjustment nor a timer's trusted downtime policy can stand in for visibility. Follow [Q2](#q2-protection) and the T151-adjusted vector counts rather than the old case inventories.

Preserve the C# stored-code representation using explicit UTF-8 bytes and HMAC-SHA256 for PBKDF2, not provider-specific password conversion. Compare derived bytes in constant time, count Unicode scalars and keep credentials out of diagnostics. A damaged wait and a damaged allowance ledger are different: the former cannot grant time credit; the latter cannot authorize a fresh allowance or debit. The host must recover or report the affected loss under B7 rather than silently invent usage or hold unrelated sessions.

Require unchanged settings after the wait. Confirmation must atomically recheck the selected session and device allowance, end only that session and charge once; cancellation never consumes quota. The domain fixture is not a persistent transaction. The T103 adapter still has to provide that boundary and usable exit paths. Do not switch on protected starts from this result.

### S27. T143 composition without browser access

The Android agent chose one T139 composition over the current T142 readable Normal snapshot, not a second global list. Multiple active causes for one profile are valid, but each distinct active profile must have exactly one corresponding rule row. A stale, incomplete or duplicate rules snapshot is not authority to classify a browser or access text. No website restrictions means no escalation, including for unsupported browsers.

Retain [the T114 classifier limits](#s22-t114-browser-classification-before-accessibility-integration). Resolve unsupported browsers without reading any address. Even for the exact package and resource, require affirmative disclosure consent, verified browser window, focus and committed navigation before the lazy fixture read. Typed input is not navigation evidence. The reviewed adapter makes classifications only; it does not add a production caller, OS permission or denial mechanism.

### S28. T059 keep the account-switch option unavailable

The Windows research agent found no documented candidate that supports only one consenting OS session and preserves recovery for everyone else. Hiding an entry point or observing a session change is not control over sign-in. A device or account policy has a broader scope than K1 Q15 allows. The [reviewed comparison](../../tasks/T059-research-optional-windows-account-switch-restriction.md) records these limits and the evidence needed before reconsidering them.

Leave the option unavailable rather than broaden the owner's isolation requirement. This is a provisional engineering conclusion, not owner approval, an implementation ADR or a claim that every possible mechanism was disproved. No live test or host setting change was authorized by this assessment.

### S29. T093 target histories and reliable retries

The Android agent followed T149: attribute each observed interval to a target and captured device date, even if there is no limit today. Keep monotonic interval geometry per boot so overlapping usage across group members is counted once. A zone change or a new rule must not move history between days. Exhaustion applies only to its target, not the entire profile.

A retry is the same attempt only when its opaque identifier, target and day match a valid receipt. An inconsistent result is unavailable, not fresh quota or a denial copied from another attempt. Preserve unresolved admissions in order, including pending state on a failed write. An independently proven denial may be recorded while an earlier admission remains unresolved because the denial does not consume admitted quota. The Kotlin tests use synthetic stores; Room durability and trustworthy observation remain separate work.

### S30. T115 distinguish detection from advisory warnings

The Android agent reused T111's detection policy rather than maintaining a second precedence table. A connected Accessibility service alone does not demonstrate user consent. Without Usage Access, the consented Accessibility route observes new switches but does not establish the initial app. The fallback needs overlay permission on API 29 and later. Keep unknown observations explicit wherever plausible completions could change the result.

Notification delivery and battery restrictions are separate from the app detector. Report those warnings without treating them as a blanket loss of enforcement. Keep website capability unavailable until the live T114 path exists. [T115](../../tasks/T115-implement-android-permission-onboarding-and-battery-guide.md) tests synthetic facts only; it does not query settings or add permissions.

### S31. T103 account for a single authorized exit in local storage

The Android storage agent chose an additive Room v6 migration over deriving past authority from today's profile. Preserve all v5 tables and the T144 boot marker. Store the immutable protection snapshot with its session. Check the expected profile revision and verify that the serialized snapshot can be read back before inserting either row. Do not infer a legacy session's missing snapshot.

Bind the local exit handle to its session and wait kind, identity, required duration and settings revision. A stale handle must not delete, overwrite or confirm a replacement wait, even after the same settings are selected again. Validate SQLite storage types and full integer bounds before converting singleton IDs. Corrupt or unsupported data does not authorize a debit and must not be silently reset.

Keep allowance use keyed by device date, not elapsed wait time. Recheck the selected session and its finite deadline in the same transaction as the debit and end. Roll back both on failure; do not debit a cancellation or a second concurrent confirmation. Keep these storage adapters disconnected from live controls until T103 supplies the platform clock, visible exit path, disclosure and B7 recovery. The synthetic checks do not demonstrate OS delivery or protection against disabling or uninstalling the app.

### S32. T107 count observations without rewriting history

The Android statistics agent reused the shared T152 examples rather than inferring activity from missing Usage Access. Take explicit observations only. Resolve a recorded zone if it agrees with the captured offset, otherwise retain that fixed offset. Attribute overlaps in UTC by earliest start then ordinal ID before clipping to dates. Measure actual elapsed duration, add subsecond portions and floor once for the total. Keep usage on its captured date.

A profile participates from the first recorded completion of any outcome. Only a qualifying completion of at least 900 seconds earns a day. Automatic rest needs all participating profiles to be off, with deletion distinct from a zero weekday mask. Explicit rest is preserved separately. The observed-date floor can close grace on a repeated day without projecting the streak beyond the requested date.

The shared fixtures do not cover every historical clock transition. A civil date can leave and re-enter the same UTC interval (Goose Bay, November 2009); revisit the contiguous-day assumption across both platforms before claiming general parity. The calculation does not establish data availability, permissions, collection, retention or deletion behavior.

### S33. Local branch promotion and evidence

**Owner direction, 2026-12-17:** merge finished branches into local `main` and remove their branch names. This does not authorize a push. The accepted integration commits include deliberately consolidated task metadata. Do not apply the same patches twice or rewrite the owner's history to remove their original branch names.

**Integration safeguards:** promote only an independently reviewed and tested checkpoint by fast-forward from a clean, unchanged main. Verify each finished topic's exact file changes against the integration commit where they landed, checking acceptance-note differences separately. Preserve the original refs and commits in a verified local Git bundle before removing branch names; retain detached evidence directories. Exclude user branches, active work and any unverifiable tip. These steps do not accept an incomplete task, select the R1 mechanism or retire the legacy Windows controls.

### S34. T107 local history and proved synthetic application intervals

The Android statistics agent added four tables in Room v7 without modifying or backfilling any of the 17 existing tables. Session history does not depend on a surviving profile row. Bind an existing session ID to its original profile, start instant and capture zone/offset. A matching recovery can refine the recorded result and durations, but a conflicting identity cannot move prior history. Deduplicate application attempts by exact opaque event ID, never by close timestamps. Retain records without age-based expiry. An explicit clear is one transaction affecting only the four local statistics tables, including usage receipts; a future live producer must stop and discard pre-clear work before it can be connected.

Treat a complete, bounded synthetic interval on one monotonic epoch as input, not as an Android observation claim. Require proved continuous access and coverage, and reject the interval after a recorded access loss even if access returns by the end. Distinguish a covered empty interval from unavailable evidence; no transition or device-state trace is retained. Count only a proved eligible application surface while unlocked, applying the five-minute idle limit unless media is independently verified. Elapsed time sets duration; the capture instant, zone and offset set local dates. Reject a backward transition that re-enters the previous civil date rather than writing a guessed bucket. Persist nonempty totals and an opaque capture receipt together; a duplicate receipt changes no totals. Disjoint source intervals are an input contract, not an inferred fact.

This slice verifies local storage and injected observations only. It does not activate collection, inspect permissions, intercept websites, infer previous measurements, change rest-day settings, expose a clearing UI, or verify an emulator. The existing T093, T111, T115 and T103 native gates stay open; T108 can use only the tested local reader and distinct availability states in a scoped presentation slice.

### S35. T070 suppress repeated FocusManager notice candidates only

The Android notification agent used an opaque typed target identity instead of a label, raw address, message or attempt ID. A known enabled setting, an independently known active session and a nonnegative ordered synthetic monotonic sample are required. Distinguish an unknown setting/session from an explicit off/inactive fact. Within 2,000 ms of an admitted candidate, suppress the same item without moving its window; admit it at the exact boundary. An invalid sample cannot rewrite the window. Expiry prunes old entries. Saturation is a separate unavailable result and cannot evict a still-live target to admit a duplicate. This bounded instance is a tested policy seam, not a production admission or delivery guarantee.

The policy does not read, hide, collect, store or open any third-party notification. It also does not deduplicate statistics or launch attempts. It has no application caller, Android permissions, notification channel, persistent preference or lock-screen surface. T070 remains partial for delivery and the existing inbox, bypass and emulator checks.

### S36. T108 present known statistics without implying coverage

The Android presentation agent used a fake read port with the checked T107 snapshot shape and explicit per-day application usage coverage. Reuse the verified day/week, prior-period, session history, attempt and progress calculations instead of adding another interpretation of rounding, session outcomes, overlap, rest days or ancient history. Only a completely observed day can display a measured zero. Missing, denied or incomplete days provide no fabricated amounts; a partial week is not presented as a complete baseline or comparison. Last confirmed selection wins when reads finish out of order. Source values and EN/RU text remain separate from typed view state.

These are scoped view-model and resource checks, not a mounted screen or adopted repository. Do not wire device observation, permissions, clear/rest-edit controls or networking from this slice. Before a live mount, run unbounded history computation off the UI dispatcher and reuse bounded daily calculations where feasible; verify actual rendering and the expired or unavailable access states in the existing device matrix.

### S37. T103 distinguish unsupported protections from unverified app behavior

The Android disclosure agent maps the accepted consumer Android boundary to typed warning states and matched English/Russian text. PROT-007 uninstall prevention and PROT-008 device Settings control are unsupported, and FocusManager does not prevent disabling the app. Strict in-app exit behavior and device-clock resilience remain unverified in the current Android runtime, not certified by the local policy/storage tests. Both the initial setup and a later material change present the same limits; an older acknowledgement, a selected profile or a synthetic fixture cannot upgrade the evidence.

The warning describes platform limitations without giving instructions to bypass blocking, requesting access, opening system screens or affecting enforcement. Android Advanced Protection may limit Accessibility-based features; no claims are made about managed profiles or untested device behavior. These typed warnings and resources are not mounted. Do not enable protected sessions on the strength of this display-only result.

### S38. Show Android permission facts without claiming enforcement

The T115 agent derives status rows from the same injected diagnostic snapshot as the app detector. A missing grant, an unknown observation and a grant needed only on a fallback path are different states. Accessibility for app switches cannot establish initial foreground coverage or grant website access. The notification drawer summary keeps the API 33+ permission, app setting and channel separate. Battery restrictions are an independent advisory.

This accepts the detached English/Russian labels only. No live reader, UI, prompt or Settings action is connected. Keep website capability unavailable and onboarding, OEM guidance and the API 26/29/36 checks open.

### S39. Limit Android notice text to the category and reason

The T070 agent uses confirmed FocusManager-owned block evidence only. A typed reason fixes the category used by the repeat-notice gate. Under E8, a successfully read but absent preference uses the enabled default. An explicit opt-out disables notices; a failed read is unavailable. Neither an unconfirmed event nor a suppressed candidate produces display copy.

The admitted candidate contains only English/Russian category and reason resource identifiers. Do not copy opaque IDs, package names, addresses, keywords, profile details or navigation actions into text. This does not authorize Notification Access, delivery, a persisted preference, the blocked inbox or any third-party event processing.

### S40. Keep Android timer checkpoints local and versioned

The T093 agent stores the existing one-owner timer model in Room v8 without creating a live session. Add one empty timer table when upgrading v7 and retain the prior 21 entities and their rows. Preserve missing monotonic, boot and wall-clock readings and explicit trust rather than inventing elapsed time. Check SQLite storage types before conversion. A save cannot replace a corrupt or unsupported record or a different generation.

The migration test uses the normal database builder. The separate host close/reopen fixture uses a real file and a test-only TRUNCATE journal after a Robolectric WAL setup failure. This does not establish default-WAL recovery, real clock or reboot behavior. Budget and launch ledgers, live scheduling, alarms, Doze and device checks remain separate. Do not start a timer or session on this evidence.

### S41. Render Android statistics without inferring missing measurements

The T108 agent keeps the read-only Compose panels downstream of the verified view state. Use the existing period boundaries, measured values and session outcomes. A missing day is not an observed zero, and an incomplete week cannot support a full comparison. Provide text as well as chart cues in both languages.

These checks establish presentation and resource mapping with synthetic inputs, not a live reader, navigation or a rendering walkthrough. Keep navigation, collection, rest controls, deletion and the API matrix separate.

### S42. Persist the own-notice choice without silently enabling it

Only proven absence of a user choice permits the E8 default. The T070 agent checked the existing private preference pattern against [AOSP SharedPreferencesImpl](https://android.googlesource.com/platform/frameworks/base/+/main/core/java/android/app/SharedPreferencesImpl.java) (blob `a87187b8`, load and commit paths). Some XML or I/O errors can yield an empty map, and memory is updated before disk success is known. A failed read or write must not be reported as a successful opt-in.

Use a separate, versioned local choice in private no-backup storage with one owner, isolated from other settings or consent. Force the two-byte record, atomically replace it from the same directory and verify it before reporting success. Do not replace an unknown format with an older one. An uncertain save suppresses reads in that owner until a verified retry. Malformed input, a missing record with an orphaned pending write and unreadable storage are not a known default. Tests use synthetic directories; they do not prove survival of abrupt power loss. A live settings control, production wiring, delivery, third-party access and device behavior remain open.

### S43. Render the verified Android diagnostics without requesting access

The T115 agent accepts a supplied diagnostic snapshot and displays the existing localized rows for app and website capabilities and separate notification and battery advisories. Do not query or change Android permissions, settings or consent from the panel. Keep website filtering unavailable until the verified native path exists.

The synthetic resource checks and static inspection establish only detached presentation. Actual rendering, onboarding, live updates, battery guidance and the API 26/29/36 walkthrough remain separate.

### S44. Keep the Android own-notice control separate from delivery

The T070 agent renders the supplied E8 preference and accepts explicit opt-in or opt-out intent only. An unknown value or failed persistence must not display a confirmed new choice. The detached control has no settings store or platform notification caller and grants no Notification Access consent.

The synthetic presentation and callback tests do not establish actual rendering, settings adoption or delivery. Keep item identities, producer/channel, third-party listener and inbox, and device checks open.

### S45. Keep Android trigger counters local and atomic

The T093 agent stores the frozen time/launch ledger separately from statistics, timer checkpoints and protection state. Use the existing contract for target/date and boot attribution, touched-interval normalization, event receipt identity, and transactional reads and writes. Android has no historical limit-pool records; the legacy read ports therefore report missing. Do not import statistics or invent a balance. Absence and unreadable data are different. Do not repair or overwrite corrupt or unknown rows on an ordinary feed.

The additive Room migration retains earlier data. The local fixture verification does not establish Android clock or measurement availability, scheduled activation, process restart behavior on devices, actual limits applied by the app or any OS permission. For a typed SQLite lock during acquisition only, allow a bounded cancellable retry. A callback that was entered is never replayed. The host two-handle and forced callback-failure fixtures passed, but do not establish which acquisition retry paths ran or how native contenders behave. Keep the existing Android runtime, on-device contention behavior and device gates open.

### S46. Keep the Android statistics read boundary separate from collection

The T108 agent consumes the existing T107 local snapshot and independent caller-supplied coverage. Stored rows cannot establish that an interval was fully observed. Do not invent a total for lost, denied, incomplete or unknown coverage. Only confirmed complete coverage may show a measured zero.

This is a read-only adapter exercised with synthetic fixtures. It does not expose a route, establish live coverage, connect a collection or deletion path or validate device rendering.

### S47. Keep Android own-notice dispatch separate from platform delivery

The T070 agent sends an admitted FocusManager-owned category/reason candidate only through the dedicated injected own-notice port, never the foreground-service notification or third-party inbox. Unsupported or unknown readiness produces no dispatch. Keep E8 setting and NTF-002 duplicate admission semantics unchanged. A port outcome cannot prove a system notification reached the user.

This is pure fake-sink evidence. No NotificationManager, real channel/permission, system action, listener, log or cross-app data was wired. Keep production adoption and device checks open.

### S48. Keep Android native qualification distinct from synthetic proof

T070 already has a typed own-notice port. The only configured Android channel is the existing foreground session-status channel. Do not reuse or rename it for blocking notices, or treat an additional symbolic name as channel creation, native delivery or the separate third-party listener. The dedicated channel and app settings/producer adoption still need native checks. Keep item identity private, the listener/inbox separate and the T156 physical-device checks deferred.

[S55](#s55-accept-the-mounted-android-profile-screens) supersedes the earlier T141 screen gate. T142's normal-session runtime still needs its separate API 26 and 36 enforcement/recovery checks. Earlier screenshots and offline view-model tests predate or do not exercise that mounted path. Reuse an existing verified isolated fixture if available; do not create or start one just to change a task status. Keep T111's API 29 requirement separate and do not change the acceptance criteria.

### S49. Read only the Android app's own capability facts

The T115 agent separates raw own-app observations from the existing diagnostics policy. A missing or unreadable service or channel is unknown, not denied. Use the existing foreground session channel only to report its independently observed category importance, not the separate own-notice channel or actual delivery. On Android API 33 and later the app-wide check aliases runtime notification permission. Omit that non-independent fact and its row rather than reporting a second denial or an extra unknown. Before API 33 the distinct app-wide visibility observation remains part of the advisory. A genuinely unknown applicable permission or channel remains unknown.

The native facade has no production caller, and the fixture tests use an injected substitute. Do not query other apps, UsageStats events, Accessibility or consent; open no settings or grant prompt. The earlier T111/T114 native limits, separate website consent, API 26/29/36 checks and actual onboarding remain open.

### S50. Validate the no-service direction

Owner choice on 2026-12-17 at 12:34:26 local time (UTC+01:00): **no Windows service; an administrator may end FocusManager using Windows Task Manager.** The owner authorized validating the direction first, not implementing or installing it. This answers the two [WIN-010](platforms/windows.md#win-010-agent-as-a-windows-service) questions under [R1](#r1-adr-0009-windows-service-and-user-session-boundary) and applies the [R3](#r3-windows-adrs) administrator boundary. Do not select or install the service or watchdog-pair alternatives. The administrator case does not waive existing [K1](#k1-windows-service-and-session-behavior) cleanup/recovery requirements or imply an immediate-restart promise. G-ISO-1 option A is unchanged.

[T157](../../tasks/T157-assess-closing-tray-and-task-manager-exit-without-a-service.md) is accepted as research. Its isolated observations for Windows 11 build 26100 do not demonstrate a usable standard-user deployment, recover enforcement, or cover Windows 10 build 19045. The current agent [manifest](../../src/Windows/FocusManager.Agent/app.manifest) requests administrator and the [development launcher](../../scripts/windows/Start-FocusManager.ps1) separately requests elevation. The [WMI process watcher](../../src/Windows/FocusManager.Platform.Windows/WmiProcessWatcher.cs) has no verified standard-user lifecycle. The agent resolves its database, IPC identity and current-user browser policy as its own account; the [production Tauri pipe client](../../src/Desktop/src-tauri/src/windows_pipe.rs) expects a LocalSystem pipe owner. Preserve that trust boundary rather than loosening it to make a no-service prototype connect. A different-account process result does not prove correct user/session routing. The legacy tray Exit still routes to agent stop; closing the desktop UI is separate. An administrator ending a process does not demonstrate restriction cleanup or recovered enforcement.

Minimum staged validation:

1. **Source review now.** Trace the active-session authority and the distinction between UI close, active tray Exit, permitted idle Exit and forced termination in the current tray, agent and session paths. Inventory manifest privilege, user/session identity, pipe access, storage and browser-policy assumptions without changing them. Preserve the need for normal protected-session ending and independent cleanup/recovery.
2. **Next fixture scope, not executed.** Before requesting implementation, define a test-only identity/session and lifecycle harness: one synthetic standard-user owner, no real process-security changes, no actual registry or browser policy, and no credentials. Check active Exit refusal without losing enforcement, idle Exit cleanup, UI close without stop, rejection of a wrong/unconfirmed owner, and that data/policy targets remain scoped. A fixture can disprove a design but cannot attest native Windows behavior. The validation plan itself does not reopen research-only T157 or start a code task: T017 owns the separate desktop UI, T096 owns the existing shared controlled-stop rules, and the legacy agent tray/runtime changes sit in the gated T016/T132/T100 areas. Prepare and approve any fixture code scope before writing it.
3. **Separate future native gate.** A verified isolated standard-user setup on the Windows minimum must demonstrate startup without elevation, correct account/session routing, actual tray behavior and recovery/cleanup if supported. The present unfiltered-suite authorization is not this prototype. Stop on any unproven privilege/routing dependency and revisit the direction before T048 or replacing the architecture; do not silently promote the alternative or claim protection.

### S51. Reuse the isolated Windows test guest and trusted dependencies

The owner separately approved one full, unfiltered Windows solution test for T047, T149 and T153 on the existing [T055](../../tasks/T055-verify-windows-sqlite-startup-and-restarts.md) guest on 2026-12-17 at 12:34:30 local time. At 12:35:20 local time the owner gave standing approval to run that existing isolated test VM when needed and install necessary project dependencies. This is separate from R1 and is not approval to implement or install FocusManager's Windows protection. Prefer verified local caches and use official, project-required dependency sources when needed. Do not use the personal host or user data as a test environment, broaden permissions, bypass credentials, change the existing guest configuration or snapshots, interrupt unrelated processes, push, or treat a product decision as delegated by this approval.

This controlled evidence run concerns the exact clean local main `1c2dacc2d422f16636c0b4d821c123d620c8a249` and one unfiltered Windows solution run, with only ordinary bounded guest writes to the existing active disk. Require the existing intended isolated guest, no shared host resources, an already authorized authenticated test-user connection, release of other heavy work, the [S3](#s3-test-environments-owner-instruction) memory floor and validated build inputs. Preserve the evidence and independently verify the exact source, raw suite results and actual isolation before task acceptance.

Initial preflight found the expected powered-off guest, unchanged isolation and adequate host memory, but no authenticated access route into that guest. See [S52](#s52-windows-guest-boot-did-not-reach-the-test-run) for the later boot attempt. Historical results cannot establish current guest access or build caches. At that initial preflight there was no boot, test, install, credential access, configuration change or snapshot action; the intended Windows test was not submitted. Resume only once the intended non-elevated guest session is accessible without sharing credentials here. T047, T149 and T153 remain partial; the 730 Windows tests recorded in T055 were at an older revision.

### S52. Windows guest boot did not reach the test run

On 2026-12-17 the owner provided a scoped access handoff for the existing T055 guest. The worker checked the exact clean main `6793f5a742df117f7519f603827bd9ccf35d4b2e`, the guest identity and isolation, and three free-memory samples above the S3 floor. One normal boot followed. The required Guest Additions system runlevel did not become available during bounded preflight. This stopped the process before attempting authentication, copying source into the guest, restoring packages or running tests. No authentication took place in that preflight. It was not a password rejection or a failing test suite.

Guest Control later became available. A separately scoped non-elevated guest login verified access for normal shutdown only, without rerunning preflight or a test. The guest was verified powered off. No force stop, saved state, reset or second boot occurred in this attempt. The VM isolation configuration and prior snapshot identity did not change; normal boot can write to the guest's active disk. The host checkout stayed unchanged. Only the boot attempt took place; the intended unfiltered Windows suite has not been submitted. T047, T149 and T153 remain partial. For a future run keep the stable memory floor and the other exact preflight gates. Do not alter the guest tooling on the strength of either attempt. This check is separate from the R1 design direction.

On one later controlled attempt, the same guest and exact source pin passed a fresh memory and isolation preflight. Guest Additions became ready after 26 seconds. The worker verified access with a non-elevated test account, the guest build and SDK availability; guest scratch creation succeeded. The exact source archive transfer then failed. Its sanitized result does not establish a cause. No package restore or test was submitted. The worker verified removal of that attempt's scratch and normal power-off; the existing VM isolation and snapshot identity stayed unchanged. No further boot was attempted. Before using another boot for evidence, validate a bounded, authenticated source-transfer route without changing the existing isolation. The test gate is still open, not failed on the source.

Static diagnosis of the transfer invocation, not the redacted guest error: Oracle's [CLI argument handling](https://raw.githubusercontent.com/VirtualBox/virtualbox/main/src/VBox/Frontends/VBoxManage/VBoxManageGuestCtrl.cpp#L1586) forwards the target name, [destination path rules](https://raw.githubusercontent.com/VirtualBox/virtualbox/main/src/VBox/Main/src-client/GuestCtrlPrivate.cpp#L1908) distinguish a bare filename from a directory with a trailing separator, and the [copy-to implementation](https://raw.githubusercontent.com/VirtualBox/virtualbox/main/src/VBox/Main/src-client/GuestSessionImplTasks.cpp#L2216) rejects an existing directory as the file destination. The failed invocation passed the existing scratch directory as a bare target for a single archive. The next controlled attempt can use explicit destination filenames within verified scratch, no replacement of existing files, and source/destination hashes. The public source identifies a deterministic argument mismatch but is not a binary match or a recovered error log. The corrected transfer is not yet verified.

The corrected runner stopped at its immediate host resource guard before boot. Its sanitized result does not distinguish low memory from a conflicting heavyweight job at that instant. A later observation found 5,788 MiB available and no competing heavyweight job; that observation is not the failed sample. The guest remained powered off with the same snapshot and isolation. The total is two actual boots plus one no-start, zero package restores, and zero Windows test invocations. The corrected transfer had not been live-verified at that checkpoint; see the later [S53](#s53-corrected-windows-source-transfer-reached-the-source-verifier-only) result. Keep T047, T149 and T153 partial and wait for reliably stable host capacity, no competing job, and an exact preflight before using the existing standing permission again. Do not close unrelated apps to make room.

### S53. Corrected Windows source transfer reached the source verifier only

On 2026-12-17 the owner made room for a new attempt on the existing isolated T055 guest. The pin was `f67758c150c7cda5342525eb5e61520a64d97f91`; tracked build inputs are unchanged from S52. Fresh host availability passed the S3 floor and the prior guest isolation and snapshot identity were verified. Guest Additions became ready, and the worker verified a non-elevated guest session on Windows build 26100.

The explicit-filename change worked for the archive and the returned evidence: both transfers returned success and the returned evidence archive matched its reported SHA-256. This established transport, not the identity of the expanded files. The guest runner stopped at its source-integrity verification stage (wrapper exit 43), with zero source files reported before and after that gate (317 expected). The sanitized record has no package-restore or test invocation, and the return archive contains only a summary, not an assembly report. The exact reason for the verifier failure is not established by that summary.

The worker cleaned its own guest scratch and verified orderly power-off, unchanged snapshot and unchanged isolation. This is the third actual boot after the two in S52, with the separate resource-guard no-start still counted as no boot. Across those attempts there was no unfiltered test run. Keep T047, T149 and T153 partial. The executor then ran the same source verifier against the byte-identical tracked archive in a disposable host fixture, using Windows PowerShell 5.1 on build 26100. It verified all 317 files. That rules out a deterministic archive/manifest failure in this observed host fixture, not a guest difference. The wrapper grouped hash, assembly, expansion and per-entry checks under one stage. Before any further boot for evidence, make those failures distinguishable with sanitized substage evidence and verify the exact runner against a freshly generated archive from the actual source revision in a disposable fixture. Do not infer restored packages, a passing test or product behavior from successful copy.

### S54. Windows guest rejected an unverified helper

At the next controlled boot of the existing T055 guest, the exact clean main was `fa79cd0365e9586a40c0adf0f1fdadd8def625b4`; its build inputs were unchanged from S53. The runner was staged and independently checked against the exact tracked archive and pinned helper. Its host-only diagnostic fixture had passed 15 cases, including all 317 files of the exact source archive. Host memory, the previous snapshot and isolation passed preflight, and the worker verified authenticated non-elevated access to Windows build 26100.

Guest Control reported successful copy exits for both the source archive and the helper. However, the guest read the helper and reported SHA-256 `E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855`, the digest of empty bytes, not the pinned host helper SHA-256 `C37A2BC0BA7702CC28FB89BD82B75D94ED12FB64BC3F6DF4A26B2CCA9FD3FD59`. It stopped with `HELPER_HASH_MISMATCH` before executing the helper or verifying the source. The hash identifies the bytes read at the gate, not a separately measured length or the cause of the mismatch. A successful transfer status does not establish byte parity or source integrity. The returned evidence archive matched its reported hash and contained only the summary: 0 source files verified (317 expected), no package restore or test invocation, and no assembly reports. Exit 43 was the wrapper's result, not a test result.

The isolated test scratch was removed and the guest powered off normally. The existing isolation and snapshot identity remain unchanged. The total is four actual boots and a separate resource-guard no-start, with zero unfiltered test invocations. T047, T149 and T153 remain partial; no product behavior was observed or accepted. Do not retry the same file copy to infer integrity. Consider only a separately host-verified, bounded authenticated route into the same owned test scratch, with exact byte verification before execution and all original S51/S3 constraints. No shared folder, network configuration, host change, guest tool installation or new guest is needed for this prerequisite review.

### S55. Accept the mounted Android profile screens

On 2026-12-17 the owner approved two temporary project-only emulator profiles using the API 26 and API 36 images already installed on the Windows host. The agents used the images serially in private test storage and did not touch the retained API 29 fixture, other devices, or system settings. The unpeered loopback-only socket backends could not give the app an external route. Only the exact source-bound Debug APK from the Android tree `59a814f0fc8877bc788f0f4266874684f1222a1c` was tested, with SHA-256 `791c6fea674671d225b3626ad7f84f99fe7234f6b586144b16f00426f7ecc1bc` at local checkpoint `bf6f8b7`.

The mounted overview, editor, application picker, website editor and startup settings were recorded on both emulator versions. The stable native evidence comprises 15 API 26 and 19 API 36 screenshot/UI-hierarchy pairs, exact boot, launch, isolation and cleanup records, and artifact checksum manifest `intake-acceptance-checksums.json` (SHA-256 `a33fab2c0819d48162345b6f024661a4ef4036f6b6ece33c6f19e5b9b869cfe4`). Both showed a new empty store, profile CRUD, allowlist/blocklist labels and empty-category warnings, synthetic website-list editing, and both choices persisted across app relaunch while automatic startup remained off. On API 36 only, two empty normal sessions started together; the active profile was read-only; ending one left the other active; ending the last returned to an empty active list. The app-owned foreground service lifecycle was incidental to that API 36 test; no special access was granted and no actual restriction was applied. API 26 recorded selection without submitting Start or End.

The reviewer confirmed the exact artifacts and the original ViewModel, Room persistence, bilingual resources and passing Debug/Release build conditions separately. The [T141](../../tasks/T141-implement-android-profile-screens.md) manual emulator criterion requires recording the screens on both APIs, not replaying every application state on every API. Record T141 `done` under S12; do not extend the native result to API 26 session actions, application-rule mutations on-device, native Russian rendering, protection, actual enforcement, recovery, permission, or T111/T142/T156. Both disposable profiles were removed and their owned auxiliary processes and listeners stopped. No tracked product source or build input was changed.

### S56. Windows SDK probe stopped before scratch and tests

After the T141 documentation-only promotion, the exact clean main was `176250cabb10742591adea19eb2f91e5f99b88f8`. The 317 tracked inputs for the Windows test archive were unchanged byte-for-byte, and the archive was rebuilt and verified locally from that exact pin. A separate signed Oracle SDK route was checked in host fixtures, independently reviewed and used for one controlled boot of the existing T055 guest after resource, snapshot and isolation checks. It did not reuse the previous file-copy route.

Guest Additions reported readiness and the Oracle guest SDK session reported Started. The combined guest probe then failed closed with `NON_ELEVATED_GUEST_SCOPE` before guest scratch creation was submitted. That label does not prove a password failure or an elevated account. The sanitized record does not distinguish an absent or mismatching marker from terminal-process, exit or stderr failures. No synthetic binary exchange or source/helper transfer or verification was attempted, no package restore or test was submitted and no assembly reports exist. The accepted early ordinary ACPI request left the guest running at the initial observation.

After verifying that no guest scratch, test or uncertain test worker had been submitted, the worker used exactly one previously verified ordinary shutdown-only route through the existing authorized guest session. A later exact read-only check established Windows guest power-off with the same snapshot and isolation fingerprint. This conclusion comes from the actual final power state, not the bridge exit alone. No force stop, extra boot, second ACPI request, configuration/snapshot change, test or product acceptance occurred.

The independently checked records have SHA-256 `ba8b6855116f36bfe56fd528cc0c208ac299f9fa23343d7d5ba117617f5d1f19` (attempt) and `cadf72eb1bcbff1fae48a8e85d28e88074542e1b78e369be572c449ace0ab382` (shutdown only). Five actual boots and a separate resource-guard no-start produced zero unfiltered Windows suite invocations; T047, T149 and T153 remain partial. Before reconsidering a live run, separate the known probe transitions and failure classes in host-only fixtures. Preserve the existing authority, test/no-scratch gate, clean process and shutdown boundaries. Do not collect raw credentials, profile names, SIDs or private stdout, change privileges or simply retry the same probe.

### S57. Exercise Desktop session action races without live IPC

The T017 agent extracted the current React request-generation and read-back logic behind an injected in-memory-testable interface, without changing production commands, tray events, endpoints, permissions, rendering semantics or action copy. Older reply generations may not overwrite newer visible state; an ambiguous write failure preserves its action error and reads the authoritative state once instead of retrying the write. Disposed subscriptions invalidate older completions.

The exact independently reviewed Desktop source tree `eeafadb43889b5ff3fa15dbb0cfcf861792f79c6` passed nine Node cases, including all five original cases. Removing either the stale guard or the failed-action re-read made the corresponding new regression fail. The exact generated IPC input and locked package configuration were unchanged; TypeScript 6.0.3 `--noEmit` checked the source through 241 resolved files in isolated scratch. Node evidence manifest SHA-256 `cb4452cbf6cc302f9cafa0f5b62831ed0694ce73a476a1d5609ac75cccac5a4b`, compiler evidence manifest SHA-256 `0f3dfe3e3dd9913a7091fb6ef01b7a4580aeb865f1a767ca62b6489c71d0e8ce`. No cache install, Vite bundle or native test was run for this increment. T017 stays partial: the mounted Windows UI and separate synthetic pipe interactions are unverified, and this result does not select or test an R1 service architecture.

### S58. Build the current Desktop frontend offline

The exact clean `ddd83aca275bf883f6ec8bc793f51d9f43d07f13` source, Desktop tree `eeafadb43889b5ff3fa15dbb0cfcf861792f79c6` and generated IPC blob `42f9e15728bf41327eb19b57644275f7d36a69a5` passed one `npm run build` in isolated scratch (Node 24.15.0, npm 11.12.1). The command ran `tsc --noEmit && vite build`, exited 0 and generated HTML, CSS and JavaScript from 24 modules using Vite 8.4.4. All 30 exported tracked inputs and the 744 installed files from 29 lock-matched cached packages were verified; no package was downloaded or installed. The archived proof manifest SHA-256 is `619f2e90ab0d4dbbb41398e2d8dede85bc60f979ac8949d771030d96afa99bad`.

This supplements S57's Node and compiler proof. It is not a Rust/Tauri bundle, an application or development server launch, a tray/IPC exchange, a native language check or an R1 result. T017 remains partial and the previous native build is not reused as a package for this new frontend source.

### S59. Defer T142 before emulator creation

On 2026-12-17 at 17:07:58 local time the owner approved the limited T142 run only inside two temporary emulator profiles using the installed API 26 and 36 images. The scope is the exact FocusManager APK and the three already independently checked inert test packages, own Usage Access on both profiles and own overlay permission on API 36 via the visible settings UI, one ordinary reboot per disposable emulator and cleanup, and restriction of only the synthetic test apps. It does not include stock app targets, real data, original AVDs including API 29, host configuration, or other permissions.

The resource check stopped before any profile or scratch creation, ADB launch, permission change, emulator boot or test. Available host memory was 5,486 MiB against the 6,656 MiB guard; one bounded recheck recorded 5,702, 5,720, 5,767, and 5,821 MiB with no matched competing heavyweight process. The exact local no-start receipt SHA-256 is `bb7781c8500f0c9a5a5713d77c268512875f37fb5b14f5901df2717893eb629c`. This was a resource-guard no-start, not a failed Android test. No T142 emulator criterion is newly verified.

Before any future live test, a separate read-only review of installed ADB 37.0.3 and the upstream [Windows profile path](https://android.googlesource.com/platform/packages/modules/adb/+/1641648f2186930ee28107686e75591cd47c1cee/adb_utils.cpp#279) and [key initialization](https://android.googlesource.com/platform/packages/modules/adb/+/HEAD/client/auth.cpp#417) must be addressed. Private loopback and emulator directories do not by themselves establish that the standard Windows-profile ADB key is not read or generated. The installed-binary and upstream review did not establish a supported private-key-only override. This separate readiness risk was not the observed resource gate, is not observed key access in T141 or T142, and does not invalidate T141's UI evidence. Do not inspect or disclose an owner key, sidestep authentication or boot just to find out. Require a verified scoped route and renewed resource readiness before any T142 emulator work; the task remains partial.

### S60. Record the limited T142 emulator matrix

The owner approved two temporary emulator profiles on 2026-12-17 at 17:07:58 local time in [S59](#s59-defer-t142-before-emulator-creation), and after resources recovered explicitly allowed ordinary use or creation of the default profile key by the verified official Windows ADB for **only those two T142 profiles** at 17:33:46. No agent inspected, copied, disclosed or removed key material. This is a scoped authorization, not evidence of earlier key access or approval for other AVDs. The exact local revision was `ec5ceb6be0785f01a453c1117d47bb499d3ebaac`, Android tree `59a814f0fc8877bc788f0f4266874684f1222a1c`, and the tested app APK SHA-256 was `791c6fea674671d225b3626ad7f84f99fe7234f6b586144b16f00426f7ecc1bc`.

**API 26: observed scoped enforcement and recovery.** In the isolated temporary emulator, the worker verified the exact app and all three inert fixture APKs after installing them. Only own-app Usage Access was granted through visible settings. With automatic startup off, two normal profiles with independent app-only blocklists denied fixture A and B in the focused blocking screen with the matching package and reason, while fixture C retained foreground focus. The single ordinary guest reboot changed the kernel boot ID; the user was unlocked, isolation was reverified and the app-owned foreground service and the repeated A/B denial and C allow were observed **before reopening FocusManager**. The first A check showed the fixture focused briefly before the blocker; this is not proof of instant blocking of an app already in the foreground at manual Start. The reopened app showed the two named manually started profiles and startup still off. Ending one allowed A while B was still denied; ending the last allowed all three fixtures and the own foreground service disappeared. The exact ordered ADB receipts and independent artifact seal cover 113 files, manifest SHA-256 `c480dfe75bc1d31710fc4c5c76b5a750e52b6828935a588118f0e5d8f8d919da`.

**API 36: not verified.** The second temporary emulator booted, but the all-table route check disclosed IPv4 and IPv6 defaults using `dummy0`. The unprivileged live link-kind query returned permission denied, so the no-egress guard could not be completed. This is an isolation preflight stop, not an app failure: no APK was installed, no permission was granted, no app or fixture was opened, and no session or recovery reboot was tested. No fallback, privilege escalation or rerun followed. The separate 14-file seal, including the stop and cleanup receipts, has manifest SHA-256 `e1577fbf68010216118af289ac9b82d13b4c3f0eff90b916dda77a237cbedc15`.

Both owned disposable profiles, their scoped scratch and listeners were removed after ordinary shutdown. The original profiles, API 29 and physical devices were not touched. At this checkpoint [T142](../../tasks/T142-adopt-profile-composition-in-android-app-enforcement.md) remained partial: API 36 enforcement/recovery and the broader native composition, ordinary defaults, protected-component and already-foreground checks were not verified; the separate T111 API 29 and T156 physical-device work does not change. Do not retry the same API 36 isolation probe or expand the approved permissions.

### S61. Verify the detached Android range and site guards

A single offline focused Debug test command against exact staged tree `ce7f824b345dd78670d3a85efd76869a79963d22` (Android tree `d9c56d0fc08d7d02012aa6d38093c59baa54db0e`) passed all 58 selected tests: 29 in the statistics suites and 29 in the site suites, with no failures, errors or skips. The exact raw command and JUnit evidence are identified by manifest SHA-256 `86944b3535e721027f212372bab2152ed394281c42dd26a34f7b26895c10482d`. Integration carries the exact tested app subtree; the intervening Android README and guide are documentation only.

T108 adds detached day/week and civil-date view intents tied to the displayed snapshot and off-main projection with frozen inputs and stale-result protection. T114 requires the same confirmed browser-window, focused-address-bar and committed-navigation evidence before either synthetic policy entry point invokes its address supplier. The existing parser and composition are unchanged. These are compiled fixture checks, not Release/lint, live screen/Accessibility/permission/real-browser evidence, an emulator run, or task closure. T107 was not included.

### S62. Verify Desktop subscription registration

A deterministic baseline fixture reproduced an actionable stale frontend state when a tray change arrived before state-listener registration. The new helper keeps the immediate read, makes at most one corrective read when the state listener successfully registers, and does not depend on the unrelated error listener. It waits for any pending window write; no command is retried and disposed listeners are removed. A hanging or failed registration does not start a timer or retry loop. Existing IPC names, permissions and endpoint behavior remain unchanged.

The exact Desktop tree `2c3715366c474f3fe48d68e1d1060121c07500cf` passed 16 Node tests; removing either the independent post-registration reconciliation or the pending-write guard produced the expected selected failure. The Node evidence manifest SHA-256 is `4149d1faa61c8bb03ca6ba7b2e17622c6f518937797b50bc96804bac3e841339`. One offline `npm run build` on those exact sources and unchanged generated IPC ran `tsc --noEmit && vite build`; Vite 8.4.4 transformed 25 modules and created the frontend assets. The sealed frontend evidence manifest SHA-256 is `d113e2a1c4ccd75afad687b04ae9ae4465d79839c4322b8082b0113eaf2c5d08`. The earlier lockfile-reader no-start did not invoke npm. This is a frontend build, not a Rust/Tauri package, actual tray/UI experience, pipe exchange, server, R1 or T017 closure.

### S63. Fence local Android usage captures across clear

The unmounted T107 store now couples one process-local capture generation to each existing Room instance. Captures started before explicit clear cannot write app usage or receipts afterward; a clear that acquires the fence but fails or is cancelled does not become success or restore the older generation. The four-table transaction and schema are unchanged. This does not fence separately opened Room instances sharing a file, other writers or processes, re-tagged old data, or mounted collection/settings.

One selected offline Debug run at staged tree `18835d0c4eebb6803d023e3fac1d7070d9765c88` passed all nine `StatisticsStoreTest` cases with no failures, errors or skips; the sealed proof manifest SHA-256 is `b9a5901922859bc63ff3fc8a932391da73e42f487ffe914832ff5d6b4ea8d1ef`. It covers a delayed and retried prior capture after a clear, a current and idempotent capture and rejection of an unrelated database's lease in synthetic fixtures. No release/lint, native permission, device test or T107 closure is implied.

### S64. Build the inactive Windows QA fixture

A single cached offline, locked one-job Debug build for `x86_64-pc-windows-msvc` with `custom-protocol,synthetic-fixture` compiled and linked on clean `344aa78da86dcaa24195a2f09ddfda82500b0483` (Desktop tree `2c3715366c474f3fe48d68e1d1060121c07500cf`). The three embedded frontend assets match the reviewed [S62](#s62-verify-desktop-subscription-registration) seal SHA-256 `d113e2a1c4ccd75afad687b04ae9ae4465d79839c4322b8082b0113eaf2c5d08`. Exact cached dependency resolution was sealed as `0af2c6c5ea4b85150e28f3f55a2c840f55c17fabbb9cd9ab70cbaa2f04c1f8a6`.

The one build exited zero. Independent read-only verification confirmed an inactive 13,754,880-byte x64 PE32+ `focusmanager-desktop.exe` with SHA-256 `fac8306a4e9a14ba417835ed5e0393e2da59046ee401c69034fd990094ae6884`. Its binary and bounded, redacted receipts remain in the existing private scratch; the five-file build manifest SHA-256 is `e468636f9bd40c46c9d225b79590b6f1d743a75f48e9558ce3da7d9127269757`. No binary is tracked or published.

The existing Debug fixture excludes the production endpoint and embeds a synthetic local fake. It does not need a development server in a later isolated interactive check. Nothing was launched: no window or tray use, synthetic or real IPC, language rendering, guest action, installation, signing, production/Release build or T017 acceptance. Keep the fixture inactive until the existing isolated interactive handoff and a verified artifact transfer are available. See the [single owner QA checklist](../reviews/owner-manual-qa.md) for the later scenarios.

### S65. Accept the bounded T142 result and retain later manual QA

On 2026-12-17 18:58:47 UTC+01:00, the owner explicitly accepted the verified T142 result as done with the listed broader native cases transferred to the existing [owner manual QA checklist](../reviews/owner-manual-qa.md). [S60](#s60-record-the-limited-t142-emulator-matrix) remains the evidence: verified scoped API 26 runtime and recovery, **API 36 app behavior not verified** because the isolation gate stopped before APK installation. No diagnostic retry, product change, new test, system permission or separate native/physical task acceptance is implied. The checklist retains API 36 enforcement/recovery and End behavior, and the still-unverified native allowlist/mixed composition, ordinary defaults including removal, protected-component and already-foreground checks. T111 API 29 and T156 physical-device work remain separate.

### S66. Transfer T017 and T114 native checks to the owner

On 2026-12-17 at 20:15:35 UTC+01:00, the owner requested acceptance and continuation
without waiting for the T017 and T114 manual checks. The owner takes those checks
in the existing [manual QA checklist](../reviews/owner-manual-qa.md). For dependency
scheduling only, do not wait for those manual results. This is not a test result
or acceptance of a milestone.

- [T017](../../tasks/T017-bootstrap-tauri-desktop-ui.md): accept the implemented
  Windows bootstrap as `done` with the listed manual checks outstanding. [S64](#s64-build-the-inactive-windows-qa-fixture)
  proved the Debug fixture compiles, not that it launches or that its window, tray,
  English/Russian rendering or synthetic IPC works in the existing isolated guest.
  Production-agent integration and the Windows R1/service/transport and WinUI
  cutover gates are unchanged.
- [T114](../../tasks/T114-implement-android-browser-accessibility-site-filtering.md):
  accept the existing synthetic result provisionally and let dependent work proceed
  without the owner-run browser matrix. T114 remains `partial`: the production
  Accessibility event and committed-navigation path, device enforcement
  (including SITE-006), and per-feature disclosure/consent are not implemented or
  verified. Continue that engineering rather than assigning it to the owner as QA
  or treating missing interfaces as available. An unverified browser does not
  become supported. Physical-device checks (T156) and Play approval (T082) are unchanged.

Each dependent keeps its other prerequisites and task-specific verification. Work
against an explicit synthetic boundary until a required implementation exists. If
subsequent manual QA rejects a prerequisite, recheck the affected dependents and
record which ones need correction.

### S67. Prepare the detached Desktop website rule editor

The T018 continuation prepared a controlled EN/RU website rule editor without
mounting a route or changing the running shell. It only edits the caller's draft.
Normalization uses the outer host, observed legacy normalization and canonical
profile pattern/label limits. Profile persistence and the agent remain authoritative.
T018 stays planned, with T016's service/tray gate, full migration and WinUI removal
unchanged.

The independently reviewed author pin `a8233249c8b0cc312535a557c4f0c2612b129c7f`
has Desktop tree `31589c47daebd15657d5f69e84fbd05879d89bd4`. Its sealed run passed
all 47 Node tests with no failures or skips and TypeScript 6.0.3 `--noEmit`
with exit 0 and no diagnostics. The Node cases include the unchanged shared
normalization vectors and draft validation regressions. From the public npm
registry, npm installed 29 packages with scripts disabled against a lockfile
inventory of 65 SHA-512-matched entries, including nonselected packages.
The four-file evidence manifest SHA-256 is
`8e2be5dd9ccc3d7b153d9e2fd75deca3c71364579e67f3f09b07eb669445a5a8`.
No Vite bundle, UI mount, app launch, IPC/persistence, WinUI change or Windows solution
verification is implied.

### S68. Verify Android site warning and battery guidance

T143 mounts a bilingual warning in the existing runtime summary when the exact
readable active profile set contains website rules. The pure predicate rejects
inconsistent active-rule associations, and the warning does not claim that a
website was read or blocked. T115 mounts a separate battery advisory with EN/RU
guidance for six manufacturer groups. It reads only the app's exemption on resume,
keeps an unknown result distinct from exemption, and opens the general Android
battery-optimization settings only on an explicit action. Neither slice adds
permissions, service declarations, real-browser access, address collection or
website/session enforcement.

One focused Gradle Debug unit-test run using the existing offline cache passed
all 42 selected cases in seven class reports, with no failures, errors or skips.
It ran in 93.16 seconds and left no Gradle workers. The tested staged tree was
`8c4fcdd17deed956295265d625821503a2b8cf4b` on local base `3896c96`
(Android `ee7a8ef9bb81fa94a34310f844a9199122db75f9`,
App `760ec006a70c602a1a5528d4c37006624e47dc2d`).
The 14-file provenance and raw XML manifest SHA-256 is
`170507be84047665dc056d7367adad6663d507ade9279532139171ae53b132cf`.
The Debug compilation and fixtures do not verify device rendering or Android Settings,
and do not replace the full build, Release/lint, native browser, onboarding, emulator,
or physical-device checks. T115, T143 and T114 remain partial; T082/T156 and the
owner manual QA scope are unchanged.

### S69. Prepare the detached Desktop profile website draft section

T136 reuses the verified T018 website editor and T134 generated profile/session
types in a controlled EN/RU section that only proposes changes to a caller's
draft. An active, deleted or unconfirmed-session profile is read-only. Additions
use the T018 normalizer. Removal uses the selected row's index, exact host and
display name: two equal host strings can have different names, and removing one
keeps the other row and its metadata. The shared editor supports this as an
optional callback while keeping the standalone T018 string-list fallback.
There is no app/folder editor, full profile workflow, mount, IPC or persistence.

The independently reviewed author pin `f2043453d63da2ce1a02d9d65714977b168d8148`
(Desktop tree `cc0733c157a3f127f0b5c472deaaf8f1ff4c8478`) passed all 59 Node
tests with no failures or skips. This exact run includes three React callback
fixtures without a browser. Locked TypeScript 6.0.3 `--noEmit` and
`node contracts/generate.mjs --check` exited 0. The four-file evidence manifest
SHA-256 is `c16c8f11830d4224a5fc104b7e8395187bfd04fa29bad7315773295753349f25`.
No Vite bundle, native UI, runtime agent or save was verified; T136 remains
planned and T018's cutover gates are unchanged.

### S70. Check the own-notice adapter and retained statistics projection

T070 now has a platform implementation for its own blocking-notice port, but
no event producer calls it. Its low-importance channel is distinct from the
session service channel; only predefined category/reason text reaches the
local-only, secret notification. The port respects an existing denial and an
unknown result; it does not request permissions, read other notifications or
treat submission as display.

T108 now narrows date-window projections before calculating individual panels.
Global progress and recorded-time rounding remain with the canonical calculator.
A synthetic host-JVM benchmark used the previous implementation from the same
base as its baseline; old/new outputs matched every measured pair on a 400-day
fixture (2,000 sessions, 12,000 usage rows, 12,800 attempts). The median week
projection changed from about 59–61 ms to 2.2–2.3 ms. This is not an Android
runtime benchmark. Direct parity and benchmark evidence manifest SHA-256:
`63ad8b1d34256439fa63e858f67e81bbadbe78545e7a775f8d721c2bf8fcd664`.

On base `8112e35`, the corrected staged tree
`9c453f258a53056d0df5a21996721c7b34f3da42` (Android
`a4d31905017622445b2437fdd10f91d4461db203`) passed all 35 selected offline
Debug tests across six fresh XML reports: 19 own-notice and 16 statistics
cases, with no failures, errors or skips. The Gradle process exited 0 in
103.89 seconds. An earlier run had stopped at compilation of two test fixtures
without running tests; the two-line correction changed no production code.
The 13-file evidence manifest SHA-256 is
`eeec07aa8abf4e9afd40f70d24f43d212c9f6e85ff2f261250ba6b1517d62c6a`.
No full suite, Release, lint, device UI, notification delivery or native
statistics performance claim follows. Both tasks remain partial.

### S71. Keep a proven time-budget exhaustion during an uncertain replay

A pending overlap that cannot yet be attributed across device dates does not
undo a time budget already exhausted by the readable current-day union for
all current members. If that union is below the allowance while a relevant
span is pending, the engine still returns Unavailable, not fresh time. An
unreadable current member also remains Unavailable; no possibly duplicated
span or old aggregate becomes evidence. Resolving the older overlap later
charges only the newly attributable duration. This changes neither the
storage schema nor the target-only activation contract.

At `f6a2a05622846a6040d1e6b4486fbb38b391290b`, a synthetic SQLite fixture
exposed the earlier incorrect Unavailable at the threshold. On the old source
one of two regression tests failed and the safety control passed; on the
corrected source all seven selected tests passed. The ten-file TRX/log
manifest SHA-256 is
`c0c279ca7f3f9d647e04a13d5ddad843d76234b389d2442d4bd57314ea26cb75`.
This scoped check is not the full Shared or Windows solution test; T149
remains partial pending its unfiltered isolated Windows check.

### S72. Distinguish fixed and user-recursive folder roots in drafts

The detached desktop list uses caller-supplied default-exception inventory:
there must be exactly one enabled, protected system-drive-root entry with a
canonical drive-root path. Never guess a drive from the environment. The
fixed root is always nonrecursive and cannot be removed. In either profile
mode a *user* rule for that root with subfolders enabled is a different rule:
the caller can remove it or turn off recursion without changing the fixed
default. Ordinary row proposals preserve duplicate-row identity and metadata.
Unresolved paths, ambiguous inventory, deleted profiles and active or
unconfirmed session state cannot enable edits.

The corrected author pin `9616874a401b4dcb13a0933ddac1f164a97cd2e1`
(Desktop `586e78c9c010ee8e42bdfcca19f06da2694a5778`) passed all 67
Node tests, including synthetic callbacks in both modes. Locked TypeScript
6.0.3 `--noEmit` and the generated IPC-contract drift check exited 0.
Evidence manifest SHA-256:
`b2560a57adc9ea9d13a05f8234d2e6b2be1e3b30e5595fffc65c06c41a9c93f4`.
This is source preparation for T018/T136. No picker, filesystem lookup, live
IPC, persistence, route, native UI or WinUI cutover was exercised or implied.

### S73. Check Android detection grants and retained budget replay

T115's existing app-detection panel now reads only the needed own-app Usage
Access and applicable overlay observations on resume. It distinguishes missing
from unverifiable status and does not report denial before any observation.
The existing Settings actions, consent and detection policy are unchanged.

T093 reads the current day's complete, readable member union first. An
uncertain retained overlap hitting unreadable history from another date does
not erase already-proven exhaustion. A lower total with a pending overlap,
or an unreadable current member, still means Unavailable. No estimated or
duplicated interval is charged, and unknown Room rows are not rewritten.
This applies the S71 invariant to the Android engine without changing schema.

One exclusive offline Gradle Debug unit-test run on base `9534a7f`
used the exact staged tree `27648a9691b767fdbbab50e597999e5c710e7ad5`
(Android `409b947c648245978544839dd4e196a77b087495`). All 24 selected
cases passed in three fresh XML reports: nine permission snapshots, eight
Room ledger cases and seven pure budget safety cases. No failures, errors or
skips; process exit 0 in 104.04 seconds. The evidence
manifest SHA-256 is `fe7d7b832efc715fa803393844a730984b1c103756212ed7e2d42c73c5820316`.

These selected tests are not a full build, Release/lint, native permission or
device/continuity check. Both tasks remain partial.

### S74. Reconcile delivered tray events after pending window commands

After listeners are registered, either delivered tray event can race a Start
or End already issued by the window. An immediate automatic read takes a
newer request generation and can suppress that command's own response or
fault. The subscription now routes both delivered events through the existing
pending-write guard before reconciling; disposal still stops obsolete work.
It does not retry the command, change IPC, add a native event or alter the
original startup-registration check.

Both written regressions failed against base `9534a7f`. At
`2276db9aabd3fbe2ee52ca3ea0cc3fd8ff3eee91` (Desktop
`4330e0586f8688a327aef9828e4f06c5583930e7`) all 70 Node tests passed;
locked TypeScript 6.0.3 `--noEmit` and IPC-contract drift check exited 0.
The evidence manifest SHA-256 is
`77dad039488fe0eaeeab7feb5f54d0cd843beddab270e254b34e0b7c003e067f`.
No additional Vite bundle, Rust/Tauri package or native tray/pipe run was
made. The unchanged S64 binary is a historical baseline, not a QA artifact
for this change. T017 keeps the prior S66 acceptance and owner-run boundary.

### S75. Require an observed wall clock before opening a schedule occurrence

A new occurrence needs a valid wall-clock source from the protected clock.
If its wall field is stale or default and the source is absent, scheduling
returns the existing Unavailable/Unspecified report and opens nothing.
An already-running occurrence continues on its protected monotonic countdown;
when it expires without a wall source, the engine cannot restart it. Restoring
the source still honors the completed-occurrence guard. This neither adds an
IPC reason nor changes recorded vectors or platform clock evidence.

The three targeted regressions failed on the old source. The corrected
source `d7560b65d586c1c5ce326f90bd77686c3df01c7e` passed all 45 chosen
Shared Core schedule unit/vector tests, with no failures or skips.
Fixture manifest SHA-256:
`dc30cff2d5d764f61c1a570f945b2c4574b77cf3313266f31cc9cd607e64bb22`.
This does not verify time-zone resolution on Windows 10 build 19045, a
native clock or other platform behavior. T089 remains partial.

### S76. Connect own-app notices to a still-visible blocking screen

T070 now consumes only the existing first display acknowledgement for an
app denial. After preference and active-generation reads, the runtime checks
the exact current denial token, generation and drawn, focused, resumed window.
Pause, focus loss or token replacement revokes that captured visibility even
if the old window comes back. The two-second gate uses a process-private
opaque app key and monotonic elapsed time. The notification stays local,
category/reason only and has no target action. No notification reader,
third-party payload, foreground-service fallback or new permission is added.

The existing EN/RU E8 toggle and producer share one app-private preference
owner. A known absent choice is enabled by default; disabled or uncertain
choices withhold notices, including pending and unconfirmed saves. A channel
submission remains distinct from actual display.

The corrected exact staged tree `e11cb13fe54238e553f42104e5513c0c2dfb25f1`
(Android `262237ee4ffa5b1ef8710a378e469e4776ce0388`) passed all 40 selected
offline Debug tests in six fresh XML reports, no failures, errors or skips.
One guarded Gradle process exited 0 in 91.09 seconds.
Evidence manifest SHA-256: `0e9e73f6ba11250df154b9ac7583eadffae98f7559f62191de43e20befc0e179`.
The fixture uses a fake port and app-private scratch preferences; native
grant/channel behavior, actual notification delivery, visibility transitions
on devices, website/content producers and third-party inbox are unverified.
T070 remains partial.

### S77. Validate calendar spellings without normalizing impossible dates

The built-in Node profile validator now checks Gregorian month lengths and
time/offset component ranges directly. It rejects impossible day values and
24:00 instead of letting the JavaScript parser normalize them; date-only
fields preserve years 0001–0099 instead of applying the constructor's
1900 offset. Existing supported timestamp shapes and precision remain,
including no leap seconds. No schema fields, generated types, cloud
behavior or platform clock interpretation changed.

In exact `b5cf7c42f38c66d1f0327ef167fc46eca7120822` the stock profile
validator and IPC drift check exited 0; 18 direct date/time boundaries and
five before/after single-field example mutations were checked. The mutations
include expected acceptance of an unchanged valid leap day and restoration
of the valid early-year date. Evidence manifest SHA-256:
`66af14c4c2ca425b241cb0680658a30cc2116fc92c34050cfb2ad39f7a5a6ed1`.
This is a local validator correction under the already accepted T021,
not native runtime or account/sync verification.

### S78. Withhold desktop session controls until mode is confirmed

The window waits for a valid local bootstrap response before presenting
session or enforcement state or enabling Start/End. A missing, invalid or rejected
reply cannot be treated as production mode or hide the distinction from a
synthetic fixture. Explicit Refresh retries an unconfirmed read after it
settles, shares an in-flight read, and stops retrying after explicit
confirmation. Disposed windows ignore late results. This is a presentation
guard: existing Rust IPC, Tauri capabilities, tray and native authority
remain unchanged.

The old presentation fixture reproduced one assertion failure with two
controls passing (evidence seal
`adf07141fd4349844060d62905a18625fd1939ccfc9261de19a20e58611170f5`).
The exact final `31c93aa332b78d1e25c0a822235a8a56608ebd9d` (Desktop
`5357690ac01ff7b7a4f940f3b51249e1e73bd431`) passed all 77 Node tests, locked
TypeScript 6.0.3 `--noEmit` and IPC drift check. Final evidence manifest:
`19d577387131bdbba56d5181b5b542676d9e67e3cb697cb6fa32a0208176525b`.
No Vite bundle, Rust/Tauri rebuild, running window, tray or native IPC was
verified. S64 remains a historical baseline, and T017 keeps S66 acceptance.

### S79. Stop superseded Android statistics history scans

The existing ViewModel now passes its worker cancellation check to the
read-only projection. Retained usage, session and attempt scans check at
most every 256 rows and at stage boundaries, so an obsolete selection can
stop scanning without publishing a false read error or replacing the newer
selection. Keep the existing coverage, recorded-zone, cutoff, first-app
deduplication and duration-rounding rules. The canonical complete progress
calculation remains atomic; no guarantee of interruption during it or a
new device performance claim is made.

A direct host JVM fixture reproduced one old-source assertion failure,
retained two passing parity cases and passed all three on `731e9325`.
Its manifest SHA-256 is
`eeec3aceb35e0837e0edcfcffb48e02df3f7ba7bbf0888e7806d2554734683d9`.
The full scoped ViewModel/projection check used a separate exact offline
Gradle Debug run on `86e6bdb669e3e031f080c878326b17d9162a0aa2` (base
`aab260e`, Android `f9bd9dc6497c88814adf7547ed275c2d00de8270`).
It passed all 18 tests (15 ViewModel, 3 projection) in two fresh XMLs,
no failures, errors or skips, exit 0 in 101.35 seconds.
Evidence manifest SHA-256:
`942e9437efabb93ef867301b60c9eb1847939d181b30424f4ec00c4aacf5794a`.

The route remains detached. No actual background scheduling, permission,
collection, rendering on a device, live statistics or full build/Release
verification is implied. T108 remains partial.

### S80. Count the profile-name limit in Unicode code points

Only `ProfileDocument.name` uses the schema's 1–120 Unicode code-point count
in the local Node validator and the shared C# mapper. A supplementary scalar
counted as two UTF-16 code units before; a combining sequence still contributes
one code point per scalar, not one grapheme. Keep the exact original spelling
without normalization or a text rewrite. No schema, DTO, wire format, unrelated
length checks or Android production source changed.

Ten shared vectors from exact `66a8f73a1a50bbfd781a5516387074a5d1d36f52`
exercise empty, ASCII, supplementary and combining names. The old Node and
Core validators wrongly rejected 61 and 120 supplementary code points. The
corrected Node checker accepted the specified matrix, IPC drift check exited 0,
all 57 focused Core mapper tests passed and the one selected synthetic SQLite
reopen test passed. The host evidence manifest SHA-256 is
`daa23e029550c706cc1ae3b1dd5cd54ef0dec22509e4b8e71ed38d41da71b61e`.

One separately guarded offline Android Debug run of the existing repository's
new exact method checked those same ten inputs in a single passed in-memory
Room test. It used staged `21422b739ee16cdc203b7af70202b480bfbef4bb` (base
`7ddb389`, Android `055f54726ddc9f42c303512c66a54d2ced6e2fc0`) and exited
0 in 87.07 seconds; evidence manifest
`0a347f25d6e1a6abb38c0cc883caf8a3e6779c48c8d37f13b6fc2ee95837f86d`. No native device action, full solution, mounted
profile form, sync or migration was verified. Prior T021 acceptance stays unchanged.

### S81. Accept reviewed implementations and defer complex verification

On 2026-12-18 at 02:55 Bratislava the owner explicitly authorized provisional
acceptance of implemented tasks following independent review and any necessary
correction. For most tasks this is sufficient to continue development. Defer
complex live, device, VM and end-to-end testing to the owner until implementation
is complete. Use inexpensive focused checks when useful; do not make a new
platform run a prerequisite for accepting otherwise complete implementation.

Under the project's task format, an implemented task may now be `done` with
listed, unverified owner checks. For each acceptance, record implementation
evidence, the independent disposition, and the residual in the
[owner QA checklist](../reviews/owner-manual-qa.md). This is not a test PASS,
milestone sign-off, release authorization or waiver of missing code, product
decisions, consent, isolation or the Linux hold.

The first batch was classified against `a28d519` by separate Astra 6.2 xhigh
reviewers; its accepted task Results retain the evidence and exclusions:

| Task | Implemented output that dependents may use | Unverified final owner QA |
| --- | --- | --- |
| T047 | Versioned IPC schema, generator and compatibility helpers | Unfiltered Windows suite; not live IPC |
| T089 | Shared schedule/network/combination behavior | IANA resolution on Windows 10 22H2 build 19045 |
| T111 | Android baseline app detection, blocking-screen handoff and recovery | Full API 26/29/36 baseline, degraded permission paths and reboot matrix |
| T149 | Target limits and synthetic shared/SQLite accounting | Unfiltered Windows suite; no platform enforcement claim |
| T153 | Stored startup selection and fixed Explorer resolver rules | Unfiltered Windows suite; no Explorer runtime or startup claim |

T093 and T114 can consume their declared prerequisites without waiting for
these tests. T115 can continue with the already recorded T114 scope exclusion
in S66. These are continuations of partial implementation, not acceptance of
their unfinished runtime code. T094 still needs T093, T132 still needs T048,
and T137 still needs T136. No unrelated task is marked ready by this decision.
The no-service validation choice (R1/S50), unimplemented research prototypes,
privacy/disclosure requirements and T156's physical-device hold do not change.

### S82. Refresh the session snapshot when the desktop window regains focus

The native shell hides the window on close; reopening the same window does
not remount React. T017 now subscribes to window focus with the existing
Tauri event API. On a delivered return it invalidates the previous snapshot
before reconciling, so neither the old display nor a reply from before the
focus boundary can authorize a new action. Reconciliation waits for a pending
window write. Consecutive focus events coalesce, and a disposed subscription
does not publish a late result. No new permission, endpoint, timer or write on
focus was introduced.

Independent review accepted the five-file source from
`eab7db0f1987191fb2d1a5642d7a0f2114b075d3` (Desktop tree
`49bea706b7e2a49c1756180932362f5eeff96fec`). Three focus-return
assertions failed on unchanged baseline sources. On the candidate, all 80
Node tests, locked TypeScript 6.0.3 and IPC generation drift checks passed;
the evidence manifest is
`4eef9dc747cf22b4bf58a4fe255f3f1b569074c57a4d54ba43c309cf5e7c5f81`.
Window focus delivery inside the installed native client, its control states
and a real agent were not verified. S64 remains a historical build; the
owner will verify this behavior on a fresh fixture as part of the existing
[T017 QA checklist](../reviews/owner-manual-qa.md). T017's prior status is unchanged.

### S83. Android time evidence stays separate from protected timer actions

Use the Android clock adapter from `6c857308c8495a0d0834af7e56d13c3de6d0da04` for device elapsed time (including sleep), boot count, and optional **untrusted** wall time. Failed reads do not manufacture a boot or a duration; coroutine cancellation still propagates. The existing startup claim now uses only the boot-count accessor. It does not sample the other clocks or start or expire any timer.

Independent review approved the four source/test files. Four direct JVM tests passed with synthetic readings (evidence manifest `fc68c5a72ab49be230a70fb04b03405068b11ba1c94aef9f3468acbf96a0f610`). The updated startup Robolectric test, full Android build and device checks were not run for this change. T093 stays partial: mounting timer/checkpoint transitions and actual expiry in the session runtime remains implementation work, not owner QA. The [owner checklist](../reviews/owner-manual-qa.md) retains the subsequent live checks.

### S84. Make Android permission status revisitable without requesting access

Mount the reviewed read-only permission screen from Home, with Back to Home. On resume it samples only FocusManager's own permission facts; an unknown observation is not denial, and unreadable active rules are not an empty set. Site filtering remains unavailable. The route itself does not request permissions, open system Settings, or initiate Accessibility consent. The pre-existing battery advisory elsewhere is unchanged.

Independent source review matched seven files from `efe0d36c9b47294b4f48470fae087bad087f1a0e` and 39 unique EN/RU resource keys in each locale. No new Android compile, Gradle/Robolectric or device check ran; the two new presentation tests and updated resource assertions are authored, not passing evidence. T115 remains partial: first-run onboarding, grant/Settings flows and relevant disclosures are still implementation work. Device rendering, locale/TalkBack and resume behavior belong to the [owner QA checklist](../reviews/owner-manual-qa.md), not to a claimed native pass.

### S85. Offer read-only app-blocking preparation from the Android Home screen

Make the app-blocking guide discoverable from Home immediately, without a modal or a permission request. The optional guide distinguishes preparing for app blocking from current active-session status. It explains Usage Access and conditional Display over other apps, the optional app-only Accessibility path, and the Android 13+ Restricted Settings caveat. Website filtering stays unavailable and independent of app detection. The guide grants nothing, does not record consent, and does not open Settings; existing explicit actions elsewhere are unchanged.

The seven source/test files are from `9482b6e8478018bfce1c506ffa5d36e7b518ef5b`. Static checks matched 47 unique EN/RU keys in each locale. The added presentation and resource tests, Android compile, Gradle and native walkthrough were not run for this increment. T115 remains partial: discovery and explanation do not deliver the guided necessary-permission actions, relevant disclosures or native results. The [owner checklist](../reviews/owner-manual-qa.md) retains the live checks.

### S86. Bind Android timed manual starts in storage before mounting expiry

Keep the existing public manual source and UUID. An explicit timed Normal start can insert its session and a separate generation-keyed v1 checkpoint in one Room transaction using existing tables. The reserved namespace distinguishes ownership from a generic timer; it cannot be reinserted by a stale engine save. A usable boot ID and nonnegative elapsed reading are required at start. Early End clears only its matching readable checkpoint, and a guarded expiry matches an active Normal manual owner and generation. No production caller, timed command, service, UI or scheduler was connected.

Independent review approved the seven Kotlin files from `203b0ca6131965e50ab5b1d15c82aee453740131`. Direct Kotlin/JUnit checks passed three pure binder cases (manifest `4f909c430ce8f3e7f7de3834929e8b40aec97d510f01fe2d2d6906a05b8d3a15`); they did not compile the Room/repository adapters. Five Room/Robolectric tests were authored but not run. No Android build, native clock, cleanup or runtime behavior was verified. T093 stays partial: before mounting, wire the timed action and expiry scheduling, serialize the writer and handle stale updates/retry, and preserve other reasons in the composed active session when a timer expires. The [owner checklist](../reviews/owner-manual-qa.md) retains live validation.

### S87. Offer app-blocking Settings steps only after an explicit user action

In the optional Android app-blocking guide, wait for an own-app observation. Offer Usage Access before the API 29+ app-specific overlay Settings step, and hide the overlay step while the optional app-only Accessibility service is connected. Opening either fixed target requires a click checked against the latest resumed observation and is not a grant; it does not reread system grants on the tap. Returning to the app observes again rather than assuming anything changed. Current status stays read-only; the existing Home Accessibility disclosure is unchanged. No website consent or enforcement is implied.

Independently reviewed source from `411d6714d13e0cb840cf7433d722aa040b3e3c13` matches eight files and 48 unique EN/RU resource keys in each locale. No Android compile or tests ran for this increment: the new next-step and fixed-intent cases are authored only. This is the standard app-blocking subflow, not full T115 onboarding. Live app Accessibility consent/connection is not fed into the current diagnostics; the notification permission setup path and applicable Advanced Protection detection are still implementation work. The native Settings, grants and rendered UI remain unverified in the [owner checklist](../reviews/owner-manual-qa.md). Keep T115 partial.

### S88. Report app-only Accessibility status from own consent and connection

While the permission status route is resumed, combine the existing private app-detection consent with the connection of FocusManager's own app Accessibility service. Before resampling consent on a connection change, discard old Accessibility facts; a missing read or mismatched connection stays unknown. Do not write consent, change the Home disclosure, open Settings as part of this observation, or infer website capability.

Independent source review matched the three files from `710ef652c1c01bcc033a0ab632e5844ea210f410`; no resources or locale keys changed. The two added synthetic tests were not run. No Android compile, Gradle, device or native status lifecycle check was performed. T115 remains partial for own-notification guidance/actions on eligible Android versions and applicable Android 17 Advanced Protection detection. Live behavior remains in the [owner checklist](../reviews/owner-manual-qa.md).

### S89. Restrict Android timer reconciliation to its sole manual owner

Provide an unmounted reconciliation port for already-bound Normal manual sessions. The scan starts from eligible session owners and rechecks authority on write and expiry; another persisted cause for the same profile, even an unknown cause, defers the timer instead of ending that profile. Ignore expected detachment without stale success or interrupting later timers. Do not acknowledge a refused expiry. This does not decide the general composed-reason policy or connect a product caller, startup, service or alarm.

Independent review approved eight Kotlin files from `6496a60bcef45122067b2759d4742ea315d36747`. Four direct pure Kotlin/JUnit tests passed (manifest `2715be4025f9777c0e859353141cabf3dcb6d1bda52a47f6c3c3accdf7f02cc9`). This did not build Android or compile or run the Room DAO and persistence integration; one added Room/Robolectric case was not run. T093 stays partial: serialized runtime ownership and mounting, timed actions, expiry alarms/retry/recovery, Doze and general trigger composition remain open. Native behavior stays in the [owner checklist](../reviews/owner-manual-qa.md).

### S90. Make Android session-notification Settings guidance advisory

On API 33+, offer a separate optional Settings action on the status screen. A denied or unknown own notification grant offers neutral app-level review. A confirmed grant and an observed disabled session status channel offer review of that exact channel only. An unknown or absent channel does not get a channel target. An explicit click is rechecked against the latest resumed snapshot. Do not request permission, create a channel, change blocking eligibility or involve blocked notices, inbox or website access.

Independent source review matched the six files from `74568fb41ad838820caa593e34933acfbe73f991` and 53 unique EN/RU keys in each locale. The three authored decision, fixed-intent and localized resource checks were not run. No Android compile, Settings launch, grant or native behavior was verified. T115 remains partial for applicable Android 17 Advanced Protection detection; the [owner checklist](../reviews/owner-manual-qa.md) retains the live checks.

### S91. Provisionally accept T115 own-app onboarding and battery guidance

Land the Android 17+ Advanced Protection read path and its explicit status action together. The public read-only query is available only through the user's action while the route is resumed, at most one app request in flight per resumed visit. Failed or unavailable reads stay unknown. Leaving the visit clears the result; a late platform completion cannot publish to the old visit. There is no background query, app-side logging, Settings launch, Accessibility guarantee or website grant. The manifest query permission is part of the same atomic adoption, not a standalone rollout.

Independent review approved the seven net files from `fb63865a21ff3e84a9a32546cf39acd7ac98cd4c` over `74568fb41ad838820caa593e34933acfbe73f991`, 60 unique EN/RU keys in each locale, and the local compile SDK's public API symbols. The SDK signature inspection is not an Android build. Five synthetic reader cases and one resource case were authored, not run; no device query or settings action was performed.

Under the owner's provisional acceptance policy (S81), mark T115 done for its reviewed own-app scope: first-launch-reachable, revisitable permission guidance, passive app Accessibility status, explicit Settings actions, app-purpose accessibility disclosure and battery guidance, and the applicable Advanced Protection check. Transfer the fresh Android build, native rendering, settings and permission transitions, locale/TalkBack, OEM and API 37 checks to the [owner checklist](../reviews/owner-manual-qa.md). Physical-device checks still belong to T156. T114's site-specific disclosure/consent, navigation recognition, enforcement and SITE-006 are separately unimplemented; S66 is not evidence that they work, and website filtering stays unavailable. T107 may use the reviewed T115 surfaces only; T103 still gates its remaining work.

### S92. Run Android manual timer reconciliation only in the existing foreground service

Mount the process-owned reconciler only after the existing focus service enters the foreground. An eligible owner/configuration change or a bounded in-process elapsed hint offers another check; the hint does not prove expiry or wake the device. Ignore unchanged wake keys across checkpoint-only writes. Cancel the child with the existing service lifecycle; use the authoritative bound owner and generation checks already in storage. There is no new service entry, boot route, timed-start UI/command, platform alarm or permission.

Independent review approved the eight source/test files from `759d813cc2d9fdc78c3ee9f1ba299b5847d2d45d`. Four direct pure Kotlin/JUnit tests passed (manifest `e140b90d9cffb44350e13d712da9eb4ef448fc5323c0ba4646e8479926574373`). A separate host SQLite fixture ran the exact authority/wake projection on the v9 schema (raw SHA-256 `7e8e52d122c9702c389ad5ae23d82e294bf332f0e1f71d7b757aa91eb68e29d1`); it did not compile or exercise Room-generated DAO/Flow or Android. No service/device was run. T093 stays partial: timed session creation, general trigger composition, alarm/wake delivery and recovery across sleep, Doze, process death and reboot remain open. The [owner checklist](../reviews/owner-manual-qa.md) retains eventual native verification.

### S93. Enforce the stored website-pattern length in Shared

After existing SITE-003 normalization, reject a pattern over the profile contract's 255 Unicode code points. Count the normalized wildcard and trailing root dot, not the pasted URL path or UTF-16 surrogate halves. Use the existing Core normalizer consumed by the WinUI add and duplicate checks; do not broaden existing host grammar or claim parity with Android/TypeScript.

Independent source review matched the two files from `4c44a90b2b7a44f0e8a7fbcc0a598f448eb8783c`. The pre-fix control produced three expected failures among eight focused cases. All 33 focused Core cases then passed (eight boundary/duplicate cases and the existing 25 SITE-003 vectors; TRX SHA-256 `f7796beecb30e0d83fb3c6ce98e2a7c548285f05bfff92b1d5c3f7b965525eaa`). No full Shared/Windows suite or WinUI editor was run; live verification stays in the [owner checklist](../reviews/owner-manual-qa.md). T109 remains done; no T018 migration, T112 or browser-enforcement status changes.

### S94. Separate Android timer-worker health from the status of an exact timer

Track advisory process-worker health under a fresh foreground-entry lease. Only a completed observation and reconciliation can report running; when input or reconciliation fails, report unavailable. Ignore delayed callbacks for stopped or superseded leases. A running worker is not evidence that a specific timer is armed or that Android will wake it.

Expose an internal read on the existing app-owned timer runtime. Require a canonical manual-session ID and its expected v4 timer generation, compare independent Room observations before and after the clock sample, and withhold the value when the bound owner, generation or checkpoint changes. Keep unavailable, untimed and ineligible results distinct. Due still means awaiting an authoritative end, not ended. Do not mount a screen, allocate a new timer engine, start a session, write on status read or request a platform alarm.

Independent review approved the nine source/test files in `bccd3d5974fe15cdb0e0e49e0726942b3a8a7ed6`. The worker pass was six direct Kotlin/JUnit tests on `f053c4454932a3f988d19a4a363cfba2f05c1999` (manifest SHA-256 `82841810c6eb5e08cc1337a3ef90b2f35f18ebf6cbb8191944157c4e5abac214`); the exact-bound projection pass was four direct tests on `ebf0f4e614beda454010fc656a4a780bfb2e7033` (source manifest SHA-256 `395702a6b1375464f2f833e5afb2c0c99fb95c1ec87fb89555256160756844e5`). The singleton delegate had source review only. No Android build, Room or foreground service was run on this change. T093 remains partial; the [owner checklist](../reviews/owner-manual-qa.md) retains the live checks.

### S95. Use one Android literal parser and bound new site-rule patterns

Use one pure structural IPv6 check for the editor and browser evidence. Reject malformed bracketed literals even against a wildcard; keep valid compressed, full and IPv4-embedded forms. Apply the profile contract's 255-code-point ceiling after SITE-003 normalization when adding rules, not to the full input URL or to matching retained valid patterns. For an inactive profile, allow an exact legacy stored key to be removed before falling back to normalized removal. Keep the edit guard inside the transaction.

Independent source review matched the seven files in `65f17a39eb4e6a5b81719864aa3829b16fa3bffc` (includes `56e2705e0d4276659bb16a238f3315440bf35856`). The implementer reported five direct pure Kotlin cases passing; no raw output was retained for independent verification. The authored Room regression, Android build, native editor and browser delivery were not run for this change. The live checks are in the [owner checklist](../reviews/owner-manual-qa.md). T112 remains done; no website consent, navigation or enforcement acceptance under T114.

### S96. Distinguish an Android notice preference loading state from a read failure

Keep the own-app blocked-notice switch noninteractive while its first storage read is pending. Announce loading separately from a confirmed read error, with equivalent translatable English and Russian strings. Existing saved/default choice, explicit saves, failure and dispatch gates keep their behavior. A temporary loading state must not invent a saved value or open notification delivery.

Independent source review approved the six source/resource/test files from `d854d94c260a9e2f716a583bcfbe19f82972e2a7`; both localized keys are present. The authored synthetic state/read and resource assertions were not run; neither Compose, Android build nor native permission/channel/delivery was tested. T070 stays partial, notably for website/content producers and the third-party notification inbox. The [owner checklist](../reviews/owner-manual-qa.md) retains the live check.

### S97. Guard edits in the legacy Windows website list

Enable editing only after a successful read. Re-read the current whitelist for each single requested change and keep unseen entries and other categories. Skip a stale or ambiguous removal, refresh the displayed rows, and require explicit reload after an unconfirmed save before allowing another edit. Never replay a possibly committed write. The existing IPC still has no cross-client compare-and-swap; this does not establish atomicity across clients.

Independent review approved the two WinUI source files from `85c62363525cccff5c9e0accd6763a52df7eefc6`. A separate stubbed .NET harness reproduced the old overwrite and passed six corrected cases (manifest SHA-256 `ff917600ae8ef3626e98cee5aa7da52db8de664bdf1cdf1be9afbf021e09795`). No actual WinUI build, runtime, IPC or shared post-assembly run was performed. The [owner checklist](../reviews/owner-manual-qa.md) retains the isolated UI checks. T018 stays planned, with no Tauri cutover or WinUI removal.

### S98. Prepare existing Android manual timers within startup recovery

Reconcile eligible persisted Normal manual timers once on the existing boot/app recovery path after the existing startup policy. Use the same process-owned engine and try the foreground owner gate without waiting for it. After best-effort preparation, read the current active set before requesting the existing service. Optional timer errors or cancellation do not discard otherwise valid sessions; caller cancellation still stops recovery.

The 400 ms limit bounds only the optional await, not database initialization, a native provider, the final active-set read or the service start. Cancel the optional work on exit and check cancellation after a late clock read and before delivery; this does not retract a transaction already in progress. Do not create a timer, change startup selection, add a receiver, request an alarm or claim delivery after sleep, process death or reboot.

Independent source review matched the five files from `8bff31adc67d7642acd2c6ef6306f6ebf5cd20dc`. Twelve direct Kotlin/JUnit tests passed (six startup cases and six existing foreground-worker cases; manifest SHA-256 `d5d79d592f985c70c15ad944c59334108849aa3c8eaaa107fb1faa542f4c582b`). No Android build, native Room transaction, boot receiver or foreground service was run. T093 remains partial and T095 stays planned; native checks remain in the [owner checklist](../reviews/owner-manual-qa.md).

### S99. Apply one legacy Windows application-list edit to the current whitelist

Require a confirmed load before writes and read the current whitelist again for each edit. Add or remove one qualifying row and preserve newly observed entries and other categories. Decline a stale or ambiguous removal. Show saved changes only after a positive reply; require explicit reload after an uncertain result and retain a newer input draft across a delayed picker or save. This changes neither the protocol nor its cross-client atomicity.

Independent review approved the two final WinUI files from `e10fa2034f838eb11b097cd5f928d1e9848bd600` relative to `9e0f10153bd75eb30485c8b9946a1d651d1c9c07`, not the intermediate revision. In the stubbed harness eight of 20 checks failed on the intermediate revision (raw SHA-256 `074326735a79ab007fceab073268a692f48e0ac233528211141658b7314bc926`); all 20 passed on the corrected source (raw SHA-256 `dd23614fb66d96eff0ca8ec21f25c6019044c7b2651f472eb15a0c2286bab3be`). No native WinUI compile, picker, IPC or cross-client CAS was verified. The [owner checklist](../reviews/owner-manual-qa.md) retains the isolated UI checks. T018 stays planned, with no Tauri cutover or WinUI removal.

### S100. Request one inexact Android wake for an owned manual timer

After committing and revalidating an eligible Normal manual timer checkpoint, coalesce one private elapsed-time wake for the earliest observed running deadline. A confirmed absence cancels the request. An unreadable or invalidated scan without confirmed authority does not clear a possibly valid previous wake. A committed manual End triggers a fresh scan. Submission is best effort, not acceptance by the operating system as an exact or guaranteed deadline.

The non-exported receiver carries no expiry authority. It uses the same process-owned reconciler to re-read stored scope and protected time before acting; a stale or duplicate delivery cannot bypass those checks. It does not start a service, session, or activity. The receiver's four-second bound is only on optional waiting, not a platform or transaction guarantee. No exact alarm grant, permission, Settings flow, new boot policy or force-stop route is added.

Independent source review matched the nine files from `edbb9a85e4e484b897f2889273e1f814f56d6a18`. Sixteen direct Kotlin/JUnit tests passed (four new alarm cases and 12 regressions; manifest SHA-256 `19245bc0e8cfdb43119c615be97062ffcc0a32d50e902772ab02d019b5bfc33f`). No Android compile, Room/command adapter, AlarmManager, service or broadcast integration was run. Timed creation, composed runtime triggers and dependable delivery across sleep, Doze, process death, restart or force-stop are not established. T093 remains partial and T095 stays planned; native checks belong in the [owner checklist](../reviews/owner-manual-qa.md).

### S101. Store revision-bound Android profile schedule definitions in Room v10

Add two empty foreign-key-linked schedule definition tables without backfilling or changing the existing 25 entities. Replace a Normal profile's whole schedule only inside its existing inactive-edit guard, with the expected profile revision. A stale, unsupported or malformed definition is not usable. Reuse the weekly evaluator to surface a revision-bound observation only; it is not lifecycle authority and cannot activate a profile. No UI, durable occurrence/reason ledger or live schedule delivery is mounted.

Independent review approved the 11 final source, fixture and schema files from `4cd84b2159edaa95296aa1f10cfccb19b766fa94`. The focused `kspDebugKotlin` schema-generation run on `79535a1e465fd78c3fe5ce85e7d30912079a9af3` exited 0 in 28 seconds (log SHA-256 `814f3279f657b511ba1cbc69a90d6c9ed18f65c4fb92a262dc18dd76f391727a`); final changes beyond the export were read-error handling and its fixture, not schema inputs. The generated v10 identity is `5e0afb997118b3bad198e8e9bccb0b42` (schema SHA-256 `60ee22fcbf3feb8f48ee07b8575c72c3671d4421798fa336d542869c4a64d79e`). Four direct Kotlin/JUnit codec and observation tests on the final source passed (log SHA-256 `4f8ce836349f97d3252feac91d6021d3c426af537c2b222667267f9d665f39b8`). The Room migration/repository cases, full Android build and native runtime were not run. T093 remains partial and T095 stays planned; eventual native migration and observation checks remain in the [owner checklist](../reviews/owner-manual-qa.md).

### S102. Persist finite schedule participation on an existing Android session

Add a v11 lease and terminal occurrence record without changing any of the 27 v10 entities. Bind one finite participation claim to the exact existing Normal untimed manual or auto-start session UUID and current profile/definition revisions. Reject missing, ambiguous or stale ownership, reserved manual timer claims and unavailable time evidence. Fresh wall time and device zone admit an occurrence; only elapsed evidence from that boot advances an existing lease. Ordinary expiry detaches the schedule reason without ending its existing session. A confirmed ordinary early End records suppression for that same occurrence; an unreadable claim is retained with its live link detached rather than trapping the session or authorizing a replacement.

Independent review approved the 10 final source, schema and fixture files from `09fb7158a25c1442315a9d912733974fb64490f7`. Targeted `kspDebugKotlin` on unchanged production source `90eebb7835231f669933a16d14fb6745ff4b17b3` succeeded in 25 seconds (log SHA-256 `7487161505c5ad651274c45ea5c6eed03ce53d91c6ea581cef986d1281ef02c4`). Generated identity `d377a40fe15395a666bf7b3bed08ec58` (schema SHA-256 `8494f4a91e6949dcc97639f3e07866e7202393c97ea338fc4ed991cc24612491`) adds two tables. Four pure JVM cases passed (log SHA-256 `6943430fefca4f8f4a292ad97322a58b049103da27b21eb70caea392f5e8ad27`) and five synthetic host SQLite checks passed (log SHA-256 `33c9229bcf3b17dd9ace304fd53986a012194868dd34f7630f9b467d82753729`). Host SQLite is not Room or an Android migration run. The added Room cases, full Android build and device checks did not run. No schedule scheduler, UI, wake, new session creation or native automatic activation is mounted; T093 remains partial and T095 planned. See the [owner checklist](../reviews/owner-manual-qa.md).

### S103. Prepare an unmounted Android schedule-only session authority

Prepare a separate internal Normal schedule-only entry instead of expanding legacy manual/auto session readers. Commit the exact caller UUID and finite schedule claim in one transaction only after matching the current profile/definition revisions, fresh wall/zone evidence and exact UTC occurrence. Reject existing sessions, conflicting or unreadable claims, reserved manual timers and a terminal occurrence. Same-boot elapsed evidence is required for holding or verified automatic closure; unknown continuity leaves the claim unprojected and intact. The separate explicit End operation closes the exact validated session and records suppression for that occurrence in the same transaction.

Independent source review matched the five files from `6c959c1979b9946875df540e5e27a79a2243930f`. Six direct Kotlin/JUnit admission and clock cases passed (log SHA-256 `6450e601389ef93d0105c24c9e2377632c064f8ee0f8812682a3845fec111543`). The added Room authority test cases, full Android build and device checks did not run. No schema change, public source enum, legacy active-set reader, boot recovery, foreground runner, UI or raw session publication is added. There is no production caller. A raw schedule row fences edits but remains unsupported to legacy readers, so the existing UI cannot discover or authorize End for it. Do not mount the writer until the same release has durable discovery, C4 recovery across process death or unknown boot, an authorized End consumer and the app-level activation gate. T093 remains partial and T095 planned. See the [owner checklist](../reviews/owner-manual-qa.md).

### S104. Mount verified finite Normal schedules on resumed Android entry

Keep the existing Q4 ordinary boot choice, timer preparation and ordinary foreground recovery first. Only the resumed activity may use the established boot and explicit stored schedule definition to attach or admit an exact finite Normal schedule. If a freshly verified schedule is active, request the same foreground service even if an earlier ordinary request was made: that workload could already be stopping. Serialize projection, visible admission and End; the existing service and current-start check remain the enforcement route. Enforce only currently validated schedule owners, keep an unavailable or unknown-boot claim out of enforcement but visible for authorized End when its persisted ownership is readable, and keep ordinary protection and statistics attribution separate.

Independent review approved the 18 final source, resource and fixture files from `30481c8c0b74706fedb36b63b41bd621d2ff09f7` (Android tree `10082d244d0369c5bf050b5b42617dad40194ded`). The targeted `:app:compileDebugKotlin` with KSP exited 0 in 52 seconds, with 15 tasks executed (log SHA-256 `2feb72a8333d00e4e6950ab6859fa3793ae7a1dc92a1d80d36a61c37e4fe86eb`). Five separate direct clock-only JVM cases passed (log SHA-256 `7412df4f8aca1ecafde5691bbb83ad28f9f773e1ac3864713d725370d410a6e0`). The authored Room/runtime and Android suites, full build and device checks did not run. No new calendar starts while continuously visible or in background are supplied; calendar wake, native reboot and composed trigger guarantees remain unverified. No new alarm, exact permission, Settings flow, or timed-start UI. T093 stays partial; T094 and T095 are unchanged. See the [owner checklist](../reviews/owner-manual-qa.md).

### S105. Recheck finite Android calendar boundaries while resumed

Observe finite boundaries and available time/zone changes only in the resumed activity. Carry a window opening observed between initial admission and next-boundary planning to a fresh authority pass rather than losing it. A dynamic non-exported observer cannot launch the app; failed registration does not block the initial pass. Keep the existing foreground-service and exact stored authority gates. No active background or calendar wake route, manifest change, new permission or screen-independent guarantee.

Independent source review matched seven files from `fea77564937e93d4ff9cc8cdf7d3c1da5c1cabe2`. Seven direct Kotlin/JUnit boundary-helper tests passed (log SHA-256 `89217793b6c78b9f81fd9b5664c24ff9f83d4f15937403171bdbace46c0dbbf4`). No Android compile, Room, broadcast, resumed lifecycle or device check ran for this change. T093 stays partial; T094 and T095 are unchanged. See the [owner checklist](../reviews/owner-manual-qa.md).

### S106. Determine Android schedule continuity from recurring local coverage

A spring-forward gap can remove a weekly break and join two weeks without turning the schedule continuous. Decide genuine continuity from recurring local-week coverage, including wraparound, and keep the next actual closure of a finite occurrence. Do not expand the existing Android runtime's finite lease cap or change Shared/Windows calendar semantics; a longer merged interval can be evaluated correctly yet still be unavailable for that runtime.

Independent source review matched the two files from `bc5b52bd7d7491923ec55bb375f3574426d3babf`. The old evaluator failed one of seven direct JVM cases (log SHA-256 `683d1f8518c0912644a533af328a80319db48411e642583ddf4d17ea16d72d31`); the correction passed all seven (log SHA-256 `e8b58f4b2d3bf8d08fa780ac806c538b88c4177a5b30b6240c0fad9492cf1534`). No Android build, native calendar or wake, or integrated runtime test ran. T093 remains partial. See the [owner checklist](../reviews/owner-manual-qa.md).

### S107. Recover the Android notice preference only by explicit read retry

Offer a separate read-only retry after a confirmed own-app notice preference failure. Pending or unknown reads still withhold delivery; a recovered stored opt-out remains off and a genuinely absent choice retains its existing default. Do not retry saves, treat failure as a saved choice, or replay display evidence. This does not expand notification sources or mount CNT-003 or an inbox.

Independent source review matched the seven files from `a3414c33075a5fc3f3f82ba9e193910077c73ca6`. Twenty-four focused Kotlin/JUnit cases passed with extracted non-Compose state and platform stubs (log SHA-256 `a08cac78a369fcb1fbb7a7694c49204fbab0b110e0c38afaf3f04f425da1cb6d`). No actual Compose, Android build, permission, delivery, or device check ran. T070 stays partial. See the [owner checklist](../reviews/owner-manual-qa.md).

### S108. Count stored website-pattern length in Desktop and the contract validator

Match the existing 255-code-point ceiling in the detached Desktop normalizer and CLI validation for `WebsiteRule.hostPattern`. Count wildcard and root dot in the stored value, not any discarded URL path, and count a supplementary character once. Do not change other schema fields, DNS label rules or claim complete grammar parity between platforms.

Independent source review matched three files from `397dde5e1cb47d530e3cd89fa01ffa9956fc9f65`. The focused regression reproduced both prior Desktop and contract mismatches before the fix. All 32 Node tests passed (suite SHA-256 `4c3f3ad37cd587b4762e9d509cd31c266007b74625a08ad321c98ba955324cc6`); the CLI checked eight valid examples, nine negative checks and 18 composition cases (log SHA-256 `2d0d26ce733d86a02559e7ef8332b57ff460411e83d7048a35e7157304f8e0fb`). No window, native IPC, Tauri migration or legacy cutover was tested. T018 stays planned. See the [owner checklist](../reviews/owner-manual-qa.md).

### S109. Recheck the legacy Windows Dashboard mode after a command error

If Start or End reports an error, hold the busy gate and read the agent's mode once without retrying the command. Keep the original error. A successful read reports the agent's mode, not proof of enforcement or cleanup. If the read also fails, show unknown and identify the switch as last confirmed, not the current mode.

Independent source review matched the single WinUI file from `7259c811ef0f49b1f0620249cdeac174e1307aa4`. A stubbed harness reproduced the stale OFF display before the fix and passed five corrected cases (manifest SHA-256 `2bccfeba4ba71d66191a27085dac5485a8095a4b0948591cfacdc5172904c4a4`, corrected output SHA-256 `a69fb6583e03b3150a938aaf2e37e17cd4f7263402477d22f2706f180fe495ab`). No real WinUI, IPC, restrictions or cleanup were verified. T018 stays planned. See the [owner checklist](../reviews/owner-manual-qa.md).

### S110. Keep Shared schedules finite when a DST gap skips a weekly break

Determine continuity from recurring local-week coverage, including overnight rollover. A spring-forward gap can join two weekly intervals without removing their next real closure. Preserve the existing conversion of UTC endpoints and merge rules; the Shared stored-profile activation path keeps its finite protected countdown and does not reopen a completed occurrence. Do not extend Android's existing finite runtime cap or infer Windows native behavior.

Independent source review matched the two files from `88fae94c00c6c2197afa0017d8bbda5fb4667891`. Two of three targeted cases reproduced the defect before the fix (TRX SHA-256 `f02bb0077899e5cc906cca9dd21dde9fe8caca4c519b8251b44e0f9f92a43fa0`); all 59 focused Core cases passed afterward (TRX SHA-256 `8fb7a92084f473e438fbb8ea0aa63287082a809867117d3a09cb3ce454eafa9d`), including the stored-profile reader/activation path and existing vectors. No full Windows suite, native scheduling or minimum-Windows IANA fixture ran. T089 retains its provisional acceptance and existing [owner QA](../reviews/owner-manual-qa.md).

### S111. Maintain a finite schedule reason on an ordinary Android session

At an eligible resumed boundary, join a current finite schedule to the exact existing untimed Normal manual or auto-start session, using its current revisions and occurrence rather than creating a second owner. Exclude reserved/manual timers and unverified boot evidence. A stable lease identity lets resumed or already-foreground work maintain only that lease; a checkpoint update does not create a new opportunity. Maintenance does not create a session or request the foreground service. Expiry detaches only the schedule reason and leaves the ordinary session intact. Its existing authorized End still records suppression for the exact valid occurrence.

Independent source review matched the seven files from `a3c2252ead418743ce60a9e073133311ea84ca93`. Ten direct Kotlin/JUnit helper cases passed (log SHA-256 `67782928775fed3e49f1714150202b1d628c5f1e043f6669b6d4d0e72d61c693`). The authored Room fixture, Android compile and native service/activity/device were not run. No schema change, background schedule admission or calendar wake is included. T093 stays partial; T094 and T095 are unchanged. See the [owner checklist](../reviews/owner-manual-qa.md).

### S112. Allow an explicit legacy Windows End after a whitelist read failure

Treat the legacy Dashboard's mode report and whitelist read as separate observations. If the agent reported an active mode but the list cannot be read, show unknown counts and allow one explicit End. Never start under unknown configuration. If the mode read itself fails, do not enable either command. A reported mode is not proof of enforcement or cleanup.

Independent review matched `094e8701dfaa22e0556a6b501f8c7af318508c25`. Eleven C# checks against the actual handler with test doubles passed (6 new, 5 existing; output SHA-256 `fd02b7988b1c6288e886c82b3520716ba81aea0133b1ed6c314b3388eaedc683`). The old handler failed the targeted control. No native WinUI or agent IPC ran; T018 remains planned.

### S113. Recheck Android blocking-screen visibility before consuming a denial

A delayed session read can finish after the drawn blocking screen has lost focus or paused. Check the original visibility epoch again immediately before consuming its one-shot denial ticket. A stale callback must not consume the ticket before a still-visible callback. The existing deadline and the later own-notice preference and visibility checks still apply; no new notification source, permission or inbox is introduced.

Independent review matched `f10996c959fdbaa37ba0b58bb09f38c864679ae2`. Five focused JVM cases passed; two of those failed against the earlier acknowledgement logic. No Android build, native activity, posted notification or full runtime suite ran. T070 remains partial.

### S114. Read daily statistics and their write revision from one SQLite snapshot

Read daily rows and the matching local write stamp in the same deferred SQLite read transaction. Compute the export aggregates from those materialized rows after the transaction ends. This prevents a concurrent write or deletion from labeling the earlier rows with a newer revision; exporting must not advance the live date. No cloud transfer or mounted UI is introduced.

Independent review matched `efecfee926eb3f54df7286df41280ebc4d27dff2`; all 41 focused SQLite checks passed, including the queued-deletion case. This is a local export fix for T104, not a platform collector, network sync or new task closure.

### S115. Count both occurrences of a repeated civil midnight in local statistics

Some historical time-zone changes crossed midnight twice. Group elapsed focus time by the date actually in effect, including disjoint UTC intervals that map to one civil date. Preserve overlap ownership and count an overlapping segment only once in the overall total. This change affects the shared C# local statistics readers; it does not claim Android parity or live platform verification.

Independent review matched `a29d4971a020bb37b41aca10939535b54155e0bf`. The baseline SQLite regression returned 30 seconds instead of 90; 39 focused Core and 41 focused SQLite checks passed after the fix. The day, comparison and week readers were exercised with synthetic records.

### S116. Split Android focus time at a rollback into the preceding date

For the Android statistics calculator, count elapsed focus time only where its recorded zone maps it to the requested date range. A repeated midnight can split that range into two UTC segments. Pool their elapsed durations before rounding to whole seconds and retain the existing single-owner rule for overlapping sessions.

Independent review matched `7e216cb1a8021bb78e257c793059d5ac33b06b3a`. Two of eleven calendar cases failed on the old Kotlin logic (3,630 instead of 90 seconds; 1 instead of 0). All eleven passed on the corrected source. This is Kotlin calendar parity for the cases checked, not Room/device verification or permission to collect data.

### S117. Reconcile existing finite Android schedule expiry on a private wake

Use a separate coalesced, inexact elapsed wake to recheck existing exact same-boot schedule-only leases. A cold delivery may maintain a deadline but must not start a session, grant enforcement, or change ordinary participation. Settle the durable terminal before an empty observation may stop the running foreground service. An unsettled grant withholds the stop; a later authoritative empty observation can retry after settlement, including when a short-lived intermediate state was conflated.

Independent review matched `5720979166c70192409cc3d75f5055da6f3bb47e`. Eleven focused JVM helper checks passed. The exact Android production Kotlin dependency build passed offline (15 executed Gradle tasks, 1 min 5 s; output SHA-256 `a826d72cd10278550b38fcd0e13a1d538c313331bbe1d95df5e68b3a6eef99bb`). Room/device fixtures, native alarm delivery, Doze, force-stop and reboot were not exercised. T093 stays partial; this does not enable background admission.

### S118. Keep proven Android usage across a repeated civil date

For an already proven usage span, split at the earlier of projected midnight or the next actual zone-offset transition. Re-evaluate the date after each cut, preserving measured monotonic time through a repeated or skipped date. Attestation, coverage, permission, idle handling and the existing fenced writer are unchanged.

Independent review matched `9acb4e4ec41e6120a635fb5c9952c8065df0b68e`. Two of ten direct Kotlin cases failed before; all ten passed with the correction (green SHA-256 `5bac1c283c48f727f4bf71fb075bff5cd43f221ca2739e8831a9be55fe67196f`). No real usage source was mounted; no Room, permissions or device execution. T107 remains partial.

### S119. Require a fully qualified typed application path in legacy Windows

The existing WinUI add action rejects a bare executable name, drive-relative input and current-drive-root-relative input rather than resolving against the launch directory. Keep fully qualified selection, existing normalization and duplicate checks; do not rewrite stored rules or change agent matching.

Independent review matched `44237ecf75eb2ff0887fff981f695c00b2e4e863`. Three Windows path controls and seven C# handler cases with test doubles passed (handler log SHA-256 `031b8fbe4607d735bd70e2af8e89a42afbc2f18e12fd30bca6d0d9d2aa7d4174`). Native WinUI, IPC and UNC behavior were not exercised. T018 remains planned.

### S120. Show uncertainty of the Android background expiry request on its existing card

On the existing Android profile-management screen, show a best-effort background expiry check only when the exact verified schedule-only owner and its elapsed deadline match the nearest submitted alarm set. Include equal deadlines; a stale identifier, different deadline or unconfirmed submission is not confirmation. Keep unverified schedules distinct. The card adds no start, edit, or exact-alarm permission and does not attest delivery.

Independent review matched `9c924b3acd0a08861e681cab3f4e142f8924c2de`. All 12 direct JVM helper checks passed (log SHA-256 `b2855682a95445b279840f2d3eef9b6ac4c2b204f87579605dc9dbb486975c66`); EN/RU resource linkage was checked. The exact author worktree passed offline Android production Kotlin compilation with KSP (15 executed Gradle tasks, 1m 7s; output SHA-256 `38435352296edf17423d79ab6cdcfa0f2b9de1e329be655eea193dd83b5fa9b4`). The Room fixture, native rendering and actual alarm delivery were not run. T093 remains partial and T095 is unchanged.

### S121. Keep one current own-app blocking notice on Android

For notifications generated by FocusManager itself, each distinct event admitted by the existing two-second gate is still submitted with its approved category and reason. Subsequent submissions replace the current reserved notification slot rather than adding multiple active entries. This is a presentation choice, not an app-owned notification history. Do not enumerate, migrate or purge older notices, affect the session status notification, or access other apps' notifications. The separate CNT-003 inbox and access remain out of scope.

Independent review matched `fd06144a50b6edac367661873137741d862eaa34`. The prior per-submission tag failed the new reserved-slot case; ten targeted JVM cases with Android test doubles passed (green SHA-256 `fe1eb3304222f9750e6af4d3870ebebd17627140363a3c5a737a74fa929c24d6`). No real notification was sent and no native behavior, channel delivery or upgrade cleanup was verified. T070 remains partial.

### S122. Bind internal Android Normal timer extension to the current generation

The internal command extends only a running, standalone Normal manual timer. Under the existing engine gate, verify its exact generation and continuous elapsed evidence before the deadline at the fresh clock sample. Atomically recheck the owner, ownership revision and full previous checkpoint in Room before writing. A successful durable write requests a refresh of the existing best-effort alarm; a refused or uncertain operation is not replayed. A valid sample is not a guarantee the write ran before the old deadline. No UI, caller, protected timer or new alarm permission is added.

Independent review matched `7910bba4f0668ab7c411c6e47a1a00338bfe9cb2`. Seven direct Kotlin checks passed (log SHA-256 `fdc2976d875054f4ddeb6653b21b0dc9be74db9b43c0b6fb8bce8bd7d0d199b1`). No Android production compilation, runtime/Room fixture, device or actual alarm ran. This is internal T093 support, not T095 availability or task closure.

### S123. Keep a witnessed long finite Android schedule-only window

A weekly civil-time change can skip a planned gap and join two weeks without making the schedule continuous. Allow the longer finite window only for a standalone Normal schedule, and only when witnessed neighbouring gaps and a padded search establish both exact boundaries. Persist it as a distinct V2 lease with same-boot elapsed continuity. Retain the original V1 bound for existing short leases and ordinary participation; manual timer limits are unchanged. The new reader can recognize a V2 lease for exact End and suppression, but recovery or End with older builds is not established.

Independent review matched `25c6bd88a67e9df33d389d4558b1adabdb52ea1a`. Two Bratislava witness cases failed on the previous source; all 20 targeted direct JVM checks passed afterward (log SHA-256 `e140864b544d1b9dfb8bc11773fb75133d3fc1346129f03e89b63c236a64515f`). The Room fixture for exact V2 End is authored, not run; no Android production compile or device proof. T093 stays partial; T095, cold admission and native alarm verification are unchanged.
