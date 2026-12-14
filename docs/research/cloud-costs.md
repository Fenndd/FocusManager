# Cloud Cost Estimate for Minimal Firebase Architecture (T060)

- **Task:** [T060 — Estimate cloud costs before enabling paid services](../../tasks/T060-estimate-cloud-costs-before-enabling-paid-services.md)
- **Status:** Research report (no billing enabled, no cloud project/resources created, no commercial decisions made)
- **Pricing verification date:** 2026-12-11
- **Applicable owner decisions:** [D2](../spec/decisions.md#d2-cloud-platform-when-needed-), [K3](../spec/decisions.md#k3-cloud-availability-and-cost-constraint), [L2](../spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost), [L3](../spec/decisions.md#l3-billing-channels-and-owner-controlled-commercial-decisions), [ADR-0006](../architecture/decisions/0006-local-storage-and-firebase.md)
- **Operating budget under evaluation (L2):** Target **EUR 0/month**; accepted operating-budget ceiling **EUR 5/month** (Blaze acceptable if needed; costs above EUR 5/month require a new owner decision; explicit owner approval required before any billing upgrade or external configuration).

---

## 1. Executive Summary

1. **EUR 0/month is feasible for early beta and small launches (up to ~1,000–5,000 MAU with lightweight sync)**, even on the **Blaze** plan, provided the sync protocol is pull-on-change / coarse-grained and Artifact Registry image cleanup is configured.
2. **A Blaze billing account is required as soon as a trusted entitlement backend (Cloud Functions 2nd gen) is needed** for cross-platform subscriptions ([PAY-005](../spec/monetization.md#pay-005-one-subscription-for-all-platforms), Google Play + Stripe per L3). Spark can run Auth + Firestore only (no Cloud Functions, no server-side webhook validation).
3. **EUR 5/month (~USD 5.43 at 1 EUR = 1.0855 USD, excluding VAT/FX fees) is feasible into moderate scale (~12,500–17,000 MAU)** under a disciplined sync design, **but is NOT guaranteed**—a chatty listener/per-event-write design can exceed EUR 5/month at only 5,000 MAU (~EUR 11–16/month).
4. **Critical technical cost-control gap:** Google Cloud does **not** offer a universal, instantaneous hard monthly spend cap across Firebase. Native **Spend Cap Budgets** cover Cloud Run / Cloud Run functions, **not Cloud Firestore**. Standard **Budget Alerts** are notifications only (with reporting lag) and do not stop billing.
5. **Offline resilience holds regardless of cloud quota exhaustion:** per [L2](../spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) and [SYNC-001](../spec/sync.md#sync-001-local-first), local blocking, profile editing, local schedules/timers, and local statistics continue offline with independent per-device sessions (removed [SYNC-004](../spec/sync.md#sync-004-removed-one-session-across-all-devices) is not revived).

---

## 2. Verified Primary Vendor Pricing & Quotas (2026-12-11)

All vendor prices are quoted in **USD** in primary Google Cloud / Firebase documentation.

### 2.1 Currency, Region & Tax Assumptions

| Parameter | Assumption (explicitly labelled) | Notes / Uncertainty |
| --- | --- | --- |
| Exchange rate | **1 EUR = 1.0855 USD** (`1 USD ≈ 0.9212 EUR`) | ECB daily reference rate published 2026-12-10. Actual card/bank billing may include FX spread. |
| EUR 5.00 ceiling in USD | **~USD 5.43 / month** | Before FX spread and applicable EU/Slovak VAT (if billed to an individual/non-VAT-registered account, 20–23% VAT would reduce the pre-tax USD headroom to ~USD 4.41–4.52). |
| Month length | **30 days** | Used for converting Firestore daily free quotas to monthly baselines. |
| Primary Firestore region comparison | **Single-Region Tier-1 baseline** (e.g., `europe-west1` / `us-central1`) vs **Multi-Region** (`eur3` / `nam5`) | Specific EU single regions (e.g., `europe-west3` Frankfurt) can carry slightly higher SKU rates than `us-central1`/`europe-west1`; verify exact SKU table in the Cloud Console before provisioning. |
| Firestore edition | **Standard edition** | Standard edition bills per document operation. Enterprise edition (4 KiB read-unit billing) is not required for this design. |

### 2.2 Plan Comparison: No-Billing vs Included Quotas vs Billable Usage

| Operating Mode | Plan | Billing Account Required? | What Happens at Free-Quota Limit |
| --- | --- | --- | --- |
| **No-billing operation** | **Spark** | No | Service stops serving requests (`RESOURCE_EXHAUSTED` / HTTP 429) until the daily (midnight PT) or monthly quota resets. Cloud Functions are unavailable. |
| **Paid plan within included quotas** | **Blaze** | Yes (Google Cloud Billing) | Usage stays inside the same included free quotas; monthly charge is **$0.00** (subject to minor supporting-service hygiene such as Artifact Registry image cleanup). |
| **Billable over-quota usage** | **Blaze** | Yes | Traffic above free quotas continues uninterrupted and is billed per unit (USD). No automatic universal spend cutoff applies to Firestore. |

### 2.3 Service-by-Service Verified Rates & Quotas

| Service | Spark Plan | Blaze Included Free Quota | Blaze Over-Quota Unit Pricing (USD) | Scope & Discrepancy Notes |
| --- | --- | --- | --- | --- |
| **Firebase Authentication** (Google + Email/Password per L2) | Included up to **50,000 MAU** (Spark also enforces a DAU/MAU cutoff; no Phone/SMS auth) | **50,000 MAU / month** (Google, Email/Password, standard providers) | **$0.0055 / MAU** (50,001–100,000 MAU via Identity Platform; scales down at higher tiers) | Phone/SMS auth is never free and requires Blaze, but is **not** selected by L2 (Google + email only). |
| **Cloud Firestore (Standard Edition)** | 1 eligible database/project: **50,000 reads/day**, **20,000 writes/day**, **20,000 deletes/day**, **1 GiB storage**, **10 GiB/month egress** | Same daily/monthly free quotas for **one** eligible database per project (resets daily around midnight Pacific Time) | **Single-Region baseline (`us-central1`/`europe-west1`):** Reads `$0.03`/100k, Writes `$0.09`/100k, Deletes `$0.01`/100k, Storage `$0.15`/GiB-mo.<br>**Multi-Region (`eur3`/`nam5`):** Reads `$0.06`/100k, Writes `$0.18`/100k, Deletes `$0.02`/100k, Storage `$0.18`/GiB-mo.<br>**Internet Egress (>10 GiB/mo):** `$0.12`/GiB (10–1,024 GiB, worldwide excl. China/Australia). | Daily reset means a single high-traffic day can incur charges even if the 30-day average is below `30 × daily_quota`. PITR, backups, and TTL deletes require billing and are not covered by free quotas. |
| **Cloud Functions for Firebase (2nd gen / Cloud Run functions)** | **Unavailable** (requires Blaze) | Billing-account monthly aggregate (Tier 1 request-based): **2,000,000 requests**, **180,000 vCPU-seconds**, **360,000 GiB-seconds** | **$0.40 / 1M requests**, **$0.00002400 / vCPU-second**, **$0.00000250 / GiB-second** (Tier 1 regions; billed in 100 ms increments) | 2nd gen runs on Cloud Run + Eventarc. Supports concurrency > 1 per instance, reducing compute cost for small I/O-bound webhook/validation handlers. |
| **Cloud Build** (supporting service for 2nd-gen deploys) | N/A | **120 build-minutes / day** (standard worker pool) | Per-minute build charge above 120 min/day | Infrequent deployments of 2–3 small functions stay far below 120 min/day ($0.00). |
| **Artifact Registry** (supporting service for 2nd-gen container images) | N/A | **0.5 GiB-month** storage per billing account | **$0.10 / GiB-month** storage (plus cross-region/internet egress if pulled externally) | **Common hidden Blaze gotcha:** each deploy pushes a container image to `gcf-artifacts`. Without a cleanup policy, old images accumulate >0.5 GiB and generate small bills ($0.05–$0.30/mo) even with zero user traffic. |
| **Firebase Crashlytics & Analytics** (D4, L4) | Free | Free | $0.00 (core Crashlytics & Google Analytics for Firebase) | Included at no charge on both plans; usage remains subject to L4 explicit registration consent requirements. |

---

## 3. Minimal Firebase Architecture Comparison

### Option A: Auth + Firestore Only (Spark-Eligible)

- **Components:** Firebase Authentication (Google + Email/Password) + Cloud Firestore (1 database, Security Rules enforcing per-user isolation `request.auth.uid == userId`).
- **What it supports:**
  - Optional accounts ([SYNC-002](../spec/sync.md#sync-002-optional-account)), free profile/settings/statistics sync ([SYNC-003](../spec/sync.md#sync-003-free-synchronization)), platform-specific rule separation ([SYNC-005](../spec/sync.md#sync-005-platform-specific-data)), and account-only backup/transfer ([SYNC-006](../spec/sync.md#sync-006-backup-and-transfer-only-through-an-account)).
  - Independent local sessions on each device; no remote session control.
- **What it CANNOT do securely:**
  - **No trusted entitlement backend.** Clients cannot be trusted to write their own `entitlements/{uid}` document in Firestore, and there is no server endpoint to receive **Stripe webhooks** (desktop purchases, L3) or verify **Google Play** purchase tokens / Real-Time Developer Notifications (Android purchases, L3).
  - Therefore, Option A **cannot satisfy [PAY-005](../spec/monetization.md#pay-005-one-subscription-for-all-platforms) / [PAY-006](../spec/monetization.md#pay-006-paid-tier-from-the-first-release)** on its own.
- **Plan requirement:** Eligible for **Spark** (no billing account) while daily/monthly usage stays strictly below free quotas.

### Option B: Auth + Firestore + Minimal Cloud Functions 2nd Gen (Blaze Required)

- **Components:** Option A **plus** 2–3 minimal HTTPS **Cloud Functions (2nd gen / Cloud Run)** endpoints:
  1. Stripe webhook receiver (verifies Stripe signature, updates server-only `users/{uid}/entitlement` in Firestore).
  2. Google Play purchase-verification / RTDN handler (validates purchase token with Google Play Developer API, updates Firestore entitlement).
  3. Optional lightweight entitlement-sync / custom-claim refresh endpoint (only if needed by [T024](../../tasks/T024-research-subscriptions-and-payments.md) / [T040](../../tasks/T040-plan-paid-entitlements.md)).
- **What it supports:** All Option A features **plus** trusted, server-validated cross-platform subscription entitlements (PAY-005, L3) while keeping clients offline-capable for all local blocking actions (L2).
- **Plan requirement:** **Requires Blaze** (linked Google Cloud Billing account) even if total traffic is zero, because Cloud Functions are not available on Spark.
- **Alternative entitlement accounting note (T024/T040 boundary):** A third-party entitlement broker (e.g., RevenueCat, mentioned in PAY-005 as an evaluation item for T024) could reduce custom webhook code, but still requires either a webhook receiver or client SDK integration and carries its own revenue-tier pricing; evaluating RevenueCat vs custom Cloud Functions belongs to [T024](../../tasks/T024-research-subscriptions-and-payments.md) and [T040](../../tasks/T040-plan-paid-entitlements.md).

### What Can Be Omitted or Deferred

- **Removed / not needed:** Real-time cross-device session-control listeners or presence heartbeats ([SYNC-004 removed by L2](../spec/sync.md#sync-004-removed-one-session-across-all-devices)), Phone/SMS authentication (not in L2), Cloud Storage for user files (no file export/import per D5/SYNC-006), visible-text analysis (deferred by L4), and cloud upload of blocked notifications (not authorized by L5).
- **Deferred until scale/owner decision:** Multi-region Firestore (`eur3` doubles read/write costs vs single-region), Firestore Point-in-Time Recovery (PITR) and scheduled backups (always billable), and minimum-warm Cloud Run instances (`minInstances = 0` keeps idle compute at $0.00; cold starts of 0.5–2 s are acceptable for asynchronous webhooks and infrequent purchase checks).

### Dependencies on Unresolved T021 / T037 / T024 / L3 Decisions

| Unresolved Design Area | Owning Task | Cost Sensitivity |
| --- | --- | --- |
| **Document granularity & payload size** (bundled profile/settings doc vs 1 document per rule/site/app) | [T021](../../tasks/T021-define-profile-data-model.md), [T037](../../tasks/T037-resolve-account-and-sync-contract.md) | **High (5x–20x multiplier).** Storing 50 rules as 50 separate Firestore documents multiplies reads/writes by 50x vs 1 bundled document per profile. |
| **Sync trigger model** (pull-on-change / manual + startup sync vs always-on real-time `onSnapshot` listeners) | [T037](../../tasks/T037-resolve-account-and-sync-contract.md) | **High.** Persistent listeners re-read full query results after >30 min offline disconnects; desktop + mobile reconnects can cause read spikes. |
| **Statistics / session-history merge frequency** (1 aggregated daily summary doc vs per-block-event writes) | [T037](../../tasks/T037-resolve-account-and-sync-contract.md) | **Very High.** Per-block-event writes would exhaust the 20,000 writes/day free quota with just a few hundred active users. Daily/session-end batched summaries keep writes minimal. |
| **Deletion / tombstone retention** | [T037](../../tasks/T037-resolve-account-and-sync-contract.md) | **Low–Medium.** Unbounded tombstones grow storage and initial-sync reads; TTL deletes are billable on Blaze. |
| **Subscription webhook & validation volume / offline entitlement policy** | [T024](../../tasks/T024-research-subscriptions-and-payments.md), [T040](../../tasks/T040-plan-paid-entitlements.md), L3 hold | **Low.** Even at 20,000 MAU, webhook/entitlement calls (~100k/mo) stay well under the 2,000,000/mo free Cloud Run request quota unless clients poll aggressively on every app action (which L2 explicitly forbids). |

---

## 4. Reproducible Usage Scenarios & Cost Calculations

### 4.1 Formulae & Calculation Method

All figures below were calculated and verified with Python (`DAYS = 30`, `1 GiB = 1,048,576 KiB`, `1 EUR = 1.0855 USD`):

- `daily_reads = DAU × reads_per_DAU_day`; `billable_reads_mo = max(0, daily_reads − 50,000) × 30`
- `daily_writes = DAU × writes_per_DAU_day`; `billable_writes_mo = max(0, daily_writes − 20,000) × 30`
- `daily_deletes = DAU × deletes_per_DAU_day`; `billable_deletes_mo = max(0, daily_deletes − 20,000) × 30`
- `storage_GiB = (MAU × stored_KiB_per_MAU) / 1,048,576`; `billable_storage_GiB = max(0, storage_GiB − 1.0)`
- `egress_GiB_mo = (daily_reads × 30 × avg_read_payload_KiB) / 1,048,576`; `billable_egress_GiB = max(0, egress_GiB_mo − 10.0)`
- `fn_vcpu_s = fn_req × 0.25 vCPU × 0.3 s`; `fn_gib_s = fn_req × 0.25 GiB × 0.3 s` (Option B: 256 MiB / 0.25 vCPU function, 300 ms avg execution, `minInstances = 0`)
- `artifact_registry_usd = max(0, ar_GiB − 0.5) × $0.10` (Option B only; `0.3 GiB` assumes cleanup policy enabled; `2.0 GiB` in S5 illustrates uncleaned container images).

> **Important assumption caveat:** Scenarios S1–S4 assume a **disciplined, pull-on-change / coarse-grained document design** (bundled profile documents, daily-aggregated statistics summaries, independent per-device sessions, no per-action remote entitlement checks). Scenario S5 models what happens if sync is chatty/unoptimized.

### 4.2 Scenario Inputs (Explicitly Labelled Assumptions)

| Scenario | MAU | DAU | Devices / User | Reads / DAU / Day | Writes / DAU / Day | Deletes / DAU / Day | Avg Read Payload | Stored Data / MAU | Option B Fn Invocations / Mo | Artifact Registry Storage |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| **S1 — Solo / Closed Beta** | 100 | 40 | 1.5 | 12 | 4 | 0.2 | 4 KiB | 200 KiB | 500 | 0.3 GiB (cleaned) |
| **S2 — Small Public Launch** | 1,000 | 400 | 1.6 | 15 | 5 | 0.5 | 4 KiB | 300 KiB | 5,000 | 0.3 GiB (cleaned) |
| **S3 — Growing Steady State** | 5,000 | 2,000 | 1.8 | 25 | 10 | 1.0 | 4 KiB | 350 KiB | 25,000 | 0.3 GiB (cleaned) |
| **S4 — Over-Quota Scale** | 20,000 | 8,000 | 2.0 | 30 | 12 | 1.0 | 4 KiB | 400 KiB | 100,000 | 0.3 GiB (cleaned) |
| **S5 — Chatty Sync / Reconnect Stress** | 5,000 | 3,000 | 1.8 | 120 | 40 | 2.0 | 6 KiB | 500 KiB | 150,000 | 2.0 GiB (uncleaned) |

### 4.3 Scenario Volumes & Verified Monthly Cost Estimates

| Scenario | Daily Firestore Ops (R / W / D) | Storage / Monthly Egress | Auth & Fn Cost (USD) | Single-Region Opt A / Opt B (USD) | Single-Region Opt A / Opt B (EUR) | Multi-Region `eur3` Opt A / Opt B (USD) | Multi-Region `eur3` Opt A / Opt B (EUR) | vs L2 EUR 5/mo Ceiling |
| --- | --- | --- | --- | ---: | ---: | ---: | ---: | --- |
| **S1 — Solo / Beta (100 MAU)** | 480 / 160 / 8 | 0.02 GiB / 0.05 GiB | $0.00 / $0.00 | $0.00 / $0.00 | **EUR 0.00 / 0.00** | $0.00 / $0.00 | **EUR 0.00 / 0.00** | Within EUR 0 target |
| **S2 — Small Launch (1k MAU)** | 6,000 / 2,000 / 200 | 0.29 GiB / 0.69 GiB | $0.00 / $0.00 | $0.00 / $0.00 | **EUR 0.00 / 0.00** | $0.00 / $0.00 | **EUR 0.00 / 0.00** | Within EUR 0 target |
| **S3 — Growing (5k MAU)** | 50,000 / 20,000 / 2,000 | 1.67 GiB / 5.72 GiB | $0.00 / $0.00 | $0.10 / $0.10 | **EUR 0.09 / 0.09** | $0.12 / $0.12 | **EUR 0.11 / 0.11** | Well within EUR 5 (at Spark daily R/W edge) |
| **S4 — Over-Quota (20k MAU)** | 240,000 / 96,000 / 8,000 | 7.63 GiB / 27.47 GiB | $0.00 / $0.00 | $6.85 / $6.85 | **EUR 6.31 / 6.31** | $10.81 / $10.81 | **EUR 9.96 / 9.96** | **Exceeds EUR 5** (new owner decision needed) |
| **S5 — Chatty / Stress (5k MAU)** | 360,000 / 120,000 / 6,000 | 2.38 GiB / 61.80 GiB | $0.00 / $0.00 (+$0.15 AR) | $11.91 / $12.06 | **EUR 10.98 / 11.11** | $17.44 / $17.59 | **EUR 16.07 / 16.21** | **Exceeds EUR 5** (architecture/egress risk) |

#### Cost Breakdown of Over-Quota Scenarios (USD/month)

- **S4 (20k MAU, Single-Region):** Reads `$1.71` (5.70M billable) + Writes `$2.05` (2.28M billable) + Deletes `$0.00` + Storage `$0.99` (6.63 GiB billable) + Egress `$2.10` (17.47 GiB billable) = **$6.85** (`EUR 6.31`). Multi-Region doubles reads/writes to `$3.42` + `$4.10` + Storage `$1.19` + Egress `$2.10` = **$10.81** (`EUR 9.96`).
- **S5 (5k MAU chatty, Single-Region):** Reads `$2.79` (9.30M billable) + Writes `$2.70` (3.00M billable) + Storage `$0.21` (1.38 GiB billable) + **Egress `$6.22`** (51.80 GiB billable) + Artifact Registry `$0.15` (Option B) = **$12.06** (`EUR 11.11`).
- **EUR 5.00/month break-even sensitivity (under S4 lightweight profile: 40% DAU/MAU, 30 R/day, 12 W/day, 4 KiB read payload, 400 KiB storage/MAU, pre-VAT):**
  - **Single-Region:** crosses EUR 5.00 (`$5.43`) at **~17,000 MAU (6,800 DAU)** (`$5.47` / `EUR 5.04`).
  - **Multi-Region (`eur3`):** crosses EUR 5.00 (`$5.43`) at **~12,500 MAU (5,000 DAU)** (`$5.50` / `EUR 5.07`).

### 4.4 Primary Cost Drivers & Risks

1. **Firestore outbound network egress (`$0.12 / GiB` above 10 GiB/mo):** As S5 shows, large documents re-read frequently (e.g., full profile/history lists on reconnect) make egress the #1 billable line item—even higher than reads and writes combined.
2. **Firestore write amplification:** Writes cost 3x more than reads (`$0.09` vs `$0.03` per 100k single-region) and have a smaller daily free quota (20k vs 50k). Per-block-event writes or frequent sync loops are the fastest path to overages.
3. **Daily quota reset vs bursty traffic:** Because Firestore free quotas reset daily, an exam-week spike or buggy client retry loop on 1–2 days incurs charges even if the monthly average looks safe.
4. **Multi-region vs single-region choice:** Choosing `eur3` instead of a single European region (`europe-west1`) doubles Firestore read and write unit costs immediately.
5. **Artifact Registry image accumulation (Option B):** Minor in absolute terms (`$0.10 / GiB-mo`), but can break a strict EUR 0.00 bill if cleanup policies are omitted.
6. **Abuse / bot sign-ups / infinite client loops:** Without Firebase App Check, tight Firestore Security Rules, and client-side exponential backoff, a single misbehaving client or malicious script can trigger tens of millions of Firestore operations in hours.

---

## 5. Quota Exhaustion & Offline Consequences

Per [L2](../spec/decisions.md#l2-account-synchronization-offline-operation-and-cloud-cost) and [SYNC-001](../spec/sync.md#sync-001-local-first), **all local client functions MUST continue working offline** without live cloud requests.

| Service | What Fails / Degrades When Quota Is Exhausted or Service Is Paused | What Continues Locally / Offline |
| --- | --- | --- |
| **Firebase Authentication** | New sign-ups, new sign-ins on new devices, password resets, and server token refreshes fail until quota resets or plan upgrades. | Existing local blocking, profiles, schedules, timers, and local SQLite/Room history continue normally. No account is required for local free functionality (SYNC-002). |
| **Cloud Firestore** | Cross-device profile/settings/statistics sync and account backup/transfer fail (`RESOURCE_EXHAUSTED` / HTTP 429 on Spark, or if API disabled). Changes queue locally until connectivity/quota returns. | All local blocking enforcement, profile creation/editing, local schedules/timers, emergency exit, and local statistics/blocked-notification viewing continue uninterrupted on each device (independent local sessions). |
| **Cloud Functions 2nd Gen (Option B)** | New Stripe/Google Play webhook deliveries return errors (Stripe and Google Play Pub/Sub retry with backoff for hours/days, so brief outages are recoverable; extended outages delay entitlement activation/renewal). | Existing local blocking and already-cached local state continue. Exact offline paid-entitlement expiry/grace behavior remains on the [L3 owner hold](../spec/decisions.md#l3-billing-channels-and-owner-controlled-commercial-decisions). |
| **Artifact Registry / Cloud Build** | New backend deployments fail if disabled/quota-exhausted; already-deployed Cloud Run revisions continue running. | All client functionality and existing deployed endpoints are unaffected. |

---

## 6. Cost Controls: Alerts vs Quotas vs Enforceable Limits

Google Cloud cost controls are **not equivalent** and **must not be described as a universal hard monthly cost cap**:

| Mechanism | Scope | Is It a Hard Spend Cap? | Limitations & Gaps |
| --- | --- | --- | --- |
| **Spark Plan (no billing)** | Auth, Firestore (no Cloud Functions) | **Yes ($0.00)** | Hard service cutoff when daily/monthly free quota is reached; cannot run Cloud Functions (no trusted entitlement backend). |
| **Cloud Billing Alerts-Only Budgets** | Billing account, projects, all services | **No.** Notifications only (email / Pub/Sub). | **Reporting lag** (minutes to hours). Spending continues unchecked after 100% alert fires. |
| **Cloud Billing Native Spend Cap Budgets** | **Eligible services only:** Cloud Run / Cloud Run functions, Gemini API, Firebase AI Logic, Firebase App Hosting. | **Partial (service-scoped, non-instantaneous).** | **Cloud Firestore is NOT eligible.** Even on eligible services (Cloud Run functions), Google Cloud documents telemetry lag of several minutes, so minor overages can still be billed. |
| **Service-Specific Technical Quotas & Guards** | Cloud Run `maxInstances`, concurrency, request timeouts; Firestore Security Rules; Firebase App Check; client-side sync throttling. | **No dollar cap**, but bounds blast radius. | Firestore on Blaze does **not** expose a simple custom daily read/write count ceiling to freeze billing at an exact EUR figure. |
| **Programmatic Kill Switch (Budget → Pub/Sub → Function disabling billing)** | Whole project | **No (reactive, delayed).** | Subject to billing-data latency (minutes to hours—a fast spike can still exceed EUR 5 before firing). Disabling billing abruptly breaks *all* cloud services (including Auth, Firestore, and payment webhooks) for every user and risks service disruption. |

### Explicit Technical Cost-Control Gap

On **Blaze**, there is **no built-in Google Cloud / Firebase mechanism that guarantees Cloud Firestore monthly spend cannot exceed EUR 5.00**. Risk must be mitigated in layers:
1. Keep data model & sync protocol lean ([T021](../../tasks/T021-define-profile-data-model.md) / [T037](../../tasks/T037-resolve-account-and-sync-contract.md)): bundled documents, pull-on-change sync, daily-batched statistics, strict client retry backoff.
2. Enable **Firebase App Check**, strict per-user **Firestore Security Rules** (including payload size & rate/structure checks), and Cloud Run **`maxInstances`** caps (e.g., `maxInstances = 2–5`, `minInstances = 0`) plus **Artifact Registry cleanup policies**.
3. Configure **Cloud Billing Budget Alerts** at low thresholds (e.g., EUR 1, EUR 2.50, EUR 4, EUR 5) and, if desired for Cloud Run functions specifically, a **Native Spend Cap Budget** on Cloud Run.

---

## 7. Recommendation & Evaluation Against EUR 0 / EUR 5 Budget (L2)

### Recommended Minimal Approach (Phased)

1. **Before paid entitlements are deployed (development / closed beta / sync-only testing):** Use **Option A on Spark** (Auth + Firestore only, single European region such as `europe-west1`). Guaranteed **EUR 0.00/month** with zero billing-account risk, while validating [T021](../../tasks/T021-define-profile-data-model.md) / [T037](../../tasks/T037-resolve-account-and-sync-contract.md) sync payloads and measuring actual reads/writes per active user.
2. **When cross-platform paid entitlements (PAY-005 / PAY-006, Stripe + Google Play) are enabled for public release:** Move to **Option B on Blaze** (Auth + Firestore Single-Region + minimal Cloud Functions 2nd gen with `minInstances = 0`, tight `maxInstances`, Artifact Registry cleanup policy, App Check, and EUR 1 / 2.50 / 4 / 5 billing alerts).
   - **EUR 0/month target:** Achievable up to roughly **1,000–4,000 MAU** (within daily/monthly free quotas, assuming cleanup policy prevents Artifact Registry drift).
   - **EUR 5/month accepted ceiling:** Achievable up to roughly **~12,500–17,000 MAU** (depending on single- vs multi-region and pre-VAT/FX effects) **only if** T021/T037 enforce coarse-grained documents and pull-on-change/batched sync. By that user scale, paid subscription revenue (if public paid release is active) would normally be re-evaluated alongside a new owner budget decision.
   - **No guarantee of free or sub-EUR 5 operation at scale:** Growth beyond ~15k MAU, unbatched sync, reconnect storms, or unmitigated abuse can exceed EUR 5/month.

### Decisions & Approvals Required Before Any External Action

1. **Explicit owner approval before Blaze upgrade or cloud provisioning:** K3/L2 permit Blaze in principle, but **no Firebase project creation, billing-account linkage, Blaze upgrade, or deployment is authorized by this report**.
2. **Region selection (owner / T023):** Single-region European location (e.g., `europe-west1` for lowest EU cost) vs multi-region (`eur3` for higher availability at ~2x read/write cost). Verify exact per-region SKU table in Cloud Console at provisioning time.
3. **Sync contract & document layout (T021 / T037):** Confirm bundled document structure, pull-on-change vs listener policy, and daily-aggregated statistics before implementation so actual traffic matches the S1–S4 envelope rather than S5.
4. **Entitlement backend architecture (T024 / T040):** Confirm custom minimal Cloud Functions vs RevenueCat (and verify Microsoft Store + Stripe policy compatibility) before deploying Option B.
5. **Budget escalation trigger (L2):** Any projected or actual recurring monthly spend above **EUR 5/month** requires a **new explicit owner decision**.

---

## 8. Primary Vendor Sources Verified (2026-12-11)

| Source | URL | Verified Facts |
| --- | --- | --- |
| Firebase Pricing Plans (Spark & Blaze) | https://firebase.google.com/docs/projects/billing/firebase-pricing-plans | Spark vs Blaze plan mechanics, quota-exceeded cutoff behavior on Spark, billing-account requirement on Blaze. |
| Firebase Pricing Overview | https://firebase.google.com/pricing | Spark/Blaze free quotas for Auth (50k MAU standard providers, Phone/SMS Blaze-only), Firestore, Cloud Functions (Blaze-only). |
| Firebase FAQ | https://firebase.google.com/support/faq | Spark 50k MAU Auth limit, Phone Auth Blaze requirement, Identity Platform upgrade behavior. |
| Cloud Firestore Pricing (Standard Edition) | https://cloud.google.com/firestore/pricing | Daily free quotas (50k reads, 20k writes, 20k deletes, 1 GiB storage, 10 GiB/mo egress, 1 eligible DB/project), single-region vs multi-region rates, internet egress tiers (`$0.12`/GiB). |
| Cloud Firestore Quotas & Limits | https://cloud.google.com/firestore/quotas | Daily midnight-PT reset, absence of a custom daily read/write billing cap on Blaze, 1 MiB max doc / 10 MiB max request limits. |
| Cloud Functions / Cloud Run Pricing | https://cloud.google.com/functions/pricing and https://cloud.google.com/run/pricing | 2nd gen / Cloud Run request-based monthly free tier (2M requests, 180k vCPU-s, 360k GiB-s), Tier-1 over-quota rates (`$0.40`/1M req, `$0.000024`/vCPU-s, `$0.0000025`/GiB-s), Cloud Build (120 free build-min/day), Artifact Registry (0.5 GiB-mo free, `$0.10`/GiB-mo). |
| Cloud Billing Budgets & Alerts | https://cloud.google.com/billing/docs/how-to/budgets | Alerts-only budgets do not cap spend; reporting latency; Pub/Sub notification option. |
| Cloud Billing Spend Cap Budgets | https://cloud.google.com/billing/docs/how-to/spend-cap-budgets | Eligible-service list (Cloud Run / Cloud Run functions eligible; **Cloud Firestore not eligible**); non-instantaneous enforcement due to telemetry lag. |
| ECB Euro Foreign Exchange Reference Rates | https://www.ecb.europa.eu/stats/policy_and_exchange_rates/euro_reference_exchange_rates/html/index.en.html | EUR/USD reference rate `1.0855` (2026-12-10) used as explicit conversion assumption. |

### Limitations of This Research

- Pricing was verified via web search against official vendor documentation on 2026-12-11; exact regional SKU tables (especially `europe-west3` vs `europe-west1`) and EU/Slovak VAT treatment should be double-checked in the live Google Cloud Billing Console before enabling Blaze.
- Scenario traffic numbers are explicitly labelled planning estimates because [T021](../../tasks/T021-define-profile-data-model.md) (profile data model), [T037](../../tasks/T037-resolve-account-and-sync-contract.md) (sync contract), and [T024](../../tasks/T024-research-subscriptions-and-payments.md) / [T040](../../tasks/T040-plan-paid-entitlements.md) (billing/entitlement architecture) are not yet finalized.
- No Firebase project, billing account, quota configuration, or live deployment was created or tested. Linux-specific considerations remain excluded under the [J1 owner hold](../spec/decisions.md#j1-linux-development-hold).
