# Account and synchronization (SYNC)

The cloud platform is Firebase (D2, ADR-0006). [K3](decisions.md#k3-cloud-availability-and-cost-constraint)
permits cloud from the first version when needed, superseding D1's first-version/no-cloud restriction.
The owner's later [L2 clarification](decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost)
sets Google and email sign-in, latest-change-wins conflicts, independent local sessions and the accepted
operating budget below. [P3 H1](decisions.md#p3-accounts-and-synchronization) requires working profile, settings and statistics synchronization in the first public release.

[T037](../../tasks/T037-resolve-account-and-sync-contract.md) still owns the versioned technical
contract, account and device association, deletion and reconnect details. [T060](../../tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md)
estimates costs against a EUR 0/month target and a EUR 5/month operating budget. Blaze is acceptable if
needed; this is an operating budget and plan permission, not an actual billing upgrade, enforceable technical spending
cap or authorization to change external resources. Costs above EUR 5/month need a new owner decision.

H7. Notify at EUR 2/month, enter economy mode at EUR 4 and review spending at EUR 5. Reduce optional analytics and detailed history traffic before summaries, settings, authentication and profile preservation. Keep local operation available. Validate cost controls before deployment.

### SYNC-001 Local first
All data is stored on the device. All local client functions work offline; local blocking does not
require an account or a live cloud check for each action (GEN-005, L2). Sign-in, registration and
cloud synchronization require a network connection.

Platforms: Android — planned · Windows — partial (local SQLite storage, no database server — WIN-006) · Linux — planned · iOS — deferred

### SYNC-002 Optional account
Local functionality is available without an account. An account enables free synchronization
across devices ([M1](decisions.md#m1-completely-free-product-data-monetization-planning-deferred)). Sign-in uses **Google and email** (L2). Apple sign-in
is not added as a requirement by this decision; iOS remains deferred.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred

H2/H5. Preview first-sign-in merge. Keep distinct same-name profiles, label their origin and prevent silent replacement. At sign-out offer to retain or remove local data without ending protected sessions. Isolate accounts, list and unlink devices, explain and confirm account deletion. Never auto-import another account’s cache.

### SYNC-003 Free synchronization
Synchronizing profiles, settings, and statistics between the user's devices is part of the free
product (M1). Synchronization conflicts use **the latest change wins** (L2). This product
rule still needs a versioned technical contract for ordering/ties, deletion, offline/reconnect and
statistics merging in T037. Shared history does not control another device's active blocking session.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: costs depend on services and usage. T060 covers authentication, documents and traffic, including quotas and cost controls. The EUR 0 target and EUR 5/month
accepted operating-budget ceiling do not establish free operation at scale or an enforceable technical spending cap.

H3/H4. Propagate edits and deletions at first reconnect, including after a long absence. Prevent stale resurrection. Merge independent changes. For conflicting fields use version lineage and the latest reliably ordered change. Preserve a distinguishable conflict copy when order is uncertain. Allow short-term recovery of prior versions. Test clock skew and reversed upload order. Local editing is allowed only after profile deactivation. Queue incoming changes or deletion for an active profile until deactivation without changing its running restrictions.

H6. Within enabled account sync, eligible categories default on. Offer individual controls for sensitive categories only. Ordinary categories still appear in the explanation of what is shared. Keep protected password material, live sessions, emergency counters, notification content and coordinates local. Wi-Fi identifiers remain local by default under C11. SYNC-005 platform scope remains in force. Respect applicable disclosure and permission requirements before transfer. Personal sync does not grant developer or commercial access.

[H6.1](decisions.md#p5-final-clarifications-and-session-boundary). Once the user enables personal sync, eligible application usage and domain history both default on. Offer separate switches for these sensitive categories. For example, disabling domain history stops new and queued domain uploads, including on reconnect, while eligible app totals continue. Keep personal reporting local for excluded categories. Account deletion includes associated statistics and awards. Do not restore them from an offline replica.

### SYNC-004 Removed: one session across all devices
**Removed by L2 on 2026-11-18.** The former requirement and A3 direction for automatic cross-device
session start/stop are superseded. This identifier stays reserved for traceability; it is not an
active requirement and must not be reused for another capability. A shared account has independent
local sessions: starting or stopping blocking on a PC does not start or stop blocking on a phone,
and vice versa. Profiles/settings/history may synchronize under the remaining requirements.

### SYNC-005 Platform-specific data
Application and folder lists are platform specific and synchronize only between devices
on the same platform; websites, keywords, and schedules synchronize across all platforms.

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
Note: on iOS, applications are opaque tokens that cannot be synchronized even between iPhones.
Linux development remains on the J1 owner hold; iOS remains deferred.

### SYNC-006 Backup and transfer only through an account
Data for users with an account is stored on the backend; settings are backed up and transferred to a new
device only by signing into the account. There is no file export or import (D5).
A local copy remains on the device so all local functions work offline (GEN-005, L2).

Platforms: Android — planned · Windows — planned · Linux — planned · iOS — deferred
