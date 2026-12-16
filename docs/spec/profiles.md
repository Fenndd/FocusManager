# Profiles and modes (PRF)

Current owner decisions: [2026-12-14](decisions.md#ob-protection).

A profile is a named set of rules. Every session runs under a profile (decision E3).

### PRF-001 Multiple profiles
The user can create multiple profiles (for example, “Study”, “Sleep”, “Work”), rename,
edit, and delete them. Profiles are created by the user; no predefined or seeded profiles are provided
([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)). This supersedes the earlier first-launch “Study” profile.

Platforms: Android — planned · Windows — planned (currently one implicit rule set) · Linux — planned · iOS — deferred

[N3](decisions.md#n3-start-profiles-from-scratch) applies to the current desktop test build.
Start the profile version with zero profiles regardless of any previous test lists or rules.
Do not start a session from the old study-mode flag. Future updates preserve real user data.

### PRF-002 Profile mode
A profile has a mode (decision A2):
- **allowlist** (default) — only items in the profile's lists are allowed, plus basic
  essential applications (APP-007);
- **blocklist** — only items in the profile's lists are blocked.

The mode applies to all profile categories (applications, websites, folders).

Platforms: Android — planned · Windows — partial (allowlist only) · Linux — planned · iOS — deferred

### PRF-003 Profile contents
A profile contains:
- lists of applications, websites, and folders (folders — desktop only);
- keywords and blocked application sections (`content.md`);
- whether notification blocking for blocked applications is enabled (CNT-003);
- ways to start sessions (`triggers.md`);
- the protection level and its parameters (`protection.md`).

Platforms: Android — planned · Windows — partial (application/website/folder lists only) · Linux — planned · iOS — deferred

### PRF-004 Empty list means no restrictions
If a category's list in a profile is empty, that category is **not restricted** — in either mode
(decision E7). For example, an allowlist profile containing only a website list restricts websites but not applications.

The implicit Windows root alone does not activate folder restrictions ([N2](decisions.md#n2-windows-folder-activation)). A sites-only profile leaves all folders accessible.

Platforms: Android — planned · Windows — implemented for allowlists (T119 verified the implicit root under FLD-004) · Linux — planned · iOS — deferred

### PRF-005 Multiple active profiles
Multiple profiles can be active simultaneously (for example, a “Sleep” schedule and a manual “Study” session).

Platforms: Android — planned · Windows — n/a currently · Linux — planned · iOS — deferred
Owner decision ([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)): restrictions from active profiles combine — an item is blocked
if **any** active profile restricts it, and a permission from one profile never cancels another profile's restriction.
For each category independently:
- an active profile with an empty list in that category contributes no restriction ([PRF-004](#prf-004-empty-list-means-no-restrictions));
- nonempty allowlists combine by **intersection** (an item must be allowed by every active profile that has a nonempty allowlist in that category);
- nonempty blocklists combine by **union** (an item blocked by any active blocklist profile is blocked);
- when allowlist and blocklist profiles are active together, an item is allowed only if it is allowed by every active nonempty allowlist **and** not blocked by any active blocklist (a block from any profile takes precedence).

Ending one active session removes only that session's contribution and recomputes effective restrictions from the remaining active profiles ([SM-004](study-mode.md#sm-004-ending-a-session-removes-its-restrictions)).

Desktop session set (T130): each active session is an independent device-local record with its own session ID, its profile and its trigger kind. A session can only be started for an existing profile that is not deleted. Active sessions are stored only on the device (L2) and are never part of a synchronized document. The storage allows several sessions (activation reasons) for one profile, as owner decision C6 requires: the profile stays active while any remains, and T089 to T091 add further activation reasons.

T130 behavior, confirmed by the owner on 2026-12-16 ([Q4](decisions.md#q4-profiles-folders-and-default-exceptions)): a manual or automatic-start request for a profile that already has an active session creates no second session; the existing one is reported and the profile's contribution is unchanged. The edit guard rejects edits while any session of the profile exists.

Active profiles cannot be edited or deleted under any protection level. See [SM-005](study-mode.md#sm-005-editing-a-profile-during-a-session).

[Shared examples](../../test-vectors/profile-composition.json) encode active-profile edit rejection across all protection levels, post-deactivation editing, and distinct session actions (T128). Runtime adoption remains with T032. The composition rules above still apply.

### PRF-006 Profiles are synchronized
A user's profiles are identical across all their devices when synchronization is enabled (`sync.md`).
Platform-specific profile parts (desktop folders, applications for a particular OS) are stored separately by platform.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred

### PRF-007 Profile selection for automatic blocking
When the separate automatic-blocking setting starts a new session on application launch, it uses
the last-used profile or profiles by default. The user may configure an explicit selection instead
([L1 owner answers, 2026-11-18](decisions.md#l1-profiles-default-exceptions-and-protection)). The new-session automatic-blocking setting remains **off by default** (K1 Q7).
This selection does not replace restoration of already-active sessions under SM-002.

Desktop resolution (T130): the selection is kept in local storage on the device. With the setting off, resolution starts nothing. In explicit mode it yields the configured profiles; in last-used mode, the last-used profiles. Profiles that no longer exist or are deleted are skipped and the rest are used. Resolution only decides which profiles to start: it never ends, replaces or restarts a session that is already active or being recovered.

"Last used" (owner, 2026-12-16, [Q4](decisions.md#q4-profiles-folders-and-default-exceptions)): the last-used profiles are all manually started profiles that are still active; an automatic start does not change them. The current T130 code still uses the earlier provisional rule (the most recent manual request replaces the list); [T153](../../tasks/T153-apply-owner-answers-to-session-set-and-explorer.md) changes it.


"Launching FocusManager" for automatic blocking (owner, 2026-12-16, [Q4](decisions.md#q4-profiles-folders-and-default-exceptions)) means user sign-in on Windows, and device boot or the first app open after boot on Android (T138, T144).

Platforms: Android — planned · Windows — planned · Linux — planned (on owner hold) · iOS — deferred
