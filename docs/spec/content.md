# Content (CNT)

Current owner decisions: [2026-12-14](decisions.md#oe-browsers-and-content).

Blocking the contents of applications and websites rather than the entire application or website (decision E1).

### CNT-001 Keywords
Keywords can be added to a profile. During a session, pages and search queries
containing these words in the address or query text are blocked.

Platforms: Android — planned · Windows — research (`T116` / accepted [ADR-0015](../architecture/decisions/0015-windows-content-filtering.md)) · Linux — research (on [J1](decisions.md#j1-linux-development-hold) hold) · iOS — n/a (no access to content)
Note: on Android — through accessibility services (address bar, search field); on desktop, `T116` / accepted [ADR-0015](../architecture/decisions/0015-windows-content-filtering.md) found native `URLBlocklist` / `WebsiteFilter` policies insufficient for arbitrary query keywords and SPA client-side routing (`history.pushState`) and proposes a URL-only companion MV3/WebExtension paired with Native Messaging / local IPC (no page-text scraping per `L4`).
Owner decision [L4](decisions.md#l4-registration-consent-and-deferred-content-collection), 2026-11-18:
keyword scope is addresses and search queries. General analysis of visible on-screen/page text is deferred
and must not be researched/implemented until the owner revisits it. This is separate from the specifically
requested section-identification behavior in CNT-002, whose mechanism still needs policy/feasibility evidence.
Planning pointers (T035): Windows research [T116](../../tasks/T116-research-windows-keyword-and-section-filtering.md) and shared/Windows implementation [T066](../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md); Android feasibility [T030](../../tasks/T030-research-android-advanced-capabilities.md) and implementation [T069](../../tasks/T069-implement-android-keyword-and-section-filtering.md); Linux [T071](../../tasks/T071-implement-linux-content-and-notification-controls.md) (conserved on [J1](decisions.md#j1-linux-development-hold) hold).
E2. Approve a companion extension for features requiring it. Local URL and query processing, including in-page navigation, no page-wide keyword scanning or history upload. Store publication remains separate.
E3. Ask the user to enable private browsing access. Temporarily disabling private browsing is an additional user-selected option only, with restoration under N1.
E4. On required extension loss, report unavailable in ordinary mode. In strict mode immediately restart the affected browser, deny all page navigation and display an enable-extension warning until the extension works again. Do not assume disabling the extension can be prevented. Prove feasibility before claiming protection.
E5. Match separate words and phrases in decoded addresses and search queries, case-insensitive with Cyrillic support. Optional substring matching. No automatic stemming or visible-page scanning.

### CNT-002 Application and website sections
Individual sections can be blocked during a session while leaving the rest available
(for example, YouTube Shorts, Instagram Reels, a recommendation feed).

Platforms: Android — planned · Windows — research (`T116` / accepted [ADR-0015](../architecture/decisions/0015-windows-content-filtering.md)) · Linux — research (on [J1](decisions.md#j1-linux-development-hold) hold) · iOS — n/a
Note: on Android — deterministic accessibility-node and browser address-bar checks (`T030` / accepted [ADR-0014](../architecture/decisions/0014-android-advanced-capabilities.md), no general visible-text scanning under `L4`; breaks when target applications update; requires offline-capable local bundled/cached rule definitions per `L2`); on desktop — website sections identified by address (for example, `youtube.com/shorts`, accepted [ADR-0015](../architecture/decisions/0015-windows-content-filtering.md)).
Planning pointers (T035): Windows research [T116](../../tasks/T116-research-windows-keyword-and-section-filtering.md) and shared/Windows implementation [T066](../../tasks/T066-implement-shared-content-rules-and-windows-filtering.md); Android feasibility [T030](../../tasks/T030-research-android-advanced-capabilities.md) and implementation [T069](../../tasks/T069-implement-android-keyword-and-section-filtering.md); Linux [T071](../../tasks/T071-implement-linux-content-and-notification-controls.md) (conserved on [J1](decisions.md#j1-linux-development-hold) hold).
E6. First targets are YouTube Shorts, Instagram Reels and YouTube recommendations. Later candidates include Instagram Explore, Facebook Reels, VK Clips and Reddit home. Verify web and native support separately.
E7. Signed data-only catalog updates with offline caching. Warn on broken section rules and offer whole-app blocking. No silent escalation without a prior user choice.

### CNT-003 Notifications from blocked applications
If enabled in the profile, notifications from blocked applications are hidden during a session.

A dedicated **Blocked notifications** tab lets the user inspect the hidden notifications, including while
a session is active (owner [L5](decisions.md#l5-blocked-notification-viewing)). This is a local/offline view,
not merely a summary shown after the session. Available content depends on the platform permissions and
mechanism; no cloud upload of notification content is authorized. Opening an entry must not bypass the
profile's application/site rules.

Platforms: Android — planned · Windows — research (`T117` / accepted [ADR-0016](../architecture/decisions/0016-windows-notification-suppression.md)) · Linux — research (on [J1](decisions.md#j1-linux-development-hold) hold) · iOS — n/a
Note: no inbox/storage implementation exists yet. T035 split this capability into bounded tasks: Windows research [T117](../../tasks/T117-research-windows-blocked-notification-suppression.md) and Windows/Desktop inbox [T067](../../tasks/T067-implement-windows-blocked-notifications-inbox.md), Android feasibility [T030](../../tasks/T030-research-android-advanced-capabilities.md) and Android inbox [T070](../../tasks/T070-implement-android-notifications-and-blocked-inbox.md), and Linux feasibility [T043](../../tasks/T043-research-linux-folders-notifications-packaging.md) / implementation [T071](../../tasks/T071-implement-linux-content-and-notification-controls.md) (conserved on [J1](decisions.md#j1-linux-development-hold) hold). Record unavailable platform capabilities honestly.
F1. Aim to prevent visible notifications while retaining them in the offline inbox, as described by the owner for Android. Brief Windows appearance is acceptable if unavoidable. Verify sound and banner behavior and disclose limits. No automatic global Do Not Disturb.
F2. Leave unidentified notifications visible, including in allowlist mode.
F3. Default retention seven days. Alternatives are session end, one day or 30 days. Automatic expiry, individual deletion and clear-all. Hide sensitive content by default, respect OS redaction, keep content local and enforce active rules on links and app opens.
F4. Target both website and Store packages. Report unsupported notification functionality on older systems where necessary. Choose packaging and minimum versions after evidence.
