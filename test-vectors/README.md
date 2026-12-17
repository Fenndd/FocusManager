# Shared rule test vectors

JSON examples of rule inputs and expected results that every platform implementation runs through its own
tests (ADR-0005). Because FocusManager has no production code shared across all platforms (C# desktop agent,
TypeScript desktop UI, Kotlin Android app), equivalent rule behavior is verified through these shared files.

> Any change to cross-platform application, website, folder, or profile-composition matching rules must
> update the corresponding vector file(s) in the same change.

## Suite Index

| File | Requirements | Scope | C# Consumer |
| --- | --- | --- | --- |
| `site-matching.json` | `SITE-002` | Host pattern matching (apex, subdomains, `*.`, `*`, case, FQDN trailing dot, URL stripping, boundary rejection, invalid inputs/patterns) | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `site-normalization.json` | `SITE-003` | Site input normalization (trim whitespace/`/`, lowercase, URL/port/path stripping, internal whitespace and invalid wildcard rejection) and duplicate detection | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`, test-only reference oracle; production UI validation is checked by T018 / Android implementation tasks) |
| `app-matching.json` | `APP-002`, `APP-003` (removed) | Full-path-only application matching on Windows (`windows`) and Unix (`unix`), dot-dot normalization, filename-only rejection, blank-path rejection | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `folder-matching.json` | `FLD-002`, `FLD-003`, `FLD-004` | Desktop folder matching on Windows and Unix: exact match, trailing separator, `includeSubfolders`, sibling-prefix traps, roots, dot-dot escape, case and backslash semantics | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `empty-lists.json` | `PRF-004`, `APP-004`, `SITE-004`, `FLD-004` | Empty-list no-restriction semantics for apps, sites and folders, including the nonrestricting implicit Windows root and explicit folder rules (N2) | `FocusManager.Core.Tests` (`SharedRuleVectorsTests`) |
| `windows-path-compat.json` | `APP-002`, `FLD-002`, `FLD-003` | Windows host-compatibility regressions from T054/T063 (drive-relative, root-relative, UNC, device paths, trailing dots) | `FocusManager.Core.Tests` (`WindowsPathCompatVectorTests`) & `FocusManager.Platform.Windows.Tests` |
| `core-rules-spec.json` | `APP-002`, `APP-003`, `APP-004`, `SITE-002`, `SITE-004`, `PRF-004` | Minimal T012 alignment regression suite (preserved intact) | `FocusManager.Core.Tests` (`CoreRulesSpecVectorTests`) |
| `profile-composition.json` | `PRF-004`, `PRF-005`, `SM-004`, `SM-005`, `PROT-004` | Specification-level simultaneous active-profile composition, active edit rejection at every protection level, post-deactivation editing, and session actions (T028, T128) | `FocusManager.Core.Tests` (`ProfileCompositionVectorTests`, T129) against `ProfileCompositionEvaluator` and `ActiveProfileEditGuard`; also validated by `contracts/validate-profile-model.mjs`; Android T139 |
| `profile-modes.json` | `PRF-002`, `PRF-004`, `PRF-005`, `APP-001`, `APP-005`, `APP-007`, `SITE-001`, `SITE-004`, `SITE-006`, `FLD-001`, `FLD-004`, `SM-004` | Concrete-identifier composition of active profiles in both modes: Windows/Unix paths, Android package names, host patterns and non-root folders; mixed modes, ending one of two sessions, Protected System Components, ordinary Default Exceptions and the website-restriction query (T129) | `FocusManager.Core.Tests` (`ProfileModesVectorTests`); Android T139 |
| `trigger-timers.json` | `TRG-001`, `PROT-010` | Scripted protected-clock steps for timed manual session timers (C1/C2): wall-clock changes, daylight saving, suspend, reboot with and without trusted time, restarts, expiry while down, duration range and the 7-day whole-duration cap, extension/pause/shorten rules, corrupt, newer-version and missing stored state (T088) | `FocusManager.Core.Tests` (`TriggerTimerVectorTests`, in-memory store) & `FocusManager.Persistence.Sqlite.Tests` (`SqliteSessionTimerStoreTests`, SQLite store); Android T093 |
| `protection-policy.json` | `PROT-001`, `PROT-002`, `PROT-003`, `PROT-004`, `PROT-006`, `PROT-010`, `SM-005` | Protection decision matrix by level and action (end, pause, shorten, extend, controlled service stop, active-profile edit, strict start), weakening classification, friction and recovery wait timelines on the protected clock, phrase checks, and PBKDF2-SHA256 code known answers, verification and unsupported/malformed cases (T096) | `FocusManager.Core.Tests` (`ProtectionPolicyVectorTests`, `ExitChallengeVectorTests`, `PasswordCodeVectorTests`) against `ProtectionPolicy`, `ProtectionConfigComparer`, `ExitChallenge` and `PasswordCodeHasher`; Android T102 (not verified before then) |
| `startup-selection.json` | `PRF-007`, `SM-002` | Startup profile selection: off by default, last-used and explicit modes, skipped missing or deleted profiles, and profiles with active manual sessions (T130/T153, Q4) | `FocusManager.Core.Tests` (`StartupSelectionVectorTests`); Android startup handling belongs to T140/T144 and is not proven by this suite |
| `trigger-schedule.json` | `TRG-002`, `PROT-010` | Weekly schedule windows (C3, C3.1, C4): weekday window instants, overnight day ownership, all-day option, overlap and touching union, spring-forward and fall-back changes in Europe/Bratislava and America/New_York, device zone change, missed start and expired window, and a started session keeping its remaining duration when the wall clock moves (T089); skipped and repeated ends use the first qualifying instant (T150) | `FocusManager.Core.Tests` (`ScheduleVectorTests`) against `ScheduleEvaluator` and `ScheduleActivationSource`; Android T093 |
| `trigger-network.json` | `TRG-005` | Wi-Fi matching (C11): exact name, comparison edge cases, access-point binding and roaming, the 60-second grace period, new occurrence after confirmed departure, unavailable observations (T089) and observed non-Wi-Fi transports (T150) | `FocusManager.Core.Tests` (`NetworkVectorTests`) against `WifiMatcher`; Android T093/T094 |
| `trigger-combination.json` | `TRG-006`, `TRG-002`, `TRG-005`, `PRF-005` | One session per profile from several activation reasons (C5, C6, C11, B1): manual and schedule overlap in either order, ending one reason, early end and suppression of the current occurrence, trigger edits refused during a session, unavailable network reasons at all four protection levels (T150), recovery of a stored session, order independence of report batches (T089), ignoring legacy limit reports for session start and retention (T149) | `FocusManager.Core.Tests` (`CombinationVectorTests`) against `TriggerCombiner`; Android T093 |
| `emergency-exit.json` | `PROT-005`, `PROT-010`, `PROT-012`, `SM-004`, `L1`, `B3`, `B6`, `C9` | Strict-level emergency exit config validation (B6 bounds), shared allowance accounting (daily/weekly, Monday reset, device-midnight rollover and clock rollback restoration), visible-wait timelines on the protected clock, cancellation/abandonment without charge, and session-scoped grants with optional account-switch release flag (T097) | `FocusManager.Core.Tests` (`EmergencyExitVectorTests`) against `EmergencyExitStateMachine`, `EmergencyExitAllowanceLedger`, and `EmergencyExitConfigValidator`; Android T102 (not verified before then) |
| `trigger-budgets.json` | `TRG-003`, `C7`, `C9`, `C10`, `TRG-Q9` | Daily time budgets: foreground usage intervals charged to device-midnight dates, overlap counted once (within a tick, across ticks, in late delivery, across a restart, per boot and across wall-clock edits), exhaustion at the exact allowance, wall-clock edits and time-zone/DST days, suspend and reboot, group union, unsupported kinds, allowance edits, removal with retained usage, damaged or newer stored rows and restarts (T090) | `FocusManager.Core.Tests` (`TimeBudgetVectorTests`, in-memory ledger) & `FocusManager.Persistence.Sqlite.Tests` (`SqliteTriggerLimitLedgerStoreTests`); Android T093/T094 |
| `trigger-launches.json` | `TRG-004`, `C8`, `C9`, `C10` | Launch limits: deliberate opens counted, helper and technical restarts ignored, every deliberate open counted separately, launch N allowed and N+1 denied with each denied attempt recorded, device-midnight reset and rollback, reboot, restarts, allowance edits, damaged counters (T090) | `FocusManager.Core.Tests` (`LaunchLimitVectorTests`, in-memory ledger) & `FocusManager.Persistence.Sqlite.Tests` (`SqliteTriggerLimitLedgerStoreTests`); Android T093/T094 |
| `statistics-aggregation.json` | `STAT-001`–`STAT-005`, `G3`–`G6`, `P5` | Local personal statistics (T104): device-date day and Monday-start week bucketing with midnight split and daylight-saving day lengths, session outcomes and the focused-time union across profiles, the 15-minute qualifying day, streaks with designated rest days, blocked attempts counted per event with retried deliveries ignored, previous-period comparisons, and a 91-day-old record that remains visible. T152 covers later travel without rebucketing and grace through the current day (Q3) | `FocusManager.Core.Tests` (`StatisticsVectorTests`, in-memory double) & `FocusManager.Persistence.Sqlite.Tests` (`StatisticsVectorSqliteTests`, SQLite store with reopen); Android T107 (not verified before then) |

---

## Common Format for Matching Suites

Applies to: `site-matching.json`, `app-matching.json`, `folder-matching.json`, `empty-lists.json`, `core-rules-spec.json`, and `windows-path-compat.json`.

Top-level fields: `version` (integer, currently `1`), `suite` (string), `description` (string), `cases` (array).

| Case field | Type | Meaning |
| --- | --- | --- |
| `id` | `string` | Unique case identifier within the file. |
| `requirement` | `string` | Specification requirement exercised (`docs/spec/`). |
| `kind` | `string` | `"site"` (website open), `"app"` (application start), or `"folder"` (folder open). |
| `pathStyle` | `string` (optional) | Required for `"app"` and `"folder"` cases: `"windows"` (`\` and `/` separators, drive/UNC roots, case-insensitive) or `"unix"` (`/` only, `\` is an ordinary character, case-sensitive). Omitted for `"site"` cases. |
| `allowed` | `array` | Allowlist entries: `{ "pattern": "..." }` for `"site"`, `{ "path": "..." }` for `"app"`, `{ "path": "...", "includeSubfolders": true\|false }` for `"folder"`, or `[]` for empty-list cases. |
| `input` | `string` | Candidate URL/host, executable path, or folder path. |
| `expected` | `string` | `"allow"` or `"deny"`. |
| `hostContext` | `object` (optional) | Used only in `windows-path-compat.json` when a stored value is not fully qualified and depends on the Windows host (`currentDrive`, `currentDirectories`). Cases without `hostContext` must yield the same result with pure-string path rules on any host OS. |
| `note` | `string` (optional) | Human-readable explanation. |

---

## Format for `site-normalization.json`

Top-level fields: `version`, `suite`, `description`, `cases`.

Two case kinds:

1. `kind: "normalize"` — validates and normalizes a single raw user input (`SITE-003`):
   - `id`, `requirement`, `kind`, `input`, `expectedValid` (`boolean`), `expectedNormalized` (`string | null`), optional `note`.
2. `kind: "deduplicate"` — normalizes a candidate input and checks whether it is a duplicate of `existing` (already-normalized patterns):
   - `id`, `requirement`, `kind`, `existing` (`string[]`), `candidate` (`string`), `expectedNormalized` (`string | null`), `expectedDuplicate` (`boolean`), `expectedAccepted` (`boolean`), optional `note`.

---

## Format for `profile-composition.json`

Specification-level shared examples for simultaneous active profile rule composition, encoding the
owner-approved rule in [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles)
([L1 owner answers, 2026-11-18](../docs/spec/decisions.md#l1-profiles-default-exceptions-and-protection)),
empty-category semantics ([PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions)),
session termination ([SM-004](../docs/spec/study-mode.md#sm-004-ending-a-session-removes-its-restrictions)),
active profile edit rejection across every protection level and post-deactivation editing ([SM-005](../docs/spec/study-mode.md#sm-005-editing-a-profile-during-a-session), [B1 owner decision, 2026-12-14](../docs/spec/decisions.md#ob-protection)),
and strict-level protection ([PROT-004](../docs/spec/protection.md#prot-004-strict-level)).

Top-level fields: `version`, `suite`, `provenance`, `description`, `cases`.

| Case field | Meaning |
| --- | --- |
| `id` | Unique case name. |
| `requirements` | List of specification requirements exercised (`docs/spec/`). |
| `kind` | `evaluate` (single-category static evaluation), `evaluate-multi-category` (independent per-category evaluation), `transition` (single before/after state transition), or `transition-sequence` (ordered multi-step state transitions, e.g. deactivate -> edit -> reactivate). |
| `category` | Category evaluated (`website` or `app`) for `evaluate`, `transition`, and `transition-sequence` cases. |
| `activeProfiles` / `initialActiveProfiles` | Active profile entries (`id`, `mode`: `allowlist` or `blocklist`, optional `protectionLevel` string or `protectionLevels` parameterized array of levels to execute the transition against, and `items` or per-category `categories` map). Items are abstract already-matched identifiers; path/domain matching is tested in category-specific suites. |
| `assertions` / `beforeAssertions` / `afterAssertions` | Candidate items (with `category` for `evaluate-multi-category`) and `expected` result (`allow` or `deny`), with optional `note`. Active-edit rejection cases must include at least one discriminating item in both `beforeAssertions` and `afterAssertions` whose effective outcome would flip if the rejected edit had been applied. |
| `action` / `steps` | For `transition` cases, a single `action`; for `transition-sequence` cases, an array of `{ action, afterAssertions }` steps. Session actions (`endSession`, `startSession`, `extendSession` with `extensionMinutes`, `explicitConfirmation: true` for protected sessions including `strict` per C2, `expectedAccepted`, `expectedItemsAfter`) are distinct from profile edits (`editProfile` with `profileId`, `newItems`, `expectedAccepted`, `expectedItemsAfter`, optional `note`). Active profiles reject real (non-no-op) `editProfile` operations across the full 3 × 4 matrix (add blocked item, add allowed item, empty active list × `normal`, `friction`, `password`, `strict`) and leave `expectedItemsAfter` and effective restrictions unchanged; `editProfile` succeeds only after the profile is deactivated. Early-exit authorization challenges are outside this suite's scope. |

## Format for `profile-modes.json`

Concrete-identifier shared examples for the effective restriction of one or more active profiles: allowlist and blocklist profiles for applications, websites and folders ([PRF-002](../docs/spec/profiles.md#prf-002-profile-mode), [PRF-004](../docs/spec/profiles.md#prf-004-empty-list-means-no-restrictions), [PRF-005](../docs/spec/profiles.md#prf-005-multiple-active-profiles)), essential exceptions ([APP-005](../docs/spec/apps.md#app-005-system-applications-are-not-blocked), [APP-007](../docs/spec/apps.md#app-007-basic-essential-applications), [L6](../docs/spec/decisions.md#l6-default-set-selected-under-the-owners-delegation)), the nonrecursive root ([FLD-004](../docs/spec/folders.md#fld-004-the-system-drive-root-is-always-allowed), [N2](../docs/spec/decisions.md#n2-windows-folder-activation)) and the website-restriction query ([SITE-006](../docs/spec/sites.md#site-006-unsupported-browsers-are-blocked)). Unlike `profile-composition.json`, items are real identifiers matched by the platform's path and host rules. Blocklist folder entries that target the system drive root and the blocklist [FLD-005](../docs/spec/folders.md#fld-005-action-on-blocking) fallback are excluded until the owner answers T032 question Q1.

Top-level fields: `version` (integer, `1`), `suite`, `provenance`, `description`, `cases`. A consumer fails on a missing file, an unknown `version` or an unknown field value it cannot interpret; it does not skip them.

| Case field | Meaning |
| --- | --- |
| `id` | Unique case name. |
| `requirements` | Specification requirements exercised. |
| `platforms` | Non-empty array of `windows`, `linux`, `android`. The case runs once per listed platform: the profile reader takes the application and folder entries of that `platformRules` key, and the platform sets the identifier style. `windows`: drive paths, case insensitive, `\` and `/`. `linux`: Unix paths, case sensitive, only `/`. `android`: package names, compared exactly, with no folders. Website lists are shared and the same under every platform, so website-only cases list all three. A consumer runs the platforms it implements (the C# consumer runs all three; they are pure string logic and need no Linux or Android host). |
| `essentialExceptions` | Optional plain identity sets in the platform's identity form: `protectedSystemComponents` (never denied in any mode, even when an active blocklist names them) and `enabledDefaultExceptions` (enabled ordinary defaults: they supplement every nonempty allowlist application category and never cancel a block from any active blocklist). A default that is disabled or removed is omitted from the array. |
| `activeProfiles` | The simultaneously active profiles: `id`, `mode` (`allowlist` or `blocklist`) and optional `applications` (strings), `websites` (host patterns) and `folders` (`{ "path", "includeSubfolders" }`). An omitted or empty list imposes no restriction. `[]` means no active session. |
| `assertions` | Checks of the effective result: `{ "category": "application" \| "website" \| "folder", "input", "expected": "allow" \| "deny", "note"? }`, or the website-restriction query `{ "query": "restrictsWebsites", "expected": true \| false }` (true when any active profile has a nonempty website list, in either mode). |
| `steps` | Optional ordered state changes, each with `assertions` checked afterwards: `{ "endSession": "<profile id>" }` removes that profile's contribution and keeps the rest (SM-004); `{ "startSession": { profile } }` activates a profile defined inline. |

Composition rule: per category independently, empty lists contribute no restriction, nonempty allowlists intersect, nonempty blocklists union, and a block from any profile wins. The root `C:\` without subfolders stays accessible when allowlist folder rules apply and alone restricts nothing; a Windows allowlist does not need to list it.

## Format for `trigger-timers.json`

Top-level fields: `version`, `suite`, `description`, `cases`. All times are whole seconds. Each case has `id`, `requirements`, `description`, a starting `clock` and ordered `steps`. The behavior rules are in [triggers.md](../docs/spec/triggers.md#timed-session-behavior-c1-c2-t088).

`clock`: `bootId` (string, or `null` when the platform has no boot identifier), `monotonicSeconds` (suspend-inclusive monotonic reading), `wallClockUtc` (RFC 3339), optional `wallClockTrusted` (default `false`).

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `advance`, `suspend` | `seconds` | Real time passes: monotonic and wall clock both move. `suspend` means the device sleeps and no tick runs. |
| `setWallClock` | `deltaSeconds` | The user moves the wall clock only. |
| `dstShift` | `deltaSeconds` | The local UTC offset changes; UTC does not. |
| `monotonicJump` | `deltaSeconds` | The monotonic reading jumps within the same boot (a fault or manipulation). |
| `setWallClockTrusted` | `trusted` | Whether later readings carry a trusted wall clock. |
| `reboot` | `downtimeSeconds`, `monotonicAfterSeconds` | The process stops and the device reboots: new boot identifier, monotonic restarts at `monotonicAfterSeconds`, wall clock moves by `downtimeSeconds` (may be negative). The process starts again. |
| `stop`, `restart` | — | Process stop; process start (a new engine over the same stored state, same boot). |
| `start` | `timer`, `durationSeconds`, `protection`, `expect` | Start a timer at `normal`, `friction`, `password` or `strict`. |
| `extend` | `timer`, `seconds`, `confirmed`, `expect` | Extend; `confirmed` is the explicit user confirmation. |
| `shorten` | `timer`, `seconds`, `earlyExitCheckPassed`, `expect` | Shorten after the level's early-exit check. |
| `pause` / `resume` / `remove` | `timer`, `earlyExitCheckPassed` (pause), `expect` | Pause, resume, or remove after the session ended. |
| `tick` | `reported` | Recovery or periodic evaluation; `reported` lists exactly the timers whose expiry this tick reports, in identifier order. |
| `check` | `timer`, `expect` | `expect.status` (`running`, `paused`, `expired`, `unavailable`, `notFound`) with optional `remainingSeconds`, `elapsedUnverified` and `expiryReported`. |
| `reportCount` | `timer`, `expect` | Total expiry reports for the timer in the case. |
| `storeCorrupt` / `storeNewerVersion` / `storeDelete` | `timer` | Damage the stored row, mark it as written by a newer row format, or delete it outside the engine. |

Command `expect` values: `started`, `extended`, `paused`, `resumed`, `shortened`, `removed`, `invalidDuration`, `confirmationRequired`, `earlyExitCheckRequired`, `notAllowedAtStrict`, `alreadyExists`, `notFound`, `notRunning`, `notPaused`, `expired`, `unavailable`.

## Format for `protection-policy.json`

Top-level fields: `version` (`1`), `suite`, `provenance`, `description`, and the case groups below. Rules: [PROT-T1 to PROT-T3](../docs/spec/protection.md#shared-protection-decisions-and-challenges-t096). A consumer fails on a missing file, an unknown `version`, or an unknown enum name; it does not skip them. Names are camel case. All times are whole seconds. The PBKDF2 known answers were computed with Python `hashlib.pbkdf2_hmac`, independently of the C# code.

| Group | Case fields and meaning |
| --- | --- |
| `cases` | Decision matrix. `level`, `action` (`endSession`, `pauseSession`, `shortenSession`, `extendSession`, `controlledServiceStop`, `editActiveProfile`, `startSession`), optional `hasFiniteDeadline` (`startSession`), `expected` = `{ kind: allowed\|checkRequired\|denied, check: none\|confirmation\|frictionChallenge\|passwordOrRecovery, reason: none\|strictNoEarlyExit\|strictBlocksServiceStop\|activeProfileReadOnly\|strictRequiresFiniteDeadline }`. Every level is listed against every action. |
| `serviceStops` | `levels` (levels of all active sessions) and the ordered list of `expected` decisions for one controlled service stop. |
| `configValidation` | A `protection` object in the T021 schema shape and the `expectedIssues` the effective level yields (`frictionMissing`, `passwordMissing`, `strictMissing`, `frictionNoTask`, `frictionWaitOutOfRange`, `frictionPhraseInvalid`). |
| `weakening` | `before` and `after` `protection` objects and `expected`: `unchanged`, `strengthened`, `weakened` or `mixed`. Only the effective level's parameters count. |
| `activeEdits` | A change to the profile of an active session (`change`: `edit`, `delete`, `remoteReplace`): `expectedDecision` is `denied` / `activeProfileReadOnly` at every level (B1), and `expectedComparison` is its informational classification. |
| `phrases` | `configured`, `entered`, `method` (`typed`, `pasted`) and `expected` (`match`, `mismatch`, `pasteNotAllowed`): case-insensitive, surrounding spaces ignored, paste rejected. |
| `frictionTimelines` | `challenge` (`friction` with `waitSeconds` and optional `requiredPhrase`, or `recovery` with `language` (english/russian) and optional `recoveryWaitMinutes`, default 5), `clock` as in `trigger-timers.json`, optional `freshnessSeconds` (default 5), `steps`, and `expectInvalid` when creating the challenge must be rejected. |
| `codeDerivation` | `code`, `saltBase64`, `iterations`, `lengthBytes`, `expectedHex`: PBKDF2-HMAC-SHA-256 over the UTF-8 code (includes RFC 7914). |
| `codeCreation` | `code`, `saltBase64`, `iterations` and the `expectedStored` `{ codeHash, hashAlgorithm, salt }`. `codeHash` is `pbkdf2-sha256$v1$i=<iterations>$<Base64 key>`, `salt` is Base64. |
| `codeVerification` | `stored`, `entered` and `expected` status: `match`, `mismatch`, `unsupportedAlgorithm`, `malformedStoredHash`. |
| `codePolicy` | `code` and `expected`: `valid`, `empty`, `numericLength` (short PIN), `textLength` (outside 4–64 Unicode scalars). 13+ digits are text. |

Timeline `steps` (`op`): `advance` (`seconds`); `setWallClock`, `monotonicJump` (`deltaSeconds`); `report` (`state`: `visible`, `hidden`, `deviceLocked`, `displayOff`); `burst` (`state`, `count` reports at one instant); `heartbeats` (`state`, `seconds`, `intervalSeconds`: a report now, then advance one interval and report again until `seconds` have elapsed); `phrase` (`text`, `method`, `expect`: `accepted`, `waitNotComplete`, `pasteNotAllowed`, `mismatch`, `noPhraseRequired`, `cancelled`); `restart` (`downSeconds`, `savedState`: `kept`, `missing`, `corrupt`; optional `reboot` with `monotonicAfterSeconds`: save the wait, let the time pass, create the challenge again); `cancel`; `check` (`creditedSeconds` exact, and optional `waitComplete`, `complete`, `phraseRequired`, `cancelled`, `stateLost`, `timeUnverified`). A "visible" report vouches for the freshness window that follows it; the credited time is the overlap of the elapsed monotonic interval with that window, and the wall clock is never read.

## Format for `startup-selection.json`

Top-level fields: `version` (`1`), `suite`, `description`, `cases`. Each case has `id`, `requirement`, `kind` and `profiles` (the profiles that exist: `id` and optional `deleted`, a tombstone). A consumer fails on an unknown `version`, `suite` or `kind`. Owner decision [Q4](../docs/spec/decisions.md#q4-profiles-folders-and-default-exceptions) governs the last-used list.

| `kind` | Fields | Meaning |
| --- | --- | --- |
| `resolve` | `selection` (`autoStartBlockingOnLaunch`, `selectionMode` `lastUsed` or `explicit`, `explicitProfileIds`, `lastUsedProfileIds`), `expectedStart`, `expectedSkipped` | The profiles an automatic start begins, in the listed order, and the selected IDs skipped because their profile is missing or deleted. With the setting off both results are empty. Resolution never ends or replaces an active session. |
| `lastUsed` | Ordered `steps`: `manualStart` or `autoStart` with `profiles`, or `end` with `profile`; each has `expectedLastUsed` | After each step, remember the distinct profiles whose manual sessions are still active. Ending one removes it. An automatic start, rejected request or already-active result adds nothing. |

## Format for `trigger-schedule.json`

Top-level fields: `version`, `suite`, `description`, `cases`. Each case has `id`, `requirements`, `description`, `zone` (an IANA time-zone identifier, the device zone at the start), `windows` and ordered `steps`; cases that use `evaluate` also have a `clock` (as for `trigger-timers.json`: `bootId`, `monotonicSeconds`, `wallClockUtc`). The behavior rules are in [triggers.md](../docs/spec/triggers.md#schedules-trg-002-c3-c31-c4).

`windows`: objects with `id`, `days` (`mon` to `sun`), `start` and `end` (`HH:MM` local times), optional `enabled` (default `true`) and optional `allDay` (default `false`; ignores `start` and `end`). This vector shorthand is not a profile wire format: v4 profiles explicitly supply `allDay`, use `startTime` and `endTime`, and omit `timeZone`.

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `query` | `atUtc`, `expect` | Pure evaluation of the windows at an instant in the current zone. `expect.open` says whether an occurrence is open. For an open occurrence `key`, `startUtc`, `endUtc` (`null` when it never closes), `continuous` and `windowIds` (sorted) are checked when present. `nextStartUtc` (the first occurrence that starts after the open one ends, or after the instant) and `nextTransitionUtc` (the next change of the open or closed state) are checked when present; `null` means none. |
| `advance` | `seconds` | Real time passes: monotonic and wall clock both move. |
| `setWallClock` | `deltaSeconds` | The user moves the wall clock only. |
| `setZone` | `zone` | The device time zone changes. |
| `restart` | none | The process restarts: a new schedule source with no memory of earlier runs. |
| `evaluate` | `expect` | Evaluates the schedule source at the clock. `expect.state` (`active`, `inactive`), `reason` (`scheduleWindowOpen`, `scheduleClosed`, `scheduleAlreadyRan`), and when present `occurrence` (the occurrence key), `remainingSeconds` (protected time left, `null` for an occurrence that never closes) and `elapsedUnverified`. |

An occurrence key is the start instant of the united occurrence in UTC (`2026-12-14T08:00:00Z`), or `continuous`. Local times convert to instants by one rule, "the earliest instant at which the zone's clock reads the time or later"; the cases in the daylight-saving group specify its results under [Q1](../docs/spec/decisions.md#q1-limits-and-triggers): a skipped end uses the first valid instant and a repeated end uses the first occurrence without reopening. Implementations must not use a library default for ambiguous or nonexistent local times (for example `java.time.ZonedDateTime.ofLocal` moves a skipped time forward by the gap and picks the earlier offset for a repeated one; that differs from this rule for skipped times).

## Format for `trigger-network.json`

Top-level fields: `version`, `suite`, `description`, `cases`. Each case has `id`, `requirements`, `description`, `config` and ordered `steps`. The behavior rules are in [triggers.md](../docs/spec/triggers.md#wi-fi-matching-trg-005-c11).

`config`: `ssid` (compared exactly), optional `accessPointIds` (hardware addresses; matching ignores case and `:` or `-`) and optional `graceSeconds` (default 60). Time starts at an arbitrary monotonic origin and moves only with `advance`.

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `advance` | `seconds` | Protected monotonic time passes. |
| `observe` | `observation`, `expect` | A new observation: `{ "kind": "connected", "ssid", "accessPointId"? }` (`ssid` may be `null` or empty when unreadable), `{ "kind": "notConnected", "transport"? }` (confirmed non-Wi-Fi; `ethernetOnly`, `mobileOnly`, `vpnOnly` or `disconnected`), or `{ "kind": "unavailable", "cause": "permissionMissing" \| "observationLost" \| "notSupported" }`; then the result is checked. |
| `evaluate` | `expect` | Evaluates the last observation at the current time. |

`expect`: `state` (`active`, `inactive`, `unavailable`), `reason` (`networkMatched`, `networkNotMatching`, `networkGraceHold`, `networkGraceExpired`, `networkPermissionMissing`, `networkObservationLost`, `networkNameUnreadable`, `networkNotSupported`), `occurrence` (`wifi-connection-<n>` or `null`; `n` counts confirmed connections from 1) and optionally `graceRemainingSeconds`. Only a confirmed lost match starts grace. A subsequent unavailable observation cannot pause, restart or extend it. At expiry `networkGraceExpired` ends the previous reason even when the observation itself is still unavailable.

## Format for `trigger-combination.json`

Top-level fields: `version`, `suite`, `description`, `cases`. Each case has `id`, `requirements`, `description`, `profiles` and ordered `steps`. The behavior rules are in [triggers.md](../docs/spec/triggers.md#combining-activation-reasons-trg-006-c5-c6-b1-b5-c11). Session identifiers are `s1`, `s2`, ... in the order sessions are requested within the case.

`profiles`: objects with `id`, `revision`, `protection` (`normal`, `friction`, `password` or `strict`) and `sources` (`{ "id", "kind" }` with `kind` `manual`, `schedule`, `networkOrLocation`, `timeLimit` or `launchLimit`). The last two are not session reasons even when active. Only an existing friction, password or strict session can retain its own previously active, unsuppressed network reason on observation loss. Unknown observations cannot start a session, renew a deadline or undo suppression. Steps use the profile `p1` unless they name another with `profile`.

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `report` | `reports`, `expect` | One batch of reports: `{ "source", "state": "active" \| "inactive" \| "unavailable", "occurrence"?, "remainingSeconds"?, "reason"?, "profile"? }`. The batch is applied together; implementations must give the same result in any order of `reports`. `kindOverride` sets the reported kind. A kind that disagrees with the source, or either limit kind, must be ignored. |
| `endByUser` | `expect` | The user ends the session after the early-exit check. `expect.result`: `ended`, `noActiveSession`, `unknownProfile`. |
| `configure` | `revision`, `sources`, `protection`, `expect` | A trigger edit. `expect.result`: `applied`, `unchanged`, `rejectedActiveProfile`. |
| `restoreSession` | `session`, `kind`, `expect` | Adopts a recovered session without a start request. `expect.result` is `true` or `false`. |

`expect`: `calls` (every step: the session start and end requests made by the step, in order: `{ "call": "start", "session", "kind", "reasons", "remainingSeconds"?, "profile"? }` and `{ "call": "end", "session", "reason": "allReasonsCleared" \| "endedByUser", "profile"? }`), optional `ignored` (reports for unknown sources or profiles or with a wrong kind), and optional `state` (`session`, `kind`, `reasons`, `suppressed`, `unavailable`, `remainingSeconds`, `profile`). `reasons` lists contributing sources ordered manual, schedule, then network or location, and by identifier within a kind.

## Format for `emergency-exit.json`

Top-level fields: `version` (`1`), `suite` (`"emergency-exit"`), `provenance`, `description`, `configValidation`, and `cases`. Rules: [PROT-T4 and PROT-T5](../docs/spec/protection.md#shared-strict-level-emergency-exit-t097). The case-level `emergencyExit` setting governs every session. Only `confirm` after the visible wait can spend a use. A consumer fails on a missing file, an unknown `version`, or an unknown enum/step name; it does not skip them. All wait times are whole seconds.

- `configValidation`: `{ id, requirements, protection, emergencyExit, expectedIssues }` validating `emergencyExit` against B6 (`1–10` uses per `day` or `week`, `1–60` delay minutes, or `strictMissing`).
- `cases`: scripted multi-session scenarios sharing one OS-user `EmergencyExitAllowanceLedger`:
  - `clock`: `bootId`, `monotonicSeconds`, `wallClockUtc`, optional `localOffsetMinutes` (default `0`).
  - Optional `freshnessSeconds` (default `5`), optional `initialLedger` (`{ "YYYY-MM-DD": count }`), and `sessions` (`sessionId -> { protection }`).
  - `steps` (`op`): `request` (`session`), `confirm` (`session`), `report` (`session`, `state`), `burst` (`session`, `state`, `count`), `heartbeats` (`session`, `state`, `seconds`, `intervalSeconds`), `advance` (`seconds`), `suspend` (`seconds`), `setWallClock` (`deltaSeconds`), `shiftLocalOffset` (`deltaMinutes`), `monotonicJump` (`deltaSeconds`), `restart` (`session`, `downSeconds`, `savedState`: `kept`\|`missing`\|`corrupt`, optional `reboot` + `monotonicAfterSeconds`), `cancel` (`session`), `check` (`session`, `expectedState`, optional `expectedDenialReason`, `creditedSeconds`, `requiredSeconds`, `usedInPeriod`, `maxUsesPerPeriod`, `grant` `{ sessionId, releaseOtherSessionRestrictions, releaseAccountSwitchRestriction, grantedOnDeviceDate }` or `null`, `stateLost`, `timeUnverified`), and `checkLedger` (`expectedUsesByDate`).

---

For both T149 limit suites, `activation` describes a limit's state, not a profile start. Exhaustion reports only its target or configured group members. Rule identity is not usage identity. A group reads the union of member spans within each boot and captured device date. A subsequent rule edit or removal does not erase the target's counters. A new deliberate launch has a distinct event identity even at the same timestamp; retrying the same delivery is not another deliberate action.

## Format for `trigger-budgets.json`

Top-level fields: `version`, `suite`, `provenance`, `description`, `cases`. Each case has `id`, `requirements`, `description`, `zone` (IANA time zone for the device calendar), a starting `clock` (`bootId`, `monotonicSeconds`, `wallClockUtc`), `limits` (`id`, `profile`, `kind` (`app`, `website` or `group`), `targets`, `allowanceSeconds`) and ordered `steps`. [Q1](../docs/spec/decisions.md#q1-limits-and-triggers) supersedes T090's provisional interpretations. The rules are in [triggers.md](../docs/spec/triggers.md#daily-time-budgets-and-launch-limits-t090).

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `mark` | `name` | Records the current monotonic reading under a name. |
| `advance`, `suspend` | `seconds` | Real time passes; `suspend` also means no usage is measured while asleep. |
| `interval` | `target`, `startMark`, `endMark` (optional) | Reports a foreground interval of `target` from `startMark` to `endMark` (default: now) to the usage port. |
| `setWallClock` | `deltaSeconds` | The user moves the wall clock only; usage is measured from monotonic readings and does not change. |
| `setZone` | `zone` | The device time zone changes. |
| `reboot` | `downtimeSeconds`, `monotonicAfterSeconds` | New boot identifier; monotonic restarts at `monotonicAfterSeconds`; intervals spanning the reboot are not measured. |
| `restart` | — | Process stop and start over the same stored state, including the spans already charged. |
| `tick` | — | Drains the usage port and applies intervals to the ledger. An interval that overlaps an earlier tick's interval, in either delivery order, adds only the part not charged before. |
| `setLimit` | `limit`, `allowanceSeconds` | Creates or edits a limit (C10: consumption is kept). |
| `remove` | `limit` | Removes the rule, not the date's target history. Later rules can use the existing counters. |
| `corrupt`, `newerVersion` | `limit`, `date` | Damages the stored row for the limit and device date, or marks it as written by a newer row format. |
| `check` | `limit`, `expect` | `expect.state` (`running`, `exhausted`, `unsupported`, `unavailable`) with `consumedSeconds`, `remainingSeconds`, `deviceDate` and `activation` (`active`, `inactive`, `unavailable`). |
| `stored` | `limit`, `expect` | `expect.date`, `expect.status` (`missing`, `valid`, `corrupt`, `unsupportedVersion`) and `expect.seconds`: the persisted value for the device date. |

## Format for `trigger-launches.json`

Top-level fields: `version`, `suite`, `provenance`, `description`, `cases`. Each case has `id`, `requirements`, `description`, `zone`, a starting `clock`, `limits` (`id`, `profile`, `target`, `maxLaunchesPerDay`) and ordered `steps`. [Q1](../docs/spec/decisions.md#q1-limits-and-triggers) supersedes T090's provisional interpretations. The rules are in [triggers.md](../docs/spec/triggers.md#daily-time-budgets-and-launch-limits-t090).

| Step `op` | Fields | Meaning |
| --- | --- | --- |
| `advance` | `seconds` | Real time passes. |
| `setWallClock` | `deltaSeconds` | Change the wall clock only; this does not merge separate opens. |
| `setZone` | `zone` | The device time zone changes. |
| `reboot` | `downtimeSeconds`, `monotonicAfterSeconds` | Change the boot identifier without resetting the device date's counters. |
| `restart` | — | Process stop and start over the same stored state. |
| `setLimit` | `limit`, `maxLaunchesPerDay` | Creates or edits a limit (C10: counts are kept). |
| `launch` | `limit`, `target`, `kind` (`deliberate`, `helper`, `technical`), `expect` | Reports a launch event; `expect` is `counted`, `denied`, `ignored` or `unavailable`. |
| `tick` | — | Applies retained and drained events to the ledger. |
| `corrupt` | `limit`, `date`, `counter` (`launches`, `deniedAttempts`) | Damages the stored counter row. |
| `check` | `limit`, `expect` | `expect.state` (`open`, `reached`, `unavailable`) with `launches`, `denied`, `deviceDate` and `activation`. |
| `stored` | `limit`, `expect` | `expect.date`, `expect.counter`, `expect.status` and `expect.value` for the persisted counter. |

Consumers: `FocusManager.Core.Tests` runs both files through `TimeBudgetVectorTests` and `LaunchLimitVectorTests` (with `DailyPeriod` and the activation sources). `FocusManager.Persistence.Sqlite.Tests` covers the SQLite ledger store used by the same rules, including two store handles on one file (no lost usage, one launch past the limit) and failed steps. Android consumers are deferred to T093/T094.

## Format for `statistics-aggregation.json`

Top-level fields: `version` (`1`), `suite` (`"statistics-aggregation"`), `description`, and `cases`. Rules: [STAT-001 to STAT-005](../docs/spec/stats.md) with the T104 clarifications, and [P2 G3–G6](../docs/spec/decisions.md#p2-statistics-and-commercial-scope) and [P5](../docs/spec/decisions.md#p5-final-clarifications-and-session-boundary).

- `cases`: `{ id, requirement, zone, readZone?, restDays?, input, expect }`. `zone` is the IANA identifier captured at recording. `readZone` simulates travel before a later read; existing dates do not move. `restDays` lists explicit rest dates as `YYYY-MM-DD`. Profile weekday schedules and their effective dates are exercised separately in SQLite tests.
  - `input.sessions`: `{ sessionId, profileId, startedAtUtc, endedAtUtc, actualDurationSeconds, plannedDurationSeconds (or null), outcome }`, where `outcome` is `completed`, `endedEarly`, `emergencyExit` or `interrupted`.
  - `input.usage`: `{ date, category (app or website), target, durationSeconds }`; each entry adds to the date's total for that target.
  - `input.attempts`: `{ eventId, category (app, website, folder or content), target, attemptedAtUtc }`; a repeated `eventId` is a retried delivery and adds no attempt.
- `expect`: optional lists, each entry checking only the fields it names:
  - `days`: `{ date, focusedSeconds, completedSessionCount, endedEarlySessionCount, emergencyExitSessionCount, interruptedSessionCount, qualifyingDay, usage, blockedAttempts }`.
  - `dayComparisons`: `{ date, current, previous }`, the day against the previous day, where each period has `focusedSeconds`, `completedSessionCount`, `endedEarlySessionCount`, `qualifyingDayCount`, `usageSeconds` and `blockedAttemptCount`.
  - `weekComparisons`: `{ anyDay, current, previous }`, the Monday-to-Sunday week containing `anyDay` against the previous week, with the same period fields.
  - `progress`: `{ asOf, totalFocusedSeconds, completedSessionCount, endedEarlySessionCount, currentStreakDays, bestStreakDays }`.
- Comparison: each listed field must equal the result; arrays (`usage`, `blockedAttempts`) must match in count and order. Usage and attempt lists are ordered by category (`app` before `website`), then target.
- [Q3](../docs/spec/decisions.md#q3-statistics): the `asOf` day is still in progress. A missing session does not break the streak until that day closes unless the day is exempt, while a qualifying session counts immediately.

---

## How Platform Consumers Run These Vectors

### C# (.NET Desktop Agent — `FocusManager.Core` / Windows & Linux)
- `tests/Shared/FocusManager.Core.Tests/FocusManager.Core.Tests.csproj` copies `test-vectors/**/*.json` into the test output directory (`test-vectors/`).
- `SharedRuleVectorsTests` loads `site-matching.json`, `site-normalization.json`, `app-matching.json`, `folder-matching.json`, and `empty-lists.json`, evaluating matching cases through `RuleEvaluator` with `PathRules.Windows` and `PathRules.Unix`. `site-normalization.json` is checked against a test-only reference oracle; it does not test the current Windows UI input component.
- `CoreRulesSpecVectorTests` runs `core-rules-spec.json`; `WindowsPathCompatVectorTests` runs the pure-string cases in `windows-path-compat.json`, and `FocusManager.Platform.Windows.Tests` runs all `windows-path-compat.json` cases including `hostContext`.
- `TriggerTimerVectorTests` runs `trigger-timers.json` against `SessionTimerEngine` with an in-memory store and `FakeProtectedClock`; `SqliteSessionTimerStoreTests` runs the same file through `SqliteSessionTimerStore`, with a new store for every simulated process.
- `ProtectionPolicyVectorTests`, `ExitChallengeVectorTests` and `PasswordCodeVectorTests` run `protection-policy.json` against `ProtectionPolicy`, `ProtectionConfigComparer`, `ExitChallenge` and `PasswordCodeHasher` with `FakeProtectedClock`.
- `StartupSelectionVectorTests` runs `startup-selection.json` against `StartupSelectionResolver` and `ActiveSessionService`.
- `ScheduleVectorTests`, `NetworkVectorTests` and `CombinationVectorTests` run `trigger-schedule.json`, `trigger-network.json` and `trigger-combination.json` against `ScheduleEvaluator` and `ScheduleActivationSource`, `WifiMatcher`, and `TriggerCombiner` with `FakeProtectedClock`; the combination suite also runs every case with each report batch reversed, rotated and shuffled.
- `EmergencyExitVectorTests` runs `emergency-exit.json` against `EmergencyExitStateMachine`, `EmergencyExitAllowanceLedger`, and `EmergencyExitConfigValidator` with `FakeProtectedClock`.
- Command: `dotnet test FocusManager.Shared.slnf` (and `dotnet test FocusManager.Windows.slnf` on Windows).

### TypeScript (Tauri 2 Desktop UI — T018)
- Import or read `test-vectors/site-normalization.json` in the frontend unit test runner (e.g. Vitest) to verify UI host-pattern validation, trimming, and duplicate detection (`SITE-003`) before sending rules over IPC.
- If the UI previews rule matching or profile composition, also consume `site-matching.json` and `profile-composition.json`.

### Kotlin (Android App — Android rule/enforcer tasks)
- Load `test-vectors/site-matching.json`, `test-vectors/site-normalization.json`, and the website/app empty-list cases in `test-vectors/empty-lists.json` from JUnit unit tests (Gradle `testDebugUnitTest`).
- Desktop folder suites (`folder-matching.json`, `windows-path-compat.json`) and desktop file-path `app-matching.json` cases are desktop-specific (`FLD-*` is `n/a` on Android; Android apps are matched by package name).
- When multi-profile composition is implemented on Android, consume `profile-composition.json` as well.
- The Android trigger runtime (T093) runs `trigger-timers.json` with its own fake clock and Room store, and `trigger-schedule.json`, `trigger-network.json` and `trigger-combination.json` with its own schedule, Wi-Fi and combiner implementations (the geofence adapter, T094, reports through the same activation contract).
- The Android protection code (T102) runs `protection-policy.json` (PBKDF2 with `PBKDF2WithHmacSHA256` over the UTF-8 code, and the visible-wait timelines with its own fake clock) and `emergency-exit.json`. Until then it is not verified.
